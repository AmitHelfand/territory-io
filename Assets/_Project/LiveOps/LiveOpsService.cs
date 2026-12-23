using System;
using System.Collections.Generic;
using UnityEngine;

namespace TerritoryIO.V2
{
    /// <summary>One event that is on right now (or a finished tournament waiting for its reward).</summary>
    public class ActiveEvent
    {
        public LiveEventDef Def;
        public long Start, End;
        public string Key;
        public bool Finished;
        public TimeSpan Left => TimeSpan.FromSeconds(Math.Max(0, End - Svc.Time.Now));
    }

    public class LeaderRow
    {
        public string Name;
        public int Kills;
        public bool IsPlayer;
        public int Rank;
    }

    /// <summary>
    /// Live ops (PRD Live Ops Events): a weekly calendar from config (days, start hour, length, priority),
    /// several events at once, the top 3 by priority on the lobby's left rail, entry cost and rewards per
    /// event, the tournament leaderboard (bots fill it, PRD: population open) with rank rewards after the window.
    /// Uses server time when online (TimeService).
    /// </summary>
    public class LiveOpsService
    {
        public event Action OnChanged;

        private readonly SaveService save;
        private readonly TimeService time;
        private readonly LiveOpsConfig cfg;
        private SaveData D => save.Data;
        private string lastKeys = "";
        /// <summary>The event of the game being played now: it is only closed after that game has counted.</summary>
        private string playingKey = "";

        private static readonly string[] DayNames = { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };
        private static readonly string[] BotNames =
        {
            "Hayley", "Barnaby", "Clover", "Rusty", "Maple", "Juniper", "Basil", "Poppy", "Thistle", "Bramble",
            "Sorrel", "Willow", "Pip", "Hazel", "Fennel", "Marigold", "Tucker", "Daisy", "Acorn", "Sage",
            "Rowan", "Bluebell", "Clementine", "Barley", "Ginger", "Pepper", "Olive", "Hickory", "Saffron", "Wren",
        };

        public LiveOpsService(SaveService save, TimeService time, LiveOpsConfig cfg) { this.save = save; this.time = time; this.cfg = cfg; }

        public LiveOpsConfig Config => cfg;

        private bool RunsOn(LiveEventDef d, DayOfWeek day)
        {
            string s = (d.days ?? "").Trim().ToLowerInvariant();
            if (s == "all" || s == "") return true;
            foreach (var part in s.Split(','))
                if (part.Trim() == DayNames[(int)day].ToLowerInvariant()) return true;
            return false;
        }

        /// <summary>Between the event's first and last day (PRD LC-1: start and end time). Empty = no limit.</summary>
        private static bool InDates(LiveEventDef d, DateTime day)
        {
            if (ReadDay(d.startDate, out var from) && day < from) return false;
            if (ReadDay(d.endDate, out var to) && day > to) return false;
            return true;
        }

        private static bool ReadDay(string s, out DateTime day) =>
            DateTime.TryParseExact((s ?? "").Trim(), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal, out day);

        /// <summary>The window of this event that contains 'at', if any.</summary>
        private bool WindowAt(LiveEventDef d, long at, out long start, out long end)
        {
            var now = TimeService.FromUnix(at);
            for (int back = 0; back <= 8; back++)
            {
                var day = now.Date.AddDays(-back);
                if (!RunsOn(d, day.DayOfWeek) || !InDates(d, day)) continue;
                start = TimeService.ToUnix(day.AddHours(d.startHourUtc));
                end = start + (long)(d.durationHours * 3600);
                if (at >= start && at < end) return true;
            }
            start = end = 0;
            return false;
        }

        // an event's key is its id and the start of its window: "race_1766448000"
        private LiveEventDef DefOf(string key)
        {
            int cut = (key ?? "").LastIndexOf('_');
            return cut < 0 ? null : cfg.events.Find(e => e.id == key.Substring(0, cut));
        }

        private static long StartOf(string key) =>
            long.TryParse(key.Substring(key.LastIndexOf('_') + 1), out long s) ? s : 0;

        /// <summary>Events on now: rewards to collect first, then by priority, then the one that ends first (PRD LC-2, LC-6).</summary>
        public List<ActiveEvent> Active()
        {
            var list = new List<ActiveEvent>();
            long now = time.Now;
            foreach (var d in cfg.events)
                if (WindowAt(d, now, out long s, out long e))
                    list.Add(new ActiveEvent { Def = d, Start = s, End = e, Key = d.id + "_" + s });
            // finished tournaments with a reward to claim (grace) stay on the rail
            foreach (var p in D.events)
            {
                if (p.type != "Tournament" || p.claimed || p.games == 0 || p.endsAt > now || p.key == playingKey) continue;
                var def = DefOf(p.key);
                if (def != null) list.Add(new ActiveEvent { Def = def, Start = StartOf(p.key), End = p.endsAt, Key = p.key, Finished = true });
            }
            list.Sort((a, b) =>
                a.Finished != b.Finished ? (a.Finished ? -1 : 1)
                : a.Def.priority != b.Def.priority ? b.Def.priority.CompareTo(a.Def.priority)
                : a.End != b.End ? a.End.CompareTo(b.End)
                : string.CompareOrdinal(a.Key, b.Key));
            return list;
        }

        public EventProgress Progress(ActiveEvent ev, bool create = true)
        {
            var p = D.events.Find(x => x.key == ev.Key);
            if (p == null && create)
            {
                p = new EventProgress { key = ev.Key, endsAt = ev.End, type = ev.Def.type };
                D.events.Add(p);
                save.MarkDirty();
            }
            return p;
        }

        public void Refresh()
        {
            var act = Active();
            string keys = string.Join(",", act.ConvertAll(a => a.Key));
            if (keys != lastKeys)
            {
                lastKeys = keys;
                OnChanged?.Invoke();
            }
            // Finished tournaments (PRD LC-7): given at once, or after the days of grace, so a prize is never lost
            foreach (var a in act)
            {
                if (!a.Finished) continue;
                if (a.Def.unclaimedAtEnd == "grace" && time.Now < a.End + (long)(a.Def.graceHours * 3600)) continue;
                ClaimTournament(a);
            }
            // forget old events (more than 8 days)
            D.events.RemoveAll(p => p.endsAt < time.Now - 8 * 86400 && (p.claimed || p.games == 0 || p.type != "Tournament"));
        }

        /// <summary>Why this event can't be played right now ("" = it can). PRD 10: offline, and the event is over.</summary>
        public string Blocked(ActiveEvent ev)
        {
            if (!Svc.Online.IsOnline)
            {
                if (ev.Def.type == "Tournament") return "You're offline: the tournament needs the internet for its ranking.";
                if (cfg.eventsNeedServerTime && !time.HasServerTime) return "You're offline: connect once so the game can check which events are on.";
            }
            if (ev.Finished || (!IsTest(ev) && time.Now >= ev.End)) return "This event has ended.";
            return "";
        }

        /// <summary>Started from the debug panel, outside the calendar.</summary>
        private static bool IsTest(ActiveEvent ev) => ev.Key.EndsWith("_debug");

        /// <summary>The player saw the event's info screen: it is not new any more (PRD LC-4).</summary>
        public void MarkSeen(ActiveEvent ev)
        {
            var p = Progress(ev);
            if (p.seen) return;
            p.seen = true;
            save.MarkDirty();
        }

        public bool HasDot(ActiveEvent ev) => ev.Finished || !(Progress(ev, false)?.seen ?? false);

        /// <summary>A game of this event started: its tournament is not closed before the game has counted.</summary>
        public void GameStarted(string key) => playingKey = key ?? "";

        // ------------------------------------------------------------------ playing
        public RoundSetup SetupFor(ActiveEvent ev)
        {
            var d = ev.Def;
            RoundMode mode;
            if (!Enum.TryParse(d.type, out mode)) mode = RoundMode.Survivor;
            var p = new DifficultyProfile
            {
                id = "event_" + d.id, botCount = d.botCount, mapSize = d.mapSize, aggression = d.botAggression,
                speedMultiplier = d.botSpeedMultiplier, reactionDelay = d.botReaction, visionRadius = d.botVision, calmSeconds = d.botCalmSeconds, botGreed = 7f,
                careful = mode == RoundMode.Survivor || mode == RoundMode.TeamBattle,
                minSpawnDistance = 10f, roundSeconds = d.roundSeconds, revivesPerGame = d.allowRevive ? 1 : 0,
                mapShape = mode == RoundMode.Survivor ? "circle" : "square",
            };
            var prog = Progress(ev);
            return new RoundSetup
            {
                Mode = mode, Level = Svc.Progress.Level, Try = prog.games + 1, Profile = p, Event = d, EventKey = ev.Key,
                Seed = (int)(ev.Start % 100000) + prog.games * 17, AllowRevive = d.allowRevive,
                GivesProduce = d.givesProduce, MissionsCount = d.countsForMissions && Svc.Config.missions.countInEvents,
            };
        }

        /// <summary>Applies a finished event game: participation and win rewards, tournament kills.</summary>
        public void Apply(GameResult r)
        {
            playingKey = "";
            // the event may have ended during the game: the game still counts (PRD 10)
            var ev = new ActiveEvent { Key = r.EventKey, Def = DefOf(r.EventKey), Start = StartOf(r.EventKey) };
            if (ev.Def == null) return;
            ev.End = ev.Start + (long)(ev.Def.durationHours * 3600);
            var p = Progress(ev);
            p.games++;
            p.kills += r.Kills;
            float score = ev.Def.type == "Race" ? r.Distance : r.FinalShare;
            p.best = Mathf.Max(p.best, score);
            if (r.Won) p.won = true;
            if (ev.Def.type == "Race") D.raceBest = Mathf.Max(D.raceBest, r.Distance);
            if (ev.Def.type == "Tournament")
            {
                r.TournamentKills = p.kills;
                r.Rank = PlayerRank(ev);
            }

            Give(r, ev.Def, ev.Def.participation, "play");
            if (r.Won) Give(r, ev.Def, ev.Def.win, "win");
            save.MarkDirty();
            Svc.Analytics.Log("event_game_ended", "event", ev.Def.type, "result", r.Won ? "win" : "lose", "duration", Mathf.RoundToInt(r.Duration), "kills", r.Kills, "share", Mathf.RoundToInt(r.FinalShare));
            OnChanged?.Invoke();
        }

        private static void Give(GameResult r, LiveEventDef d, Reward reward, string why)
        {
            if (reward == null || reward.amount <= 0) return;
            Svc.Currency.Grant(reward, "event_" + d.id + "_" + why);
            r.Rewards.Add(reward);
            Svc.Analytics.Log("event_reward_claimed", "event", d.type, "reward", reward.ToString(), "reason", why);
        }

        // ------------------------------------------------------------------ tournament
        /// <summary>The leaderboard now: bots climb through the window, you are ranked by your total kills.</summary>
        public List<LeaderRow> Leaderboard(ActiveEvent ev)
        {
            var rows = new List<LeaderRow>();
            float dur = Mathf.Max(1, ev.End - ev.Start);
            float t = ev.Finished ? 1f : Mathf.Clamp01((time.Now - ev.Start) / dur);
            var rng = new System.Random((int)(ev.Start % 1000003));
            int n = Mathf.Max(2, cfg.leaderboardSize) - 1;
            for (int i = 0; i < n; i++)
            {
                float strength = Mathf.Pow((float)rng.NextDouble(), 1.6f);
                float curve = Mathf.Pow(t, 0.8f + (float)rng.NextDouble() * 0.6f);
                rows.Add(new LeaderRow { Name = BotNames[i % BotNames.Length] + (i >= BotNames.Length ? " " + (i / BotNames.Length + 1) : ""), Kills = Mathf.RoundToInt(cfg.leaderboardTopKills * strength * curve) });
            }
            var p = Progress(ev, false);
            rows.Add(new LeaderRow { Name = string.IsNullOrEmpty(D.playerName) ? "You" : D.playerName + " (you)", Kills = p?.kills ?? 0, IsPlayer = true });
            rows.Sort((a, b) => b.Kills != a.Kills ? b.Kills.CompareTo(a.Kills) : a.IsPlayer ? -1 : b.IsPlayer ? 1 : 0);
            for (int i = 0; i < rows.Count; i++) rows[i].Rank = i + 1;
            return rows;
        }

        public int PlayerRank(ActiveEvent ev) => Leaderboard(ev).Find(r => r.IsPlayer).Rank;

        public Reward RankReward(int rank)
        {
            foreach (var t in cfg.tournamentRewards) if (rank >= t.fromRank && rank <= t.toRank) return t.reward;
            return null;
        }

        public bool ClaimTournament(ActiveEvent ev)
        {
            var p = Progress(ev, false);
            if (p == null || p.claimed || !ev.Finished) return false;
            p.claimed = true;
            if (p.games > 0)
            {
                int rank = PlayerRank(ev);
                var r = RankReward(rank);
                if (r != null) { Svc.Currency.Grant(r, "tournament_rank"); Toast.Show($"Tournament over: rank {rank}, you got {r}"); }
                Svc.Analytics.Log("tournament_rank_final", "rank", rank, "kills", p.kills);
                Svc.Analytics.Log("event_reward_claimed", "event", "Tournament", "reward", r?.ToString() ?? "none", "reason", "rank");
            }
            save.MarkDirty();
            OnChanged?.Invoke();
            return true;
        }
    }

    // ------------------------------------------------------------------------------------------ lobby widget feeds
    public class WidgetItem
    {
        public string Id, Icon, Label;
        public Color Color;
        public DateTime? Ends;
        public bool Dot;
        /// <summary>The event type when this widget is a live ops event (for analytics).</summary>
        public string EventType;
        /// <summary>A second line above the name (the tournament rank).</summary>
        public string Note = "";
        public Action OnClick;
    }

    /// <summary>PRD: IWidgetFeed for the LiveOps (left) and Promo (right) rails.</summary>
    public interface IWidgetFeed
    {
        List<WidgetItem> Items();
    }

    /// <summary>Random 0-3 items (PRD MockWidgetFeed), for testing the rails from the debug panel.</summary>
    public class MockWidgetFeed : IWidgetFeed
    {
        public int Count = -1;
        private readonly string side;
        public MockWidgetFeed(string side) { this.side = side; }

        public List<WidgetItem> Items()
        {
            int n = Count >= 0 ? Count : UnityEngine.Random.Range(0, 4);
            var list = new List<WidgetItem>();
            string[] icons = { "star", "trophy", "gift" };
            for (int i = 0; i < n; i++)
            {
                string id = side + "_mock_" + i;
                list.Add(new WidgetItem
                {
                    Id = id, Icon = icons[i % 3], Label = side == "left" ? "Event " + (i + 1) : "Offer " + (i + 1),
                    Color = i == 0 ? Theme.Wheat : Theme.Hex("#4DA6F5"), Ends = i % 2 == 0 ? Svc.Time.UtcNow.AddHours(3 + i) : (DateTime?)null,
                    Dot = i == 1, OnClick = () => Toast.Show("Placeholder: " + id),
                });
            }
            return list;
        }
    }
}
