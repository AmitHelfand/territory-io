using System;
using UnityEngine;

namespace TerritoryIO.Gameplay
{
    /// <summary>
    /// The numbers and features of ONE level, from the back office Excel file
    /// (BackOffice/Territory_BackOffice.xlsx, sheets "Levels" and "Features per level").
    /// The field names are the JSON names in BackOffice/settings.json.
    /// </summary>
    [Serializable]
    public class LevelTuning
    {
        [Tooltip("Level number, from 1.")]
        public int level = 1;
        [Tooltip("Map name, one of the maps in Gameplay/Levels.cs (Australia, Texas, Africa...). Unknown = maps in turn.")]
        public string map = "";
        [Tooltip("Map size: length of the map's longest side, in units. Bigger = bigger map. 0 = the map's own size.")]
        public int mapSize;
        [Tooltip("Tutorial tip shown at the start of the level (empty = no tip, a normal level).")]
        public string tip = "";
        [Tooltip("Level progress (%) to finish the level. Progress adds up over your lives.")]
        public float winPercent = 100f;
        [Tooltip("Number of enemies.")]
        public int botCount = 6;
        [Tooltip("Enemy speed, units per second (your speed is humanSpeed).")]
        public float botSpeed = 10.5f;
        public float aggressionMin = 0.2f;
        public float aggressionMax = 0.7f;
        public float greedMin = 0.2f;
        public float greedMax = 0.9f;
        [Tooltip("How close (units) you may get before an enemy runs home.")]
        public int caution = 5;
        [Tooltip("Enemies go after you first.")]
        public bool huntPlayer;
        [Tooltip("Ads may be shown in this level (rocket ad, ad for a life). Off = no ads at all, the rocket is free.")]
        public bool ads = true;

        [Header("Features in this level (also need the main switch, e.g. enableCrown, to be on)")]
        public bool crown = true;
        public bool sword = true;
        public bool nitro = true;
        public bool ghost = true;
        public bool explosion = true;
        public bool challenge = true;

        /// <summary>The JSON names of these fields (so the back office does not warn about them).</summary>
        public static readonly string[] FieldNames =
        {
            "level", "map", "mapSize", "tip", "winPercent", "botCount", "botSpeed", "aggressionMin", "aggressionMax", "greedMin",
            "greedMax", "caution", "huntPlayer", "ads", "crown", "sword", "nitro", "ghost", "explosion", "challenge"
        };

        /// <summary>Writes this level's numbers and features into the running settings.</summary>
        public void ApplyTo(GameSettings s)
        {
            s.winPercent = Mathf.Clamp(winPercent, 5f, 100f);
            s.botCount = Mathf.Clamp(botCount, 0, 15);
            s.botSpeed = Mathf.Clamp(botSpeed, 2f, 25f);
            s.aggressionMin = Mathf.Clamp01(Mathf.Min(aggressionMin, aggressionMax));
            s.aggressionMax = Mathf.Clamp01(Mathf.Max(aggressionMin, aggressionMax));
            s.greedMin = Mathf.Clamp01(Mathf.Min(greedMin, greedMax));
            s.greedMax = Mathf.Clamp01(Mathf.Max(greedMin, greedMax));
            s.caution = Mathf.Clamp(caution, 1, 15);
            s.botsHuntPlayer = huntPlayer;
            // A feature is on only when its main switch AND this level both say so.
            s.enableCrown &= crown;
            s.enableSword &= sword;
            s.enableNitro &= nitro;
            s.enableGhost &= ghost;
            s.enableExplosion &= explosion;
            s.enableChallenge &= challenge;
        }
    }

    /// <summary>
    /// The level list the game plays: the back office "levels" (75 by default), each pointing at one of the
    /// map outlines in Levels.cs. Without a back office list, the 8 maps are the 8 levels (old behaviour).
    /// </summary>
    public static class LevelPlan
    {
        private static LevelTuning[] rows = new LevelTuning[0];

        /// <summary>Set by GameManager whenever the back office values are refreshed.</summary>
        public static void SetRows(LevelTuning[] list) => rows = list ?? new LevelTuning[0];

        /// <summary>True when the back office gives a level list.</summary>
        public static bool HasRows => rows.Length > 0;

        /// <summary>Number of levels.</summary>
        public static int Count => HasRows ? rows.Length : Levels.Count;

        /// <summary>The numbers of level index (0 = level 1), or null without a back office list.</summary>
        public static LevelTuning Row(int index) => HasRows ? rows[Mathf.Clamp(index, 0, rows.Length - 1)] : null;

        /// <summary>The map of level index (0 = level 1).</summary>
        public static LevelInfo MapFor(int index)
        {
            LevelTuning row = Row(index);
            if (row != null && !string.IsNullOrEmpty(row.map))
                foreach (LevelInfo info in Levels.All)
                    if (string.Equals(info.Name, row.map.Trim(), StringComparison.OrdinalIgnoreCase)) return info;
            return Levels.Get(((index % Levels.Count) + Levels.Count) % Levels.Count);
        }

        /// <summary>Map size (units, longest side) of level index: the back office "Map size", else the map's own size.</summary>
        public static int MapSizeFor(int index)
        {
            LevelTuning row = Row(index);
            return row != null && row.mapSize > 0 ? Mathf.Clamp(row.mapSize, 20, 250) : MapFor(index).Size;
        }

        /// <summary>The tutorial tip of level index, or "" for a normal level.</summary>
        public static string TipFor(int index)
        {
            LevelTuning row = Row(index);
            return row != null && !string.IsNullOrWhiteSpace(row.tip) ? row.tip.Trim() : "";
        }

        /// <summary>Ads may be shown in level index (always true without a back office list).</summary>
        public static bool AdsIn(int index)
        {
            LevelTuning row = Row(index);
            return row == null || row.ads;
        }
    }
}
