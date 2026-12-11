using System.Collections.Generic;
using UnityEngine;

namespace TerritoryIO.View
{
    /// <summary>
    /// The BOOM when you take the explosion prize: a bright flash, a shock wave ring that runs outward,
    /// sparks flying in every direction and a short camera shake. Removes itself when done (about 0.8 s).
    /// </summary>
    public class ExplosionEffect : MonoBehaviour
    {
        private const float Duration = 0.8f;

        private struct Spark
        {
            public SpriteRenderer View;
            public Vector2 Velocity;
            public float Size;
        }

        private SpriteRenderer flash, ring;
        private readonly List<Spark> sparks = new List<Spark>();
        private float age;
        private float scale;

        /// <param name="unit">World size of one game unit (= grid resolution).</param>
        /// <param name="radius">How far (units) the land grew: the shock wave goes a bit further.</param>
        public static void Play(Vector2 position, float unit, float radius)
        {
            var go = new GameObject("ExplosionEffect");
            go.transform.position = new Vector3(position.x, position.y, 0f);
            go.AddComponent<ExplosionEffect>().Init(unit, radius);
            CameraFollow.Shake(0.6f * unit, 0.35f);
        }

        private void Init(float unit, float radius)
        {
            scale = unit;
            flash = MakeSprite("Flash", SpriteFactory.Explosion, 16, Color.white);
            ring = MakeSprite("ShockWave", SpriteFactory.Ring, 15, new Color(1f, 0.85f, 0.4f, 1f));
            ring.transform.localScale = Vector3.zero;
            ring.gameObject.name = "ShockWave";
            ringSize = (Mathf.Max(1f, radius) * 2f + 10f) * unit;

            var colors = new[] { new Color(1f, 0.95f, 0.5f), new Color(1f, 0.6f, 0.15f), new Color(0.95f, 0.25f, 0.15f) };
            for (int i = 0; i < 18; i++)
            {
                float a = (i + Random.value * 0.6f) / 18f * Mathf.PI * 2f;
                float speed = Mathf.Lerp(9f, 20f, Random.value) * unit;
                var sr = MakeSprite("Spark", SpriteFactory.SoftDot, 14, colors[i % colors.Length]);
                sparks.Add(new Spark
                {
                    View = sr,
                    Velocity = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * speed,
                    Size = Mathf.Lerp(0.6f, 1.3f, Random.value) * unit
                });
            }
        }

        private float ringSize;

        private SpriteRenderer MakeSprite(string name, Sprite sprite, int order, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            sr.color = color;
            return sr;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            float t = Mathf.Clamp01(age / Duration);

            // Flash: pops up fast, then shrinks and fades.
            float ft = Mathf.Clamp01(age / 0.45f);
            float flashSize = (ft < 0.4f ? Mathf.Lerp(1f, 7f, ft / 0.4f) : Mathf.Lerp(7f, 5f, (ft - 0.4f) / 0.6f)) * scale;
            flash.transform.localScale = Vector3.one * flashSize;
            flash.transform.localRotation = Quaternion.Euler(0f, 0f, age * 90f);
            SetAlpha(flash, 1f - Mathf.Clamp01((age - 0.25f) / 0.25f));

            // Shock wave: a ring that runs outward and fades.
            float rt = Mathf.Clamp01(age / 0.55f);
            float ease = 1f - (1f - rt) * (1f - rt);
            ring.transform.localScale = Vector3.one * (ringSize * ease);
            SetAlpha(ring, 1f - rt);

            // Sparks: fly out, slow down, shrink.
            for (int i = 0; i < sparks.Count; i++)
            {
                Spark s = sparks[i];
                s.Velocity *= Mathf.Exp(-3.5f * dt);
                s.View.transform.localPosition += (Vector3)(s.Velocity * dt);
                s.View.transform.localScale = Vector3.one * (s.Size * (1f - t));
                sparks[i] = s;
            }

            if (age >= Duration) Destroy(gameObject);
        }

        private static void SetAlpha(SpriteRenderer sr, float a)
        {
            Color c = sr.color;
            c.a = Mathf.Clamp01(a);
            sr.color = c;
        }
    }
}
