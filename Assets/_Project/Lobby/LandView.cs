using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TerritoryIO.V2
{
    /// <summary>
    /// The lobby land (PRD LD-1..6), drawn like a farm seen from above at an angle, in the spirit of Hay Day:
    /// a farmyard with a barn, a farmhouse and a silo in the middle, ploughed fields with growing crops around
    /// it, and wild land with trees under fog beyond. Fields open ring by ring as the player progresses, with
    /// the fog lifting off them. The land scrolls (clamped, with inertia) and zooms.
    /// </summary>
    public class LandView : MonoBehaviour
    {
        private enum Kind { None, Yard, Field, Frontier, Locked }

        private class TileView
        {
            public int Index;
            public Kind Kind;
            public Vector2 Pos;
            public Image Ground;
            public RectTransform Extras;          // soil, plants, trees, sign: rebuilt when the tile changes kind
            public readonly List<Image> Plants = new List<Image>();
            public RectTransform Bar;
            public RectTransform ReadyMark;
            public bool PlantsGrown, Next;
        }

        private const float W = FarmArt.TileW, H = FarmArt.TileH;
        private ScrollRect scroll;
        private RectTransform content, groundLayer, thingsLayer, fogLayer, uiLayer;
        private LobbyScene lobby;
        private readonly List<TileView> tiles = new List<TileView>();
        private float zoom = 1f;
        private bool needsSort;

        public static LandView Build(RectTransform parent, LobbyScene lobby, float bottom = 300f)
        {
            var go = new GameObject("Land", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(0, bottom); rt.offsetMax = new Vector2(0, -170);
            go.GetComponent<Image>().color = new Color(0, 0, 0, 0.001f);
            var v = go.AddComponent<LandView>();
            v.lobby = lobby;
            v.scroll = go.GetComponent<ScrollRect>();
            v.scroll.horizontal = v.scroll.vertical = true;
            v.scroll.movementType = ScrollRect.MovementType.Clamped; // PRD LD-4: clamped to the land, with inertia
            v.scroll.inertia = true;
            v.scroll.decelerationRate = 0.12f;
            v.scroll.viewport = rt;
            v.content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            v.content.SetParent(rt, false);
            v.scroll.content = v.content;
            v.BuildLand();
            return v;
        }

        // ------------------------------------------------------------------ layout
        /// <summary>Where a tile's centre sits on the land (an iso diamond grid, the farmyard in the middle).</summary>
        private Vector2 TilePos(int x, int y)
        {
            var L = Svc.Land;
            float cx = (L.Width - 1) * 0.5f, cy = (L.Height - 1) * 0.5f;
            float gx = x - cx, gy = y - cy;
            return new Vector2((gx - gy) * W * 0.5f, -(gx + gy) * H * 0.5f);
        }

        private RectTransform Layer(string name)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(content, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = Vector2.zero;
            return rt;
        }

        private Image Sprite(RectTransform parent, string name, Vector2 pos, float scale, Color tint = default)
        {
            var sp = FarmArt.Get(name, tint);
            var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(parent, false);
            img.sprite = sp;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = FarmArt.Pivot(name);
            rt.sizeDelta = new Vector2(sp.rect.width, sp.rect.height) * scale;
            rt.anchoredPosition = pos;
            return img;
        }

        private void BuildLand()
        {
            var L = Svc.Land;
            float spanX = (L.Width + L.Height) * W * 0.5f, spanY = (L.Width + L.Height) * H * 0.5f;
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(0.5f, 0.5f);
            content.sizeDelta = new Vector2(spanX + 500, spanY + 500);

            var water = Ui.Image(content, "Water", Theme.SkyLight, Icons.White);
            Ui.Stretch(water.rectTransform);
            groundLayer = Layer("Ground");
            var island = Sprite(groundLayer, "island", Vector2.zero, 1f);
            island.rectTransform.sizeDelta = new Vector2(spanX + W * 0.7f, spanY + H * 0.7f);
            thingsLayer = Layer("Things");
            fogLayer = Layer("Fog");
            uiLayer = Layer("Labels");

            for (int i = 0; i < L.TileCount; i++)
            {
                int x = i % L.Width, y = i / L.Width;
                var t = new TileView { Index = i, Pos = TilePos(x, y) };
                t.Ground = Sprite(groundLayer, "grass", t.Pos, 1f);
                t.Ground.rectTransform.sizeDelta = new Vector2(W + 2, H + 2); // no hairline gaps between tiles
                t.Ground.raycastTarget = true;
                if (t.Ground.sprite.texture != null && t.Ground.sprite.texture.isReadable)
                    t.Ground.alphaHitTestMinimumThreshold = 0.5f; // taps follow the diamond, not its box
                var btn = t.Ground.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                int tile = i;
                btn.onClick.AddListener(() => Tap(tile));
                tiles.Add(t);
            }
            BuildFarmyard();
            content.anchoredPosition = Vector2.zero; // start on the farmyard
            gameObject.AddComponent<LandZoom>().Init(this);
            SetZoom(Mathf.Clamp(Svc.Config.balance.landStartZoom, Svc.Config.balance.landMinZoom, Svc.Config.balance.landMaxZoom));
            Refresh();
        }

        /// <summary>The barn, the farmhouse and the silo on the farmyard tiles.</summary>
        private void BuildFarmyard()
        {
            var L = Svc.Land;
            int k = L.YardSize;
            if (k <= 0) return;
            int x0 = (L.Width - k) / 2, y0 = (L.Height - k) / 2;
            var centre = (TilePos(x0, y0) + TilePos(x0 + k - 1, y0 + k - 1)) * 0.5f;
            float s = Mathf.Clamp(k / 2f, 0.6f, 2f);
            Sprite(thingsLayer, "barn", centre + new Vector2(-W * 0.1f, H * 0.4f) * s, 1.05f * s);
            Sprite(thingsLayer, "silo", centre + new Vector2(W * 0.4f, H * 0.28f) * s, 0.85f * s);
            Sprite(thingsLayer, "house", centre + new Vector2(-W * 0.55f, -H * 0.25f) * s, 1.0f * s);
            Sprite(thingsLayer, "tree", centre + new Vector2(W * 0.4f, -H * 0.42f) * s, 0.75f * s);
            Sprite(thingsLayer, "bush", centre + new Vector2(W * 0.05f, -H * 0.55f) * s, 0.6f * s);
            needsSort = true;
        }

        public void SetZoom(float z)
        {
            var b = Svc.Config.balance;
            zoom = Mathf.Clamp(z, b.landMinZoom, b.landMaxZoom);
            content.localScale = Vector3.one * zoom;
        }

        public float Zoom => zoom;

        // ------------------------------------------------------------------ state
        private Kind KindOf(int i)
        {
            var L = Svc.Land;
            if (L.IsYard(i)) return Kind.Yard;
            if (L.IsUnlocked(i)) return Kind.Field;
            return L.IsFrontier(i) ? Kind.Frontier : Kind.Locked;
        }

        public void Refresh()
        {
            var L = Svc.Land;
            foreach (var t in tiles)
            {
                var k = KindOf(t.Index);
                if (k != t.Kind || (k == Kind.Frontier && t.Next != IsNextToOpen(t.Index))) Rebuild(t, k);
                if (k == Kind.Field) UpdateField(t, L.Growth(t.Index));
            }
            if (needsSort) SortThings();
        }

        /// <summary>Puts a tile's drawings in place for its kind: yard, field, frontier (wild + sign) or locked (trees under fog).</summary>
        private static bool IsNextToOpen(int tile)
        {
            var L = Svc.Land;
            return L.Unlocked < L.FieldTiles && L.Order[L.Unlocked] == tile;
        }

        private void Rebuild(TileView t, Kind k)
        {
            t.Kind = k;
            t.Next = k == Kind.Frontier && IsNextToOpen(t.Index);
            if (t.Extras != null) Destroy(t.Extras.gameObject);
            if (t.Bar != null) Destroy(t.Bar.parent.gameObject);
            if (t.ReadyMark != null) Destroy(t.ReadyMark.gameObject);
            t.Plants.Clear();
            t.Bar = null; t.ReadyMark = null; t.PlantsGrown = false;

            t.Extras = new GameObject("Tile" + t.Index, typeof(RectTransform)).GetComponent<RectTransform>();
            t.Extras.SetParent(thingsLayer, false);
            t.Extras.anchorMin = t.Extras.anchorMax = t.Extras.pivot = new Vector2(0.5f, 0.5f);
            t.Extras.sizeDelta = Vector2.zero;
            t.Extras.anchoredPosition = t.Pos;

            switch (k)
            {
                case Kind.Yard:
                    t.Ground.sprite = FarmArt.Get("yard");
                    break;
                case Kind.Field:
                    t.Ground.sprite = FarmArt.Get("grass");
                    // the ploughed soil lies flat under the plants
                    var soil = Sprite(t.Extras, "soil", Vector2.zero, 1f);
                    soil.name = "Soil";
                    BuildPlants(t); // no progress bars: the plants grow (tap a field for the time left)
                    break;
                case Kind.Frontier:
                    t.Ground.sprite = FarmArt.Get("wild");
                    Sprite(t.Extras, Hash(t.Index, 1) > 0.5f ? "bush" : "rock", Offset(t.Index, 2), 0.55f);
                    if (Hash(t.Index, 3) > 0.55f) Sprite(t.Extras, "bush", Offset(t.Index, 4), 0.45f);
                    // a sign on the next field to open, so the player sees where the farm grows next
                    if (IsNextToOpen(t.Index)) Sprite(t.Extras, "sign", new Vector2(W * 0.12f, -H * 0.12f), 0.6f);
                    Fog(t.Extras, 0.3f, 1.0f);
                    break;
                case Kind.Locked:
                    t.Ground.sprite = FarmArt.Get("wild");
                    Sprite(t.Extras, Hash(t.Index, 5) > 0.45f ? "pine" : "tree", Offset(t.Index, 6), 0.7f);
                    if (Hash(t.Index, 7) > 0.4f) Sprite(t.Extras, Hash(t.Index, 8) > 0.5f ? "tree" : "pine", Offset(t.Index, 9), 0.6f);
                    Fog(t.Extras, 0.7f, 1.15f);
                    break;
            }
            needsSort = true;
        }

        /// <summary>A fog puff over a locked tile (PRD LD-2: locked tiles are fogged). It sits in the fog layer, above every tree.</summary>
        private void Fog(RectTransform owner, float alpha, float scale)
        {
            var f = Sprite(owner, "fog", new Vector2(0, H * 0.1f), scale);
            f.color = new Color(1, 1, 1, alpha);
            f.name = "Fog";
            var keep = f.rectTransform.position;
            f.rectTransform.SetParent(fogLayer, true);
            f.rectTransform.position = keep;
            f.gameObject.AddComponent<FogOwner>().Owner = owner;
        }

        private void BuildPlants(TileView t)
        {
            // four plants in a little diamond on the soil
            Vector2[] spots = { new Vector2(0, H * 0.2f), new Vector2(-W * 0.18f, 0), new Vector2(W * 0.18f, 0), new Vector2(0, -H * 0.22f) };
            foreach (var p in spots)
            {
                var img = Sprite(t.Extras, "sprout", p, 0.6f);
                t.Plants.Add(img);
            }
        }

        private void UpdateField(TileView t, float g)
        {
            bool ready = g >= 1f;
            bool grown = g >= 0.35f;
            if (grown != t.PlantsGrown)
            {
                t.PlantsGrown = grown;
                var crop = Svc.Config.crops.Get(Svc.Land.CropOf(t.Index));
                foreach (var p in t.Plants)
                {
                    var sp = grown ? FarmArt.Get("plant", Theme.Hex(crop.color)) : FarmArt.Get("sprout");
                    p.sprite = sp;
                    p.rectTransform.sizeDelta = new Vector2(sp.rect.width, sp.rect.height) * (grown ? 0.7f : 0.6f);
                }
            }
            float scale = grown ? Mathf.Lerp(0.6f, 1f, Mathf.InverseLerp(0.35f, 1f, g)) : Mathf.Lerp(0.5f, 1f, g / 0.35f);
            foreach (var p in t.Plants)
            {
                p.rectTransform.localScale = Vector3.one * scale;
                var wig = p.GetComponent<Wiggle>();
                if (ready && wig == null) { wig = p.gameObject.AddComponent<Wiggle>(); wig.Amount = 4f; wig.Speed = 3f + Hash(t.Index, 11) * 2f; }
                if (!ready && wig != null) { Destroy(wig); p.transform.localRotation = Quaternion.identity; }
            }
            if (t.Bar != null)
            {
                t.Bar.parent.gameObject.SetActive(!ready);
                if (!ready) Ui.SetBar(t.Bar, g);
            }
            if (ready && t.ReadyMark == null)
            {
                // a small "ready" bubble with the crop's icon, bobbing above the field
                var b = Ui.Image(uiLayer, "Ready", Theme.White, Icons.CircleSprite).rectTransform;
                b.anchorMin = b.anchorMax = new Vector2(0.5f, 0.5f);
                b.sizeDelta = new Vector2(70, 70);
                b.anchoredPosition = t.Pos + new Vector2(0, H * 0.7f);
                var tick = Ui.Icon(b, Icons.Crop(Svc.Land.CropOf(t.Index)), Ui.Center, Vector2.zero, 50);
                tick.raycastTarget = false;
                b.GetComponent<Image>().raycastTarget = false;
                b.gameObject.AddComponent<Bob>();
                t.ReadyMark = b;
            }
            if (!ready && t.ReadyMark != null) { Destroy(t.ReadyMark.gameObject); t.ReadyMark = null; }
        }

        /// <summary>Things further back are drawn first, so nearer things stand in front of them.</summary>
        private void SortThings()
        {
            needsSort = false;
            var list = new List<RectTransform>();
            foreach (Transform c in thingsLayer) list.Add((RectTransform)c);
            list.Sort((a, b) => b.anchoredPosition.y.CompareTo(a.anchoredPosition.y));
            for (int i = 0; i < list.Count; i++) list[i].SetSiblingIndex(i);
        }

        // ------------------------------------------------------------------ reveal (PRD LD-3)
        /// <summary>The newest fields open: the fog lifts, the trees fade and the soil pops in.</summary>
        public void PlayReveals(int n)
        {
            if (n <= 0) return;
            var order = Svc.Land.Order;
            for (int k = 0; k < n; k++)
            {
                int idx = Svc.Land.Unlocked - 1 - k;
                if (idx < 0) break;
                StartCoroutine(Reveal(tiles[order[idx]], k * 0.25f));
            }
            Toast.Show(n == 1 ? "New field unlocked!" : $"{n} new fields unlocked!");
        }

        private IEnumerator Reveal(TileView t, float delay)
        {
            // a temporary fog and trees over the new field, then they clear away
            var cover = new GameObject("Reveal", typeof(RectTransform)).GetComponent<RectTransform>();
            cover.SetParent(fogLayer, false);
            cover.anchorMin = cover.anchorMax = cover.pivot = new Vector2(0.5f, 0.5f);
            cover.anchoredPosition = t.Pos;
            var group = cover.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            Sprite(cover, "tree", Offset(t.Index, 6), 0.7f);
            var fog = Sprite(cover, "fog", new Vector2(0, H * 0.1f), 1.35f);
            if (t.Extras != null) t.Extras.localScale = Vector3.one * 0.3f;
            yield return new WaitForSecondsRealtime(0.35f + delay);
            Sfx.Play(Sfx.Kind.Claim, 0.5f);
            float time = 0f;
            while (time < 0.6f)
            {
                time += Time.unscaledDeltaTime;
                float k = time / 0.6f;
                group.alpha = 1f - k;
                fog.rectTransform.localScale = Vector3.one * (1f + k * 0.6f);
                yield return null;
            }
            Destroy(cover.gameObject);
            if (t.Extras != null) yield return Tween.Punch(t.Extras, 1f, 0.45f);
        }

        // ------------------------------------------------------------------ taps
        private void Tap(int tile)
        {
            if (scroll.velocity.sqrMagnitude > 400f) return; // a drag that ended on a tile is not a tap
            var L = Svc.Land;
            var t = tiles[tile];
            switch (t.Kind)
            {
                case Kind.Yard:
                    Toast.Show("Your farm. Play to grow it!");
                    break;
                case Kind.Field:
                    if (L.Growth(tile) >= 1f)
                    {
                        string crop = L.CropOf(tile);
                        if (L.Harvest(tile))
                        {
                            Sfx.Play(Sfx.Kind.Coin, 0.6f);
                            foreach (var p in t.Plants)
                            {
                                var copy = Instantiate(p.gameObject, transform.root).GetComponent<RectTransform>();
                                var target = lobby != null && lobby.TradingButton != null ? lobby.TradingButton.position : p.transform.position;
                                StartCoroutine(Tween.Fly(copy, p.transform.position, target, 0.6f, null));
                            }
                            Toast.Show($"+{Svc.Config.balance.fieldYield} {Svc.Config.crops.Get(crop).name} (in Trading)");
                            Refresh();
                        }
                    }
                    else Toast.Show("Ready in " + TimeService.Format(L.UntilReady(tile)));
                    break;
                case Kind.Frontier:
                    Toast.Show(L.UnlockHint()); // PRD LD-5
                    StartCoroutine(Tween.Punch(t.Extras, 1f, 0.3f));
                    break;
                default:
                    Toast.Show("Keep playing to explore more land");
                    break;
            }
        }

        // ------------------------------------------------------------------ small helpers
        private static float Hash(int i, int salt)
        {
            float h = Mathf.Sin(i * 12.9898f + salt * 78.233f) * 43758.5453f;
            return h - Mathf.Floor(h);
        }

        /// <summary>A fixed random spot inside a tile (so the wild land looks the same every time).</summary>
        private static Vector2 Offset(int i, int salt)
        {
            float a = Hash(i, salt) - 0.5f, b = Hash(i, salt + 50) - 0.5f;
            return new Vector2((a - b) * W * 0.35f, -(a + b) * H * 0.35f);
        }
    }

    /// <summary>Removes a fog puff when the tile that owns it is rebuilt (the fog lives in its own layer).</summary>
    public class FogOwner : MonoBehaviour
    {
        public RectTransform Owner;
        private void LateUpdate() { if (Owner == null) Destroy(gameObject); }
    }

    /// <summary>Gentle up and down bob (the "ready to harvest" bubble).</summary>
    public class Bob : MonoBehaviour
    {
        private Vector2 start;
        private bool init;
        private void Update()
        {
            var rt = (RectTransform)transform;
            if (!init) { start = rt.anchoredPosition; init = true; }
            rt.anchoredPosition = start + new Vector2(0, Mathf.Sin(Time.unscaledTime * 3f) * 8f);
        }
    }
}
