using System;
using UnityEngine;

namespace TerritoryIO.Gameplay
{
    /// <summary>
    /// The choices made in the start screen's Settings panel, saved on the device (PlayerPrefs).
    /// The first time (or after Reset) they are copied from your GameSettings asset.
    /// They override the matching GameSettings fields only when the game is started from the start screen.
    /// </summary>
    [Serializable]
    public class PlayerOptions
    {
        public const string PrefsKey = "TerritoryIO.Options";
        /// <summary>Bump when a default changes and saved options must be updated (see Load).</summary>
        public const int CurrentVersion = 2;

        public static readonly string[] DifficultyNames = { "Default", "Easy", "Normal", "Hard" };
        public static readonly string[] GraphicsNames = { "Default", "Low", "Medium", "High", "Ultra" };
        public static readonly string[] ControlNames = { "Joystick", "Point to finger" };
        public static readonly string[] MinimapNames = { "Default", "On", "Off" };
        /// <summary>"Enemy against the clock" (the CHALLENGE button). Default = GameSettings > Enable Challenge.</summary>
        public static readonly string[] ChallengeNames = { "Default", "On", "Off" };
        /// <summary>Phone vibration (kill, death, enemy close).</summary>
        public static readonly string[] VibrationNames = { "On", "Off" };
        /// <summary>Game sound (the lobby's sound button).</summary>
        public static readonly string[] SoundNames = { "On", "Off" };

        /// <summary>Settings > Map choices: "Levels" first, then every MapShape.</summary>
        public static string[] MapNames
        {
            get
            {
                string[] shapes = Enum.GetNames(typeof(MapShape));
                var names = new string[shapes.Length + 1];
                names[0] = "Levels";
                Array.Copy(shapes, 0, names, 1, shapes.Length);
                return names;
            }
        }

        /// <summary>Index into MapNames (0 = Levels).</summary>
        public int MapChoice
        {
            get => levels ? 0 : mapShape + 1;
            set
            {
                levels = value == 0;
                if (value > 0) mapShape = value - 1;
            }
        }

        /// <summary>Which CurrentVersion these options were saved with (0 = before versions existed).</summary>
        public int version;
        public string playerName = "You";
        public int botCount = 6;
        /// <summary>Index into DifficultyNames. 0 = use the GameSettings values.</summary>
        public int difficulty;
        /// <summary>Index into GraphicsNames. 0 = use the GameSettings values.</summary>
        public int graphics;
        public int controls;
        /// <summary>True = play the levels (continents and states); false = use mapShape.</summary>
        public bool levels = true;
        public int mapShape;
        /// <summary>Index into MinimapNames. 0 = use GameSettings > Show Minimap.</summary>
        public int minimap;
        /// <summary>Index into ChallengeNames. 0 = use GameSettings > Enable Challenge.</summary>
        public int challenge;
        /// <summary>Index into VibrationNames. 0 = on.</summary>
        public int vibration;
        /// <summary>Index into SoundNames. 0 = on.</summary>
        public int sound;

        /// <summary>Turns the game's sound on or off (all sounds go through the AudioListener).</summary>
        public void ApplySound() => AudioListener.volume = sound == 0 ? 1f : 0f;

        public static PlayerOptions Load(GameSettings defaults)
        {
            string json = PlayerPrefs.GetString(PrefsKey, "");
            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    var o = JsonUtility.FromJson<PlayerOptions>(json);
                    if (o != null)
                    {
                        // v2: the game now has 6 enemies instead of 9, and levels. Older saved options say 9 / no levels.
                        if (o.version < 2)
                        {
                            o.botCount = 6;
                            o.levels = true;
                        }
                        o.version = CurrentVersion;
                        return o.Clamped();
                    }
                }
                catch (Exception) { /* corrupt prefs: fall back to defaults */ }
            }
            return FromSettings(defaults);
        }

        public static PlayerOptions FromSettings(GameSettings s)
        {
            return new PlayerOptions
            {
                version = CurrentVersion,
                playerName = s.humanName,
                botCount = s.botCount,
                difficulty = 0,
                graphics = 0,
                controls = (int)s.controlScheme,
                levels = s.useLevels,
                mapShape = (int)s.mapShape,
                minimap = 0,
                challenge = 0,
                vibration = 0,
                sound = 0
            }.Clamped();
        }

        public void Save()
        {
            PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(Clamped()));
            PlayerPrefs.Save();
        }

        public static void Reset()
        {
            PlayerPrefs.DeleteKey(PrefsKey);
            PlayerPrefs.Save();
        }

        public PlayerOptions Clamped()
        {
            if (string.IsNullOrWhiteSpace(playerName)) playerName = "You";
            if (playerName.Length > 16) playerName = playerName.Substring(0, 16);
            botCount = Mathf.Clamp(botCount, 0, 15);
            difficulty = Mathf.Clamp(difficulty, 0, DifficultyNames.Length - 1);
            graphics = Mathf.Clamp(graphics, 0, GraphicsNames.Length - 1);
            controls = Mathf.Clamp(controls, 0, ControlNames.Length - 1);
            mapShape = Mathf.Clamp(mapShape, 0, Enum.GetValues(typeof(MapShape)).Length - 1);
            minimap = Mathf.Clamp(minimap, 0, MinimapNames.Length - 1);
            challenge = Mathf.Clamp(challenge, 0, ChallengeNames.Length - 1);
            vibration = Mathf.Clamp(vibration, 0, VibrationNames.Length - 1);
            sound = Mathf.Clamp(sound, 0, SoundNames.Length - 1);
            return this;
        }

        /// <summary>
        /// Writes these options into the running copy of the settings.
        /// Returns the bot speed factor of the difficulty (applied every frame to the live bot speed).
        /// </summary>
        public float ApplyTo(GameSettings run)
        {
            Clamped();
            run.humanName = playerName;
            run.botCount = botCount;
            run.controlScheme = (ControlScheme)controls;
            run.useLevels = levels;
            if (challenge != 0) run.enableChallenge = challenge == 1;
            var shape = (MapShape)mapShape;
            run.mapShape = shape == MapShape.CustomImage && run.customMapImage == null ? MapShape.Rectangle : shape;

            // Graphics presets: resolution (grid), land detail (pixels per cell), anti-aliasing, render scale.
            switch (graphics)
            {
                // With the land shader, land detail only matters on devices that can't run it.
                // (resolution, land detail, anti-aliasing, render scale on PC, render scale on phones)
                case 1: SetGraphics(run, 4, 3, AntiAliasing.Off, 1f, 1f); break;
                case 2: SetGraphics(run, 5, 4, AntiAliasing.X2, 1f, 1f); break;
                case 3: SetGraphics(run, 6, 6, AntiAliasing.X4, 1.25f, 1f); break;
                case 4: SetGraphics(run, 8, 8, AntiAliasing.X8, 1.5f, 1.25f); break;
            }

            // The player can no longer choose a difficulty: a value saved by an older version is ignored.
            difficulty = 0;
            switch (difficulty)
            {
                case 1: // Easy: calm, slow bots
                    SetBots(run, 0f, 0.15f, 0.1f, 0.5f, 8, false);
                    return 0.85f;
                case 2: // Normal
                    SetBots(run, 0.2f, 0.6f, 0.2f, 0.8f, 5, false);
                    return 1f;
                case 3: // Hard: bots hunt you and are a bit faster
                    SetBots(run, 0.6f, 1f, 0.4f, 1f, 3, true);
                    return 1.1f;
                default:
                    return 1f;
            }
        }

        private static void SetGraphics(GameSettings s, int resolution, int detail, AntiAliasing aa, float scale,
            float mobileScale)
        {
            s.resolution = resolution;
            s.landDetail = detail;
            s.smoothLandEdges = true;
            s.antiAliasing = aa;
            s.renderScale = scale;
            s.mobileRenderScale = mobileScale;
        }

        private static void SetBots(GameSettings s, float aggrMin, float aggrMax, float greedMin, float greedMax,
            int caution, bool hunt)
        {
            s.aggressionMin = aggrMin;
            s.aggressionMax = aggrMax;
            s.greedMin = greedMin;
            s.greedMax = greedMax;
            s.caution = caution;
            s.botsHuntPlayer = hunt;
        }
    }
}
