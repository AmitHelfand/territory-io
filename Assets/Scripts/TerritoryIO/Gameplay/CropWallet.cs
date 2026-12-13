using System;
using System.Globalization;
using TerritoryIO.View;
using UnityEngine;

namespace TerritoryIO.Gameplay
{
    /// <summary>
    /// The player's CROP COINS and CROP STARS, one count per crop (wheat, tomato...), saved on the device.
    /// Crop coins: kill an enemy = 1 coin of its crop for every cropPercentPerCoin (4%) of the map it owned.
    /// Crop stars: every cropCoinsPerStar (5) coins of one crop earned in ONE level = 1 star of that crop.
    /// Coins of one crop pay the Challenge Room entry; stars open the Challenge Room; 100 stars in one day
    /// open the Supernova Challenge for that day.
    /// </summary>
    public static class CropWallet
    {
        private const string CoinKey = "TerritoryIO.CropCoins.";
        private const string StarKey = "TerritoryIO.CropStars.";
        private const string TodayKey = "TerritoryIO.CropStars.TodayDate";
        private const string TodayCountKey = "TerritoryIO.CropStars.TodayCount";

        public static int Coins(int crop) => Crops.HasCoins(crop) ? Mathf.Max(0, PlayerPrefs.GetInt(CoinKey + Crops.FileName(crop), 0)) : 0;
        public static int Stars(int crop) => Crops.HasCoins(crop) ? Mathf.Max(0, PlayerPrefs.GetInt(StarKey + Crops.FileName(crop), 0)) : 0;

        public static int TotalStars
        {
            get
            {
                int sum = 0;
                for (int c = 0; c < Crops.CoinCrops; c++) sum += Stars(c);
                return sum;
            }
        }

        private static string Today => DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture);

        /// <summary>Stars earned today (the Supernova Challenge opens at supernovaStarsPerDay).</summary>
        public static int StarsToday => PlayerPrefs.GetString(TodayKey, "") == Today ? PlayerPrefs.GetInt(TodayCountKey, 0) : 0;

        public static void AddCoins(int crop, int amount)
        {
            if (!Crops.HasCoins(crop) || amount == 0) return;
            PlayerPrefs.SetInt(CoinKey + Crops.FileName(crop), Mathf.Max(0, Coins(crop) + amount));
            PlayerPrefs.Save();
        }

        /// <summary>Takes the coins and returns true, or returns false (and takes nothing) if there aren't enough.</summary>
        public static bool TrySpend(int crop, int amount)
        {
            if (Coins(crop) < amount) return false;
            AddCoins(crop, -amount);
            return true;
        }

        public static void AddStars(int crop, int amount)
        {
            if (!Crops.HasCoins(crop) || amount <= 0) return;
            PlayerPrefs.SetInt(StarKey + Crops.FileName(crop), Stars(crop) + amount);
            int today = StarsToday + amount;
            PlayerPrefs.SetString(TodayKey, Today);
            PlayerPrefs.SetInt(TodayCountKey, today);
            PlayerPrefs.Save();
        }

        /// <summary>The crop with the most coins (for the Challenge Room's default choice).</summary>
        public static int RichestCrop()
        {
            int best = 0;
            for (int c = 1; c < Crops.CoinCrops; c++) if (Coins(c) > Coins(best)) best = c;
            return best;
        }

        /// <summary>Forgets all crop coins and stars (Settings > Reset progress).</summary>
        public static void Reset()
        {
            for (int c = 0; c < Crops.CoinCrops; c++)
            {
                PlayerPrefs.DeleteKey(CoinKey + Crops.FileName(c));
                PlayerPrefs.DeleteKey(StarKey + Crops.FileName(c));
            }
            PlayerPrefs.DeleteKey(TodayKey);
            PlayerPrefs.DeleteKey(TodayCountKey);
            PlayerPrefs.Save();
        }
    }
}
