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

        /// <summary>The window of this event that contains 'at', if any.</summary>
        private bool WindowAt(LiveEventDef d, long at, out long start, out long end)
        {
            var now = TimeService.FromUnix(at);
            for (int back = 0; back <= 8; back++)
            {
                var day = now.Date.AddDays(-back);
                if (!RunsOn(d, day.DayOfWeek)) continue;
                start = TimeService.ToUnix(day.AddHours(d.startHourUtc));
                end = start + (long)(d.durationHours * 3600);
                if (at >= start && at < end) return true;
            }
            start = end = 0;
            return false;
        }

        /// <summary>Events on now, highest priority first (PRD LC-2, LC-6).</summary>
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
                if (p.type != "Tournament" || p.claimed || p.endsAt > now) continue;
                var def = cfg.events.Find(x => p.key.StartsWith(x.id + "_"));
                if (def != null) list.Add(new ActiveEvent { Def = def, End = p.endsAt, Key = p.key, Finished = true });
            }
            list.Sort((a, b) => b.Def.priority.CompareTo(a.Def.priority));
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
            // Finished tournaments: auto-claim when config says so (PRD LC-7)
            foreach (var a in act)
            {
                if (!a.Finished || a.Def.unclaimedAtEnd != "autoclaim") continue;
                ClaimTournament(a);
            }
            // forget old events (more than 8 days)
            D.events.RemoveAll(p => p.endsAt < time.Now - 8 * 86400 && (p.claimed || p.type != "Tournament"));
        }

        public bool NeedsOnline(LiveEventDef d) => d.type == "Tournament";

        // ------------------------------------------------------------------ playing
        public RoundSetup SetupFor(ActiveEvent ev)
        {
            var d = ev.Def;
            RoundMode mode;
            if (!Enum.TryParse(d.type, out mode)) mode = RoundMode.Survivor;
            var p = new DifficultyProfile
            {
                id = "event_" + d.id, botCount = d.botCount, mapSize = d.mapSize, aggression = d.botAggression,
                speedMultiplier = d.botSpeedMultiplier, reactionDelay = 0.5f, visionRadius = 11f, botGreed = 7f,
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
            var ev = Active().Find(a => a.Key == r.EventKey) ?? new ActiveEvent { Key = r.EventKey, Def = cfg.events.Find(e => r.EventKey.StartsWith(e.id + "_")) };
            if (ev.Def == null) return;
            var p = D.events.Find(x => x.key == r.EventKey);
            if (p == null) { p = new EventProgress { key = r.EventKey, endsAt = ev.End, type = ev.Def.type }; D.events.Add(p); }
            p.games++;
            p.kills += r.Kills;
            float score = ev.Def.type == "Race" ? r.Distance : r.FinalShare;
            p.best = Mathf.Max(p.best, score);
            if (r.Won) p.won = true;

            if (ev.Def.participation != null && ev.Def.participation.amount > 0)
            {
                Svc.Currency.Grant(ev.Def.participation, "event_" + ev.Def.id + "_play");
                r.Rewards.Add(ev.Def.participation);
            }
            if (r.Won && ev.Def.win != null && ev.Def.win.amount > 0)
            {
                Svc.Currency.Grant(ev.Def.win, "event_" + ev.Def.id + "_win");
                r.Rewards.Add(ev.Def.win);
            }
            save.MarkDirty();
            Svc.Analytics.Log("event_game_ended", "event", ev.Def.type, "result", r.Won ? "win" : "lose", "duration", Mathf.RoundToInt(r.Duration), "kills", r.Kills, "share", Mathf.RoundToInt(r.FinalShare));
            OnChanged?.Invoke();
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
                Svc.Analytics.Log("event_reward_claimed", "event", "Tournament", "reward", r?.ToString() ?? "none");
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
