using System;
using System.Collections.Generic;
using UnityEngine;

namespace TerritoryIO.V2
{
    /// <summary>
    /// The lobby land (PRD LD-1..6): a grid of tiles, locked (fog) or unlocked (a field). In the middle is the
    /// farmyard (barn, farmhouse, silo; back office landYardSize), always open. Fields unlock around it, ring
    /// by ring, as the player progresses (back office: landUnlockRule = levels or stars). Every unlocked
    /// tile is a field that grows a crop; when it is ready the player taps it to harvest (this is the "land
    /// farming loop" the season pass corn missions need).
    /// </summary>
    public class LandProgressService
    {
        public event Action<int> OnTileUnlocked;
        public event Action<int, string, int> OnHarvested; // tile, crop, amount

        private readonly SaveService save;
        private readonly TimeService time;
        private readonly BalanceConfig cfg;
        private List<int> order;
        private int[] rank;
        private int orderW, orderH, orderYard = -1;
        private SaveData D => save.Data;

        public LandProgressService(SaveService save, TimeService time, BalanceConfig cfg)
        {
            this.save = save; this.time = time; this.cfg = cfg;
            StartLand();
        }

        /// <summary>The first open fields of a new player.</summary>
        public void StartLand()
        {
            if (D.unlockedTiles < cfg.landStartUnlocked)
            {
                D.unlockedTiles = cfg.landStartUnlocked;
                D.revealedTiles = Mathf.Max(D.revealedTiles, cfg.landStartUnlocked);
                save.MarkDirty();
            }
        }

        public int Width => Mathf.Max(2, cfg.landWidth);
        public int Height => Mathf.Max(2, cfg.landHeight);
        public int TileCount => Width * Height;
        /// <summary>Fields the land can have (every tile but the farmyard).</summary>
        public int FieldTiles => Order.Count;
        public int Unlocked => Mathf.Min(FieldTiles, D.unlockedTiles);

        /// <summary>Side of the square farmyard in the middle (0 = no farmyard).</summary>
        public int YardSize => Mathf.Clamp(cfg.landYardSize, 0, Mathf.Min(Width, Height) - 1);

        /// <summary>A farmyard tile (barn, farmhouse, silo): always open, never a field.</summary>
        public bool IsYard(int tile)
        {
            int k = YardSize;
            if (k <= 0) return false;
            int x0 = (Width - k) / 2, y0 = (Height - k) / 2, x = tile % Width, y = tile / Width;
            return x >= x0 && x < x0 + k && y >= y0 && y < y0 + k;
        }

        /// <summary>Field tiles in unlock order: from the farmyard outward, ring by ring.</summary>
        public List<int> Order
        {
            get
            {
                if (order != null && orderW == Width && orderH == Height && orderYard == YardSize) return order;
                orderW = Width; orderH = Height; orderYard = YardSize;
                order = new List<int>();
                for (int i = 0; i < TileCount; i++) if (!IsYard(i)) order.Add(i);
                float cx = (Width - 1) * 0.5f, cy = (Height - 1) * 0.5f;
                order.Sort((a, b) =>
                {
                    float da = Dist(a, cx, cy), db = Dist(b, cx, cy);
                    return da != db ? da.CompareTo(db) : a.CompareTo(b);
                });
                rank = new int[TileCount];
                for (int i = 0; i < rank.Length; i++) rank[i] = int.MaxValue;
                for (int i = 0; i < order.Count; i++) rank[order[i]] = i;
                return order;
            }
        }

        private float Dist(int i, float cx, float cy)
        {
            float x = i % Width - cx, y = i / Width - cy;
            return Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) * 10f + Mathf.Atan2(y, x); // rings, then around
        }

        public bool IsUnlocked(int tile)
        {
            if (tile < 0 || tile >= TileCount) return false;
            if (IsYard(tile)) return true;
            _ = Order; // builds the rank table
            return rank[tile] < Unlocked;
        }

        /// <summary>An unlocked tile that is a field (not the farmyard).</summary>
        public bool IsField(int tile) => !IsYard(tile) && IsUnlocked(tile);

        /// <summary>A locked tile next to an unlocked one (tapping it says how to unlock it, PRD LD-5).</summary>
        public bool IsFrontier(int tile)
        {
            if (IsUnlocked(tile)) return false;
            int x = tile % Width, y = tile / Width;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int nx = x + dx, ny = y + dy;
                if ((dx != 0 || dy != 0) && nx >= 0 && ny >= 0 && nx < Width && ny < Height && IsUnlocked(ny * Width + nx)) return true;
            }
            return false;
        }

        /// <summary>How the next tile is unlocked, for the frontier toast.</summary>
        public string UnlockHint()
        {
            if (cfg.landUnlockRule == "stars")
            {
                int need = (Unlocked - cfg.landStartUnlocked + 1) * Mathf.Max(1, cfg.starsPerTile) - D.stars;
                return $"Earn {Mathf.Max(1, need)} more star{(need == 1 ? "" : "s")} to unlock";
            }
            int per = Mathf.Max(1, cfg.tilesPerLevelPassed);
            return per == 1 ? "Pass the next level to unlock" : $"Pass levels to unlock ({per} tiles per level)";
        }

        /// <summary>Recomputes the unlocked count from progress; unlocks new tiles (with the reveal in the lobby).</summary>
        public void Recompute()
        {
            int target = cfg.landUnlockRule == "stars"
                ? cfg.landStartUnlocked + D.stars / Mathf.Max(1, cfg.starsPerTile)
                : cfg.landStartUnlocked + D.levelsPassed * Mathf.Max(0, cfg.tilesPerLevelPassed);
            target = Mathf.Min(FieldTiles, target);
            while (D.unlockedTiles < target)
            {
                int tile = Order[D.unlockedTiles];
                D.unlockedTiles++;
                Plant(tile);
                save.MarkDirty();
                Svc.Analytics.Log("land_tile_unlocked", "tile", tile, "count", D.unlockedTiles);
                OnTileUnlocked?.Invoke(tile);
            }
        }

        /// <summary>Unlocks one more tile (debug panel).</summary>
        public void DebugUnlock()
        {
            if (D.unlockedTiles >= FieldTiles) return;
            int tile = Order[D.unlockedTiles];
            D.unlockedTiles++;
            Plant(tile);
            save.MarkDirty();
            Svc.Analytics.Log("land_tile_unlocked", "tile", tile, "count", D.unlockedTiles, "source", "debug");
            OnTileUnlocked?.Invoke(tile);
        }

        public void DebugReset()
        {
            D.unlockedTiles = cfg.landStartUnlocked;
            D.revealedTiles = cfg.landStartUnlocked;
            D.fields.Clear();
            save.MarkDirty();
        }

        // ------------------------------------------------------------------ fields
        public string CropOf(int tile)
        {
            var list = Svc.Config.crops.list;
            int k = (tile * 7 + tile / Width) % 5;
            if (k < 3 || list.Count < 2) return list[0].id;  // mostly the player's corn
            return list[1].id;
        }

        private FieldState Field(int tile, bool create)
        {
            foreach (var f in D.fields) if (f.tile == tile) return f;
            if (!create) return null;
            var n = new FieldState { tile = tile, plantedAt = time.Now - (long)(cfg.fieldGrowMinutes * 60) }; // first crop is ready
            D.fields.Add(n);
            return n;
        }

        private void Plant(int tile) => Field(tile, true);

        /// <summary>0..1 growth of an unlocked tile's crop (1 = ready to harvest).</summary>
        public float Growth(int tile)
        {
            if (!IsField(tile)) return 0f;
            var f = Field(tile, true);
            float grow = Mathf.Max(1f, cfg.fieldGrowMinutes * 60f);
            return Mathf.Clamp01((time.Now - f.plantedAt) / grow);
        }

        public TimeSpan UntilReady(int tile)
        {
            var f = Field(tile, true);
            return TimeSpan.FromSeconds(Math.Max(0, f.plantedAt + cfg.fieldGrowMinutes * 60 - time.Now));
        }

        public bool Harvest(int tile)
        {
            if (!IsField(tile) || Growth(tile) < 1f) return false;
            var f = Field(tile, true);
            f.plantedAt = time.Now;
            string crop = CropOf(tile);
            int got = Svc.Inventory.Add(crop, cfg.fieldYield, "field_harvest");
            save.MarkDirty();
            if (crop == "corn" && got > 0) GameEventBus.CornHarvested(got);
            Svc.Analytics.Log("field_harvested", "tile", tile, "crop", crop, "amount", got);
            OnHarvested?.Invoke(tile, crop, got);
            return true;
        }

        /// <summary>Tiles unlocked since the lobby last showed them (they play the reveal animation once).</summary>
        public int TakeNewReveals()
        {
            int n = Mathf.Max(0, Unlocked - D.revealedTiles);
            D.revealedTiles = Unlocked;
            if (n > 0) save.MarkDirty();
            return n;
        }
    }
}
