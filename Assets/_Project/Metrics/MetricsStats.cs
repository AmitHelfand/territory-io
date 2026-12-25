using System;
using System.Collections.Generic;
using UnityEngine;

namespace TerritoryIO.V2
{
    /// <summary>The values of one metric over many games: average, middle value and how they spread.</summary>
    public class Spread
    {
        private readonly List<float> v = new List<float>();
        private bool sorted;

        public void Add(float x) { v.Add(x); sorted = false; }
        public int Count => v.Count;
        public float Average { get { float s = 0; foreach (var x in v) s += x; return v.Count > 0 ? s / v.Count : 0f; } }
        public float Median { get { Sort(); return v.Count == 0 ? 0f : v.Count % 2 == 1 ? v[v.Count / 2] : (v[v.Count / 2 - 1] + v[v.Count / 2]) * 0.5f; } }
        public float Max { get { Sort(); return v.Count > 0 ? v[v.Count - 1] : 0f; } }

        private void Sort() { if (!sorted) { v.Sort(); sorted = true; } }

        /// <summary>How many games fall in each of n equal ranges from 0 to the highest value (for whole numbers, one range covers at least 1).</summary>
        public int[] Histogram(int n, bool whole)
        {
            var bars = new int[n];
            float width = BarWidth(n, whole);
            foreach (var x in v) bars[Mathf.Clamp((int)(x / width), 0, n - 1)]++;
            return bars;
        }

        public float BarWidth(int n, bool whole) => whole ? Mathf.Max(1f, Mathf.Ceil((Max + 1f) / n)) : Mathf.Max(0.1f, Max * 1.0001f / n);
    }

    /// <summary>One row of the dashboard: the games of one progression step with the same difficulty values (PRD 10, EX-13, EX-15, DF-18).</summary>
    public class StepStats
    {
        public string Mode, Profile, Tuning;
        public int Games, Wins, FirstTries, FirstTry100, Accumulated100, Early, Abandoned, QuietGames;
        public int ReviveOffered, ReviveTaken, RevivedWins, FromBehind, Chases, ChaseKills;
        public readonly Spread CloseCalls = new Spread(), Gain = new Spread(), Leads = new Spread(), Events = new Spread(), Quiet = new Spread(),
            Duration = new Spread(), Share = new Spread(), SpawnDistance = new Spread(), PeakDensity = new Spread();
        public readonly SortedDictionary<string, int> EndedBy = new SortedDictionary<string, int>();

        public static float Pct(int part, int of) => of > 0 ? 100f * part / of : 0f;
        public float WinRate => Pct(Wins, Games);
        /// <summary>EX-13: first tries that reach 100% / all first tries.</summary>
        public float FirstTryRate => Pct(FirstTry100, FirstTries);
        /// <summary>EX-15: levels finished by adding up tries / levels started.</summary>
        public float AccumulatedRate => Pct(Accumulated100, FirstTries);
        public float ReviveTakeRate => Pct(ReviveTaken, ReviveOffered);
        public float RevivedWinRate => Pct(RevivedWins, ReviveTaken);

        public static bool IsQuiet(GameSummary g) => g.longestQuietGap >= Svc.Config.metrics.quietGapSeconds;

        private void Add(GameSummary g)
        {
            Games++;
            if (g.won || g.reached100) Wins++;
            if (g.firstTry) FirstTries++;
            if (g.firstTry && g.reached100) FirstTry100++;
            if (g.accumulated100) Accumulated100++;
            if (g.earlyDeath) Early++;
            if (g.abandoned) Abandoned++;
            if (IsQuiet(g)) QuietGames++;
            if (g.reviveOffered) ReviveOffered++;
            if (g.reviveTaken) ReviveTaken++;
            if (g.reviveTaken && g.won) RevivedWins++;
            if (g.wonFromBehind) FromBehind++;
            Chases += g.chases; ChaseKills += g.chaseKills;
            CloseCalls.Add(g.closeCalls); Gain.Add(g.largestGain); Leads.Add(g.leadChanges); Events.Add(g.eventsPerMinute);
            Quiet.Add(g.longestQuietGap); Duration.Add(g.duration); Share.Add(g.bestShare);
            SpawnDistance.Add(g.spawnDistance); PeakDensity.Add(g.peakFreeDensity);
            EndedBy.TryGetValue(g.endedBy, out int n);
            EndedBy[g.endedBy] = n + 1;
        }

        /// <summary>Main mode first, in the order of the difficulty steps; then the other modes.</summary>
        public static List<StepStats> Build(List<GameSummary> games)
        {
            var list = new List<StepStats>();
            foreach (var g in games)
            {
                var s = list.Find(x => x.Mode == g.mode && x.Profile == g.profileId && x.Tuning == g.tuning);
                if (s == null) list.Add(s = new StepStats { Mode = g.mode, Profile = g.profileId, Tuning = g.tuning });
                s.Add(g);
            }
            var order = new Dictionary<StepStats, int>();
            for (int i = 0; i < list.Count; i++)
            {
                int step = Svc.Config.difficulty.profiles.FindIndex(p => p.id == list[i].Profile);
                order[list[i]] = (list[i].Mode == RoundMode.Main.ToString() ? 0 : 1000000) + (step < 0 ? 999 : step) * 1000 + i;
            }
            list.Sort((a, b) => order[a].CompareTo(order[b]));
            return list;
        }
    }

    /// <summary>PRD FB-6: one feedback variant, judged by how much people keep playing.</summary>
    public class VariantStats
    {
        public string Variant;
        public int Games, Replays;
        private readonly HashSet<string> sessions = new HashSet<string>(), players = new HashSet<string>(), cameBack = new HashSet<string>();

        public int Players => players.Count;
        public int Sessions => sessions.Count;
        public float GamesPerSession => Sessions > 0 ? (float)Games / Sessions : 0f;
        public float ReplayRate => StepStats.Pct(Replays, Games);
        /// <summary>Players who played again on a later day.</summary>
        public float ReturnRate => StepStats.Pct(cameBack.Count, Players);

        public static List<VariantStats> Build(List<GameSummary> games)
        {
            var list = new List<VariantStats>();
            foreach (var g in games)
            {
                var v = list.Find(x => x.Variant == g.feedbackVariant);
                if (v == null) list.Add(v = new VariantStats { Variant = g.feedbackVariant });
                v.Games++;
                if (g.replay) v.Replays++;
                v.sessions.Add(g.install + g.sessionId);
                v.players.Add(g.install);
                if (g.dayNumber > 0) v.cameBack.Add(g.install);
            }
            list.Sort((a, b) => string.CompareOrdinal(a.Variant, b.Variant));
            return list;
        }
    }
}
