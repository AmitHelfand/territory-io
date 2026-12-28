using System;
using System.Collections.Generic;
using UnityEngine;

namespace TerritoryIO.V2
{
    /// <summary>
    /// One game mode's rules (PRD CF-1: rules, spawn setup, win and lose conditions, result).
    /// The kill logic is shared and lives in RoundSim (PRD CF-3).
    /// </summary>
    public interface IRoundRules
    {
        void Setup(RoundSim sim);
        void Tick(RoundSim sim, float dt);
        bool CheckEnd(RoundSim sim, out bool won, out string endedBy);
        void FillResult(RoundSim sim, GameResult r);
        bool UsesTrails { get; }
        bool BotsRespawn { get; }
        bool BordersKill(RoundSim sim);
        bool OutsideKills(RoundSim sim);
        /// <summary>Inside the play area right now (survivor: inside the closing frame).</summary>
        bool Inside(RoundSim sim, int x, int y);
        /// <summary>Inside now, and still inside after the next step when that is close (bots plan with it).</summary>
        bool StaysInside(RoundSim sim, int x, int y);
        /// <summary>This bot has to move in now, to 'to' (survivor).</summary>
        bool MustMoveIn(RoundSim sim, SimPlayer p, out Vector2 to);
        int InsideCount(RoundSim sim);
        void AfterCapture(RoundSim sim, SimPlayer p);
        bool CanSpectate(RoundSim sim);
        /// <summary>Puts a revived player back (false = use the normal spawn).</summary>
        bool Respawn(RoundSim sim, SimPlayer p);
        /// <summary>The map and the player are back after a revive: last fixes, such as a place inside the frame (survivor).</summary>
        void AfterRevive(RoundSim sim, SimPlayer p, float safeSeconds);
        /// <summary>The event's own HUD line (alive players, frame timer, team shares, distance...).</summary>
        string HudLine(RoundSim sim);
    }

    public static class RoundRules
    {
        public static IRoundRules For(RoundMode m)
        {
            switch (m)
            {
                case RoundMode.Survivor: return new SurvivorRules();
                case RoundMode.TeamBattle: return new TeamRules();
                case RoundMode.Race: return new RaceRules();
                case RoundMode.Maze: return new MazeRules();
                default: return new MainRules();
            }
        }

        public static readonly string[] BotNames =
        {
            "Hayley", "Barnaby", "Clover", "Rusty", "Maple", "Juniper", "Basil", "Poppy", "Thistle", "Bramble",
            "Sorrel", "Willow", "Pip", "Hazel", "Fennel", "Marigold", "Tucker", "Daisy", "Acorn", "Sage",
        };

        /// <summary>Playable mask for a map shape, with a one-cell wall all around.</summary>
        public static bool[] Mask(string shape, int w, int h)
        {
            var m = new bool[w * h];
            float cx = w * 0.5f, cy = h * 0.5f;
            for (int y = 1; y < h - 1; y++)
            for (int x = 1; x < w - 1; x++)
            {
                float u = (x + 0.5f - cx) / (w * 0.5f - 1), v = (y + 0.5f - cy) / (h * 0.5f - 1);
                bool on;
                switch (shape)
                {
                    case "circle": on = u * u + v * v <= 1f; break;
                    case "cross": on = Mathf.Abs(u) < 0.45f || Mathf.Abs(v) < 0.45f || u * u + v * v < 0.5f; break;
                    case "wide": on = Mathf.Abs(v) < 0.7f; break;
                    case "tall": on = Mathf.Abs(u) < 0.7f; break;
                    default: on = true; break;
                }
                m[y * w + x] = on;
            }
            return m;
        }

        public static string BotCrop(V2Config cfg, int i)
        {
            var list = (cfg.crops.botCrops ?? "").Split(',');
            string id = list.Length > 0 ? list[i % list.Length].Trim() : "wheat";
            return string.IsNullOrEmpty(id) ? "wheat" : id;
        }
    }

    // ============================================================================================ main
    /// <summary>Main levels, the bonus level and the tournament: classic territory on a shaped map.</summary>
    public class MainRules : IRoundRules
    {
        public virtual bool UsesTrails => true;
        public virtual bool BotsRespawn => true;
        public virtual bool BordersKill(RoundSim sim) => sim.Cfg.balance.bordersKill;
        public virtual bool OutsideKills(RoundSim sim) => false;
        public virtual bool Inside(RoundSim sim, int x, int y) => true;
        public virtual bool StaysInside(RoundSim sim, int x, int y) => true;
        public virtual bool MustMoveIn(RoundSim sim, SimPlayer p, out Vector2 to) { to = Vector2.zero; return false; }
        public virtual int InsideCount(RoundSim sim) => sim.Grid.PlayableCount;
        public virtual void AfterCapture(RoundSim sim, SimPlayer p) { }
        public virtual bool CanSpectate(RoundSim sim) => false;
        public virtual bool Respawn(RoundSim sim, SimPlayer p) => false;
        public virtual void AfterRevive(RoundSim sim, SimPlayer p, float safeSeconds) { }

        public virtual void Setup(RoundSim sim)
        {
            var prof = sim.Setup.Profile ?? new DifficultyProfile();
            int size = Mathf.Max(20, Mathf.RoundToInt(prof.mapSize * sim.Res));
            int w = size, h = size;
            if (prof.mapShape == "wide") h = Mathf.RoundToInt(size * 0.75f);
            if (prof.mapShape == "tall") w = Mathf.RoundToInt(size * 0.75f);
            var outline = MapOutlines.Find(prof.mapShape);
            if (outline != null) MapOutlines.GridSize(outline, size, out w, out h);
            int bots = Mathf.Clamp(prof.botCount, 0, RoundRules.BotNames.Length);
            sim.MakeGrid(w, h, bots + 1, outline != null ? MapOutlines.Mask(outline, w, h) : RoundRules.Mask(prof.mapShape, w, h));
            var me = sim.AddPlayer(Svc.Save?.Data.playerName ?? "You", Theme.PlayerColor(0), sim.Cfg.crops.playerCrop, true);
            for (int i = 0; i < bots; i++)
                sim.AddPlayer(RoundRules.BotNames[(i + sim.Setup.Seed) % RoundRules.BotNames.Length], Theme.PlayerColor(i + 1), RoundRules.BotCrop(sim.Cfg, i), false);
            MixCalmBots(sim, prof, bots);
            sim.Spawn(me, outline != null ? MapOutlines.StartPoint(sim.Grid, sim.Units(12f)) : new Vector2(w * 0.5f, h * 0.5f));
            foreach (var p in sim.Players) if (p != me) sim.Spawn(p);
            GiveStartLand(sim, prof.enemyStartLand);
        }

        /// <summary>
        /// The map is already divided when the player comes in (Amit, 2026-12-28: as in paper.io): one strong enemy, a few
        /// middle ones and some small ones. Each land grows in round patches from its start land over free ground only, and
        /// stays away from the player's start.
        /// </summary>
        private static void GiveStartLand(RoundSim sim, float percent)
        {
            if (percent <= 0f) return;
            var bots = sim.Players.FindAll(p => !p.IsSubject && p.Alive);
            for (int i = bots.Count - 1; i > 0; i--) { int j = sim.Rng.Next(i + 1); var t = bots[i]; bots[i] = bots[j]; bots[j] = t; }
            float sum = 0f;
            for (int i = 0; i < bots.Count; i++) sum += Mathf.Pow(0.6f, i);
            var g = sim.Grid;
            var mine = new List<Vector2Int>();
            float around = sim.Units(sim.Cfg.balance.startLandRadius + 4f);
            Vector2 me = sim.Me.Pos;
            for (int b = 0; b < bots.Count; b++)
            {
                var p = bots[b];
                int want = Mathf.RoundToInt(g.PlayableCount * percent / 100f * Mathf.Pow(0.6f, b) / sum);
                int r = Mathf.RoundToInt(sim.Units(sim.Cfg.balance.startLandRadius));
                int FromStart(Vector2Int c) => (c.x - p.Cell.x) * (c.x - p.Cell.x) + (c.y - p.Cell.y) * (c.y - p.Cell.y);
                mine.Clear();
                for (int y = p.Cell.y - r; y <= p.Cell.y + r; y++)
                for (int x = p.Cell.x - r; x <= p.Cell.x + r; x++)
                    if (g.InBounds(x, y) && g.GetOwner(x, y) == p.LandId) mine.Add(new Vector2Int(x, y));
                for (int tries = 0; tries < 600 && mine.Count > 0 && mine.Count < want; tries++)
                {
                    // of a few points of the land the one closest to its start, so it stays one field and not a snake
                    var at = mine[sim.Rng.Next(mine.Count)];
                    var other = mine[sim.Rng.Next(mine.Count)];
                    if (tries < 150 && FromStart(other) < FromStart(at)) at = other;
                    int size = Mathf.RoundToInt(r * (0.8f + 0.7f * (float)sim.Rng.NextDouble()));
                    for (int dy = -size; dy <= size; dy++)
                    for (int dx = -size; dx <= size; dx++)
                    {
                        int x = at.x + dx, y = at.y + dy;
                        if (dx * dx + dy * dy > size * size || !g.IsPlayable(x, y) || g.GetOwner(x, y) != 0) continue;
                        if ((new Vector2(x + 0.5f, y + 0.5f) - me).sqrMagnitude < around * around) continue;
                        g.SetOwner(x, y, p.LandId);
                        mine.Add(new Vector2Int(x, y));
                    }
                }
            }
        }

        /// <summary>Only some of the enemies are aggressive (the step's aggressivePercent); the others get the calm numbers.</summary>
        private static void MixCalmBots(RoundSim sim, DifficultyProfile prof, int bots)
        {
            int left = bots - prof.AggressiveOf(bots);
            if (left <= 0) return;
            var calm = prof.Calm();
            for (int i = sim.Players.Count - 1; i >= 0 && left > 0; i--)
            {
                var p = sim.Players[i];
                if (p.IsSubject) continue;
                p.Bot = new BotAI(sim, p, calm);
                left--;
            }
        }

        public virtual void Tick(RoundSim sim, float dt) { }

        public virtual bool CheckEnd(RoundSim sim, out bool won, out string endedBy)
        {
            won = false; endedBy = "";
            float limit = sim.Setup.Profile?.roundSeconds ?? 0f;
            var me = sim.Me;
            if (me != null && me.Alive && sim.Share(me) >= sim.Cfg.balance.winSharePercent - 0.001f)
            {
                won = true; endedBy = "100";
                return true;
            }
            if (limit > 0f && sim.Time >= limit)
            {
                won = sim.Setup.Mode == RoundMode.Bonus;
                endedBy = "timer";
                return true;
            }
            return false;
        }

        public virtual void FillResult(RoundSim sim, GameResult r) { }

        public virtual string HudLine(RoundSim sim)
        {
            if (sim.Setup.Mode == RoundMode.Tournament) return $"Kills this game: {sim.Me.Kills}";
            if (sim.Setup.Mode == RoundMode.Bonus) return "Bonus level: grab land for coins!";
            return "";
        }
    }

    // ============================================================================================ survivor
    /// <summary>PRD 7.1: round arena, everyone spawns at once, the frame closes inward, the last one alive wins.</summary>
    public class SurvivorRules : MainRules
    {
        public float Radius, MinRadius;
        public float NextStepAt;
        /// <summary>Where the frame will be after the next step (shown on the map).</summary>
        public float NextRadius { get; private set; }
        private const float BotWarning = 3f; // seconds before a step in which bots move in
        private Vector2 center;
        private int insideCount;

        public override bool BotsRespawn => false;
        public override bool OutsideKills(RoundSim sim) => (sim.Setup.Event ?? new LiveEventDef()).outsideKills;

        public override bool Inside(RoundSim sim, int x, int y) => (new Vector2(x + 0.5f, y + 0.5f) - center).sqrMagnitude <= Radius * Radius;
        public bool InNext(int x, int y) => (new Vector2(x + 0.5f, y + 0.5f) - center).sqrMagnitude <= NextRadius * NextRadius;
        public override bool StaysInside(RoundSim sim, int x, int y) => NextStepAt - sim.Time > BotWarning ? Inside(sim, x, y) : InNext(x, y);
        public override bool MustMoveIn(RoundSim sim, SimPlayer p, out Vector2 to)
        {
            to = center + (p.Pos - center) * 0.5f;
            return !StaysInside(sim, p.Cell.x, p.Cell.y);
        }
        public override int InsideCount(RoundSim sim) => Mathf.Max(1, insideCount);

        public override void Setup(RoundSim sim)
        {
            var ev = sim.Setup.Event ?? new LiveEventDef();
            int size = Mathf.Max(24, Mathf.RoundToInt(ev.mapSize * sim.Res));
            sim.MakeGrid(size, size, ev.botCount + 1, RoundRules.Mask("circle", size, size));
            center = new Vector2(size * 0.5f, size * 0.5f);
            Radius = size * 0.5f;
            MinRadius = sim.Units(Mathf.Max(1f, ev.frameMinRadius));
            NextRadius = Mathf.Max(MinRadius, Radius - sim.Units(ev.stepUnits));
            CountInside(sim);
            NextStepAt = ev.startDelay;
            var me = sim.AddPlayer("You", Theme.PlayerColor(0), sim.Cfg.crops.playerCrop, true);
            for (int i = 0; i < ev.botCount; i++)
                sim.AddPlayer(RoundRules.BotNames[i % RoundRules.BotNames.Length], Theme.PlayerColor(i + 1), RoundRules.BotCrop(sim.Cfg, i), false);
            // everyone spawns at once, on a ring
            int n = sim.Players.Count;
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.PI * 2f * i / n;
                var pos = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (Radius * 0.7f);
                sim.Spawn(sim.Players[i], pos);
            }
        }

        private void CountInside(RoundSim sim)
        {
            insideCount = 0;
            for (int y = 0; y < sim.Grid.Height; y++)
            for (int x = 0; x < sim.Grid.Width; x++)
                if (sim.Grid.IsPlayable(x, y) && Inside(sim, x, y)) insideCount++;
        }

        public override void Tick(RoundSim sim, float dt)
        {
            var ev = sim.Setup.Event ?? new LiveEventDef();
            if (sim.Time < NextStepAt || Radius <= MinRadius) return;
            NextStepAt = sim.Time + Mathf.Max(1f, ev.stepSeconds);
            Radius = NextRadius;
            NextRadius = Mathf.Max(MinRadius, Radius - sim.Units(ev.stepUnits));
            // everything outside the frame is gone
            var g = sim.Grid;
            for (int y = 0; y < g.Height; y++)
            for (int x = 0; x < g.Width; x++)
            {
                if (Inside(sim, x, y)) continue;
                if (g.GetOwner(x, y) != 0) g.SetOwner(x, y, 0);
                if (g.GetTrail(x, y) != 0) g.SetTrail(x, y, 0);
            }
            foreach (var p in sim.Players)
            {
                p.Trail.RemoveAll(c => !Inside(sim, c.x, c.y));
                if (p.Alive && !Inside(sim, p.Cell.x, p.Cell.y) && ev.outsideKills) sim.Die(p, "frame", null);
            }
            CountInside(sim);
            sim.FullRedraw();
        }

        public override void AfterCapture(RoundSim sim, SimPlayer p)
        {
            var g = sim.Grid;
            for (int y = 0; y < g.Height; y++)
            for (int x = 0; x < g.Width; x++)
                if (g.GetOwner(x, y) == p.LandId && !Inside(sim, x, y)) g.SetOwner(x, y, 0);
        }

        /// <summary>
        /// A player who was out because of the frame comes back inside it: on the closest own land that also stays
        /// after the next step, or on a small new land when none is left. The frame waits until the safe seconds end.
        /// </summary>
        public override void AfterRevive(RoundSim sim, SimPlayer p, float safeSeconds)
        {
            NextStepAt = Mathf.Max(NextStepAt, sim.Time + safeSeconds);
            if (Inside(sim, p.Cell.x, p.Cell.y)) return;

            var g = sim.Grid;
            foreach (var c in p.Trail) if (g.GetTrail(c.x, c.y) == p.Id) g.SetTrail(c.x, c.y, 0);
            p.Trail.Clear();

            bool found = false;
            float best = float.MaxValue;
            var cell = Vector2Int.zero;
            for (int y = 0; y < g.Height; y++)
            for (int x = 0; x < g.Width; x++)
            {
                if (g.GetOwner(x, y) != p.LandId || !InNext(x, y)) continue;
                float d = (new Vector2(x + 0.5f, y + 0.5f) - p.Pos).sqrMagnitude;
                if (d < best) { best = d; cell = new Vector2Int(x, y); found = true; }
            }
            if (found) sim.Place(p, new Vector2(cell.x + 0.5f, cell.y + 0.5f), center);
            else
            {
                float room = Mathf.Max(0f, NextRadius - sim.Units(sim.Cfg.balance.startLandRadius));
                sim.Spawn(p, center + (p.Pos - center).normalized * room);
                sim.Place(p, p.Pos, center);
            }
        }

        public override bool CheckEnd(RoundSim sim, out bool won, out string endedBy)
        {
            won = false; endedBy = "";
            if (sim.Me.Alive && sim.AliveCount == 1) { won = true; endedBy = "win"; return true; }
            return false;
        }

        public override void FillResult(RoundSim sim, GameResult r) => r.Rank = r.Won ? 1 : sim.AliveCount + 1;

        public override string HudLine(RoundSim sim)
        {
            float next = Mathf.Max(0, NextStepAt - sim.Time);
            return Radius <= MinRadius ? $"Alive: {sim.AliveCount}   Frame closed" : $"Alive: {sim.AliveCount}   Frame closes in {next:0}s";
        }
    }

    // ============================================================================================ team battle
    /// <summary>PRD 7.2: two teams of 5, one colour each, shared team land, no killing teammates.</summary>
    public class TeamRules : MainRules
    {
        public int TeamA, TeamB;

        public override bool CanSpectate(RoundSim sim) => true;

        public override void Setup(RoundSim sim)
        {
            var ev = sim.Setup.Event ?? new LiveEventDef();
            int n = Mathf.Clamp(ev.teamSize, 1, 8);
            int w = Mathf.RoundToInt(ev.mapSize * sim.Res), h = Mathf.RoundToInt(ev.mapSize * 0.8f * sim.Res);
            int players = n * 2;
            TeamA = players + 1; TeamB = players + 2;
            sim.MakeGrid(w, h, players + 2, RoundRules.Mask("square", w, h));
            Color32 blue = Theme.TeamBlue, red = Theme.TeamRed;
            var me = sim.AddPlayer("You", blue, sim.Cfg.crops.playerCrop, true, 1);
            for (int i = 1; i < n; i++) sim.AddPlayer(RoundRules.BotNames[i], blue, sim.Cfg.crops.playerCrop, false, 1);
            string enemyCrop = RoundRules.BotCrop(sim.Cfg, 0);
            for (int i = 0; i < n; i++) sim.AddPlayer(RoundRules.BotNames[10 + i % 10], red, enemyCrop, false, 2);
            foreach (var p in sim.Players) p.LandId = p.Team == 1 ? TeamA : TeamB;
            for (int i = 0; i < sim.Players.Count; i++)
            {
                var p = sim.Players[i];
                int k = p.Team == 1 ? i : i - n;
                float x = p.Team == 1 ? w * 0.18f : w * 0.82f;
                float y = h * (k + 1f) / (n + 1f);
                sim.Spawn(p, new Vector2(x, y));
            }
        }

        public override bool BotsRespawn => false;

        public override bool CheckEnd(RoundSim sim, out bool won, out string endedBy)
        {
            won = false; endedBy = "";
            int aAlive = 0, bAlive = 0;
            foreach (var p in sim.Players) if (p.Alive) { if (p.Team == 1) aAlive++; else bAlive++; }
            if (bAlive == 0) { won = true; endedBy = "win"; return true; }
            if (aAlive == 0) { endedBy = "lose"; return true; }
            float limit = sim.Setup.Profile?.roundSeconds ?? 0f;
            bool full = sim.FreeCells == 0;
            if (full || (limit > 0 && sim.Time >= limit))
            {
                won = sim.Grid.Area(TeamA) > sim.Grid.Area(TeamB);
                endedBy = full ? "covered" : "timer";
                return true;
            }
            return false;
        }

        public override void FillResult(RoundSim sim, GameResult r)
        {
            r.FinalShare = sim.Grid.AreaPercent(TeamA);
            r.BestShare = Mathf.Max(r.BestShare, r.FinalShare);
        }

        public override string HudLine(RoundSim sim)
        {
            return ""; // the HUD draws a panel per team
        }

        /// <summary>Icon of each team, for players who can't tell the colours apart (PRD TB-7).</summary>
        public static string TeamIcon(int team) => team == 1 ? "star" : "gem";

        public int Alive(RoundSim sim, int team)
        {
            int n = 0;
            foreach (var p in sim.Players) if (p.Alive && p.Team == team) n++;
            return n;
        }
    }

    // ============================================================================================ race
    /// <summary>PRD 7.3: a long vertical strip, the screen scrolls up, stay ahead of the bottom edge, avoid moving obstacles.</summary>
    public class RaceRules : MainRules
    {
        public float StartY, MaxY, Best;
        private readonly List<Mover> movers = new List<Mover>();
        private float speedNow;

        public override bool BordersKill(RoundSim sim) => true;
        public override bool UsesTrails => false;
        public override bool BotsRespawn => false;

        public override void Setup(RoundSim sim)
        {
            var ev = sim.Setup.Event ?? new LiveEventDef();
            int w = Mathf.RoundToInt(ev.raceWidth * sim.Res), h = Mathf.RoundToInt(ev.raceLength * sim.Res);
            sim.MakeGrid(w, h, 1 + ev.botCount, RoundRules.Mask("square", w, h));
            var me = sim.AddPlayer("You", Theme.PlayerColor(0), sim.Cfg.crops.playerCrop, true);
            StartY = sim.Units(8f);
            sim.Spawn(me, new Vector2(w * 0.5f, StartY));
            me.Heading = Vector2.up;
            MaxY = StartY;
            sim.ScrollY = 0f;
            Best = Svc.Save?.Data.raceBest ?? 0f;
            // moving obstacles, in the order of obstacleTypes
            if (ev.obstacles <= 0) return;
            float every = Mathf.Max(8f, 100f / ev.obstacles);
            int i = 0;
            float offset = (float)sim.Rng.NextDouble() * 6f; // every game a little different
            for (float u = 40f; u < ev.raceLength - 10; u += every, i++)
                movers.Add(new Mover(sim, Mover.TypeAt(ev.obstacleTypes, i), new Vector2(w * 0.5f, sim.Units(u)), Vector2.right, w * 0.5f - 1f, sim.Units(0.9f), sim.Units(ev.obstacleSpeed), offset + i * 1.7f));
        }

        public override void Tick(RoundSim sim, float dt)
        {
            var ev = sim.Setup.Event ?? new LiveEventDef();
            speedNow = sim.Units(ev.scrollSpeed * (1f + ev.scrollSpeedUp * sim.Time / 10f));
            sim.ScrollY += speedNow * dt;
            var me = sim.Me;
            if (me.Alive)
            {
                sim.ScrollY = Mathf.Max(sim.ScrollY, me.Pos.y - sim.ViewHalfHeight * 1.3f);
                MaxY = Mathf.Max(MaxY, me.Pos.y);
                if (me.Pos.y < sim.ScrollY) sim.Die(me, "fell", null);
            }
            foreach (var m in movers) m.Step(sim.Time);
        }

        /// <summary>After a revive: the middle of the strip, a little above the bottom of the screen, the same distance kept.</summary>
        public override bool Respawn(RoundSim sim, SimPlayer p)
        {
            float y = Mathf.Max(p.Pos.y, sim.ScrollY + sim.ViewHalfHeight * 0.7f);
            sim.Spawn(p, new Vector2(sim.Grid.Width * 0.5f, Mathf.Min(y, sim.Grid.Height - sim.Units(4f))), false);
            p.Heading = Vector2.up;
            return true;
        }

        public float Distance(RoundSim sim) => (MaxY - StartY) / sim.Res;

        public override bool CheckEnd(RoundSim sim, out bool won, out string endedBy)
        {
            var ev = sim.Setup.Event ?? new LiveEventDef();
            won = false; endedBy = "";
            float d = Distance(sim);
            if ((ev.finishDistance > 0 && d >= ev.finishDistance) || sim.Me.Pos.y >= sim.Grid.Height - sim.Units(3f))
            {
                won = true; endedBy = "finish"; return true;
            }
            float limit = sim.Setup.Profile?.roundSeconds ?? 0f;
            if (limit > 0 && sim.Time >= limit) { won = d >= ev.winDistance; endedBy = "timer"; return true; }
            return false;
        }

        public override void FillResult(RoundSim sim, GameResult r)
        {
            var ev = sim.Setup.Event ?? new LiveEventDef();
            r.Distance = Distance(sim);
            if (ev.finishDistance <= 0) r.Won = r.Won || r.Distance >= ev.winDistance;
        }

        public override string HudLine(RoundSim sim) => Goal(sim) > 0
            ? $"Distance {Distance(sim):0} / {Goal(sim):0} m    Best {Mathf.Max(Best, Distance(sim)):0} m"
            : $"Distance {Distance(sim):0} m    Best {Mathf.Max(Best, Distance(sim)):0} m";

        private static float Goal(RoundSim sim)
        {
            var ev = sim.Setup.Event ?? new LiveEventDef();
            return ev.finishDistance > 0 ? ev.finishDistance : ev.winDistance;
        }
    }

    // ============================================================================================ maze
    /// <summary>PRD 7.4: get through a maze without touching its walls; moving bars; reach the exit.</summary>
    public class MazeRules : MainRules
    {
        public RectInt Exit;
        private int[] distField;
        private int startDist = 1;
        private readonly List<Mover> movers = new List<Mover>();
        private readonly HashSet<Vector2Int> moverCells = new HashSet<Vector2Int>();
        private Vector2 safeSpot;
        private int cells, wallSize, corridor;

        public override bool BordersKill(RoundSim sim) => true;
        public override bool UsesTrails => false;
        public override bool BotsRespawn => false;

        public override void Setup(RoundSim sim)
        {
            var ev = sim.Setup.Event ?? new LiveEventDef();
            int n = Mathf.Clamp(ev.mazeCells, 3, 15);
            int corr = Mathf.RoundToInt(sim.Units(7f)), wall = Mathf.RoundToInt(sim.Units(2f));
            int pitch = corr + wall;
            int size = n * pitch + wall;
            string[] seeds = (ev.mazeSeeds ?? "1").Split(',');
            var prog = Svc.Save?.Data.events.Find(e => e.key == sim.Setup.EventKey);
            int layout = prog != null ? prog.games : 0;
            int seed = int.TryParse(seeds[Mathf.Abs(layout) % seeds.Length].Trim(), out var s) ? s : 1;
            var rng = new System.Random(seed);

            // carve a perfect maze (depth-first)
            var open = new bool[size * size];
            var seen = new bool[n * n];
            var stack = new Stack<Vector2Int>();
            Carve(open, size, wall, wall, wall + corr, wall + corr);
            stack.Push(Vector2Int.zero); seen[0] = true;
            var dirs = new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
            while (stack.Count > 0)
            {
                var c = stack.Peek();
                var options = new List<Vector2Int>();
                foreach (var d in dirs)
                {
                    var nb = c + d;
                    if (nb.x >= 0 && nb.y >= 0 && nb.x < n && nb.y < n && !seen[nb.y * n + nb.x]) options.Add(nb);
                }
                if (options.Count == 0) { stack.Pop(); continue; }
                var next = options[rng.Next(options.Count)];
                seen[next.y * n + next.x] = true;
                int ax = wall + Mathf.Min(c.x, next.x) * pitch, ay = wall + Mathf.Min(c.y, next.y) * pitch;
                int bx = wall + Mathf.Max(c.x, next.x) * pitch + corr, by = wall + Mathf.Max(c.y, next.y) * pitch + corr;
                Carve(open, size, ax, ay, bx, by);
                stack.Push(next);
            }
            sim.MakeGrid(size, size, 1, open);
            Exit = new RectInt(wall + (n - 1) * pitch, wall + (n - 1) * pitch, corr, corr);
            var me = sim.AddPlayer("You", Theme.PlayerColor(0), sim.Cfg.crops.playerCrop, true);
            sim.Spawn(me, new Vector2(wall + corr * 0.5f, wall + corr * 0.5f), false);

            cells = n; wallSize = wall; corridor = corr;
            safeSpot = me.Pos;

            // moving parts in random corridor cells, one per cell (not the start or the exit), in the order of obstacleTypes
            for (int i = 0, tries = 0; i < ev.obstacles && tries < 200; tries++)
            {
                var c = new Vector2Int(rng.Next(n), rng.Next(n));
                if (c == Vector2Int.zero || c == new Vector2Int(n - 1, n - 1) || !moverCells.Add(c)) continue;
                var center = CellCenter(c);
                // a sliding wall moves across the corridor, not along it
                int side = corr / 2 + 1;
                bool alongX = sim.Grid.IsPlayable((int)center.x + side, (int)center.y) || sim.Grid.IsPlayable((int)center.x - side, (int)center.y);
                float turn = rng.Next(2) == 0 ? 1f : -1f;
                movers.Add(new Mover(sim, Mover.TypeAt(ev.obstacleTypes, i), center, alongX ? Vector2.up : Vector2.right, corr * 0.5f, sim.Units(0.6f), sim.Units(ev.obstacleSpeed) * turn, (float)rng.NextDouble() * 6f)
                    { Tint = Theme.EventAccent("Maze") });
                i++;
            }
            BuildDistances(sim);
            startDist = Mathf.Max(1, DistAt(sim, me.Cell));
            me.Heading = OpenWay(sim, safeSpot);
        }

        private static void Carve(bool[] open, int size, int x0, int y0, int x1, int y1)
        {
            for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) open[y * size + x] = true;
        }

        private void BuildDistances(RoundSim sim)
        {
            var g = sim.Grid;
            distField = new int[g.Width * g.Height];
            for (int i = 0; i < distField.Length; i++) distField[i] = -1;
            var q = new Queue<int>();
            for (int y = Exit.yMin; y < Exit.yMax; y++) for (int x = Exit.xMin; x < Exit.xMax; x++) { distField[y * g.Width + x] = 0; q.Enqueue(y * g.Width + x); }
            while (q.Count > 0)
            {
                int i = q.Dequeue(), x = i % g.Width, y = i / g.Width;
                Visit(g, q, i, x + 1, y); Visit(g, q, i, x - 1, y); Visit(g, q, i, x, y + 1); Visit(g, q, i, x, y - 1);
            }
        }

        private void Visit(TerritoryIO.Core.GridMap g, Queue<int> q, int from, int nx, int ny)
        {
            if (!g.IsPlayable(nx, ny)) return;
            int j = ny * g.Width + nx;
            if (distField[j] >= 0) return;
            distField[j] = distField[from] + 1;
            q.Enqueue(j);
        }

        private int DistAt(RoundSim sim, Vector2Int c) => sim.Grid.InBounds(c.x, c.y) ? Mathf.Max(0, distField[c.y * sim.Grid.Width + c.x]) : startDist;

        public float ProgressPct(RoundSim sim) => Mathf.Clamp01(1f - DistAt(sim, sim.Me.Cell) / (float)startDist) * 100f;

        public override void Tick(RoundSim sim, float dt)
        {
            foreach (var m in movers) m.Step(sim.Time);
            var cell = new Vector2Int(Mathf.Clamp((sim.Me.Cell.x - wallSize) / (corridor + wallSize), 0, cells - 1), Mathf.Clamp((sim.Me.Cell.y - wallSize) / (corridor + wallSize), 0, cells - 1));
            if (sim.Me.Alive && !moverCells.Contains(cell)) safeSpot = CellCenter(cell);
        }

        private Vector2 CellCenter(Vector2Int c)
        {
            int pitch = corridor + wallSize;
            return new Vector2(wallSize + c.x * pitch + corridor * 0.5f, wallSize + c.y * pitch + corridor * 0.5f);
        }

        /// <summary>After a revive: the middle of the last corridor without a moving part, so the way is not lost.</summary>
        public override bool Respawn(RoundSim sim, SimPlayer p)
        {
            sim.Spawn(p, safeSpot, false);
            p.Heading = OpenWay(sim, safeSpot);
            return true;
        }

        /// <summary>From the middle of a corridor: the open direction that leads to the exit (never into a wall).</summary>
        private Vector2 OpenWay(RoundSim sim, Vector2 from)
        {
            var best = Vector2.up; int bestDist = int.MaxValue;
            foreach (var d in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right })
            {
                var q = from + d * (corridor * 0.5f + 1f);
                var at = new Vector2Int((int)q.x, (int)q.y);
                if (!sim.Grid.IsPlayable(at.x, at.y) || DistAt(sim, at) >= bestDist) continue;
                bestDist = DistAt(sim, at); best = d;
            }
            return best;
        }

        public override bool CheckEnd(RoundSim sim, out bool won, out string endedBy)
        {
            won = false; endedBy = "";
            if (Exit.Contains(sim.Me.Cell)) { won = true; endedBy = "exit"; return true; }
            float limit = sim.Setup.Profile?.roundSeconds ?? 0f;
            if (limit > 0 && sim.Time >= limit) { endedBy = "timer"; return true; }
            return false;
        }

        public override void FillResult(RoundSim sim, GameResult r)
        {
            r.FinalShare = ProgressPct(sim);
            r.BestShare = r.FinalShare;
        }

        public override string HudLine(RoundSim sim)
        {
            float limit = sim.Setup.Profile?.roundSeconds ?? 0f;
            string t = limit > 0 ? $"{Mathf.Max(0, limit - sim.Time):0}s left" : $"{sim.Time:0}s";
            return $"Maze {ProgressPct(sim):0}%    {t}";
        }
    }

    // ============================================================================================ moving parts
    /// <summary>
    /// A moving obstacle of the race and the maze (PRD RC-5, MZ-3), on a lane of the given half width:
    /// slide = a bar going from side to side, spin = a turning bar, gate = two bars with a moving gap between them.
    /// </summary>
    public class Mover
    {
        private readonly string type;
        private readonly Vector2 center, axis;
        private readonly float half, speed, phase;
        private readonly Hazard a, b;

        public Color32 Tint { set { a.Color = value; if (b != null) b.Color = value; } }

        /// <summary>The type of obstacle number i: the list repeats, so its order is the pattern.</summary>
        public static string TypeAt(string list, int i)
        {
            var parts = (list ?? "").Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            return parts.Length == 0 ? "slide" : parts[i % parts.Length].ToLowerInvariant();
        }

        public Mover(RoundSim sim, string type, Vector2 center, Vector2 axis, float half, float radius, float speed, float phase)
        {
            this.type = type; this.center = center; this.axis = axis; this.half = half; this.speed = speed; this.phase = phase;
            a = new Hazard { Radius = radius };
            sim.Hazards.Add(a);
            if (type == "gate") { b = new Hazard { Radius = radius }; sim.Hazards.Add(b); }
            Step(0f);
        }

        /// <summary>'speed' is the speed of the bar (cells a second) in the middle of its way, or of the tip of a turning bar.</summary>
        public void Step(float time)
        {
            if (type == "spin")
            {
                float len = Mathf.Min(half * 0.6f, half - a.Radius);
                float ang = phase + time * speed * 0.5f / Mathf.Max(1f, len);
                var d = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * len;
                a.A = center - d; a.B = center + d;
                return;
            }
            float hole = half * 0.34f; // half of the gap (gate) or of the bar (slide)
            float range = half - hole;
            float at = Mathf.Sin(phase + time * speed / Mathf.Max(1f, range)) * range;
            if (type == "gate")
            {
                a.A = center - axis * half; a.B = center + axis * Mathf.Max(-half, at - hole - a.Radius);
                b.A = center + axis * Mathf.Min(half, at + hole + b.Radius); b.B = center + axis * half;
                return;
            }
            a.A = center + axis * (at - hole); a.B = center + axis * (at + hole);
        }
    }
}
