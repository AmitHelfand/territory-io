using UnityEngine;

namespace TerritoryIO.Gameplay
{
    public enum MapShape { Rectangle, Circle, Diamond, Hexagon, Donut, Cross, CustomImage }
    public enum StartShape { Circle, Square, Diamond }
    public enum ControlScheme { FloatingJoystick, PointTowardFinger }
    public enum ExpansionStyle { Random, TowardCenter, AwayFromCenter, TowardPlayer, AwayFromOthers }
    public enum AntiAliasing { Off = 1, X2 = 2, X4 = 4, X8 = 8 }
    public enum ScreenCorner { TopRight, TopLeft, BottomRight, BottomLeft }

    /// <summary>
    /// Every tunable value of the game in one asset.
    /// Create it: Project window > right-click > Create > Territory.io > Game Settings,
    /// then drag it into the "Settings" slot of the GameManager.
    /// Values marked (live) can be changed while playing.
    /// </summary>
    [CreateAssetMenu(fileName = "GameSettings", menuName = "Territory.io/Game Settings")]
    public class GameSettings : ScriptableObject
    {
        [Header("Start screen")]
        [Tooltip("Show the start screen (Start, Settings, High Scores, Quit) when you press Play. " +
                 "Untick to jump straight into the game using exactly these Inspector values.")]
        public bool showStartScreen = true;

        [Header("Display / sharpness (applied when a game starts)")]
        [Tooltip("SMOOTH LAND SHADER (recommended). Land borders are drawn as smooth curves, anti-aliased " +
                 "to exactly one screen pixel: no visible pixels at any zoom. Cheap, works on phones. " +
                 "Untick only if the land looks pink/missing on some device (then Land Detail is used).")]
        public bool landShader = true;
        [Tooltip("Only used when Land Shader is off or not supported. Texture pixels per grid cell. " +
                 "1 = soft/blurry edges, 4 = crisp, 6-8 = extra crisp on big PC screens (more memory).")]
        [Range(1, 8)] public int landDetail = 6;
        [Tooltip("Anti-aliasing: smooths the jagged edges of trails and heads. X4 is a good default, Off on weak phones.")]
        public AntiAliasing antiAliasing = AntiAliasing.X4;
        [Tooltip("Render scale (URP) on PC / Editor. 1 = screen resolution. Above 1 = sharper but heavier " +
                 "(supersampling: draws a bigger picture, then shrinks it). Below 1 = faster but blurrier.")]
        [Range(0.5f, 2f)] public float renderScale = 1.5f;
        [Tooltip("Render scale on phones. Phone screens are already very sharp and supersampling is expensive " +
                 "there, so 1 is best. Raise to 1.25 only on a strong phone.")]
        [Range(0.5f, 2f)] public float mobileRenderScale = 1f;
        [Tooltip("Phones: render at the screen's full native resolution (many phones start at a lower one).")]
        public bool nativeResolutionOnMobile = true;
        [Tooltip("Frames per second target. Phones default to 30 (choppy). 60 = smooth.")]
        [Range(30, 144)] public int targetFrameRate = 60;

        [Header("Arena (applied when you press Play)")]
        [Tooltip("Arena size in world units (1 unit = the size of one block in the old blocky version). " +
                 "Bigger = longer games.")]
        public int arenaWidth = 120;
        public int arenaHeight = 120;
        [Tooltip("SMOOTHNESS. Grid cells per world unit: how small the steps in a land border are. " +
                 "1 = old blocky look, 4 = OK, 6 = smooth, 8 = very smooth (default). Use 6 on a slow phone. " +
                 "Higher = a bit more work for bots and captures. Grid size = arena size x resolution.")]
        [Range(1, 8)] public int resolution = 8;
        [Tooltip("Shape of the playable area. Everything outside is wall.")]
        public MapShape mapShape = MapShape.Rectangle;
        [Tooltip("Only for CustomImage: white = playable, black/transparent = wall. " +
                 "In the texture's Import Settings tick Read/Write.")]
        public Texture2D customMapImage;
        [Tooltip("Soften land edges (removes the last bit of staircase).")]
        public bool smoothLandEdges = true;

        [Header("Trails")]
        [Tooltip("Draw trails as smooth lines that follow the exact path, instead of grid cells.")]
        public bool smoothTrails = true;
        [Tooltip("Trail line width in units (only for smooth trails).")]
        [Range(0.1f, 2f)] public float trailWidth = 0.6f;

        [Header("Starting land (applied on spawn)")]
        public StartShape startShape = StartShape.Circle;
        [Tooltip("Radius of your starting land, in units.")]
        [Range(2, 10)] public int startSize = 3;

        [Header("Human player")]
        public string humanName = "You";
        [Tooltip("(live) Units per second.")]
        [Range(2f, 25f)] public float humanSpeed = 12f;
        [Tooltip("(live) Degrees per second. Higher = tighter circles. 720+ feels almost instant.")]
        [Range(60f, 1080f)] public float humanTurnRate = 380f;
        [Tooltip("FloatingJoystick: drag from where you touch. PointTowardFinger: head toward your finger/cursor.")]
        public ControlScheme controlScheme = ControlScheme.FloatingJoystick;
        [Tooltip("Your tractor and trail colour (your field is corn).")]
        public Color humanColor = new Color(1f, 0.8f, 0.16f);

        [Header("Player images (applied on spawn)")]
        [Tooltip("Your head image. Leave empty for the default square. Draw it facing RIGHT.")]
        public Sprite humanSprite;
        [Tooltip("Images for bots, used in order. Leave empty for squares.")]
        public Sprite[] botSprites;
        [Tooltip("Colour the image with the player colour. Untick to keep the image's own colours.")]
        public bool tintSprites = false;
        [Tooltip("Head size in units.")]
        [Range(0.5f, 4f)] public float headSize = 1.4f;
        [Tooltip("Rotate the image toward the movement direction.")]
        public bool rotateSprite = true;
        [Tooltip("Extra rotation if your image does not face right: -90 if it faces up, 90 if it faces down, 180 if it faces left.")]
        public float spriteAngleOffset = 0f;

        [Header("Bots")]
        [Tooltip("Number of enemies.")]
        [Range(0, 15)] public int botCount = 6;
        [Tooltip("(live) Units per second.")]
        [Range(2f, 25f)] public float botSpeed = 10.5f;
        [Tooltip("(live) Degrees per second.")]
        [Range(60f, 1080f)] public float botTurnRate = 300f;
        [Tooltip("How much bots chase and cut other trails. Each bot gets a random value in this range.")]
        [Range(0f, 1f)] public float aggressionMin = 0.2f;
        [Range(0f, 1f)] public float aggressionMax = 0.7f;
        [Tooltip("How far bots venture out of their land (bigger loops, longer trails).")]
        [Range(0f, 1f)] public float greedMin = 0.2f;
        [Range(0f, 1f)] public float greedMax = 0.9f;
        [Tooltip("How close (units) an enemy may get before a bot runs home. Higher = more careful.")]
        [Range(1, 15)] public int caution = 5;
        [Tooltip("Which way bots like to expand.")]
        public ExpansionStyle expansion = ExpansionStyle.Random;
        [Tooltip("Bots go after YOUR trail first and from further away.")]
        public bool botsHuntPlayer = false;
        [Tooltip("Seconds before a dead bot comes back.")]
        public float respawnDelay = 3f;

        [Header("Rules")]
        [Tooltip("Level progress to finish the level, in %. Progress ADDS UP over your lives: the most land you had in " +
                 "each life is added (10% in the first life + 15% in the second = 25%). 100 = the whole map.")]
        [Range(5f, 100f)] public float winPercent = 100f;

        [Header("Levels, lives and coins")]
        [Tooltip("Play the levels (maps shaped like continents and states, see Gameplay/Levels.cs). " +
                 "Untick to use Map Shape instead. The start screen's Settings > Map overrides this.")]
        public bool useLevels = true;
        [Tooltip("The level list: numbers and features of every level. Normally comes from the back office " +
                 "Excel file (BackOffice/Territory_BackOffice.xlsx). Empty = the 8 maps are the levels, all with " +
                 "the values below.")]
        public LevelTuning[] levels = new LevelTuning[0];
        [Tooltip("Lives per level. When you die you start again from a small piece of land, but the land you had " +
                 "is kept in your level progress. " +
                 "After the last life the level starts again from the beginning.")]
        [Range(1, 9)] public int livesPerLevel = 3;
        [Tooltip("Seconds before you come back after losing a life.")]
        [Range(0.5f, 5f)] public float humanRespawnDelay = 1.5f;
        [Tooltip("Coins for every enemy you kill.")]
        [Range(0, 50)] public int coinsPerKill = 3;
        [Tooltip("Coins for finishing a level.")]
        [Range(0, 100)] public int coinsPerLevel = 5;
        [Tooltip("Coins it costs to buy one extra life.")]
        [Range(1, 100)] public int lifePrice = 40;
        [Tooltip("Most lives you can have at once (buying stops here).")]
        [Range(1, 9)] public int maxLives = 5;

        [Header("Crown challenge")]
        [Tooltip("A crown appears close to you. Take the land around it (circle it with your trail, or drive over it " +
                 "and get home) to win crownCoins coins.")]
        public bool enableCrown = false;
        [Tooltip("(live) Seconds between crowns. The first one appears this long after the round starts.")]
        [Range(5f, 120f)] public float crownInterval = 45f;
        [Tooltip("(live) Seconds a crown stays on the map before it disappears.")]
        [Range(3f, 60f)] public float crownLifetime = 15f;
        [Tooltip("(live) The crown blinks during its last this-many seconds.")]
        [Range(0f, 10f)] public float crownBlinkTime = 3f;
        [Tooltip("Coins for taking the land under the crown.")]
        [Range(0, 100)] public int crownCoins = 3;
        [Tooltip("Max distance (units) from you where a crown appears (it appears between 40% and 100% of this). " +
                 "The screen is about 24 units (Camera Size) from the middle to the top.")]
        [Range(4f, 100f)] public float crownMaxDistance = 14f;
        [Tooltip("Crown size on the map, in units.")]
        [Range(1f, 6f)] public float crownSize = 2.5f;
        [Tooltip("How close (units) your head must get to grab a prize (crown, sword, nitro).")]
        [Range(0.5f, 4f)] public float crownPickupRadius = 1.5f;

        [Header("Sword prize")]
        [Tooltip("Swords appear on the map. Grab one for coins.")]
        public bool enableSword = true;
        [Tooltip("(live) Seconds between swords.")]
        [Range(5f, 120f)] public float swordInterval = 45f;
        [Tooltip("(live) The first sword appears this many seconds after the first crown. With the same interval " +
                 "as the crown, swords always come this long after each crown, never at the same time.")]
        [Range(0f, 60f)] public float swordAfterCrown = 15f;
        [Tooltip("(live) Seconds a sword stays on the map.")]
        [Range(3f, 30f)] public float swordLifetime = 12f;
        [Tooltip("Coins for grabbing a sword.")]
        [Range(0, 50)] public int coinsPerSword = 2;
        [Tooltip("Sword size on the map, in units.")]
        [Range(1f, 6f)] public float swordSize = 2.3f;

        [Tooltip("(live) A sword or rocket that is due waits until at least this many seconds have passed " +
                 "since the last prize appeared, so two never pop up together.")]
        [Range(0f, 30f)] public float minPrizeGap = 10f;

        [Header("Nitro prize (rocket)")]
        [Tooltip("Rockets appear on the map. Grab one: a short ad plays, then you race at high speed and the " +
                 "FIRST enemy you touch (its land, its trail or its head) dies and ALL its land becomes yours.")]
        public bool enableNitro = true;
        [Tooltip("(live) Seconds between rockets. The first one appears this long after the round starts.")]
        [Range(10f, 300f)] public float nitroInterval = 60f;
        [Tooltip("(live) Seconds a rocket stays on the map.")]
        [Range(3f, 30f)] public float nitroLifetime = 12f;
        [Tooltip("Seconds the ad lasts before nitro starts (the game is on hold).")]
        [Range(1f, 30f)] public float nitroAdSeconds = 15f;
        [Tooltip("(live) Seconds of nitro. It also ends at the first enemy you touch.")]
        [Range(3f, 60f)] public float nitroDuration = 12f;
        [Tooltip("(live) Your speed during nitro, times normal speed.")]
        [Range(1.2f, 4f)] public float nitroSpeedMultiplier = 2.2f;
        [Tooltip("Rocket size on the map, in units.")]
        [Range(1f, 6f)] public float nitroSize = 2.6f;

        [Header("Ghost prize")]
        [Tooltip("Ghosts appear on the map. Grab one and for a few seconds you blink: nobody can cut your trail, " +
                 "heads pass through you, and you can still cut enemies' trails to kill them.")]
        public bool enableGhost = true;
        [Tooltip("(live) Seconds between ghosts. The first one appears this long after the round starts.")]
        [Range(10f, 300f)] public float ghostInterval = 50f;
        [Tooltip("(live) Seconds a ghost stays on the map.")]
        [Range(3f, 30f)] public float ghostLifetime = 12f;
        [Tooltip("(live) Seconds of ghost mode after you grab it.")]
        [Range(2f, 30f)] public float ghostDuration = 8f;
        [Tooltip("Ghost size on the map, in units.")]
        [Range(1f, 6f)] public float ghostSize = 2.5f;

        [Header("Explosion prize")]
        [Tooltip("Explosions appear on the map. Grab one and ALL your land instantly grows outward " +
                 "(a circle of radius 5 becomes 6). Enemy trails caught in it are cut.")]
        public bool enableExplosion = true;
        [Tooltip("(live) Seconds between explosions. The first one appears this long after the round starts.")]
        [Range(10f, 300f)] public float explosionInterval = 35f;
        [Tooltip("(live) Seconds an explosion stays on the map.")]
        [Range(3f, 30f)] public float explosionLifetime = 12f;
        [Tooltip("(live) How far your land grows, in units (1 = radius 5 becomes 6).")]
        [Range(0.25f, 5f)] public float explosionGrow = 1f;
        [Tooltip("Explosion size on the map, in units.")]
        [Range(1f, 6f)] public float explosionSize = 2.6f;

        [Header("Enemy against the clock (challenge)")]
        [Tooltip("Every Challenge Interval seconds the game names an enemy and you have a few seconds to kill it. " +
                 "Each kill pays coins and names the next enemy. Run out of time or die = the challenge is gone " +
                 "(no penalty) until the next one.")]
        public bool enableChallenge = true;
        [Tooltip("(live) Seconds between challenges. The first one starts this long after the round starts.")]
        [Range(10f, 600f)] public float challengeInterval = 90f;
        [Tooltip("(live) Seconds you get for each enemy.")]
        [Range(3f, 60f)] public float challengeSeconds = 15f;
        [Tooltip("(live) Coins for each enemy killed in time (on top of the normal coins for a kill).")]
        [Range(0, 200)] public int challengeCoins = 30;
        [Tooltip("(live) The enemy is never the one closest to you (at least 1 enemy is nearer), and is " +
                 "picked within this many units of you when possible, so it is reachable in time. Smaller = easier.")]
        [Range(10f, 150f)] public float challengeReach = 35f;

        [Header("Bonus level (Antarctica)")]
        [Tooltip("Take this much of the map in ONE life (without dying) and the level is finished: a big sign rises " +
                 "and you go to the bonus level.")]
        [Range(10f, 100f)] public float bonusPercent = 75f;
        [Tooltip("Seconds the bonus level (team battle) lasts.")]
        [Range(10f, 180f)] public float bonusSeconds = 60f;
        [Tooltip("Size of the Antarctica map, in units (longest side).")]
        [Range(30, 250)] public int bonusMapSize = 110;
        [Tooltip("Players per team: your team (corn, you + tractors) against the potato team.")]
        [Range(1, 8)] public int bonusTeamSize = 4;
        [Tooltip("Coins for every enemy you kill in the bonus level.")]
        [Range(0, 100)] public int bonusKillCoins = 5;
        [Tooltip("Your team owns this much of the map (%) = you win the bonus level.")]
        [Range(10f, 100f)] public float bonusTeamPercent = 75f;
        [Tooltip("Coins when your team wins the bonus level.")]
        [Range(0, 1000)] public int bonusWinCoins = 30;

        [Header("Daily challenges")]
        [Tooltip("Play at least dailyChallengeMinutes a day, this many days in a row, to get the daily challenges.")]
        [Range(1, 30)] public int dailyChallengeDays = 3;
        [Tooltip("Minutes of play a day that count as a played day.")]
        [Range(1f, 120f)] public float dailyChallengeMinutes = 10f;
        [Tooltip("Challenge 1: kill this many enemies today.")]
        [Range(1, 1000)] public int dailyKillsGoal = 100;
        [Range(0, 1000)] public int dailyKillsCoins = 50;
        [Tooltip("Challenge 2: own this much of a map in one life (one shot).")]
        [Range(10f, 100f)] public float dailyPercentGoal = 80f;
        [Range(0, 1000)] public int dailyPercentCoins = 50;

        [Header("Crop coins and stars")]
        [Tooltip("Kill an enemy = 1 coin of its crop for every this many % of the map it owned (8% = 2 coins).")]
        [Range(0.5f, 50f)] public float cropPercentPerCoin = 4f;
        [Tooltip("This many coins of one crop earned in ONE level = 1 star of that crop (the coins are kept).")]
        [Range(1, 100)] public int cropCoinsPerStar = 5;

        [Header("Challenge Room (lobby)")]
        [Tooltip("Coins of ONE crop it costs to enter the Challenge Room. You play that crop.")]
        [Range(1, 100)] public int challengeRoomEntryCoins = 10;
        [Tooltip("Stars (all crops added up) needed before the Challenge Room button opens.")]
        [Range(0, 1000)] public int challengeRoomUnlockStars = 3;
        [Tooltip("Enemies in the Challenge Room (each one is its own team with its own crop).")]
        [Range(1, 7)] public int challengeRoomBots = 2;
        [Tooltip("Seconds a Challenge Room lasts.")]
        [Range(20f, 600f)] public float challengeRoomSeconds = 90f;
        [Tooltip("Challenge Room map size in units (longest side).")]
        [Range(30, 250)] public int challengeRoomMapSize = 90;
        [Tooltip("Each crop you take in a room = this many coins of that crop.")]
        [Range(0, 10)] public int roomCoinsPerCrop = 1;
        [Tooltip("Coins (gold) for taking the most crops in the Challenge Room.")]
        [Range(0, 1000)] public int challengeRoomWinCoins = 30;
        [Tooltip("Seconds of the ad before a Challenge Room or Supernova Challenge starts (from level 4; placeholder length).")]
        [Range(0f, 120f)] public float challengeAdSeconds = 45f;

        [Header("Crops on the map (Challenge Room and Supernova)")]
        [Tooltip("A new crop appears every this many seconds.")]
        [Range(0.2f, 30f)] public float roomCropInterval = 2f;
        [Tooltip("Seconds a crop stays on the map (it blinks at the end).")]
        [Range(2f, 60f)] public float roomCropLifetime = 10f;
        [Tooltip("Most crops on the map at once.")]
        [Range(1, 60)] public int roomMaxCrops = 12;
        [Tooltip("Crop size on the map, in units (the prizes are about 2.5).")]
        [Range(1f, 6f)] public float roomCropSize = 2.5f;

        [Header("Supernova Challenge (lobby)")]
        [Tooltip("Stars earned in ONE day that open the Supernova Challenge for the rest of that day.")]
        [Range(1, 10000)] public int supernovaStarsPerDay = 100;
        [Tooltip("Other players in the Supernova Challenge (everyone for himself).")]
        [Range(1, 11)] public int supernovaBots = 5;
        [Tooltip("Seconds the Supernova Challenge lasts.")]
        [Range(20f, 600f)] public float supernovaSeconds = 90f;
        [Tooltip("Nobody has land: you only leave a trail of the last this many seconds. Touch someone's trail = he dies.")]
        [Range(1f, 20f)] public float supernovaTrailSeconds = 4f;
        [Tooltip("Supernova map size in units (longest side).")]
        [Range(30, 250)] public int supernovaMapSize = 100;
        [Tooltip("Coins (gold) for taking the most crops in the Supernova Challenge.")]
        [Range(0, 5000)] public int supernovaWinCoins = 100;

        [Header("Ads (Unity LevelPlay, rewarded ads only)")]
        [Tooltip("LevelPlay App Key of the Android app (LevelPlay dashboard > Apps). Empty = placeholder ads. " +
                 "Real ads start on the phone at the next launch after this is set.")]
        public string levelPlayAppKey = "2a5c6e10d";
        [Tooltip("LevelPlay rewarded ad unit id (LevelPlay dashboard > Ad units > Rewarded).")]
        public string rewardedAdUnitId = "nbbsueknnlan70ht";
        [Tooltip("Every this many deaths an ad plays (2 = after the 2nd, 4th, 6th death...). 0 = never.")]
        [Range(0, 9)] public int deathAdAfter = 2;
        [Tooltip("At least this many seconds between two death ads. If a death ad is due sooner, it waits for the next death.")]
        [Range(0f, 600f)] public float deathAdMinGap = 60f;
        [Tooltip("Seconds of the ad after dying (placeholder ads; real LevelPlay ads last as long as the ad).")]
        [Range(5f, 120f)] public float deathAdSeconds = 45f;
        [Tooltip("Out of lives: offer an ad that gives one more life.")]
        public bool offerAdForLife = true;
        [Tooltip("How many times per level the ad can give a life.")]
        [Range(1, 9)] public int adLivesPerLevel = 1;
        [Tooltip("Seconds the placeholder ad lasts when watched for a life.")]
        [Range(1f, 120f)] public float adForLifeSeconds = 45f;

        [Header("Lobby: daily reward and free gift")]
        [Tooltip("Coins for each day of the 7-day daily reward (come back every day for more).")]
        [Range(0, 1000)] public int dailyRewardDay1 = 5;
        [Range(0, 1000)] public int dailyRewardDay2 = 10;
        [Range(0, 1000)] public int dailyRewardDay3 = 15;
        [Range(0, 1000)] public int dailyRewardDay4 = 20;
        [Range(0, 1000)] public int dailyRewardDay5 = 25;
        [Range(0, 1000)] public int dailyRewardDay6 = 30;
        [Range(0, 1000)] public int dailyRewardDay7 = 50;
        [Tooltip("Hours between free gifts.")]
        [Range(0.01f, 24f)] public float giftHours = 4f;
        [Tooltip("Coins in a free gift.")]
        [Range(0, 1000)] public int giftCoins = 10;
        [Tooltip("Watch an ad to get this many times the gift coins (only once the player has reached level 4).")]
        [Range(1, 10)] public int giftAdMultiplier = 2;
        [Tooltip("Seconds of the free gift's ad (placeholder ads; real LevelPlay ads last as long as the ad).")]
        [Range(1f, 120f)] public float giftAdSeconds = 45f;

        [Header("Vibration (phones)")]
        [Tooltip("Vibrate when you kill, when you are killed, and when an enemy gets close.")]
        public bool enableVibration = true;
        [Tooltip("Length of the buzz when you kill an enemy, in milliseconds.")]
        [Range(0, 1000)] public int vibrateKillMs = 80;
        [Tooltip("Strength of the kill buzz, 0 to 1 (Android 8+).")]
        [Range(0f, 1f)] public float vibrateKillStrength = 0.6f;
        [Tooltip("Length of the buzz when you are killed, in milliseconds.")]
        [Range(0, 2000)] public int vibrateDeathMs = 400;
        [Range(0f, 1f)] public float vibrateDeathStrength = 1f;
        [Tooltip("The closeness warning starts when you would meet an enemy in less than this many seconds.")]
        [Range(0.2f, 3f)] public float proximityStartSeconds = 1f;
        [Tooltip("How directly you and the enemy must be heading at each other, in degrees. Bigger = warns more often.")]
        [Range(5f, 180f)] public float proximityHeadingAngle = 45f;
        [Tooltip("Strength of the first warning ticks, 0 to 1.")]
        [Range(0f, 1f)] public float proximityMinStrength = 0.15f;
        [Tooltip("Strength of the ticks just before you meet, 0 to 1.")]
        [Range(0f, 1f)] public float proximityMaxStrength = 1f;
        [Tooltip("Seconds between ticks when the warning starts.")]
        [Range(0.05f, 2f)] public float proximitySlowTick = 0.35f;
        [Tooltip("Seconds between ticks just before you meet.")]
        [Range(0.02f, 1f)] public float proximityFastTick = 0.06f;
        [Tooltip("Length of each warning tick, in milliseconds.")]
        [Range(5, 200)] public int proximityTickMs = 40;
        [Tooltip("Also warn when an enemy is about to cut your trail.")]
        public bool proximityTrailWarning = true;

        [Header("Minimap")]
        [Tooltip("(live) Small map of the whole arena in a corner: everyone's land, a dot for every player " +
                 "(yours is the big one with the white ring) and the crown.")]
        public bool showMinimap = true;
        [Tooltip("(live) Minimap size in screen pixels on a 1920x1080 screen (it scales with the screen).")]
        [Range(120f, 600f)] public float minimapSize = 260f;
        [Tooltip("(live) Which corner. Top corners sit under the score / leaderboard. " +
                 "Bottom corners are where thumbs usually are on a phone.")]
        public ScreenCorner minimapCorner = ScreenCorner.TopRight;
        [Tooltip("(live) 0 = invisible, 1 = solid.")]
        [Range(0.2f, 1f)] public float minimapOpacity = 0.85f;
        [Tooltip("(live) How many times per second the land on the minimap is redrawn. " +
                 "The dots move smoothly every frame anyway. Lower = cheaper on phones.")]
        [Range(1f, 15f)] public float minimapUpdatesPerSecond = 5f;
        [Tooltip("Sharpness of the minimap land, in pixels across (applied when a game starts). " +
                 "128 is plenty on phones; higher costs a bit more each update.")]
        [Range(64, 512)] public int minimapDetail = 160;

        [Header("Camera")]
        [Tooltip("(live) ZOOM. Units from the middle of the screen to the top. Bigger = zoomed out " +
                 "(you see more of the map). 16 = old close-up view, 24 = default, 30+ = very far.")]
        [Range(5f, 60f)] public float cameraSize = 24f;

        [Header("Random")]
        [Tooltip("0 = different every game. Any other number = same bots every game.")]
        public int seed = 0;

        /// <summary>Copies the (live) fields, so Inspector changes during Play still apply to the running copy.</summary>
        public void CopyLiveFrom(GameSettings src, float botSpeedFactor)
        {
            humanSpeed = src.humanSpeed;
            humanTurnRate = src.humanTurnRate;
            botSpeed = src.botSpeed * botSpeedFactor;
            botTurnRate = src.botTurnRate;
            cameraSize = src.cameraSize;
            respawnDelay = src.respawnDelay;
            crownInterval = src.crownInterval;
            crownLifetime = src.crownLifetime;
            crownBlinkTime = src.crownBlinkTime;
            crownCoins = src.crownCoins;
            crownMaxDistance = src.crownMaxDistance;
            swordInterval = src.swordInterval;
            swordAfterCrown = src.swordAfterCrown;
            minPrizeGap = src.minPrizeGap;
            swordLifetime = src.swordLifetime;
            nitroInterval = src.nitroInterval;
            nitroLifetime = src.nitroLifetime;
            nitroDuration = src.nitroDuration;
            nitroSpeedMultiplier = src.nitroSpeedMultiplier;
            ghostInterval = src.ghostInterval;
            ghostLifetime = src.ghostLifetime;
            ghostDuration = src.ghostDuration;
            explosionInterval = src.explosionInterval;
            explosionLifetime = src.explosionLifetime;
            explosionGrow = src.explosionGrow;
            challengeInterval = src.challengeInterval;
            challengeSeconds = src.challengeSeconds;
            challengeCoins = src.challengeCoins;
            challengeReach = src.challengeReach;
            showMinimap = src.showMinimap;
            minimapSize = src.minimapSize;
            minimapCorner = src.minimapCorner;
            minimapOpacity = src.minimapOpacity;
            minimapUpdatesPerSecond = src.minimapUpdatesPerSecond;
        }
    }
}
