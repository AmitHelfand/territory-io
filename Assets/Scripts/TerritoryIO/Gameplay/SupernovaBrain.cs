using TerritoryIO.Core;
using UnityEngine;

namespace TerritoryIO.Gameplay
{
    /// <summary>
    /// AI for the Supernova Challenge (no land, short trails). Thinks about twice per unit:
    ///   1. Hunt : an enemy trail close enough (aggression = reach) -> drive into it (that kills its owner).
    ///   2. Crops: otherwise go for the nearest crop of its own kind.
    ///   3. Wander: otherwise keep going, with a gentle random turn now and then.
    ///   Always: look ahead and turn away from the edge of the map.
    /// </summary>
    public class SupernovaBrain : IPlayerBrain
    {
        private readonly System.Random rng;
        private readonly float aggression;
        private Vector2 targetHeading;
        private int thinkCounter;

        public SupernovaBrain(int seed, float aggression)
        {
            rng = new System.Random(seed);
            this.aggression = Mathf.Clamp01(aggression);
        }

        public void OnSpawn(Player self)
        {
            targetHeading = self.Heading;
            thinkCounter = int.MaxValue - 1;
        }

        public Vector2 DesiredHeading(Player self, GameManager game) => targetHeading;

        public void OnCellEntered(Player self, GameManager game)
        {
            int res = game.Res;
            if (++thinkCounter < Mathf.Max(1, res / 2)) return;
            thinkCounter = 0;

            Vector2 desired = self.Heading;
            if (TryHunt(self, game, (5f + 12f * aggression) * res, out Vector2 trail))
                desired = trail - self.Position;
            else if (game.NearestRoomCrop(self, 80f * res, out Vector2 crop))
                desired = crop - self.Position;
            else if (rng.NextDouble() < 0.08)
                desired = Rotate(self.Heading, (float)(rng.NextDouble() * 120.0 - 60.0));

            targetHeading = AwayFromWalls(self, game.Grid, desired, res);
        }

        /// <summary>The nearest cell of an enemy's trail within range.</summary>
        private static bool TryHunt(Player self, GameManager game, float range, out Vector2 target)
        {
            target = default;
            float best = range * range;
            bool found = false;
            foreach (Player q in game.Players)
            {
                if (q == self || !q.Alive || q.HasGhost) continue;
                // Every 3rd cell is plenty to aim at.
                for (int i = 0; i < q.Trail.Count; i += 3)
                {
                    Vector2 c = Player.CellCenter(q.Trail[i]);
                    float d = (c - self.Position).sqrMagnitude;
                    if (d >= best) continue;
                    best = d;
                    target = c;
                    found = true;
                }
            }
            return found;
        }

        /// <summary>The direction closest to `desired` whose next few units are all on the map.</summary>
        private static Vector2 AwayFromWalls(Player self, GridMap grid, Vector2 desired, int res)
        {
            if (desired.sqrMagnitude < 0.0001f) desired = self.Heading;
            desired.Normalize();
            float[] tries = { 0f, 25f, -25f, 50f, -50f, 80f, -80f, 120f, -120f, 180f };
            float look = 4f * res;
            foreach (float a in tries)
            {
                Vector2 dir = Rotate(desired, a);
                bool clear = true;
                for (float t = 1f; t <= look && clear; t += 1f)
                {
                    Vector2 p = self.Position + dir * t;
                    if (!grid.IsPlayable(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y))) clear = false;
                }
                if (clear) return dir;
            }
            return -self.Heading;
        }

        private static Vector2 Rotate(Vector2 v, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }
    }
}
