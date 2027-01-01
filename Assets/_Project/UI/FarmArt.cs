using System;
using System.Collections.Generic;
using UnityEngine;

namespace TerritoryIO.V2
{
    /// <summary>
    /// The lobby farm's drawings (PRD lobby 5.2, "similar in spirit to the Hay Day meta"): grass and wild
    /// ground tiles, ploughed fields, a barn, a farmhouse, a silo, trees, bushes, rocks, fog and crops.
    /// Everything is drawn in code, in layers with a dark outline, like the rest of the version 2 art, so the
    /// game needs no image files. Put a sprite with the same name in Resources/Farm/ to replace one with real art.
    /// </summary>
    public static class FarmArt
    {
        /// <summary>Iso tile size in lobby pixels (a diamond twice as wide as it is tall, like a farm seen from above at an angle).</summary>
        public const float TileW = 260f, TileH = 150f;

        private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        // a small fixed palette for the farm drawings (the colours that are game tokens come from Theme)
        private static readonly Color Ink = new Color(0.27f, 0.13f, 0.04f);
        private static readonly Color Soil = new Color(0.78f, 0.46f, 0.20f), SoilDark = new Color(0.58f, 0.31f, 0.11f);
        private static readonly Color Trunk = new Color(0.55f, 0.35f, 0.17f);
        private static readonly Color Leaf = new Color(0.27f, 0.80f, 0.20f), LeafDark = new Color(0.10f, 0.60f, 0.18f), LeafLight = new Color(0.62f, 0.95f, 0.28f);
        private static readonly Color Pine = new Color(0.05f, 0.56f, 0.36f), PineLight = new Color(0.16f, 0.72f, 0.42f);
        private static readonly Color Stone = new Color(0.66f, 0.66f, 0.64f), StoneDark = new Color(0.50f, 0.50f, 0.50f);
        private static readonly Color Red = new Color(0.97f, 0.24f, 0.18f), RedDark = new Color(0.72f, 0.12f, 0.12f);
        private static readonly Color Trim = new Color(1f, 0.97f, 0.90f);
        private static readonly Color Wall = new Color(1f, 0.93f, 0.70f), Roof = new Color(0.10f, 0.66f, 0.72f), RoofDark = new Color(0.06f, 0.48f, 0.56f);
        private static readonly Color Glass = new Color(0.50f, 0.87f, 1f), Door = new Color(0.62f, 0.38f, 0.18f);
        private static readonly Color Metal = new Color(0.84f, 0.85f, 0.86f), MetalDark = new Color(0.62f, 0.64f, 0.66f);
        private static readonly Color Sand = new Color(1f, 0.86f, 0.52f);

        /// <summary>One layer: a shape and its colour at each point (u, v from -1 to 1, v up).</summary>
        private struct Layer
        {
            public Func<float, float, bool> In;
            public Func<float, float, Color> Paint;
            public Layer(Func<float, float, bool> f, Color c) { In = f; Paint = (u, v) => c; }
            public Layer(Func<float, float, bool> f, Func<float, float, Color> p) { In = f; Paint = p; }
        }

        /// <summary>A farm drawing as a sprite. tint is used by the crop drawings ("plant", "sprout") only.</summary>
        public static Sprite Get(string name, Color tint = default)
        {
            string key = name + ColorUtility.ToHtmlStringRGB(tint);
            if (cache.TryGetValue(key, out var s) && s != null) return s;
            var art = Resources.Load<Sprite>("Farm/" + name);
            if (art != null) return cache[key] = art;
            var px = Pixels(name, tint, out int w, out int h, out Vector2 pivot);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply(true, false); // stays readable: tiles use alpha hit testing so taps follow the diamond
            s = Sprite.Create(tex, new Rect(0, 0, w, h), pivot, name == "fog" ? 100f : 100f * Detail);
            s.name = name;
            return cache[key] = s;
        }

        /// <summary>Drawings are made this many times larger than they show, so they stay sharp on big phones (the soft fog is not).</summary>
        private const float Detail = 1.5f;

        /// <summary>The size of a drawing in lobby pixels.</summary>
        public static Vector2 ShownSize(Sprite s) => new Vector2(s.rect.width, s.rect.height) * (100f / s.pixelsPerUnit);

        /// <summary>The pivot of a drawing: ground tiles in the middle, things that stand on the ground at their foot.</summary>
        public static Vector2 Pivot(string name) => IsGround(name) ? new Vector2(0.5f, 0.5f) : new Vector2(0.5f, 0.04f);

        /// <summary>Is there a drawn picture of this produce ("produce_corn"...)?</summary>
        public static bool HasProduce(string crop) => Array.IndexOf(ProduceNames, crop) >= 0;
        private static readonly string[] ProduceNames = { "corn", "wheat", "tomato", "potato", "carrot", "pumpkin" };

        private static bool IsGround(string name) => name == "grass" || name == "wild" || name == "soil" || name == "yard" || name == "island" || name == "fog";

        /// <summary>Pure pixel work (no Unity objects), so it can be checked outside Unity.</summary>
        public static Color32[] Pixels(string name, Color tint, out int w, out int h, out Vector2 pivot)
        {
            pivot = Pivot(name);
            int outlinePx = 3;
            Layer[] layers;
            w = 200; h = 200;
            switch (name)
            {
                case "grass":
                    w = 260; h = 150; outlinePx = 0;
                    layers = new[] { new Layer(Diamond(0.995f), (u, v) => Grassy(u, v, Theme.Grass, 0)) };
                    break;
                case "wild":
                    w = 260; h = 150; outlinePx = 0;
                    layers = new[] { new Layer(Diamond(0.995f), (u, v) => Grassy(u, v, Color.Lerp(Theme.GrassDark, Theme.Grass, 0.35f), 1)) };
                    break;
                case "yard":
                    w = 260; h = 150; outlinePx = 0;
                    layers = new[] { new Layer(Diamond(0.995f), (u, v) => Color.Lerp(Sand, Soil, Noise(u * 9f, v * 9f, 3) * 0.25f)) };
                    break;
                case "island":
                    w = 260; h = 150; outlinePx = 0;
                    layers = new[] { new Layer(Diamond(0.995f), Sand) };
                    break;
                case "soil":
                    w = 260; h = 150; outlinePx = 3;
                    layers = new[]
                    {
                        new Layer(Diamond(0.80f), (u, v) =>
                        {
                            float t = Mathf.Repeat((u + v) * 3.2f, 1f);           // furrows run along one side of the diamond
                            var c = t < 0.42f ? SoilDark : Soil;
                            return Color.Lerp(c, Color.white, v > 0 ? 0.05f : 0f);
                        }),
                    };
                    break;
                case "fog":
                    return Fog(out w, out h);
                case "barn":
                    w = 240; h = 240;
                    layers = new[]
                    {
                        new Layer(Poly(-0.86f, 0.18f, -0.62f, 0.62f, 0f, 0.92f, 0.62f, 0.62f, 0.86f, 0.18f), Trim),
                        new Layer(Poly(-0.76f, 0.2f, -0.56f, 0.57f, 0f, 0.82f, 0.56f, 0.57f, 0.76f, 0.2f), (u, v) => Shade(RedDark, v, 0.2f, 0.9f)),
                        new Layer((u, v) => Box(u, v, -0.72f, -0.95f, 0.72f, 0.22f), (u, v) => Mathf.Repeat(u * 6f, 1f) < 0.08f ? RedDark : Shade(Red, v, -0.95f, 0.22f)),
                        new Layer((u, v) => Box(u, v, -0.17f, 0.3f, 0.17f, 0.58f), Trim),
                        new Layer((u, v) => Box(u, v, -0.11f, 0.35f, 0.11f, 0.53f), Ink),
                        new Layer((u, v) => Box(u, v, -0.38f, -0.95f, 0.38f, -0.12f), Trim),
                        new Layer((u, v) => Box(u, v, -0.31f, -0.95f, 0.31f, -0.19f) && !Cross(u, v - (-0.57f), 0.31f, 0.38f), RedDark),
                    };
                    break;
                case "house":
                    w = 220; h = 220;
                    layers = new[]
                    {
                        new Layer((u, v) => Box(u, v, 0.3f, 0.35f, 0.5f, 0.9f), (u, v) => Shade(Red, v, 0.35f, 0.9f)),
                        new Layer(Poly(-0.9f, 0.12f, 0f, 0.82f, 0.9f, 0.12f), (u, v) => Mathf.Repeat(v * 9f, 1f) < 0.15f ? RoofDark : Roof),
                        new Layer((u, v) => Box(u, v, -0.7f, -0.95f, 0.7f, 0.14f), (u, v) => Shade(Wall, v, -0.95f, 0.14f)),
                        new Layer((u, v) => Box(u, v, -0.17f, -0.95f, 0.17f, -0.3f), Door),
                        new Layer((u, v) => Box(u, v, -0.58f, -0.55f, -0.28f, -0.2f), Trim),
                        new Layer((u, v) => Box(u, v, -0.54f, -0.51f, -0.32f, -0.24f) && Mathf.Abs(u + 0.43f) > 0.02f, Glass),
                        new Layer((u, v) => Box(u, v, 0.28f, -0.55f, 0.58f, -0.2f), Trim),
                        new Layer((u, v) => Box(u, v, 0.32f, -0.51f, 0.54f, -0.24f) && Mathf.Abs(u - 0.43f) > 0.02f, Glass),
                    };
                    break;
                case "silo":
                    w = 140; h = 260;
                    layers = new[]
                    {
                        new Layer((u, v) => Circle(u, v - 0.42f, 2.4f, 0.36f) && v >= 0.42f, (u, v) => Shade(Red, v, 0.42f, 0.8f)),
                        new Layer((u, v) => Box(u, v, -0.86f, -0.95f, 0.86f, 0.43f), (u, v) =>
                        {
                            var c = Mathf.Repeat(v * 5f, 1f) < 0.1f ? MetalDark : Metal;
                            return Color.Lerp(c, MetalDark, Mathf.Abs(u) * 0.6f);
                        }),
                    };
                    break;
                case "tree":
                    w = 180; h = 220;
                    layers = new[]
                    {
                        new Layer((u, v) => Box(u, v, -0.13f, -0.96f, 0.13f, -0.2f), Trunk),
                        new Layer((u, v) => Circle(u, v - 0.2f, 1f, 0.68f) || Circle(u + 0.45f, v + 0.1f, 1f, 0.5f) || Circle(u - 0.45f, v + 0.1f, 1f, 0.5f) || Circle(u, v - 0.55f, 1f, 0.45f),
                            (u, v) => LeafShade(u, v)),
                    };
                    break;
                case "pine":
                    w = 150; h = 240;
                    layers = new[]
                    {
                        new Layer((u, v) => Box(u, v, -0.12f, -0.96f, 0.12f, -0.6f), Trunk),
                        new Layer((u, v) => Tri(u, v, -0.7f, 0.95f, 0.9f) || Tri(u, v, -0.25f, 0.8f, 0.95f) || Tri(u, v, 0.2f, 0.62f, 0.98f),
                            (u, v) => u < -0.1f ? PineLight : Pine),
                    };
                    break;
                case "bush":
                    w = 160; h = 110;
                    layers = new[]
                    {
                        new Layer((u, v) => Circle(u + 0.42f, v + 0.25f, 1f, 0.55f) || Circle(u - 0.42f, v + 0.25f, 1f, 0.55f) || Circle(u, v - 0.05f, 1f, 0.65f), (u, v) => LeafShade(u, v)),
                    };
                    break;
                case "rock":
                    w = 140; h = 100;
                    layers = new[]
                    {
                        new Layer((u, v) => Circle(u, v + 0.15f, 0.9f, 0.8f) && v < 0.75f, (u, v) => u + v > 0.2f ? Stone : StoneDark),
                    };
                    break;
                case "sign":
                    w = 120; h = 150;
                    layers = new[]
                    {
                        new Layer((u, v) => Box(u, v, -0.1f, -0.96f, 0.1f, 0f), Theme.WoodDark),
                        new Layer((u, v) => Box(u, v, -0.85f, -0.2f, 0.85f, 0.75f), (u, v) => Mathf.Repeat(v * 3.3f, 1f) < 0.07f ? Theme.WoodDark : Theme.Wood),
                        new Layer((u, v) => Box(u, v, -0.28f, 0.0f, 0.28f, 0.3f) || (Circle(u, v - 0.32f, 1f, 0.2f) && !Circle(u, v - 0.32f, 1f, 0.1f) && v > 0.3f), Ink),
                    };
                    break;
                case "sprout":
                    w = 90; h = 90;
                    layers = new[]
                    {
                        new Layer((u, v) => Box(u, v, -0.06f, -0.95f, 0.06f, -0.1f), LeafDark),
                        new Layer((u, v) => Circle(u + 0.32f, v - 0.05f, 1f, 0.36f) || Circle(u - 0.32f, v - 0.15f, 1f, 0.33f), Leaf),
                    };
                    break;
                case "plant":
                    w = 110; h = 150;
                    {
                        var head = tint.a > 0 ? tint : Theme.Wheat;
                        layers = new[]
                        {
                            new Layer((u, v) => Box(u, v, -0.07f, -0.96f, 0.07f, 0.2f), LeafDark),
                            new Layer((u, v) => Circle(u + 0.42f, v + 0.45f, 1f, 0.36f) || Circle(u - 0.42f, v + 0.6f, 1f, 0.34f), Leaf),
                            new Layer((u, v) => Circle(u, v - 0.45f, 0.62f, 0.42f), (u, v) => Color.Lerp(head, Color.white, u < -0.1f && v > 0.5f ? 0.35f : 0f)),
                        };
                    }
                    break;
                case "produce_corn":
                    layers = new[]
                    {
                        new Layer((u, v) => Circle(u, v - 0.12f, 0.52f, 0.84f), (u, v) =>
                        {
                            float ku = Mathf.Repeat(u * 4.6f + 0.5f, 1f) - 0.5f, kv = Mathf.Repeat(v * 5.5f, 1f) - 0.5f;
                            return ku * ku + kv * kv < 0.17f ? Color.Lerp(tint, Color.white, u < 0f ? 0.4f : 0.15f) : Color.Lerp(tint, Red, 0.3f);
                        }),
                        new Layer((u, v) => Leafy(u, v, -1), LeafDark),
                        new Layer((u, v) => Leafy(u, v, 1), Leaf),
                    };
                    break;
                case "produce_wheat":
                    layers = new[]
                    {
                        new Layer((u, v) => Mathf.Abs(u) < 0.06f && v > -0.96f && v < 0.6f, SoilDark),
                        new Layer((u, v) => Circle(u + 0.3f - (v + 0.6f) * 0.5f, v + 0.6f, 0.45f, 0.3f), LeafDark),
                        new Layer((u, v) => Grain(u, v), (u, v) => Color.Lerp(tint, u < 0f ? Color.white : SoilDark, u < 0f ? 0.25f : 0.15f)),
                    };
                    break;
                case "produce_tomato":
                    layers = new[]
                    {
                        new Layer((u, v) => Circle(u, v + 0.12f, 1.1f, 0.8f), (u, v) => Gloss(tint, u, v)),
                        new Layer((u, v) => StarLeaf(u, v - 0.52f, 0.5f), LeafDark),
                        new Layer((u, v) => Box(u, v, -0.07f, 0.5f, 0.07f, 0.95f), Leaf),
                    };
                    break;
                case "produce_potato":
                    layers = new[]
                    {
                        new Layer((u, v) => Circle(u + v * 0.25f, v - u * 0.25f, 1.35f, 0.66f), (u, v) => Gloss(tint, u, v)),
                        new Layer((u, v) => Circle(u - 0.35f, v - 0.2f, 1.6f, 0.07f) || Circle(u + 0.1f, v + 0.25f, 1.6f, 0.08f) || Circle(u - 0.5f, v + 0.2f, 1.6f, 0.06f) || Circle(u + 0.5f, v + 0.05f, 1.6f, 0.07f), SoilDark),
                    };
                    break;
                case "produce_carrot":
                    layers = new[]
                    {
                        new Layer((u, v) => Circle(u, v - 0.72f, 0.4f, 0.26f) || Circle(u + 0.28f - (v - 0.5f) * 0.1f, v - 0.62f, 0.5f, 0.26f) || Circle(u - 0.28f, v - 0.62f, 0.5f, 0.26f), Leaf),
                        new Layer((u, v) => v <= 0.42f && v >= -0.96f && Mathf.Abs(u) <= 0.5f * Mathf.Pow((v + 0.96f) / 1.38f, 0.6f), (u, v) =>
                            Mathf.Repeat(v * 2.6f + (u > 0f ? 0.5f : 0f), 1f) < 0.12f && Mathf.Abs(u) > 0.12f ? Color.Lerp(tint, SoilDark, 0.5f) : Gloss(tint, u, v)),
                    };
                    break;
                case "produce_pumpkin":
                    layers = new[]
                    {
                        new Layer((u, v) => Box(u, v, -0.1f, 0.4f, 0.12f, 0.92f), LeafDark),
                        new Layer((u, v) => Circle(u + 0.5f, v + 0.12f, 0.75f, 0.62f) || Circle(u - 0.5f, v + 0.12f, 0.75f, 0.62f), (u, v) => Color.Lerp(tint, SoilDark, 0.25f)),
                        new Layer((u, v) => Circle(u + 0.28f, v + 0.12f, 0.6f, 0.69f) || Circle(u - 0.28f, v + 0.12f, 0.6f, 0.69f), (u, v) => Color.Lerp(tint, SoilDark, 0.08f)),
                        new Layer((u, v) => Circle(u, v + 0.12f, 0.42f, 0.73f), (u, v) => Color.Lerp(tint, Color.white, u < 0f && v > 0f ? 0.3f : 0.1f)),
                    };
                    break;
                default:
                    w = 64; h = 64;
                    layers = new[] { new Layer((u, v) => Circle(u, v, 1f, 0.8f), Color.magenta) };
                    break;
            }
            w = Mathf.RoundToInt(w * Detail); h = Mathf.RoundToInt(h * Detail);
            return Render(layers, w, h, Mathf.CeilToInt(outlinePx * Detail));
        }

        // ------------------------------------------------------------------ painting
        private static Color32[] Render(Layer[] layers, int w, int h, int outlinePx)
        {
            var px = new Color32[w * h];
            var mask = new bool[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color acc = Color.clear;
                int hits = 0;
                for (int sy = 0; sy < 2; sy++)
                for (int sx = 0; sx < 2; sx++)
                {
                    // u, v from -1 to 1 inside the outline margin
                    float u = ((x + 0.25f + sx * 0.5f) / w * 2f - 1f) * Margin(w, outlinePx);
                    float v = ((y + 0.25f + sy * 0.5f) / h * 2f - 1f) * Margin(h, outlinePx);
                    for (int i = layers.Length - 1; i >= 0; i--)
                    {
                        if (!layers[i].In(u, v)) continue;
                        var c = layers[i].Paint(u, v);
                        c.a = 1f;
                        acc += c * 0.25f;
                        hits++;
                        break;
                    }
                }
                if (hits > 0)
                {
                    float a = hits / 4f;
                    var c = acc / a;
                    c.a = a;
                    px[y * w + x] = c;
                    mask[y * w + x] = hits >= 2;
                }
            }
            if (outlinePx <= 0) return px;
            // outline: the shape grown by a few pixels, behind it
            var grown = new bool[w * h];
            int r2 = outlinePx * outlinePx;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!mask[y * w + x]) continue;
                for (int dy = -outlinePx; dy <= outlinePx; dy++)
                for (int dx = -outlinePx; dx <= outlinePx; dx++)
                {
                    if (dx * dx + dy * dy > r2) continue;
                    int nx = x + dx, ny = y + dy;
                    if (nx >= 0 && ny >= 0 && nx < w && ny < h) grown[ny * w + nx] = true;
                }
            }
            var ink = (Color32)Ink;
            for (int i = 0; i < px.Length; i++)
            {
                if (!grown[i]) continue;
                var c = px[i];
                if (c.a >= 255) continue;
                float a = c.a / 255f;
                var o = Color.Lerp(Ink, (Color)c, a);
                o.a = 1f;
                px[i] = o;
            }
            return px;
        }

        private static float Margin(int size, int outlinePx) => outlinePx <= 0 ? 1f : size / (float)(size - outlinePx * 2 - 2);

        private static Color32[] Fog(out int w, out int h)
        {
            w = 300; h = 180;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w * 2f - 1f, v = y / (float)h * 2f - 1f;
                // soft cloud: puffs, fading at the edges
                float d = Mathf.Min(Mathf.Min(Len(u + 0.4f, v + 0.1f, 0.48f, 0.7f), Len(u - 0.4f, v + 0.1f, 0.48f, 0.7f)), Mathf.Min(Len(u, v - 0.15f, 0.55f, 0.8f), Len(u, v + 0.25f, 0.85f, 0.6f)));
                float a = Mathf.Clamp01((1f - d) * 3f);
                float shade = Mathf.Lerp(0.86f, 1f, Mathf.Clamp01(v + 0.6f));
                px[y * w + x] = new Color(shade, shade, Mathf.Lerp(0.92f, 1f, shade), a * 0.92f);
            }
            return px;
        }

        private static float Len(float u, float v, float rx, float ry) => Mathf.Sqrt(u * u / (rx * rx) + v * v / (ry * ry));

        private static Color Grassy(float u, float v, Color baseColor, int seed)
        {
            float n = Noise(u * 7f, v * 7f, seed);
            var c = Color.Lerp(baseColor, Color.Lerp(baseColor, Color.black, 0.18f), n * 0.5f);
            // little tufts
            float tx = Mathf.Repeat(u * 6f + Mathf.Floor(v * 5f) * 0.37f, 1f), ty = Mathf.Repeat(v * 5f, 1f);
            if (Hash(Mathf.Floor(u * 6f + Mathf.Floor(v * 5f) * 0.37f), Mathf.Floor(v * 5f), seed) > 0.55f && Mathf.Abs(tx - 0.5f) < 0.05f + (0.5f - ty) * 0.1f && ty < 0.45f)
                c = Color.Lerp(baseColor, Color.black, 0.22f);
            // light rim on the top two sides so neighbour tiles read as a soft checkerboard
            if (Mathf.Abs(u) + Mathf.Abs(v) > 0.93f) c = Color.Lerp(c, Color.black, 0.07f);
            return c;
        }

        private static Color LeafShade(float u, float v)
        {
            if (u < -0.15f && v > 0.25f) return LeafLight;
            if (v < -0.3f) return LeafDark;
            return Leaf;
        }

        private static Color Shade(Color c, float v, float v0, float v1)
        {
            float t = Mathf.InverseLerp(v0, v1, v);
            return Color.Lerp(Color.Lerp(c, Color.black, 0.12f), Color.Lerp(c, Color.white, 0.1f), t);
        }

        /// <summary>A lit round body: bright at the top left, darker at the bottom right.</summary>
        private static Color Gloss(Color c, float u, float v)
        {
            if (Circle(u + 0.32f, v - 0.2f, 1.2f, 0.17f)) return Color.Lerp(c, Color.white, 0.55f);
            return Color.Lerp(c, Color.black, Mathf.Clamp01((u - v) * 0.18f));
        }

        // ------------------------------------------------------------------ shapes
        /// <summary>One husk leaf of the corn (side -1 left, 1 right).</summary>
        private static bool Leafy(float u, float v, int side) => Circle(u * side - 0.62f, v + 0.05f, 0.75f, 0.95f) && !Circle(u * side - 0.98f, v - 0.3f, 0.75f, 0.95f) && v < 0.25f || Circle(u - side * 0.2f, v + 0.72f, 1.1f, 0.24f);

        /// <summary>The ear of the wheat: pairs of grains and one on top.</summary>
        private static bool Grain(float u, float v)
        {
            if (Circle(u, v - 0.74f, 0.55f, 0.22f)) return true;
            for (int i = 0; i < 4; i++)
            {
                float y = 0.46f - i * 0.27f, a = Mathf.Abs(u);
                if (Circle(a - 0.24f - (v - y) * 0.5f, v - y, 0.75f, 0.2f)) return true;
            }
            return false;
        }

        /// <summary>The five-pointed green top of a tomato.</summary>
        private static bool StarLeaf(float u, float v, float r)
        {
            float a = Mathf.Atan2(v * 1.7f, u), d = Mathf.Sqrt(u * u + v * v * 2.9f);
            return d <= r * (0.45f + 0.55f * Mathf.Abs(Mathf.Cos(a * 2.5f - Mathf.PI * 0.25f)));
        }

        private static Func<float, float, bool> Diamond(float r) => (u, v) => Mathf.Abs(u) + Mathf.Abs(v) <= r;

        private static bool Box(float u, float v, float x0, float y0, float x1, float y1) => u >= x0 && u <= x1 && v >= y0 && v <= y1;

        private static bool Circle(float u, float v, float sx, float r) => (u / sx) * (u / sx) + v * v <= r * r;

        /// <summary>A triangle with its base at v0, its tip at v1 and the given half width at the base.</summary>
        private static bool Tri(float u, float v, float v0, float v1, float half) => v >= v0 && v <= v1 && Mathf.Abs(u) <= half * (v1 - v) / (v1 - v0);

        /// <summary>The two white bars of an X across a door.</summary>
        private static bool Cross(float u, float v, float hw, float hh) =>
            Mathf.Abs(u) <= hw && Mathf.Abs(v) <= hh && (Mathf.Abs(u / hw - v / hh) < 0.18f || Mathf.Abs(u / hw + v / hh) < 0.18f);

        /// <summary>A convex polygon from x, y pairs, counter-clockwise or clockwise.</summary>
        private static Func<float, float, bool> Poly(params float[] p)
        {
            return (u, v) =>
            {
                int n = p.Length / 2;
                bool pos = false, neg = false;
                for (int i = 0; i < n; i++)
                {
                    float x0 = p[i * 2], y0 = p[i * 2 + 1], x1 = p[(i + 1) % n * 2], y1 = p[(i + 1) % n * 2 + 1];
                    float c = (x1 - x0) * (v - y0) - (y1 - y0) * (u - x0);
                    if (c > 0) pos = true; else if (c < 0) neg = true;
                    if (pos && neg) return false;
                }
                return true;
            };
        }

        private static float Hash(float x, float y, int seed)
        {
            float h = Mathf.Sin(x * 127.1f + y * 311.7f + seed * 74.7f) * 43758.5453f;
            return h - Mathf.Floor(h);
        }

        private static float Noise(float x, float y, int seed)
        {
            float ix = Mathf.Floor(x), iy = Mathf.Floor(y), fx = x - ix, fy = y - iy;
            float a = Hash(ix, iy, seed), b = Hash(ix + 1, iy, seed), c = Hash(ix, iy + 1, seed), d = Hash(ix + 1, iy + 1, seed);
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }
    }
}
