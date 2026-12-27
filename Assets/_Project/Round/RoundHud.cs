using System;
using System.Collections;
using System.Collections.Generic;
using TerritoryIO.View;
using UnityEngine;
using UnityEngine.UI;

namespace TerritoryIO.V2
{
    /// <summary>
    /// The round HUD (style guide 9): share pill, timer pill when there is a timer (last seconds flash),
    /// a small pause button, kills, the event's own line, the top 3, produce pills (PRD HB-1..5), the revive
    /// pop-up, the pause panel, the "watching your team" banner, the results screen, and the debug overlay.
    /// </summary>
    public class RoundHud : MonoBehaviour
    {
        private RoundScene scene;
        private RoundSim sim;
        private RectTransform safe;
        private Text share, timer, kills, eventLine, debug;
        private RectTransform killsPill, eventPill, topBox;
        private readonly List<(RectTransform row, Image dot, Text name, Text share)> topRows = new List<(RectTransform, Image, Text, Text)>();
        private float nextTop;
        private RoundMinimap minimap;
        private RectTransform timerPill, producePills, levelBar, reviveCard, pauseCard, resultCard, spectateBar;
        private Image flash;
        private Text teamA, teamB;
        private RectTransform morePill;
        private (RectTransform pill, Text text) ghostPill, nitroPill;
        private Text moreText;
        private readonly Dictionary<string, (RectTransform pill, Text text)> pills = new Dictionary<string, (RectTransform, Text)>();
        private float lastWarnSecond = -1;
        private Coroutine reviveTimer;

        public void Init(RoundScene s)
        {
            scene = s; sim = s.Sim;
            var canvas = Ui.Canvas("RoundHud", 10);
            canvas.transform.SetParent(transform, false);
            safe = Ui.SafeArea(canvas.transform);

            flash = Ui.Image(canvas.transform, "Flash", new Color(1, 1, 1, 0), Icons.White);
            Ui.Stretch(flash.rectTransform);

            // in a live event the pills have a frame in the event's own colour (style guide 10)
            var ev = sim.Setup.Event;
            Color? accent = ev != null ? Theme.EventAccent(ev.type) : (Color?)null;
            var sharePill = Ui.HudPill(safe, "SharePill", new Vector2(0, 1), new Vector2(30, -30), new Vector2(300, 110), accent);
            Ui.Icon(sharePill, Icons.Get("flag", (Color)(Color32)sim.Me.Color), new Vector2(0, 0.5f), new Vector2(24, 0), 70);
            share = Ui.Ink(sharePill, "0%", 56, new Vector2(0, 0.5f), new Vector2(104, 0), new Vector2(186, 100), TextAnchor.MiddleCenter, false);

            timerPill = Ui.HudPill(safe, "TimerPill", Ui.Top, new Vector2(0, -30), new Vector2(250, 110), accent);
            Ui.Icon(timerPill, Icons.Get("timer", Theme.Info), new Vector2(0, 0.5f), new Vector2(20, 0), 66);
            timer = Ui.Ink(timerPill, "", 52, new Vector2(0, 0.5f), new Vector2(90, 0), new Vector2(146, 100), TextAnchor.MiddleCenter, false);
            timerPill.gameObject.SetActive((sim.Setup.Profile?.roundSeconds ?? 0f) > 0f);

            var pause = Ui.IconButton(safe, "pause", ButtonStyle.Wood, new Vector2(1, 1), new Vector2(-30, -30), 110, TogglePause);
            pause.Root.name = "Button_Pause";
            pause.Root.pivot = new Vector2(1, 1); pause.Root.anchoredPosition = new Vector2(-30, -30);

            killsPill = Ui.HudPill(safe, "KillsPill", new Vector2(0, 1), new Vector2(30, -160), new Vector2(170, 76), null);
            Ui.Icon(killsPill, Icons.Get("skull", Theme.BarnRed), new Vector2(0, 0.5f), new Vector2(16, 0), 54);
            kills = Ui.Ink(killsPill, "0", 42, new Vector2(0, 0.5f), new Vector2(74, 0), new Vector2(82, 70), TextAnchor.MiddleCenter, false);
            killsPill.gameObject.SetActive(sim.Rules.UsesTrails);

            if (sim.Setup.Mode == RoundMode.Main)
            {
                ghostPill = PowerPill("GhostPill", SpriteFactory.Ghost);
                nitroPill = PowerPill("NitroPill", SpriteFactory.Rocket);
            }

            // the event's line: its icon and colour; under the top 3 when there is one
            bool ranking = sim.Rules.UsesTrails && sim.Setup.Mode != RoundMode.TeamBattle;
            eventPill = Ui.Box(safe, "EventLine", Ui.Top, new Vector2(0, ranking ? -346 : -170), new Vector2(820, 80), accent ?? Theme.Info);
            Ui.Float(eventPill);
            Ui.Icon(eventPill, Icons.Get(ev != null ? Icons.ForEvent(ev.type) : "star", ev != null ? Theme.White : Theme.CurrencyColor(Currency.Stars)), new Vector2(0, 0.5f), new Vector2(20, 0), 58);
            eventLine = Ui.Label(eventPill, "", 38, Theme.White, new Vector2(0, 0.5f), new Vector2(88, 0), new Vector2(710, 70));
            eventPill.gameObject.SetActive(false);
            if (ranking) TopThree();

            // under the top 3, and under the event's line when there is one; not in Race and Maze (they have no land)
            if (sim.Rules.UsesTrails && Svc.Config.balance.showMinimap)
                minimap = new RoundMinimap(sim, safe, sim.Setup.Mode == RoundMode.Main ? 350f : sim.Setup.Mode == RoundMode.TeamBattle ? 354f : 446f);

            if (sim.Setup.Mode == RoundMode.TeamBattle) { teamA = TeamPanel(1, -230); teamB = TeamPanel(2, 230); }

            if (sim.Setup.Mode == RoundMode.Main)
            {
                var row = Ui.Box(safe, "LevelBar", Ui.Bottom, new Vector2(0, 40), new Vector2(620, 70), Theme.Cream, 4f, true);
                row.pivot = new Vector2(0.5f, 0); row.anchoredPosition = new Vector2(0, 40);
                Ui.Ink(row, "Level " + sim.Setup.Level, 34, new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(176, 60), TextAnchor.MiddleCenter, false);
                levelBar = Ui.Bar(row, new Vector2(1, 0.5f), new Vector2(-14, 0), new Vector2(410, 44), Theme.Grass);
            }

            producePills = new GameObject("Produce", typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
            Ui.Rect(producePills.gameObject, safe, new Vector2(0, 0), new Vector2(30, 130), new Vector2(1000, 90));
            producePills.pivot = new Vector2(0, 0); producePills.anchoredPosition = new Vector2(30, 130);
            var lg = producePills.GetComponent<HorizontalLayoutGroup>();
            lg.spacing = 14; lg.childControlWidth = lg.childControlHeight = false; lg.childForceExpandWidth = lg.childForceExpandHeight = false;
            lg.childAlignment = TextAnchor.LowerLeft;

            if (Debug.isDebugBuild && Svc.Config.metrics.debugOverlay)
            {
                debug = Ui.Label(safe, "", 26, new Color(1, 1, 1, 0.9f), new Vector2(0, 0.5f), new Vector2(20, 0), new Vector2(560, 400), TextAnchor.MiddleLeft, true);
                debug.rectTransform.pivot = new Vector2(0, 0.5f);
            }

            if (sim.Setup.Mode == RoundMode.Bonus) Toast.Show("BONUS LEVEL: grab as much land as you can!");
            if (sim.Setup.Event != null) StartCoroutine(Intro(sim.Setup.Event));
        }

        private IEnumerator Intro(LiveEventDef ev)
        {
            var t = Ui.Label(safe, ev.name.ToUpperInvariant(), 110, Theme.EventAccent(ev.type), Ui.Center, new Vector2(0, 300), new Vector2(1000, 200));
            yield return Tween.PopIn(t.transform, 0.3f);
            yield return new WaitForSecondsRealtime(1.4f);
            Destroy(t.gameObject);
        }

        /// <summary>The three biggest lands, on a cream board like the other pills: colour, name, share.</summary>
        private void TopThree()
        {
            topBox = Ui.HudPill(safe, "TopThree", new Vector2(1, 1), new Vector2(-30, -160), new Vector2(370, 170), null);
            for (int i = 0; i < 3; i++)
            {
                var row = Ui.Rect(new GameObject("Rank" + (i + 1), typeof(RectTransform)), topBox, Ui.Top, new Vector2(0, -14 - i * 48), new Vector2(340, 46));
                var dot = Ui.Icon(row, Icons.CircleSprite, new Vector2(0, 0.5f), new Vector2(4, 0), 30);
                var name = Ui.Ink(row, "", 30, new Vector2(0, 0.5f), new Vector2(44, 0), new Vector2(180, 44), TextAnchor.MiddleLeft);
                name.horizontalOverflow = HorizontalWrapMode.Overflow;
                var pct = Ui.Ink(row, "", 32, new Vector2(1, 0.5f), new Vector2(-2, 0), new Vector2(116, 44), TextAnchor.MiddleRight, false);
                topRows.Add((row, dot, name, pct));
            }
        }

        /// <summary>Seconds left of a prize's effect, under the kills.</summary>
        private (RectTransform pill, Text text) PowerPill(string name, Sprite icon)
        {
            var pill = Ui.HudPill(safe, name, new Vector2(0, 1), new Vector2(30, -256), new Vector2(170, 76), null);
            Ui.Icon(pill, icon, new Vector2(0, 0.5f), new Vector2(12, 0), 62);
            var text = Ui.Ink(pill, "", 42, new Vector2(0, 0.5f), new Vector2(74, 0), new Vector2(82, 70), TextAnchor.MiddleCenter, false);
            pill.gameObject.SetActive(false);
            return (pill, text);
        }

        private static float ShowPower((RectTransform pill, Text text) p, float left, float y)
        {
            if (p.pill == null) return y;
            if (p.pill.gameObject.activeSelf != left > 0f) p.pill.gameObject.SetActive(left > 0f);
            if (left <= 0f) return y;
            p.pill.anchoredPosition = new Vector2(30, y);
            p.text.text = Mathf.CeilToInt(left).ToString();
            return y - 96f;
        }

        private void RefreshTop()
        {
            var list = new List<SimPlayer>(sim.Players);
            list.RemoveAll(p => !p.Alive);
            list.Sort((a, b) => sim.Grid.Area(b.LandId).CompareTo(sim.Grid.Area(a.LandId)));
            topBox.gameObject.SetActive(list.Count > 0);
            for (int i = 0; i < topRows.Count; i++)
            {
                var r = topRows[i];
                r.row.gameObject.SetActive(i < list.Count);
                if (i >= list.Count) continue;
                var p = list[i];
                r.dot.color = (Color)(Color32)p.Color;
                r.name.text = p.IsSubject ? "YOU" : p.Name;
                r.share.text = sim.Share(p).ToString("0.0") + "%";
            }
        }

        /// <summary>One panel per team: icon, land share and players alive (PRD TB-6, TB-7).</summary>
        private Text TeamPanel(int team, float x)
        {
            var box = Ui.Float(Ui.Box(safe, "Team" + team, Ui.Top, new Vector2(x, -250), new Vector2(430, 84), team == 1 ? Theme.TeamBlue : Theme.TeamRed, 4f, true));
            Ui.Icon(box, Icons.Get(TeamRules.TeamIcon(team), Theme.White), new Vector2(0, 0.5f), new Vector2(18, 0), 58);
            return Ui.Label(box, "", 38, Theme.White, new Vector2(0, 0.5f), new Vector2(84, 0), new Vector2(335, 70));
        }

        // ------------------------------------------------------------------ every frame
        public void Tick()
        {
            var me = sim.Me;
            float s = me.Alive ? sim.Share(me) : 0f;
            if (sim.Setup.Mode == RoundMode.TeamBattle && sim.Rules is TeamRules tr) s = sim.Grid.AreaPercent(tr.TeamA);
            if (sim.Setup.Mode == RoundMode.Maze && sim.Rules is MazeRules mr) s = mr.ProgressPct(sim);
            share.text = sim.Rules is RaceRules race ? $"{race.Distance(sim):0} m" : s.ToString(s < 10 ? "0.0" : "0") + "%";
            kills.text = me.Kills.ToString();
            string line = sim.Rules.HudLine(sim);
            if (eventLine.text != line) eventLine.text = line;
            if (eventPill.gameObject.activeSelf != (line != "")) eventPill.gameObject.SetActive(line != "");
            if (teamA != null && sim.Rules is TeamRules teams)
            {
                teamA.text = $"{sim.Grid.AreaPercent(teams.TeamA):0}%  ·  {teams.Alive(sim, 1)} alive";
                teamB.text = $"{sim.Grid.AreaPercent(teams.TeamB):0}%  ·  {teams.Alive(sim, 2)} alive";
            }

            float limit = sim.Setup.Profile?.roundSeconds ?? 0f;
            if (limit > 0)
            {
                float left = Mathf.Max(0, limit - sim.Time);
                timer.text = left >= 60 ? $"{(int)left / 60}:{(int)left % 60:00}" : $"{left:0}";
                bool warn = left <= Svc.Config.balance.timerWarnSeconds && left > 0f;
                timer.color = warn ? Theme.BarnRed : Theme.Outline;
                if (warn && Mathf.Ceil(left) != lastWarnSecond && sim.State == RoundSim.Phase.Playing)
                {
                    lastWarnSecond = Mathf.Ceil(left);
                    Sfx.Play(Sfx.Kind.Warning, 0.4f);
                    StartCoroutine(Tween.Punch(timerPill, 1f, 0.25f));
                }
            }

            if (topBox != null && Time.unscaledTime >= nextTop)
            {
                nextTop = Time.unscaledTime + 0.2f;
                RefreshTop();
            }

            ShowPower(nitroPill, me.NitroLeft, ShowPower(ghostPill, me.GhostLeft, -256f));

            minimap?.Tick();

            if (levelBar != null) Ui.SetBar(levelBar, (Svc.Progress.LevelProgress + me.BestShare) / 100f);

            if (debug != null && sim.Metrics != null)
            {
                var m = sim.Metrics;
                debug.text = $"<b>DEBUG</b> {sim.Setup.Profile?.id} / {Svc.AbGroup}\n" +
                             $"density {m.Density:0.0000}  free {m.FreeDensity:0.0000}\n" +
                             $"nearest rival {sim.NearestRivalHead(me) / sim.Res:0.0}u  trail {me.Trail.Count / (float)sim.Res:0}u\n" +
                             $"share {s:0.0}%  leader {(sim.Leader != null ? sim.Leader.Name : "-")}\n" +
                             $"events {m.EventCount}  close calls {m.S.closeCalls}  chases {m.S.chases}\n" +
                             $"fps {1f / Mathf.Max(0.001f, Time.smoothDeltaTime):0}";
            }
            var fc = flash.color;
            if (fc.a > 0) { fc.a = Mathf.MoveTowards(fc.a, 0, Time.unscaledDeltaTime * 2f); flash.color = fc; }

            bool watching = sim.State == RoundSim.Phase.Spectating;
            if (watching && spectateBar == null) ShowSpectate();
        }

        private void OnDestroy() => minimap?.Destroy();

        public void Flash(float a) { var c = flash.color; c.a = Mathf.Max(c.a, a * 0.35f); flash.color = c; }

        // ------------------------------------------------------------------ produce pills (HB-1..4)
        public void NewCrop(string crop)
        {
            var pill = Pill(crop);
            StartCoroutine(Tween.PopIn(pill.pill, 0.35f));
            StartCoroutine(Glow(pill.pill));
        }

        public void ProduceChanged(string crop, int n)
        {
            var pill = Pill(crop);
            pill.text.text = Fmt.Num(n);
            ArrangePills();
            if (pill.pill.gameObject.activeSelf) StartCoroutine(Bump(pill.pill));
        }

        private static IEnumerator Bump(RectTransform pill)
        {
            pill.localScale = Vector3.one * 1.18f;
            yield return Tween.Scale(pill, 1f, 0.2f);
        }

        /// <summary>PRD HB-4: the largest (or the most recent) crops first, at most N pills, the others counted in a "+2" pill.</summary>
        private void ArrangePills()
        {
            var order = new List<string>(pills.Keys);
            if (Svc.Config.balance.hudProduceOrder == "recent")
                order.Sort((a, b) => At(sim.ProduceAt, b).CompareTo(At(sim.ProduceAt, a)));
            else
                order.Sort((a, b) => At(sim.Produce, b).CompareTo(At(sim.Produce, a)));
            int max = Mathf.Max(1, Svc.Config.balance.hudMaxProducePills);
            for (int i = 0; i < order.Count; i++)
            {
                pills[order[i]].pill.SetSiblingIndex(i);
                pills[order[i]].pill.gameObject.SetActive(i < max);
            }
            int more = order.Count - max;
            if (more > 0 && morePill == null)
            {
                morePill = Ui.Row(producePills, 100, 76, "Pill_more");
                var box = Ui.Box(morePill, "Box", Ui.Center, Vector2.zero, new Vector2(100, 76), Theme.Cream, 4f, true);
                moreText = Ui.Ink(box, "", 38, Ui.Center, Vector2.zero, new Vector2(96, 72), TextAnchor.MiddleCenter, false);
            }
            if (morePill == null) return;
            morePill.gameObject.SetActive(more > 0);
            morePill.SetAsLastSibling();
            moreText.text = "+" + more;
        }

        private static float At(Dictionary<string, float> d, string crop) => d.TryGetValue(crop, out var v) ? v : 0f;

        private (RectTransform pill, Text text) Pill(string crop)
        {
            if (pills.TryGetValue(crop, out var p)) return p;
            var row = Ui.Row(producePills, 176, 76, "Pill_" + crop);
            var box = Ui.Box(row, "Box", Ui.Center, Vector2.zero, new Vector2(176, 76), Theme.Cream, 4f, true);
            Ui.Icon(box, Icons.Crop(crop), new Vector2(0, 0.5f), new Vector2(8, 0), 62);
            var t = Ui.Ink(box, "0", 40, new Vector2(0, 0.5f), new Vector2(72, 0), new Vector2(98, 72), TextAnchor.MiddleCenter, false);
            pills[crop] = (row, t);
            return pills[crop];
        }

        private IEnumerator Glow(RectTransform pill)
        {
            var img = pill.GetComponentInChildren<Image>();
            for (float t = 0; t < 1.2f; t += Time.unscaledDeltaTime)
            {
                if (img == null) yield break;
                img.color = Color.Lerp(Theme.Wheat, Theme.Outline, Mathf.PingPong(t * 3f, 1f));
                yield return null;
            }
            if (img != null) img.color = Theme.Outline;
        }

        // ------------------------------------------------------------------ pause
        public void TogglePause() => Pause(pauseCard == null);

        public void Pause(bool on)
        {
            if (sim.State == RoundSim.Phase.Ended || sim.State == RoundSim.Phase.WaitingRevive) return;
            sim.Paused = on;
            if (!on) { if (pauseCard != null) Destroy(pauseCard.parent.gameObject); pauseCard = null; return; }
            if (pauseCard != null) return;
            var holder = new GameObject("Pause", typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(safe, false); Ui.Stretch(holder);
            Ui.Dim(holder, () => Pause(false));
            pauseCard = Ui.Panel(holder, "Paused", new Vector2(760, 620), () => Pause(false), out var inside);
            Ui.Button(inside, "RESUME", ButtonStyle.Primary, Ui.Center, new Vector2(0, 90), new Vector2(520, 140), () => Pause(false), 60);
            Ui.Button(inside, "Leave game", ButtonStyle.Danger, Ui.Center, new Vector2(0, -90), new Vector2(520, 120), () => { Pause(false); scene.Quit(); }, 46);
            StartCoroutine(Tween.PopIn(pauseCard));
        }

        // ------------------------------------------------------------------ revive (Option A / Option B)
        public void ShowRevive(Action yes, Action no)
        {
            if (reviveCard != null) return;
            var holder = new GameObject("Revive", typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(safe, false); Ui.Stretch(holder);
            Ui.Dim(holder, null);
            reviveCard = Ui.Panel(holder, "Revive?", new Vector2(820, 860), null, out var inside);
            string back = !sim.Rules.UsesTrails ? ""
                : sim.Rules.Inside(sim, sim.Me.Cell.x, sim.Me.Cell.y) ? "\nYou go on from the same point, with all your land."
                : "\nYou come back inside the frame."; // survivor
            Ui.Ink(inside, "Watch " + (sim.Setup.Mode == RoundMode.Main ? "a short ad" : "an ad") + " to come back and keep playing this game." + back, 40, Ui.Top, new Vector2(0, -130), new Vector2(680, 200));
            var bar = Ui.Bar(inside, Ui.Center, new Vector2(0, 20), new Vector2(560, 46), Theme.AdPurple);
            Ui.Button(inside, "REVIVE", ButtonStyle.Ad, Ui.Center, new Vector2(0, -130), new Vector2(560, 150), yes, 64, "ad");
            Ui.Button(inside, "No thanks", ButtonStyle.Wood, Ui.Bottom, new Vector2(0, 48), new Vector2(420, 110), () => { HideRevive(); no(); }, 44);
            StartCoroutine(Tween.PopIn(reviveCard));
            reviveTimer = StartCoroutine(ReviveCountdown(bar, no));
        }

        private IEnumerator ReviveCountdown(RectTransform bar, Action no)
        {
            float seconds = Mathf.Max(1f, Svc.Config.balance.reviveOfferSeconds);
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                if (bar == null) yield break;
                if (sim.State != RoundSim.Phase.WaitingRevive) yield break;
                if (!SharedAdService.Showing) Ui.SetBar(bar, 1f - t / seconds);
                else t -= Time.unscaledDeltaTime; // the ad is playing: wait
                yield return null;
            }
            if (sim.State == RoundSim.Phase.WaitingRevive) { HideRevive(); no(); }
        }

        public void HideRevive()
        {
            if (reviveTimer != null) StopCoroutine(reviveTimer);
            if (reviveCard != null) Destroy(reviveCard.parent.gameObject);
            reviveCard = null;
        }

        private void ShowSpectate()
        {
            spectateBar = Ui.Box(safe, "Spectate", Ui.Bottom, new Vector2(0, 240), new Vector2(900, 130), Theme.Cream);
            spectateBar.pivot = new Vector2(0.5f, 0); spectateBar.anchoredPosition = new Vector2(0, 240);
            Ui.Ink(spectateBar, "You're out. Watching your team...", 38, new Vector2(0, 0.5f), new Vector2(290, 0), new Vector2(560, 110), TextAnchor.MiddleCenter);
            Ui.Button(spectateBar, "Leave", ButtonStyle.Danger, new Vector2(1, 0.5f), new Vector2(-150, 0), new Vector2(240, 100), scene.Quit, 40);
        }

        // ------------------------------------------------------------------ results
        public void ShowResults(GameResult r, List<CropAmount> produce)
        {
            HideRevive();
            if (spectateBar != null) Destroy(spectateBar.gameObject);
            var holder = new GameObject("Results", typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(safe, false); Ui.Stretch(holder);
            Ui.Dim(holder, null);
            string title = Title(r);
            resultCard = Ui.Panel(holder, title, new Vector2(940, 1420), null, out var inside);
            if (sim.Setup.Event != null) Ui.SetRibbon(resultCard, Theme.EventAccent(sim.Setup.Event.type));
            float y = -110;
            string headline = string.IsNullOrEmpty(r.Headline) ? (r.Won ? "You win!" : "Game over") : r.Headline;
            var h = Ui.Label(inside, headline, 72, r.Won || r.LevelPassed ? Theme.Grass : Theme.Wheat, Ui.Top, new Vector2(0, y), new Vector2(820, 110));
            StartCoroutine(Tween.PopIn(h.transform, 0.4f));
            y -= 110;
            Ui.Ink(inside, Detail(r), 40, Ui.Top, new Vector2(0, y), new Vector2(820, 130));
            y -= 120;

            if (r.Mode == RoundMode.Main)
            {
                Ui.Ink(inside, $"Level {r.Level} progress", 34, Ui.Top, new Vector2(0, y), new Vector2(700, 50));
                y -= 70;
                var bar = Ui.Bar(inside, Ui.Top, new Vector2(0, y), new Vector2(700, 56), Theme.Grass);
                StartCoroutine(FillBar(bar, r.LevelProgressBefore / 100f, r.LevelProgressAfter / 100f));
                y -= 80;
            }

            // rewards: coins + other rewards
            var rewards = new List<Reward>();
            if (r.Coins > 0) rewards.Add(new Reward("Coins", r.Coins));
            rewards.AddRange(r.Rewards);
            if (rewards.Count > 0)
            {
                Ui.Ink(inside, "Rewards", 38, Ui.Top, new Vector2(0, y), new Vector2(700, 50));
                y -= 100;
                float x = -(rewards.Count - 1) * 120f;
                foreach (var rw in rewards) { Ui.RewardChip(inside, rw, Ui.Top, new Vector2(x + 40, y), 80); x += 240; }
                y -= 70;
            }

            // produce collected, flying to the Trading crate (PRD EL-2)
            if (produce != null && produce.Count > 0)
            {
                string note = r.ProduceNoRoom > 0 ? $"Your storage is full: {r.ProduceNoRoom} did not fit"
                    : r.ProduceKeptPercent < 100f ? $"Knocked out: you keep {r.ProduceKeptPercent:0}%" : "";
                Ui.Ink(inside, "Produce sent to Trading", 38, Ui.Top, new Vector2(-100, y), new Vector2(620, 50));
                if (note != "") Ui.Ink(inside, note, 28, Ui.Top, new Vector2(-100, y - 44), new Vector2(620, 40)).name = "ProduceNote";
                y -= note != "" ? 95 : 65;
                // the same Trading button as in the lobby: the produce flies to it, and it opens the page
                var trading = Ui.Button(inside, "", ButtonStyle.Secondary, Ui.Top, new Vector2(320, y + 55), new Vector2(170, 190), scene.GoToTrading, 30);
                trading.Root.name = "GoToTrading";
                Ui.Icon(trading.Face.rectTransform, Icons.Get("crate", Theme.Wood), Ui.Center, new Vector2(0, 22), 100);
                Ui.Label(trading.Face.rectTransform, "Trading", 32, Theme.White, Ui.Bottom, new Vector2(0, 16), new Vector2(170, 44));
                var chips = new List<RectTransform>();
                for (int i = 0; i < produce.Count && i < 9; i++) // every crop, 3 in a row
                    chips.Add(Ui.RewardChip(inside, new Reward("Produce", produce[i].amount, produce[i].crop), Ui.Top, new Vector2(-300 + (i % 3) * 195, y - (i / 3) * 84), 70));
                StartCoroutine(FlyProduce(chips, trading.Root));
                y -= Mathf.CeilToInt(Mathf.Min(9, produce.Count) / 3f) * 84;
            }
            else if (sim.Produce.Count > 0 && r.ProduceKeptPercent <= 0f)
                Ui.Ink(inside, "Knocked out: this game's produce is lost.", 34, Ui.Top, new Vector2(0, y), new Vector2(760, 50));

            float by = 120;
            Ui.Button(inside, r.BonusEarned && r.Mode == RoundMode.Main ? "BONUS LEVEL" : "CONTINUE", ButtonStyle.Primary, Ui.Bottom, new Vector2(0, by + 160), new Vector2(620, 150), () => scene.Continue(r), 62);
            bool again = !(r.BonusEarned && r.Mode == RoundMode.Main) && r.Mode != RoundMode.Bonus;
            if (again)
            {
                int cost = sim.Setup.Event != null ? sim.Setup.Event.entryFuel : Svc.Config.balance.fuelPerRound;
                var b = Ui.Button(inside, cost > 0 ? $"Play again  ({cost} fuel)" : "Play again", ButtonStyle.Secondary, Ui.Bottom, new Vector2(0, by), new Vector2(560, 120), () => scene.PlayAgain(r), 44, "fuel");
            }
            if (sim.Setup.Event != null && sim.Setup.Event.doubleRewardAd && r.Rewards.Count > 0)
            {
                UButton dbl = null;
                dbl = Ui.Button(inside, "x2 rewards", ButtonStyle.Ad, Ui.Bottom, new Vector2(0, by + 330), new Vector2(460, 110), () =>
                {
                    Svc.Ads.ShowRewarded("event_double", ok =>
                    {
                        if (!ok) { Toast.Show("The ad didn't play."); return; }
                        foreach (var rw in r.Rewards) Svc.Currency.Grant(rw, "event_double");
                        dbl.Active = false;
                        Toast.Show("Rewards doubled!");
                    });
                }, 44, "ad");
            }
            StartCoroutine(Tween.PopIn(resultCard, 0.3f));
            Sfx.Play(r.Won || r.LevelPassed ? Sfx.Kind.Claim : Sfx.Kind.Tap, 0.7f);
        }

        private string Title(GameResult r)
        {
            switch (r.Mode)
            {
                case RoundMode.Bonus: return "Bonus";
                case RoundMode.Main: return "Level " + r.Level;
                default: return sim.Setup.Event != null ? sim.Setup.Event.name : r.Mode.ToString();
            }
        }

        private string Detail(GameResult r)
        {
            string how;
            switch (r.EndedBy)
            {
                case "100": how = "The map is yours!"; break;
                case "timer": how = "Time's up."; break;
                case "quit": how = "You left the game."; break;
                case "fell": how = "You fell behind the screen."; break;
                case "exit": how = $"Out of the maze in {r.Duration:0} s!"; break;
                case "finish": how = "You reached the finish!"; break;
                case "win": how = sim.Setup.Mode == RoundMode.TeamBattle ? "Your team won!" : "Last one standing!"; break;
                case "lose": how = "Your team was knocked out."; break;
                case "covered": how = r.Won ? "The map is full and your team owns more." : "The map is full and the other team owns more."; break;
                default: how = "You were knocked out."; break;
            }
            switch (r.Mode)
            {
                case RoundMode.Race: return $"{how}\nDistance {r.Distance:0} m   Best {Svc.Save.Data.raceBest:0} m" + (r.Won ? "" : $"   Goal {sim.Setup.Event.winDistance:0} m");
                case RoundMode.Maze: return $"{how}\nMaze {r.FinalShare:0}% done";
                case RoundMode.Survivor: return $"{how}\nRank {r.Rank}   Kills {r.Kills}";
                case RoundMode.Tournament: return $"{how}\nKills {r.Kills}, in the tournament {r.TournamentKills}   Rank {r.Rank}";
                case RoundMode.TeamBattle: return $"{how}\nYour team owns {r.FinalShare:0}%   Kills {r.Kills}";
                default: return $"{how}\nBest land {r.BestShare:0.0}%   Kills {r.Kills}";
            }
        }

        private IEnumerator FillBar(RectTransform bar, float from, float to)
        {
            Ui.SetBar(bar, from);
            yield return new WaitForSecondsRealtime(0.4f);
            for (float t = 0; t < 0.8f; t += Time.unscaledDeltaTime)
            {
                if (bar == null) yield break;
                Ui.SetBar(bar, Mathf.Lerp(from, to, t / 0.8f));
                yield return null;
            }
            if (bar != null) Ui.SetBar(bar, to);
        }

        private IEnumerator FlyProduce(List<RectTransform> chips, RectTransform crate)
        {
            yield return new WaitForSecondsRealtime(0.9f);
            foreach (var c in chips)
            {
                if (c == null || crate == null) yield break;
                var icon = c.GetComponentInChildren<Image>();
                var copy = Instantiate(icon.gameObject, resultCard).GetComponent<RectTransform>();
                StartCoroutine(Tween.Fly(copy, icon.transform.position, crate.position, 0.6f, () => { if (crate != null) StartCoroutine(Tween.Punch(crate, 1f, 0.2f)); Sfx.Play(Sfx.Kind.Coin, 0.5f); }));
                yield return new WaitForSecondsRealtime(0.15f);
            }
        }
    }
}
