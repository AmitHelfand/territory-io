using UnityEngine;

namespace TerritoryIO.Gameplay
{
    /// <summary>
    /// What the player keeps between games, saved on the device (PlayerPrefs):
    /// coins, the level to play next and the highest level reached.
    /// </summary>
    public static class Progress
    {
        private const string CoinsKey = "TerritoryIO.Coins";
        private const string LevelKey = "TerritoryIO.Level";
        private const string UnlockedKey = "TerritoryIO.Unlocked";

        public static int Coins => Mathf.Max(0, PlayerPrefs.GetInt(CoinsKey, 0));

        public static void AddCoins(int amount)
        {
            if (amount == 0) return;
            PlayerPrefs.SetInt(CoinsKey, Mathf.Max(0, Coins + amount));
            PlayerPrefs.Save();
        }

        /// <summary>Takes the coins and returns true, or returns false (and takes nothing) if there aren't enough.</summary>
        public static bool TrySpend(int amount)
        {
            if (Coins < amount) return false;
            AddCoins(-amount);
            return true;
        }

        /// <summary>Index (from 0) of the level to play next.</summary>
        public static int CurrentLevel
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(LevelKey, 0), 0, Unlocked);
            set
            {
                PlayerPrefs.SetInt(LevelKey, Mathf.Clamp(value, 0, LevelPlan.Count - 1));
                PlayerPrefs.Save();
            }
        }

        /// <summary>Highest level index the player may choose on the start screen.</summary>
        public static int Unlocked
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(UnlockedKey, 0), 0, LevelPlan.Count - 1);
            set
            {
                // Never lower the saved value, even if the level list is shorter right now (back office not loaded yet).
                int saved = PlayerPrefs.GetInt(UnlockedKey, 0);
                PlayerPrefs.SetInt(UnlockedKey, Mathf.Clamp(Mathf.Max(value, saved), 0, Mathf.Max(LevelPlan.Count - 1, saved)));
                PlayerPrefs.Save();
            }
        }

        /// <summary>Forgets coins and levels (start screen: Settings > Reset progress).</summary>
        public static void Reset()
        {
            PlayerPrefs.DeleteKey(CoinsKey);
            PlayerPrefs.DeleteKey(LevelKey);
            PlayerPrefs.DeleteKey(UnlockedKey);
            Rewards.Reset();
            DailyChallenges.Reset();
            CropWallet.Reset();
            PlayerPrefs.Save();
        }
    }
}
