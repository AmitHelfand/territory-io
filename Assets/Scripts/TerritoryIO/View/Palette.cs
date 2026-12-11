using UnityEngine;

namespace TerritoryIO.View
{
    /// <summary>The colours of one kind of map: grass, fence, what lies outside the map.</summary>
    public struct ArenaTheme
    {
        /// <summary>Empty land: a checkerboard of these two colours.</summary>
        public Color32 FloorA, FloorB;
        /// <summary>The map's edge (a fence on the farm, ice in Antarctica).</summary>
        public Color32 Wall;
        /// <summary>Everything outside the map (and the camera background).</summary>
        public Color32 Outside;
    }

    /// <summary>Territory.io colour theme: a bright, happy farm. Every player is a crop (see Crops.cs).</summary>
    public static class Palette
    {
        /// <summary>Normal levels: green grass, wooden fence, blue water around.</summary>
        public static readonly ArenaTheme Farm = new ArenaTheme
        {
            FloorA = new Color32(150, 208, 96, 255),
            FloorB = new Color32(138, 198, 88, 255),
            Wall = new Color32(150, 98, 52, 255),
            Outside = new Color32(110, 190, 235, 255),
        };

        /// <summary>The bonus level: snow and ice, dark sea around.</summary>
        public static readonly ArenaTheme Snow = new ArenaTheme
        {
            FloorA = new Color32(236, 246, 252, 255),
            FloorB = new Color32(220, 236, 248, 255),
            Wall = new Color32(150, 200, 230, 255),
            Outside = new Color32(40, 96, 150, 255),
        };

        /// <summary>The theme of the map being played (GameManager sets it when it builds a map).</summary>
        public static ArenaTheme Current = Farm;

        public static Color32 Background => Current.Outside;
        public static Color32 Wall => Current.Wall;
        public static Color32 EmptyA => Current.FloorA;
        public static Color32 EmptyB => Current.FloorB;
        /// <summary>Dark outline around heads, prizes and icons.</summary>
        public static readonly Color32 HeadOutline = new Color32(40, 30, 24, 255);
        /// <summary>The lobby and menus: a sunny farm green.</summary>
        public static readonly Color32 MenuBackground = new Color32(96, 168, 74, 255);

        /// <summary>Player colours = crop colours (player 1 = corn, then tomato, potato...).</summary>
        public static Color32[] Players => Crops.Colors;

        public static Color32 ForPlayer(int playerId) => Crops.Colors[Crops.ForPlayer(playerId)];

        /// <summary>Land tint: a light, sunny version of the crop colour (the crop pictures are drawn on top).</summary>
        public static Color32 Land(Color32 c) => Color32.Lerp(c, new Color32(255, 250, 230, 255), 0.5f);

        /// <summary>Trail colour: the crop colour itself, so it stands out on the land.</summary>
        public static Color32 TrailColor(Color32 player) => player;

        /// <summary>Trail blended over what is underneath (texture fallback).</summary>
        public static Color32 Trail(Color32 player, Color32 under) => Color32.Lerp(under, player, 0.8f);
    }
}
