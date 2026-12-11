using System;
using System.Globalization;
using UnityEngine;

namespace TerritoryIO.Gameplay
{
    /// <summary>
    /// TODAY'S CHALLENGES, saved on the device (PlayerPrefs). Play at least dailyChallengeMinutes (10) a day,
    /// dailyChallengeDays (3) days in a row, and the challenges open (and stay open while the streak goes on):
    ///   - kill dailyKillsGoal (100) enemies today         = dailyKillsCoins (50)
    ///   - own dailyPercentGoal (80%) of a map in one life  = dailyPercentCoins (50)
    /// Each pays once a day. Miss a day (or play less than 10 minutes) and the streak starts again.
    /// </summary>
    public static class DailyChallenges
    {
        private const string DayKey = "TerritoryIO.DC.Day";             // date of today's counters, yyyyMMdd
        private const string SecondsKey = "TerritoryIO.DC.Seconds";     // seconds played today
        private const string KillsKey = "TerritoryIO.DC.Kills";         // kills today
        private const string KillsDoneKey = "TerritoryIO.DC.KillsDone";
        private const string PercentDoneKey = "TerritoryIO.DC.PercentDone";
        private const string BestKey = "TerritoryIO.DC.Best";           // best one-life % today
        private const string StreakLastKey = "TerritoryIO.DC.StreakLast"; // last day with enough play, yyyyMMdd
        private const string StreakKey = "TerritoryIO.DC.Streak";       // days in a row up to StreakLast

        private static float unsavedSeconds;

        private static DateTime Today => DateTime.Now.Date;
        private static string Stamp(DateTime d) => d.ToString("yyyyMMdd", CultureInfo.InvariantCulture);

        /// <summary>Starts fresh counters when the day changed.</summary>
        private static void EnsureToday()
        {
            string today = Stamp(Today);
            if (PlayerPrefs.GetString(DayKey, "") == today) return;
            PlayerPrefs.SetString(DayKey, today);
            PlayerPrefs.SetFloat(SecondsKey, 0f);
            PlayerPrefs.SetInt(KillsKey, 0);
            PlayerPrefs.SetInt(KillsDoneKey, 0);
            PlayerPrefs.SetInt(PercentDoneKey, 0);
            PlayerPrefs.SetFloat(BestKey, 0f);
            PlayerPrefs.Save();
        }

        /// <summary>Played days in a row (each with enough minutes), counting today or yesterday as the last one.</summary>
        public static int Streak
        {
            get
            {
                string last = PlayerPrefs.GetString(StreakLastKey, "");
                bool alive = last == Stamp(Today) || last == Stamp(Today.AddDays(-1));
                return alive ? PlayerPrefs.GetInt(StreakKey, 0) : 0;
            }
        }

        /// <summary>Today already counts as a played day (enough minutes).</summary>
        public static bool TodayCounted => PlayerPrefs.GetString(StreakLastKey, "") == Stamp(Today);

        /// <summary>The challenges are open today.</summary>
        public static bool Open(GameSettings s) => Streak >= Mathf.Max(1, s.dailyChallengeDays);

        public static float MinutesToday
        {
            get
            {
                EnsureToday();
                return PlayerPrefs.GetFloat(SecondsKey, 0f) / 60f;
            }
        }

        public static int KillsToday
        {
            get
            {
                EnsureToday();
                return PlayerPrefs.GetInt(KillsKey, 0);
            }
        }

        public static float BestToday
        {
            get
            {
                EnsureToday();
                return PlayerPrefs.GetFloat(BestKey, 0f);
            }
        }

        public static bool KillsDone
        {
            get
            {
                EnsureToday();
                return PlayerPrefs.GetInt(KillsDoneKey, 0) == 1;
            }
        }

        public static bool PercentDone
        {
            get
            {
                EnsureToday();
                return PlayerPrefs.GetInt(PercentDoneKey, 0) == 1;
            }
        }

        /// <summary>Adds play time. Returns true at the moment the challenges open (to show it on screen).</summary>
        public static bool AddPlayTime(float seconds, GameSettings s)
        {
            EnsureToday();
            float before = PlayerPrefs.GetFloat(SecondsKey, 0f);
            float after = before + Mathf.Max(0f, seconds);
            PlayerPrefs.SetFloat(SecondsKey, after);
            unsavedSeconds += seconds;
            float need = Mathf.Max(1f, s.dailyChallengeMinutes) * 60f;
            if (TodayCounted || after < need)
            {
                if (unsavedSeconds > 15f) Save();
                return false;
            }

            // Today now counts: the streak goes on (played yesterday) or starts again.
            bool wasOpen = Open(s);
            string last = PlayerPrefs.GetString(StreakLastKey, "");
            int streak = last == Stamp(Today.AddDays(-1)) ? PlayerPrefs.GetInt(StreakKey, 0) + 1 : 1;
            PlayerPrefs.SetString(StreakLastKey, Stamp(Today));
            PlayerPrefs.SetInt(StreakKey, streak);
            Save();
            return !wasOpen && Open(s);
        }

        /// <summary>You killed an enemy. Returns the coins won if this finished the kills challenge, else 0.</summary>
        public static int OnKill(GameSettings s)
        {
            EnsureToday();
            int kills = PlayerPrefs.GetInt(KillsKey, 0) + 1;
            PlayerPrefs.SetInt(KillsKey, kills);
            if (!Open(s) || KillsDone || kills < s.dailyKillsGoal) return 0;
            PlayerPrefs.SetInt(KillsDoneKey, 1);
            Save();
            return Mathf.Max(0, s.dailyKillsCoins);
        }

        /// <summary>Your land in this life is now percent. Returns the coins won if this finished the % challenge, else 0.</summary>
        public static int OnOneLifePercent(float percent, GameSettings s)
        {
            EnsureToday();
            if (percent > PlayerPrefs.GetFloat(BestKey, 0f)) PlayerPrefs.SetFloat(BestKey, percent);
            if (!Open(s) || PercentDone || percent < s.dailyPercentGoal) return 0;
            PlayerPrefs.SetInt(PercentDoneKey, 1);
            Save();
            return Mathf.Max(0, s.dailyPercentCoins);
        }

        private static void Save()
        {
            unsavedSeconds = 0f;
            PlayerPrefs.Save();
        }

        /// <summary>Forgets everything (Settings > Reset progress).</summary>
        public static void Reset()
        {
            foreach (string k in new[] { DayKey, SecondsKey, KillsKey, KillsDoneKey, PercentDoneKey, BestKey, StreakLastKey, StreakKey })
                PlayerPrefs.DeleteKey(k);
            PlayerPrefs.Save();
        }
    }
}
