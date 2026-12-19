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
        int InsideCount(RoundSim sim);
        void AfterCapture(RoundSim sim, SimPlayer p);
        bool CanSpectate(RoundSim sim);
        /// <summary>Puts a revived player back (false = use the normal spawn).</summary>
        bool Respawn(RoundSim sim, SimPlayer p);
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

        public static readonly Color32[] Colors =
        {
            new Color32(66, 133, 244, 255), new Color32(234, 67, 53, 255), new Color32(155, 89, 182, 255),
            new Color32(26, 188, 156, 255), new Color32(243, 156, 18, 255), new Color32(233, 30, 99, 255),
            new Color32(52, 73, 94, 255), new Color32(0, 150, 136, 255), new Color32(121, 85, 72, 255),
            new Color32(139, 195, 74, 255), new Color32(255, 87, 34, 255),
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
        public virtual int InsideCount(RoundSim sim) => sim.Grid.PlayableCount;
        public virtual void AfterCapture(RoundSim sim, SimPlayer p) { }
        public virtual bool CanSpectate(RoundSim sim) => false;
        public virtual bool Respawn(RoundSim sim, SimPlayer p) => false;

        public virtual void Setup(RoundSim sim)
        {
            var prof = sim.Setup.Profile ?? new DifficultyProfile();
            int size = Mathf.Max(20, Mathf.RoundToInt(prof.mapSize * sim.Res));
            int w = size, h = size;
            if (prof.mapShape == "wide") h = Mathf.RoundToInt(size * 0.75f);
            if (prof.mapShape == "tall") w = Mathf.RoundToInt(size * 0.75f);
            int bots = Mathf.Clamp(prof.botCount, 0, 16);
            sim.MakeGrid(w, h, bots + 1, RoundRules.Mask(prof.mapShape, w, h));
            var me = sim.AddPlayer(Svc.Save?.Data.playerName ?? "You", RoundRules.Colors[0], sim.Cfg.crops.playerCrop, true);
            for (int i = 0; i < bots; i++)
                sim.AddPlayer(RoundRules.BotNames[(i + sim.Setup.Seed) % RoundRules.BotNames.Length], RoundRules.Colors[(i + 1) % RoundRules.Colors.Length], RoundRules.BotCrop(sim.Cfg, i), false);
            sim.Spawn(me, new Vector2(w * 0.5f, h * 0.5f));
            foreach (var p in sim.Players) if (p != me) sim.Spawn(p);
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
        private Vector2 center;
        private int insideCount;

        public override bool BotsRespawn => false;
        public override bool OutsideKills(RoundSim sim) => (sim.Setup.Event ?? new LiveEventDef()).outsideKills;

        public override bool Inside(RoundSim sim, int x, int y) => (new Vector2(x + 0.5f, y + 0.5f) - center).sqrMagnitude <= Radius * Radius;
        public override int InsideCount(RoundSim sim) => Mathf.Max(1, insideCount);

        public override void Setup(RoundSim sim)
        {
            var ev = sim.Setup.Event ?? new LiveEventDef();
            int size = Mathf.Max(24, Mathf.RoundToInt(ev.mapSize * sim.Res));
            sim.MakeGrid(size, size, ev.botCount + 1, RoundRules.Mask("circle", size, size));
            center = new Vector2(size * 0.5f, size * 0.5f);
            Radius = size * 0.5f;
            MinRadius = sim.Units(6f);
            CountInside(sim);
            NextStepAt = ev.startDelay;
            var me = sim.AddPlayer("You", RoundRules.Colors[0], sim.Cfg.crops.playerCrop, true);
            for (int i = 0; i < ev.botCount; i++)
                sim.AddPlayer(RoundRules.BotNames[i % RoundRules.BotNames.Length], RoundRules.Colors[(i + 1) % RoundRules.Colors.Length], RoundRules.BotCrop(sim.Cfg, i), false);
            // everyone spawns at once, on a ring
            int n = sim.Players.Count;
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.PI * 2f * i / n;
                var pos = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (Radius * 0.55f);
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
            Radius = Mathf.Max(MinRadius, Radius - sim.Units(ev.stepUnits));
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
            int aAlive = 0, bAlive = 0;
            foreach (var p in sim.Players) if (p.Alive) { if (p.Team == 1) aAlive++; else bAlive++; }
            return $"<color=#3C8DEF>BLUE {sim.Grid.AreaPercent(TeamA):0}%  ({aAlive} alive)</color>    <color=#E5483B>RED {sim.Grid.AreaPercent(TeamB):0}%  ({bAlive} alive)</color>";
        }
    }

    // ============================================================================================ race
    /// <summary>PRD 7.3: a long vertical strip, the screen scrolls up, stay ahead of the bottom edge, avoid moving obstacles.</summary>
    public class RaceRules : MainRules
    {
        public float StartY, MaxY, Best;
        private float speedNow;

        public override bool BordersKill(RoundSim sim) => true;
        public override bool UsesTrails => false;
        public override bool BotsRespawn => false;

        public override void Setup(RoundSim sim)
        {
            var ev = sim.Setup.Event ?? new LiveEventDef();
            int w = Mathf.RoundToInt(ev.raceWidth * sim.Res), h = Mathf.RoundToInt(ev.raceLength * sim.Res);
            sim.MakeGrid(w, h, 1 + ev.botCount, RoundRules.Mask("square", w, h));
            var me = sim.AddPlayer("You", RoundRules.Colors[0], sim.Cfg.crops.playerCrop, true);
            StartY = sim.Units(8f);
            sim.Spawn(me, new Vector2(w * 0.5f, StartY));
            me.Heading = Vector2.up;
            MaxY = StartY;
            sim.ScrollY = 0f;
            var p = Svc.Save?.Data.events.Find(e => e.key == sim.Setup.EventKey);
            Best = p != null ? p.best : 0f;
            // obstacles: bars that slide from side to side
            float every = 100f / Mathf.Max(1, ev.obstacles);
            for (float u = 40f; u < ev.raceLength - 10; u += every)
                sim.Hazards.Add(new Hazard { A = new Vector2(0, sim.Units(u)), B = new Vector2(0, sim.Units(u)), Radius = sim.Units(0.9f) });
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
            float w = sim.Grid.Width;
            for (int i = 0; i < sim.Hazards.Count; i++)
            {
                var hz = sim.Hazards[i];
                float len = w * 0.32f;
                float phase = i * 1.7f;
                float cx = w * 0.5f + Mathf.Sin(sim.Time * ev.obstacleSpeed / Mathf.Max(4f, w * 0.25f / sim.Res) + phase) * (w * 0.5f - len * 0.5f - 2f);
                hz.A = new Vector2(cx - len * 0.5f, hz.A.y);
                hz.B = new Vector2(cx + len * 0.5f, hz.B.y);
            }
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

        public override string HudLine(RoundSim sim) => $"Distance {Distance(sim):0} m    Best {Mathf.Max(Best, Distance(sim)):0} m";
    }

    // ============================================================================================ maze
    /// <summary>PRD 7.4: get through a maze without touching its walls; moving bars; reach the exit.</summary>
    public class MazeRules : MainRules
    {
        public RectInt Exit;
        private int[] distField;
        private int startDist = 1;
        private readonly List<(Vector2 c, float len, float speed, float phase)> bars = new List<(Vector2, float, float, float)>();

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
            var me = sim.AddPlayer("You", RoundRules.Colors[0], sim.Cfg.crops.playerCrop, true);
            sim.Spawn(me, new Vector2(wall + corr * 0.5f, wall + corr * 0.5f), false);
            me.Heading = Vector2.right;
            me.Speed *= 0.8f;

            // moving parts: rotating bars in random corridor cells (not the start or the exit)
            for (int i = 0; i < ev.obstacles; i++)
            {
                int cx = rng.Next(n), cy = rng.Next(n);
                if ((cx == 0 && cy == 0) || (cx == n - 1 && cy == n - 1)) continue;
                var center = new Vector2(wall + cx * pitch + corr * 0.5f, wall + cy * pitch + corr * 0.5f);
                bars.Add((center, corr * 0.42f, (rng.Next(2) == 0 ? 1 : -1) * ev.obstacleSpeed * 0.25f, (float)rng.NextDouble() * 6f));
                sim.Hazards.Add(new Hazard { A = center, B = center, Radius = sim.Units(0.6f), Color = new Color32(47, 181, 168, 255) });
            }
            BuildDistances(sim);
            startDist = Mathf.Max(1, DistAt(sim, me.Cell));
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
            for (int i = 0; i < bars.Count; i++)
            {
                var b = bars[i];
                float a = b.phase + sim.Time * b.speed;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * b.len;
                sim.Hazards[i].A = b.c - d;
                sim.Hazards[i].B = b.c + d;
            }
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
}
