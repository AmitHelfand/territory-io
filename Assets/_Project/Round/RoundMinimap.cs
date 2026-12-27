using System.Collections.Generic;
using TerritoryIO.View;
using UnityEngine;
using UnityEngine.UI;

namespace TerritoryIO.V2
{
    /// <summary>
    /// Version 1's small live map of the whole arena (Amit, 2026-12-27): everyone's land and trails, a dot for every
    /// player (yours is the big one with the white ring), the leader's crown and the prizes. The land is a small
    /// picture redrawn a few times a second, the dots move every frame. Nothing on it catches touches.
    /// </summary>
    public class RoundMinimap
    {
        private const int Detail = 160;   // pixels on the long side, as in version 1
        private const float Border = 8f;

        private readonly RoundSim sim;
        private readonly RectTransform map;
        private readonly Texture2D texture;
        private readonly Sprite picture;
        private readonly Color32[] pixels;
        private readonly Color32[] land;  // by land id
        private readonly int step, w, h;  // grid cells per pixel, picture size
        private readonly float perCell;   // from grid cells to the map's units
        private readonly float side;
        private readonly Dictionary<SimPlayer, RectTransform> dots = new Dictionary<SimPlayer, RectTransform>();
        private readonly Dictionary<string, RectTransform> prizes = new Dictionary<string, RectTransform>();
        private readonly RectTransform ring, crown;
        private float nextRedraw;

        /// <param name="top">Distance from the top of the screen.</param>
        public RoundMinimap(RoundSim sim, Transform parent, float top)
        {
            this.sim = sim;
            var g = sim.Grid;
            side = Mathf.Clamp(sim.Cfg.balance.minimapSize, 100f, 600f);
            perCell = side / Mathf.Max(g.Width, g.Height);
            var size = new Vector2(g.Width * perCell, g.Height * perCell);

            var box = Ui.Float(Ui.Box(parent, "Minimap", new Vector2(1, 1), new Vector2(-30, -top), size + Vector2.one * (2f * Border), Theme.Cream, 4f, true), false);
            box.gameObject.AddComponent<CanvasGroup>().alpha = Mathf.Clamp01(sim.Cfg.balance.minimapOpacity);

            step = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(g.Width, g.Height) / (float)Detail));
            w = Mathf.CeilToInt(g.Width / (float)step);
            h = Mathf.CeilToInt(g.Height / (float)step);
            pixels = new Color32[w * h];
            texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "Minimap" };
            picture = Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            map = Ui.Image(box, "MinimapLand", Color.white, picture).rectTransform;
            Ui.Stretch(map, Border);

            land = new Color32[g.MaxPlayers + 1];
            foreach (var p in sim.Players) land[p.LandId] = Palette.Land(p.Color);

            foreach (var p in sim.Players) if (p != sim.Me) dots[p] = Icon("Dot", SpriteFactory.Dot, p.Color);
            foreach (var d in sim.Cfg.prizes.list) if (!prizes.ContainsKey(d.id)) prizes[d.id] = Icon("Prize_" + d.id, RoundRenderer.PrizePicture(d), Color.white);
            ring = Icon("YouRing", SpriteFactory.Dot, Color.white);
            dots[sim.Me] = Icon("You", SpriteFactory.Dot, sim.Me.Color);
            crown = Icon("LeaderCrown", Icons.Get("crown", Theme.Wheat), Color.white);
            Tick();
        }

        private RectTransform Icon(string name, Sprite sprite, Color color)
        {
            var rt = Ui.Image(map, name, color, sprite).rectTransform;
            rt.anchorMin = rt.anchorMax = Vector2.zero; // from the map's bottom left corner
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.gameObject.SetActive(false);
            return rt;
        }

        private void Place(RectTransform icon, bool on, Vector2 cell, float size, float up = 0f)
        {
            if (icon.gameObject.activeSelf != on) icon.gameObject.SetActive(on);
            if (!on) return;
            icon.anchoredPosition = cell * perCell + new Vector2(0f, up);
            icon.sizeDelta = new Vector2(size, size);
        }

        public void Tick()
        {
            if (Time.unscaledTime >= nextRedraw)
            {
                nextRedraw = Time.unscaledTime + 1f / Mathf.Clamp(sim.Cfg.balance.minimapUpdatesPerSecond, 0.5f, 30f);
                Redraw();
            }

            var me = sim.Me;
            float dot = side * 0.045f, you = side * 0.065f, icon = side * 0.1f;
            foreach (var kv in dots) Place(kv.Value, kv.Key.Alive, kv.Key.Pos, kv.Key == me ? you : dot);
            Place(ring, me.Alive, me.Pos, you * (1.35f + 0.15f * Mathf.Sin(Time.unscaledTime * 6f)));
            var lead = sim.Leader;
            bool crowned = lead != null && lead.Alive && sim.Setup.Mode != RoundMode.TeamBattle;
            Place(crown, crowned, crowned ? lead.Pos : Vector2.zero, icon * 0.8f, icon * 0.6f);
            foreach (var kv in prizes)
            {
                var p = sim.Prizes.OnMap.Find(x => x.Def.id == kv.Key);
                Place(kv.Value, p != null, p != null ? p.Pos : Vector2.zero, icon);
            }
        }

        private void Redraw()
        {
            var g = sim.Grid;
            Color32 empty = Theme.FieldLight, closed = Color.Lerp(Theme.GrassDark, Theme.Outline, 0.6f), outside = new Color32(0, 0, 0, 0);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int cx = Mathf.Min(x * step + step / 2, g.Width - 1), cy = Mathf.Min(y * step + step / 2, g.Height - 1);
                int owner = g.GetOwner(cx, cy);
                pixels[y * w + x] = !g.IsPlayable(cx, cy) ? outside
                    : !sim.Rules.Inside(sim, cx, cy) ? closed // survivor: beyond the frame
                    : owner > 0 ? land[owner] : empty;
            }
            // every trail cell, so a thin trail never falls between two samples
            foreach (var p in sim.Players)
            {
                if (!p.Alive) continue;
                foreach (var c in p.Trail) pixels[c.y / step * w + c.x / step] = p.Color;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);
        }

        public void Destroy()
        {
            Object.Destroy(picture);
            Object.Destroy(texture);
        }
    }
}
