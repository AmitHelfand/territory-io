using UnityEngine;

namespace TerritoryIO.View
{
    /// <summary>
    /// Crop coin and crop star pictures. Coins are Amit's pictures in Assets/Resources/CropCoins/&lt;crop&gt;.png.
    /// Stars come from Assets/Resources/CropStars/&lt;crop&gt;.png when that picture is there; until then a
    /// placeholder star is drawn in the crop's colour with the crop's picture on it.
    /// Every sprite is 1 world unit across (Pickup scales it to the prize size).
    /// </summary>
    public static partial class SpriteFactory
    {
        private static Sprite[] coinSprites, starSprites;

        /// <summary>The crop's coin (null for crops without coins).</summary>
        public static Sprite CropCoin(int crop)
        {
            if (!Crops.HasCoins(crop)) return null;
            if (coinSprites == null) coinSprites = new Sprite[Crops.CoinCrops];
            if (coinSprites[crop] != null) return coinSprites[crop];
            coinSprites[crop] = LoadPicture("CropCoins/" + Crops.FileName(crop)) ?? Crop(crop); // missing file: the field picture
            return coinSprites[crop];
        }

        /// <summary>The crop's star: the picture from Resources/CropStars, or a placeholder star.</summary>
        public static Sprite CropStar(int crop)
        {
            if (!Crops.HasCoins(crop)) return null;
            if (starSprites == null) starSprites = new Sprite[Crops.CoinCrops];
            if (starSprites[crop] != null) return starSprites[crop];
            starSprites[crop] = LoadPicture("CropStars/" + Crops.FileName(crop)) ?? PlaceholderStar(crop);
            return starSprites[crop];
        }

        private static Sprite LoadPicture(string path)
        {
            var tex = Resources.Load<Texture2D>(path);
            if (tex == null) return null;
            tex.wrapMode = TextureWrapMode.Clamp;
            var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f),
                Mathf.Max(tex.width, tex.height), 0, SpriteMeshType.FullRect);
            s.name = path;
            return s;
        }

        /// <summary>A gold-edged star in the crop's colour with a small picture of the crop in the middle.</summary>
        private static Sprite PlaceholderStar(int crop)
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "Star_" + crop };
            var pixels = new Color32[n * n];
            Color32 body = Crops.Colors[crop];
            var gold = new Color32(255, 214, 74, 255);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float d = StarDistance(px, py, 64f, 60f, 58f, 27f);
                // Coloured star inside a gold rim with a dark outline.
                Color32 c = d <= -6f ? Color32.Lerp(gold, body, Mathf.Clamp01(-6.5f - d)) : Layers(d, 3f, gold, Outline);
                // The crop's own picture (64 px) shrunk into the middle.
                float cx = (px - 64f) / 30f * 32f + 32f, cy = (py - 60f) / 30f * 32f + 32f;
                if (cx >= 0f && cx < 64f && cy >= 0f && cy < 64f && d < -8f)
                {
                    Color32 pic = CropPixel(crop, cx, cy);
                    c = Color32.Lerp(c, pic, pic.a / 255f);
                    c.a = 255;
                }
                pixels[y * n + x] = c;
            }
            tex.SetPixels32(pixels);
            tex.Apply(true);
            var s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n, 0, SpriteMeshType.FullRect);
            s.name = "Star " + Crops.Names[crop];
            return s;
        }

        /// <summary>Signed distance to a 5-point star (negative inside): outer radius r1, inner r2, one point up.</summary>
        private static float StarDistance(float x, float y, float cx, float cy, float r1, float r2)
        {
            var p = new Vector2(x, y);
            float best = float.MaxValue;
            bool inside = false;
            for (int i = 0; i < 10; i++)
            {
                Vector2 a = StarCorner(i, cx, cy, r1, r2), b = StarCorner(i + 1, cx, cy, r1, r2);
                // Distance to the edge a-b.
                Vector2 ab = b - a, ap = p - a;
                float t = Mathf.Clamp01((ap.x * ab.x + ap.y * ab.y) / ab.sqrMagnitude);
                best = Mathf.Min(best, (ap - ab * t).magnitude);
                // Even-odd rule: is p inside the outline?
                if ((a.y > y) != (b.y > y) && x < (b.x - a.x) * (y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside ? -best : best;
        }

        private static Vector2 StarCorner(int i, float cx, float cy, float r1, float r2)
        {
            float a = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
            float r = i % 2 == 0 ? r1 : r2;
            return new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r);
        }
    }
}
