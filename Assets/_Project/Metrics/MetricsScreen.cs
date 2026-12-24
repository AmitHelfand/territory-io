using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TerritoryIO.V2
{
    /// <summary>
    /// The review tools of the difficulty and excitement metrics (PRD 10; Editor and development builds only):
    ///   Steps    the dashboard: win rate, first-try 100%, close calls, largest gain, lead changes... per progression step
    ///   Games    the last games, the ones with a long quiet gap marked; tap a game to read its event log
    ///   A/B      the feedback variants, judged by how much people keep playing
    ///   Simulate many bot-only games on a chosen difficulty profile
    /// Open it from Settings > Debug panel > Metrics.
    /// </summary>
    public class MetricsScreen : Screen2
    {
        private static readonly string[] Tabs = { "Steps", "Games", "A/B", "Simulate" };
        private readonly List<UButton> tabs = new List<UButton>();
        private RectTransform inside, content;
        private UButton source;
        private Text status;
        private float W, listTop, listHeight;
        private int tab;
        private bool bots;
        private string openGame = "";

        public void Init(int startTab = 0, bool showBots = false)
        {
            if (!Debug.isDebugBuild) { Destroy(gameObject); return; }
            tab = startTab; bots = showBots;
            MakeCanvas(510);
            Ui.Dim(safe, Close);
            Vector2 room = Ui.SafeSize();
            var size = new Vector2(Mathf.Min(1040, room.x - 30), Mathf.Min(1880, room.y - 100));
            W = size.x - 90;
            card = Ui.Panel(safe, "Metrics", size, Close, out inside);
            float step = W / Tabs.Length;
            for (int i = 0; i < Tabs.Length; i++)
            {
                int n = i;
                var b = Ui.Button(inside, Tabs[i], ButtonStyle.Wood, Ui.Top, new Vector2((i - 1.5f) * step, -70), new Vector2(step - 10, 96), () => { tab = n; openGame = ""; Draw(); }, 38);
                b.Root.name = "Tab_" + Tabs[i];
                tabs.Add(b);
            }
            source = Ui.Button(inside, "", ButtonStyle.Secondary, Ui.Top, new Vector2(-W * 0.25f, -176), new Vector2(W * 0.5f - 10, 84), () => { bots = !bots; openGame = ""; Draw(); }, 34);
            source.Root.name = "Source";
            Ui.Button(inside, "Copy as table", ButtonStyle.Secondary, Ui.Top, new Vector2(W * 0.25f, -176), new Vector2(W * 0.5f - 10, 84), CopyCsv, 34).Root.name = "Copy";
            status = Ui.Ink(inside, "", 26, Ui.Bottom, new Vector2(0, 12), new Vector2(W, 50));
            status.name = "Status";
            listTop = -270; listHeight = size.y - 96 + listTop - 70;
            Draw();
            Open();
        }

        private void Draw()
        {
            for (int i = 0; i < tabs.Count; i++) tabs[i].SetStyle(i == tab ? ButtonStyle.Primary : ButtonStyle.Wood);
            source.SetLabel(bots ? "Showing: bot games" : "Showing: my games");
            source.Active = tab < 2;
            if (content != null) Destroy(content.parent.gameObject);
            content = Ui.ScrollList(inside, Ui.Top, new Vector2(0, listTop), new Vector2(W + 16, listHeight), 14, out _);
            status.text = bots && tab < 2 ? "Bot games are kept apart from your games" : "";
            switch (tab)
            {
                case 0: Steps(); break;
                case 1: if (openGame == "") Games(); else GameLog(); break;
                case 2: Variants(); break;
                default: Simulate(); break;
            }
        }

        private void Line(string text, int size, float height, bool title = false)
        {
            var row = Ui.Row(content, W, height);
            Ui.Ink(row, text, size, Ui.Center, Vector2.zero, new Vector2(W - 24, height), TextAnchor.MiddleLeft, !title);
        }

        private RectTransform Card(string name, float height, Color color)
        {
            var row = Ui.Row(content, W, height, name);
            return Ui.Box(row, "Box", Ui.Center, Vector2.zero, new Vector2(W, height), color, 4f, true);
        }

        private static void At(RectTransform box, string text, int size, float x, float y, float w, float h, bool title = false, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var t = Ui.Ink(box, text, size, new Vector2(0, 1), new Vector2(x, y), new Vector2(w, h), align, !title);
            t.rectTransform.pivot = new Vector2(0, 1);
            t.rectTransform.anchoredPosition = new Vector2(x, y);
        }

        // ------------------------------------------------------------------ dashboard
        private void Steps()
        {
            var steps = StepStats.Build(MetricsStore.ReadAll(bots));
            if (steps.Count == 0) { Line(bots ? "No bot games yet: run some in the Simulate tab." : "No games yet: play one and come back.", 34, 120); return; }
            foreach (var s in steps)
            {
                bool main = s.Mode == RoundMode.Main.ToString();
                var box = Card("Step_" + s.Profile, 640, Theme.White);
                float third = (W - 40) / 3f, col = (W - 40) / 3f;
                At(box, (main ? s.Profile : s.Mode) + "  ·  " + s.Games + (s.Games == 1 ? " game" : " games"), 40, 20, -12, W - 40, 54, true);
                At(box, s.Tuning, 21, 20, -66, W - 40, 56);
                Rate(box, 0, third, "Win rate", s.WinRate, true);
                Rate(box, 1, third, "First-try 100%", s.FirstTryRate, main && s.FirstTries > 0);
                Rate(box, 2, third, "Early deaths", StepStats.Pct(s.Early, s.Games), true);
                Chart(box, 0, col, "Close calls per game", s.CloseCalls, true, "");
                Chart(box, 1, col, "Largest gain", s.Gain, false, "%");
                Chart(box, 2, col, "Lead changes", s.Leads, true, "");
                string ended = "";
                foreach (var kv in s.EndedBy) ended += (ended == "" ? "" : ",  ") + kv.Key + " " + kv.Value;
                At(box,
                    $"Game {s.Duration.Median:0} s   best land {s.Share.Median:0.0}%   events/min {s.Events.Median:0.0}   spawn distance {s.SpawnDistance.Median:0.0}\n" +
                    $"Chases {s.Chases}, {StepStats.Pct(s.ChaseKills, s.Chases):0}% ended in a kill   comebacks {s.FromBehind}   peak density {s.PeakDensity.Median:0.0000}\n" +
                    (main && !bots ? $"Revive taken {s.ReviveTaken} of {s.ReviveOffered} ({s.ReviveTakeRate:0}%), then won {s.RevivedWinRate:0}%   100% over several tries {s.AccumulatedRate:0}%\n" : "") +
                    $"Ended by: {ended}", 24, 20, -480, W - 40, 126);
                if (s.QuietGames > 0)
                    At(box, $"<color=#D9473B>PACING: {s.QuietGames} of {s.Games} games had {Svc.Config.metrics.quietGapSeconds:0} s or more without an event</color>", 24, 20, -602, W - 40, 32);
            }
        }

        private static void Rate(RectTransform box, int i, float w, string label, float pct, bool on)
        {
            float x = 20 + i * w;
            At(box, on ? pct.ToString("0") + "%" : "-", 44, x, -126, w - 16, 54, true);
            At(box, label, 24, x, -178, w - 16, 34);
            var track = Ui.Image(box, "Track", new Color(0, 0, 0, 0.12f), Icons.White);
            Place(track.rectTransform, x, -216, w - 30, 14);
            if (on && pct > 0f) Place(Ui.Image(box, "Value", Theme.Hex("#4DA6F5"), Icons.White).rectTransform, x, -216, (w - 30) * Mathf.Clamp01(pct / 100f), 14);
        }

        /// <summary>How the games spread over the values of one metric: a bar per range, its games on top, the range below.</summary>
        private static void Chart(RectTransform box, int i, float w, string label, Spread s, bool whole, string unit)
        {
            const int n = 5;
            const float baseY = -424, high = 96;
            float x = 20 + i * w, bw = (w - 30) / n;
            At(box, label, 24, x, -248, w - 16, 34);
            At(box, $"middle {s.Median:0.#}{unit}, top {s.Max:0.#}{unit}", 20, x, -280, w - 16, 28);
            var bars = s.Histogram(n, whole);
            float width = s.BarWidth(n, whole);
            int most = 1;
            foreach (int b in bars) most = Mathf.Max(most, b);
            for (int b = 0; b < n; b++)
            {
                float h = high * bars[b] / most, bx = x + b * bw;
                if (bars[b] > 0)
                {
                    Place(Ui.Image(box, "Bar", Theme.Hex("#4DA6F5"), Icons.White).rectTransform, bx, baseY + h, bw - 4, h);
                    At(box, bars[b].ToString(), 18, bx, baseY + h + 24, bw - 4, 24, false, TextAnchor.MiddleCenter);
                }
                int from = Mathf.RoundToInt(b * width), to = Mathf.RoundToInt((b + 1) * width) - 1;
                string range = !whole ? (b * width).ToString(width < 1f ? "0.0" : "0.#") + "+" : to > from ? from + "-" + to : from.ToString();
                At(box, range, 18, bx - 4, baseY - 4, bw + 4, 26, false, TextAnchor.MiddleCenter);
            }
            Place(Ui.Image(box, "Axis", new Color(0, 0, 0, 0.35f), Icons.White).rectTransform, x, baseY, w - 30, 2);
        }

        private static void Place(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, y);
            r.sizeDelta = new Vector2(w, h);
        }

        // ------------------------------------------------------------------ games and their logs
        private void Games()
        {
            var all = MetricsStore.ReadAll(bots);
            if (all.Count == 0) { Line("No games yet.", 34, 120); return; }
            Line(bots ? "The last 40 bot games (no event log is kept)" : "The last 40 games. Tap one to read its event log.", 28, 50);
            for (int i = all.Count - 1; i >= 0 && i >= all.Count - 40; i--)
            {
                var g = all[i];
                bool main = g.mode == RoundMode.Main.ToString();
                string text = $"<b>{(main ? "Level " + g.level + ", try " + g.tryNumber : g.mode)}</b>   {(g.won ? "won" : g.endedBy)}   {g.duration:0} s   {g.bestShare:0.0}%   {When(g.time)}\n" +
                              $"close calls {g.closeCalls}   gain {g.largestGain:0.0}%   leads {g.leadChanges}   kills {g.kills}" +
                              (StepStats.IsQuiet(g) ? $"   <color=#D9473B>QUIET {g.longestQuietGap:0} s</color>" : "") + (g.earlyDeath ? "   early death" : "");
                var row = Ui.Row(content, W, 116, "Game_" + g.gameId);
                var b = Ui.Button(row, "", ButtonStyle.Secondary, Ui.Center, Vector2.zero, new Vector2(W, 112), bots ? (Action)null : () => { openGame = g.gameId; Draw(); });
                b.Face.color = Theme.White;
                b.Edge.color = Theme.Disabled;
                Ui.Ink(b.Face.rectTransform, text, 26, Ui.Center, Vector2.zero, new Vector2(W - 50, 96), TextAnchor.MiddleLeft);
            }
        }

        private static string When(string time) => time.Length >= 16 ? time.Substring(5, 11) : time;

        private void GameLog()
        {
            var back = Ui.Row(content, W, 100);
            Ui.Button(back, "All games", ButtonStyle.Wood, Ui.Center, Vector2.zero, new Vector2(W * 0.5f, 90), () => { openGame = ""; Draw(); }, 36, "back").Root.name = "AllGames";
            var log = MetricsStore.ReadLog(openGame);
            if (log.Count == 0) { Line("The log of this game was already deleted (the back office keeps the last keepGameLogs).", 28, 100); return; }
            // a few lines per text, because one Unity text can't hold a whole game
            const int part = 12;
            for (int i = 0; i < log.Count && i < 1200; i += part)
            {
                var lines = new List<string>();
                for (int j = i; j < log.Count && j < i + part; j++) lines.Add(Colored(log[j]));
                int count = 0;
                for (int j = i; j < log.Count && j < i + part; j++) count += 1 + log[j].Length / 74;
                var row = Ui.Row(content, W, count * 33, "Log");
                Ui.Ink(row, string.Join("\n", lines), 24, Ui.Center, Vector2.zero, new Vector2(W - 20, count * 33), TextAnchor.UpperLeft);
            }
        }

        private static string Colored(string line)
        {
            string color = line.Contains("  kill ") || line.Contains("  death ") ? "#D9473B" : line.Contains("  close_call ") ? "#B0560F"
                : line.Contains("  lead_") || line.Contains("  first_leader") ? "#7A3FB8" : line.Contains("  loop_closed ") ? "#2F7D32" : "";
            return color == "" ? line : $"<color={color}>{line}</color>";
        }

        // ------------------------------------------------------------------ A/B
        private void Variants()
        {
            Line($"This phone is in group {Svc.AbGroup}, feedback \"{Svc.Config.feedback.For(Svc.AbGroup).id}\"", 30, 60);
            var row = Ui.Row(content, W, 100);
            Ui.Button(row, "Play as the other group", ButtonStyle.Secondary, Ui.Center, Vector2.zero, new Vector2(W * 0.7f, 92), () => { Svc.DebugSwitchGroup(); Draw(); }, 36).Root.name = "SwitchGroup";
            foreach (var v in VariantStats.Build(MetricsStore.ReadAll(false)))
            {
                var box = Card("Variant_" + v.Variant, 210, Theme.White);
                At(box, "Feedback \"" + v.Variant + "\"", 40, 20, -12, W - 40, 54, true);
                At(box, $"Games {v.Games}   players {v.Players}   sessions {v.Sessions}\nGames per session {v.GamesPerSession:0.0}\nPlayed again right away {v.ReplayRate:0}%   came back another day {v.ReturnRate:0}%", 28, 20, -70, W - 40, 126);
            }
            Line("One phone is always in one group. To compare the groups, put the tables of many phones together.", 26, 90);
        }

        // ------------------------------------------------------------------ simulation
        private void Simulate()
        {
            int n = Svc.Config.metrics.simulationGames;
            Line($"{n} bot-only games per run. A bot plays instead of you, the same way in every step. The results are in Steps, \"bot games\".", 28, 110);
            var all = new List<DifficultyProfile>(Svc.Config.difficulty.profiles);
            SimButton("All steps", all, ButtonStyle.Primary);
            foreach (var p in all)
                SimButton($"{p.id}{(string.IsNullOrEmpty(p.group) ? "" : " (" + p.group + ")")}: levels {p.fromLevel}{(p.toLevel >= 9999 ? "+" : "-" + p.toLevel)}", new List<DifficultyProfile> { p }, ButtonStyle.Secondary);
            var row = Ui.Row(content, W, 110);
            Ui.Button(row, "Delete the bot games", ButtonStyle.Danger, Ui.Center, Vector2.zero, new Vector2(W * 0.7f, 96), () =>
            {
                if (BotSimulation.Running) return;
                MetricsStore.ClearSimulations();
                status.text = "Bot games deleted";
            }, 36).Root.name = "ClearBots";
        }

        private void SimButton(string label, List<DifficultyProfile> profiles, ButtonStyle style)
        {
            var row = Ui.Row(content, W, 110);
            Ui.Button(row, label, style, Ui.Center, Vector2.zero, new Vector2(W * 0.7f, 100), () =>
            {
                if (BotSimulation.Running) return;
                Svc.Runner.StartCoroutine(BotSimulation.Run(profiles, Svc.Config.metrics.simulationGames,
                    s => { if (this != null) status.text = s; },
                    () => { if (this == null) return; tab = 0; bots = true; Draw(); }));
            }, 38).Root.name = "Sim_" + (profiles.Count == 1 ? profiles[0].id : "all");
        }

        private void CopyCsv()
        {
            string path = MetricsStore.CsvPath(bots && tab < 2);
            if (!System.IO.File.Exists(path)) { status.text = "Nothing to copy yet"; return; }
            // tabs between the cells, so it can be pasted straight into Excel or Google Sheets
            GUIUtility.systemCopyBuffer = System.IO.File.ReadAllText(path).Replace(',', '\t');
            status.text = "Copied. Paste it into Excel or Google Sheets.";
        }
    }
}
