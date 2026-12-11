using UnityEngine;

namespace TerritoryIO.Gameplay
{
    /// <summary>
    /// GameManager part 4: vibration. A short buzz when you kill, a long one when you are killed, and a
    /// warning that ticks faster and stronger as an enemy gets close (like a parking sensor). All numbers are
    /// in the back office (Excel sheet "Vibration"); the player can switch it off in Settings > Vibration.
    /// </summary>
    public partial class GameManager
    {
        private float nextTickTime;

        /// <summary>Called from Kill().</summary>
        private void VibrateOnKill(Player victim, Player killer)
        {
            if (!run.enableVibration || Human == null) return;
            if (victim == Human)
                Haptics.Vibrate(run.vibrateDeathMs, run.vibrateDeathStrength, true);
            else if (killer == Human)
                Haptics.Vibrate(run.vibrateKillMs, run.vibrateKillStrength, true);
        }

        /// <summary>A short buzz for good news (crown taken, your crop in the bonus level, a challenge done).</summary>
        private void VibrateOnPrize()
        {
            if (!run.enableVibration || Human == null) return;
            Haptics.Vibrate(run.vibrateKillMs, run.vibrateKillStrength, true);
        }

        /// <summary>Called every frame while playing.</summary>
        private void UpdateProximityVibration()
        {
            if (!run.enableVibration || !Haptics.Enabled || Human == null || !Human.Alive) return;
            float start = Mathf.Max(0.1f, run.proximityStartSeconds);
            float t = SecondsToDanger(start);
            if (t >= start) return;

            float k = 1f - Mathf.Clamp01(t / start); // 0 = just started, 1 = about to meet
            if (RoundTime < nextTickTime) return;
            nextTickTime = RoundTime + Mathf.Lerp(run.proximitySlowTick, run.proximityFastTick, k);
            Haptics.Vibrate(run.proximityTickMs, Mathf.Lerp(run.proximityMinStrength, run.proximityMaxStrength, k));
        }

        /// <summary>
        /// Seconds until the nearest danger: an enemy head meeting yours while you head at each other, or
        /// (proximityTrailWarning) an enemy head reaching your trail. Returns "limit" when nothing is that close.
        /// </summary>
        private float SecondsToDanger(float limit)
        {
            float best = limit;
            float cosLimit = Mathf.Cos(Mathf.Clamp(run.proximityHeadingAngle, 1f, 180f) * Mathf.Deg2Rad);
            Vector2 myVel = Human.Heading * Human.Speed;
            bool myTrail = run.proximityTrailWarning && Human.Trail.Count > 0 && !Human.HasGhost;

            foreach (Player q in players)
            {
                if (q == Human || !q.Alive) continue;

                // Head to head: both heading at each other, and the gap shrinking.
                Vector2 gap = q.Position - Human.Position;
                float dist = gap.magnitude;
                if (dist > 0.01f)
                {
                    Vector2 dir = gap / dist;
                    if (Vector2.Dot(Human.Heading, dir) >= cosLimit && Vector2.Dot(q.Heading, -dir) >= cosLimit)
                    {
                        float closing = Vector2.Dot(myVel - q.Heading * q.Speed, dir); // cells per second
                        if (closing > 0.01f) best = Mathf.Min(best, dist / closing);
                    }
                }

                // Enemy heading into your trail: look ahead along its path.
                if (myTrail && q.Speed > 0.01f)
                {
                    float reach = q.Speed * best; // no need to look further than the current best
                    for (float d = 0.5f; d <= reach; d += 0.5f)
                    {
                        Vector2 p = q.Position + q.Heading * d;
                        int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y);
                        if (!Grid.InBounds(x, y)) break;
                        if (Grid.GetTrail(x, y) == Human.Id)
                        {
                            best = Mathf.Min(best, d / q.Speed);
                            break;
                        }
                    }
                }
            }
            return best;
        }
    }
}
