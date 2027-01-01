using System;
using System.Collections.Generic;
using UnityEngine;

namespace TerritoryIO.V2
{
    /// <summary>
    /// Placeholder icons drawn in code (PRD: placeholder art only): flat bright colour with a thick dark outline
    /// and a small highlight, all from the same light direction. Replace with real art later by putting
    /// sprites in Assets/_Project/Resources/Icons/&lt;name&gt;.png (they win over the drawn ones).
    /// </summary>
    public static class Icons
    {
        private const int Size = 144, Shown = 96; // drawn at 1.5 times the size it has in the game: stays sharp on big phones
        private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        private static Sprite rounded, roundedSmall, circle, white;

        public static Sprite Get(string name, Color color)
        {
            string key = name + ColorUtility.ToHtmlStringRGBA(color);
            if (cache.TryGetValue(key, out var s)) return s;
            var art = Resources.Load<Sprite>("Icons/" + name);
            if (art != null) return cache[key] = art;
            Func<float, float, bool> shape = Shape(name);
            Func<float, float, bool> detail = Detail(name);
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[Size * Size];
            Color outline = Theme.Outline;
            float gloss = Theme.Gloss;
            Color hi = Color.Lerp(color, Color.white, 0.45f);
            Color dark = Color.Lerp(color, Theme.Outline, 0.35f);
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                // 2x2 supersampling for soft edges
                Color acc = Color.clear;
                for (int sy = 0; sy < 2; sy++)
                for (int sx = 0; sx < 2; sx++)
                {
                    float u = (x + 0.25f + sx * 0.5f) / Size * 2f - 1f;
                    float v = (y + 0.25f + sy * 0.5f) / Size * 2f - 1f;
                    Color c = Color.clear;
                    if (shape(u / 0.92f, v / 0.92f)) c = outline;
                    if (shape(u / 0.78f, v / 0.78f))
                    {
                        c = v > 0f ? Color.Lerp(color, Color.white, 0.25f * gloss * v) : Color.Lerp(color, color * color, -0.45f * gloss * v); // light from above
                        c.a = color.a;
                        if (v > 0.25f && shape(u / 0.62f, (v - 0.12f) / 0.62f) && !shape(u / 0.62f, (v + 0.05f) / 0.62f)) c = hi; // top highlight
                        if (detail != null && detail(u / 0.78f, v / 0.78f)) c = dark;
                    }
                    acc += c * 0.25f;
                }
                px[y * Size + x] = acc;
            }
            tex.SetPixels32(px);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f * Size / Shown);
            s.name = name;
            return cache[key] = s;
        }

        public static string ForCurrency(Currency c) => c == Currency.Coins ? "coin" : c == Currency.Gems ? "gem" : c == Currency.Fuel ? "fuel" : "star";

        public static Sprite ForReward(Reward r)
        {
            switch (r.type)
            {
                case "Coins": return Get("coin", Theme.CurrencyColor(Currency.Coins));
                case "Gems": return Get("gem", Theme.CurrencyColor(Currency.Gems));
                case "Fuel": return Get("fuel", Theme.CurrencyColor(Currency.Fuel));
                case "Stars": return Get("star", Theme.CurrencyColor(Currency.Stars));
                case "SeasonPoints": return Get("token", Theme.Season);
                case "Produce": return Crop(r.crop);
                default: return Get("circle", Color.white);
            }
        }

        public static Sprite Crop(string id)
        {
            var c = Svc.Config.crops.Get(id);
            if (!string.IsNullOrEmpty(c.icon))
            {
                var art = Resources.Load<Sprite>("Icons/crop_" + c.icon); // your own picture wins
                if (art != null) return art;
                if (FarmArt.HasProduce(c.icon)) return FarmArt.Get("produce_" + c.icon, Theme.Hex(c.color));
            }
            return Get("crop_" + c.silhouette, Theme.Hex(c.color));
        }

        public static string ForEvent(string type)
        {
            switch (type)
            {
                case "Survivor": return "shrink";
                case "TeamBattle": return "banners";
                case "Race": return "arrow";
                case "Maze": return "mazetile";
                case "Tournament": return "trophy";
                default: return "star";
            }
        }

        // ------------------------------------------------------------------ shapes (u, v in -1..1)
        private static bool Circle(float u, float v, float r = 1f) => u * u + v * v <= r * r;

        private static bool Poly(float u, float v, int n, float r, float inner, float rot)
        {
            // star / regular polygon by angle sector
            float a = Mathf.Atan2(v, u) - rot;
            float d = Mathf.Sqrt(u * u + v * v);
            int pts = inner > 0 ? n * 2 : n;
            float step = Mathf.PI * 2f / pts;
            float k = Mathf.Repeat(a, step) / step;
            int idx = Mathf.FloorToInt(Mathf.Repeat(a, Mathf.PI * 2f) / step);
            float r0 = inner > 0 ? ((idx % 2 == 0) ? r : r * inner) : r;
            float r1 = inner > 0 ? ((idx % 2 == 0) ? r * inner : r) : r;
            // distance to the edge between the two corners along this angle
            float a0 = 0, a1 = step;
            Vector2 p0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r0, p1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r1;
            Vector2 dir = new Vector2(Mathf.Cos(k * step), Mathf.Sin(k * step));
            // ray-segment intersection
            Vector2 e = p1 - p0;
            float den = dir.x * e.y - dir.y * e.x;
            if (Mathf.Abs(den) < 1e-5f) return d <= r0;
            float t = (p0.x * e.y - p0.y * e.x) / den;
            return d <= t;
        }

        private static bool Box(float u, float v, float x0, float y0, float x1, float y1) => u >= x0 && u <= x1 && v >= y0 && v <= y1;

        private static Func<float, float, bool> Shape(string name)
        {
            switch (name)
            {
                case "coin": case "circle": case "dot": return (u, v) => Circle(u, v);
                case "gem": return (u, v) => Poly(u, v, 6, 1f, 0, Mathf.PI / 2f) && v < 0.75f;
                case "star": return (u, v) => Poly(u, v, 5, 1f, 0.48f, Mathf.PI / 2f);
                case "token": return (u, v) => Poly(u, v, 6, 1f, 0, 0);
                case "fuel": return (u, v) => Circle(u, v + 0.25f, 0.72f) || (v >= -0.25f && Mathf.Abs(u) <= (1f - v) * 0.5f && v <= 1f);
                case "gear": return (u, v) => Poly(u, v, 10, 1f, 0.78f, 0) && !Circle(u, v, 0.32f);
                case "lock": return (u, v) => Box(u, v, -0.75f, -0.9f, 0.75f, 0.2f) || (Circle(u, v - 0.25f, 0.6f) && !Circle(u, v - 0.25f, 0.36f) && v > 0.1f);
                case "ad": return (u, v) => Box(u, v, -0.95f, -0.7f, 0.95f, 0.7f);
                case "play": return (u, v) => Poly(u, v, 3, 1f, 0, 0);
                case "timer": return (u, v) => Circle(u, v);
                case "store": return (u, v) => Box(u, v, -0.9f, -0.9f, 0.9f, 0.1f) || (v >= 0.1f && v <= 0.8f && Mathf.Abs(u) <= 1f - (v - 0.1f) * 0.15f);
                case "pass": return (u, v) => Box(u, v, -0.95f, -0.45f, 0.95f, 0.45f) && !(Mathf.Abs(u) > 0.7f && Mathf.Abs(v) < 0.45f - (1f - Mathf.Abs(u)) * 1.2f && Mathf.Abs(v) < 0.2f);
                case "crate": return (u, v) => Box(u, v, -0.9f, -0.9f, 0.9f, 0.9f);
                case "trophy": return (u, v) => (Circle(u, v - 0.15f, 0.7f) && v > -0.2f) || Box(u, v, -0.15f, -0.75f, 0.15f, -0.2f) || Box(u, v, -0.55f, -0.98f, 0.55f, -0.72f) || (Circle(u - 0.72f, v - 0.4f, 0.28f) && !Circle(u - 0.72f, v - 0.4f, 0.14f)) || (Circle(u + 0.72f, v - 0.4f, 0.28f) && !Circle(u + 0.72f, v - 0.4f, 0.14f));
                case "crown": return (u, v) => Box(u, v, -0.85f, -0.6f, 0.85f, 0.0f) || (v >= 0f && v <= 0.7f && (Mathf.Abs(u) < 0.2f * (1f - v / 0.7f) || Mathf.Abs(u - 0.7f) < 0.2f * (1f - v / 0.7f) || Mathf.Abs(u + 0.7f) < 0.2f * (1f - v / 0.7f)));
                case "shrink": return (u, v) => Circle(u, v) && !Circle(u, v, 0.78f) || Circle(u, v, 0.45f);
                case "banners": return (u, v) => Mathf.Abs(u - v) < 0.22f || Mathf.Abs(u + v) < 0.22f || Box(u, v, -0.95f, 0.35f, -0.35f, 0.95f) || Box(u, v, 0.35f, 0.35f, 0.95f, 0.95f);
                case "arrow": return (u, v) => (v >= 0f && Mathf.Abs(u) <= (1f - v) * 0.9f) || Box(u, v, -0.35f, -0.95f, 0.35f, 0.05f);
                case "mazetile": return (u, v) => Box(u, v, -0.95f, -0.95f, 0.95f, 0.95f);
                case "flag": return (u, v) => Box(u, v, -0.8f, -0.95f, -0.42f, 0.95f) || (u >= -0.5f && Mathf.Abs(v - 0.35f) <= (0.95f - u) * 0.42f);
                case "home": return (u, v) => Box(u, v, -0.7f, -0.9f, 0.7f, 0.1f) || (v >= 0.1f && Mathf.Abs(u) <= (0.95f - v) * 1.1f);
                case "back": return (u, v) => (u <= 0f && Mathf.Abs(v) <= (u + 1f) * 0.9f) || Box(u, v, -0.1f, -0.32f, 0.9f, 0.32f);
                case "x": return (u, v) => (Mathf.Abs(u - v) < 0.42f || Mathf.Abs(u + v) < 0.42f) && Mathf.Abs(u) < 0.85f && Mathf.Abs(v) < 0.85f;
                case "pause": return (u, v) => Mathf.Abs(v) < 0.85f && Mathf.Abs(u) > 0.18f && Mathf.Abs(u) < 0.72f;
                case "minus": return (u, v) => Box(u, v, -0.9f, -0.3f, 0.9f, 0.3f);
                case "gift": return (u, v) => Box(u, v, -0.85f, -0.9f, 0.85f, 0.35f) || Box(u, v, -0.95f, 0.35f, 0.95f, 0.65f) || Circle(u - 0.3f, v - 0.78f, 0.25f) || Circle(u + 0.3f, v - 0.78f, 0.25f);
                case "plus": return (u, v) => Box(u, v, -0.3f, -0.9f, 0.3f, 0.9f) || Box(u, v, -0.9f, -0.3f, 0.9f, 0.3f);
                case "skull": return (u, v) => Circle(u, v - 0.1f, 0.8f) || Box(u, v, -0.45f, -0.9f, 0.45f, -0.4f);
                case "cloud": return (u, v) => Circle(u + 0.45f, v + 0.1f, 0.5f) || Circle(u - 0.45f, v + 0.1f, 0.5f) || Circle(u, v - 0.2f, 0.6f);
                case "crop_dot": return (u, v) => Circle(u, v);
                case "crop_stripe": return (u, v) => Poly(u, v, 4, 1f, 0, Mathf.PI / 4f) && Mathf.Abs(u) < 0.62f;
                case "crop_cross": return (u, v) => Poly(u, v, 3, 1f, 0, -Mathf.PI / 2f);
                case "crop_diamond": return (u, v) => Circle(u * 0.8f, v, 0.95f) && Circle(u, v * 0.75f, 0.95f);
                case "crop_square": return (u, v) => Box(u, v, -0.82f, -0.82f, 0.82f, 0.82f);
                case "crop_ring": return (u, v) => Circle(u, v - 0.05f, 0.88f) || Box(u, v, -0.12f, 0.75f, 0.12f, 1f);
                default: return (u, v) => Circle(u, v);
            }
        }

        private static Func<float, float, bool> Detail(string name)
        {
            switch (name)
            {
                case "coin": return (u, v) => Circle(u, v, 0.62f) && !Circle(u, v, 0.48f);
                case "gem": return (u, v) => Mathf.Abs(v - 0.3f) < 0.06f || (v < 0.3f && Mathf.Abs(Mathf.Abs(u) - (0.3f - v) * 0.45f) < 0.05f);
                case "ad": return (u, v) => Poly(u * 1.8f + 0.15f, v * 1.8f, 3, 1f, 0, 0);
                case "timer": return (u, v) => (Mathf.Abs(u) < 0.08f && v > -0.05f && v < 0.6f) || (Mathf.Abs(v) < 0.08f && u > -0.05f && u < 0.45f);
                case "store": return (u, v) => v > 0.1f && Mathf.Repeat(u + 1f, 0.5f) < 0.25f;
                case "crate": return (u, v) => Mathf.Abs(v) < 0.08f || Mathf.Abs(u - v) < 0.1f || Mathf.Abs(u) > 0.72f || Mathf.Abs(v) > 0.72f;
                case "mazetile": return (u, v) => (Mathf.Abs(u) > 0.72f && v > -0.4f) || (Mathf.Abs(v + 0.1f) < 0.12f && u > -0.5f) || (Mathf.Abs(u + 0.3f) < 0.12f && v > 0.2f);
                case "gift": return (u, v) => Mathf.Abs(u) < 0.12f;
                case "skull": return (u, v) => Circle(u - 0.32f, v - 0.05f, 0.2f) || Circle(u + 0.32f, v - 0.05f, 0.2f);
                case "crop_stripe": return (u, v) => Mathf.Abs(u) < 0.05f;
                case "crop_dot": return (u, v) => Circle(u - 0.3f, v - 0.25f, 0.13f) || Circle(u + 0.25f, v + 0.2f, 0.13f) || Circle(u + 0.2f, v - 0.35f, 0.11f);
                default: return null;
            }
        }

        // ------------------------------------------------------------------ 9-slice shapes for panels and buttons
        /// <summary>White rounded rectangle, 9-sliced (tint it with Image.color).</summary>
        public static Sprite Rounded => rounded ?? (rounded = MakeRounded(96, 30));
        public static Sprite RoundedSmall => roundedSmall ?? (roundedSmall = MakeRounded(48, 14));
        public static Sprite CircleSprite => circle ?? (circle = MakeRounded(64, 32, false));
        public static Sprite White
        {
            get
            {
                if (white != null) return white;
                var t = new Texture2D(4, 4);
                var p = new Color32[16];
                for (int i = 0; i < 16; i++) p[i] = new Color32(255, 255, 255, 255);
                t.SetPixels32(p); t.Apply();
                return white = Sprite.Create(t, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        private const int Fine = 2; // corners drawn at twice their size: sharp on big phones
        private static Sprite MakeRounded(int size, int radius, bool sliced = true)
        {
            size *= Fine; radius *= Fine;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, radius, size - radius), cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                byte a = (byte)(Mathf.Clamp01(radius - d + 0.5f) * 255);
                px[y * size + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            var border = sliced ? new Vector4(radius, radius, radius, radius) : Vector4.zero;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f * Fine, 0, SpriteMeshType.FullRect, border);
        }
    }
}
