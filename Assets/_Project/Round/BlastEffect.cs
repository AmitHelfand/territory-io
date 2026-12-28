using System.Collections.Generic;
using UnityEngine;

namespace TerritoryIO.V2
{
    /// <summary>Pictures of the bomb prize, drawn in code like the other icons.</summary>
    public static class BombArt
    {
        private static Sprite bomb, disc, wave, rays;

        /// <summary>A round, shiny, smiling pink bomb with a sparkling fuse, 1 world unit.</summary>
        public static Sprite Bomb => bomb != null ? bomb : bomb = Draw("Bomb", 128, (x, y) =>
        {
            Color c = Color.clear;
            Color ink = Theme.Outline, pink = Theme.Hex("#F0569B"), light = Theme.Hex("#FFA9D2"), deep = Theme.Hex("#B8327A");
            // fuse: a short curve from the cap to the spark
            float fuse = 99f;
            for (int i = 0; i <= 8; i++)
            {
                float t = i / 8f;
                fuse = Mathf.Min(fuse, Dist(x, y, 0.24f + 0.34f * t, 0.52f + 0.24f * Mathf.Sin(t * 2.2f)));
            }
            if (fuse < 0.085f) c = ink;
            if (fuse < 0.04f) c = Theme.Hex("#E8C9A0");
            float cap = Dist(x, y, 0.2f, 0.47f);
            if (cap < 0.2f) c = ink;
            if (cap < 0.13f) c = deep;
            float r = Dist(x, y, -0.08f, -0.16f);
            if (r < 0.74f) c = ink;
            if (r < 0.66f)
            {
                c = Color.Lerp(pink, deep, Mathf.Clamp01((r - 0.38f) / 0.28f) * (y < -0.1f ? 1f : 0.35f));
                if (Dist(x, y, -0.33f, 0.17f) < 0.17f) c = light;
                if (Dist(x, y, -0.36f, 0.2f) < 0.09f) c = Color.white;
                // face: two eyes, pink cheeks and a big smile
                if (Dist(x, (y + 0.12f) * 0.8f, -0.27f, 0f) < 0.075f || Dist(x, (y + 0.12f) * 0.8f, 0.13f, 0f) < 0.075f) c = ink;
                if (Dist(x, y, -0.25f, -0.08f) < 0.028f || Dist(x, y, 0.15f, -0.08f) < 0.028f) c = Color.white;
                if (Dist(x, y, -0.42f, -0.28f) < 0.08f || Dist(x, y, 0.28f, -0.28f) < 0.08f) c = light;
                float mouth = Dist(x, y, -0.07f, -0.28f);
                if (mouth < 0.2f && y < -0.28f) c = mouth < 0.15f && y < -0.31f ? Theme.Hex("#FFF3E0") : ink;
            }
            // the spark
            float sx = x - 0.62f, sy = y - 0.72f, sr = Mathf.Sqrt(sx * sx + sy * sy), a = Mathf.Atan2(sy, sx);
            float star = 0.13f + 0.11f * Mathf.Abs(Mathf.Cos(a * 4f));
            if (sr < star) c = Theme.Hex("#FF9F1C");
            if (sr < star * 0.6f) c = Theme.Hex("#FFF176");
            return c;
        });

        /// <summary>A white circle, 1 world unit wide.</summary>
        public static Sprite Disc => disc != null ? disc : disc = Draw("BlastDisc", 128, (x, y) =>
            x * x + y * y < 0.97f ? new Color(1f, 1f, 1f, x * x + y * y > 0.88f ? 1f : 0.6f) : Color.clear);

        /// <summary>One wave: a glowing white circle with a pink edge.</summary>
        public static Sprite Wave => wave != null ? wave : wave = Draw("BlastWave", 128, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y);
            if (r > 0.98f) return Color.clear;
            if (r > 0.91f) return Theme.Hex("#FF7EB9");
            return new Color(1f, 1f, 1f, Mathf.Lerp(0.55f, 0.95f, r));
        });

        /// <summary>Sun rays that turn behind the bomb.</summary>
        public static Sprite Rays => rays != null ? rays : rays = Draw("BlastRays", 128, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y);
            if (r > 0.98f || Mathf.Cos(Mathf.Atan2(y, x) * 10f) < 0f) return Color.clear;
            var c = Theme.Hex("#FFE066");
            c.a = 0.75f * (1f - r);
            return c;
        });

        private static float Dist(float x, float y, float cx, float cy) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));

        /// <summary>shade gets x and y from -1 to 1; 2x2 samples per pixel for soft edges.</summary>
        private static Sprite Draw(string name, int n, System.Func<float, float, Color> shade)
        {
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float r = 0f, g = 0f, b = 0f, a = 0f;
                for (int s = 0; s < 4; s++)
                {
                    Color c = shade((x + 0.25f + s % 2 * 0.5f) / n * 2f - 1f, (y + 0.25f + s / 2 * 0.5f) / n * 2f - 1f);
                    r += c.r * c.a; g += c.g * c.a; b += c.b * c.a; a += c.a;
                }
                px[y * n + x] = a <= 0f ? new Color(1f, 1f, 1f, 0f) : new Color(r / a, g / a, b / a, a / 4f);
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
            sprite.name = name;
            return sprite;
        }
    }

    /// <summary>
    /// The bomb prize going off (Amit, 2026-12-28: as in paper.io, only happier): a pale circle shows how far it
    /// will reach, sun rays turn behind the bouncing bomb, every wave runs out white and pink with confetti, and
    /// the last one ends in a shower of stars and a big BOOM!
    /// </summary>
    public class BlastEffect : MonoBehaviour
    {
        private struct Bit { public SpriteRenderer View; public Vector2 Velocity; public float Spin, Life, Size; }

        private const float AfterSeconds = 1.3f; // confetti and the word, after the last wave
        private const float WaveSeconds = 0.4f;
        private static readonly string[] Party = { "#FF5FA2", "#FFD23F", "#3BCEAC", "#4D9DE0", "#FF8C42", "#B388FF" };

        private RoundSim sim;
        private float radius, perWave, age, lastTime, endedAt = -1f, waveAge = 99f, waveRadius;
        private SpriteRenderer range, rays, bomb, wave;
        private Transform word;
        private readonly List<Bit> bits = new List<Bit>();

        public static BlastEffect Play(RoundSim sim, PrizeDef d, Vector2 at)
        {
            var fx = new GameObject("BlastEffect").AddComponent<BlastEffect>();
            fx.transform.position = new Vector3(at.x, at.y, 0f);
            fx.sim = sim;
            fx.radius = sim.Units(d.radius);
            fx.perWave = d.effectSeconds / Mathf.Max(1, d.waves);
            fx.lastTime = sim.Time;
            var tint = Color.Lerp(sim.Me.Color, Color.white, 0.55f);
            tint.a = 0.45f;
            fx.range = fx.Make("Range", BombArt.Disc, 3, tint);
            fx.rays = fx.Make("Rays", BombArt.Rays, 4, Color.white);
            fx.wave = fx.Make("Wave", BombArt.Wave, 5, Color.clear);
            fx.bomb = fx.Make("Orb", BombArt.Bomb, 18, Color.white); // under the tractor, which hops on it
            fx.Draw();
            return fx;
        }

        private SpriteRenderer Make(string name, Sprite s, int order, Color color)
        {
            var sr = new GameObject(name).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(transform, false);
            sr.sprite = s;
            sr.sortingOrder = order;
            sr.color = color;
            return sr;
        }

        public void Wave(float r, bool last)
        {
            waveAge = 0f;
            waveRadius = r;
            Confetti(last ? 60 : 18, r);
            if (!last) return;
            endedAt = age;
            word = Label(transform, "BOOM!", Theme.Hex("#FFD23F"), 60).transform;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                Label(word, "BOOM!", Theme.Outline, 59).transform.localPosition = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * sim.Units(0.16f);
            }
        }

        private TextMesh Label(Transform parent, string text, Color color, int order)
        {
            var t = new GameObject(order == 60 ? "BoomWord" : "Outline").AddComponent<TextMesh>();
            t.transform.SetParent(parent, false);
            t.text = text;
            t.font = Ui.Display;
            t.GetComponent<MeshRenderer>().sharedMaterial = Ui.Display.material;
            t.GetComponent<MeshRenderer>().sortingOrder = order;
            t.fontSize = 72;
            t.characterSize = sim.Units(0.42f);
            t.anchor = TextAnchor.MiddleCenter;
            t.color = color;
            return t;
        }

        private void Confetti(int n, float r)
        {
            for (int i = 0; i < n; i++)
            {
                float a = (i + Random.value) / n * Mathf.PI * 2f;
                string shape = i % 3 == 0 ? "star" : "circle";
                var sr = Make("Confetti", Icons.Get(shape, Theme.Hex(Party[i % Party.Length])), 45, Color.white);
                bits.Add(new Bit
                {
                    View = sr, Velocity = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (r * Random.Range(1.4f, 4f)),
                    Spin = Random.Range(-540f, 540f), Life = Random.Range(0.6f, 1.2f), Size = sim.Units(Random.Range(0.5f, 1.1f)),
                });
            }
        }

        private void Update()
        {
            // stands still with the game (pause, an ad); after the round ended it plays on
            float dt = sim.State == RoundSim.Phase.Ended ? Time.deltaTime : sim.Time - lastTime;
            lastTime = sim.Time;
            age += dt;
            waveAge += dt;
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                var b = bits[i];
                b.Life -= dt;
                if (b.Life <= 0f) { Destroy(b.View.gameObject); bits.RemoveAt(i); continue; }
                b.Velocity *= Mathf.Exp(-2.5f * dt);
                b.Velocity.y -= sim.Units(9f) * dt; // confetti falls
                b.View.transform.localPosition += (Vector3)(b.Velocity * dt);
                b.View.transform.localRotation = Quaternion.Euler(0f, 0f, b.Spin * b.Life);
                b.View.transform.localScale = Vector3.one * (b.Size * Mathf.Clamp01(b.Life * 3f));
                bits[i] = b;
            }
            Draw();
            if (endedAt >= 0f && age - endedAt > AfterSeconds) Destroy(gameObject);
        }

        private void Draw()
        {
            bool over = endedAt >= 0f;
            float beat = Mathf.Abs(Mathf.Sin(age / perWave * Mathf.PI)); // one bounce per wave
            float show = Mathf.Clamp01(age / 0.15f);

            range.gameObject.SetActive(!over);
            range.transform.localScale = Vector3.one * (radius * 2f * show * (1f + 0.02f * Mathf.Sin(age * 12f)));

            float raysLeft = over ? Mathf.Clamp01(1f - (age - endedAt) / 0.6f) : show;
            rays.transform.localScale = Vector3.one * (radius * 2.4f * (over ? 1f : 0.4f + 0.6f * show));
            rays.transform.localRotation = Quaternion.Euler(0f, 0f, age * 60f);
            rays.color = new Color(1f, 1f, 1f, raysLeft);

            bomb.gameObject.SetActive(!over);
            float size = sim.Units(3.6f) * (1f + 0.12f * age); // swells up before it goes off
            bomb.transform.localScale = new Vector3(size * (1.12f - 0.18f * beat), size * (0.88f + 0.18f * beat), 1f); // squash and stretch

            float w = Mathf.Clamp01(waveAge / WaveSeconds), ease = 1f - (1f - w) * (1f - w);
            wave.gameObject.SetActive(w < 1f);
            wave.transform.localScale = Vector3.one * (waveRadius * 2.1f * ease);
            wave.color = new Color(1f, 1f, 1f, 1f - w * w);

            if (word == null) return;
            float t = (age - endedAt) / AfterSeconds;
            float pop = t < 0.15f ? Mathf.Lerp(0f, 1.25f, t / 0.15f) : t < 0.28f ? Mathf.Lerp(1.25f, 1f, (t - 0.15f) / 0.13f) : t > 0.8f ? Mathf.Lerp(1f, 0f, (t - 0.8f) / 0.2f) : 1f;
            word.localScale = Vector3.one * pop;
            word.localPosition = new Vector3(0f, sim.Units(4.5f + 1.5f * t), 0f);
            word.localRotation = Quaternion.Euler(0f, 0f, 6f * Mathf.Sin(age * 14f) * (1f - Mathf.Clamp01(t)));
        }
    }
}
