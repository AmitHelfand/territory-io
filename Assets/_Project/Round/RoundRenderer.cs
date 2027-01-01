using System;
using System.Collections.Generic;
using TerritoryIO.View;
using Pickup = TerritoryIO.Gameplay.Pickup;
using PickupKind = TerritoryIO.Gameplay.PickupKind;
using UnityEngine;

namespace TerritoryIO.V2
{
    /// <summary>
    /// Draws a round. The land is drawn by version 1's TerritoryRenderer (Amit, 2026-12-26): every land has smooth
    /// borders. Since 2027-01-01 (Amit) the lands are strong plain colours with a raised edge, and their crops only a faint
    /// pattern (Theme.LandStyle). The player drives version 1's tractor.
    /// On top: lighter-tint trails, heads, names, the leader's crown, obstacles, the maze exit, the survivor frame
    /// and the race's bottom edge.
    /// </summary>
    public class RoundRenderer : MonoBehaviour
    {
        private RoundSim sim;
        private TerritoryRenderer land;
        private Overlay shade;                 // maze exit, survivor frame (only in those modes)
        private Overlay glow;                  // the land just captured (PRD FB-2)
        private bool shadeDirty;
        private readonly HashSet<int> dirty = new HashSet<int>(); // cells that changed in this frame
        private float glowLeft, glowStrength;
        private const float FillSeconds = 0.45f;
        private const float TractorSize = 2.24f; // units, as in version 1 (head size 1.4 x 1.6)
        private const int NoPicture = 255;       // TerritoryLand.shader: a land without crop pictures
        private readonly Dictionary<SimPlayer, (SpriteRenderer head, TextMesh name)> heads = new Dictionary<SimPlayer, (SpriteRenderer, TextMesh)>();
        private readonly List<SpriteRenderer> hazardViews = new List<SpriteRenderer>(), hazardRims = new List<SpriteRenderer>();
        private readonly Dictionary<SimPlayer, SpriteRenderer> shadows = new Dictionary<SimPlayer, SpriteRenderer>();
        private SpriteRenderer crown, bottomEdge, rocket;
        private readonly Dictionary<Prize, Pickup> prizes = new Dictionary<Prize, Pickup>(); // version 1's look: bob, blink, edge arrow
        private float drawnTime;
        private readonly Dictionary<SimPlayer, LineRenderer> trailEdges = new Dictionary<SimPlayer, LineRenderer>();
        private readonly Dictionary<SimPlayer, LineRenderer> trails = new Dictionary<SimPlayer, LineRenderer>();
        private Vector3[] points = new Vector3[64];
        private Material trailMaterial;
        private Transform teamMark; // the team icon on the player's tractor

        public void Init(RoundSim s)
        {
            sim = s;
            var g = sim.Grid;
            int ids = g.MaxPlayers + 1;
            var color = new Color32[ids];
            var crop = new int[ids];
            for (int i = 0; i < ids; i++) crop[i] = NoPicture;
            foreach (var p in sim.Players)
            {
                color[p.LandId] = p.Color;
                crop[p.LandId] = CropPicture(p.Crop);
            }
            bool maze = sim.Setup.Mode == RoundMode.Maze;
            Palette.Current = new ArenaTheme
            {
                FloorA = Theme.FieldLight, FloorB = Theme.FieldDark, Wall = Theme.WoodDark,
                Outside = maze ? Theme.GrassDark : Theme.Sky,
            };
            land = new GameObject("Map").AddComponent<TerritoryRenderer>();
            land.transform.SetParent(transform, false);
            land.Init(g, id => color[id], true, false, false, sim.Res * 2, 4, true, 3f * sim.Res, id => crop[id], Theme.LandStyle(sim.Res));

            if (maze || sim.Rules is SurvivorRules)
            {
                shade = new Overlay(transform, "Shade", g.Width, g.Height, 1);
                shadeDirty = true;
                sim.OnFullRedraw += () => shadeDirty = true;
            }
            glow = new Overlay(transform, "Glow", g.Width, g.Height, 2);
            g.CellChanged += (x, y) => dirty.Add(y * g.Width + x);

            foreach (var p in sim.Players) { MakeHead(p); if (sim.Rules.UsesTrails) MakeTrail(p); }
            crown = MakeSprite("Crown", Icons.Get("crown", Theme.Wheat), 30);
            crown.transform.localScale = Vector3.one * sim.Units(1.8f) / 0.96f;
            rocket = MakeSprite("NitroRocket", SpriteFactory.Rocket, 19); // behind the tractor
            rocket.transform.localScale = Vector3.one * sim.Units(1.5f);
            rocket.gameObject.SetActive(false);
            for (int i = 0; i < sim.Hazards.Count; i++)
            {
                hazardRims.Add(MakeSprite("ObstacleRim", Icons.White, 14)); // a dark rim, like the lands have
                hazardViews.Add(MakeSprite("Obstacle", Icons.White, 15));
            }
            if (sim.Setup.Mode == RoundMode.Race)
            {
                bottomEdge = MakeSprite("BottomEdge", Icons.White, 25);
                var red = Theme.BarnRed; red.a = 0.7f;
                bottomEdge.color = red;
            }
        }

        /// <summary>Version 1's picture of this crop (Crops.cs), found by its id. A new crop without a picture: plain land.</summary>
        private static int CropPicture(string id)
        {
            int i = Array.FindIndex(Crops.Names, n => string.Equals(n, id, StringComparison.OrdinalIgnoreCase));
            return i >= 0 ? i : NoPicture;
        }

        private SpriteRenderer MakeSprite(string name, Sprite s, int order)
        {
            var sr = new GameObject(name).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(transform, false);
            sr.sprite = s;
            sr.sortingOrder = order;
            return sr;
        }

        private void MakeHead(SimPlayer p)
        {
            bool tractor = p == sim.Me;
            var head = MakeSprite("Head_" + p.Name, tractor ? SpriteFactory.Tractor(p.Color) : Icons.Get("circle", p.Color), 20);
            head.transform.localScale = Vector3.one * (tractor ? sim.Units(TractorSize) : sim.Units(1.7f) / 0.96f);
            var label = NameText(transform, p.Name, Theme.White, 40);
            // white text always has the dark outline (style guide 4 and 11)
            for (int i = 0; i < 4; i++)
                NameText(label.transform, p.Name, Theme.Outline, 39).transform.localPosition = new Vector3(i % 2 == 0 ? 1 : -1, i < 2 ? 1 : -1, 0) * sim.Units(0.07f);
            heads[p] = (head, label);
            var shadow = MakeSprite("HeadShadow", head.sprite, 18); // on the ground, a little below the head
            shadow.color = new Color(0f, 0f, 0f, 0.28f);
            shadows[p] = shadow;
            if (p.Team == 0) return;
            var mark = MakeSprite("TeamIcon", Icons.Get(TeamRules.TeamIcon(p.Team), Theme.White), 21); // PRD TB-7
            mark.transform.SetParent(head.transform, false);
            mark.transform.localScale = Vector3.one * (tractor ? 0.4f : 0.6f);
            if (tractor) teamMark = mark.transform;
        }

        private TextMesh NameText(Transform parent, string text, Color color, int order)
        {
            var t = new GameObject(order == 40 ? "Name" : "Outline").AddComponent<TextMesh>();
            t.transform.SetParent(parent, false);
            t.text = text;
            t.font = Ui.Display;
            t.GetComponent<MeshRenderer>().sharedMaterial = Ui.Display.material;
            t.GetComponent<MeshRenderer>().sortingOrder = order;
            t.fontSize = 72; // drawn larger than it shows: sharp letters
            t.characterSize = sim.Units(0.06f);
            t.anchor = TextAnchor.LowerCenter;
            t.color = color;
            return t;
        }

        /// <summary>A trail is one thick rounded line in a lighter tint of the player's colour (style guide 9), with a dark rim.</summary>
        private void MakeTrail(SimPlayer p)
        {
            trailEdges[p] = TrailLine("TrailEdge_" + p.Name, 0.9f, Theme.LandEdge(p.Color), 9);
            trails[p] = TrailLine("Trail_" + p.Name, 0.66f, Color.Lerp(p.Color, Color.white, 0.45f), 10);
        }

        private LineRenderer TrailLine(string name, float width, Color color, int order)
        {
            if (trailMaterial == null)
            {
                var shader = Shader.Find("Sprites/Default");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                trailMaterial = new Material(shader);
            }
            var line = new GameObject(name).AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.sharedMaterial = trailMaterial;
            line.useWorldSpace = false;
            line.widthMultiplier = sim.Units(width);
            line.numCapVertices = 6;
            line.numCornerVertices = 4;
            line.startColor = line.endColor = color;
            line.sortingOrder = order; // over the map, under the heads
            line.positionCount = 0;
            return line;
        }

        private void DrawTrail(SimPlayer p)
        {
            LineRenderer line = trails[p], rim = trailEdges[p];
            int cells = p.Alive ? p.Trail.Count : 0;
            if (cells == 0) { if (line.positionCount > 0) line.positionCount = rim.positionCount = 0; return; }
            int step = Mathf.Max(1, sim.Res / 2), n = 0;
            if (points.Length < cells / step + 2) points = new Vector3[(cells / step + 2) * 2];
            for (int i = 0; i < cells; i += step)
            {
                // the middle of the cells around it: a smooth path instead of the grid's stairs
                Vector2 sum = Vector2.zero;
                int from = Mathf.Max(0, i - step), to = Mathf.Min(cells - 1, i + step);
                for (int j = from; j <= to; j++) sum += new Vector2(p.Trail[j].x + 0.5f, p.Trail[j].y + 0.5f);
                points[n++] = sum / (to - from + 1);
            }
            points[n++] = new Vector3(p.Pos.x, p.Pos.y, 0);
            line.positionCount = rim.positionCount = n;
            rim.enabled = !p.HasGhost; // see-through: the rim would show under the trail
            rim.SetPositions(points);
            var tint = line.startColor;
            tint.a = p.HasGhost ? 0.45f : 1f; // a ghost's trail is see-through: it can't be cut
            line.startColor = line.endColor = tint;
            line.SetPositions(points);
        }

        /// <summary>True in the "off" moments of a blink that gets faster in the last 2 seconds.</summary>
        private static bool Blink(float left, float slow, float fast)
        {
            float period = left > 2f ? slow : fast;
            return Mathf.Repeat(left, period) <= period * 0.4f;
        }

        public static Sprite PrizePicture(PrizeDef d) =>
            d.id == PrizeDef.Bomb ? BombArt.Bomb : d.id == PrizeDef.Ghost ? SpriteFactory.Ghost : d.id == PrizeDef.Nitro ? SpriteFactory.Rocket : SpriteFactory.Sword;

        /// <summary>The prizes on the map, and the rocket that pushes the player during nitro.</summary>
        private void DrawPrizes()
        {
            float dt = sim.Time - drawnTime; // stands still while the game waits (pause, ad, revive)
            drawnTime = sim.Time;
            List<Prize> gone = null;
            foreach (var kv in prizes)
                if (!sim.Prizes.OnMap.Contains(kv.Key) || !kv.Value.Tick(dt)) (gone = gone ?? new List<Prize>()).Add(kv.Key);
            if (gone != null)
                foreach (var p in gone) { Destroy(prizes[p].gameObject); prizes.Remove(p); }
            foreach (var p in sim.Prizes.OnMap)
            {
                if (prizes.ContainsKey(p) || p.TimeLeft <= 0f) continue;
                var kind = p.Def.id == PrizeDef.Bomb ? PickupKind.Explosion : p.Def.id == PrizeDef.Ghost ? PickupKind.Ghost : p.Def.id == PrizeDef.Nitro ? PickupKind.Nitro : PickupKind.Sword;
                var view = new GameObject("Prize_" + p.Def.id).AddComponent<Pickup>();
                view.Setup(kind, PrizePicture(p.Def), SpriteFactory.Arrow, p.Pos, sim.Units(p.Def.size), p.TimeLeft, sim.Cfg.prizes.blinkSeconds);
                prizes[p] = view;
            }

            var me = sim.Me;
            bool on = me.Alive && me.HasNitro && (me.NitroLeft > 2f || !Blink(me.NitroLeft, 0.3f, 0.3f));
            if (rocket.gameObject.activeSelf != on) rocket.gameObject.SetActive(on);
            if (!on) return;
            Vector2 at = me.Pos - me.Heading * sim.Units(1.7f);
            rocket.transform.localPosition = new Vector3(at.x, at.y, 0);
            // the picture's nose points up and right (45 degrees)
            rocket.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(me.Heading.y, me.Heading.x) * Mathf.Rad2Deg - 45f);
        }

        private void OnDestroy()
        {
            if (trailMaterial != null) Destroy(trailMaterial);
            shade?.Destroy();
            glow?.Destroy();
        }

        /// <summary>A see-through picture over the map, one pixel per grid cell.</summary>
        private class Overlay
        {
            public readonly Color32[] Pixels;
            private readonly Texture2D tex;
            private readonly Sprite sprite;
            private readonly SpriteRenderer view;

            public Overlay(Transform parent, string name, int w, int h, int order)
            {
                Pixels = new Color32[w * h];
                tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                sprite = Sprite.Create(tex, new Rect(0, 0, w, h), Vector2.zero, 1f, 0, SpriteMeshType.FullRect);
                view = new GameObject(name).AddComponent<SpriteRenderer>();
                view.transform.SetParent(parent, false);
                view.sprite = sprite;
                view.sortingOrder = order;
                Upload();
            }

            public void Upload() { tex.SetPixels32(Pixels); tex.Apply(); }

            public void Show(float strength)
            {
                view.enabled = strength > 0f;
                if (view.enabled) view.color = new Color(1f, 1f, 1f, strength);
            }

            public void Destroy()
            {
                UnityEngine.Object.Destroy(sprite);
                UnityEngine.Object.Destroy(tex);
            }
        }

        /// <summary>The maze exit; in survivor what is outside the frame (dark) and what closes next (red).</summary>
        private void DrawShade()
        {
            shadeDirty = false;
            var g = sim.Grid;
            var maze = sim.Rules as MazeRules;
            var survivor = sim.Rules as SurvivorRules;
            Color32 exit = Theme.Wheat;
            Color32 closed = WithAlpha(Color.Lerp(Theme.GrassDark, Theme.Outline, 0.75f), 0.65f);
            Color32 next = WithAlpha(Theme.BarnRed, 0.28f);
            for (int y = 0; y < g.Height; y++)
            for (int x = 0; x < g.Width; x++)
            {
                Color32 c = default;
                if (g.IsPlayable(x, y))
                {
                    if (maze != null) { if (maze.Exit.Contains(new Vector2Int(x, y))) c = exit; }
                    else if (!survivor.Inside(sim, x, y)) c = closed;
                    else if (!survivor.InNext(x, y)) c = next;
                }
                shade.Pixels[y * g.Width + x] = c;
            }
            shade.Upload();
        }

        private static Color WithAlpha(Color c, float a) { c.a = a; return c; }

        /// <summary>PRD FB-2, fill effect: the land just captured lights up and fades to the player's colour.</summary>
        public void FillEffect(float strength)
        {
            if (strength <= 0f) return;
            var g = sim.Grid;
            Array.Clear(glow.Pixels, 0, glow.Pixels.Length);
            foreach (int i in dirty)
                if (g.GetOwner(i % g.Width, i / g.Width) == sim.Me.LandId) glow.Pixels[i] = new Color32(255, 255, 255, 255);
            glow.Upload();
            glowStrength = strength;
            glowLeft = FillSeconds;
        }

        private void LateUpdate()
        {
            if (sim == null) return;
            var g = sim.Grid;
            dirty.Clear();
            if (shadeDirty) DrawShade();
            // the picture is uploaded once per capture; only its strength changes while it fades
            glowLeft = Mathf.Max(0f, glowLeft - Time.deltaTime);
            glow.Show(glowStrength * glowLeft / FillSeconds);

            foreach (var kv in heads)
            {
                var p = kv.Key;
                bool show = p.Alive;
                kv.Value.head.gameObject.SetActive(show);
                kv.Value.name.gameObject.SetActive(show);
                shadows[p].gameObject.SetActive(show);
                if (!show) continue;
                kv.Value.head.transform.localPosition = new Vector3(p.Pos.x, p.Pos.y, 0);
                kv.Value.name.transform.localPosition = new Vector3(p.Pos.x, p.Pos.y + sim.Units(p == sim.Me ? 1.3f : 1.1f), 0);
                if (p == sim.Me) // the tractor drives where it is heading; a team icon on it stays upright
                {
                    // on the bomb it hops up and turns around once per wave
                    float dance = Mathf.Repeat(sim.Prizes.BlastProgress, 1f), hop = Mathf.Sin(dance * Mathf.PI);
                    kv.Value.head.transform.localPosition += new Vector3(0, sim.Units(1.4f) * hop, 0);
                    kv.Value.head.transform.localScale = Vector3.one * (sim.Units(TractorSize) * (1f + 0.35f * hop));
                    var turn = Quaternion.Euler(0, 0, Mathf.Atan2(p.Heading.y, p.Heading.x) * Mathf.Rad2Deg + 360f * dance);
                    kv.Value.head.transform.localRotation = turn;
                    if (teamMark != null) teamMark.localRotation = Quaternion.Inverse(turn);
                }
                bool blink = sim.Time < p.ProtectedUntil && !(p == sim.Me && sim.Prizes.Blasting) && Mathf.Repeat(sim.Time * 6f, 1f) < 0.5f;
                if (p.HasGhost) blink = Blink(p.GhostLeft, 0.4f, 0.16f);
                kv.Value.head.color = blink ? new Color(1, 1, 1, 0.4f) : Color.white;
                // the shadow stays on the ground when the tractor hops
                shadows[p].enabled = !blink;
                shadows[p].transform.localPosition = new Vector3(p.Pos.x, p.Pos.y - sim.Units(0.28f), 0);
                shadows[p].transform.localRotation = kv.Value.head.transform.localRotation;
                shadows[p].transform.localScale = kv.Value.head.transform.localScale;
            }
            foreach (var kv in trails) DrawTrail(kv.Key);
            DrawPrizes();
            var lead = sim.Leader;
            bool crownOn = lead != null && lead.Alive && sim.Rules.UsesTrails && sim.Setup.Mode != RoundMode.TeamBattle;
            crown.gameObject.SetActive(crownOn);
            if (crownOn) crown.transform.localPosition = new Vector3(lead.Pos.x, lead.Pos.y + sim.Units(2.4f), 0);

            for (int i = 0; i < hazardViews.Count && i < sim.Hazards.Count; i++)
            {
                var h = sim.Hazards[i];
                var v = hazardViews[i];
                Vector2 d = h.B - h.A;
                v.color = (Color)h.Color;
                v.transform.localPosition = (Vector3)((h.A + h.B) * 0.5f);
                v.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                v.transform.localScale = new Vector3(Mathf.Max(h.Radius * 2f, d.magnitude + h.Radius * 2f) / 0.04f, h.Radius * 2f / 0.04f, 1f);
                var rim = hazardRims[i].transform;
                float extra = sim.Units(0.3f) / 0.04f;
                hazardRims[i].color = Theme.LandEdge(h.Color);
                rim.localPosition = v.transform.localPosition;
                rim.localRotation = v.transform.localRotation;
                rim.localScale = v.transform.localScale + new Vector3(extra, extra, 0f);
            }
            if (bottomEdge != null)
            {
                bottomEdge.transform.localPosition = new Vector3(g.Width * 0.5f, sim.ScrollY, 0);
                bottomEdge.transform.localScale = new Vector3(g.Width / 0.04f, sim.Units(0.6f) / 0.04f, 1);
            }
        }
    }
}
