using System;
using System.Collections.Generic;
using UnityEngine;

namespace TerritoryIO.V2
{
    /// <summary>A prize lying on the map (sword, ghost, nitro rocket or bomb).</summary>
    public class Prize
    {
        public PrizeDef Def;
        /// <summary>Position in grid cells.</summary>
        public Vector2 Pos;
        public float TimeLeft;
    }

    /// <summary>
    /// Version 1's prizes in the main levels (Amit, 2026-12-27): when they appear, who grabs them, and the ghost
    /// and nitro timers. Only the player can grab them. The scene gives the coins and shows the nitro ad.
    /// </summary>
    public class RoundPrizes
    {
        public readonly List<Prize> OnMap = new List<Prize>();
        /// <summary>The player drove over a prize; it is already off the map. Call Give() when its ad (if any) was watched.</summary>
        public event Action<PrizeDef> OnGrabbed;
        /// <summary>Can this prize be offered now? (A prize with an ad needs the internet.)</summary>
        public Func<PrizeDef, bool> CanOffer = _ => true;
        public event Action<PrizeDef> OnAppeared;

        // the bomb (Amit, 2026-12-28, as in paper.io): the player stands on it while growing waves take all the land around
        public event Action<PrizeDef, Vector2> OnBlastStarted;
        /// <summary>One wave took its land: number (1 = first), radius in cells, gain in percentage points, was it the last.</summary>
        public event Action<int, float, float, bool> OnBlastWave;
        public bool Blasting => blast != null;
        /// <summary>While the bomb works: how many waves have passed, with the part of the next one (0 = just grabbed).</summary>
        public float BlastProgress => blast == null ? 0f : blastTime / blast.effectSeconds * Mathf.Max(1, blast.waves);
        private PrizeDef blast;
        private Vector2 blastAt;
        private float blastTime;
        private int blastWave;
        private const float SafeAfterBlast = 1f;

        private readonly RoundSim sim;
        private readonly PrizeConfig cfg;
        private readonly List<PrizeDef> defs = new List<PrizeDef>();
        private readonly List<float> nextAt = new List<float>();
        private float lastShown = float.MinValue;

        public RoundPrizes(RoundSim sim)
        {
            this.sim = sim;
            cfg = sim.Cfg.prizes;
            if (sim.Setup.Mode != RoundMode.Main || sim.Setup.Simulation) return;
            foreach (var d in cfg.list)
            {
                if (!d.on || sim.Setup.Level < d.fromLevel) continue;
                defs.Add(d);
                nextAt.Add(d.firstSeconds);
            }
        }

        public void Tick(float dt)
        {
            var me = sim.Me;
            if (me == null || !me.Alive) return;
            TickBlast(dt);
            me.GhostLeft = Mathf.Max(0f, me.GhostLeft - dt);
            me.NitroLeft = Mathf.Max(0f, me.NitroLeft - dt);

            for (int i = 0; i < defs.Count; i++)
            {
                var d = defs[i];
                if (sim.Time < nextAt[i] || sim.Time - lastShown < cfg.minGapSeconds || OnMap.Exists(p => p.Def == d)) continue;
                if (!CanOffer(d) || !FindSpot(me, out Vector2 at)) continue;
                OnMap.Add(new Prize { Def = d, Pos = at, TimeLeft = d.staysSeconds });
                lastShown = sim.Time;
                OnAppeared?.Invoke(d);
                nextAt[i] = sim.Time + Mathf.Max(1f, d.everySeconds);
            }

            float reach = sim.Units(cfg.pickupRadius);
            for (int i = OnMap.Count - 1; i >= 0; i--)
            {
                var p = OnMap[i];
                p.TimeLeft -= dt;
                bool grabbed = p.TimeLeft > 0f && (p.Pos - me.Pos).sqrMagnitude <= reach * reach;
                if (p.TimeLeft > 0f && !grabbed) continue;
                OnMap.RemoveAt(i);
                if (grabbed) OnGrabbed?.Invoke(p.Def);
            }
        }

        /// <summary>Starts the prize's effect on the player.</summary>
        public void Give(PrizeDef d)
        {
            var me = sim.Me;
            if (!me.Alive) return;
            if (d.id == PrizeDef.Bomb && blast == null)
            {
                blast = d; blastAt = me.Pos; blastTime = 0f; blastWave = 0;
                me.ProtectedUntil = Mathf.Max(me.ProtectedUntil, sim.Time + d.effectSeconds + SafeAfterBlast);
                OnBlastStarted?.Invoke(d, blastAt);
            }
            if (d.id == PrizeDef.Ghost) me.GhostLeft = d.effectSeconds;
            if (d.id == PrizeDef.Nitro) { me.NitroLeft = d.effectSeconds; me.NitroSpeed = d.speedMultiplier; }
        }

        private void TickBlast(float dt)
        {
            if (blast == null) return;
            blastTime += dt;
            int waves = Mathf.Max(1, blast.waves);
            while (blast != null && blastTime >= blast.effectSeconds * (blastWave + 1) / waves)
            {
                blastWave++;
                bool last = blastWave >= waves;
                float r = sim.Units(blast.radius) * blastWave / waves;
                if (last) blast = null; // the player drives on
                float gain = sim.ClaimCircle(sim.Me, blastAt, r);
                OnBlastWave?.Invoke(blastWave, r, gain, last);
            }
        }

        /// <summary>A free spot near the player, not right on top of them: on empty land first, then anywhere without a trail.</summary>
        private bool FindSpot(SimPlayer me, out Vector2 at)
        {
            var g = sim.Grid;
            int m = 2 * sim.Res; // not against a wall
            float reach = sim.Units(cfg.maxDistance);
            for (int attempt = 0; attempt < 400; attempt++)
            {
                float a = (float)sim.Rng.NextDouble() * Mathf.PI * 2f, r = reach * (0.4f + 0.6f * (float)sim.Rng.NextDouble());
                int x = Mathf.FloorToInt(me.Pos.x + Mathf.Cos(a) * r), y = Mathf.FloorToInt(me.Pos.y + Mathf.Sin(a) * r);
                at = new Vector2(x + 0.5f, y + 0.5f);
                if (!g.IsPlayable(x, y) || g.GetTrail(x, y) != 0 || (attempt < 200 && g.GetOwner(x, y) != 0)) continue;
                if (g.IsPlayable(x - m, y) && g.IsPlayable(x + m, y) && g.IsPlayable(x, y - m) && g.IsPlayable(x, y + m)) return true;
            }
            at = Vector2.zero;
            return false;
        }
    }
}
