using System;
using System.Collections.Generic;
using UnityEngine;

namespace TerritoryIO.V2
{
    // =====================================================================================================
    // VERSION 2 CONFIG. Every number of version 2 lives here (PRD: "nothing is hardcoded").
    //
    // Three layers, the last one wins:
    //   1. The defaults written below (used when nothing else is set).
    //   2. Your asset: Project window > Assets/_Project/Resources > right-click > Create > Territory.io V2 >
    //      Config, name it exactly "V2Config". Change values in the Inspector.
    //   3. The back office: BackOffice/Territory_V2_BackOffice.xlsx -> BackOffice/settings_v2.json
    //      (made by GitHub), downloaded by every player when the game opens. Same names as below.
    //
    // The PRD asks for separate configs (BalanceConfig, SeasonConfig, MissionConfig, StoreConfig, ...).
    // They are the sections of this one asset, so one file and one download carry them all.
    // =====================================================================================================
    [CreateAssetMenu(menuName = "Territory.io V2/Config", fileName = "V2Config")]
    public class V2Config : ScriptableObject
    {
        public BalanceConfig balance = new BalanceConfig();
        public CropConfig crops = new CropConfig();
        public DifficultyConfig difficulty = new DifficultyConfig();
        public PrizeConfig prizes = new PrizeConfig();
        public FeedbackConfig feedback = new FeedbackConfig();
        public MetricsConfig metrics = new MetricsConfig();
        public SeasonConfig season = new SeasonConfig();
        public MissionConfig missions = new MissionConfig();
        public StoreConfig store = new StoreConfig();
        public TradingConfig trading = new TradingConfig();
        public CraftingConfig crafting = new CraftingConfig();
        public LiveOpsConfig liveOps = new LiveOpsConfig();
        public TiersConfig tiers = new TiersConfig();
        public UITheme theme = new UITheme();

        /// <summary>The running copy (your asset + back office). Never edits your asset file.</summary>
        public static V2Config Current { get; private set; }

        public static V2Config Load()
        {
            if (Current != null) return Current;
            var asset = Resources.Load<V2Config>("V2Config");
            Current = asset != null ? Instantiate(asset) : CreateInstance<V2Config>();
            Current.name = "V2Config (running)";
            Current.EnsureDefaults();
            return Current;
        }

        /// <summary>Fills lists that are empty (a new asset, or a back office sheet left empty) with the defaults.</summary>
        public void EnsureDefaults()
        {
            if (crops.list == null || crops.list.Count == 0) crops.list = CropConfig.Defaults();
            if (difficulty.profiles == null || difficulty.profiles.Count == 0) difficulty.profiles = DifficultyConfig.Defaults();
            if (difficulty.levelSizes == null || difficulty.levelSizes.Count == 0) difficulty.levelSizes = DifficultyConfig.DefaultSizes();
            if (prizes.list == null || prizes.list.Count == 0) prizes.list = PrizeConfig.Defaults();
            if (feedback.tiers == null || feedback.tiers.Count != 3) feedback.tiers = FeedbackConfig.DefaultTiers();
            if (feedback.events == null || feedback.events.Count == 0) feedback.events = FeedbackConfig.DefaultEvents();
            if (feedback.variants == null || feedback.variants.Count == 0) feedback.variants = FeedbackConfig.DefaultVariants();
            if (season.levels == null || season.levels.Count == 0) season.levels = SeasonConfig.Defaults();
            if (missions.list == null || missions.list.Count == 0) missions.list = MissionConfig.Defaults();
            if (store.promos == null || store.promos.Count == 0) store.promos = StoreConfig.DefaultPromos();
            if (store.gemPacks == null || store.gemPacks.Count == 0) store.gemPacks = StoreConfig.DefaultGemPacks();
            if (store.coinOffers == null || store.coinOffers.Count == 0) store.coinOffers = StoreConfig.DefaultCoinOffers();
            if (store.harvestOffers == null || store.harvestOffers.Count == 0) store.harvestOffers = StoreConfig.DefaultHarvestOffers();
            if (store.freeGiftTable == null || store.freeGiftTable.Count == 0) store.freeGiftTable = StoreConfig.DefaultFreeGifts();
            if (store.adGiftTable == null || store.adGiftTable.Count == 0) store.adGiftTable = StoreConfig.DefaultAdGifts();
            if (store.freeGemSteps == null || store.freeGemSteps.Count == 0) store.freeGemSteps = new List<int> { 1, 2, 3 };
            if (trading.orderTemplates == null || trading.orderTemplates.Count == 0) trading.orderTemplates = TradingConfig.DefaultOrders();
            if (trading.exchange == null || trading.exchange.Count == 0) trading.exchange = TradingConfig.DefaultExchange();
            if (liveOps.events == null || liveOps.events.Count == 0) liveOps.events = LiveOpsConfig.Defaults();
            if (liveOps.tournamentRewards == null || liveOps.tournamentRewards.Count == 0) liveOps.tournamentRewards = LiveOpsConfig.DefaultTournamentRewards();
            if (tiers.list == null || tiers.list.Count == 0) tiers.list = TiersConfig.Defaults();
        }
    }

    /// <summary>One reward: type is Coins, Gems, Fuel, Stars, SeasonPoints or Produce (then crop says which).</summary>
    [Serializable]
    public class Reward
    {
        public string type = "Coins";
        public int amount = 10;
        public string crop = "";
        public Reward() { }
        public Reward(string type, int amount, string crop = "") { this.type = type; this.amount = amount; this.crop = crop; }
        public override string ToString() => type == "Produce" ? amount + " " + crop : amount + " " + type;
    }

    // ------------------------------------------------------------------------------------------ balance
    [Serializable]
    public class BalanceConfig
    {
        [Header("Starting wallet")]
        public int startCoins = 100;
        public int startGems = 10;
        public int startStars = 0;

        [Header("Fuel (spent to start a round)")]
        public int fuelMax = 5;
        [Tooltip("Minutes for 1 fuel to come back (also while the app is closed).")]
        public float fuelRegenMinutes = 20f;
        public int fuelPerRound = 1;
        [Tooltip("Gems to fill the fuel tank in the Not enough fuel popup.")]
        public int fuelRefillGems = 10;
        [Tooltip("Not enough fuel popup: watch a rewarded ad for this much fuel (0 = no ad button).")]
        public int fuelAdAmount = 1;

        [Header("Lobby land (the farm that grows as you progress)")]
        public int landWidth = 12;
        public int landHeight = 12;
        public int landStartUnlocked = 4;
        [Tooltip("Side of the farmyard in the middle of the land (barn, farmhouse, silo), in tiles. 0 = no farmyard.")]
        public int landYardSize = 2;
        [Tooltip("How the land grows: 'levels' = tiles per level passed, 'stars' = 1 tile per starsPerTile stars.")]
        public string landUnlockRule = "levels";
        public int tilesPerLevelPassed = 1;
        public int starsPerTile = 1;
        [Tooltip("Minutes a lobby field needs to grow before you can harvest it.")]
        public float fieldGrowMinutes = 30f;
        [Tooltip("Produce from harvesting one lobby field.")]
        public int fieldYield = 5;
        public float landMinZoom = 0.5f;
        public float landMaxZoom = 1.8f;
        [Tooltip("Zoom when the lobby opens.")]
        public float landStartZoom = 0.85f;

        [Header("Round results (coins)")]
        [Tooltip("Land share (%) in one game that counts as the whole map and ends the round. Not added up over tries.")]
        public float winSharePercent = 97f;
        [Tooltip("Coins when the level reaches 100% added up over several tries.")]
        public int coinsBasic = 20;
        [Tooltip("Coins when you lose (PRD assumes none).")]
        public int coinsOnLoss = 0;
        public int starsPerLevelPassed = 1;
        [Tooltip("Bonus level (the whole map in one game): coins = bonusCoinsMin + share % x bonusCoinsPerPercent.")]
        public int bonusCoinsMin = 30;
        public float bonusCoinsPerPercent = 1f;
        public float bonusSeconds = 40f;
        public int bonusBots = 3;
        [Tooltip("Revives in one bonus level, one ad each. 999 = as many as the player wants, 0 = none.")]
        public int bonusRevives = 999;
        [Tooltip("Seconds the placeholder ad for a revive lasts outside the main levels: bonus level and live events (real ads: LevelPlay placement revive_long).")]
        public float specialReviveAdSeconds = 45f;
        [Tooltip("true = only the FIRST try of a level can earn the bonus level (PRD EX-14).")]
        public bool bonusOnlyOnFirstTry = false;

        [Header("Revive (rewarded ad)")]
        [Tooltip("Revives in one game, one ad each. 999 = as many as the player wants.")]
        public int revivesPerGame = 999;
        [Tooltip("Seconds nobody can kill you after a revive in the main levels (events have their own value).")]
        public float reviveProtectSeconds = 3f;
        [Tooltip("Seconds the placeholder ad lasts (real ads decide their own length).")]
        public float adSeconds = 15f;
        [Tooltip("Interstitial ad after a game over (PRD: placements not decided; off).")]
        public bool interstitialAfterGameOver = false;
        [Tooltip("Seconds the placeholder interstitial lasts.")]
        public float interstitialSeconds = 5f;
        [Tooltip("Seconds the player has to choose Revive.")]
        public float reviveOfferSeconds = 8f;

        [Header("Moving")]
        [Tooltip("Your speed, units per second (version 1 has 12). Events multiply it with playerSpeedMultiplier.")]
        public float humanSpeed = 13.5f;
        public float turnRate = 380f;
        [Tooltip("Grid cells per unit. Higher = smoother borders, more work for the phone.")]
        public int cellsPerUnit = 3;
        [Tooltip("Main mode: touching the map's edge kills (false = you slide along it).")]
        public bool bordersKill = false;
        public float startLandRadius = 3f;
        public float botRespawnSeconds = 3f;
        public float cameraSize = 22f;
        [Tooltip("Small live map of the whole arena under the top 3 (every mode with land; not Race and Maze).")]
        public bool showMinimap = true;
        [Tooltip("Longest side of the small map, on a screen 1080 wide.")]
        public float minimapSize = 260f;
        [Tooltip("0 = invisible, 1 = solid.")]
        public float minimapOpacity = 0.85f;
        [Tooltip("How many times a second the land on the small map is redrawn (lower = lighter for weak phones).")]
        public float minimapUpdatesPerSecond = 5f;

        [Header("Produce in rounds")]
        [Tooltip("Most produce (all crops) one level can give. 0 = no cap.")]
        public int produceCapPerLevel = 400;
        [Tooltip("Produce kept when a game ends by dying without a revive (100 = all).")]
        public float produceKeptOnDeathPercent = 100f;
        [Tooltip("Lose produce when you lose land (false = balances never go down in a game).")]
        public bool loseProduceWithLand = false;
        [Tooltip("How many produce pills the round HUD shows.")]
        public int hudMaxProducePills = 4;
        [Tooltip("The round timer turns red, jumps and beeps in the last this many seconds.")]
        public float timerWarnSeconds = 10f;
        [Tooltip("Which pills come first when there are more crops than pills: 'largest' or 'recent'. The rest are counted in a +N pill.")]
        public string hudProduceOrder = "largest";

        [Header("Lobby rails")]
        public bool showEmptyWidgetSlots = false;
        [Tooltip("PRD lobby 7 (first launch: widget slots mostly empty): widgets per rail before the first game. -1 = no limit.")]
        public int firstLaunchWidgetsPerRail = 1;

        [Header("Back office")]
        public string backOfficeUrl = "https://raw.githubusercontent.com/AmitHelfand/territory-io/main/BackOffice/settings_v2.json";
        public float onlineCheckSeconds = 30f;
        [Tooltip("The loading screen waits at most this long for the back office, then the game opens with the last values it has.")]
        public float bootMaxWaitSeconds = 3f;
    }

    // ------------------------------------------------------------------------------------------ crops
    [Serializable]
    public class CropDef
    {
        public string id = "corn";
        public string name = "Corn";
        public string color = "#F5D547";
        [Tooltip("Shape drawn on land and icons: dot, stripe, cross, diamond, ring, square. Give every crop its own.")]
        public string silhouette = "dot";
        [Tooltip("Picture of the crop: corn, wheat, tomato, potato, carrot, pumpkin (drawn in code), or your own PNG in Resources/Icons/crop_<name>. Empty = the silhouette.")]
        public string icon = "";
        [Tooltip("Produce for each captured square unit of land.")]
        public float producePerCell = 0.05f;
        public int sellPrice = 2;
    }

    [Serializable]
    public class CropConfig
    {
        [Tooltip("The crop you grow.")]
        public string playerCrop = "corn";
        [Tooltip("Crops bots grow, given in turn (comma separated ids).")]
        public string botCrops = "wheat,tomato,potato,carrot,pumpkin";
        public List<CropDef> list = new List<CropDef>();

        public static List<CropDef> Defaults() => new List<CropDef>
        {
            new CropDef { id = "corn", name = "Corn", color = "#F5D547", silhouette = "dot", icon = "corn", producePerCell = 0.05f, sellPrice = 2 },
            new CropDef { id = "wheat", name = "Wheat", color = "#E3B74E", silhouette = "stripe", icon = "wheat", producePerCell = 0.05f, sellPrice = 2 },
            new CropDef { id = "tomato", name = "Tomato", color = "#E5533D", silhouette = "ring", icon = "tomato", producePerCell = 0.04f, sellPrice = 3 },
            new CropDef { id = "potato", name = "Potato", color = "#B98A55", silhouette = "diamond", icon = "potato", producePerCell = 0.04f, sellPrice = 3 },
            new CropDef { id = "carrot", name = "Carrot", color = "#F08A24", silhouette = "cross", icon = "carrot", producePerCell = 0.04f, sellPrice = 3 },
            new CropDef { id = "pumpkin", name = "Pumpkin", color = "#E07B1F", silhouette = "square", icon = "pumpkin", producePerCell = 0.03f, sellPrice = 4 },
        };

        public CropDef Get(string id)
        {
            foreach (var c in list) if (c.id == id) return c;
            return list.Count > 0 ? list[0] : new CropDef();
        }
    }

    // ------------------------------------------------------------------------------------------ prizes on the map
    /// <summary>One prize of the main levels (Excel sheet "Prizes"). The values are version 1's.</summary>
    [Serializable]
    public class PrizeDef
    {
        public const string Sword = "sword", Ghost = "ghost", Nitro = "nitro", Bomb = "bomb";

        [Tooltip("sword, ghost, nitro or bomb.")]
        public string id = Sword;
        public bool on = true;
        [Tooltip("The first main level it appears in.")]
        public int fromLevel = 1;
        [Tooltip("Seconds from the start of the game until it first appears, and then between one and the next.")]
        public float firstSeconds = 60f;
        public float everySeconds = 45f;
        [Tooltip("Seconds it stays on the map.")]
        public float staysSeconds = 12f;
        [Tooltip("Size on the map in units.")]
        public float size = 2.3f;
        [Tooltip("Coins for grabbing it, given at once (also when the game is lost later).")]
        public int coins = 0;
        [Tooltip("Ghost and nitro: seconds the effect lasts. Nitro also ends at the first rival touched. Bomb: seconds from grabbing it to the last wave.")]
        public float effectSeconds = 0f;
        [Tooltip("Nitro: your speed, times the normal speed.")]
        public float speedMultiplier = 1f;
        [Tooltip("Seconds of the placeholder ad before the prize is given (0 = no ad). With an ad it appears only when there is internet.")]
        public float adSeconds = 0f;
        [Tooltip("Bomb: how far from it (units) all the land becomes yours.")]
        public float radius = 0f;
        [Tooltip("Bomb: in how many growing waves it takes the land.")]
        public int waves = 0;
    }

    [Serializable]
    public class PrizeConfig
    {
        [Tooltip("Seconds between two prizes, so they never appear together.")]
        public float minGapSeconds = 10f;
        [Tooltip("Farthest from you a prize appears (units).")]
        public float maxDistance = 14f;
        [Tooltip("How close (units) you have to get to grab a prize.")]
        public float pickupRadius = 1.5f;
        [Tooltip("A prize blinks in its last this many seconds.")]
        public float blinkSeconds = 3f;
        public List<PrizeDef> list = new List<PrizeDef>();

        public static List<PrizeDef> Defaults() => new List<PrizeDef>
        {
            new PrizeDef { id = PrizeDef.Sword, firstSeconds = 60, everySeconds = 45, size = 2.3f, coins = 2 },
            new PrizeDef { id = PrizeDef.Ghost, firstSeconds = 50, everySeconds = 50, size = 2.5f, effectSeconds = 8 },
            new PrizeDef { id = PrizeDef.Nitro, firstSeconds = 60, everySeconds = 60, size = 2.6f, effectSeconds = 12, speedMultiplier = 2.2f, adSeconds = 15 },
            new PrizeDef { id = PrizeDef.Bomb, firstSeconds = 15, everySeconds = 35, size = 3f, effectSeconds = 2.1f, radius = 10f, waves = 3 },
        };
    }

    // ------------------------------------------------------------------------------------------ difficulty
    /// <summary>PRD TU-1: one row per progression step (a range of levels).</summary>
    [Serializable]
    public class DifficultyProfile
    {
        public string id = "step1";
        public int fromLevel = 1;
        public int toLevel = 5;
        [Tooltip("A/B test group: empty = everyone, A or B = only players in that group (PRD TU-4).")]
        public string group = "";
        public int botCount = 5;
        [Tooltip("Map side in units. Main levels take their size from levelSizes instead; this one is for the bonus level (80% of it) and for how much produce a whole map gives.")]
        public int mapSize = 60;
        [Tooltip("Map shape: square, circle, wide, tall, cross.")]
        public string mapShape = "square";
        [Tooltip("How many of the enemies are aggressive (0-100). The others are calm: they never hunt, make short trips and keep away from you.")]
        [Range(0, 100)] public float aggressivePercent = 100f;
        [Tooltip("Aggressive enemies: the chance (0-1) to go after an open trail each time they think.")]
        [Range(0, 1)] public float aggression = 0.3f;
        [Tooltip("Bot speed compared with yours (1 = same).")]
        public float speedMultiplier = 0.875f;
        [Tooltip("Seconds a bot takes to react to something new.")]
        public float reactionDelay = 0.6f;
        [Tooltip("Units a bot can see open trails from.")]
        public float visionRadius = 10f;
        [Tooltip("How far aggressive bots go out of their land (units).")]
        public float botGreed = 6f;
        [Tooltip("How far calm bots go out of their land (units).")]
        public float calmGreed = 5f;
        [Tooltip("Calm bots turn away when you are this close (units).")]
        public float keepAway = 8f;
        public float minSpawnDistance = 12f;
        [Tooltip("Main levels: how much of the map (%) the enemies together already hold when the round starts. The strongest one gets about a third of it. 0 = everyone starts small.")]
        [Range(0, 80)] public float enemyStartLand = 0f;
        [Tooltip("Seconds you can't be killed after the start (0 = off).")]
        public float protectedSeconds = 0f;
        [Tooltip("Round time limit in seconds (0 = no timer).")]
        public float roundSeconds = 0f;
        [Tooltip("Revives in one game, one ad each. 999 = as many as the player wants.")]
        public int revivesPerGame = 999;
        [Tooltip("Seconds at the start when bots do not hunt open trails.")]
        public float calmSeconds = 0f;
        /// <summary>Bots check every cell ahead (calm bots, and events without respawn). Not in the Excel.</summary>
        [NonSerialized] public bool careful;
        /// <summary>Produce per cell on this map compared with a map of the step itself. Set by WithMap.</summary>
        [NonSerialized] public float produceScale = 1f;

        /// <summary>This bot keeps away from the player and takes no risks. Set by Calm.</summary>
        [NonSerialized] public bool calm;

        /// <summary>The numbers of this step's calm enemies.</summary>
        public DifficultyProfile Calm()
        {
            var p = (DifficultyProfile)MemberwiseClone();
            p.calm = true;
            p.careful = true; // looks at every cell ahead, so it does not run through a trail by accident
            p.aggression = 0f;
            p.botGreed = calmGreed;
            return p;
        }

        /// <summary>How many of this many enemies are aggressive.</summary>
        public int AggressiveOf(int bots) => Mathf.Clamp(Mathf.RoundToInt(bots * aggressivePercent / 100f), 0, bots);

        /// <summary>
        /// The same step on another map ("" = the shape stays) and size. A whole map gives as much produce as before.
        /// </summary>
        public DifficultyProfile WithMap(string map, int size)
        {
            if (string.IsNullOrEmpty(map)) map = mapShape;
            if (size <= 0) size = mapSize;
            if (size == mapSize && map == mapShape) return this;
            var p = (DifficultyProfile)MemberwiseClone();
            p.mapSize = size;
            p.mapShape = map;
            p.produceScale = produceScale * mapSize * mapSize * MapOutlines.Used(mapShape) / (size * (float)size * MapOutlines.Used(map));
            return p;
        }

        public DifficultyProfile WithBots(int count)
        {
            var p = (DifficultyProfile)MemberwiseClone();
            p.botCount = count;
            return p;
        }
    }

    /// <summary>The map size and the number of enemies of one main level (Excel sheet "Level sizes", row 1 = level 1).</summary>
    [Serializable]
    public class LevelSize
    {
        [Tooltip("Map outline: a name from the Excel sheet Maps (WorldMaps.cs and Levels.cs). Empty = the mapShape of the difficulty step.")]
        public string map = "";
        [Tooltip("Longest side of the map in units.")]
        public int mapSize = 70;
        [Tooltip("Enemies on the map. 0 = the botCount of the difficulty step.")]
        public int enemies = 0;
    }

    [Serializable]
    public class DifficultyConfig
    {
        public List<DifficultyProfile> profiles = new List<DifficultyProfile>();
        [Tooltip("Map, its size and the enemies of every main level, in order. After the last one the maps start again, with the land and enemies of the last level.")]
        public List<LevelSize> levelSizes = new List<LevelSize>();

        /// <summary>A stage: every this many levels the enemies get more aggressive (Amit, 2026-12-28).</summary>
        public const int StageLevels = 7;

        /// <summary>
        /// One enemy per 570 square units of land: 70% of the density of paper.io, which felt too full to Amit (2026-12-28).
        /// The land grows from 5,900 to 9,100 square units and the enemies with it. 75 levels, each with its own map.
        /// </summary>
        public static List<LevelSize> DefaultSizes()
        {
            var list = new List<LevelSize>();
            for (int level = 1; level <= WorldMaps.Order.Length; level++)
            {
                int stage = (level - 1) / StageLevels, step = (level - 1) % StageLevels;
                float area = Mathf.Min(9100f, 5900f + 290f * stage + 75f * step);
                string map = WorldMaps.Order[level - 1];
                list.Add(new LevelSize { map = map, mapSize = Mathf.RoundToInt(Mathf.Sqrt(area / MapOutlines.Used(map))), enemies = Mathf.Min(20, Mathf.RoundToInt(area / 570f)) });
            }
            return list;
        }

        /// <summary>The row of a main level; after the last row the maps start again, with as much land and as many enemies as the last row.</summary>
        private LevelSize RowOf(int level)
        {
            int n = levelSizes.Count, i = Mathf.Max(0, level - 1);
            if (n == 0) return null;
            if (i < n) return levelSizes[i];
            LevelSize last = levelSizes[n - 1], row = levelSizes[i % n];
            if (MapOutlines.Find(last.map) == null || MapOutlines.Find(row.map) == null) return last;
            float side = last.mapSize * Mathf.Sqrt(MapOutlines.Used(last.map) / MapOutlines.Used(row.map));
            return new LevelSize { map = row.map, mapSize = Mathf.RoundToInt(side), enemies = last.enemies };
        }

        /// <summary>Map size (units) of a main level.</summary>
        public int SizeOf(int level)
        {
            var row = RowOf(level);
            return row == null ? 0 : Mathf.Clamp(row.mapSize, 20, 300);
        }

        /// <summary>Map outline of a main level, or "" for the shape of its difficulty step.</summary>
        public string MapOf(int level)
        {
            string map = RowOf(level)?.map;
            return MapOutlines.Find(map) != null ? map : "";
        }

        /// <summary>The numbers of a main level: its difficulty step on the level's own map size.</summary>
        public DifficultyProfile ForLevel(int level, string group) => OnLevelMap(For(level, group), level);

        /// <summary>This step with the map size and the number of enemies of a level.</summary>
        public DifficultyProfile OnLevelMap(DifficultyProfile step, int level)
        {
            var p = step.WithMap(MapOf(level), SizeOf(level));
            int enemies = RowOf(level)?.enemies ?? 0;
            return enemies > 0 && enemies != p.botCount ? p.WithBots(enemies) : p;
        }

        /// <summary>
        /// One step per 7 levels: more aggressive enemies each time, and those are sharper and braver (Amit, 2026-12-28: a little
        /// more aggressive than paper.io, so from the first level some enemies hunt).
        /// </summary>
        public static List<DifficultyProfile> Defaults()
        {
            var list = new List<DifficultyProfile>();
            const int stages = 11;
            var sizes = DefaultSizes();
            for (int s = 0; s < stages; s++)
            {
                float k = s / (stages - 1f);
                list.Add(new DifficultyProfile
                {
                    id = "step" + (s + 1), fromLevel = s * StageLevels + 1, toLevel = s == stages - 1 ? 9999 : (s + 1) * StageLevels,
                    botCount = sizes[s * StageLevels].enemies, mapSize = s == 0 ? 50 : s == 1 ? 60 : s <= 3 ? 70 : 80,
                    mapShape = s == 0 ? "square" : s == 1 ? "circle" : s <= 3 ? "cross" : "wide",
                    aggressivePercent = s == 0 ? 30 : 40 + 5 * s, aggression = Mathf.Round((0.3f + 0.2f * k) * 100f) / 100f,
                    reactionDelay = Mathf.Round((0.8f - 0.4f * k) * 100f) / 100f, visionRadius = Mathf.Round(8f + 6f * k),
                    botGreed = Mathf.Round(7.01f + 3f * k), calmGreed = 5f, keepAway = Mathf.Round(10.01f - 5f * k),
                    minSpawnDistance = 10f, enemyStartLand = 40f, protectedSeconds = s == 0 ? 3f : 0f, calmSeconds = 10f,
                });
            }
            return list;
        }

        public DifficultyProfile For(int level, string group)
        {
            DifficultyProfile any = null;
            foreach (var p in profiles)
            {
                if (level < p.fromLevel || level > p.toLevel) continue;
                if (!string.IsNullOrEmpty(p.group) && p.group == group) return p;
                if (string.IsNullOrEmpty(p.group) && any == null) any = p;
            }
            return any ?? (profiles.Count > 0 ? profiles[profiles.Count - 1] : new DifficultyProfile());
        }
    }

    // ------------------------------------------------------------------------------------------ feedback
    /// <summary>PRD FB-1/FB-2: one of the three feedback tiers (small, medium, large).</summary>
    [Serializable]
    public class FeedbackTier
    {
        public string name = "small";
        [Tooltip("A capture of at least this many percentage points uses this tier. The large tier starts at metrics.bigCaptureThreshold instead.")]
        public float minGain = 0f;
        [Tooltip("Animation: screen pulse strength 0-1 and particle count.")]
        public float pulse = 0.1f;
        [Tooltip("Fill effect 0-1: how bright the new land lights up before it takes your colour.")]
        public float fill = 0.4f;
        public int particles = 6;
        [Tooltip("Sound volume 0-1.")]
        public float sound = 0.4f;
        [Tooltip("Vibration milliseconds (0 = none) and strength 0-1.")]
        public int hapticMs = 0;
        public float hapticStrength = 0.3f;
    }

    /// <summary>PRD FB-4: an A/B variant of the feedback strength.</summary>
    [Serializable]
    public class FeedbackVariant
    {
        public string id = "normal";
        public string group = "";
        [Tooltip("Multiplies every layer's strength (1 = as in the tiers).")]
        public float strength = 1f;
    }

    /// <summary>What one kind of event feels like (Excel sheet "Feedback events").</summary>
    [Serializable]
    public class FeedbackEvent
    {
        public string id = "";
        [Tooltip("Sound volume 0-1.")]
        public float sound = 0f;
        [Tooltip("Vibration milliseconds (0 = none) and strength 0-1.")]
        public int hapticMs = 0;
        public float hapticStrength = 0f;
        [Tooltip("Camera shake 0-1.")]
        public float shake = 0f;
    }

    [Serializable]
    public class FeedbackConfig
    {
        public List<FeedbackTier> tiers = new List<FeedbackTier>();
        public List<FeedbackVariant> variants = new List<FeedbackVariant>();
        [Tooltip("Sound, vibration and camera shake of everything that is not a capture, a kill or a lead change.")]
        public List<FeedbackEvent> events = new List<FeedbackEvent>();
        [Tooltip("The danger beat starts when a rival is this close (units) to your open trail. 0 = off.")]
        public float dangerRadius = 5f;
        [Tooltip("Seconds between two danger beats.")]
        public float dangerEverySeconds = 0.6f;
        [Tooltip("Captures within this many seconds of each other sound higher and higher.")]
        public float comboSeconds = 5f;

        public FeedbackEvent Event(string id) => events.Find(e => e.id == id) ?? new FeedbackEvent { id = id };

        public static List<FeedbackEvent> DefaultEvents() => new List<FeedbackEvent>
        {
            new FeedbackEvent { id = "leave_land", sound = 0.3f, hapticMs = 10, hapticStrength = 0.25f },
            new FeedbackEvent { id = "danger", sound = 0.5f, hapticMs = 25, hapticStrength = 0.45f },
            new FeedbackEvent { id = "land_lost", sound = 0.5f, hapticMs = 30, hapticStrength = 0.5f },
            new FeedbackEvent { id = "prize_appears", sound = 0.5f, hapticMs = 15, hapticStrength = 0.35f },
            new FeedbackEvent { id = "prize_grabbed", sound = 0.8f, hapticMs = 40, hapticStrength = 0.7f },
            new FeedbackEvent { id = "bomb_wave", sound = 0.9f, hapticMs = 70, hapticStrength = 0.8f, shake = 0.5f },
            new FeedbackEvent { id = "bomb_end", sound = 1f, hapticMs = 160, hapticStrength = 1f, shake = 1f },
            new FeedbackEvent { id = "death", sound = 0.9f, hapticMs = 180, hapticStrength = 1f, shake = 0.8f },
        };

        public static List<FeedbackTier> DefaultTiers() => new List<FeedbackTier>
        {
            new FeedbackTier { name = "small", minGain = 0f, pulse = 0.1f, fill = 0.35f, particles = 10, sound = 0.55f, hapticMs = 18, hapticStrength = 0.4f },
            new FeedbackTier { name = "medium", minGain = 3f, pulse = 0.25f, fill = 0.6f, particles = 22, sound = 0.8f, hapticMs = 45, hapticStrength = 0.7f },
            new FeedbackTier { name = "large", minGain = 8f, pulse = 0.5f, fill = 0.9f, particles = 44, sound = 1f, hapticMs = 90, hapticStrength = 1f },
        };

        public static List<FeedbackVariant> DefaultVariants() => new List<FeedbackVariant>
        {
            new FeedbackVariant { id = "normal", group = "A", strength = 1f },
            new FeedbackVariant { id = "strong", group = "B", strength = 1.6f },
        };

        public FeedbackVariant For(string group)
        {
            foreach (var v in variants) if (v.group == group) return v;
            foreach (var v in variants) if (string.IsNullOrEmpty(v.group)) return v;
            return variants.Count > 0 ? variants[0] : new FeedbackVariant();
        }
    }

    // ------------------------------------------------------------------------------------------ metrics
    /// <summary>PRD TU-5: the thresholds of the difficulty and excitement metrics.</summary>
    [Serializable]
    public class MetricsConfig
    {
        [Tooltip("Close call radius R in units: a loop closed with a rival this close to your open trail.")]
        public float closeCallRadius = 4f;
        [Tooltip("Percentage points from one loop that count as a big capture: it gets the large feedback tier (PRD EX-6).")]
        public float bigCaptureThreshold = 8f;
        [Tooltip("Points of land the player must have been behind the leader for a win to count as a comeback.")]
        public float comebackGap = 2f;
        [Tooltip("A game with this many seconds without an event is marked as a pacing problem.")]
        public float quietGapSeconds = 30f;
        [Tooltip("Seconds after the start that count as an early death.")]
        public float earlyWindowSeconds = 10f;
        [Tooltip("Smallest capture (percentage points) that counts as an event for event density.")]
        public float minEventGain = 1f;
        [Tooltip("Seconds between density samples.")]
        public float sampleSeconds = 5f;
        [Tooltip("Show the debug overlay in development builds.")]
        public bool debugOverlay = false;
        public int simulationGames = 20;
        [Tooltip("A simulated game with no timer is stopped after this many game seconds.")]
        public float simulationMaxSeconds = 180f;
        [Tooltip("How many games keep their full event log on the phone.")]
        public int keepGameLogs = 50;
        [Tooltip("Where game summaries are sent when there is internet (a web address that accepts POST). Empty = they stay on the phone.")]
        public string uploadUrl = "";
    }

    // ------------------------------------------------------------------------------------------ season pass
    [Serializable]
    public class SeasonLevel
    {
        [Tooltip("Season points needed to reach this level from the previous one.")]
        public int points = 100;
        public Reward free = new Reward();
        public Reward gold = new Reward();
    }

    [Serializable]
    public class SeasonConfig
    {
        public string seasonName = "Harvest Season";
        [Tooltip("Display name of the season currency (PRD 7: a farming name; the final name is open).")]
        public string currencyName = "Seeds";
        public float seasonDays = 7f;
        [Tooltip("First season start, UTC (yyyy-MM-dd). Seasons follow each other.")]
        public string firstSeasonStart = "2026-12-14";
        public string goldPassProductId = "gold_pass_7d";
        public string goldPassPrice = "$5.00";
        public float goldPassDays = 7f;
        public string goldBenefits = "Gold reward on every level|Claim all levels you already reached|More gems and fuel";
        [Tooltip("Hours before the end to warn the player.")]
        public float endWarningHours = 24f;
        [Tooltip("Reaching a level gives its free reward at once (PRD PB-6). Off = the player taps to claim it.")]
        public bool autoClaimFree = true;
        [Tooltip("Season end: 'lost' = unclaimed rewards are lost, 'give' = rewards of reached levels are given automatically, 'grace' = the player can still collect them for gracePeriodDays.")]
        public string unclaimedAtEnd = "lost";
        [Tooltip("Days to collect the last season's rewards (only with unclaimedAtEnd = grace).")]
        public float gracePeriodDays = 2f;
        public List<SeasonLevel> levels = new List<SeasonLevel>();

        public static List<SeasonLevel> Defaults()
        {
            var list = new List<SeasonLevel>();
            string[] free = { "Coins", "Fuel", "Coins", "Gems", "Coins", "Stars" };
            string[] gold = { "Gems", "Coins", "Fuel", "Coins", "Gems", "Stars" };
            for (int i = 0; i < 30; i++)
            {
                string f = free[i % free.Length], g = gold[i % gold.Length];
                list.Add(new SeasonLevel
                {
                    points = 15 + i, // 885 in all: about 6.5 days of doing every daily mission
                    free = new Reward(f, Amount(f, i, false)),
                    gold = new Reward(g, Amount(g, i, true)),
                });
            }
            return list;
        }

        private static int Amount(string type, int i, bool gold)
        {
            int m = gold ? 2 : 1;
            switch (type)
            {
                case "Coins": return (20 + 5 * i) * m;
                case "Gems": return (2 + i / 6) * m;
                case "Fuel": return 1 * m + i / 10;
                case "Stars": return 1 * m;
                default: return 10;
            }
        }
    }

    // ------------------------------------------------------------------------------------------ missions
    /// <summary>One mission type the daily draw can pick (PRD 5.1).</summary>
    [Serializable]
    public class MissionDef
    {
        [Tooltip("KillOpponents, KillOpponentsInSingleLoop, CaptureLand, CaptureLandInSingleLoop, PassLevels, HarvestCorn, SellCorn")]
        public string type = "KillOpponents";
        [Tooltip("combat, territory, progression, farming")]
        public string category = "combat";
        [Tooltip("Text. {0} = the target.")]
        public string text = "Kill {0} opponents";
        public int baseTarget = 3;
        [Tooltip("Target grows by this much per 10 player levels.")]
        public float targetPer10Levels = 1f;
        public int maxTarget = 20;
        public int reward = 40;
        [Tooltip("Relative chance to be drawn.")]
        public float weight = 1f;
    }

    [Serializable]
    public class MissionConfig
    {
        public int missionsPerDay = 3;
        public int resetHourUtc = 0;
        [Tooltip("Completed but unclaimed at reset: 'autoclaim' or 'lose'.")]
        public string unclaimedAtReset = "autoclaim";
        [Tooltip("Allow rerolling a mission for a rewarded ad.")]
        public bool rerollEnabled = false;
        [Tooltip("Missions count in live ops events too (an event can still turn this off).")]
        public bool countInEvents = true;
        public List<MissionDef> list = new List<MissionDef>();

        public static List<MissionDef> Defaults() => new List<MissionDef>
        {
            new MissionDef { type = "KillOpponents", category = "combat", text = "Kill {0} opponents", baseTarget = 3, targetPer10Levels = 1, maxTarget = 15, reward = 40 },
            new MissionDef { type = "KillOpponentsInSingleLoop", category = "combat", text = "Kill {0} opponents in a single loop", baseTarget = 2, targetPer10Levels = 0.3f, maxTarget = 4, reward = 60, weight = 0.6f },
            new MissionDef { type = "CaptureLand", category = "territory", text = "Capture {0}% land in total", baseTarget = 50, targetPer10Levels = 15, maxTarget = 300, reward = 40 },
            new MissionDef { type = "CaptureLandInSingleLoop", category = "territory", text = "Capture {0}% land in a single loop", baseTarget = 5, targetPer10Levels = 1, maxTarget = 15, reward = 60, weight = 0.7f },
            new MissionDef { type = "PassLevels", category = "progression", text = "Pass {0} levels", baseTarget = 1, targetPer10Levels = 0.5f, maxTarget = 4, reward = 50 },
            new MissionDef { type = "HarvestCorn", category = "farming", text = "Harvest {0} corn", baseTarget = 20, targetPer10Levels = 10, maxTarget = 150, reward = 40 },
            new MissionDef { type = "SellCorn", category = "farming", text = "Sell {0} corn", baseTarget = 10, targetPer10Levels = 5, maxTarget = 100, reward = 40 },
        };
    }

    // ------------------------------------------------------------------------------------------ store
    [Serializable]
    public class StoreOffer
    {
        public string id = "gems_small";
        public string title = "Handful of gems";
        [Tooltip("What you get.")]
        public Reward reward = new Reward("Gems", 50);
        [Tooltip("RealMoney, Gems or Coins.")]
        public string priceCurrency = "RealMoney";
        [Tooltip("Amount for Gems / Coins; for RealMoney the shown price (the store's local price replaces it).")]
        public float price = 1.99f;
        [Tooltip("Optional tag: 'Best value', '+20%'...")]
        public string tag = "";
    }

    [Serializable]
    public class DailyPromo
    {
        public string id = "promo_fuel";
        public string title = "Fuel bundle";
        public List<Reward> rewards = new List<Reward>();
        public string price = "$1.99";
        public string tag = "-50%";
    }

    [Serializable]
    public class WeightedReward
    {
        public Reward reward = new Reward();
        public float weight = 1f;
    }

    [Serializable]
    public class StoreConfig
    {
        public bool showDailyPromo = true;
        public List<DailyPromo> promos = new List<DailyPromo>();
        public List<StoreOffer> gemPacks = new List<StoreOffer>();
        public List<StoreOffer> coinOffers = new List<StoreOffer>();
        public List<StoreOffer> harvestOffers = new List<StoreOffer>();
        [Tooltip("Harvest offers: 'fixed' or 'rotate' (a different set of 3 every day).")]
        public string harvestRotation = "fixed";
        [Tooltip("Free gems slot: gems per rewarded ad, step by step.")]
        public List<int> freeGemSteps = new List<int>();
        public float freeGemsCooldownHours = 24f;
        [Tooltip("Seconds the placeholder ad for free gems lasts (real ads: LevelPlay placement store_free_gems).")]
        public float freeGemsAdSeconds = 45f;
        [Tooltip("Ad gifts per day after the free daily gift.")]
        public int adGiftsPerDay = 1;
        public int giftResetHourUtc = 0;
        public List<WeightedReward> freeGiftTable = new List<WeightedReward>();
        public List<WeightedReward> adGiftTable = new List<WeightedReward>();
        [Tooltip("Store prices not loaded yet: seconds between tries.")]
        public float priceRetrySeconds = 3f;
        public bool noAdsOffer = false;
        public string noAdsPrice = "$2.99";

        public static List<DailyPromo> DefaultPromos() => new List<DailyPromo>
        {
            new DailyPromo { id = "promo_fuel", title = "Fuel bundle", rewards = new List<Reward> { new Reward("Fuel", 10), new Reward("Coins", 200) }, price = "$0.99", tag = "-60%" },
            new DailyPromo { id = "promo_gems", title = "Gem chest", rewards = new List<Reward> { new Reward("Gems", 120), new Reward("Stars", 2) }, price = "$1.99", tag = "-50%" },
            new DailyPromo { id = "promo_farm", title = "Farm crate", rewards = new List<Reward> { new Reward("Produce", 60, "corn"), new Reward("Produce", 60, "wheat"), new Reward("Coins", 300) }, price = "$1.99", tag = "-40%" },
        };

        public static List<StoreOffer> DefaultGemPacks() => new List<StoreOffer>
        {
            new StoreOffer { id = "gems_small", title = "Handful", reward = new Reward("Gems", 50), priceCurrency = "RealMoney", price = 0.99f },
            new StoreOffer { id = "gems_medium", title = "Basket", reward = new Reward("Gems", 280), priceCurrency = "RealMoney", price = 4.99f, tag = "+12%" },
            new StoreOffer { id = "gems_large", title = "Wagon", reward = new Reward("Gems", 600), priceCurrency = "RealMoney", price = 9.99f, tag = "Best value" },
        };

        public static List<StoreOffer> DefaultCoinOffers() => new List<StoreOffer>
        {
            new StoreOffer { id = "coins_small", title = "Pouch", reward = new Reward("Coins", 250), priceCurrency = "Gems", price = 20 },
            new StoreOffer { id = "coins_medium", title = "Sack", reward = new Reward("Coins", 700), priceCurrency = "Gems", price = 50, tag = "+12%" },
            new StoreOffer { id = "coins_large", title = "Barrel", reward = new Reward("Coins", 1500), priceCurrency = "Gems", price = 100, tag = "Best value" },
        };

        public static List<StoreOffer> DefaultHarvestOffers() => new List<StoreOffer>
        {
            new StoreOffer { id = "harvest_corn", title = "Corn crate", reward = new Reward("Produce", 30, "corn"), priceCurrency = "Coins", price = 80 },
            new StoreOffer { id = "harvest_wheat", title = "Wheat bale", reward = new Reward("Produce", 30, "wheat"), priceCurrency = "Coins", price = 80 },
            new StoreOffer { id = "harvest_mix", title = "Veggie basket", reward = new Reward("Produce", 20, "tomato"), priceCurrency = "Gems", price = 10 },
            new StoreOffer { id = "harvest_potato", title = "Potato sack", reward = new Reward("Produce", 20, "potato"), priceCurrency = "Coins", price = 90 },
            new StoreOffer { id = "harvest_carrot", title = "Carrot bunch", reward = new Reward("Produce", 20, "carrot"), priceCurrency = "Coins", price = 90 },
            new StoreOffer { id = "harvest_pumpkin", title = "Pumpkin cart", reward = new Reward("Produce", 15, "pumpkin"), priceCurrency = "Gems", price = 12 },
        };

        public static List<WeightedReward> DefaultFreeGifts() => new List<WeightedReward>
        {
            new WeightedReward { reward = new Reward("Coins", 50), weight = 5 },
            new WeightedReward { reward = new Reward("Fuel", 2), weight = 3 },
            new WeightedReward { reward = new Reward("Gems", 3), weight = 1 },
            new WeightedReward { reward = new Reward("Produce", 15, "corn"), weight = 2 },
        };

        public static List<WeightedReward> DefaultAdGifts() => new List<WeightedReward>
        {
            new WeightedReward { reward = new Reward("Coins", 80), weight = 5 },
            new WeightedReward { reward = new Reward("Fuel", 3), weight = 3 },
            new WeightedReward { reward = new Reward("Gems", 5), weight = 1 },
            new WeightedReward { reward = new Reward("Produce", 25, "wheat"), weight = 2 },
        };
    }

    // ------------------------------------------------------------------------------------------ trading
    [Serializable]
    public class OrderTemplate
    {
        public string id = "order_corn";
        public string npc = "Baker Bea";
        [Tooltip("Crops asked for, comma separated ids, and the amounts in the same order.")]
        public string crops = "corn";
        public string amounts = "20";
        public Reward reward = new Reward("Coins", 60);
        public float weight = 1f;
    }

    [Serializable]
    public class ExchangeRate
    {
        public string id = "corn_to_fuel";
        public string giveCrop = "corn";
        public int giveAmount = 25;
        public Reward get = new Reward("Fuel", 1);
        [Tooltip("Times a day this swap can be made (0 = no limit), so produce does not become a second coin system.")]
        public int dailyLimit = 0;
    }

    [Serializable]
    public class TradingConfig
    {
        [Tooltip("Most units of one crop you can sell per day (0 = no limit). Keeps produce from becoming a coin faucet.")]
        public int dailySellCapPerCrop = 100;
        public int resetHourUtc = 0;
        public int orderSlots = 4;
        public float orderCooldownMinutes = 20f;
        public bool allowSkip = true;
        [Tooltip("Order size formula: every 10 player levels, amounts AND rewards grow by this percent (0 = always as in the table).")]
        public float orderGrowthPer10Levels = 20f;
        [Tooltip("The most an order can grow, in percent of the table (300 = 3 times).")]
        public float orderMaxPercent = 300f;
        [Tooltip("All order rewards, in percent of the table (100 = as in the table). One number to make orders pay more or less.")]
        public float orderRewardPercent = 100f;
        [Tooltip("Orders ask only for crops the player has ever held.")]
        public bool ordersOnlyKnownCrops = true;
        [Tooltip("Delivering an order counts as selling for the 'Sell X corn' mission.")]
        public bool ordersCountAsSell = false;
        [Tooltip("Most of one crop the inventory holds (0 = no limit, PRD IV-2 off by default).")]
        public int inventoryCapPerCrop = 0;
        public List<OrderTemplate> orderTemplates = new List<OrderTemplate>();
        public List<ExchangeRate> exchange = new List<ExchangeRate>();

        public static List<OrderTemplate> DefaultOrders() => new List<OrderTemplate>
        {
            new OrderTemplate { id = "bakery", npc = "Baker Bea", crops = "wheat", amounts = "20", reward = new Reward("Coins", 70) },
            new OrderTemplate { id = "popcorn", npc = "Cinema Carl", crops = "corn", amounts = "25", reward = new Reward("Coins", 80) },
            new OrderTemplate { id = "chicken", npc = "Henny Penny", crops = "corn", amounts = "12", reward = new Reward("Coins", 35) },
            new OrderTemplate { id = "tortilla", npc = "Miller Moe", crops = "corn", amounts = "40", reward = new Reward("Gems", 2) },
            new OrderTemplate { id = "soup", npc = "Chef Rosa", crops = "tomato,potato", amounts = "10,10", reward = new Reward("Coins", 110) },
            new OrderTemplate { id = "stew", npc = "Grandpa Joe", crops = "carrot,potato", amounts = "8,8", reward = new Reward("Gems", 3) },
            new OrderTemplate { id = "feed", npc = "Farmer Ada", crops = "corn,wheat", amounts = "15,15", reward = new Reward("Fuel", 2) },
            new OrderTemplate { id = "pie", npc = "Auntie May", crops = "pumpkin", amounts = "10", reward = new Reward("Coins", 90) },
        };

        public static List<ExchangeRate> DefaultExchange() => new List<ExchangeRate>
        {
            new ExchangeRate { id = "corn_fuel", giveCrop = "corn", giveAmount = 25, get = new Reward("Fuel", 1), dailyLimit = 5 },
            new ExchangeRate { id = "wheat_gems", giveCrop = "wheat", giveAmount = 40, get = new Reward("Gems", 1), dailyLimit = 5 },
            new ExchangeRate { id = "corn_wheat", giveCrop = "corn", giveAmount = 10, get = new Reward("Produce", 8, "wheat") },
            new ExchangeRate { id = "wheat_corn", giveCrop = "wheat", giveAmount = 10, get = new Reward("Produce", 8, "corn") },
        };
    }

    // ------------------------------------------------------------------------------------------ crafting
    /// <summary>
    /// One crafting recipe (PRD 7: crafting is open, this only leaves room for it). A crafted item is a row in the
    /// Crops list with its own id, so the inventory, Trading, orders and exchange already know how to hold it.
    /// </summary>
    [Serializable]
    public class CraftRecipe
    {
        public string id = "";
        public string name = "";
        [Tooltip("The building that makes it (free text until crafting is designed).")]
        public string station = "";
        [Tooltip("What goes in: ids from Crops, comma separated, and an amount for each.")]
        public string crops = "";
        public string amounts = "";
        [Tooltip("What comes out.")]
        public Reward get = new Reward("Produce", 1, "");
        public float minutes = 10f;
    }

    [Serializable]
    public class CraftingConfig
    {
        [Tooltip("Show the Crafting tab on the Trading page ('coming soon', with the recipes below as a preview).")]
        public bool showTab = true;
        public List<CraftRecipe> recipes = new List<CraftRecipe>();
    }

    // ------------------------------------------------------------------------------------------ live ops
    /// <summary>One live ops event in the weekly calendar (PRD LC-1, CF-2, CF-6).</summary>
    [Serializable]
    public class LiveEventDef
    {
        public string id = "survivor";
        [Tooltip("Survivor, TeamBattle, Race, Maze, Tournament")]
        public string type = "Survivor";
        public string name = "Survivor";
        [Tooltip("Days it runs: Mon,Tue,Wed,Thu,Fri,Sat,Sun (comma separated) or 'all'.")]
        public string days = "Mon,Wed,Fri";
        [Tooltip("First and last day it can start, 2026-12-25 (empty = no limit). For a one-time event.")]
        public string startDate = "";
        public string endDate = "";
        public float startHourUtc = 0f;
        public float durationHours = 24f;
        [Tooltip("Higher = gets a lobby slot first when more than 3 events are on.")]
        public int priority = 1;
        public int entryFuel = 1;
        public bool allowRevive = false;
        public bool countsForMissions = true;
        public bool givesProduce = false;
        public Reward participation = new Reward("Coins", 10);
        public Reward win = new Reward("Coins", 60);
        [Tooltip("Rewarded ad to double the result reward (PRD: off by default).")]
        public bool doubleRewardAd = false;
        [Tooltip("Unclaimed rewards when the event ends: 'autoclaim' (given at once) or 'grace' (the player claims within graceHours, then given automatically).")]
        public string unclaimedAtEnd = "autoclaim";
        public float graceHours = 24f;

        [Header("Map and rules")]
        public int mapSize = 60;
        public int botCount = 7;
        public float botSpeedMultiplier = 0.6f;
        public float botAggression = 0.4f;
        [Tooltip("How far bots see (units), seconds between their decisions, and seconds at the start when they don't hunt.")]
        public float botVision = 11f;
        public float botReaction = 0.5f;
        public float botCalmSeconds = 0f;
        [Tooltip("The player's speed in this event (1 = as in the main game).")]
        public float playerSpeedMultiplier = 0.6667f;
        [Tooltip("Seconds nothing can hurt the player after a revive.")]
        public float reviveProtectSeconds = 3f;
        [Tooltip("Game time limit (0 = none).")]
        public float roundSeconds = 0f;
        [Tooltip("Survivor: seconds before the frame starts closing, seconds between steps, units per step.")]
        public float startDelay = 8f;
        public float stepSeconds = 6f;
        public float stepUnits = 3f;
        [Tooltip("Survivor: the frame stops closing at this radius.")]
        public float frameMinRadius = 4f;
        [Tooltip("Survivor: true = outside the frame you die; false = you only lose that land.")]
        public bool outsideKills = true;
        [Tooltip("Team battle: players per team.")]
        public int teamSize = 5;
        [Tooltip("Race: scroll speed (units/s), extra speed per 10 s, finish distance (0 = endless, score = distance).")]
        public float scrollSpeed = 3f;
        public float scrollSpeedUp = 0.4f;
        public float finishDistance = 0f;
        public int raceLength = 600;
        public int raceWidth = 26;
        [Tooltip("Race and maze: moving obstacles per 100 units / moving bars per maze.")]
        public int obstacles = 6;
        [Tooltip("Obstacle types in the order they come, repeating: slide (moving bar), spin (turning bar), gate (moving gap).")]
        public string obstacleTypes = "slide,spin,gate";
        public float obstacleSpeed = 6f;
        [Tooltip("Maze: corridors across, seeds of the layouts that rotate (comma separated).")]
        public int mazeCells = 7;
        public string mazeSeeds = "11,23,37,51";
        [Tooltip("Race reward tiers: distance for the win reward.")]
        public float winDistance = 300f;
    }

    [Serializable]
    public class TournamentReward
    {
        public int fromRank = 1;
        public int toRank = 1;
        public Reward reward = new Reward("Gems", 30);
    }

    [Serializable]
    public class LiveOpsConfig
    {
        public List<LiveEventDef> events = new List<LiveEventDef>();
        [Tooltip("Events are off while offline if the server's time is not known yet (so changing the phone's clock does not open events).")]
        public bool eventsNeedServerTime = true;
        [Tooltip("Tournament leaderboard size (bots fill it; PRD: population open).")]
        public int leaderboardSize = 30;
        [Tooltip("Kills the best bot reaches by the end of a tournament window.")]
        public int leaderboardTopKills = 120;
        public List<TournamentReward> tournamentRewards = new List<TournamentReward>();

        public static List<LiveEventDef> Defaults() => new List<LiveEventDef>
        {
            new LiveEventDef { id = "survivor", type = "Survivor", name = "Survivor", days = "Mon,Wed,Fri,Sun", priority = 3, entryFuel = 1, allowRevive = true, mapSize = 56, botCount = 9, botAggression = 0.2f, botCalmSeconds = 8, win = new Reward("Coins", 80) },
            new LiveEventDef { id = "team", type = "TeamBattle", name = "Team Battle", days = "Tue,Thu,Sat", priority = 3, entryFuel = 1, allowRevive = true, mapSize = 70, teamSize = 5, roundSeconds = 150, win = new Reward("Coins", 80) },
            new LiveEventDef { id = "race", type = "Race", name = "Race", days = "Sat,Sun", priority = 2, entryFuel = 1, allowRevive = true, botCount = 0, win = new Reward("Gems", 3), obstacles = 6 },
            new LiveEventDef { id = "maze", type = "Maze", name = "Maze", days = "Wed,Sun", priority = 2, entryFuel = 1, allowRevive = true, playerSpeedMultiplier = 0.5333f, obstacleTypes = "spin,slide", botCount = 0, roundSeconds = 120, obstacles = 5, win = new Reward("Coins", 70) },
            new LiveEventDef { id = "tournament", type = "Tournament", name = "Tournament", days = "all", priority = 4, entryFuel = 1, allowRevive = true, unclaimedAtEnd = "grace", durationHours = 24f, mapSize = 64, botCount = 7, botAggression = 0.5f, roundSeconds = 120, participation = new Reward("Coins", 5), win = new Reward("Coins", 0) },
        };

        public static List<TournamentReward> DefaultTournamentRewards() => new List<TournamentReward>
        {
            new TournamentReward { fromRank = 1, toRank = 1, reward = new Reward("Gems", 30) },
            new TournamentReward { fromRank = 2, toRank = 3, reward = new Reward("Gems", 15) },
            new TournamentReward { fromRank = 4, toRank = 10, reward = new Reward("Coins", 300) },
            new TournamentReward { fromRank = 11, toRank = 9999, reward = new Reward("Coins", 50) },
        };
    }

    // ------------------------------------------------------------------------------------------ tiers
    [Serializable]
    public class TierDef
    {
        public string name = "Seedling";
        public int stars = 0;
    }

    /// <summary>PRD: Tiers content is open. A simple ladder by stars, shown on the placeholder Tiers screen.</summary>
    [Serializable]
    public class TiersConfig
    {
        public List<TierDef> list = new List<TierDef>();

        public static List<TierDef> Defaults() => new List<TierDef>
        {
            new TierDef { name = "Seedling", stars = 0 }, new TierDef { name = "Sprout", stars = 5 },
            new TierDef { name = "Farmhand", stars = 15 }, new TierDef { name = "Grower", stars = 30 },
            new TierDef { name = "Rancher", stars = 60 }, new TierDef { name = "Land Baron", stars = 100 },
        };
    }

    // ------------------------------------------------------------------------------------------ UI theme
    /// <summary>PRD UI Theme and Style Guide: every colour token (screens never hardcode colours).</summary>
    [Serializable]
    public class UITheme
    {
        public string sky = "#27B4FF", skyLight = "#9FE6FF", grass = "#76E03C", grassDark = "#35B52E";
        public string wheat = "#FFC928", barnRed = "#F23B2F", wood = "#E89C4B", woodDark = "#8F4A18";
        public string outline = "#46220A", cream = "#FFF7DC", white = "#FFFFFF", disabled = "#B8B2A7";
        public string primary = "#45D62A", primaryEdge = "#249A12", secondary = "#2296FF", secondaryEdge = "#0F66CC";
        public string premium = "#FFCE1F", premiumEdge = "#F09A00", danger = "#FF4136", dangerEdge = "#BF1F17";
        public string ad = "#B455FF", adEdge = "#7C2BD1";
        public string coins = "#FFC61A", gems = "#FF3DA8", fuel = "#FF8414", stars = "#FFD92E", season = "#12C7B2";
        public string survivor = "#FF6230", teamBlue = "#2296FF", teamRed = "#FF4136", race = "#8A4DFF", maze = "#12C7B2", tournament = "#FFC61A";
        // light backgrounds of cards and shelves
        public string paper = "#FFFDF4", paperGreen = "#D9F8BE", paperGreenDeep = "#B9EE93", paperGold = "#FFE77A", paperTeal = "#BDF5EC";
        public string paperPink = "#FFD3F0", paperOrange = "#FFDDB0", paperShade = "#EADFC4";
        public string goldText = "#C27400", basket = "#EBB052", basketDark = "#C98A2E";
        // the round map
        public string fieldLight = "#CFF39E", fieldDark = "#C3EB8F";
        [Tooltip("Land colours in a round, the player first, then the bots in turn (comma separated).")]
        public string playerColors = "#2B8CFF,#FF3B3B,#A24BFF,#00CDB4,#FF9A1F,#FF3D9A,#FFD21F,#5A48F2,#FF7A59,#E04BE0,#12C2D6,#FF8FB8,#8E24C9,#0E9F7E,#D81E5B,#FFB870,#C79BFF,#B5480F,#8CF0DC,#E8A800,#3A5BD9";
        [Tooltip("Font files in Resources/Fonts: titles, buttons and numbers.")]
        public string displayFont = "LilitaOne-Regular";
        [Tooltip("Font file in Resources/Fonts: small texts.")]
        public string bodyFont = "Nunito-Bold";
        [Tooltip("Background dim behind pop-ups (0-1).")]
        public float dim = 0.45f;
        [Tooltip("How strongly the crop pictures show inside the lands of a round (0 = plain colour, 1 = full).")]
        public float landCropStrength = 0.1f;
        [Tooltip("Height of the side under every land, in units (0 = flat).")]
        public float landDepth = 0.28f;
        [Tooltip("Width of the dark line around every land, in units (0 = none).")]
        public float landEdge = 0.1f;
        [Tooltip("Light and shade on buttons, panels and icons (0 = flat colours, 1 = glossy).")]
        public float gloss = 1f;
    }
}
