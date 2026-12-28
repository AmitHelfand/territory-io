using UnityEngine;

namespace TerritoryIO.V2
{
    /// <summary>
    /// Version 2 bot (PRD DF-5): aggression (0-1), speed multiplier, reaction delay and vision radius from the
    /// difficulty profile. It makes rectangle-shaped trips out of its land (size = botGreed), goes home when
    /// a rival gets close to its trail, and chases open trails it can see (chance = aggression).
    /// A calm bot (Amit, 2026-12-28) never chases, does not cross trails, and turns away from the player.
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
        /// <summary>The player this bot chased last, and the last moment it was still chasing (metrics, PRD DF-7).</summary>
        public SimPlayer LastChased { get; private set; }
        public float LastChaseTime { get; private set; }

        public BotAI(RoundSim sim, SimPlayer p, DifficultyProfile prof)
        {
            this.sim = sim; this.p = p; this.prof = prof;
        }

        private float R(float a, float b) => a + (float)sim.Rng.NextDouble() * (b - a);

        /// <summary>Main levels: nobody hunts or cuts in the first seconds, so a new game never ends before it starts.</summary>
        private bool Truce => sim.Setup.Mode == RoundMode.Main && sim.Time < prof.calmSeconds;
        private bool Careful => prof.calm || Truce;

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
            if (mode == Mode.Chase && chased != null) { LastChased = chased; LastChaseTime = sim.Time; }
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
            // 0. the frame is about to close over me: move in first (survivor)
            if (sim.Rules.MustMoveIn(sim, p, out Vector2 safe))
            {
                mode = Mode.Return; chased = null;
                target = safe; hasTarget = true;
                return;
            }

            // 1. danger: a rival close to my open trail -> go home now
            if (p.Outside)
            {
                float near = sim.NearestRivalToTrail(p);
                float fear = Mathf.Max(sim.Units(3f), sim.Units(prof.visionRadius) * (prof.calm ? 0.6f : 0.35f));
                if (near < fear || TooClose || p.Trail.Count > sim.Units(prof.botGreed) * 5f) GoHome();
            }

            // 2. chase an open trail I can see
            if (mode != Mode.Chase && sim.Time >= prof.calmSeconds && (float)sim.Rng.NextDouble() < prof.aggression)
            {
                float vision = sim.Units(prof.visionRadius);
                SimPlayer best = null; Vector2 bestCell = Vector2.zero; float bestD = vision * vision;
                foreach (var o in sim.Players)
                {
                    if (!o.Alive || o == p || sim.SameTeam(o, p) || o.Trail.Count == 0 || o.HasGhost) continue;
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
                    LastChased = best; LastChaseTime = sim.Time;
                    sim.Metrics?.Chase(sim, p, best);
                    return;
                }
            }
            if (mode == Mode.Chase)
            {
                chaseThinks++;
                if (chased == null || !chased.Alive || chased.Trail.Count == 0 || chased.HasGhost || chaseThinks > 6) { chased = null; if (p.Outside) GoHome(); else mode = Mode.Home; }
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

        /// <summary>A calm bot with the player nearby.</summary>
        private bool TooClose => prof.calm && sim.Me != null && sim.Me.Alive && (sim.Me.Pos - p.Pos).sqrMagnitude < sim.Units(prof.keepAway) * sim.Units(prof.keepAway);

        private void PlanOuting()
        {
            // head away from the middle of my land, a little random
            Vector2 away = p.Heading;
            if (sim.Grid.GetOwnerBounds(p.LandId, out int x0, out int y0, out int x1, out int y1))
            {
                Vector2 mid = new Vector2((x0 + x1) * 0.5f, (y0 + y1) * 0.5f);
                away = (p.Pos - mid).sqrMagnitude > 1f ? (p.Pos - mid).normalized : Random2();
            }
            if (TooClose) away = (p.Pos - sim.Me.Pos).normalized; // the other way from the player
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

        private bool Own(int x, int y) => sim.Grid.InBounds(x, y) && sim.Grid.GetOwner(x, y) == p.LandId && sim.Rules.StaysInside(sim, x, y);

        private Vector2 Random2()
        {
            float a = R(0f, Mathf.PI * 2f);
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }

        /// <summary>Looks ahead and turns away from walls, the closing frame, its own trail and obstacles.</summary>
        private Vector2 Avoid(Vector2 want)
        {
            if (prof.careful || Truce) return AvoidCarefully(want);
            if (Safe(want)) return want;
            float[] tries = { 40f, -40f, 80f, -80f, 120f, -120f, 170f };
            foreach (float a in tries)
            {
                var d = (Vector2)(Quaternion.Euler(0, 0, a * turnSign) * want);
                if (Safe(d)) { if (!hasTarget) dir = d; return d; }
            }
            return -want;
        }

        /// <summary>
        /// For events without respawn, where a bot that runs into its own trail decides the game: checks every cell
        /// on the way. When the wanted way is blocked it takes the free direction it can turn to fastest.
        /// </summary>
        private Vector2 AvoidCarefully(Vector2 want)
        {
            if (FreeWay(want) >= 1f) return want;
            float best = float.MinValue;
            Vector2 bestDir = want;
            for (int i = 0; i < 12; i++)
            {
                var d = (Vector2)(Quaternion.Euler(0, 0, i * 30f) * p.Heading);
                float score = FreeWay(d) * 3f + Vector2.Dot(d, p.Heading) + 0.3f * Vector2.Dot(d, want);
                if (score > best) { best = score; bestDir = d; }
            }
            if (!hasTarget) dir = bestDir;
            return bestDir;
        }

        /// <summary>How much of the next 3 units is free in this direction (0-1).</summary>
        private float FreeWay(Vector2 d)
        {
            float need = sim.Units(Careful ? 6f : 3f); // a calm bot sees a trail early enough to turn away
            for (float s = 1f; s <= need; s += 1f) if (!SafeAt(d, s)) return (s - 1f) / need;
            return 1f;
        }

        private bool Safe(Vector2 d) => SafeAt(d, sim.Units(1f)) && SafeAt(d, sim.Units(2.2f));

        private bool SafeAt(Vector2 d, float s)
        {
            Vector2 q = p.Pos + d * s;
            int x = Mathf.FloorToInt(q.x), y = Mathf.FloorToInt(q.y);
            if (!sim.Grid.IsPlayable(x, y) || !sim.Rules.Inside(sim, x, y)) return false;
            if (!sim.Rules.StaysInside(sim, x, y) && sim.Rules.StaysInside(sim, p.Cell.x, p.Cell.y)) return false;
            if (sim.Rules.UsesTrails && sim.Grid.GetTrail(x, y) == p.Id)
            {
                int idx = p.Trail.LastIndexOf(new Vector2Int(x, y));
                if (idx >= 0 && idx < p.Trail.Count - sim.NeckCells - 2) return false;
            }
            if (Careful && sim.Rules.UsesTrails)
            {
                int t = sim.Grid.GetTrail(x, y);
                if (t != 0 && t != p.Id) return false; // cutting somebody is a risk
                float room = sim.Units(2.5f);
                foreach (var o in sim.Players) // and so is a head-on
                    if (o != p && o.Alive && (o.Pos - q).sqrMagnitude < room * room) return false;
            }
            foreach (var h in sim.Hazards) if (h.Hits(q, 1f)) return false;
            return true;
        }
    }
}
