using System.Collections.Generic;
using TerritoryIO.View;
using UnityEngine;

namespace TerritoryIO.Gameplay
{
    /// <summary>
    /// "Enemy against the clock": press CHALLENGE, the game names an enemy and you have challengeTime seconds
    /// (12) to kill it. In time = challengeCoins (30) and the next enemy is named, with a fresh timer.
    /// Time runs out, or you lose a life = the challenge is over.
    /// The named enemy is never the one closest to you (at least one enemy is nearer),
    /// but is picked within challengeMaxDistance when possible, so it can be reached in time.
    /// </summary>
    public partial class GameManager
    {
        /// <summary>The enemy you must kill now, or null when no challenge is running.</summary>
        public Player ChallengeTarget { get; private set; }
        public bool ChallengeActive => ChallengeTarget != null;
        /// <summary>Seconds left to kill ChallengeTarget.</summary>
        public float ChallengeTimeLeft { get; private set; }
        /// <summary>Enemies killed in time in the current (or last) challenge.</summary>
        public int ChallengeKills { get; private set; }
        /// <summary>How the last challenge ended (shown for a few seconds), and when (RoundTime).</summary>
        public string ChallengeResult { get; private set; }
        public float ChallengeResultTime { get; private set; }

        /// <summary>The CHALLENGE button is shown (and works) only when this is true.</summary>
        public bool CanStartChallenge => InGame && run != null && run.enableChallenge && State == GameState.Playing &&
                                         !Paused && !InAd && Human != null && Human.Alive && !ChallengeActive;

        private TargetMarker challengeMarker;
        private readonly List<Player> challengeCandidates = new List<Player>();

        /// <summary>Called by the CHALLENGE button.</summary>
        public void StartChallenge()
        {
            if (!CanStartChallenge) return;
            ChallengeKills = 0;
            ChallengeResult = null;
            if (!NextChallengeTarget())
                SetNews("No enemy to chase right now, try again in a moment");
        }

        /// <summary>Names a new enemy with a fresh timer. Returns false if there is no enemy alive.</summary>
        private bool NextChallengeTarget()
        {
            Player target = PickChallengeTarget();
            ChallengeTarget = target;
            if (target == null)
            {
                RemoveChallengeMarker();
                return false;
            }
            ChallengeTimeLeft = Mathf.Max(1f, run.challengeTime);
            if (challengeMarker == null) challengeMarker = new GameObject("ChallengeMarker").AddComponent<TargetMarker>();
            challengeMarker.Target = target;
            SetNews($"Kill {target.DisplayName} in {Mathf.CeilToInt(ChallengeTimeLeft)} seconds!");
            return true;
        }

        /// <summary>
        /// Not the nearest enemy (at least one enemy between you), not too far either:
        /// the 2nd or 3rd nearest among those within challengeMaxDistance. Only one enemy alive = that one.
        /// </summary>
        private Player PickChallengeTarget()
        {
            challengeCandidates.Clear();
            foreach (Player q in players)
                if (q != Human && q.Alive) challengeCandidates.Add(q);
            if (challengeCandidates.Count == 0) return null;

            Vector2 me = Human.Position;
            challengeCandidates.Sort((a, b) => (a.Position - me).sqrMagnitude.CompareTo((b.Position - me).sqrMagnitude));
            if (challengeCandidates.Count == 1) return challengeCandidates[0];

            float far = run.challengeMaxDistance * Res;
            int inReach = 0; // how many of the candidates after the nearest are close enough
            for (int i = 1; i < challengeCandidates.Count; i++)
                if ((challengeCandidates[i].Position - me).sqrMagnitude <= far * far) inReach++;
            if (inReach == 0) return challengeCandidates[1]; // all far away: the nearest allowed one
            return challengeCandidates[1 + rng.Next(Mathf.Min(2, inReach))];
        }

        /// <summary>Runs the clock (called every frame while playing).</summary>
        private void UpdateChallenge(float dt)
        {
            if (!ChallengeActive) return;
            if (!run.enableChallenge)
            {
                EndChallenge(null);
                return;
            }
            if (!ChallengeTarget.Alive)
            {
                // Someone else got it first (or it hit a wall): no coins, but a new enemy and a fresh timer.
                string gone = ChallengeTarget.DisplayName;
                if (NextChallengeTarget()) SetNews($"{gone} is gone!  New target: {ChallengeTarget.DisplayName}");
                else EndChallenge("No enemies left to chase");
                return;
            }
            ChallengeTimeLeft -= dt;
            if (ChallengeTimeLeft <= 0f) EndChallenge($"Time's up!  {ChallengeTarget.DisplayName} got away");
        }

        /// <summary>Called by Kill() after victim died.</summary>
        private void ChallengeOnKill(Player victim, Player killer)
        {
            if (!ChallengeActive) return;
            if (victim == Human)
            {
                EndChallenge("You died");
                return;
            }
            if (victim != ChallengeTarget || killer != Human) return; // someone else's kill: UpdateChallenge moves on

            ChallengeKills++;
            AddCoins(run.challengeCoins);
            if (NextChallengeTarget())
                SetNews($"Got {victim.DisplayName}!  +{run.challengeCoins} coins.  Next: {ChallengeTarget.DisplayName}");
            else
                EndChallenge("You got them all!");
        }

        /// <param name="why">Shown with the result; null = end quietly (round over, challenge switched off).</param>
        private void EndChallenge(string why)
        {
            if (!ChallengeActive) return;
            ChallengeTarget = null;
            RemoveChallengeMarker();
            if (why == null) return;
            int coins = ChallengeKills * run.challengeCoins;
            ChallengeResult = ChallengeKills > 0
                ? $"{why}  Challenge over: {ChallengeKills} killed, +{coins} coins"
                : $"{why}  Challenge over";
            ChallengeResultTime = RoundTime;
        }

        /// <summary>New round, menu or level end: no challenge, nothing left on screen.</summary>
        private void ResetChallenge()
        {
            ChallengeTarget = null;
            ChallengeKills = 0;
            ChallengeResult = null;
            RemoveChallengeMarker();
        }

        private void RemoveChallengeMarker()
        {
            if (challengeMarker != null) Destroy(challengeMarker.gameObject);
            challengeMarker = null;
        }
    }
}
