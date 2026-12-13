using UnityEngine;

namespace TerritoryIO.View
{
    /// <summary>
    /// The farm crops. Every player is a tractor and its land is a field of one crop:
    /// you (player 1) grow corn, the enemies grow the others in this order.
    /// The crop's colour is the player's colour (tractor, trail, minimap, leaderboard).
    /// The first 10 crops have CROP COINS (pictures in Assets/Resources/CropCoins, named like the crop):
    /// kill an enemy and you get coins of its crop (GameManager.Crops.cs).
    /// </summary>
    public static class Crops
    {
        public const int Corn = 0;

        public static readonly string[] Names =
        {
            "Corn", "Tomato", "Potato", "Grapes", "Carrot", "Olives",
            "Strawberry", "Wheat", "Sunflower", "Pumpkin", "Cauliflower", "Watermelon"
        };

        public static readonly Color32[] Colors =
        {
            new Color32(255, 204, 40, 255),  // corn: yellow
            new Color32(232, 62, 56, 255),   // tomato: red
            new Color32(176, 122, 72, 255),  // potato: brown
            new Color32(132, 78, 186, 255),  // grapes: purple
            new Color32(255, 136, 30, 255),  // carrot: orange
            new Color32(122, 150, 46, 255),  // olives: olive green
            new Color32(255, 96, 150, 255),  // strawberry: pink
            new Color32(214, 182, 110, 255), // wheat: beige
            new Color32(46, 178, 150, 255),  // sunflower: teal field (so it doesn't look like corn)
            new Color32(196, 84, 20, 255),   // pumpkin: dark orange
            new Color32(236, 232, 214, 255), // cauliflower: cream
            new Color32(36, 128, 72, 255),   // watermelon: dark green
        };

        /// <summary>Crops 0 .. CoinCrops-1 have crop coins and stars.</summary>
        public const int CoinCrops = 10;

        public static int Count => Names.Length;

        public static bool HasCoins(int crop) => crop >= 0 && crop < CoinCrops;

        /// <summary>File name of the crop's coin / star picture ("tomato").</summary>
        public static string FileName(int crop) => Names[((crop % Count) + Count) % Count].ToLowerInvariant();

        /// <summary>The crop of player id (1 = you = corn).</summary>
        public static int ForPlayer(int playerId) => ((playerId - 1) % Count + Count) % Count;
    }
}
