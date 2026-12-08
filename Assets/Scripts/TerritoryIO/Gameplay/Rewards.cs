using System;
using System.Globalization;
using UnityEngine;

namespace TerritoryIO.Gameplay
{
    /// <summary>
    /// The lobby's free coins, saved on the device (PlayerPrefs):
    /// DAILY REWARD: a 7-day calendar, one claim per day; the prize grows each day you come back in a row.
    ///   Miss a day and it starts again from day 1. After day 7 it starts again from day 1.
    /// FREE GIFT: a chest that opens every few hours (giftHours in the back office).
    /// </summary>
    public static class Rewards
    {
        private const string DailyLastKey = "TerritoryIO.Daily.Last";  // date of the last claim, yyyyMMdd
        private const string DailyNextKey = "TerritoryIO.Daily.Next";  // day (0-6) the next claim gives
        private const string GiftNextKey = "TerritoryIO.Gift.Next";    // UTC time the next gift opens

        public const int Days = 7;

        private static DateTime Today => DateTime.Now.Date;

        private static DateTime? LastClaim
        {
            get
            {
                string s = PlayerPrefs.GetString(DailyLastKey, "");
                return DateTime.TryParseExact(s, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime d)
                    ? d : (DateTime?)null;
            }
        }

        /// <summary>True when today's daily reward has not been taken yet.</summary>
        public static bool DailyReady => LastClaim != Today;

        /// <summary>The day (0 = day 1) of the calendar that is "today": ready to claim, or already claimed today.</summary>
        public static int DailyToday
        {
            get
            {
                DateTime? last = LastClaim;
                int next = Mathf.Clamp(PlayerPrefs.GetInt(DailyNextKey, 0), 0, Days - 1);
                if (last == null) return 0;
                if (last == Today) return (next + Days - 1) % Days; // claimed today
                if (last == Today.AddDays(-1)) return next;         // came back the next day: streak goes on
                return 0;                                           // missed a day: start over
            }
        }

        /// <summary>Gives today's coins and returns how many (0 if already claimed today).</summary>
        public static int ClaimDaily(GameSettings s)
        {
            if (!DailyReady) return 0;
            int day = DailyToday;
            int coins = DailyCoins(s, day);
            Progress.AddCoins(coins);
            PlayerPrefs.SetString(DailyLastKey, Today.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
            PlayerPrefs.SetInt(DailyNextKey, (day + 1) % Days);
            PlayerPrefs.Save();
            return coins;
        }

        /// <summary>Coins of calendar day (0 = day 1), from the back office.</summary>
        public static int DailyCoins(GameSettings s, int day)
        {
            switch (day)
            {
                case 0: return s.dailyRewardDay1;
                case 1: return s.dailyRewardDay2;
                case 2: return s.dailyRewardDay3;
                case 3: return s.dailyRewardDay4;
                case 4: return s.dailyRewardDay5;
                case 5: return s.dailyRewardDay6;
                default: return s.dailyRewardDay7;
            }
        }

        /// <summary>Time until the free gift opens (zero or less = ready). The very first gift is ready at once.</summary>
        public static TimeSpan GiftWait
        {
            get
            {
                string s = PlayerPrefs.GetString(GiftNextKey, "");
                if (!long.TryParse(s, out long ticks)) return TimeSpan.Zero;
                TimeSpan wait = new DateTime(ticks, DateTimeKind.Utc) - DateTime.UtcNow;
                // Clock moved far back (or a bad value): don't make the player wait more than a day.
                return wait > TimeSpan.FromDays(1) ? TimeSpan.Zero : wait;
            }
        }

        public static bool GiftReady => GiftWait <= TimeSpan.Zero;

        /// <summary>Opens the gift: gives coins (times the multiplier) and starts the wait for the next one.</summary>
        public static int ClaimGift(GameSettings s, int multiplier)
        {
            if (!GiftReady) return 0;
            int coins = Mathf.Max(0, s.giftCoins) * Mathf.Max(1, multiplier);
            Progress.AddCoins(coins);
            DateTime next = DateTime.UtcNow.AddHours(Mathf.Clamp(s.giftHours, 0.01f, 24f));
            PlayerPrefs.SetString(GiftNextKey, next.Ticks.ToString(CultureInfo.InvariantCulture));
            PlayerPrefs.Save();
            return coins;
        }

        /// <summary>Forgets the daily streak and the gift timer (Settings > Reset progress).</summary>
        public static void Reset()
        {
            PlayerPrefs.DeleteKey(DailyLastKey);
            PlayerPrefs.DeleteKey(DailyNextKey);
            PlayerPrefs.DeleteKey(GiftNextKey);
            PlayerPrefs.Save();
        }
    }
}
