using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace TerritoryIO.V2
{
    /// <summary>PRD 8.1: one record per game (a revive is a flag, not a second game).</summary>
    [Serializable]
    public class GameSummary
    {
        public string gameId, mode, buildVersion, profileId, feedbackVariant, abGroup, endedBy, deathCause = "", time;
        public int level, tryNumber;
        public bool firstTry, reached100, won, simulation, abandoned;
        public float shareEnd, bestShare, duration;
        // difficulty
        public float peakFreeDensity, shareAtPeakDensity, spawnDistance, roundTimer;
        public bool earlyDeath;
        public int chases, chaseKills;
        public float chasesPerMinute;
        // death and revive
        public float landLost;
        public bool reviveOffered, reviveTaken;
        public string afterRevive = "";
        // excitement
        public int closeCalls, leadChanges, kills, loops, events;
        public float closeCallsPerMinute, largestGain, largestGainTime, lowestShareBeforeFinalLead, leadTime, eventsPerMinute, longestQuietGap;
        public bool wonFromBehind;
    }

    /// <summary>
    /// Records the difficulty and excitement metrics of one game (PRD Difficulty and Excitement Metrics):
    /// density over time, chases, spawn distance, early deaths, cost of death and revives, close calls,
    /// largest single-loop gain, lead changes, event density, first-try 100%. Writes the summary and the
    /// event log to persistentDataPath/metrics (a CSV opens in Excel: the "simple dashboard" of the PRD).
    /// </summary>
    public class MetricsRecorder
    {
        public readonly GameSummary S = new GameSummary();
        public readonly List<string> Log = new List<string>();
        public float Density, FreeDensity;
        public int EventCount => S.events;

        private readonly MetricsConfig cfg;
        private float nextSample, lastEventTime, lastShare, minShareSoFar = 999f;
        private bool subjectLeads;
        private readonly Dictionary<SimPlayer, float> chaseStarted = new Dictionary<SimPlayer, float>();
        private bool revivedOnce;

        public MetricsRecorder(RoundSim sim)
        {
            cfg = sim.Cfg.metrics;
            var st = sim.Setup;
            S.gameId = Guid.NewGuid().ToString("N").Substring(0, 12);
            S.mode = st.Mode.ToString();
            S.level = st.Level; S.tryNumber = st.Try; S.firstTry = st.Try == 1;
            S.buildVersion = Application.version;
            S.profileId = st.Profile?.id ?? "";
            S.abGroup = Svc.AbGroup;
            S.feedbackVariant = sim.Cfg.feedback.For(Svc.AbGroup).id;
            S.simulation = st.Simulation;
            S.roundTimer = st.Profile?.roundSeconds ?? 0f;
            S.time = DateTime.UtcNow.ToString("u");
            if (sim.Me != null) S.spawnDistance = sim.NearestRivalHead(sim.Me) / sim.Res;
            Add(0, $"game_start mode={S.mode} level={S.level} try={S.tryNumber} profile={S.profileId} spawn_distance={S.spawnDistance:0.0}");
        }

        private void Add(float t, string line) { if (Log.Count < 3000) Log.Add($"{t,7:0.00}s  {line}"); }

        private void Event(float t)
        {
            S.events++;
            S.longestQuietGap = Mathf.Max(S.longestQuietGap, t - lastEventTime);
            lastEventTime = t;
        }

        public void Tick(RoundSim sim, float dt)
        {
            var me = sim.Me;
            if (me != null && me.Alive)
            {
                lastShare = sim.Share(me);
                minShareSoFar = Mathf.Min(minShareSoFar, lastShare);
                if (subjectLeads) S.leadTime += dt;
            }
            if (sim.Time < nextSample) return;
            nextSample = sim.Time + Mathf.Max(0.5f, cfg.sampleSeconds);
            int opp = 0;
            foreach (var p in sim.Players) if (p.Alive && me != null && !sim.SameTeam(p, me)) opp++;
            float units2 = sim.Res * sim.Res;
            Density = opp / Mathf.Max(1f, sim.Rules.InsideCount(sim) / units2);
            FreeDensity = opp / Mathf.Max(1f, sim.FreeCells / units2);
            if (FreeDensity > S.peakFreeDensity) { S.peakFreeDensity = FreeDensity; S.shareAtPeakDensity = lastShare; }
            Add(sim.Time, $"sample density={Density:0.0000} free_density={FreeDensity:0.0000} share={lastShare:0.0}");
        }

        public void LoopClosed(RoundSim sim, SimPlayer p, float gain, float trailUnits, float nearestUnits, int kills)
        {
            if (!p.IsSubject) return;
            S.loops++;
            Add(sim.Time, $"loop_closed gain={gain:0.00} trail={trailUnits:0.0} nearest_rival={nearestUnits:0.0}");
            if (gain > S.largestGain) { S.largestGain = gain; S.largestGainTime = sim.Time; }
            if (nearestUnits <= cfg.closeCallRadius)
            {
                S.closeCalls++;
                Add(sim.Time, $"close_call distance={nearestUnits:0.0} trail={trailUnits:0.0}");
                Event(sim.Time);
            }
            else if (gain >= cfg.minEventGain) Event(sim.Time);
        }

        public void Kill(RoundSim sim, SimPlayer killer, SimPlayer victim)
        {
            Add(sim.Time, $"kill killer={killer.Name} victim={victim.Name} in_loop={killer.KillsThisLoop}");
            if (killer.IsSubject) { S.kills++; Event(sim.Time); }
            if (victim.IsSubject && chaseStarted.TryGetValue(killer, out float t) && sim.Time - t < 8f) S.chaseKills++;
        }

        public void Death(RoundSim sim, SimPlayer p, string cause, SimPlayer killer)
        {
            if (!p.IsSubject) return;
            S.deathCause = cause;
            S.landLost += lastShare;
            if (sim.Time <= cfg.earlyWindowSeconds && !revivedOnce) S.earlyDeath = true;
            if (revivedOnce) S.afterRevive = "death";
            Add(sim.Time, $"death cause={cause} land_lost={lastShare:0.0} by={(killer != null ? killer.Name : "-")}");
        }

        public void Chase(RoundSim sim, SimPlayer bot, SimPlayer target)
        {
            if (!target.IsSubject) return;
            S.chases++;
            chaseStarted[bot] = sim.Time;
            Add(sim.Time, $"chase_started bot={bot.Name}");
        }

        public void LeadChanged(RoundSim sim, SimPlayer top)
        {
            S.leadChanges++;
            bool wasLeading = subjectLeads;
            subjectLeads = top.IsSubject;
            if (subjectLeads && !wasLeading) S.lowestShareBeforeFinalLead = minShareSoFar < 999f ? minShareSoFar : 0f;
            Add(sim.Time, $"lead_change leader={top.Name}");
            Event(sim.Time);
        }

        public void ReviveOffered() { S.reviveOffered = true; Add(0, "revive_offered"); }

        public void ReviveTaken(bool taken)
        {
            S.reviveTaken |= taken;
            if (taken) { revivedOnce = true; S.afterRevive = "playing"; }
            Add(0, taken ? "revive_taken" : "revive_declined");
        }

        public void End(RoundSim sim, GameResult r)
        {
            float min = Mathf.Max(1f / 60f, r.Duration / 60f);
            S.endedBy = r.EndedBy; S.won = r.Won; S.reached100 = r.Reached100; S.abandoned = r.Abandoned;
            S.shareEnd = r.FinalShare; S.bestShare = r.BestShare; S.duration = r.Duration;
            S.closeCallsPerMinute = S.closeCalls / min;
            S.chasesPerMinute = S.chases / min;
            S.eventsPerMinute = S.events / min;
            S.longestQuietGap = Mathf.Max(S.longestQuietGap, r.Duration - lastEventTime);
            S.wonFromBehind = r.Won && subjectLeads && S.leadChanges > 0 && S.lowestShareBeforeFinalLead < 5f;
            if (revivedOnce && S.afterRevive == "playing") S.afterRevive = r.Won ? "win" : r.EndedBy;
            r.GameId = S.gameId;
            Add(r.Duration, $"round_ended by={r.EndedBy} won={r.Won} share={r.FinalShare:0.0}");
            MetricsStore.Write(S, Log);
            if (!S.simulation)
            {
                Svc.Analytics.Log("round_ended", "mode", S.mode, "level", S.level, "by", S.endedBy, "share", Mathf.RoundToInt(S.shareEnd),
                    "close_calls", S.closeCalls, "lead_changes", S.leadChanges, "largest_gain", S.largestGain.ToString("0.0"));
                if (S.reached100 && S.firstTry) Svc.Analytics.Log("first_try_100", "level", S.level);
            }
        }
    }

    /// <summary>Saves game summaries (CSV + JSON lines) and reads them back for the dashboard. Simulation games go to their own files.</summary>
    public static class MetricsStore
    {
        public static string Folder => Path.Combine(Application.persistentDataPath, "metrics");
        public static List<string> LastLog = new List<string>();
        public static GameSummary LastSummary;

        private static readonly string[] Columns =
        {
            "gameId", "time", "mode", "level", "tryNumber", "firstTry", "buildVersion", "profileId", "feedbackVariant", "abGroup",
            "won", "reached100", "endedBy", "shareEnd", "bestShare", "duration", "abandoned",
            "peakFreeDensity", "shareAtPeakDensity", "spawnDistance", "earlyDeath", "chases", "chasesPerMinute", "chaseKills", "roundTimer",
            "deathCause", "landLost", "reviveOffered", "reviveTaken", "afterRevive",
            "closeCalls", "closeCallsPerMinute", "largestGain", "largestGainTime", "leadChanges", "lowestShareBeforeFinalLead", "leadTime",
            "wonFromBehind", "kills", "loops", "events", "eventsPerMinute", "longestQuietGap",
        };

        public static string CsvPath(bool sim) => Path.Combine(Folder, sim ? "simulation_games.csv" : "games.csv");

        public static void Write(GameSummary s, List<string> log)
        {
            LastSummary = s;
            LastLog = new List<string>(log);
            try
            {
                Directory.CreateDirectory(Folder);
                string csv = CsvPath(s.simulation);
                bool head = !File.Exists(csv);
                var sb = new StringBuilder();
                if (head) sb.AppendLine(string.Join(",", Columns));
                var json = JsonUtility.ToJson(s);
                var values = new List<string>();
                foreach (var c in Columns) values.Add(Field(json, c));
                sb.AppendLine(string.Join(",", values));
                File.AppendAllText(csv, sb.ToString());
                File.AppendAllText(Path.Combine(Folder, s.simulation ? "simulation_games.jsonl" : "games.jsonl"), json + "\n");
                if (!s.simulation) File.WriteAllLines(Path.Combine(Folder, "last_game_log.txt"), log);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Territory.io V2 metrics: could not write (" + e.Message + ")");
            }
        }

        private static string Field(string json, string key)
        {
            string k = "\"" + key + "\":";
            int i = json.IndexOf(k, StringComparison.Ordinal);
            if (i < 0) return "";
            i += k.Length;
            int j = i;
            if (j < json.Length && json[j] == '"') { j = json.IndexOf('"', i + 1); return json.Substring(i + 1, j - i - 1).Replace(",", ";"); }
            while (j < json.Length && json[j] != ',' && json[j] != '}') j++;
            return json.Substring(i, j - i);
        }

        public static List<GameSummary> ReadAll(bool sim)
        {
            var list = new List<GameSummary>();
            string path = Path.Combine(Folder, sim ? "simulation_games.jsonl" : "games.jsonl");
            if (!File.Exists(path)) return list;
            foreach (var line in File.ReadAllLines(path))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                try { list.Add(JsonUtility.FromJson<GameSummary>(line)); } catch { }
            }
            return list;
        }

        /// <summary>The dashboard: key numbers per progression step (PRD 10: win rate, first-try 100%, close calls, largest gain, lead changes).</summary>
        public static string Dashboard(bool sim)
        {
            var all = ReadAll(sim);
            if (all.Count == 0) return sim ? "No simulation games yet." : "No games recorded yet.";
            var groups = new SortedDictionary<string, List<GameSummary>>();
            foreach (var g in all)
            {
                string key = g.mode + " / " + (string.IsNullOrEmpty(g.profileId) ? "-" : g.profileId);
                if (!groups.ContainsKey(key)) groups[key] = new List<GameSummary>();
                groups[key].Add(g);
            }
            var sb = new StringBuilder();
            sb.AppendLine(sim ? "<b>Bot simulation</b>" : "<b>Your games</b>");
            foreach (var kv in groups)
            {
                var l = kv.Value;
                int n = l.Count, wins = 0, first = 0, firstWins = 0, early = 0;
                float cc = 0, gain = 0, lead = 0, epm = 0, gap = 0;
                foreach (var g in l)
                {
                    if (g.won || g.reached100) wins++;
                    if (g.firstTry) { first++; if (g.reached100) firstWins++; }
                    if (g.earlyDeath) early++;
                    cc += g.closeCalls; gain += g.largestGain; lead += g.leadChanges; epm += g.eventsPerMinute; gap += g.longestQuietGap;
                }
                sb.AppendLine($"<b>{kv.Key}</b>  games {n}");
                sb.AppendLine($"  win {100f * wins / n:0}%   first-try 100% {(first > 0 ? (100f * firstWins / first).ToString("0") + "%" : "-")}   early deaths {100f * early / n:0}%");
                sb.AppendLine($"  close calls {cc / n:0.0}   largest gain {gain / n:0.0}%   lead changes {lead / n:0.0}");
                sb.AppendLine($"  events/min {epm / n:0.0}   longest quiet {gap / n:0}s{(gap / n > 30 ? "  <color=#D9473B>PACING?</color>" : "")}");
            }
            sb.AppendLine($"\nFiles: {Folder}");
            return sb.ToString();
        }
    }
}
