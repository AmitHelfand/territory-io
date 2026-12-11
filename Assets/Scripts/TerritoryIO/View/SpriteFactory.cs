using UnityEngine;

namespace TerritoryIO.View
{
    /// <summary>Generates simple sprites at runtime so the project needs no art assets.</summary>
    public static partial class SpriteFactory
    {
        private static Sprite square;
        private static Sprite crown;
        private static Sprite arrow;

        private static Sprite sword;
        private static Sprite rocket;
        private static Sprite ghost;
        private static Sprite explosion;
        private static Sprite roundedSquare;
        private static Sprite dot;

        // All shapes below are drawn from a "signed distance" (negative inside, positive outside, in
        // texture pixels), so every edge gets exactly one pixel of anti-aliasing and mipmaps keep them
        // smooth when they are drawn small. No jagged stairs at any size.

        /// <summary>A gold arrow pointing RIGHT with a dark outline, 1 world unit, pivot in the centre.</summary>
        public static Sprite Arrow
        {
            get
            {
                if (arrow != null) return arrow;
                const int n = 64;
                var gold = new Color32(255, 204, 51, 255);
                arrow = Build("Arrow", n, n, (x, y) =>
                {
                    // Triangle: tip at the right (x = 58), base at x = 6, half height 26.
                    float d = Triangle(x, y, new Vector2(58f, 32f), new Vector2(6f, 58f), new Vector2(6f, 6f));
                    return Layers(d, 5f, gold, Palette.HeadOutline);
                });
                return arrow;
            }
        }

        /// <summary>A gold crown with a dark outline, 1 world unit wide, pivot in the centre.</summary>
        public static Sprite Crown
        {
            get
            {
                if (crown != null) return crown;
                const int n = 128;
                var gold = new Color32(255, 204, 51, 255);
                var shade = new Color32(214, 150, 20, 255);
                crown = Build("Crown", n, n, (x, y) =>
                {
                    float d = CrownDistance(x, y);
                    // Darker band at the bottom gives it a bit of depth (soft one-pixel step).
                    Color32 body = Color32.Lerp(shade, gold, Mathf.Clamp01(y - 31.5f));
                    return Layers(d, 6f, body, Palette.HeadOutline);
                });
                return crown;
            }
        }

        /// <summary>A silver sword with a gold guard, tilted 45° (tip up-right), 1 world unit, pivot in the centre.</summary>
        public static Sprite Sword
        {
            get
            {
                if (sword != null) return sword;
                const int n = 128;
                var steel = new Color32(222, 230, 242, 255);
                var gold = new Color32(255, 204, 51, 255);
                var grip = new Color32(128, 78, 44, 255);
                sword = Build("Sword", n, n, (x, y) =>
                {
                    Tilt(ref x, ref y, n);
                    float blade = Mathf.Min(Box(x, y, 57f, 44f, 71f, 104f),
                        Triangle(x, y, new Vector2(57f, 104f), new Vector2(71f, 104f), new Vector2(64f, 120f)));
                    float guard = Box(x, y, 40f, 36f, 88f, 46f) - 2f;
                    float handle = Box(x, y, 59f, 14f, 69f, 36f);
                    float pommel = new Vector2(x - 64f, y - 12f).magnitude - 7f;
                    float d = Mathf.Min(Mathf.Min(blade, guard), Mathf.Min(handle, pommel));
                    Color32 body = d == blade ? Color32.Lerp(steel, new Color32(170, 182, 200, 255), Mathf.Clamp01((x - 64f) / 7f))
                        : d == handle ? grip : gold;
                    return Layers(d, 5f, body, Palette.HeadOutline);
                });
                return sword;
            }
        }

        /// <summary>A rocket (nitro), tilted 45° (nose up-right) with a flame, 1 world unit, pivot in the centre.</summary>
        public static Sprite Rocket
        {
            get
            {
                if (rocket != null) return rocket;
                const int n = 128;
                var white = new Color32(238, 240, 246, 255);
                var red = new Color32(235, 64, 80, 255);
                var glass = new Color32(80, 200, 255, 255);
                var flameOuter = new Color32(255, 140, 40, 255);
                var flameInner = new Color32(255, 230, 90, 255);
                rocket = Build("Rocket", n, n, (x, y) =>
                {
                    Tilt(ref x, ref y, n);
                    float body = Box(x, y, 52f, 34f, 76f, 84f) - 4f;
                    float nose = Triangle(x, y, new Vector2(48f, 86f), new Vector2(80f, 86f), new Vector2(64f, 118f));
                    float fins = Mathf.Min(
                        Triangle(x, y, new Vector2(48f, 30f), new Vector2(48f, 60f), new Vector2(30f, 20f)),
                        Triangle(x, y, new Vector2(80f, 30f), new Vector2(98f, 20f), new Vector2(80f, 60f)));
                    float flame = Triangle(x, y, new Vector2(53f, 32f), new Vector2(64f, 4f), new Vector2(75f, 32f));
                    float window = new Vector2(x - 64f, y - 64f).magnitude - 9f;
                    float d = Mathf.Min(Mathf.Min(body, nose), Mathf.Min(fins, flame));
                    Color32 c;
                    if (d == flame) c = Color32.Lerp(flameInner, flameOuter, Mathf.Clamp01((32f - y) / 22f + Mathf.Abs(x - 64f) / 8f - 0.3f));
                    else if (d == body) c = window < -0.5f ? glass : window < 3f ? Palette.HeadOutline : white;
                    else c = red;
                    return Layers(d, 5f, c, Palette.HeadOutline);
                });
                return rocket;
            }
        }

        /// <summary>A pale ghost with a wavy bottom and two dark eyes, 1 world unit, pivot in the centre.</summary>
        public static Sprite Ghost
        {
            get
            {
                if (ghost != null) return ghost;
                const int n = 128;
                var white = new Color32(236, 244, 255, 255);
                var shade = new Color32(178, 206, 240, 255);
                ghost = Build("Ghost", n, n, (x, y) =>
                {
                    // Round head on top of a box, with three bites taken out of the bottom edge.
                    float head = new Vector2(x - 64f, y - 74f).magnitude - 36f;
                    float d = Mathf.Min(head, Box(x, y, 28f, 22f, 100f, 74f));
                    for (int i = 0; i < 3; i++)
                        d = Mathf.Max(d, 12f - new Vector2(x - (40f + 24f * i), y - 16f).magnitude);
                    // Eyes: dark ovals (drawn as colour inside the body).
                    float eyeL = new Vector2((x - 50f) * 1.4f, y - 80f).magnitude - 10f;
                    float eyeR = new Vector2((x - 78f) * 1.4f, y - 80f).magnitude - 10f;
                    float eye = Mathf.Min(eyeL, eyeR);
                    Color32 body = Color32.Lerp(white, shade, Mathf.Clamp01((x - 72f) / 40f));
                    body = Color32.Lerp(Palette.HeadOutline, body, Mathf.Clamp01(eye + 0.5f));
                    return Layers(d, 5f, body, Palette.HeadOutline);
                });
                return ghost;
            }
        }

        /// <summary>An orange and yellow starburst (explosion), 1 world unit, pivot in the centre.</summary>
        public static Sprite Explosion
        {
            get
            {
                if (explosion != null) return explosion;
                const int n = 128;
                var red = new Color32(230, 60, 50, 255);
                var orange = new Color32(255, 145, 40, 255);
                var yellow = new Color32(255, 236, 120, 255);
                explosion = Build("Explosion", n, n, (x, y) =>
                {
                    float dx = x - 64f, dy = y - 64f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Atan2(dy, dx);
                    // Two 10-point stars, the inner one turned half a point, around a hot white core.
                    float s1 = Spike(a, 10, 0f), s2 = Spike(a, 10, 0.5f);
                    float outer = (r - (30f + 30f * s1 * s1)) * 0.6f; // * 0.6: the points are steep, keep the edge soft
                    float inner = r - (18f + 16f * s2 * s2);
                    float core = r - 10f;
                    Color32 c = core < 0f ? Color32.Lerp(new Color32(255, 255, 230, 255), yellow, Mathf.Clamp01(core + 0.5f))
                        : inner < 0f ? Color32.Lerp(yellow, orange, Mathf.Clamp01(inner + 0.5f))
                        : Color32.Lerp(orange, red, Mathf.Clamp01((r - 34f) / 22f));
                    return Layers(outer, 5f, c, Palette.HeadOutline);
                });
                return explosion;
            }
        }

        /// <summary>Triangle wave around the circle: 1 at each of the `points` tips, 0 halfway between them.</summary>
        private static float Spike(float angle, int points, float offset)
        {
            float t = Mathf.Repeat(angle / (2f * Mathf.PI) * points + offset, 1f);
            return 1f - Mathf.Abs(t * 2f - 1f);
        }

        /// <summary>Rotates a pixel position by -45° around the centre, so a shape drawn upright appears tilted right.</summary>
        private static void Tilt(ref float x, ref float y, int n)
        {
            const float k = 0.70710678f;
            float cx = x - n * 0.5f, cy = y - n * 0.5f;
            x = n * 0.5f + (cx - cy) * k;
            y = n * 0.5f + (cx + cy) * k;
        }

        /// <summary>White square with softly rounded corners, 1 world unit, pivot in the centre (player heads).</summary>
        public static Sprite RoundedSquare
        {
            get
            {
                if (roundedSquare != null) return roundedSquare;
                const int n = 64, pad = 2;
                const float half = (n - 2 * pad) * 0.5f, radius = 10f;
                var white = new Color32(255, 255, 255, 255);
                roundedSquare = Build("RoundedSquare", n, n - 2 * pad, (x, y) =>
                {
                    float qx = Mathf.Abs(x - n * 0.5f) - (half - radius);
                    float qy = Mathf.Abs(y - n * 0.5f) - (half - radius);
                    float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
                    float d = outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    return Fill(d, white);
                });
                return roundedSquare;
            }
        }

        /// <summary>White disc with a dark outline (minimap player dots; tint it with the player colour).</summary>
        public static Sprite Dot
        {
            get
            {
                if (dot != null) return dot;
                const int n = 64;
                var white = new Color32(255, 255, 255, 255);
                dot = Build("Dot", n, n, (x, y) =>
                {
                    float d = new Vector2(x - n * 0.5f, y - n * 0.5f).magnitude - 22f;
                    return Layers(d, 8f, white, Palette.HeadOutline);
                });
                return dot;
            }
        }

        /// <summary>Like CreateSquare, but with rounded, anti-aliased corners.</summary>
        public static SpriteRenderer CreateRoundedSquare(string name, Transform parent, Color color, int sortingOrder)
        {
            var sr = CreateSquare(name, parent, color, sortingOrder);
            sr.sprite = RoundedSquare;
            return sr;
        }

        // ------------------------------------------------------------------ drawing helpers

        /// <summary>
        /// Makes an n×n sprite with mipmaps. shade(x, y) gets the pixel centre in texture pixels.
        /// unitPixels = how many texture pixels make 1 world unit.
        /// </summary>
        private static Sprite Build(string name, int n, float unitPixels, System.Func<float, float, Color32> shade)
        {
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                pixels[y * n + x] = shade(x + 0.5f, y + 0.5f);

            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 1,
                name = name
            };
            tex.SetPixels32(pixels);
            tex.Apply(true, true); // build mipmaps, then free the CPU copy
            var sprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), unitPixels, 0,
                SpriteMeshType.FullRect);
            sprite.name = name;
            return sprite;
        }

        /// <summary>A shape filled with one colour; outside pixels keep the colour (alpha 0) so edges don't darken.</summary>
        private static Color32 Fill(float d, Color32 color)
        {
            color.a = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(0.5f - d));
            return color;
        }

        /// <summary>A shape with an outline of the given width around it.</summary>
        private static Color32 Layers(float d, float outlineWidth, Color32 body, Color32 outline)
        {
            Color32 c = Color32.Lerp(outline, body, Mathf.Clamp01(0.5f - d));
            c.a = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(outlineWidth + 0.5f - d));
            return c;
        }

        /// <summary>Signed distance to the crown (on a 128×128 grid): a band, three spikes and a ball on each tip.</summary>
        private static float CrownDistance(float x, float y)
        {
            float d = Box(x, y, 16f, 16f, 112f, 50f); // band
            float[] tips = { 26f, 64f, 102f };
            foreach (float cx in tips)
            {
                // Spike: wide at the band (y = 48), narrow at the top (y = 96).
                float spike = Polygon4(x, y,
                    new Vector2(cx - 20f, 46f), new Vector2(cx + 20f, 46f),
                    new Vector2(cx + 2f, 96f), new Vector2(cx - 2f, 96f));
                float ball = new Vector2(x - cx, y - 102f).magnitude - 10f;
                d = Mathf.Min(d, Mathf.Min(spike, ball));
            }
            return d;
        }

        private static float Box(float x, float y, float x0, float y0, float x1, float y1)
        {
            float qx = Mathf.Max(x0 - x, x - x1);
            float qy = Mathf.Max(y0 - y, y - y1);
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0f);
        }

        /// <summary>Distance to a convex shape given counter-clockwise (exact inside, close enough outside).</summary>
        private static float Polygon4(float x, float y, Vector2 a, Vector2 b, Vector2 c, Vector2 e)
        {
            var p = new Vector2(x, y);
            return Mathf.Max(Mathf.Max(Side(p, a, b), Side(p, b, c)), Mathf.Max(Side(p, c, e), Side(p, e, a)));
        }

        private static float Triangle(float x, float y, Vector2 a, Vector2 b, Vector2 c)
        {
            var p = new Vector2(x, y);
            return Mathf.Max(Side(p, a, b), Mathf.Max(Side(p, b, c), Side(p, c, a)));
        }

        /// <summary>Signed distance to the line a→b; positive on the right side (outside for counter-clockwise shapes).</summary>
        private static float Side(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 dir = (b - a).normalized;
            Vector2 rel = p - a;
            return dir.y * rel.x - dir.x * rel.y;
        }

        /// <summary>1×1 world-unit white square, pivot in the centre.</summary>
        public static Sprite Square
        {
            get
            {
                if (square != null) return square;
                var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp
                };
                var pixels = new Color32[16];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
                tex.SetPixels32(pixels);
                tex.Apply();
                square = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
                square.name = "TerritorySquare";
                return square;
            }
        }

        public static SpriteRenderer CreateSquare(string name, Transform parent, Color color, int sortingOrder)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Square;
            sr.color = color;
            sr.sortingOrder = sortingOrder;
            return sr;
        }
    }
}
