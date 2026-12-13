using TerritoryIO.View;
using UnityEngine;

namespace TerritoryIO.Gameplay
{
    /// <summary>
    /// GameManager part: the BONUS LEVEL, a TEAM BATTLE. Own bonusPercent (75%) of a level in one life and a big
    /// "75%" rises up the screen; then you play Antarctica: your team (corn: you + 3 tractors) against the potato
    /// team (4 tractors), bonusSeconds (60) on the clock. Teammates can't kill each other. Every enemy you kill =
    /// bonusKillCoins (5). Your team owns bonusTeamPercent (75%) of the map = bonusWinCoins (30) and the bonus ends.
    /// If you die, the bonus ends. Then the next level starts. All numbers are in the Excel sheet "Main settings".
    /// </summary>
    public partial class GameManager
    {
        /// <summary>The bonus level is being played (Antarctica, team battle).</summary>
        public bool InBonus { get; private set; }
        /// <summary>Seconds left in the bonus level.</summary>
        public float BonusTimeLeft { get; private set; }
        /// <summary>Enemies you killed in the bonus level.</summary>
        public int BonusKills { get; private set; }
        /// <summary>Players per team in the bonus level (you are in the first team).</summary>
        public int TeamSize => Mathf.Clamp(Settings.bonusTeamSize, 1, 8);
        /// <summary>Your team's crop (corn) and the other team's (potato).</summary>
        public int MyTeamCrop => Crops.Corn;
        public int OtherTeamCrop => 2; // potato (Crops.Names)
        /// <summary>Seconds the "75%" sign rises before the bonus level starts.</summary>
        public const float BonusSignSeconds = 2.8f;
        /// <summary>The "75%" sign is on screen (the level was just finished with the bonus).</summary>
        public bool ShowingBonusSign => State == GameState.Victory && BonusEarned && !InBonus;
        /// <summary>0 → 1 while the sign rises.</summary>
        public float BonusSignProgress => Mathf.Clamp01((Time.unscaledTime - endTime) / BonusSignSeconds);

        /// <summary>In the bonus level: a and b are in the same team (teammates can't kill each other).</summary>
        public bool SameTeam(Player a, Player b)
        {
            if (!InBonus || a == null || b == null) return false;
            return (a.Id <= TeamSize) == (b.Id <= TeamSize);
        }

        /// <summary>The crop (field picture and colour) of player id: by team in the bonus level.</summary>
        public int CropOf(int id)
        {
            if (InRoom) return RoomCropOf(id); // GameManager.Rooms.cs
            if (!InBonus) return Crops.ForPlayer(id);
            return id <= TeamSize ? MyTeamCrop : OtherTeamCrop;
        }

        /// <summary>The land (%) of one team in the bonus level.</summary>
        public float TeamPercent(bool mine)
        {
            if (Grid == null) return 0f;
            float sum = 0f;
            foreach (Player p in players)
                if ((p.Id <= TeamSize) == mine) sum += Grid.AreaPercent(p.Id);
            return sum;
        }

        /// <summary>Starts the bonus level (after the 75% sign). The level you just finished is already counted.</summary>
        private void StartBonusLevel()
        {
            InBonus = true;
            BuildWorld(startedFromMenu);
        }

        /// <summary>Bonus level rules on the running settings: two teams, no prizes, no challenges, one life.</summary>
        private void SetUpBonusSettings()
        {
            run.botCount = Mathf.Clamp(2 * TeamSize - 1, 1, 15);
            run.enableCrown = false;
            run.enableSword = false;
            run.enableNitro = false;
            run.enableGhost = false;
            run.enableExplosion = false;
            run.enableChallenge = false;
            run.livesPerLevel = 1;
            run.winPercent = 100f;
            run.coinsPerKill = run.bonusKillCoins;
        }

        /// <summary>Starts the clock (called by StartRound in the bonus level).</summary>
        private void StartBonus()
        {
            BonusTimeLeft = Mathf.Max(5f, run.bonusSeconds);
            BonusKills = 0;
            SetNews($"TEAM BATTLE!  {Crops.Names[MyTeamCrop].ToUpperInvariant()} vs {Crops.Names[OtherTeamCrop].ToUpperInvariant()}:  " +
                    $"+{run.bonusKillCoins} coins a kill,  {run.bonusTeamPercent:0}% for your team = +{run.bonusWinCoins}", 4f);
        }

        /// <summary>Runs the clock and checks your team's land (called every frame in the bonus level).</summary>
        private void UpdateBonus(float dt)
        {
            if (State != GameState.Playing) return;
            if (TeamPercent(true) >= run.bonusTeamPercent)
            {
                AddCoins(run.bonusWinCoins);
                EndBonus($"Your team took {run.bonusTeamPercent:0}%!  +{run.bonusWinCoins} coins.");
                return;
            }
            BonusTimeLeft -= dt;
            if (BonusTimeLeft <= 0f) EndBonus("Time's up!");
        }

        /// <summary>Called by Kill(): counts your kills in the bonus level.</summary>
        private void BonusOnKill(Player victim, Player killer)
        {
            if (InBonus && killer == Human && victim != Human) BonusKills++;
        }

        /// <summary>The bonus level is over (time up, your team won, or you died): the panel shows the coins.</summary>
        private void EndBonus(string reason)
        {
            if (!InBonus || State != GameState.Playing) return;
            BonusTimeLeft = Mathf.Max(0f, BonusTimeLeft);
            State = GameState.Victory;
            EndReason = $"{reason}\nYou killed {BonusKills}  (+{BonusKills * run.bonusKillCoins} coins)   ·   " +
                        $"Your team {TeamPercent(true):0}%  vs  {TeamPercent(false):0}%";
            EndPercent = TeamPercent(true);
            EndRank = 0;
            endTime = Time.unscaledTime;
        }

        /// <summary>Nothing to clean up any more (kept so TearDownWorld stays simple).</summary>
        private void ClearBonusItems() { }
    }
}
