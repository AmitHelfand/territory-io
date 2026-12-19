using System.Collections.Generic;
using UnityEngine;

namespace TerritoryIO.V2
{
    /// <summary>Colour tokens from the UI theme (V2Config.theme). Screens use these names, never raw colours.</summary>
    public static class Theme
    {
        private static UITheme T => (Svc.Config ?? V2Config.Load()).theme;
        private static readonly Dictionary<string, Color> cache = new Dictionary<string, Color>();

        public static Color Hex(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return Color.magenta;
            if (cache.TryGetValue(hex, out var c)) return c;
            if (!ColorUtility.TryParseHtmlString(hex.StartsWith("#") ? hex : "#" + hex, out c)) c = Color.magenta;
            cache[hex] = c;
            return c;
        }

        public static Color Sky => Hex(T.sky);
        public static Color SkyLight => Hex(T.skyLight);
        public static Color Grass => Hex(T.grass);
        public static Color GrassDark => Hex(T.grassDark);
        public static Color Wheat => Hex(T.wheat);
        public static Color BarnRed => Hex(T.barnRed);
        public static Color Wood => Hex(T.wood);
        public static Color WoodDark => Hex(T.woodDark);
        public static Color Outline => Hex(T.outline);
        public static Color Cream => Hex(T.cream);
        public static Color White => Hex(T.white);
        public static Color Disabled => Hex(T.disabled);
        public static float Dim => T.dim;

        public static Color CurrencyColor(Currency c)
        {
            switch (c)
            {
                case Currency.Coins: return Hex(T.coins);
                case Currency.Gems: return Hex(T.gems);
                case Currency.Fuel: return Hex(T.fuel);
                default: return Hex(T.stars);
            }
        }

        public static Color Season => Hex(T.season);

        public static Color RewardColor(Reward r)
        {
            switch (r.type)
            {
                case "Coins": return CurrencyColor(Currency.Coins);
                case "Gems": return CurrencyColor(Currency.Gems);
                case "Fuel": return CurrencyColor(Currency.Fuel);
                case "Stars": return CurrencyColor(Currency.Stars);
                case "SeasonPoints": return Season;
                case "Produce": return Hex(Svc.Config.crops.Get(r.crop).color);
                default: return White;
            }
        }

        public static Color EventAccent(string type)
        {
            switch (type)
            {
                case "Survivor": return Hex(T.survivor);
                case "TeamBattle": return Hex(T.teamBlue);
                case "Race": return Hex(T.race);
                case "Maze": return Hex(T.maze);
                case "Tournament": return Hex(T.tournament);
                default: return Hex(T.secondary);
            }
        }

        public static Color TeamRed => Hex(T.teamRed);
        public static Color TeamBlue => Hex(T.teamBlue);

        public static void ButtonColors(ButtonStyle s, out Color face, out Color edge)
        {
            switch (s)
            {
                case ButtonStyle.Primary: face = Hex(T.primary); edge = Hex(T.primaryEdge); break;
                case ButtonStyle.Premium: face = Hex(T.premium); edge = Hex(T.premiumEdge); break;
                case ButtonStyle.Danger: face = Hex(T.danger); edge = Hex(T.dangerEdge); break;
                case ButtonStyle.Ad: face = Hex(T.ad); edge = Hex(T.adEdge); break;
                case ButtonStyle.Wood: face = Hex(T.wood); edge = Hex(T.woodDark); break;
                case ButtonStyle.Disabled: face = Hex(T.disabled); edge = Hex(T.disabled) * 0.8f; edge.a = 1; break;
                default: face = Hex(T.secondary); edge = Hex(T.secondaryEdge); break;
            }
        }
    }

    public enum ButtonStyle { Primary, Secondary, Premium, Danger, Ad, Wood, Disabled }
}
