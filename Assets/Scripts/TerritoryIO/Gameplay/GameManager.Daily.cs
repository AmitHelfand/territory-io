namespace TerritoryIO.Gameplay
{
    /// <summary>
    /// GameManager part: today's challenges (Gameplay/DailyChallenges.cs). Counts your play time, your kills and
    /// your best land in one life, and pays the coins on the spot when a challenge is done.
    /// </summary>
    public partial class GameManager
    {
        /// <summary>Called every frame while playing (not while paused, in an ad or offline).</summary>
        private void UpdateDaily(float dt)
        {
            if (DailyChallenges.AddPlayTime(dt, run))
                SetNews($"TODAY'S CHALLENGES are open!  {run.dailyKillsGoal} kills or {run.dailyPercentGoal:0}% in one life", 5f);
        }

        /// <summary>Called by Kill() when you killed an enemy.</summary>
        private void DailyOnKill()
        {
            int coins = DailyChallenges.OnKill(run);
            if (coins <= 0) return;
            AddCoins(coins);
            SetNews($"TODAY'S CHALLENGE DONE:  {run.dailyKillsGoal} kills!  +{coins} coins", 5f);
            VibrateOnPrize();
        }

        /// <summary>Called whenever your land grew, with your land (%) in this life.</summary>
        private void DailyOnePercent(float percent)
        {
            int coins = DailyChallenges.OnOneLifePercent(percent, run);
            if (coins <= 0) return;
            AddCoins(coins);
            SetNews($"TODAY'S CHALLENGE DONE:  {run.dailyPercentGoal:0}% in one life!  +{coins} coins", 5f);
            VibrateOnPrize();
        }
    }
}
