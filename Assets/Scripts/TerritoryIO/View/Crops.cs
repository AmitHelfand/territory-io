using UnityEngine;

namespace TerritoryIO.View
{
    /// <summary>
    /// The farm crops. Every player is a tractor and its land is a field of one crop:
    /// you (player 1) grow corn, the enemies grow the others in this order.
    /// The crop's colour is the player's colour (tractor, trail, minimap, leaderboard).
    /// </summary>
    public static class Crops
    {
        public const int Corn = 0;

        public static readonly string[] Names =
        {
            "Corn", "Tomato", "Potato", "Eggplant", "Carrot", "Blueberry",
            "Strawberry", "Wheat", "Cabbage", "Plum", "Cauliflower", "Watermelon"
        };

        public static readonly Color32[] Colors =
        {
            new Color32(255, 204, 40, 255),  // corn: yellow
            new Color32(232, 62, 56, 255),   // tomato: red
            new Color32(176, 122, 72, 255),  // potato: brown
            new Color32(132, 78, 186, 255),  // eggplant: purple
            new Color32(255, 136, 30, 255),  // carrot: orange
            new Color32(66, 118, 232, 255),  // blueberry: blue
            new Color32(255, 96, 150, 255),  // strawberry: pink
            new Color32(214, 182, 110, 255), // wheat: beige
            new Color32(46, 178, 150, 255),  // cabbage: teal green
            new Color32(186, 52, 128, 255),  // plum: magenta
            new Color32(236, 232, 214, 255), // cauliflower: cream
            new Color32(36, 128, 72, 255),   // watermelon: dark green
        };

        public static int Count => Names.Length;

        /// <summary>The crop of player id (1 = you = corn).</summary>
        public static int ForPlayer(int playerId) => ((playerId - 1) % Count + Count) % Count;
    }
}
