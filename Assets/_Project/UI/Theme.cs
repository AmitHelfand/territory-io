using System;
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
        public static Color Paper => Hex(T.paper);
        public static Color PaperGreen => Hex(T.paperGreen);
        public static Color PaperGreenDeep => Hex(T.paperGreenDeep);
        public static Color PaperGold => Hex(T.paperGold);
        public static Color PaperTeal => Hex(T.paperTeal);
        public static Color PaperPink => Hex(T.paperPink);
        public static Color PaperOrange => Hex(T.paperOrange);
        public static Color PaperShade => Hex(T.paperShade);
        public static Color GoldText => Hex(T.goldText);
        public static Color Basket => Hex(T.basket);
        public static Color BasketDark => Hex(T.basketDark);
        public static Color FieldLight => Hex(T.fieldLight);
        public static Color FieldDark => Hex(T.fieldDark);
        /// <summary>Blue: navigation and information (timers, charts, the selected tab).</summary>
        public static Color Info => Hex(T.secondary);
        public static Color Premium => Hex(T.premium);
        public static Color AdPurple => Hex(T.ad);
        public static string DisplayFont => T.displayFont;
        public static string BodyFont => T.bodyFont;
        public static float Dim => T.dim;
        public static float Gloss => Mathf.Clamp01(T.gloss);

        // ---- the lands of a round: strong colours, the crops only a faint pattern (Amit, 2027-01-01)
        /// <summary>A darker, richer shade of a colour (not a greyer one).</summary>
        public static Color Deep(Color c, float t) { var d = Color.Lerp(c, c * c * 0.75f, t); d.a = c.a; return d; }
        public static Color32 Land(Color32 player) => Color32.Lerp(player, new Color32(255, 255, 255, 255), 0.1f);
        public static Color32 LandEdge(Color32 player) => Deep(player, 0.75f);
        public static Color32 LandLip(Color32 player) => Color32.Lerp(player, new Color32(255, 255, 255, 255), 0.55f);
        public static TerritoryIO.View.LandStyle LandStyle(int res) => new TerritoryIO.View.LandStyle
        {
            Land = Land, Edge = LandEdge, Lip = LandLip,
            Shader = "TerritoryLandV2", CropStrength = T.landCropStrength,
            Depth = T.landDepth * res, EdgeLine = T.landEdge * res,
        };

        /// <summary>Land colour number i of a round (0 = the player), going round the list when there are more bots.</summary>
        public static Color32 PlayerColor(int i)
        {
            var list = (T.playerColors ?? "").Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            return list.Length == 0 ? (Color32)Info : (Color32)Hex(list[((i % list.Length) + list.Length) % list.Length]);
        }

        /// <summary>The colour of an icon on a button: a currency keeps its own colour everywhere (style guide 2.3), the rest are white.</summary>
        public static Color IconColor(string icon)
        {
            switch (icon)
            {
                case "coin": return CurrencyColor(Currency.Coins);
                case "gem": return CurrencyColor(Currency.Gems);
                case "fuel": return CurrencyColor(Currency.Fuel);
                case "star": return CurrencyColor(Currency.Stars);
                default: return White;
            }
        }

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
