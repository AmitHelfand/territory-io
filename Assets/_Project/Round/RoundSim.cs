using System;
using System.Collections.Generic;
using TerritoryIO.Core;
using UnityEngine;

namespace TerritoryIO.V2
{
    /// <summary>A player or bot in a version 2 round. Positions are in grid cells.</summary>
    public class SimPlayer
    {
        public int Id;
        /// <summary>The owner id of its land on the grid (its own id, or its team's id in team battle).</summary>
        public int LandId;
        public int Team;
        public string Name;
        public Color32 Color;
        public string Crop;
        public bool IsHuman;
        /// <summary>The player the round is about (the human, or bot 1 in a bot-only simulation).</summary>
        public bool IsSubject;
        public bool Alive;
        public Vector2 Pos;
        public Vector2 Heading = Vector2.up;
        public Vector2Int Cell;
        public float Speed;
        public float TurnRate;
        public readonly List<Vector2Int> Trail = new List<Vector2Int>();
        public int Kills;
        public int KillsThisLoop;
        public float RespawnAt = -1f;
        public float ProtectedUntil;
        public float BestShare;
        public BotAI Bot;
        public Vector2 Desired;
        public int Deaths;
        /// <summary>Seconds of ghost left: nobody can cut the trail and heads pass through (version 1's ghost prize).</summary>
        public float GhostLeft;
        /// <summary>Seconds of nitro left: very fast, and the first rival touched loses everything (version 1's rocket).</summary>
        public float NitroLeft;
        public float NitroSpeed = 1f;
        public bool HasGhost => GhostLeft > 0f;
        public bool HasNitro => NitroLeft > 0f;
        public bool Outside => Trail.Count > 0;
    }

    /// <summary>
    /// The core loop of version 2 (PRD architecture, "Round"), with no Unity scene code so it can also run
    /// bot-only simulations (PRD Debug tools). Start on your land, leave it and draw a trail, close the loop
    /// to capture; a rival hitting your open trail kills you (the killer takes your land and trail); revive
    /// once with an ad; play until you die without a revive, the timer ends, or you own 100%.
    /// The mode's rules (main level, bonus, survivor, team battle, race, maze, tournament) plug in via IRoundRules.
    /// Uses version 1's Unity-free GridMap and CaptureSolver.
    /// </summary>
    public class RoundSim
    {
        public enum Phase { Playing, WaitingRevive, Spectating, Ended }

        public readonly RoundSetup Setup;
        public readonly V2Config Cfg;
        public readonly IRoundRules Rules;
        public readonly System.Random Rng;
        public GridMap Grid { get; private set; }
        public readonly List<SimPlayer> Players = new List<SimPlayer>();
        public SimPlayer Me { get; private set; }
        public Phase State { get; private set; } = Phase.Playing;
        public float Time { get; private set; }
        public int Res { get; private set; }
        public int NeckCells { get; private set; }
        public int RevivesLeft { get; private set; }
        public bool Revived { get; private set; }
        public GameResult Result { get; private set; }
        public MetricsRecorder Metrics;
        public SimPlayer Leader { get; private set; }
        /// <summary>Direction the human wants to go (from the touch joystick or keys); zero = straight on.</summary>
        public Vector2 HumanInput;
        public readonly List<Hazard> Hazards = new List<Hazard>();
        /// <summary>Sword, ghost and nitro on the map (main levels).</summary>
        public readonly RoundPrizes Prizes;
        /// <summary>Race: the bottom edge of the screen in cells (fall below it and you die).</summary>
        public float ScrollY;
        public float ViewHalfHeight = 40f;
        public bool Paused;

        // produce balances of the subject (PRD CB-1..6)
        public readonly Dictionary<string, float> Produce = new Dictionary<string, float>();
        /// <summary>Round time each crop last grew (the HUD can show the most recent first, PRD HB-4).</summary>
        public readonly Dictionary<string, float> ProduceAt = new Dictionary<string, float>();
        private readonly HashSet<string> shownCrops = new HashSet<string>();
        public event Action<string> OnNewCrop;
        public event Action<string, int> OnProduceChanged;

        // feedback hooks for the scene
        public event Action<SimPlayer, float> OnCaptured;            // player, gain in percentage points
        public event Action<SimPlayer, SimPlayer, float> OnKill;     // killer, victim, gain in percentage points
        public event Action<SimPlayer, string> OnDeath;              // player, cause
        public event Action<SimPlayer> OnLeadChanged;
        public event Action<SimPlayer> OnSpawned;
        public event Action OnReviveOffered;
        public event Action<GameResult> OnEnded;
        public event Action OnFullRedraw;

        private readonly CaptureSolver solver = new CaptureSolver();
        private int[] areaBefore;
        private Moment beforeDeath;
        private float nextLeaderCheck;
        private const float SubStep = 0.45f;

        public RoundSim(RoundSetup setup, V2Config cfg)
        {
            Setup = setup;
            Cfg = cfg;
            Rng = new System.Random(setup.Seed);
            Res = Mathf.Clamp(cfg.balance.cellsPerUnit, 1, 8);
            NeckCells = Mathf.Max(3, Res * 2);
            RevivesLeft = setup.AllowRevive ? Mathf.Max(0, setup.Profile != null ? setup.Profile.revivesPerGame : cfg.balance.revivesPerGame) : 0;
            Rules = RoundRules.For(setup.Mode);
            Rules.Setup(this);
            areaBefore = new int[Grid.MaxPlayers + 1];
            Prizes = new RoundPrizes(this);
            UpdateLeader(); // everyone starts with the same land: nobody wears the crown until someone is ahead
        }

        // ------------------------------------------------------------------ building (used by the rules)
        public void MakeGrid(int w, int h, int maxIds, bool[] mask) => Grid = new GridMap(w, h, maxIds, mask);

        public SimPlayer AddPlayer(string name, Color32 color, string crop, bool human, int team = 0)
        {
            var p = new SimPlayer
            {
                Id = Players.Count + 1, Name = name, Color = color, Crop = crop, IsHuman = human && !Setup.Simulation, Team = team,
                TurnRate = Cfg.balance.turnRate,
            };
            p.LandId = p.Id;
            p.Speed = Cfg.balance.humanSpeed * Res * (human ? (Setup.Event?.playerSpeedMultiplier ?? 1f) : (Setup.Profile?.speedMultiplier ?? 0.9f));
            if (!p.IsHuman) p.Bot = new BotAI(this, p, human ? BotSimulation.Player : Setup.Profile ?? new DifficultyProfile());
            if (human) { p.IsSubject = true; Me = p; }
            Players.Add(p);
            return p;
        }

        public float Units(float u) => u * Res;

        /// <summary>Finds a free spot (playable, nobody's land, far enough from other heads) and gives the player a round start land.</summary>
        public bool Spawn(SimPlayer p, Vector2? at = null, bool giveLand = true, float minDist = -1f)
        {
            float landR = Units(Cfg.balance.startLandRadius);
            if (minDist < 0) minDist = Units(Setup.Profile?.minSpawnDistance ?? 10f);
            Vector2 pos;
            if (at.HasValue) pos = at.Value;
            else
            {
                // the minimum distance from the config (PRD DF-11); only a crowded map makes it shorter, step by step
                bool found = FindSpot(landR + 2f, minDist, out pos);
                for (float k = 0.8f; !found && k > 0.3f; k -= 0.2f) found = FindSpot(landR + 1f, minDist * k, out pos);
                // a full map must not keep the enemies away: they may come back in the middle of another enemy's land
                if (!found && Setup.Mode == RoundMode.Main && !p.IsSubject) found = FindSpot(landR + 1f, minDist, out pos, true);
                if (!found) return false;
            }

            p.Alive = true;
            p.Pos = pos;
            p.Cell = new Vector2Int(Mathf.FloorToInt(pos.x), Mathf.FloorToInt(pos.y));
            double a = Rng.NextDouble() * Math.PI * 2;
            p.Heading = new Vector2((float)Math.Cos(a), (float)Math.Sin(a));
            p.Trail.Clear();
            p.KillsThisLoop = 0;
            p.RespawnAt = -1f;
            p.ProtectedUntil = Time + (p.IsSubject ? (Setup.Profile?.protectedSeconds ?? 0f) : 0f);
            if (giveLand && Rules.UsesTrails)
            {
                int r = Mathf.CeilToInt(landR);
                for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    int x = p.Cell.x + dx, y = p.Cell.y + dy;
                    if (dx * dx + dy * dy > landR * landR || !Grid.IsPlayable(x, y) || !Rules.Inside(this, x, y)) continue;
                    if (!p.IsSubject && Me != null && Grid.GetOwner(x, y) == Me.LandId) continue; // never the player's land
                    Grid.SetOwner(x, y, p.LandId);
                    if (Grid.GetTrail(x, y) != 0) Grid.SetTrail(x, y, 0);
                }
            }
            p.Bot?.OnSpawn();
            OnSpawned?.Invoke(p);
            return true;
        }

        /// <summary>With onEnemyLand the spot may belong to a bot, never to the player.</summary>
        private bool FindSpot(float clearR, float minDist, out Vector2 pos, bool onEnemyLand = false)
        {
            int r = Mathf.CeilToInt(clearR);
            for (int attempt = 0; attempt < 300; attempt++)
            {
                int x = Rng.Next(r + 1, Grid.Width - r - 1), y = Rng.Next(r + 1, Grid.Height - r - 1);
                if (!Rules.Inside(this, x, y)) continue;
                bool ok = true;
                foreach (var o in Players)
                    if (o.Alive && (o.Pos - new Vector2(x, y)).sqrMagnitude < minDist * minDist) { ok = false; break; }
                for (int dy = -r; ok && dy <= r; dy += 2)
                for (int dx = -r; ok && dx <= r; dx += 2)
                {
                    int cx = x + dx, cy = y + dy;
                    int owner = Grid.InBounds(cx, cy) ? Grid.GetOwner(cx, cy) : 0;
                    if (!Grid.IsPlayable(cx, cy) || (onEnemyLand ? owner == Me.LandId : owner != 0) || Grid.GetTrail(cx, cy) != 0 || !Rules.Inside(this, cx, cy)) ok = false;
                }
                if (!ok) continue;
                pos = new Vector2(x + 0.5f, y + 0.5f);
                return true;
            }
            pos = Vector2.zero;
            return false;
        }

        // ------------------------------------------------------------------ queries
        public SimPlayer ById(int id) => id >= 1 && id <= Players.Count ? Players[id - 1] : null;
        public float Share(SimPlayer p) => Grid.AreaPercent(p.LandId);
        public bool SameTeam(SimPlayer a, SimPlayer b) => a == b || (a.Team != 0 && a.Team == b.Team);
        public int AliveCount { get { int n = 0; foreach (var p in Players) if (p.Alive) n++; return n; } }
        public int FreeCells
        {
            get
            {
                int owned = 0;
                for (int id = 1; id <= Grid.MaxPlayers; id++) owned += Grid.Area(id);
                return Mathf.Max(0, Rules.InsideCount(this) - owned);
            }
        }

        private int crownLand;    // the land (player or team) that held the crown last
        private bool tieLogged;

        /// <summary>
        /// Who has the most land (PRD EX-7, checked every second). In a tie the one who was ahead first keeps the
        /// crown (PRD 11); when nobody was, there is no leader. In team battle the crown belongs to the team.
        /// </summary>
        private void UpdateLeader()
        {
            SimPlayer best = null; int bestA = 0; bool tie = false;
            foreach (var p in Players)
            {
                if (!p.Alive) continue;
                int a = Grid.Area(p.LandId);
                if (a > bestA) { bestA = a; best = p; tie = false; }
                else if (best != null && a == bestA && p.LandId != best.LandId)
                {
                    tie = true;
                    if (p.LandId == crownLand) best = p;
                }
            }
            if (tie && !tieLogged && Time > 0f) Metrics?.LeadTie(this);
            tieLogged = tie;
            if (tie && best.LandId != crownLand) best = null;
            if (best == Leader) return;
            bool sameLand = best != null && best.LandId == crownLand;
            Leader = best;
            if (best == null || sameLand) { Metrics?.LeaderNow(this); return; }
            bool first = crownLand == 0;
            crownLand = best.LandId;
            Metrics?.LeadChanged(this, best, first);
            OnLeadChanged?.Invoke(best);
        }

        /// <summary>Distance (cells) from any rival head to the player's open trail (or head when no trail).</summary>
        public float NearestRivalToTrail(SimPlayer p)
        {
            float best = float.MaxValue;
            foreach (var o in Players)
            {
                if (!o.Alive || SameTeam(o, p)) continue;
                float d = (o.Pos - p.Pos).sqrMagnitude;
                for (int i = 0; i < p.Trail.Count; i += 2)
                {
                    var c = p.Trail[i];
                    float dd = (o.Pos - new Vector2(c.x + 0.5f, c.y + 0.5f)).sqrMagnitude;
                    if (dd < d) d = dd;
                }
                if (d < best) best = d;
            }
            return best == float.MaxValue ? 9999f : Mathf.Sqrt(best);
        }

        public float NearestRivalHead(SimPlayer p)
        {
            float best = 9999f;
            foreach (var o in Players)
                if (o.Alive && !SameTeam(o, p)) best = Mathf.Min(best, (o.Pos - p.Pos).magnitude);
            return best;
        }

        // ------------------------------------------------------------------ the loop
        public void Step(float dt)
        {
            if (State == Phase.Ended || State == Phase.WaitingRevive || Paused) return;
            Time += dt;
            Rules.Tick(this, dt);

            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                if (!p.Alive)
                {
                    if (p.RespawnAt >= 0 && Time >= p.RespawnAt && !p.IsSubject && !Spawn(p)) p.RespawnAt = Time + 1f;
                    continue;
                }
                if (p == Me && Prizes.Blasting) continue; // dancing on the bomb
                Vector2 want = p.IsHuman ? HumanInput : p.Bot.Think(dt);
                Steer(p, want, dt);
                Move(p, dt);
                if (State == Phase.Ended || State == Phase.WaitingRevive) return;
            }

            Prizes.Tick(dt);

            // moving obstacles (race, maze)
            for (int h = 0; h < Hazards.Count; h++)
                foreach (var p in Players)
                    if (p.Alive && Hazards[h].Hits(p.Pos, 0.5f)) Die(p, "obstacle", null);
            if (State == Phase.WaitingRevive) return;

            if (Time >= nextLeaderCheck)
            {
                nextLeaderCheck = Time + 1f;
                UpdateLeader();
            }
            if (Me != null && Me.Alive) Me.BestShare = Mathf.Max(Me.BestShare, Share(Me));
            Metrics?.Tick(this, dt);

            if (State == Phase.Playing || State == Phase.Spectating)
                if (Rules.CheckEnd(this, out bool won, out string by)) End(won, by);
        }

        private static void Steer(SimPlayer p, Vector2 want, float dt)
        {
            if (want.sqrMagnitude < 1e-6f) return;
            want.Normalize();
            float ang = Vector2.SignedAngle(p.Heading, want);
            float max = p.TurnRate * dt;
            ang = Mathf.Clamp(ang, -max, max);
            p.Heading = (Quaternion.Euler(0, 0, ang) * p.Heading).normalized;
        }

        private void Move(SimPlayer p, float dt)
        {
            float dist = p.Speed * (p.HasNitro ? p.NitroSpeed : 1f) * dt;
            while (dist > 0f && p.Alive && State != Phase.Ended && State != Phase.WaitingRevive)
            {
                float s = Mathf.Min(SubStep, dist);
                dist -= s;
                Vector2 next = p.Pos + p.Heading * s;
                var cell = new Vector2Int(Mathf.FloorToInt(next.x), Mathf.FloorToInt(next.y));
                if (!Grid.IsPlayable(cell.x, cell.y))
                {
                    if (Rules.BordersKill(this)) { Die(p, "border", null); return; }
                    // slide along the wall (version 1 rule: walls don't kill in the main mode)
                    var tryX = new Vector2(next.x, p.Pos.y); var tryY = new Vector2(p.Pos.x, next.y);
                    if (Grid.IsPlayable(Mathf.FloorToInt(tryX.x), Mathf.FloorToInt(tryX.y))) { next = tryX; p.Heading = new Vector2(Mathf.Sign(p.Heading.x), 0); }
                    else if (Grid.IsPlayable(Mathf.FloorToInt(tryY.x), Mathf.FloorToInt(tryY.y))) { next = tryY; p.Heading = new Vector2(0, Mathf.Sign(p.Heading.y)); }
                    else { p.Heading = -p.Heading; continue; }
                    cell = new Vector2Int(Mathf.FloorToInt(next.x), Mathf.FloorToInt(next.y));
                }
                p.Pos = next;
                if (cell != p.Cell)
                {
                    p.Cell = cell;
                    EnterCell(p, cell);
                }
            }
        }

        private void EnterCell(SimPlayer p, Vector2Int c)
        {
            if (!Rules.Inside(this, c.x, c.y) && Rules.OutsideKills(this)) { Die(p, "frame", null); return; }
            p.Bot?.OnCell();

            if (p.HasNitro)
            {
                var hit = NitroTarget(p, c);
                if (hit != null) { p.NitroLeft = 0f; Kill(hit, p); }
            }

            if (Rules.UsesTrails)
            {
                int t = Grid.GetTrail(c.x, c.y);
                if (t != 0)
                {
                    if (t == p.Id)
                    {
                        int idx = p.Trail.LastIndexOf(c);
                        if (idx >= 0 && idx < p.Trail.Count - NeckCells) { Die(p, "own_trail", null); if (!p.Alive) return; }
                    }
                    else
                    {
                        var q = ById(t);
                        if (q != null && q.Alive && !SameTeam(p, q) && Time >= q.ProtectedUntil && !q.HasGhost) Kill(q, p);
                        if (!p.Alive || State == Phase.WaitingRevive) return;
                    }
                }
            }

            // head-on: the one outside its land (or with less land) loses
            foreach (var o in Players)
            {
                if (o == p || !o.Alive || o.Cell != c || SameTeam(o, p)) continue;
                if (Time < o.ProtectedUntil || Time < p.ProtectedUntil) continue; // safe seconds: they pass each other
                if (o.HasGhost || p.HasGhost) continue; // heads pass through a ghost
                bool pHome = Grid.GetOwner(c.x, c.y) == p.LandId, oHome = Grid.GetOwner(c.x, c.y) == o.LandId;
                if (pHome && !oHome) Kill(o, p);
                else if (oHome && !pHome) { Kill(p, o); return; }
                else if (Grid.Area(p.LandId) >= Grid.Area(o.LandId)) Kill(o, p, Grid.Area(p.LandId) == Grid.Area(o.LandId));
                else { Kill(p, o); return; }
            }
            if (!p.Alive || State == Phase.WaitingRevive || !Rules.UsesTrails) return;

            if (Grid.GetOwner(c.x, c.y) == p.LandId)
            {
                if (p.Trail.Count > 0) CloseLoop(p);
            }
            else
            {
                Grid.SetTrail(c.x, c.y, p.Id);
                p.Trail.Add(c);
            }
        }

        /// <summary>The rival whose land, trail or head is at this cell, or null (nitro).</summary>
        private SimPlayer NitroTarget(SimPlayer p, Vector2Int c)
        {
            float touch = Units(0.5f);
            foreach (var o in Players)
            {
                if (!o.Alive || SameTeam(o, p)) continue;
                if (Grid.GetOwner(c.x, c.y) == o.LandId || Grid.GetTrail(c.x, c.y) == o.Id || (o.Pos - p.Pos).sqrMagnitude <= touch * touch) return o;
            }
            return null;
        }

        private void SnapshotAreas()
        {
            for (int id = 0; id <= Grid.MaxPlayers; id++) areaBefore[id] = id == 0 ? 0 : Grid.Area(id);
        }

        private void CloseLoop(SimPlayer p)
        {
            SnapshotAreas();
            float near = NearestRivalToTrail(p);
            int trailLen = p.Trail.Count;
            foreach (var c in p.Trail)
            {
                Grid.SetTrail(c.x, c.y, 0);
                Grid.SetOwner(c.x, c.y, p.LandId);
            }
            p.Trail.Clear();
            solver.FillEnclosed(Grid, p.LandId);
            Rules.AfterCapture(this, p);
            int gained = Grid.Area(p.LandId) - areaBefore[p.LandId];
            float pct = 100f * gained / Mathf.Max(1, Rules.InsideCount(this));
            int kills = p.KillsThisLoop;
            p.KillsThisLoop = 0;
            if (gained <= 0) return;
            GiveProduceFromCapture(p, gained, null);
            Metrics?.LoopClosed(this, p, pct, trailLen / (float)Res, near / Res, kills);
            if (p.IsSubject && Setup.MissionsCount && !Setup.Simulation) GameEventBus.LandCaptured(pct, true);
            OnCaptured?.Invoke(p, pct);
        }

        /// <summary>
        /// One wave of the bomb prize: everything in the circle becomes the player's land. Rivals whose open trail is
        /// in it are knocked out, and the player's own open trail counts as closed. Returns the gain in percentage points.
        /// </summary>
        public float ClaimCircle(SimPlayer p, Vector2 center, float r)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(center.x - r)), x1 = Mathf.Min(Grid.Width - 1, Mathf.CeilToInt(center.x + r));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(center.y - r)), y1 = Mathf.Min(Grid.Height - 1, Mathf.CeilToInt(center.y + r));
            bool In(int x, int y) => (new Vector2(x + 0.5f, y + 0.5f) - center).sqrMagnitude <= r * r && Grid.IsPlayable(x, y) && Rules.Inside(this, x, y);

            int before = Grid.Area(p.LandId);
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                var q = In(x, y) ? ById(Grid.GetTrail(x, y)) : null;
                if (q != null && q.Alive && !SameTeam(p, q) && Time >= q.ProtectedUntil && !q.HasGhost) Kill(q, p);
            }

            SnapshotAreas(); // the kills already gave their produce
            foreach (var c in p.Trail)
            {
                Grid.SetTrail(c.x, c.y, 0);
                Grid.SetOwner(c.x, c.y, p.LandId);
            }
            p.Trail.Clear();
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                if (In(x, y) && Grid.GetTrail(x, y) == 0) Grid.SetOwner(x, y, p.LandId);
            solver.FillEnclosed(Grid, p.LandId);
            Rules.AfterCapture(this, p);

            float whole = Mathf.Max(1, Rules.InsideCount(this));
            int own = Grid.Area(p.LandId) - areaBefore[p.LandId];
            if (own > 0)
            {
                GiveProduceFromCapture(p, own, null);
                Metrics?.LoopClosed(this, p, 100f * own / whole, 0f, 9999f, p.KillsThisLoop);
                if (p.IsSubject && Setup.MissionsCount && !Setup.Simulation) GameEventBus.LandCaptured(100f * own / whole, false);
            }
            p.KillsThisLoop = 0;
            return 100f * (Grid.Area(p.LandId) - before) / whole;
        }

        /// <summary>Kill logic (PRD): the victim dies; the killer takes the victim's land and trail.</summary>
        public void Kill(SimPlayer victim, SimPlayer killer, bool tie = false)
        {
            if (!victim.Alive) return;
            if (CanRevive(victim)) beforeDeath = new Moment(this);
            float victimTrail = victim.Trail.Count / (float)Res;
            killer.Kills++;
            killer.KillsThisLoop++;
            SnapshotAreas();
            foreach (var c in victim.Trail)
            {
                Grid.SetTrail(c.x, c.y, 0);
                if (Rules.Inside(this, c.x, c.y)) Grid.SetOwner(c.x, c.y, killer.LandId);
            }
            victim.Trail.Clear();
            if (victim.LandId != killer.LandId && victim.Team == 0) Grid.TransferOwner(victim.LandId, killer.LandId);
            solver.FillEnclosed(Grid, killer.LandId);
            Rules.AfterCapture(this, killer);
            int gained = Grid.Area(killer.LandId) - areaBefore[killer.LandId];
            GiveProduceFromCapture(killer, gained, victim);
            float pct = 100f * Mathf.Max(0, gained) / Mathf.Max(1, Rules.InsideCount(this));
            Metrics?.Kill(this, killer, victim, pct, victimTrail, tie);
            if (killer.IsSubject && Setup.MissionsCount && !Setup.Simulation)
            {
                GameEventBus.OpponentKilled(killer.KillsThisLoop);
                if (gained > 0) GameEventBus.LandCaptured(100f * gained / Mathf.Max(1, Rules.InsideCount(this)), false);
            }
            OnKill?.Invoke(killer, victim, pct);
            Die(victim, "rival_cut", killer);
        }

        public void Die(SimPlayer p, string cause, SimPlayer killer)
        {
            if (!p.Alive) return;
            if (killer == null && Time < p.ProtectedUntil && cause != "fell" && cause != "frame") return;
            if (CanRevive(p) && beforeDeath == null) beforeDeath = new Moment(this);
            p.Alive = false;
            p.Deaths++;
            foreach (var c in p.Trail) if (Grid.GetTrail(c.x, c.y) == p.Id) Grid.SetTrail(c.x, c.y, 0);
            p.Trail.Clear();
            if (killer == null && p.Team == 0) { SnapshotAreas(); Grid.ClearOwner(p.LandId); }
            Metrics?.Death(this, p, cause, killer);
            OnDeath?.Invoke(p, cause);
            if (Rules.BotsRespawn && !p.IsSubject) p.RespawnAt = Time + Cfg.balance.botRespawnSeconds;

            if (p.IsSubject)
            {
                if (CanRevive(p))
                {
                    State = Phase.WaitingRevive;
                    Metrics?.ReviveOffered(this);
                    OnReviveOffered?.Invoke();
                }
                else if (Rules.CanSpectate(this)) State = Phase.Spectating;
                else End(false, Revived ? "revive_death" : (cause == "fell" ? "fell" : "death"));
            }
        }

        private bool CanRevive(SimPlayer p) => p.IsSubject && RevivesLeft > 0 && !Setup.Simulation;

        /// <summary>
        /// Revive after the rewarded ad: the same game goes on from the moment before the death, with all the land,
        /// the open trail, the place and the produce (Amit, 2026-12-25). A few safe seconds follow. Race and Maze
        /// have no land: their rules put the player back.
        /// </summary>
        public void Revive()
        {
            if (State != Phase.WaitingRevive) return;
            RevivesLeft--;
            Revived = true;
            State = Phase.Playing;
            Metrics?.ReviveTaken(this, true);
            if (!Rules.Respawn(this, Me))
            {
                beforeDeath.Restore(this);
                Me.Alive = true;
            }
            beforeDeath = null;
            float safe = Setup.Event != null ? Setup.Event.reviveProtectSeconds : Cfg.balance.reviveProtectSeconds;
            Rules.AfterRevive(this, Me, safe);
            Me.ProtectedUntil = Time + safe;
            FullRedraw();
        }

        /// <summary>Moves a player to this point, looking at 'lookAt'.</summary>
        public void Place(SimPlayer p, Vector2 pos, Vector2 lookAt)
        {
            p.Pos = pos;
            p.Cell = new Vector2Int(Mathf.FloorToInt(pos.x), Mathf.FloorToInt(pos.y));
            var dir = lookAt - pos;
            if (dir.sqrMagnitude > 0.01f) p.Heading = dir.normalized;
        }

        /// <summary>The whole map (land and open trails) just before the player died, so a revive can bring it back.</summary>
        private class Moment
        {
            private readonly int[] owner, trail;
            private readonly List<Vector2Int>[] trails;

            public Moment(RoundSim s)
            {
                var g = s.Grid;
                owner = new int[g.CellCount]; trail = new int[g.CellCount];
                for (int y = 0; y < g.Height; y++)
                for (int x = 0; x < g.Width; x++)
                {
                    owner[g.Index(x, y)] = g.GetOwner(x, y);
                    trail[g.Index(x, y)] = g.GetTrail(x, y);
                }
                trails = new List<Vector2Int>[s.Players.Count];
                for (int i = 0; i < trails.Length; i++) trails[i] = new List<Vector2Int>(s.Players[i].Trail);
            }

            public void Restore(RoundSim s)
            {
                var g = s.Grid;
                for (int y = 0; y < g.Height; y++)
                for (int x = 0; x < g.Width; x++)
                {
                    g.SetOwner(x, y, owner[g.Index(x, y)]);
                    g.SetTrail(x, y, trail[g.Index(x, y)]);
                }
                for (int i = 0; i < trails.Length; i++)
                {
                    var p = s.Players[i];
                    p.Trail.Clear();
                    p.Trail.AddRange(trails[i].FindAll(c => s.Rules.Inside(s, c.x, c.y)));
                    if (p.Alive || p == s.Me) continue;
                    // this player died at the same moment (a head-on, the frame) and gets no revive
                    foreach (var c in p.Trail) if (g.GetTrail(c.x, c.y) == p.Id) g.SetTrail(c.x, c.y, 0);
                    p.Trail.Clear();
                    if (p.Team == 0) g.ClearOwner(p.LandId);
                }
            }
        }

        public void DeclineRevive()
        {
            if (State != Phase.WaitingRevive) return;
            beforeDeath = null;
            Metrics?.ReviveTaken(this, false);
            if (Rules.CanSpectate(this)) { State = Phase.Spectating; return; }
            End(false, Revived ? "revive_death" : "death");
        }

        public void Quit()
        {
            if (State == Phase.Ended) return;
            End(false, "quit", true);
        }

        private void End(bool won, string by, bool abandoned = false)
        {
            if (State == Phase.Ended) return;
            if (Me != null && Me.Alive) UpdateLeader(); // the last loop may have taken the lead since the last check
            State = Phase.Ended;
            var r = new GameResult
            {
                Mode = Setup.Mode, Level = Setup.Level, Try = Setup.Try, Won = won, EndedBy = by, Duration = Time,
                FinalShare = Me != null && Me.Alive ? Share(Me) : 0f, BestShare = Me?.BestShare ?? 0f,
                Kills = Me?.Kills ?? 0, Revived = Revived, Abandoned = abandoned, EventKey = Setup.EventKey,
            };
            r.Reached100 = by == "100";
            Rules.FillResult(this, r);
            if (Setup.GivesProduce)
                foreach (var kv in Produce)
                {
                    int n = Mathf.FloorToInt(kv.Value);
                    if (n > 0) r.Produce.Add(new CropAmount(kv.Key, n));
                }
            Result = r;
            Metrics?.End(this, r);
            OnEnded?.Invoke(r);
        }

        // ------------------------------------------------------------------ produce
        /// <summary>
        /// Produce for new land (PRD CB-1, CB-2, CB-5): free land gives your crop, a rival's land gives the rival's crop.
        /// killed = the rival that was just knocked out (null when a loop was closed).
        /// </summary>
        private void GiveProduceFromCapture(SimPlayer p, int gained, SimPlayer killed)
        {
            // who lost the cells the player just gained?
            int fromOthers = 0;
            for (int id = 1; id <= Grid.MaxPlayers; id++)
            {
                if (id == p.LandId) continue;
                int lost = areaBefore[id] - Grid.Area(id);
                if (lost <= 0) continue;
                fromOthers += lost;
                var owner = OwnerOfLand(id);
                if (p.IsSubject && owner != null) AddProduce(owner.Crop, lost, killed != null ? "kill" : "captured_territory");
                // PRD CB-6. Being knocked out is not this rule: balances stay through a revive (HB-5), and EL-4 decides the rest
                if (owner != null && owner.IsSubject && owner != killed && Cfg.balance.loseProduceWithLand) AddProduce(owner.Crop, -lost, "land_lost");
            }
            if (p.IsSubject) AddProduce(p.Crop, Mathf.Max(0, gained - fromOthers), killed != null ? "kill" : "own_loop");
        }

        private SimPlayer OwnerOfLand(int landId)
        {
            foreach (var p in Players) if (p.LandId == landId) return p;
            return null;
        }

        private void AddProduce(string crop, int cells, string source)
        {
            if (!Setup.GivesProduce || cells == 0 || string.IsNullOrEmpty(crop)) return;
            var def = Cfg.crops.Get(crop);
            float amount = cells / (float)(Res * Res) * def.producePerCell * (Setup.Profile?.produceScale ?? 1f);
            float total = 0; foreach (var v in Produce.Values) total += v;
            int cap = Cfg.balance.produceCapPerLevel;
            if (amount > 0 && cap > 0) amount = Mathf.Min(amount, Mathf.Max(0, cap - total));
            Produce.TryGetValue(crop, out float before);
            float after = Mathf.Max(0, before + amount);
            Produce[crop] = after;
            int delta = Mathf.FloorToInt(after) - Mathf.FloorToInt(before);
            if (delta != 0)
            {
                if (delta > 0)
                {
                    ProduceAt[crop] = Time;
                    // the first whole unit of a crop in this level: its balance appears (PRD CB-3)
                    if (shownCrops.Add(crop)) { OnNewCrop?.Invoke(crop); Svc.Analytics?.Log("crop_unlocked_in_level", "crop", crop); }
                    Svc.Analytics?.Log("produce_gained", "crop", crop, "amount", delta, "source", source);
                }
                OnProduceChanged?.Invoke(crop, Mathf.FloorToInt(after));
                if (delta > 0 && crop == "corn" && Setup.MissionsCount && !Setup.Simulation) GameEventBus.CornHarvested(delta);
            }
        }

        public void FullRedraw() => OnFullRedraw?.Invoke();
        public void EndNow(bool won, string by) => End(won, by);
    }

    /// <summary>A moving obstacle: a bar (segment) with a thickness. Touching it kills.</summary>
    public class Hazard
    {
        public Vector2 A, B;
        public float Radius = 1f;
        public Color32 Color = new Color32(217, 71, 59, 255);

        public bool Hits(Vector2 p, float extra)
        {
            Vector2 ab = B - A;
            float t = ab.sqrMagnitude < 1e-4f ? 0f : Mathf.Clamp01(Vector2.Dot(p - A, ab) / ab.sqrMagnitude);
            return (A + ab * t - p).sqrMagnitude <= (Radius + extra) * (Radius + extra);
        }
    }
}
