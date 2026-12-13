using TerritoryIO.View;
using UnityEngine;

namespace TerritoryIO.Gameplay
{
    /// <summary>
    /// GameManager part: CROP COINS and CROP STARS.
    /// You kill an enemy = besides its land, 1 coin of its crop for every cropPercentPerCoin (4%) of the map it
    /// owned (tomato with 8% = 2 tomato coins), so big enemies are worth more. Every cropCoinsPerStar (5) coins
    /// of one crop in ONE level = 1 star of that crop. The coins and stars are saved in CropWallet.
    /// The HUD shows this level's crop coins under the gold coins.
    /// </summary>
    public partial class GameManager
    {
        private readonly int[] cropCoinsThisLevel = new int[Crops.CoinCrops];
        private readonly int[] cropStarsThisLevel = new int[Crops.CoinCrops];
        /// <summary>Nitro takes the land BEFORE the kill: the victim's size is kept here for the crop coins.</summary>
        private float victimPercentBeforeNitro = -1f;

        /// <summary>Crop coins of this crop earned in this level (shown in the HUD).</summary>
        public int CropCoinsThisLevel(int crop) => Crops.HasCoins(crop) ? cropCoinsThisLevel[crop] : 0;
        /// <summary>Crop stars of this crop earned in this level.</summary>
        public int CropStarsThisLevel(int crop) => Crops.HasCoins(crop) ? cropStarsThisLevel[crop] : 0;

        /// <summary>A new level (or the same one again): "5 coins in one level" counts from 0.</summary>
        private void ResetCropCount()
        {
            System.Array.Clear(cropCoinsThisLevel, 0, cropCoinsThisLevel.Length);
            System.Array.Clear(cropStarsThisLevel, 0, cropStarsThisLevel.Length);
        }

        /// <summary>Called by Kill(): you killed an enemy that owned `percent` % of the map.</summary>
        private void CropOnKill(Player victim, Player killer, float percent)
        {
            if (killer != Human || victim == Human || Room == RoomKind.Supernova) return;
            if (victimPercentBeforeNitro >= 0f) percent = Mathf.Max(percent, victimPercentBeforeNitro);
            victimPercentBeforeNitro = -1f;
            int coins = Mathf.FloorToInt(percent / Mathf.Max(0.01f, run.cropPercentPerCoin) + 0.0001f);
            if (coins <= 0) return;
            int crop = CropOf(victim.Id);
            GiveCropCoins(crop, coins);
        }

        /// <summary>Adds crop coins (saved at once) and turns every cropCoinsPerStar of them in this level into a star.</summary>
        private void GiveCropCoins(int crop, int coins)
        {
            if (!Crops.HasCoins(crop) || coins <= 0) return;
            CropWallet.AddCoins(crop, coins);
            int per = Mathf.Max(1, run.cropCoinsPerStar);
            int before = cropCoinsThisLevel[crop];
            cropCoinsThisLevel[crop] = before + coins;
            int stars = cropCoinsThisLevel[crop] / per - before / per;
            string name = Crops.Names[crop].ToUpperInvariant();
            if (stars > 0)
            {
                CropWallet.AddStars(crop, stars);
                cropStarsThisLevel[crop] += stars;
                SetNews($"★ {name} STAR!  {(stars > 1 ? $"+{stars} stars" : "+1 star")}   ({per} {Crops.Names[crop].ToLowerInvariant()} coins in one level)", 3.5f);
                VibrateOnPrize();
            }
            else if (!InRoom)
            {
                // Added to the kill news when there is one ("You got Vortex!  ...  +2 TOMATO COINS").
                string line = $"+{coins} {name} {(coins > 1 ? "COINS" : "COIN")}";
                SetNews(News != null && NewsTime == RoundTime ? $"{News}   {line}" : line, 3f);
            }
        }
    }
}
