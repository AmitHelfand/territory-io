using System.Collections.Generic;
using UnityEngine;

namespace TerritoryIO.View
{
    /// <summary>The farm look: tractors (one per colour) and the crop pictures (one per crop, all in one atlas).</summary>
    public static partial class SpriteFactory
    {
        /// <summary>Pixels of one crop picture in the atlas.</summary>
        public const int CropPixels = 64;

        private static Texture2D cropAtlas;
        private static Sprite[] cropSprites;
        private static readonly Dictionary<uint, Sprite> tractors = new Dictionary<uint, Sprite>();

        private static readonly Color32 Outline = new Color32(40, 30, 24, 255);
        private static readonly Color32 Leaf = new Color32(70, 170, 60, 255);
        private static readonly Color32 LeafDark = new Color32(40, 120, 40, 255);

        /// <summary>
        /// All crop pictures side by side (Crops.Count × 64 pixels wide, 64 high), with mipmaps.
        /// Each picture sits in the middle of its square with a clear margin, so fields can repeat it.
        /// The land shader tiles it over every player's land.
        /// </summary>
        public static Texture2D CropAtlas
        {
            get
            {
                if (cropAtlas != null) return cropAtlas;
                int n = CropPixels, count = Crops.Count;
                var pixels = new Color32[n * count * n];
                for (int c = 0; c < count; c++)
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    pixels[y * n * count + c * n + x] = CropPixel(c, x + 0.5f, y + 0.5f);
                cropAtlas = new Texture2D(n * count, n, TextureFormat.RGBA32, true)
                {
                    filterMode = FilterMode.Trilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    anisoLevel = 1,
                    name = "CropAtlas"
                };
                cropAtlas.SetPixels32(pixels);
                cropAtlas.Apply(true, true);
                return cropAtlas;
            }
        }

        /// <summary>One crop picture as a sprite, 1 world unit, pivot in the centre (bonus level, lobby).</summary>
        public static Sprite Crop(int crop)
        {
            if (cropSprites == null) cropSprites = new Sprite[Crops.Count];
            crop = ((crop % Crops.Count) + Crops.Count) % Crops.Count;
            if (cropSprites[crop] != null) return cropSprites[crop];
            int n = CropPixels;
            var s = Sprite.Create(CropAtlas, new Rect(crop * n, 0, n, n), new Vector2(0.5f, 0.5f), n, 0, SpriteMeshType.FullRect);
            s.name = Crops.Names[crop];
            cropSprites[crop] = s;
            return s;
        }

        /// <summary>A tractor seen from above, driving RIGHT, painted in the given colour. 1 world unit, pivot in the centre.</summary>
        public static Sprite Tractor(Color32 color)
        {
            uint key = (uint)(color.r << 16 | color.g << 8 | color.b);
            if (tractors.TryGetValue(key, out Sprite cached) && cached != null) return cached;
            const int n = 128;
            var tyre = new Color32(52, 48, 46, 255);
            var tread = new Color32(84, 78, 74, 255);
            Color32 roof = Color32.Lerp(color, new Color32(255, 255, 255, 255), 0.55f);
            Color32 shade = Color32.Lerp(color, new Color32(0, 0, 0, 255), 0.2f);
            var light = new Color32(255, 246, 170, 255);
            var glass = new Color32(150, 215, 240, 255);
            Sprite sprite = Build("Tractor", n, n, (x, y) =>
            {
                // Big wheels at the back (left), small ones at the front (right).
                float rear = Mathf.Min(Box(x, y, 18f, 8f, 54f, 32f), Box(x, y, 18f, 96f, 54f, 120f)) - 4f;
                float front = Mathf.Min(Box(x, y, 80f, 20f, 104f, 36f), Box(x, y, 80f, 92f, 104f, 108f)) - 3f;
                float wheels = Mathf.Min(rear, front);
                // Hood (front, narrow) and the body under the cabin (back, wide).
                float hood = Box(x, y, 56f, 44f, 116f, 84f) - 6f;
                float body = Box(x, y, 20f, 36f, 64f, 92f) - 5f;
                float roofD = Box(x, y, 26f, 42f, 58f, 86f) - 4f;
                float d = Mathf.Min(wheels, Mathf.Min(hood, body));
                Color32 c;
                if (d == wheels)
                    c = Mathf.Repeat(x, 8f) < 3.5f ? tread : tyre; // tread stripes
                else if (roofD < 0f)
                    c = roofD > -4f ? shade : new Vector2(x - 50f, y - 64f).magnitude < 9f ? glass : roof;
                else
                {
                    c = color;
                    if (d == hood && (new Vector2(x - 112f, y - 52f).magnitude < 5f || new Vector2(x - 112f, y - 76f).magnitude < 5f))
                        c = light; // headlights
                    else if (new Vector2(x - 78f, y - 72f).magnitude < 5f) c = Outline; // exhaust pipe
                    else if (d == hood && Mathf.Abs(y - 64f) < 2f && x > 66f) c = shade; // line down the hood
                }
                return Layers(d, 5f, c, Outline);
            });
            tractors[key] = sprite;
            return sprite;
        }

        private static Sprite ring, softDot;

        /// <summary>A thin white ring, 1 world unit across, pivot in the centre (explosion shock wave; tint it).</summary>
        public static Sprite Ring
        {
            get
            {
                if (ring != null) return ring;
                const int n = 128;
                ring = Build("Ring", n, n, (x, y) =>
                {
                    float r = new Vector2(x - 64f, y - 64f).magnitude;
                    float d = Mathf.Abs(r - 58f) - 4f; // a band 8 pixels wide
                    return Fill(d, new Color32(255, 255, 255, 255));
                });
                return ring;
            }
        }

        /// <summary>A soft white disc that fades at its edge, 1 world unit, pivot in the centre (sparks; tint it).</summary>
        public static Sprite SoftDot
        {
            get
            {
                if (softDot != null) return softDot;
                const int n = 32;
                softDot = Build("SoftDot", n, n, (x, y) =>
                {
                    float r = new Vector2(x - 16f, y - 16f).magnitude / 15f;
                    var c = new Color32(255, 255, 255, 255);
                    c.a = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(1f - r * r));
                    return c;
                });
                return softDot;
            }
        }

        // ------------------------------------------------------------------ crop pictures (64 × 64)

        private static Color32 CropPixel(int crop, float x, float y)
        {
            switch (crop)
            {
                case 0: return Corn(x, y);
                case 1: return Round(x, y, 34f, 30f, 17f, Crops.Colors[1], true);   // tomato
                case 2: return Potato(x, y);
                case 3: return Grapes(x, y);
                case 4: return Carrot(x, y);
                case 5: return Olives(x, y);
                case 6: return Strawberry(x, y);
                case 7: return Wheat(x, y);
                case 8: return Sunflower(x, y);
                case 9: return Pumpkin(x, y);
                case 10: return Cauliflower(x, y);
                default: return Watermelon(x, y);
            }
        }

        /// <summary>Signed distance to an ellipse (close enough for drawing), optionally turned by angle degrees.</summary>
        private static float Ellipse(float x, float y, float cx, float cy, float rx, float ry, float angle = 0f)
        {
            float px = x - cx, py = y - cy;
            if (angle != 0f)
            {
                float a = angle * Mathf.Deg2Rad, cs = Mathf.Cos(a), sn = Mathf.Sin(a);
                float rx2 = px * cs + py * sn;
                py = -px * sn + py * cs;
                px = rx2;
            }
            float k = new Vector2(px / rx, py / ry).magnitude;
            return (k - 1f) * Mathf.Min(rx, ry);
        }

        private static Color32 Shine(Color32 c, float x, float y, float cx, float cy, float r)
        {
            // A small light spot up-left: looks round and shiny.
            float s = new Vector2(x - (cx - r * 0.4f), y - (cy + r * 0.4f)).magnitude;
            return s < r * 0.22f ? Color32.Lerp(c, new Color32(255, 255, 255, 255), 0.55f) : c;
        }

        private static Color32 Round(float x, float y, float cx, float cy, float r, Color32 color, bool stem)
        {
            float fruit = new Vector2(x - cx, y - cy).magnitude - r;
            float leaf = stem ? Ellipse(x, y, cx + 5f, cy + r + 2f, 7f, 3.5f, 25f) : 99f;
            float d = Mathf.Min(fruit, leaf);
            Color32 c = d == leaf ? Leaf : Shine(color, x, y, cx, cy, r);
            return Layers(d, 2.5f, c, Outline);
        }

        private static Color32 Corn(float x, float y)
        {
            float ear = Ellipse(x, y, 32f, 36f, 9f, 19f);
            float husk = Mathf.Min(Triangle(x, y, new Vector2(30f, 12f), new Vector2(22f, 40f), new Vector2(14f, 28f)),
                Triangle(x, y, new Vector2(34f, 12f), new Vector2(50f, 28f), new Vector2(42f, 40f)));
            float d = Mathf.Min(ear, husk);
            Color32 c;
            if (d == husk) c = Leaf;
            else
            {
                // Kernels: a grid of lighter dots on the yellow ear.
                bool kernel = Mathf.Repeat(x - 32f, 5f) < 3f && Mathf.Repeat(y, 5f) < 3f;
                c = kernel ? new Color32(255, 230, 110, 255) : Crops.Colors[0];
            }
            return Layers(d, 2.5f, c, Outline);
        }

        private static Color32 Potato(float x, float y)
        {
            float d = Ellipse(x, y, 32f, 31f, 19f, 13f, 20f);
            Color32 c = Crops.Colors[2];
            if (new Vector2(x - 26f, y - 34f).magnitude < 1.8f || new Vector2(x - 38f, y - 31f).magnitude < 1.8f ||
                new Vector2(x - 31f, y - 25f).magnitude < 1.6f)
                c = new Color32(110, 70, 40, 255); // eyes
            return Layers(d, 2.5f, Shine(c, x, y, 32f, 31f, 14f), Outline);
        }

        private static Color32 Grapes(float x, float y)
        {
            // A bunch of round berries (3-2-1 rows) under a leaf.
            Vector2[] berries =
            {
                new Vector2(22f, 40f), new Vector2(32f, 40f), new Vector2(42f, 40f),
                new Vector2(27f, 30f), new Vector2(37f, 30f), new Vector2(32f, 20f)
            };
            float d = 99f;
            Vector2 centre = berries[0];
            foreach (Vector2 b in berries)
            {
                float e = new Vector2(x - b.x, y - b.y).magnitude - 6.5f;
                if (e < d) { d = e; centre = b; }
            }
            float leaf = Ellipse(x, y, 38f, 51f, 8f, 4f, 20f);
            float all = Mathf.Min(d, leaf);
            Color32 c = all == leaf ? Leaf : Shine(Crops.Colors[3], x, y, centre.x, centre.y, 6.5f);
            return Layers(all, 2.5f, c, Outline);
        }

        private static Color32 Carrot(float x, float y)
        {
            float root = Triangle(x, y, new Vector2(32f, 8f), new Vector2(42f, 44f), new Vector2(22f, 44f)) - 2f;
            float leaves = Mathf.Min(Ellipse(x, y, 27f, 52f, 3.5f, 8f, 20f),
                Mathf.Min(Ellipse(x, y, 32f, 54f, 3.5f, 9f), Ellipse(x, y, 37f, 52f, 3.5f, 8f, -20f)));
            float d = Mathf.Min(root, leaves);
            Color32 c = d == leaves ? Leaf
                : Mathf.Repeat(y, 9f) < 1.5f && Mathf.Abs(x - 32f) < 6f ? new Color32(210, 100, 20, 255) : Crops.Colors[4];
            return Layers(d, 2.5f, c, Outline);
        }

        private static Color32 Olives(float x, float y)
        {
            // Two olives on a twig with a long leaf.
            float a = Ellipse(x, y, 24f, 30f, 8f, 11f, 20f);
            float b = Ellipse(x, y, 41f, 28f, 8f, 11f, -20f);
            float leaf = Ellipse(x, y, 33f, 47f, 13f, 3.5f, 10f);
            float d = Mathf.Min(Mathf.Min(a, b), leaf);
            Vector2 centre = d == a ? new Vector2(24f, 30f) : new Vector2(41f, 28f);
            Color32 c = d == leaf ? LeafDark : Shine(Crops.Colors[5], x, y, centre.x, centre.y, 9f);
            return Layers(d, 2.5f, c, Outline);
        }

        private static Color32 Strawberry(float x, float y)
        {
            float berry = Mathf.Min(Triangle(x, y, new Vector2(32f, 10f), new Vector2(50f, 38f), new Vector2(14f, 38f)) - 3f,
                Ellipse(x, y, 32f, 38f, 18f, 9f));
            float leaf = Mathf.Min(Ellipse(x, y, 26f, 48f, 7f, 3f, 20f), Ellipse(x, y, 38f, 48f, 7f, 3f, -20f));
            float d = Mathf.Min(berry, leaf);
            Color32 c = d == leaf ? Leaf
                : Mathf.Repeat(x + (Mathf.Repeat(y, 14f) < 7f ? 3.5f : 0f), 7f) < 1.6f && Mathf.Repeat(y, 7f) < 1.6f
                    ? new Color32(255, 230, 120, 255) : Crops.Colors[6]; // seeds
            return Layers(d, 2.5f, c, Outline);
        }

        private static Color32 Wheat(float x, float y)
        {
            float stalk = Box(x, y, 30.5f, 8f, 33.5f, 30f);
            float d = stalk;
            for (int i = 0; i < 4; i++)
            {
                float gy = 28f + i * 7f;
                d = Mathf.Min(d, Mathf.Min(Ellipse(x, y, 27f, gy, 3.5f, 6f, 30f), Ellipse(x, y, 37f, gy, 3.5f, 6f, -30f)));
            }
            d = Mathf.Min(d, Ellipse(x, y, 32f, 57f, 3.5f, 5.5f));
            Color32 c = d == stalk ? new Color32(170, 140, 70, 255) : Crops.Colors[7];
            return Layers(d, 2.5f, c, Outline);
        }

        private static Color32 Sunflower(float x, float y)
        {
            // Yellow petals round a brown seed centre.
            float r = new Vector2(x - 32f, y - 32f).magnitude;
            float ang = Mathf.Atan2(y - 32f, x - 32f);
            float petals = r - (17f + 4f * Mathf.Cos(ang * 10f));
            float centre = r - 9f;
            Color32 c;
            if (centre <= 0f)
                c = Mathf.Repeat(x + y, 4f) < 1.5f ? new Color32(70, 40, 20, 255) : new Color32(120, 72, 30, 255);
            else
                c = new Color32(255, 200, 30, 255);
            return Layers(petals, 2.5f, c, Outline);
        }

        private static Color32 Pumpkin(float x, float y)
        {
            float body = Ellipse(x, y, 32f, 29f, 20f, 15f);
            float stem = Box(x, y, 30f, 42f, 35f, 50f);
            float d = Mathf.Min(body, stem);
            Color32 c;
            if (d == stem) c = new Color32(110, 90, 40, 255);
            else
            {
                // Darker ribs.
                float rib = Mathf.Abs(Mathf.Repeat(x - 32f + 4f, 8f) - 4f);
                c = rib < 0.9f ? new Color32(150, 60, 10, 255) : Shine(Crops.Colors[9], x, y, 32f, 29f, 15f);
            }
            return Layers(d, 2.5f, c, Outline);
        }

        private static Color32 Cauliflower(float x, float y)
        {
            float d = 99f;
            Vector2[] bumps = { new Vector2(32f, 40f), new Vector2(22f, 34f), new Vector2(42f, 34f), new Vector2(27f, 46f), new Vector2(37f, 46f) };
            foreach (Vector2 b in bumps) d = Mathf.Min(d, new Vector2(x - b.x, y - b.y).magnitude - 9f);
            float leaves = Mathf.Min(Ellipse(x, y, 22f, 24f, 10f, 6f, -30f), Ellipse(x, y, 42f, 24f, 10f, 6f, 30f));
            float all = Mathf.Min(d, leaves);
            Color32 c = all == leaves ? LeafDark : Crops.Colors[10];
            return Layers(all, 2.5f, c, Outline);
        }

        private static Color32 Watermelon(float x, float y)
        {
            float d = Ellipse(x, y, 32f, 31f, 20f, 14f, 15f);
            float a = 15f * Mathf.Deg2Rad;
            float along = (x - 32f) * Mathf.Cos(a) + (y - 31f) * Mathf.Sin(a);
            Color32 c = Mathf.Repeat(along + 100f, 8f) < 3.5f ? new Color32(20, 80, 40, 255) : new Color32(90, 180, 90, 255);
            return Layers(d, 2.5f, c, Outline);
        }
    }
}
