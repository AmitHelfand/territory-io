using System.Collections.Generic;
using TerritoryIO.View;
using UnityEngine;

namespace TerritoryIO.Gameplay
{
    /// <summary>
    /// GameManager part: the BONUS LEVEL. Own bonusPercent (75%) of a level in one life and a big "75%" rises up the
    /// screen; then you play Antarctica: no enemies, bonusSeconds on the clock, and crops lying everywhere, yours (corn)
    /// mixed with others. Take land with crops in it: every corn you take pays bonusCoinsPerCrop coins.
    /// Afterwards the next level starts. All numbers are in the back office (Excel sheet "Main settings").
    /// </summary>
    public partial class GameManager
    {
        /// <summary>The bonus level is being played (Antarctica).</summary>
        public bool InBonus { get; private set; }
        /// <summary>Seconds left in the bonus level.</summary>
        public float BonusTimeLeft { get; private set; }
        /// <summary>Your crops (corn) taken in the bonus level, and how many there were.</summary>
        public int BonusTaken { get; private set; }
        public int BonusTotal { get; private set; }
        /// <summary>Your crop in the bonus level (corn).</summary>
        public int BonusCrop => Crops.ForPlayer(1);
        /// <summary>Seconds the "75%" sign rises before the bonus level starts.</summary>
        public const float BonusSignSeconds = 2.8f;
        /// <summary>The "75%" sign is on screen (the level was just finished with the bonus).</summary>
        public bool ShowingBonusSign => State == GameState.Victory && BonusEarned && !InBonus;
        /// <summary>0 → 1 while the sign rises.</summary>
        public float BonusSignProgress => Mathf.Clamp01((Time.unscaledTime - endTime) / BonusSignSeconds);

        private struct BonusItem
        {
            public Vector2Int Cell;
            public int Crop;
            public GameObject View;
        }

        private readonly List<BonusItem> bonusItems = new List<BonusItem>();

        /// <summary>Starts the bonus level (after the 75% sign). The level you just finished is already counted.</summary>
        private void StartBonusLevel()
        {
            InBonus = true;
            BuildWorld(startedFromMenu);
        }

        /// <summary>Bonus level rules on the running settings: no enemies, no prizes, no challenges, one life.</summary>
        private void SetUpBonusSettings()
        {
            run.botCount = 0;
            run.enableCrown = false;
            run.enableSword = false;
            run.enableNitro = false;
            run.enableGhost = false;
            run.enableExplosion = false;
            run.enableChallenge = false;
            run.livesPerLevel = 1;
            run.winPercent = 100f;
        }

        /// <summary>Puts the crops on the map and starts the clock (called by StartRound in the bonus level).</summary>
        private void StartBonus()
        {
            ClearBonusItems();
            BonusTimeLeft = Mathf.Max(5f, run.bonusSeconds);
            BonusTaken = 0;
            BonusTotal = 0;
            int count = Mathf.Clamp(run.bonusCrops, 1, 400);
            float ownShare = Mathf.Clamp01(run.bonusOwnCropPercent / 100f);
            float size = 1.6f * Res;
            int gap = Mathf.Max(1, Mathf.RoundToInt(2.2f * Res));
            for (int i = 0; i < count; i++)
            {
                if (!TryFindBonusCell(gap, out Vector2Int cell)) break;
                int crop = rng.NextDouble() < ownShare ? BonusCrop : OtherCrop();
                if (crop == BonusCrop) BonusTotal++;
                var go = new GameObject(Crops.Names[crop]);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = SpriteFactory.Crop(crop);
                sr.sortingOrder = 7; // above land and trails, below heads
                go.transform.position = new Vector3(cell.x + 0.5f, cell.y + 0.5f, 0f);
                go.transform.localScale = Vector3.one * size;
                bonusItems.Add(new BonusItem { Cell = cell, Crop = crop, View = go });
            }
            SetNews($"BONUS!  Take the land with the {Crops.Names[BonusCrop].ToUpperInvariant()}:  +{run.bonusCoinsPerCrop} coins each", 4f);
        }

        private int OtherCrop()
        {
            int c = rng.Next(Crops.Count - 1);
            return c >= BonusCrop ? c + 1 : c;
        }

        /// <summary>A free cell (not yours, not hugging the edge) at least gap cells from every other crop.</summary>
        private bool TryFindBonusCell(int gap, out Vector2Int cell)
        {
            for (int attempt = 0; attempt < 300; attempt++)
            {
                cell = new Vector2Int(rng.Next(1, Grid.Width - 1), rng.Next(1, Grid.Height - 1));
                if (!IsGoodCrownCell(cell, Human.Id) || Grid.GetOwner(cell.x, cell.y) != 0) continue;
                bool near = false;
                foreach (BonusItem b in bonusItems)
                    if (Mathf.Abs(b.Cell.x - cell.x) < gap && Mathf.Abs(b.Cell.y - cell.y) < gap) { near = true; break; }
                if (!near) return true;
            }
            cell = default;
            return false;
        }

        /// <summary>Runs the clock and pays for the corn you took (called every frame in the bonus level).</summary>
        private void UpdateBonus(float dt)
        {
            if (State != GameState.Playing) return;
            int ownLeft = 0;
            for (int i = bonusItems.Count - 1; i >= 0; i--)
            {
                BonusItem b = bonusItems[i];
                if (Grid.GetOwner(b.Cell.x, b.Cell.y) != Human.Id)
                {
                    if (b.Crop == BonusCrop) ownLeft++;
                    continue;
                }
                // Harvested: yours pays, the others just disappear.
                if (b.View != null) Destroy(b.View);
                bonusItems.RemoveAt(i);
                if (b.Crop != BonusCrop) continue;
                BonusTaken++;
                AddCoins(run.bonusCoinsPerCrop);
                SetNews($"+{run.bonusCoinsPerCrop} coins!  {BonusTaken} {Crops.Names[BonusCrop].ToLowerInvariant()}");
                VibrateOnPrize();
            }

            BonusTimeLeft -= dt;
            if (ownLeft == 0 && BonusTotal > 0) EndBonus($"You took all the {Crops.Names[BonusCrop].ToLowerInvariant()}!");
            else if (BonusTimeLeft <= 0f) EndBonus("Time's up!");
        }

        /// <summary>The bonus level is over (time up, all taken, or you died): the panel shows the coins.</summary>
        private void EndBonus(string reason)
        {
            if (!InBonus || State != GameState.Playing) return;
            BonusTimeLeft = Mathf.Max(0f, BonusTimeLeft);
            int coins = BonusTaken * run.bonusCoinsPerCrop;
            State = GameState.Victory;
            EndReason = $"{reason}  {BonusTaken} {Crops.Names[BonusCrop].ToLowerInvariant()} = +{coins} coins";
            EndPercent = Grid.AreaPercent(Human.Id);
            EndRank = 0;
            endTime = Time.unscaledTime;
        }

        private void ClearBonusItems()
        {
            foreach (BonusItem b in bonusItems)
                if (b.View != null) Destroy(b.View);
            bonusItems.Clear();
        }
    }
}
