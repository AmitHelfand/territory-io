using UnityEngine;

namespace TerritoryIO.V2
{
    /// <summary>
    /// Version 2 bot (PRD DF-5): aggression (0-1), speed multiplier, reaction delay and vision radius from the
    /// difficulty profile. It makes rectangle-shaped trips out of its land (size = botGreed), goes home when
    /// a rival gets close to its trail, and chases open trails it can see (chance = aggression).
    /// </summary>
    public class BotAI
    {
        private enum Mode { Home, Out, Return, Chase }

        private readonly RoundSim sim;
        private readonly SimPlayer p;
        private readonly DifficultyProfile prof;
        private Mode mode = Mode.Home;
        private Vector2 dir = Vector2.up;
        private Vector2 target;
        private bool hasTarget;
        private SimPlayer chased;
        private float think;
        private float legLeft;
        private int leg;
        private float turnSign = 1f;
        private int chaseThinks;

        public BotAI(RoundSim sim, SimPlayer p, DifficultyProfile prof)
        {
            this.sim = sim; this.p = p; this.prof = prof;
        }

        private float R(float a, float b) => a + (float)sim.Rng.NextDouble() * (b - a);

        public void OnSpawn()
        {
            mode = Mode.Home; hasTarget = false; chased = null; think = R(0.2f, 1f);
            dir = p.Heading;
        }

        public void OnCell()
        {
            if (mode == Mode.Out)
            {
                legLeft -= 1f;
                if (legLeft <= 0f) NextLeg();
            }
            if (mode == Mode.Home && p.Outside) StartTrip();
        }

        public Vector2 Think(float dt)
        {
            think -= dt;
            if (think <= 0f)
            {
                think = Mathf.Max(0.05f, prof.reactionDelay) * R(0.6f, 1.4f);
                Decide();
            }
            Vector2 want = hasTarget ? target - p.Pos : dir;
            if (hasTarget && want.sqrMagnitude < 2f)
            {
                hasTarget = false;
                if (mode == Mode.Chase) mode = p.Outside ? Mode.Return : Mode.Home;
            }
            return Avoid(want.sqrMagnitude > 0.01f ? want.normalized : p.Heading);
        }

        private void Decide()
        {
            // 1. danger: a rival close to my open trail -> go home now
            if (p.Outside)
            {
                float near = sim.NearestRivalToTrail(p);
                float fear = Mathf.Max(sim.Units(3f), sim.Units(prof.visionRadius) * 0.35f);
                if (near < fear || p.Trail.Count > sim.Units(prof.botGreed) * 5f) GoHome();
            }

            // 2. chase an open trail I can see
            if (mode != Mode.Chase && (float)sim.Rng.NextDouble() < prof.aggression)
            {
                float vision = sim.Units(prof.visionRadius);
                SimPlayer best = null; Vector2 bestCell = Vector2.zero; float bestD = vision * vision;
                foreach (var o in sim.Players)
                {
                    if (!o.Alive || o == p || sim.SameTeam(o, p) || o.Trail.Count == 0) continue;
                    for (int i = 0; i < o.Trail.Count; i += 3)
                    {
                        var c = new Vector2(o.Trail[i].x + 0.5f, o.Trail[i].y + 0.5f);
                        float d = (c - p.Pos).sqrMagnitude;
                        if (d < bestD) { bestD = d; best = o; bestCell = c; }
                    }
                }
                if (best != null)
                {
                    mode = Mode.Chase; chased = best; target = bestCell; hasTarget = true; chaseThinks = 0;
                    sim.Metrics?.Chase(sim, p, best);
                    return;
                }
            }
            if (mode == Mode.Chase)
            {
                chaseThinks++;
                if (chased == null || !chased.Alive || chased.Trail.Count == 0 || chaseThinks > 6) { chased = null; if (p.Outside) GoHome(); else mode = Mode.Home; }
                else
                {
                    // re-aim at the nearest trail cell of the chased player
                    float bestD = float.MaxValue;
                    for (int i = 0; i < chased.Trail.Count; i += 2)
                    {
                        var c = new Vector2(chased.Trail[i].x + 0.5f, chased.Trail[i].y + 0.5f);
                        float d = (c - p.Pos).sqrMagnitude;
                        if (d < bestD) { bestD = d; target = c; }
                    }
                }
                return;
            }

            if (mode == Mode.Home && !p.Outside) PlanOuting();
            if (mode == Mode.Return && !p.Outside) mode = Mode.Home;
            if (mode == Mode.Return) GoHome();
        }

        private void PlanOuting()
        {
            // head away from the middle of my land, a little random
            Vector2 away = p.Heading;
            if (sim.Grid.GetOwnerBounds(p.LandId, out int x0, out int y0, out int x1, out int y1))
            {
                Vector2 mid = new Vector2((x0 + x1) * 0.5f, (y0 + y1) * 0.5f);
                away = (p.Pos - mid).sqrMagnitude > 1f ? (p.Pos - mid).normalized : Random2();
            }
            float a = R(-70f, 70f);
            dir = (Quaternion.Euler(0, 0, a) * away).normalized;
            hasTarget = false;
            mode = Mode.Home; // becomes Out once the first trail cell is laid
        }

        private void StartTrip()
        {
            mode = Mode.Out;
            leg = 0;
            turnSign = sim.Rng.Next(2) == 0 ? 1f : -1f;
            legLeft = sim.Units(prof.botGreed) * R(0.6f, 1.2f);
        }

        private void NextLeg()
        {
            leg++;
            if (leg >= 2) { GoHome(); return; }
            dir = (Quaternion.Euler(0, 0, 90f * turnSign) * dir).normalized;
            legLeft = sim.Units(prof.botGreed) * R(0.6f, 1.3f);
        }

        private void GoHome()
        {
            mode = Mode.Return;
            if (FindNearestOwn(out Vector2 c)) { target = c; hasTarget = true; }
            else { hasTarget = false; dir = -dir; }
        }

        private bool FindNearestOwn(out Vector2 cell)
        {
            var g = sim.Grid;
            int cx = p.Cell.x, cy = p.Cell.y;
            int maxR = Mathf.RoundToInt(sim.Units(prof.botGreed) * 3f) + 6;
            for (int r = 1; r <= maxR; r++)
            {
                for (int k = -r; k <= r; k++)
                {
                    if (Own(cx + k, cy + r)) { cell = new Vector2(cx + k + 0.5f, cy + r + 0.5f); return true; }
                    if (Own(cx + k, cy - r)) { cell = new Vector2(cx + k + 0.5f, cy - r + 0.5f); return true; }
                    if (Own(cx + r, cy + k)) { cell = new Vector2(cx + r + 0.5f, cy + k + 0.5f); return true; }
                    if (Own(cx - r, cy + k)) { cell = new Vector2(cx - r + 0.5f, cy + k + 0.5f); return true; }
                }
            }
            cell = Vector2.zero;
            return false;
        }

        private bool Own(int x, int y) => sim.Grid.InBounds(x, y) && sim.Grid.GetOwner(x, y) == p.LandId;

        private Vector2 Random2()
        {
            float a = R(0f, Mathf.PI * 2f);
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }

        /// <summary>Looks ahead and turns away from walls, the closing frame, its own trail and obstacles.</summary>
        private Vector2 Avoid(Vector2 want)
        {
            if (Safe(want)) return want;
            float[] tries = { 40f, -40f, 80f, -80f, 120f, -120f, 170f };
            foreach (float a in tries)
            {
                var d = (Vector2)(Quaternion.Euler(0, 0, a * turnSign) * want);
                if (Safe(d)) { if (!hasTarget) dir = d; return d; }
            }
            return -want;
        }

        private bool Safe(Vector2 d)
        {
            float[] dist = { sim.Units(1f), sim.Units(2.2f) };
            foreach (float s in dist)
            {
                Vector2 q = p.Pos + d * s;
                int x = Mathf.FloorToInt(q.x), y = Mathf.FloorToInt(q.y);
                if (!sim.Grid.IsPlayable(x, y) || !sim.Rules.Inside(sim, x, y)) return false;
                if (sim.Rules.UsesTrails && sim.Grid.GetTrail(x, y) == p.Id)
                {
                    int idx = p.Trail.LastIndexOf(new Vector2Int(x, y));
                    if (idx >= 0 && idx < p.Trail.Count - sim.NeckCells - 2) return false;
                }
                foreach (var h in sim.Hazards) if (h.Hits(q, 1f)) return false;
            }
            return true;
        }
    }
}
