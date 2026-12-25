using System;
using System.Collections.Generic;
using UnityEngine;

namespace TerritoryIO.V2
{
    public enum RoundMode { Main, Bonus, Survivor, TeamBattle, Race, Maze, Tournament }

    /// <summary>What the Round scene should play. Set by the lobby before it loads the Round scene.</summary>
    public class RoundSetup
    {
        public static RoundSetup Next = new RoundSetup();

        public RoundMode Mode = RoundMode.Main;
        public int Level = 1;
        public int Try = 1;
        /// <summary>Main mode: how much of the level (%) earlier tries already added up.</summary>
        public float LevelProgress;
        /// <summary>Started with "Play again" (the replay rate, PRD FB-6).</summary>
        public bool Replay;
        public DifficultyProfile Profile;
        public LiveEventDef Event;
        public string EventKey = "";
        public int Seed;
        /// <summary>Bot-only simulation game (PRD: tagged, never mixed with player data).</summary>
        public bool Simulation;
        public bool MissionsCount = true;
        public bool GivesProduce = true;
        public bool AllowRevive = true;
    }

    /// <summary>How one game ended and what it gave (shown on the results screen, saved in the metrics).</summary>
    public class GameResult
    {
        public string GameId = Guid.NewGuid().ToString("N").Substring(0, 12);
        public RoundMode Mode;
        public int Level;
        public int Try;
        public bool Won;
        public bool Reached100;
        public float FinalShare;
        public float BestShare;
        /// <summary>timer, death, revive_death, 100, win, lose, quit, fell, exit, frame.</summary>
        public string EndedBy = "";
        public float Duration;
        public int Kills;
        public int Rank;
        /// <summary>All the player's kills in this tournament, with this game.</summary>
        public int TournamentKills;
        public float Distance;
        public bool Revived;
        public bool Abandoned;
        public string EventKey = "";
        public List<CropAmount> Produce = new List<CropAmount>();
        /// <summary>Filled when the produce moves to Trading: percent kept (PRD EL-4) and units that did not fit in the storage (IV-2).</summary>
        public float ProduceKeptPercent = 100f;
        public int ProduceNoRoom;

        // filled by ProgressService when the result is applied
        public int Coins;
        public List<Reward> Rewards = new List<Reward>();
        public bool LevelPassed;
        public bool BonusEarned;
        public float LevelProgressBefore, LevelProgressAfter;
        public string Headline = "";
    }
}
