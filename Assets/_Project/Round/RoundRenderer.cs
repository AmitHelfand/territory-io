using System.Collections.Generic;
using UnityEngine;

namespace TerritoryIO.V2
{
    /// <summary>
    /// Draws a round (style guide 9): a soft pastel field, a clearly framed play area, flat player colours with
    /// a darker edge, a subtle crop pattern on each land (so the crop is readable without colour, guide 11),
    /// lighter-tint trails, heads, names, the leader's crown, obstacles, the maze exit and the race's bottom edge.
    /// One texture pixel per grid cell, updated only where cells change.
    /// </summary>
    public class RoundRenderer : MonoBehaviour
    {
        private RoundSim sim;
        private Texture2D tex;
        private Color32[] px;
        private readonly HashSet<int> dirty = new HashSet<int>();
        private bool full = true;
        private readonly List<int> lit = new List<int>();
        private float litLeft, litStrength;
        private const float FillSeconds = 0.45f;
        private readonly Dictionary<SimPlayer, (SpriteRenderer head, TextMesh name)> heads = new Dictionary<SimPlayer, (SpriteRenderer, TextMesh)>();
        private readonly List<SpriteRenderer> hazardViews = new List<SpriteRenderer>();
        private SpriteRenderer crown, bottomEdge;
        private Color32 grassA, grassB, wall, outside, dark;
        private Color32[] landColor, landPattern;
        private readonly Dictionary<SimPlayer, LineRenderer> trails = new Dictionary<SimPlayer, LineRenderer>();
        private Vector3[] points = new Vector3[64];
        private Material trailMaterial;
        private string[] silhouette;
        private int[] teamOf;

        public void Init(RoundSim s)
        {
            sim = s;
            var g = sim.Grid;
            grassA = (Color32)Theme.FieldLight;
            grassB = (Color32)Theme.FieldDark;
            wall = (Color32)Theme.WoodDark;
            outside = (Color32)Theme.Sky;
            dark = (Color32)Color.Lerp(Theme.GrassDark, Theme.Outline, 0.75f);
            int ids = g.MaxPlayers + 1;
            landColor = new Color32[ids]; landPattern = new Color32[ids]; silhouette = new string[ids]; teamOf = new int[ids];
            foreach (var p in sim.Players)
            {
                Color c = p.Color;
                landColor[p.LandId] = c;
                landPattern[p.LandId] = Color.Lerp(c, Color.black, 0.18f);
                silhouette[p.LandId] = sim.Cfg.crops.Get(p.Crop).silhouette;
                teamOf[p.LandId] = p.Team;
            }
            tex = new Texture2D(g.Width, g.Height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            px = new Color32[g.Width * g.Height];
            var sr = new GameObject("Map").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(transform, false);
            sr.sprite = Sprite.Create(tex, new Rect(0, 0, g.Width, g.Height), Vector2.zero, 1f);
            sr.sortingOrder = 0;
            g.CellChanged += (x, y) => dirty.Add(y * g.Width + x);
            sim.OnFullRedraw += () => full = true;

            foreach (var p in sim.Players) { MakeHead(p); if (sim.Rules.UsesTrails) MakeTrail(p); }
            crown = MakeSprite("Crown", Icons.Get("crown", Theme.Wheat), 30);
            crown.transform.localScale = Vector3.one * sim.Units(1.8f) / 0.96f;
            for (int i = 0; i < sim.Hazards.Count; i++) hazardViews.Add(MakeSprite("Obstacle", Icons.White, 15));
            if (sim.Setup.Mode == RoundMode.Race)
            {
                bottomEdge = MakeSprite("BottomEdge", Icons.White, 25);
                var red = Theme.BarnRed; red.a = 0.7f;
                bottomEdge.color = red;
            }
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
            var head = MakeSprite("Head_" + p.Name, Icons.Get("circle", p.Color), 20);
            head.transform.localScale = Vector3.one * sim.Units(1.7f) / 0.96f;
            var label = NameText(transform, p.Name, Theme.White, 40);
            // white text always has the dark outline (style guide 4 and 11)
            for (int i = 0; i < 4; i++)
                NameText(label.transform, p.Name, Theme.Outline, 39).transform.localPosition = new Vector3(i % 2 == 0 ? 1 : -1, i < 2 ? 1 : -1, 0) * sim.Units(0.07f);
            heads[p] = (head, label);
            if (p.Team == 0) return;
            var mark = MakeSprite("TeamIcon", Icons.Get(TeamRules.TeamIcon(p.Team), Theme.White), 21); // PRD TB-7
            mark.transform.SetParent(head.transform, false);
            mark.transform.localScale = Vector3.one * 0.6f;
        }

        private TextMesh NameText(Transform parent, string text, Color color, int order)
        {
            var t = new GameObject(order == 40 ? "Name" : "Outline").AddComponent<TextMesh>();
            t.transform.SetParent(parent, false);
            t.text = text;
            t.font = Ui.Display;
            t.GetComponent<MeshRenderer>().sharedMaterial = Ui.Display.material;
            t.GetComponent<MeshRenderer>().sortingOrder = order;
            t.fontSize = 48;
            t.characterSize = sim.Units(0.09f);
            t.anchor = TextAnchor.LowerCenter;
            t.color = color;
            return t;
        }

        /// <summary>A trail is one thick rounded line in a lighter tint of the player's colour (style guide 9).</summary>
        private void MakeTrail(SimPlayer p)
        {
            if (trailMaterial == null)
            {
                var shader = Shader.Find("Sprites/Default");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                trailMaterial = new Material(shader);
            }
            var line = new GameObject("Trail_" + p.Name).AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.sharedMaterial = trailMaterial;
            line.useWorldSpace = false;
            line.widthMultiplier = sim.Units(0.9f);
            line.numCapVertices = 6;
            line.numCornerVertices = 4;
            line.startColor = line.endColor = Color.Lerp(p.Color, Color.white, 0.45f);
            line.sortingOrder = 10; // over the map, under the heads
            line.positionCount = 0;
            trails[p] = line;
        }

        private void DrawTrail(SimPlayer p, LineRenderer line)
        {
            int cells = p.Alive ? p.Trail.Count : 0;
            if (cells == 0) { if (line.positionCount > 0) line.positionCount = 0; return; }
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
            line.positionCount = n;
            line.SetPositions(points);
        }

        private void OnDestroy()
        {
            if (trailMaterial != null) Destroy(trailMaterial);
        }

        private Color32 CellColor(int x, int y)
        {
            var g = sim.Grid;
            if (!g.IsPlayable(x, y))
            {
                bool edge = g.IsPlayable(x + 1, y) || g.IsPlayable(x - 1, y) || g.IsPlayable(x, y + 1) || g.IsPlayable(x, y - 1);
                return edge ? wall : (sim.Setup.Mode == RoundMode.Maze ? (Color32)Theme.GrassDark : outside);
            }
            int o = g.GetOwner(x, y);
            bool inside = sim.Rules.Inside(sim, x, y);
            Color32 c;
            if (o > 0 && o < landColor.Length)
            {
                c = Pattern(x, y, o) ? landPattern[o] : landColor[o];
                // darker edge line where the land meets something else (style guide 9)
                if (g.GetOwner(x + 1, y) != o || g.GetOwner(x - 1, y) != o || g.GetOwner(x, y + 1) != o || g.GetOwner(x, y - 1) != o)
                    c = Color32.Lerp(c, new Color32(0, 0, 0, 255), 0.3f);
            }
            else
            {
                int bx = x / (sim.Res * 2), by = y / (sim.Res * 2);
                c = ((bx + by) & 1) == 0 ? grassA : grassB;
                if (sim.Rules is MazeRules m && m.Exit.Contains(new Vector2Int(x, y))) c = (Color32)Theme.Wheat;
            }
            if (!inside) c = Color32.Lerp(c, dark, 0.65f);
            else if (sim.Rules is SurvivorRules s && !s.InNext(x, y)) c = Color32.Lerp(c, (Color32)Theme.BarnRed, 0.28f); // closes next
            return c;
        }

        /// <summary>Crop pattern on a land (and a stripe pattern per team for colour-blind players, PRD TB-7).</summary>
        private bool Pattern(int x, int y, int owner)
        {
            int r = sim.Res;
            float u = (x + 0.5f) / r, v = (y + 0.5f) / r;
            if (teamOf[owner] == 2 && Mathf.Repeat(u + v, 3f) < 0.6f) return true;
            float bu = Mathf.Repeat(u, 3f) - 1.5f, bv = Mathf.Repeat(v, 3f) - 1.5f;
            switch (silhouette[owner])
            {
                case "stripe": return Mathf.Abs(bu) < 0.25f;
                case "cross": return Mathf.Abs(bu) < 0.22f && Mathf.Abs(bv) < 0.8f || Mathf.Abs(bv) < 0.22f && Mathf.Abs(bu) < 0.8f;
                case "diamond": return Mathf.Abs(bu) + Mathf.Abs(bv) < 0.6f;
                case "square": return Mathf.Abs(bu) < 0.55f && Mathf.Abs(bv) < 0.55f;
                case "ring": float d = bu * bu + bv * bv; return d < 0.5f && d > 0.15f;
                default: return bu * bu + bv * bv < 0.3f;
            }
        }

        /// <summary>PRD FB-2, fill effect: the land just captured lights up and fades to the player's colour.</summary>
        public void FillEffect(float strength)
        {
            if (strength <= 0f) return;
            lit.Clear();
            var g = sim.Grid;
            foreach (int i in dirty)
                if (g.GetOwner(i % g.Width, i / g.Width) == sim.Me.LandId) lit.Add(i);
            litStrength = strength;
            litLeft = FillSeconds;
        }

        private void DrawFill()
        {
            litLeft = Mathf.Max(0f, litLeft - Time.deltaTime);
            float k = litStrength * litLeft / FillSeconds;
            var g = sim.Grid;
            foreach (int i in lit) px[i] = Color32.Lerp(CellColor(i % g.Width, i / g.Width), new Color32(255, 255, 255, 255), k);
            if (litLeft <= 0f) lit.Clear();
            tex.SetPixels32(px);
            tex.Apply();
        }

        private void LateUpdate()
        {
            if (sim == null) return;
            var g = sim.Grid;
            if (full)
            {
                full = false;
                dirty.Clear();
                for (int y = 0; y < g.Height; y++) for (int x = 0; x < g.Width; x++) px[y * g.Width + x] = CellColor(x, y);
                tex.SetPixels32(px);
                tex.Apply();
            }
            else if (dirty.Count > 0)
            {
                // a changed cell also changes its neighbours' edge line
                foreach (int i in dirty)
                {
                    int x = i % g.Width, y = i / g.Width;
                    for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (g.InBounds(nx, ny)) px[ny * g.Width + nx] = CellColor(nx, ny);
                    }
                }
                dirty.Clear();
                tex.SetPixels32(px);
                tex.Apply();
            }

            if (lit.Count > 0) DrawFill();

            foreach (var kv in heads)
            {
                var p = kv.Key;
                bool show = p.Alive;
                kv.Value.head.gameObject.SetActive(show);
                kv.Value.name.gameObject.SetActive(show);
                if (!show) continue;
                kv.Value.head.transform.localPosition = new Vector3(p.Pos.x, p.Pos.y, 0);
                kv.Value.name.transform.localPosition = new Vector3(p.Pos.x, p.Pos.y + sim.Units(1.1f), 0);
                bool blink = sim.Time < p.ProtectedUntil && Mathf.Repeat(sim.Time * 6f, 1f) < 0.5f;
                kv.Value.head.color = blink ? new Color(1, 1, 1, 0.4f) : Color.white;
            }
            foreach (var kv in trails) DrawTrail(kv.Key, kv.Value);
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
            }
            if (bottomEdge != null)
            {
                bottomEdge.transform.localPosition = new Vector3(g.Width * 0.5f, sim.ScrollY, 0);
                bottomEdge.transform.localScale = new Vector3(g.Width / 0.04f, sim.Units(0.6f) / 0.04f, 1);
            }
        }
    }
}
