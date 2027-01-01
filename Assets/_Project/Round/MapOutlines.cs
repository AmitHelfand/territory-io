using System;
using TerritoryIO.Gameplay;
using UnityEngine;

namespace TerritoryIO.V2
{
    /// <summary>
    /// The maps of version 2 by name: continents and US states of version 1 (Levels.cs), and the countries and cities of WorldMaps.cs.
    /// A map name is used wherever a mapShape is: "Texas" next to "square" or "circle".
    /// </summary>
    public static class MapOutlines
    {
        /// <summary>The outline with this name, or null.</summary>
        public static LevelInfo Find(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            return In(Levels.All) ?? In(WorldMaps.All);

            LevelInfo In(LevelInfo[] maps)
            {
                foreach (var l in maps) if (string.Equals(l.Name, name.Trim(), StringComparison.OrdinalIgnoreCase)) return l;
                return null;
            }
        }

        /// <summary>How much of a square with the map's longest side is land (0-1).</summary>
        public static float Used(string shape)
        {
            var level = Find(shape);
            if (level == null) return shape == "circle" ? 0.785f : shape == "cross" ? 0.70f : shape == "wide" || shape == "tall" ? 0.525f : 1f;
            var o = level.Outline;
            float twice = 0f;
            for (int i = 0, j = o.Length - 2; i < o.Length; j = i, i += 2) twice += o[j] * o[i + 1] - o[i] * o[j + 1];
            return Mathf.Abs(twice) * 0.5f;
        }

        /// <summary>Grid size of an outline whose longest side is `longest` cells, with a wall of one cell around it.</summary>
        public static void GridSize(LevelInfo level, int longest, out int w, out int h)
        {
            var e = level.Extent;
            w = Mathf.CeilToInt(longest * e.x) + 2;
            h = Mathf.CeilToInt(longest * e.y) + 2;
        }

        /// <summary>The land of the outline. Pieces that a thin strait cuts off from the biggest one are left out.</summary>
        public static bool[] Mask(LevelInfo level, int w, int h)
        {
            var mask = MapShapes.BuildLevel(level, w, h, 1);
            var piece = new int[mask.Length];
            var queue = new int[mask.Length];
            int pieces = 0, best = 0, bestCount = 0;
            for (int start = 0; start < mask.Length; start++)
            {
                if (!mask[start] || piece[start] != 0) continue;
                int head = 0, tail = 0;
                piece[start] = ++pieces;
                queue[tail++] = start;
                while (head < tail)
                {
                    int c = queue[head++]; // the wall around the map keeps c - w and c + w inside the array
                    Visit(c - 1); Visit(c + 1); Visit(c - w); Visit(c + w);
                }
                if (tail > bestCount) { bestCount = tail; best = pieces; }

                void Visit(int n)
                {
                    if (!mask[n] || piece[n] != 0) return;
                    piece[n] = pieces;
                    queue[tail++] = n;
                }
            }
            for (int i = 0; i < mask.Length; i++) mask[i] = mask[i] && piece[i] == best;
            return mask;
        }

        /// <summary>An open place near the middle of the map for the player's start: `room` cells to the coast when there is one.</summary>
        public static Vector2 StartPoint(TerritoryIO.Core.GridMap g, float room)
        {
            int w = g.Width, h = g.Height;
            var d = new float[w * h]; // distance to the coast, in two sweeps
            for (int y = 1; y < h - 1; y++)
            for (int x = 1; x < w - 1; x++)
                if (g.IsPlayable(x, y)) d[y * w + x] = Mathf.Min(Mathf.Min(d[y * w + x - 1], d[(y - 1) * w + x]) + 1f, Mathf.Min(d[(y - 1) * w + x - 1], d[(y - 1) * w + x + 1]) + 1.41f);
            float best = float.MinValue;
            Vector2 at = new Vector2(w * 0.5f, h * 0.5f), mid = at;
            for (int y = h - 2; y > 0; y--)
            for (int x = w - 2; x > 0; x--)
            {
                int i = y * w + x;
                if (d[i] <= 0f) continue;
                d[i] = Mathf.Min(d[i], Mathf.Min(Mathf.Min(d[i + 1], d[i + w]) + 1f, Mathf.Min(d[i + w + 1], d[i + w - 1]) + 1.41f));
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float score = 4f * Mathf.Min(d[i], room) - (p - mid).magnitude;
                if (score > best) { best = score; at = p; }
            }
            return at;
        }
    }
}
