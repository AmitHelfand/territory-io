using System.Collections;
using System.Collections.Generic;
using TerritoryIO.Controls;
using TerritoryIO.Core;
using TerritoryIO.View;
using UnityEngine;

namespace TerritoryIO.Gameplay
{
    /// <summary>Playing; GameOver = out of lives (the game waits for your choice); Victory = level finished.</summary>
    public enum GameState { Playing, GameOver, Victory }

    /// <summary>
    /// The only component you need in the scene. Shows the start screen, builds the arena, camera,
    /// players and HUD, runs the game loop and owns every rule (trail, capture, collisions, death, win).
    /// All tuning lives in the GameSettings asset assigned to "Settings".
    /// The game runs on a copy of that asset (so the start screen's choices never change your file);
    /// fields marked (live) are copied from your file every frame, so Inspector tuning still works.
    /// </summary>
    public partial class GameManager : MonoBehaviour
    {
        [Tooltip("Create one: Project window > right-click > Create > Territory.io > Game Settings. " +
                 "Empty = default values.")]
        public GameSettings settings;

        /// <summary>The settings of the running game (your asset + start-screen choices).</summary>
        public GameSettings Settings => run != null ? run : Tuned;
        public GridMap Grid { get; private set; }
        public IReadOnlyList<Player> Players => players;
        public Player Human { get; private set; }
        public GameState State { get; private set; }
        public string EndReason { get; private set; }
        public float EndPercent { get; private set; }
        /// <summary>Place of the last finished round in the high score table (1-10), 0 = not in the top 10.</summary>
        public int EndRank { get; private set; }
        public bool Paused { get; private set; }
        /// <summary>True while a game is built (false on the start screen).</summary>
        public bool InGame { get; private set; }
        /// <summary>Seconds played in this round (stops while paused).</summary>
        public float RoundTime { get; private set; }
        /// <summary>The crown lying on the map, or null.</summary>
        public Pickup Crown => crown;
        /// <summary>Short news line for the HUD (crown appeared, land stolen...) and when it was set (RoundTime).</summary>
        public string News { get; private set; }
        public float NewsTime { get; private set; }
        public float NewsSeconds { get; private set; } = 2.5f;

        /// <summary>True when playing the levels (maps shaped like continents and states).</summary>
        public bool UsingLevels { get; private set; }
        /// <summary>The level being played (null when UsingLevels is false).</summary>
        public LevelInfo Level { get; private set; }
        /// <summary>Level number minus 1 (0 = level 1). Level = its map.</summary>
        public int LevelIndex { get; private set; }
        /// <summary>Lives left in this level, including the one being played.</summary>
        public int Lives { get; private set; }
        /// <summary>Coins earned in the round that just ended (shown on the end panel).</summary>
        public int CoinsThisRound { get; private set; }
        public int LifePrice => Settings.lifePrice;
        /// <summary>An ad is playing: the game is on hold.</summary>
        public bool InAd { get; private set; }
        /// <summary>Out of lives and an ad may still give one more life this level.</summary>
        public bool CanWatchAdForLife => State == GameState.GameOver && AdsAllowed && Settings.offerAdForLife && adLivesUsed < Settings.adLivesPerLevel;
        /// <summary>Ads may be shown in this level (the back office "Ads" column; levels 1-3 have none).</summary>
        public bool AdsAllowed => !UsingLevels || LevelPlan.AdsIn(LevelIndex);
        /// <summary>The sword and rocket lying on the map (null if none).</summary>
        public Pickup Sword => sword;
        public Pickup Nitro => nitro;
        public Pickup Ghost => ghost;
        public Pickup Explosion => explosion;
        public bool CanBuyLife => InGame && State != GameState.Victory && Lives < Settings.maxLives;

        /// <summary>Level progress (%) banked from the lives you already lost (the most land you had in each).</summary>
        public float BankedPercent { get; private set; }
        /// <summary>The most land (%) you had in the life you are playing now.</summary>
        public float TryPercent { get; private set; }
        /// <summary>Level progress in %: banked lives + this life. The level is finished at winPercent (100).</summary>
        public float LevelProgress => Mathf.Min(100f, BankedPercent + TryPercent);
        /// <summary>The level's tutorial tip ("" = not a tutorial level).</summary>
        public string Tip { get; private set; } = "";
        /// <summary>The level was finished with bonusPercent (75%) in one life: the bonus level comes next.</summary>
        public bool BonusEarned { get; private set; }

        /// <summary>Grid cells per world unit (GameSettings.resolution). All "units" settings are multiplied by it.</summary>
        public int Res { get; private set; } = 1;
        /// <summary>Own trail cells right behind the head that can't kill you (needed for curves).</summary>
        public int NeckCells { get; private set; } = 4;
        /// <summary>Max distance moved per sub-step, in cells. Below 1 so no cell is ever skipped.</summary>
        private const float SubStep = 0.4f;

        private readonly List<Player> players = new List<Player>();
        private readonly CaptureSolver solver = new CaptureSolver();
        private GameSettings run;
        private float botSpeedFactor = 1f;
        /// <summary>The back office numbers of the level being played (null without a level list).</summary>
        private LevelTuning levelRow;
        /// <summary>Start screen's Minimap choice: 0 = follow GameSettings, 1 = on, 2 = off.</summary>
        private int minimapChoice;
        private TerritoryRenderer territory;
        private HudController hud;
        private MainMenu menu;
        private CameraFollow cameraFollow;
        private Camera cam;
        private System.Random rng;
        private float endTime;
        private Pickup crown;
        private float nextCrownTime;
        private bool startedFromMenu;
        private Pickup sword, nitro;
        private float nextSwordTime, nextNitroTime;
        private Pickup ghost, explosion;
        private float nextGhostTime, nextExplosionTime;
        /// <summary>RoundTime when the last prize (crown, sword or rocket) appeared.</summary>
        private float lastPrizeTime;
        private int adLivesUsed;
        /// <summary>Times you died since the last death ad (an ad every deathAdAfter deaths). Counts across levels.</summary>
        private int deathsSinceAd;
        /// <summary>Real time of the last death ad (at least deathAdMinGap seconds between two).</summary>
        private float lastDeathAdTime = -9999f;

        private static readonly string[] BotNames =
        {
            "Vortex", "Pixel", "Comet", "Nimbus", "Quark", "Ember", "Glitch", "Orbit",
            "Rune", "Sable", "Tango", "Zephyr", "Flux", "Mosaic", "Juno"
        };

        // ------------------------------------------------------------------ setup

        private void Start()
        {
            if (settings == null)
            {
                Debug.Log("Territory.io: no GameSettings assigned, using defaults. " +
                          "Create one via Create > Territory.io > Game Settings to tune the game.");
                settings = ScriptableObject.CreateInstance<GameSettings>();
            }

            StartBackOffice(); // back office values + "You're offline" screen (GameManager.Remote.cs)
            StartAds();
            SetupCamera();
            if (settings.showStartScreen) ShowMenu();
            else BuildWorld(false);
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
            DisplaySetup.Restore();
            if (run != null) Destroy(run);
            DestroyBackOffice();
        }

        // ------------------------------------------------------------------ menu / game lifecycle

        /// <summary>Removes the running game (if any) and shows the start screen.</summary>
        public void ShowMenu()
        {
            InBonus = false;
            Room = RoomKind.None;
            TearDownWorld();
            if (menu != null) return;
            menu = new GameObject("StartScreen").AddComponent<MainMenu>();
            menu.Init(this);
        }

        /// <summary>Real ads (Unity LevelPlay) on phones when the back office has the keys; else the placeholder.</summary>
        private void StartAds()
        {
            if (Application.isEditor || !Application.isMobilePlatform) return;
            string key = Tuned.levelPlayAppKey, unit = Tuned.rewardedAdUnitId;
            if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(unit))
            {
                Debug.Log("Territory.io ads: no LevelPlay App Key / ad unit in the back office yet, using placeholder ads.");
                return;
            }
            Ads.Service = new LevelPlayAdService(key.Trim(), unit.Trim());
        }

        /// <summary>Called by the START button.</summary>
        public void StartFromMenu()
        {
            if (menu != null) Destroy(menu.gameObject);
            menu = null;
            Room = RoomKind.None;
            BuildWorld(true);
        }

        /// <summary>Victory panel's NEXT LEVEL: builds the next level's map (back to level 1 after the last).</summary>
        public void NextLevel()
        {
            if (InRoom)
            {
                ShowMenu(); // Challenge Room / Supernova over: back to the lobby
                return;
            }
            if (InBonus)
            {
                // After the bonus level: the next level (it was already chosen when the level was finished).
                InBonus = false;
                BuildWorld(startedFromMenu);
                return;
            }
            if (BonusEarned && State == GameState.Victory)
            {
                StartBonusLevel(); // GameManager.Bonus.cs
                return;
            }
            if (!UsingLevels)
            {
                StartRound();
                return;
            }
            Progress.CurrentLevel = (LevelIndex + 1) % LevelPlan.Count;
            BuildWorld(startedFromMenu);
        }

        public void SetPaused(bool paused)
        {
            if (!InGame) return;
            Paused = paused;
            Time.timeScale = paused ? 0f : 1f;
        }

        /// <param name="useMenuOptions">Apply the start screen's Settings (name, bots, difficulty, map, graphics, controls).</param>
        private void BuildWorld(bool useMenuOptions)
        {
            TearDownWorld();

            // Work on a copy so nothing here changes your GameSettings file.
            // Tuned = your GameSettings file with the newest back office values on top (GameManager.Remote.cs).
            RefreshTuned();
            run = Instantiate(Tuned);
            run.name = settings.name + " (running)";
            startedFromMenu = useMenuOptions;
            PlayerOptions menuOptions = useMenuOptions ? PlayerOptions.Load(Tuned) : null;
            botSpeedFactor = menuOptions != null ? menuOptions.ApplyTo(run) : 1f;
            minimapChoice = menuOptions != null ? menuOptions.minimap : 0;
            Haptics.Enabled = menuOptions == null || menuOptions.vibration == 0;
            UsingLevels = run.useLevels && LevelPlan.Count > 0;
            LevelIndex = UsingLevels ? Progress.CurrentLevel : 0;
            // This level's numbers and features from the back office (enemies, speed, goal, which prizes, ads).
            levelRow = UsingLevels ? LevelPlan.Row(LevelIndex) : null;
            if (levelRow != null) levelRow.ApplyTo(run);
            if (InBonus) SetUpBonusSettings(); // GameManager.Bonus.cs: no enemies, no prizes, one life
            if (InRoom) SetUpRoomSettings();   // GameManager.Rooms.cs: Challenge Room / Supernova
            CopyLiveSettings();

            rng = run.seed == 0 ? new System.Random() : new System.Random(run.seed);

            DisplaySetup.Apply((int)run.antiAliasing, run.renderScale, run.mobileRenderScale, run.nativeResolutionOnMobile,
                run.targetFrameRate);

            // Everything runs in "cell space": 1 world unit in Unity = 1 grid cell.
            // Resolution R makes the grid R times finer, so settings in units are multiplied by R.
            Res = Mathf.Clamp(run.resolution, 1, 8);
            NeckCells = 2 + Mathf.CeilToInt(2.5f * Res);
            bool[] mask;
            int w, h;
            if (UsingLevels)
            {
                // The map is the level's outline, its longest side Level.Size units, plus a margin of wall.
                // Map size grows from level to level (back office "Map size"); the bonus level is Antarctica.
                Level = InBonus ? Levels.Antarctica : InRoom ? RoomMap : LevelPlan.MapFor(LevelIndex);
                int size = InBonus ? Mathf.Clamp(run.bonusMapSize, 30, 250) : InRoom ? RoomMapSize : LevelPlan.MapSizeFor(LevelIndex);
                Vector2 extent = Level.Extent;
                const int marginUnits = 3;
                w = (Mathf.Max(20, Mathf.RoundToInt(size * extent.x)) + 2 * marginUnits) * Res;
                h = (Mathf.Max(20, Mathf.RoundToInt(size * extent.y)) + 2 * marginUnits) * Res;
                mask = MapShapes.BuildLevel(Level, w, h, marginUnits * Res);
            }
            else
            {
                Level = null;
                LevelIndex = 0;
                w = Mathf.Max(20, run.arenaWidth) * Res;
                h = Mathf.Max(20, run.arenaHeight) * Res;
                mask = MapShapes.Build(run, w, h);
            }
            Grid = new GridMap(w, h, run.botCount + 1, mask);
            Tip = UsingLevels && !InBonus && !InRoom ? LevelPlan.TipFor(LevelIndex) : "";
            Palette.Current = InBonus ? Palette.Snow : Palette.Farm;

            SetupCamera();
            CreatePlayers();

            territory = new GameObject("Territory").AddComponent<TerritoryRenderer>();
            territory.Init(Grid, id => players[id - 1].Color, run.smoothLandEdges,
                !UsingLevels && run.mapShape == MapShape.Rectangle, !run.smoothTrails, 4 * Res, run.landDetail, run.landShader,
                3f * Res, CropOf);

            hud = new GameObject("HUD").AddComponent<HudController>();
            hud.Init(this);

            InGame = true;
            StartRound();
        }

        /// <summary>Copies the (live) GameSettings fields into the running copy, keeping the start screen's choices.</summary>
        private void CopyLiveSettings()
        {
            run.CopyLiveFrom(Tuned, botSpeedFactor);
            if (levelRow != null) run.botSpeed = Mathf.Clamp(levelRow.botSpeed, 2f, 25f) * botSpeedFactor;
            if (minimapChoice != 0) run.showMinimap = minimapChoice == 1;
        }

        /// <summary>Destroys everything BuildWorld created.</summary>
        private void TearDownWorld()
        {
            StopAllCoroutines();
            Paused = false;
            Time.timeScale = 1f;
            InGame = false;
            foreach (Player p in players)
                if (p != null) Destroy(p.gameObject);
            players.Clear();
            Human = null;
            if (territory != null) Destroy(territory.gameObject);
            if (hud != null) Destroy(hud.gameObject);
            territory = null;
            hud = null;
            Grid = null;
            RemoveCrown();
            RemovePrize(ref sword);
            RemovePrize(ref nitro);
            RemovePrize(ref ghost);
            RemovePrize(ref explosion);
            ResetChallenge();
            ClearBonusItems();
            ClearRoomItems();
            InAd = false;
            if (cameraFollow != null) cameraFollow.Target = null;
            if (run != null) Destroy(run);
            run = null;
        }

        private void SetupCamera()
        {
            cam = Camera.main;
            if (cam == null)
            {
                cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
            }
            cam.orthographic = true;
            cam.orthographicSize = Settings.cameraSize * Res;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Background;
            cam.allowMSAA = true;
            if (Grid != null) cam.transform.position = new Vector3(Grid.Width * 0.5f, Grid.Height * 0.5f, -10f);
            cam.transform.rotation = Quaternion.identity;

            cameraFollow = cam.GetComponent<CameraFollow>();
            if (cameraFollow == null) cameraFollow = cam.gameObject.AddComponent<CameraFollow>();
        }

        private void CreatePlayers()
        {
            int total = run.botCount + 1;
            for (int id = 1; id <= total; id++)
            {
                bool human = id == 1;
                var go = new GameObject(human ? "Player_Human" : $"Player_Bot_{id}");
                var p = go.AddComponent<Player>();

                IPlayerBrain brain;
                Sprite sprite;
                Color32 color;
                if (human)
                {
                    var input = go.AddComponent<HumanInput>();
                    input.Scheme = run.controlScheme;
                    brain = input;
                    sprite = run.humanSprite;
                    color = run.humanColor;
                }
                else
                {
                    float aggression = Mathf.Lerp(run.aggressionMin, run.aggressionMax, (float)rng.NextDouble());
                    float greed = Mathf.Lerp(run.greedMin, run.greedMax, (float)rng.NextDouble());
                    brain = Room == RoomKind.Supernova ? new SupernovaBrain(rng.Next(), aggression)
                        : (IPlayerBrain)new BotBrain(rng.Next(), aggression, greed);
                    var sprites = run.botSprites;
                    sprite = sprites != null && sprites.Length > 0 ? sprites[(id - 2) % sprites.Length] : null;
                    color = Crops.Colors[CropOf(id)]; // the bonus level: teams share a crop
                }

                string name = human ? run.humanName : BotNames[(id - 2) % BotNames.Length];
                p.Setup(id, name, color, human, brain, sprite, run.tintSprites,
                    run.headSize * Res, run.rotateSprite, run.spriteAngleOffset,
                    run.smoothTrails ? run.trailWidth * Res : 0f);
                players.Add(p);
                if (human) Human = p;
            }
            cameraFollow.Target = Human.transform;
        }

        public void StartRound()
        {
            StopAllCoroutines();
            foreach (Player p in players) p.Die();
            Grid.ClearAll();
            RemoveCrown();
            ResetChallenge();
            RoundTime = 0f;
            nextTickTime = 0f;
            nextCrownTime = run.crownInterval;
            News = null;
            Lives = Mathf.Max(1, run.livesPerLevel);
            CoinsThisRound = 0;
            BankedPercent = 0f;
            TryPercent = 0f;
            BonusEarned = false;
            adLivesUsed = 0;
            ResetCropCount(); // GameManager.Crops.cs: "5 crop coins in one level" starts again
            RemovePrize(ref sword);
            RemovePrize(ref nitro);
            RemovePrize(ref ghost);
            RemovePrize(ref explosion);
            nextGhostTime = run.ghostInterval;
            nextExplosionTime = run.explosionInterval;
            nextSwordTime = run.crownInterval + run.swordAfterCrown; // 15 s after the first crown
            lastPrizeTime = -999f;
            nextNitroTime = run.nitroInterval;
            foreach (Player p in players) SpawnPlayer(p, true);
            if (InBonus) StartBonus(); // GameManager.Bonus.cs: crops on the map, the clock
            else if (InRoom) StartRoom(); // GameManager.Rooms.cs
            else if (Level != null) SetNews($"Level {LevelIndex + 1}: {Level.Name}");

            State = GameState.Playing;
            EndReason = null;
            EndRank = 0;
            SetPaused(false);
            cameraFollow.SnapToTarget();
        }

        /// <param name="newRound">True at the start of a round (resets kills); false when coming back after dying.</param>
        private void SpawnPlayer(Player p, bool newRound)
        {
            Vector2Int center = FindSpawnCell();
            int r = Room == RoomKind.Supernova ? -1 : run.startSize * Res; // Supernova: nobody has land
            for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
            {
                bool inShape;
                switch (run.startShape)
                {
                    case StartShape.Square: inShape = true; break;
                    case StartShape.Diamond: inShape = Mathf.Abs(dx) + Mathf.Abs(dy) <= r; break;
                    default: inShape = dx * dx + dy * dy <= r * r + r; break; // rounded disc
                }
                int x = center.x + dx, y = center.y + dy;
                if (inShape && Grid.IsPlayable(x, y) && Grid.GetTrail(x, y) == 0) Grid.SetOwner(x, y, p.Id);
            }

            float a = (float)rng.NextDouble() * Mathf.PI * 2f;
            p.Spawn(center, new Vector2(Mathf.Cos(a), Mathf.Sin(a)), newRound);
            ApplyLiveSettings(p);
        }

        private Vector2Int FindSpawnCell()
        {
            int r = run.startSize * Res;
            int margin = r + 4 * Res;
            Vector2Int candidate = new Vector2Int(Grid.Width / 2, Grid.Height / 2);
            for (int attempt = 0; attempt < 400; attempt++)
            {
                candidate = new Vector2Int(rng.Next(margin, Grid.Width - margin), rng.Next(margin, Grid.Height - margin));
                if (IsAreaFree(candidate, r + 2 * Res) && !HeadNear(candidate, r + 8 * Res)) return candidate;
            }
            // Crowded map: any playable free cell.
            for (int attempt = 0; attempt < 2000; attempt++)
            {
                candidate = new Vector2Int(rng.Next(1, Grid.Width - 1), rng.Next(1, Grid.Height - 1));
                if (IsAreaFree(candidate, 1)) return candidate;
            }
            return candidate;
        }

        private bool IsAreaFree(Vector2Int c, int r)
        {
            for (int y = c.y - r; y <= c.y + r; y++)
            for (int x = c.x - r; x <= c.x + r; x++)
            {
                if (!Grid.IsPlayable(x, y)) return false;
                if (Grid.GetOwner(x, y) != 0 || Grid.GetTrail(x, y) != 0) return false;
            }
            return true;
        }

        private bool HeadNear(Vector2Int c, int dist)
        {
            foreach (Player q in players)
                if (q.Alive && Mathf.Abs(q.Cell.x - c.x) + Mathf.Abs(q.Cell.y - c.y) <= dist) return true;
            return false;
        }

        /// <summary>Settings that may be changed while playing.</summary>
        private void ApplyLiveSettings(Player p)
        {
            p.Speed = (p.IsHuman ? run.humanSpeed : run.botSpeed) * Res * (p.HasNitro ? run.nitroSpeedMultiplier : 1f);
            p.TurnRate = p.IsHuman ? run.humanTurnRate : run.botTurnRate;
        }

        // ------------------------------------------------------------------ loop

        private void Update()
        {
            if (!InGame || InAd) return; // an ad is on screen: everything waits
            if (OfflineBlocked) return;  // "You're offline" screen: everything waits until the internet is back

            if (InputUtil.BackPressed())
            {
                if (State == GameState.Playing) SetPaused(!Paused);
                else QuitToMenu();
                return;
            }
            if (Paused) return;

            CopyLiveSettings(); // (live) fields follow your GameSettings file
            cam.orthographicSize = run.cameraSize * Res;

            // Only while playing: out of lives or level finished = everything stands still.
            if (State == GameState.Playing)
            {
                float dt = Mathf.Min(Time.deltaTime, 0.1f);
                for (int i = 0; i < players.Count; i++)
                {
                    Player p = players[i];
                    if (!p.Alive) continue;
                    ApplyLiveSettings(p);
                    p.Steer(p.Brain.DesiredHeading(p, this), dt);
                    Move(p, p.Speed * dt);
                }
                foreach (Player p in players)
                    if (p.Alive) p.UpdateVisual();

                UpdateCrown(dt);
                UpdatePrizes(dt);
                UpdateChallenge(dt);
                UpdateProximityVibration();

                if (Human.Alive)
                {
                    float now = Grid.AreaPercent(Human.Id);
                    Human.BestPercent = Mathf.Max(Human.BestPercent, now);
                    TryPercent = Mathf.Max(TryPercent, now);
                }
                if (InBonus) UpdateBonus(dt);
                if (InRoom) UpdateRoom(dt); // GameManager.Rooms.cs
                UpdateDaily(dt); // GameManager.Daily.cs: play time and today's challenges
            }

            // 75% in one life: the sign rises, then the bonus level starts by itself.
            if (ShowingBonusSign && Time.unscaledTime - endTime > BonusSignSeconds)
            {
                StartBonusLevel();
                return;
            }

            // Space / Enter on the end panel: next level after a win, restart the level when out of lives.
            if (State != GameState.Playing && Time.unscaledTime - endTime > 0.75f && InputUtil.KeyRestartPressed())
            {
                if (State == GameState.Victory) NextLevel();
                else RestartLevel();
            }
        }

        /// <summary>Moves in small sub-steps and runs the rules for every cell the head enters.</summary>
        private void Move(Player p, float distance)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(distance / SubStep));
            float stepLen = distance / steps;
            for (int s = 0; s < steps && p.Alive; s++)
            {
                p.Position += p.Heading * stepLen;
                var cell = new Vector2Int(Mathf.FloorToInt(p.Position.x), Mathf.FloorToInt(p.Position.y));
                if (cell == p.Cell) continue;

                // The edge of the map doesn't kill: you slide along it (or turn back in a corner).
                if (!CanEnter(p.Cell, cell))
                {
                    p.Position -= p.Heading * stepLen;
                    if (!SlideAlongWall(p, stepLen)) continue;
                    cell = new Vector2Int(Mathf.FloorToInt(p.Position.x), Mathf.FloorToInt(p.Position.y));
                    if (cell == p.Cell) continue;
                }

                // Moving diagonally: also visit the corner cell between, so trails are always
                // 4-connected. Otherwise players could slip through a diagonal trail.
                if (cell.x != p.Cell.x && cell.y != p.Cell.y)
                {
                    var a = new Vector2Int(cell.x, p.Cell.y);
                    var b = new Vector2Int(p.Cell.x, cell.y);
                    Vector2 back = p.Position - p.Heading * (stepLen * 0.5f);
                    Vector2Int corner = (Player.CellCenter(a) - back).sqrMagnitude <= (Player.CellCenter(b) - back).sqrMagnitude ? a : b;
                    EnterCell(p, corner);
                    if (!p.Alive) return;
                }
                EnterCell(p, cell);
            }
        }

        /// <summary>The cell is on the map (and, moving diagonally, at least one of the two corner cells is too).</summary>
        private bool CanEnter(Vector2Int from, Vector2Int to)
        {
            if (!Grid.IsPlayable(to.x, to.y)) return false;
            if (to.x == from.x || to.y == from.y) return true;
            return Grid.IsPlayable(to.x, from.y) || Grid.IsPlayable(from.x, to.y);
        }

        /// <summary>
        /// The head would go into the wall: move along the wall instead (left/right or up/down, whichever is
        /// closer to where you were heading). In a corner with no way along it, turn round. Returns true if it moved.
        /// </summary>
        private bool SlideAlongWall(Player p, float stepLen)
        {
            Vector2 h = p.Heading;
            var alongX = new Vector2(Mathf.Sign(h.x), 0f);
            var alongY = new Vector2(0f, Mathf.Sign(h.y));
            bool xFirst = Mathf.Abs(h.x) >= Mathf.Abs(h.y);
            for (int i = 0; i < 2; i++)
            {
                bool useX = (i == 0) == xFirst;
                if (Mathf.Abs(useX ? h.x : h.y) < 0.05f) continue;
                Vector2 dir = useX ? alongX : alongY;
                Vector2 pos = p.Position + dir * stepLen;
                var c = new Vector2Int(Mathf.FloorToInt(pos.x), Mathf.FloorToInt(pos.y));
                if (c != p.Cell && !Grid.IsPlayable(c.x, c.y)) continue;
                p.Heading = dir;
                p.Position = pos;
                return true;
            }
            p.Heading = -h; // a corner: turn round
            return false;
        }

        /// <summary>The rule pipeline, run each time a head enters a new cell.</summary>
        private void EnterCell(Player p, Vector2Int cell)
        {
            if (!Grid.IsPlayable(cell.x, cell.y)) return; // never happens: Move() slides along walls
            p.Cell = cell;

            // Nitro: the first enemy you touch (its land, its trail or its head) loses everything to you.
            if (p.HasNitro)
            {
                Player target = NitroTarget(p, cell);
                if (target != null) NitroStrike(p, target);
                if (!p.Alive) return;
            }

            // Trails
            int trailOwner = Grid.GetTrail(cell.x, cell.y);
            if (trailOwner == p.Id && Room != RoomKind.Supernova) // Supernova: your own short trail is harmless
            {
                if (p.IsRecentTrail(cell, NeckCells)) return; // just wobbling over our own neck
                Kill(p, null, "You crossed your own trail");
                return;
            }
            if (trailOwner != 0 && trailOwner != p.Id)
            {
                // A ghost's trail can't be cut: you just drive over it. (A ghost CAN cut yours.)
                Player victim = players[trailOwner - 1];
                if (!victim.HasGhost && !SameTeam(victim, p)) Kill(victim, p, $"Cut by {p.DisplayName}"); // teammates can't
            }

            // Head-on: touching the head of a player standing in its own land kills you;
            // touching a head that is outside its land cuts that player.
            int cellOwner = Grid.GetOwner(cell.x, cell.y);
            float touch = 0.5f * Res;
            for (int i = 0; i < players.Count; i++)
            {
                Player q = players[i];
                if (q == p || !q.Alive || (q.Position - p.Position).sqrMagnitude > touch * touch) continue;
                if (p.HasGhost || q.HasGhost) continue; // heads pass through a ghost
                if (SameTeam(p, q)) continue;           // and through a teammate (bonus level)
                bool qHome = Grid.GetOwner(q.Cell.x, q.Cell.y) == q.Id;
                bool pHome = cellOwner == p.Id;
                if (qHome && pHome) continue; // both safe at home
                if (qHome)
                {
                    Kill(p, q, $"Crashed into {q.DisplayName}");
                    return;
                }
                Kill(q, p, $"Crashed into {p.DisplayName}"); // q was outside: it gets cut
            }

            // Territory
            if (cellOwner == p.Id)
            {
                if (p.Trail.Count > 0) Capture(p);
            }
            else
            {
                Grid.SetTrail(cell.x, cell.y, p.Id);
                p.Trail.Add(cell);
                p.TrailTimes.Add(RoundTime);
            }

            if (p.Alive) p.Brain.OnCellEntered(p, this);
        }

        private void Capture(Player p)
        {
            foreach (Vector2Int c in p.Trail)
            {
                Grid.SetTrail(c.x, c.y, 0);
                Grid.SetOwner(c.x, c.y, p.Id);
            }
            p.ClearTrail();
            AfterLandGrew(p);
        }

        /// <summary>After p got new land: fill holes it now surrounds, kill whoever lost all their land, check the win.</summary>
        private void AfterLandGrew(Player p)
        {
            solver.FillEnclosed(Grid, p.Id);

            foreach (Player q in players)
                if (q != p && q.Alive && Grid.Area(q.Id) == 0 && !SameTeam(q, p))
                    Kill(q, p, $"{p.DisplayName} took all your land");

            CheckVictory(p);
        }

        /// <summary>
        /// The level is finished when the level progress (the land of every life added up) reaches winPercent (100%),
        /// or at once when you own bonusPercent (75%) in one life: then the bonus level comes next.
        /// </summary>
        private void CheckVictory(Player p)
        {
            if (p != Human || !p.Alive || State != GameState.Playing) return;
            float now = Grid.AreaPercent(p.Id);
            TryPercent = Mathf.Max(TryPercent, now);
            if (InBonus || InRoom) return; // the bonus level and the rooms end by their clock
            DailyOnePercent(now); // daily challenge "80% in one shot"

            bool bonus = UsingLevels && now >= run.bonusPercent;
            if (!bonus && BankedPercent + TryPercent < run.winPercent - 0.001f) return;

            // Level finished: coins, and the next level opens.
            AddCoins(run.coinsPerLevel);
            if (UsingLevels)
            {
                Progress.Unlocked = LevelIndex + 1;
                Progress.CurrentLevel = (LevelIndex + 1) % LevelPlan.Count;
            }
            string where = Level != null ? Level.Name : "the arena";
            BonusEarned = bonus;
            EndRound(GameState.Victory, bonus ? $"{run.bonusPercent:0}% of {where} in one life!  BONUS LEVEL!"
                : $"You finished {where}!", bonus ? now : LevelProgress);
        }

        private void Kill(Player victim, Player killer, string reason)
        {
            if (!victim.Alive) return;

            float percent = Grid.AreaPercent(victim.Id);
            // You kill an enemy = ALL of its land becomes yours, and its trail too (so its land joins yours).
            // Enemies killed by others lose their land. You lose a life = your land is cleared (you start again
            // small), but it is kept in your level progress.
            bool steal = victim != Human && killer == Human && killer.Alive && Room != RoomKind.Supernova; // no land there
            foreach (Vector2Int c in victim.Trail)
            {
                if (Grid.GetTrail(c.x, c.y) != victim.Id) continue;
                Grid.SetTrail(c.x, c.y, 0);
                if (steal) Grid.SetOwner(c.x, c.y, killer.Id);
            }
            if (victim == Human) BankLife();
            int stolen = steal ? Grid.TransferOwner(victim.Id, killer.Id) : Grid.ClearOwner(victim.Id);
            victim.Die();

            if (killer != null && killer != victim)
            {
                killer.Kills++;
                if (killer == Human && State == GameState.Playing && run.coinsPerKill > 0)
                {
                    AddCoins(run.coinsPerKill);
                    SetNews($"You got {victim.DisplayName}!  +{run.coinsPerKill} coins");
                }
            }
            if (killer == Human && victim != Human) DailyOnKill(); // daily challenge "100 kills"
            if (steal && stolen > 0)
            {
                SetNews($"You got {victim.DisplayName}!  Its land is yours" +
                        (run.coinsPerKill > 0 ? $"  +{run.coinsPerKill} coins" : ""));
                solver.FillEnclosed(Grid, killer.Id); // holes inside the new land are yours too
                CheckVictory(killer);
            }
            CropOnKill(victim, killer, percent); // GameManager.Crops.cs: coins of the victim's crop
            ChallengeOnKill(victim, killer);
            BonusOnKill(victim, killer);
            RoomOnKill(victim, killer);
            VibrateOnKill(victim, killer);

            if (victim == Human)
            {
                if (State == GameState.Playing) HumanDied(reason, Mathf.Max(percent, victim.BestPercent));
            }
            else
            {
                StartCoroutine(RespawnLater(victim));
            }
        }

        // ------------------------------------------------------------------ lives and coins

        private void AddCoins(int amount)
        {
            if (amount <= 0) return;
            Progress.AddCoins(amount);
            CoinsThisRound += amount;
        }

        /// <summary>You are losing a life: the most land you had in it is added to the level progress.</summary>
        private void BankLife()
        {
            if (State != GameState.Playing || Grid == null || InBonus || InRoom) return;
            TryPercent = Mathf.Max(TryPercent, Grid.AreaPercent(Human.Id));
            BankedPercent = Mathf.Min(100f, BankedPercent + TryPercent);
            TryPercent = 0f;
        }

        /// <summary>You lost a life: come back on a small new piece of land, or (no lives left) the game waits for your choice.</summary>
        private void HumanDied(string reason, float percent)
        {
            if (InBonus)
            {
                EndBonus(reason); // GameManager.Bonus.cs: one life only, the bonus is over
                return;
            }
            if (InRoom)
            {
                // Challenge Room / Supernova: no lives, you come back a moment later.
                SetNews($"{reason}!", 2.5f);
                StartCoroutine(RespawnHumanLater());
                return;
            }
            Lives--;
            // Every 2nd death (deathAdAfter) an ad (deathAdSeconds, 45 s), but never twice within
            // deathAdMinGap (1 minute): then it waits for the next death. Not in levels without ads (1-3).
            deathsSinceAd++;
            if (run.deathAdAfter > 0 && deathsSinceAd >= run.deathAdAfter && AdsAllowed &&
                Time.unscaledTime - lastDeathAdTime >= run.deathAdMinGap)
            {
                deathsSinceAd = 0;
                lastDeathAdTime = Time.unscaledTime;
                ShowAd("Death", run.deathAdSeconds, false, watched => { });
            }
            if (Lives > 0)
            {
                SetNews((Lives == 1 ? $"{reason}!  Last life!" : $"{reason}!  {Lives} lives left") +
                        $"  Progress {LevelProgress:0}%", 3.5f);
                StartCoroutine(RespawnHumanLater());
                return;
            }

            // Out of lives. Your level progress stays until you choose: buy a life, or restart the level.
            State = GameState.GameOver;
            EndReason = reason;
            EndPercent = LevelProgress;
            EndRank = 0;
            endTime = Time.unscaledTime;
        }

        private IEnumerator RespawnHumanLater()
        {
            yield return new WaitForSeconds(run.humanRespawnDelay);
            RespawnHuman();
        }

        /// <summary>Brings you back in the safest spot of your land (or on new start land if you have none).</summary>
        private void RespawnHuman()
        {
            if (Human.Alive || State != GameState.Playing) return;
            if (Grid.Area(Human.Id) > 0 && TryFindSafestOwnedCell(Human.Id, out Vector2Int cell))
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                Human.Spawn(cell, new Vector2(Mathf.Cos(a), Mathf.Sin(a)), false);
                ApplyLiveSettings(Human);
            }
            else
            {
                SpawnPlayer(Human, false);
            }
            cameraFollow.SnapToTarget();
        }

        /// <summary>
        /// The cell of a player's land that is furthest from its border (so you don't come back right next to an enemy).
        /// One breadth-first search over the land's bounding box.
        /// </summary>
        private bool TryFindSafestOwnedCell(int id, out Vector2Int best)
        {
            best = default;
            if (!Grid.GetOwnerBounds(id, out int minX, out int minY, out int maxX, out int maxY)) return false;
            int bw = maxX - minX + 1, bh = maxY - minY + 1;
            var dist = new int[bw * bh];
            var queue = new Queue<int>();
            for (int y = 0; y < bh; y++)
            for (int x = 0; x < bw; x++)
            {
                int i = y * bw + x;
                if (Grid.GetOwner(minX + x, minY + y) != id) { dist[i] = 0; continue; }
                bool edge = x == 0 || y == 0 || x == bw - 1 || y == bh - 1
                    || Grid.GetOwner(minX + x + 1, minY + y) != id || Grid.GetOwner(minX + x - 1, minY + y) != id
                    || Grid.GetOwner(minX + x, minY + y + 1) != id || Grid.GetOwner(minX + x, minY + y - 1) != id;
                dist[i] = edge ? 1 : int.MaxValue;
                if (edge) queue.Enqueue(i);
            }
            int bestDist = 0;
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                int x = i % bw, y = i / bw, d = dist[i];
                if (d > bestDist) { bestDist = d; best = new Vector2Int(minX + x, minY + y); }
                if (x > 0 && dist[i - 1] == int.MaxValue) { dist[i - 1] = d + 1; queue.Enqueue(i - 1); }
                if (x < bw - 1 && dist[i + 1] == int.MaxValue) { dist[i + 1] = d + 1; queue.Enqueue(i + 1); }
                if (y > 0 && dist[i - bw] == int.MaxValue) { dist[i - bw] = d + 1; queue.Enqueue(i - bw); }
                if (y < bh - 1 && dist[i + bw] == int.MaxValue) { dist[i + bw] = d + 1; queue.Enqueue(i + bw); }
            }
            return bestDist > 0;
        }

        /// <summary>Gives one more life (from coins, or later from an ad). When out of lives you come straight back.</summary>
        public void AddLife()
        {
            if (!InGame || State == GameState.Victory) return;
            Lives = Mathf.Min(Lives + 1, Mathf.Max(1, run.maxLives));
            if (State == GameState.GameOver)
            {
                State = GameState.Playing;
                EndReason = null;
                SetPaused(false);
                RespawnHuman();
            }
        }

        /// <summary>The "+1 LIFE" button: pays lifePrice coins for a life. Returns false if you can't.</summary>
        public bool BuyLife()
        {
            if (!CanBuyLife)
            {
                if (InGame && Lives >= run.maxLives) SetNews($"You already have {Lives} lives (the most)");
                return false;
            }
            if (!Progress.TrySpend(run.lifePrice))
            {
                SetNews($"You need {run.lifePrice} coins for a life (you have {Progress.Coins})");
                return false;
            }
            AddLife();
            SetNews($"+1 life!  {Lives} lives");
            return true;
        }

        /// <summary>Out of lives and gave up: records the score and starts the level again from the beginning.</summary>
        public void RestartLevel()
        {
            RecordGameOver();
            StartRound();
        }

        /// <summary>Out of lives and went to the menu: records the score first.</summary>
        public void QuitToMenu()
        {
            RecordGameOver();
            ShowMenu();
        }

        private void RecordGameOver()
        {
            if (InGame && State == GameState.GameOver && Human != null)
                HighScores.Add(Human.DisplayName, EndPercent, Human.Kills, false);
        }

        /// <summary>Ends the round and records it in the high scores.</summary>
        private void EndRound(GameState state, string reason, float percent)
        {
            EndChallenge("Level finished!");
            State = state;
            EndReason = reason;
            EndPercent = percent;
            endTime = Time.unscaledTime;
            EndRank = HighScores.Add(Human.DisplayName, percent, Human.Kills, state == GameState.Victory);
        }

        // ------------------------------------------------------------------ crown power-up

        /// <param name="seconds">How long the HUD shows it.</param>
        private void SetNews(string text, float seconds = 2.5f)
        {
            News = text;
            NewsTime = RoundTime;
            NewsSeconds = seconds;
        }

        /// <summary>
        /// The crown challenge: a crown appears close to you. Take the land under it (circle it with your trail,
        /// or drive over it and get back home) before it disappears = crownCoins coins.
        /// </summary>
        private void UpdateCrown(float dt)
        {
            RoundTime += dt;

            if (!run.enableCrown)
            {
                RemoveCrown();
                return;
            }

            if (crown == null)
            {
                if (RoundTime >= nextCrownTime && Human.Alive)
                {
                    SpawnCrown();
                    lastPrizeTime = RoundTime;
                    nextCrownTime = RoundTime + Mathf.Max(1f, run.crownInterval);
                }
                return;
            }

            if (!crown.Tick(dt))
            {
                RemoveCrown();
                return;
            }

            // Is the land under the crown yours now?
            var cell = new Vector2Int(Mathf.FloorToInt(crown.Position.x), Mathf.FloorToInt(crown.Position.y));
            if (Human.Alive && Grid.GetOwner(cell.x, cell.y) == Human.Id)
            {
                RemoveCrown();
                AddCoins(run.crownCoins);
                SetNews($"CROWN!  You took the land around it.  +{run.crownCoins} coins");
                VibrateOnPrize();
            }
        }

        private void SpawnCrown()
        {
            Vector2Int cell = FindCrownCell();
            crown = new GameObject("Crown").AddComponent<Pickup>();
            crown.Setup(PickupKind.Crown, SpriteFactory.Crown, SpriteFactory.Arrow, Player.CellCenter(cell),
                run.crownSize * Res, run.crownLifetime, run.crownBlinkTime);
            SetNews($"A crown!  Take the land around it for +{run.crownCoins} coins", 3.5f);
        }

        private void RemoveCrown()
        {
            if (crown != null) Destroy(crown.gameObject);
            crown = null;
        }

        /// <summary>A spot close to you (crownMaxDistance), on land that is not yours yet.</summary>
        private Vector2Int FindCrownCell()
        {
            for (int attempt = 0; attempt < 400; attempt++)
            {
                Vector2Int c = RandomCellInReach();
                if (IsGoodCrownCell(c, Human.Id) && Grid.GetOwner(c.x, c.y) == 0) return c;
            }
            return FindFreeCrownCell();
        }

        private Vector2Int FindFreeCrownCell()
        {
            // A random spot within reach of you: first on empty land, then anywhere that isn't a trail.
            for (int pass = 0; pass < 2; pass++)
            for (int attempt = 0; attempt < 300; attempt++)
            {
                Vector2Int c = RandomCellInReach();
                if (IsGoodCrownCell(c, -1) && (pass == 1 || Grid.GetOwner(c.x, c.y) == 0)) return c;
            }
            for (int attempt = 0; attempt < 2000; attempt++)
            {
                var c = new Vector2Int(rng.Next(0, Grid.Width), rng.Next(0, Grid.Height));
                if (Grid.IsPlayable(c.x, c.y)) return c;
            }
            return new Vector2Int(Grid.Width / 2, Grid.Height / 2);
        }

        /// <summary>Max distance from the human (in cells) a crown may appear at. 0 = no limit.</summary>
        private float CrownReach => Human != null && Human.Alive && run.crownMaxDistance > 0f ? run.crownMaxDistance * Res : 0f;

        private bool InCrownReach(Vector2Int c)
        {
            float reach = CrownReach;
            return reach <= 0f || (Player.CellCenter(c) - Human.Position).sqrMagnitude <= reach * reach;
        }

        private Vector2Int RandomCellInReach()
        {
            float reach = CrownReach;
            if (reach <= 0f) return new Vector2Int(rng.Next(1, Grid.Width - 1), rng.Next(1, Grid.Height - 1));
            // Not right on top of you either: between 40% and 100% of the reach.
            float a = (float)rng.NextDouble() * Mathf.PI * 2f;
            float r = reach * Mathf.Lerp(0.4f, 1f, (float)rng.NextDouble());
            Vector2 p = Human.Position + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            return new Vector2Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y));
        }

        /// <summary>Playable, not on a trail, not on the given player's land, and not hugging a wall.</summary>
        private bool IsGoodCrownCell(Vector2Int c, int notOwner)
        {
            if (!Grid.IsPlayable(c.x, c.y) || Grid.GetTrail(c.x, c.y) != 0) return false;
            if (notOwner > 0 && Grid.GetOwner(c.x, c.y) == notOwner) return false;
            int m = 2 * Res;
            return Grid.IsPlayable(c.x - m, c.y) && Grid.IsPlayable(c.x + m, c.y) &&
                   Grid.IsPlayable(c.x, c.y - m) && Grid.IsPlayable(c.x, c.y + m);
        }

        // ------------------------------------------------------------------ sword and nitro prizes, ads

        /// <summary>Spawns, expires and hands out the sword and the rocket (you only: bots ignore them).</summary>
        private void UpdatePrizes(float dt)
        {
            float headSize = run.headSize * Res;
            if (Human.Alive) Human.TickNitro(dt, headSize);
            if (Human.Alive) Human.TickGhost(dt);

            UpdatePrize(ref sword, ref nextSwordTime, run.enableSword, run.swordInterval, dt,
                () => SpawnPrize(PickupKind.Sword, SpriteFactory.Sword, run.swordSize, run.swordLifetime, "A sword appeared!"));
            UpdatePrize(ref nitro, ref nextNitroTime, run.enableNitro, run.nitroInterval, dt,
                () => SpawnPrize(PickupKind.Nitro, SpriteFactory.Rocket, run.nitroSize, run.nitroLifetime, "NITRO rocket appeared!"));
            UpdatePrize(ref ghost, ref nextGhostTime, run.enableGhost, run.ghostInterval, dt,
                () => SpawnPrize(PickupKind.Ghost, SpriteFactory.Ghost, run.ghostSize, run.ghostLifetime, "A ghost appeared!"));
            UpdatePrize(ref explosion, ref nextExplosionTime, run.enableExplosion, run.explosionInterval, dt,
                () => SpawnPrize(PickupKind.Explosion, SpriteFactory.Explosion, run.explosionSize, run.explosionLifetime, "An explosion appeared!"));
        }

        private void UpdatePrize(ref Pickup prize, ref float nextTime, bool enabled, float interval, float dt, System.Func<Pickup> spawn)
        {
            if (!enabled)
            {
                RemovePrize(ref prize);
                return;
            }
            if (prize == null)
            {
                // Due, and no other prize appeared just now (the crown always has its exact time).
                if (RoundTime >= nextTime && RoundTime - lastPrizeTime >= run.minPrizeGap)
                {
                    prize = spawn();
                    lastPrizeTime = RoundTime;
                    nextTime = RoundTime + Mathf.Max(1f, interval);
                }
                return;
            }
            if (!prize.Tick(dt))
            {
                RemovePrize(ref prize);
                return;
            }

            float r = run.crownPickupRadius * Res;
            if (!Human.Alive || (Human.Position - prize.Position).sqrMagnitude > r * r) return;
            PickupKind kind = prize.Kind;
            RemovePrize(ref prize);
            if (kind == PickupKind.Sword) GrabSword();
            else if (kind == PickupKind.Nitro) GrabNitro();
            else if (kind == PickupKind.Ghost) GrabGhost();
            else if (kind == PickupKind.Explosion) GrabExplosion();
        }

        private Pickup SpawnPrize(PickupKind kind, Sprite sprite, float size, float lifetime, string news)
        {
            Vector2Int cell = FindFreeCrownCell();
            var prize = new GameObject(kind.ToString()).AddComponent<Pickup>();
            prize.Setup(kind, sprite, SpriteFactory.Arrow, Player.CellCenter(cell), size * Res, lifetime, run.crownBlinkTime);
            SetNews(news);
            return prize;
        }

        private static void RemovePrize(ref Pickup prize)
        {
            if (prize != null) Destroy(prize.gameObject);
            prize = null;
        }

        private void GrabSword()
        {
            AddCoins(run.coinsPerSword);
            SetNews($"SWORD!  +{run.coinsPerSword} coins");
        }

        /// <summary>The rocket: the game holds for an ad (timer at the bottom), then nitro starts.</summary>
        private void GrabNitro()
        {
            if (!AdsAllowed)
            {
                // No-ads level: the rocket is free.
                Human.SetNitro(run.nitroDuration);
                ApplyLiveSettings(Human);
                SetNews("NITRO!  Touch ANY enemy to take ALL its land!");
                return;
            }
            ShowAd("Nitro", run.nitroAdSeconds, false, watched =>
            {
                if (!Human.Alive || State != GameState.Playing) return;
                Human.SetNitro(run.nitroDuration);
                ApplyLiveSettings(Human);
                SetNews("NITRO!  Touch ANY enemy to take ALL its land!");
            });
        }

        private void GrabGhost()
        {
            Human.SetGhost(run.ghostDuration);
            SetNews("GHOST!  Nobody can cut you, and you pass through heads!");
        }

        private void GrabExplosion()
        {
            ExplosionEffect.Play(Human.Position, Res, run.explosionGrow); // flash, shock wave, sparks, shake
            VibrateOnPrize();
            int gained = GrowLand(Human, Mathf.Max(1, Mathf.RoundToInt(run.explosionGrow * Res)));
            SetNews(gained > 0 ? "BOOM!  Your land grew!" : "BOOM!  No room to grow");
        }

        /// <summary>
        /// Explosion: all of p's land grows outward by about `cells` cells in every direction (one ring per step,
        /// so a circle stays roughly a circle). Walls and p's own trail are skipped; enemy land is taken;
        /// an enemy trail in the way is cut. Returns how many cells p gained.
        /// </summary>
        private int GrowLand(Player p, int cells)
        {
            if (!Grid.GetOwnerBounds(p.Id, out int minX, out int minY, out int maxX, out int maxY)) return 0;
            int before = Grid.Area(p.Id);
            var ring = new List<Vector2Int>();
            for (int step = 0; step < cells; step++)
            {
                // Alternate plus-shaped and square-shaped steps: together they grow round, not diamond or box.
                bool diagonals = step % 2 == 1;
                ring.Clear();
                int x0 = Mathf.Max(0, minX - 1), y0 = Mathf.Max(0, minY - 1);
                int x1 = Mathf.Min(Grid.Width - 1, maxX + 1), y1 = Mathf.Min(Grid.Height - 1, maxY + 1);
                for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    if (Grid.GetOwner(x, y) == p.Id || !Grid.IsPlayable(x, y) || Grid.GetTrail(x, y) == p.Id) continue;
                    if (OwnedBy(x + 1, y, p.Id) || OwnedBy(x - 1, y, p.Id) || OwnedBy(x, y + 1, p.Id) || OwnedBy(x, y - 1, p.Id) ||
                        (diagonals && (OwnedBy(x + 1, y + 1, p.Id) || OwnedBy(x - 1, y + 1, p.Id) ||
                                       OwnedBy(x + 1, y - 1, p.Id) || OwnedBy(x - 1, y - 1, p.Id))))
                        ring.Add(new Vector2Int(x, y));
                }
                if (ring.Count == 0) break;
                foreach (Vector2Int c in ring)
                {
                    int t = Grid.GetTrail(c.x, c.y);
                    if (t != 0 && !players[t - 1].HasGhost) Kill(players[t - 1], p, $"{p.DisplayName}'s explosion cut you"); // clears that trail
                    if (Grid.GetTrail(c.x, c.y) == 0) Grid.SetOwner(c.x, c.y, p.Id);
                }
                minX = x0; minY = y0; maxX = x1; maxY = y1;
            }
            AfterLandGrew(p);
            return Grid.Area(p.Id) - before;
        }

        private bool OwnedBy(int x, int y, int id) => Grid.InBounds(x, y) && Grid.GetOwner(x, y) == id;

        /// <summary>Out of lives panel: watch an ad, get one more life (keeping your land).</summary>
        public void WatchAdForLife()
        {
            if (!CanWatchAdForLife || InAd) return;
            ShowAd("ExtraLife", run.adForLifeSeconds, true, watched =>
            {
                if (!watched || State != GameState.GameOver) return;
                adLivesUsed++;
                AddLife();
                SetNews("+1 life!  Thanks for watching");
            });
        }

        /// <summary>Puts the game on hold while the ad service shows an ad, then calls onDone(watched to the end).</summary>
        private void ShowAd(string placement, float seconds, bool skippable, System.Action<bool> onDone)
        {
            InAd = true;
            Time.timeScale = 0f;
            Ads.Service.ShowRewarded(placement, seconds, skippable, watched =>
            {
                if (!InAd) return; // the game was closed meanwhile
                InAd = false;
                Time.timeScale = Paused ? 0f : 1f;
                onDone(watched);
            });
        }

        /// <summary>The enemy whose land, trail or head is at this cell, or null.</summary>
        private Player NitroTarget(Player p, Vector2Int cell)
        {
            int owner = Grid.GetOwner(cell.x, cell.y);
            if (owner != 0 && owner != p.Id && players[owner - 1].Alive) return players[owner - 1];
            int trail = Grid.GetTrail(cell.x, cell.y);
            if (trail != 0 && trail != p.Id && players[trail - 1].Alive) return players[trail - 1];
            float touch = 0.5f * Res;
            foreach (Player q in players)
                if (q != p && q.Alive && (q.Position - p.Position).sqrMagnitude <= touch * touch) return q;
            return null;
        }

        /// <summary>Nitro hit: the enemy dies and ALL its land becomes yours (even far away: you then have 2 bases).</summary>
        private void NitroStrike(Player p, Player victim)
        {
            p.SetNitro(0f);
            ApplyLiveSettings(p);
            victimPercentBeforeNitro = Grid.AreaPercent(victim.Id); // for its crop coins
            Grid.TransferOwner(victim.Id, p.Id); // first take the land, then the kill (which would clear it)
            Kill(victim, p, $"{p.DisplayName} hit you with nitro");
            victimPercentBeforeNitro = -1f;
            SetNews($"NITRO HIT!  {victim.DisplayName}'s land is yours!");
            CheckVictory(p);
        }

        private IEnumerator RespawnLater(Player p)
        {
            yield return new WaitForSeconds(run.respawnDelay);
            if (!p.Alive) SpawnPlayer(p, false);
        }
    }
}
