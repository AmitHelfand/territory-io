using System.Collections.Generic;
using UnityEngine;

namespace TerritoryIO.V2
{
    /// <summary>
    /// Levels and round results (PRD architecture, "Round results"):
    ///  - The whole map in one game (winSharePercent, any try, revives included): the bonus level comes next, and it
    ///    gives the larger coin amount. It waits in the save until it is finished.
    ///  - 100% added up over several tries: the basic coins.
    ///  - Lose: coinsOnLoss (0).
    /// Passing a level: next level, stars, land tiles, the "Pass X levels" mission.
    /// Produce collected in the game moves to Trading at the end (PRD EL-1..5).
    /// </summary>
    public class ProgressService
    {
        private readonly SaveService save;
        private readonly BalanceConfig cfg;
        private SaveData D => save.Data;

        public ProgressService(SaveService save, BalanceConfig cfg) { this.save = save; this.cfg = cfg; }

        public int Level => Mathf.Max(1, D.level);
        public float LevelProgress => D.levelProgress;
        public int NextTry => D.levelTries + 1;
        /// <summary>The player level used to scale mission targets.</summary>
        public int PlayerLevel => Level;

        public RoundSetup MainSetup()
        {
            int lvl = Level;
            return new RoundSetup
            {
                Mode = RoundMode.Main, Level = lvl, Try = NextTry, LevelProgress = D.levelProgress,
                Profile = Svc.Config.difficulty.ForLevel(lvl, Svc.AbGroup),
                Seed = lvl * 7919 + D.levelTries * 31 + D.gamesPlayed,
                AllowRevive = true, GivesProduce = true, MissionsCount = true,
            };
        }

        /// <summary>
        /// Pays the fuel and prepares the next game: a live event, or the main level when ev is null.
        /// A bonus level that is waiting comes before the next main level, and it is free.
        /// False = not enough fuel, nothing changed.
        /// </summary>
        public bool TryStartRound(ActiveEvent ev, string reason)
        {
            if (ev == null && BonusWaiting) { RoundSetup.Next = BonusSetup(); return true; }
            if (!Svc.Currency.TrySpend(Currency.Fuel, ev != null ? ev.Def.entryFuel : cfg.fuelPerRound, reason)) return false;
            RoundSetup.Next = ev != null ? Svc.LiveOps.SetupFor(ev) : MainSetup();
            return true;
        }

        // ------------------------------------------------------------------ tiers (a ladder by stars, content open in the PRD)
        /// <summary>The tier the player's stars reach now (0 = the first).</summary>
        public int CurrentTier
        {
            get
            {
                int stars = Svc.Currency.Get(Currency.Stars), current = 0;
                var list = Svc.Config.tiers.list;
                for (int i = 0; i < list.Count; i++) if (stars >= list[i].stars) current = i;
                return current;
            }
        }

        /// <summary>A new tier was reached since the Tiers screen was last opened (the dot on the Tiers button, PRD BB-3).</summary>
        public bool HasNewTier => CurrentTier > D.tierSeen;
        public void SeenTier() { if (D.tierSeen != CurrentTier) { D.tierSeen = CurrentTier; save.MarkDirty(); } }

        /// <summary>The player won a bonus level and has not finished it yet.</summary>
        public bool BonusWaiting => D.bonusWaiting;

        public RoundSetup BonusSetup()
        {
            var p = Svc.Config.difficulty.For(Mathf.Max(1, Level - 1), Svc.AbGroup);
            // the map of the level that was won, with as much land as the round map it had before
            string map = Svc.Config.difficulty.MapOf(Mathf.Max(1, Level - 1));
            if (map == "") map = "circle";
            float side = p.mapSize * 0.8f * Mathf.Sqrt(MapOutlines.Used("circle") / MapOutlines.Used(map));
            var bonus = new DifficultyProfile
            {
                id = "bonus", botCount = cfg.bonusBots, mapSize = Mathf.RoundToInt(side), mapShape = map,
                aggression = 0.1f, speedMultiplier = 0.75f, reactionDelay = 1f, visionRadius = 6f, botGreed = 4f,
                minSpawnDistance = p.minSpawnDistance, roundSeconds = cfg.bonusSeconds, revivesPerGame = cfg.bonusRevives,
            };
            return new RoundSetup { Mode = RoundMode.Bonus, Level = Level - 1, Try = 1, Profile = bonus, Seed = D.gamesPlayed * 13 + 5, AllowRevive = true, GivesProduce = true };
        }

        /// <summary>Applies a finished main-mode or bonus game: coins, level progress, produce. Fills result's reward fields.</summary>
        public void Apply(GameResult r)
        {
            D.gamesPlayed++;
            if (r.Mode == RoundMode.Bonus)
            {
                r.Coins = cfg.bonusCoinsMin + Mathf.RoundToInt(r.BestShare * cfg.bonusCoinsPerPercent);
                Svc.Currency.Add(Currency.Coins, r.Coins, "bonus_level");
                r.Headline = "Bonus level!";
                D.bonusWaiting = false;
            }
            else if (r.Mode == RoundMode.Main)
            {
                D.levelTries++;
                r.LevelProgressBefore = D.levelProgress;
                bool single = r.Reached100;
                D.levelProgress = Mathf.Min(100f, D.levelProgress + r.BestShare);
                if (single) D.levelProgress = 100f;
                r.LevelProgressAfter = D.levelProgress;

                if (D.levelProgress >= 100f)
                {
                    bool bonus = single && (!cfg.bonusOnlyOnFirstTry || r.Try == 1);
                    r.BonusEarned = bonus;
                    if (bonus) D.bonusWaiting = true;
                    if (!bonus)
                    {
                        r.Coins = cfg.coinsBasic;
                        Svc.Currency.Add(Currency.Coins, r.Coins, "level_100_accumulated");
                    }
                    r.Headline = bonus ? "Map complete!" : "Level complete!";
                    PassLevel(r);
                }
                else
                {
                    r.Coins = cfg.coinsOnLoss;
                    if (r.Coins > 0) Svc.Currency.Add(Currency.Coins, r.Coins, "loss");
                    r.Headline = $"Level {r.Level}: {Mathf.FloorToInt(D.levelProgress)}%";
                }
            }
            save.MarkDirty();
        }

        private void PassLevel(GameResult r)
        {
            r.LevelPassed = true;
            int passed = D.level;
            D.level++;
            D.levelProgress = 0f;
            D.levelTries = 0;
            D.levelsPassed++;
            if (cfg.starsPerLevelPassed > 0)
            {
                Svc.Currency.Add(Currency.Stars, cfg.starsPerLevelPassed, "level_passed");
                r.Rewards.Add(new Reward("Stars", cfg.starsPerLevelPassed));
            }
            Svc.Land.Recompute();
            Svc.Analytics.Log("level_passed", "level", passed, "tries", r.Try, "single", r.Reached100);
            GameEventBus.LevelPassed(passed);
        }

        /// <summary>
        /// Moves the game's produce to the Trading inventory. Saved in one safe write together with the game id,
        /// so closing the app during the transfer never loses or doubles produce (PRD EL-5).
        /// </summary>
        public List<CropAmount> TransferProduce(GameResult r)
        {
            var moved = new List<CropAmount>();
            if (D.pendingTransferId == r.GameId) return moved; // already moved
            bool died = r.EndedBy == "death" || r.EndedBy == "revive_death" || r.EndedBy == "fell" || r.Abandoned;
            r.ProduceKeptPercent = died ? Mathf.Clamp(cfg.produceKeptOnDeathPercent, 0f, 100f) : 100f;
            Deliver(r.Produce, r.ProduceKeptPercent, "round_" + r.Mode, moved, out r.ProduceNoRoom);
            D.pendingTransferId = r.GameId;
            D.pendingProduce.Clear(); // the same write that adds it to the inventory
            save.SaveNow();
            return moved;
        }

        private void Deliver(List<CropAmount> produce, float keptPercent, string reason, List<CropAmount> moved, out int noRoom)
        {
            noRoom = 0;
            foreach (var p in produce)
            {
                int n = Mathf.FloorToInt(p.amount * keptPercent / 100f + 0.001f);
                if (n <= 0) continue;
                int got = Svc.Inventory.Add(p.crop, n, reason);
                noRoom += n - got;
                if (got > 0) moved.Add(new CropAmount(p.crop, got));
            }
            if (moved.Count > 0)
            {
                D.tradingNew = true;
                D.lastDelivery = moved;
            }
            foreach (var m in moved) Svc.Analytics.Log("level_end_produce", "crop", m.crop, "amount", m.amount);
        }

        /// <summary>Remembers the balances of the game being played, in case the app is closed before it ends.</summary>
        public void KeepRoundProduce(RoundSim sim)
        {
            D.pendingProduce.Clear();
            foreach (var kv in sim.Produce)
            {
                int n = Mathf.FloorToInt(kv.Value);
                if (n > 0) D.pendingProduce.Add(new CropAmount(kv.Key, n));
            }
            save.MarkDirty();
        }

        /// <summary>At app start: a main game that was cut off by closing the app was still a try of its level (PRD EX-12).</summary>
        public void CountClosedTry(GameSummary g)
        {
            if (g == null || g.mode != RoundMode.Main.ToString() || g.level != D.level) return;
            D.levelTries++;
            save.MarkDirty();
        }

        /// <summary>
        /// At app start: the last game never ended because the app was closed. Its produce arrives now, by the same
        /// rule as leaving a game (PRD 10: quitting mid-game = dying without a revive).
        /// </summary>
        public List<CropAmount> RecoverProduce()
        {
            var moved = new List<CropAmount>();
            if (D.pendingProduce.Count == 0) return moved;
            var waiting = new List<CropAmount>(D.pendingProduce);
            Deliver(waiting, Mathf.Clamp(cfg.produceKeptOnDeathPercent, 0f, 100f), "round_closed", moved, out _);
            D.pendingProduce.Clear();
            save.SaveNow();
            return moved;
        }
    }
}
