using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace TerritoryIO.V2
{
    /// <summary>
    /// The Season Pass screen (PRD Season Pass). Always on top: season name, countdown, gold pass button, the
    /// current level, the bar to the next one and the next few rewards. Below, two tabs: Daily Missions
    /// (description, progress bar, reward, Claim) and Rewards (a horizontal track, free row on top, gold row
    /// below with locks, the current level highlighted, room for the endless loop at the end).
    /// UI only: every rule lives in SeasonService and MissionService.
    /// </summary>
    public class SeasonPassScreen : Screen2
    {
        private const float NodeW = 200f, Gap = 16f, StartW = 130f, TrackH = 600f, HeaderH = 520f;
        private const int NextShown = 3;

        private RectTransform body, next, goldCorner, levelBar;
        private Text timer, levelText, nextLevelText, barText, missionTimer;
        private RectTransform trackContent;
        private UButton tabMissions, tabTrack;
        private float W, bodyH, shown = -1f;
        private bool missionsTab = true, dirty, online, endingSoon;

        public void Init()
        {
            MakeCanvas(100);
            Ui.ScreenBackground(canvas.transform).transform.SetAsFirstSibling(); // the whole screen, also behind a notch
            Vector2 room = Ui.SafeSize();
            var size = new Vector2(Mathf.Min(1040, room.x - 24), Mathf.Min(1960, room.y - 60));
            W = size.x - 60;
            card = Ui.Box(safe, "Screen", Ui.Center, Vector2.zero, size, Theme.Wood);
            var S = Svc.Season;

            Ui.BackButton(card, Close);
            Ui.Label(card, S.Name, 60, Theme.White, new Vector2(0, 1), new Vector2(130, -22), new Vector2(W - 380, 80), TextAnchor.MiddleLeft);
            timer = Ui.Label(card, "", 34, Theme.Cream, new Vector2(0, 1), new Vector2(130, -98), new Vector2(W - 380, 48), TextAnchor.MiddleLeft);
            goldCorner = Holder(card, "GoldCorner", new Vector2(1, 1), new Vector2(-30, -30), new Vector2(270, 110));

            var panel = Ui.Box(card, "Level", Ui.Top, new Vector2(0, -165), new Vector2(W, 330), Theme.Cream, 4f);
            levelText = Badge(panel, new Vector2(0, 1), new Vector2(24, -24), Theme.Wheat);
            nextLevelText = Badge(panel, new Vector2(1, 1), new Vector2(-24, -24), Theme.Season);
            levelBar = Ui.Bar(panel, Ui.Top, new Vector2(0, -36), new Vector2(W - 300, 60), Theme.Season);
            barText = Ui.Label(levelBar.parent, "", 34, Theme.White, Ui.Center, Vector2.zero, new Vector2(W - 310, 60));
            next = Holder(panel, "Next", Ui.Bottom, new Vector2(0, 16), new Vector2(W - 40, 170));

            tabMissions = Ui.Button(card, "Daily Missions", ButtonStyle.Primary, Ui.Top, new Vector2(-W * 0.25f, -HeaderH + 10), new Vector2(W * 0.5f - 10, 100), () => Show(true), 42);
            tabTrack = Ui.Button(card, "Rewards", ButtonStyle.Secondary, Ui.Top, new Vector2(W * 0.25f, -HeaderH + 10), new Vector2(W * 0.5f - 10, 100), () => Show(false), 42);

            bodyH = size.y - HeaderH - 130;
            body = Ui.Box(card, "Body", Ui.Bottom, new Vector2(0, 28), new Vector2(W, bodyH), Theme.Cream, 4f);

            Svc.Missions.OnMissionsRefreshed += Redraw;
            Svc.Missions.OnMissionProgress += MissionChanged;
            Svc.Missions.OnMissionCompleted += MissionChanged;
            Svc.Season.OnSeasonCurrencyChanged += PointsChanged;
            Svc.Season.OnRewardClaimed += OnClaimed;
            Svc.Season.OnGoldPassUnlocked += Redraw;
            Svc.Season.OnSeasonEnded += SeasonEnded;
            Svc.Analytics.Log("season_pass_opened", "level", S.Level, "gold", S.GoldOwned);
            Toast.Drop = HeaderH + 10; // over the tabs: the level bar must stay visible while it fills
            Show(true);
            Open();
            if (!Svc.Save.Data.seasonIntroSeen) Intro();
            else TellSeasonEnded();
        }

        private void OnDestroy()
        {
            Toast.Drop = Toast.NormalDrop;
            if (!Svc.Ready) return;
            Svc.Missions.OnMissionsRefreshed -= Redraw;
            Svc.Missions.OnMissionProgress -= MissionChanged;
            Svc.Missions.OnMissionCompleted -= MissionChanged;
            Svc.Season.OnSeasonCurrencyChanged -= PointsChanged;
            Svc.Season.OnRewardClaimed -= OnClaimed;
            Svc.Season.OnGoldPassUnlocked -= Redraw;
            Svc.Season.OnSeasonEnded -= SeasonEnded;
        }

        private void OnClaimed(int level, bool gold) => Redraw();
        private void PointsChanged(int points) => Redraw();
        private void MissionChanged(MissionState m) => Redraw();
        private void SeasonEnded(int id) { shown = -1f; Redraw(); TellSeasonEnded(); }

        /// <summary>Redraws on the next frame, once, however many things changed in this one.</summary>
        private void Redraw() => dirty = true;

        private void Update()
        {
            var S = Svc.Season;
            if (dirty || online != Svc.Online.IsOnline || endingSoon != S.EndingSoon) Show(missionsTab);

            timer.text = (S.EndingSoon ? "<color=#FFD0C8>" : "") + "Season ends in " + TimeService.Format(S.TimeLeft) + (S.EndingSoon ? "</color>" : "");
            if (missionTimer != null) missionTimer.text = MissionTimer();

            // the bar runs up to its new place, through the levels on the way (PRD DM-5)
            float goal = S.Level + (S.Level >= S.LevelCount ? 0f : S.ProgressToNext(out _, out _));
            shown = shown < 0f ? goal : Mathf.MoveTowards(shown, goal, Mathf.Max(0.8f, Mathf.Abs(goal - shown) * 3f) * Time.unscaledDeltaTime);
            bool arrived = Mathf.Approximately(shown, goal);
            int level = arrived ? S.Level : Mathf.FloorToInt(shown);
            bool top = level >= S.LevelCount;
            levelText.text = level.ToString();
            nextLevelText.text = top ? "MAX" : (level + 1).ToString();
            Ui.SetBar(levelBar, top ? 1f : arrived ? goal - S.Level : shown - level);
            S.ProgressToNext(out int have, out int need);
            barText.text = top ? "All levels reached!" : arrived ? $"{have}/{need} {S.CurrencyName}" : "";
        }

        // ------------------------------------------------------------------ small builders
        private static RectTransform Holder(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
            => Ui.Rect(new GameObject(name, typeof(RectTransform)), parent, anchor, pos, size);

        private static Text Badge(RectTransform panel, Vector2 anchor, Vector2 pos, Color color)
        {
            var b = Ui.Box(panel, "Badge", anchor, pos, new Vector2(110, 84), color, 4f, true);
            var t = Ui.Label(b, "", 48, Theme.White, Ui.Center, Vector2.zero, new Vector2(104, 80));
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 24; t.resizeTextMaxSize = 48;
            return t;
        }

        private static void Tappable(RectTransform box, Action onTap)
        {
            var img = box.GetComponent<Image>();
            img.raycastTarget = true;
            var b = box.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => { Sfx.Play(Sfx.Kind.Tap); onTap(); });
            box.gameObject.AddComponent<PressPunch>();
        }

        private static void Upgrade() => Create<GoldPassPopup>().Init();

        /// <summary>PRD 9: offline the last known state is shown and claims are off, with an explanation.</summary>
        private static bool CanClaimNow()
        {
            if (Svc.Online.IsOnline) return true;
            Toast.Show("You're offline: claim it when you're back online.");
            return false;
        }

        // ------------------------------------------------------------------ drawing
        private void Show(bool missions)
        {
            Vector2? keep = !missions && !missionsTab && trackContent != null ? trackContent.anchoredPosition : (Vector2?)null;
            missionsTab = missions;
            dirty = false;
            online = Svc.Online.IsOnline;
            endingSoon = Svc.Season.EndingSoon;
            tabMissions.SetStyle(missions ? ButtonStyle.Primary : ButtonStyle.Wood);
            tabTrack.SetStyle(missions ? ButtonStyle.Wood : ButtonStyle.Primary);
            GoldCorner();
            NextRewards();

            missionTimer = null;
            trackContent = null;
            Empty(body);
            var face = Ui.Image(body, "Face", Theme.Cream, Icons.Rounded);
            Ui.Stretch(face.rectTransform, 4f);
            float y = -24;
            if (!online) y = Strip(y, "You're offline: missions still count, claiming is off until you're back online.");
            if (endingSoon) y = Strip(y, $"The season ends soon! Your {Svc.Season.CurrencyName} and level reset" + (Svc.Season.LosesUnclaimed ? ", unclaimed rewards are lost." : "."));
            if (missions) Missions(y); else Track(y, keep);
        }

        /// <summary>Hides the old children now, they are destroyed at the end of the frame.</summary>
        private static void Empty(Transform t)
        {
            foreach (Transform c in t) c.gameObject.SetActive(false);
            Ui.Clear(t);
        }

        private float Strip(float y, string text)
        {
            var s = Ui.Box(body, "Strip", Ui.Top, new Vector2(0, y), new Vector2(W - 40, 92), Theme.BarnRed, 4f, true);
            Ui.Label(s, text, 30, Theme.White, Ui.Center, Vector2.zero, new Vector2(W - 70, 86));
            return y - 106;
        }

        private void GoldCorner()
        {
            Empty(goldCorner);
            if (Svc.Season.GoldOwned)
            {
                var box = Ui.Box(goldCorner, "Owned", Ui.Center, Vector2.zero, new Vector2(270, 100), Theme.Hex("#F9D349"), 4f);
                Ui.Icon(box, Icons.Get("pass", Theme.Wheat), new Vector2(0, 0.5f), new Vector2(14, 0), 76);
                Ui.Label(box, "GOLD", 46, Theme.White, new Vector2(1, 0.5f), new Vector2(-14, 0), new Vector2(166, 80));
            }
            else Ui.Button(goldCorner, "Get Gold", ButtonStyle.Premium, Ui.Center, Vector2.zero, new Vector2(270, 110), Upgrade, 40, "pass");
        }

        /// <summary>PRD PB-1: the next few rewards, on both tabs.</summary>
        private void NextRewards()
        {
            Empty(next);
            var S = Svc.Season;
            int first = S.Level + 1, n = Mathf.Min(NextShown, S.LevelCount - S.Level);
            if (n <= 0)
            {
                Ui.Ink(next, S.Endless.Label, 40, Ui.Center, Vector2.zero, next.sizeDelta, TextAnchor.MiddleCenter, false);
                return;
            }
            float w = (next.sizeDelta.x - 16 * (NextShown - 1)) / NextShown;
            for (int i = 0; i < n; i++)
            {
                int level = first + i;
                var def = S.LevelDef(level);
                var box = Ui.Box(next, "Next" + level, new Vector2(0, 0.5f), new Vector2(i * (w + 16), 0), new Vector2(w, 166), i == 0 ? Theme.Hex("#D5EFEB") : Theme.Hex("#FFFBEF"), 4f, true);
                Ui.Ink(box, i == 0 ? "Next: level " + level : "Level " + level, 28, Ui.Top, new Vector2(0, -8), new Vector2(w - 10, 40), TextAnchor.MiddleCenter, false);
                NextHalf(box, def.free, false, w);
                NextHalf(box, def.gold, true, w);
            }
        }

        private static void NextHalf(RectTransform box, Reward r, bool gold, float w)
        {
            float x = gold ? w * 0.25f - 4 : -w * 0.25f + 4;
            var cell = Ui.Box(box, gold ? "Gold" : "Free", Ui.Bottom, new Vector2(x, 10), new Vector2(w * 0.5f - 20, 104), gold ? Theme.Hex("#FBE7A1") : Theme.Hex("#E3F5D3"), 3f, true);
            Ui.Icon(cell, Icons.ForReward(r), Ui.Top, new Vector2(0, -6), 58);
            Ui.Ink(cell, "x" + Fmt.Num(r.amount), 28, Ui.Bottom, new Vector2(0, 4), new Vector2(w * 0.5f - 24, 36), TextAnchor.MiddleCenter, false);
            if (gold && !Svc.Season.GoldOwned) Ui.Icon(cell, Icons.Get("lock", Theme.Wood), new Vector2(1, 1), new Vector2(4, 4), 40);
        }

        // ------------------------------------------------------------------ missions
        private static string MissionTimer() => (Svc.Missions.AllClaimed ? "All done for today!\nNew missions in " : "New missions in ") + TimeService.Format(Svc.Missions.UntilReset);

        private void Missions(float y)
        {
            var M = Svc.Missions;
            if (M.AllClaimed || M.Today.Count == 0)
            {
                Ui.Icon(body, Icons.Get("timer", Theme.Season), Ui.Top, new Vector2(0, y - 90), 200);
                missionTimer = Ui.Ink(body, MissionTimer(), 48, Ui.Top, new Vector2(0, y - 310), new Vector2(W - 80, 160), TextAnchor.MiddleCenter, false);
                return;
            }
            missionTimer = Ui.Ink(body, MissionTimer(), 34, Ui.Top, new Vector2(0, y), new Vector2(W - 80, 50));
            y -= 62;
            var list = Ui.ScrollList(body, Ui.Top, new Vector2(0, y), new Vector2(W - 20, bodyH + y - 16), 20, out _);
            foreach (var m in M.Today) MissionRow(Ui.Row(list, W - 40, 220, "Mission_" + m.type), m);
        }

        private void MissionRow(RectTransform holder, MissionState m)
        {
            var M = Svc.Missions;
            M.MarkShown(m);
            float w = holder.sizeDelta.x, textW = w - 170 - 250;
            var state = (MissionStatus)m.state;
            var row = Ui.Box(holder, "Box", Ui.Center, Vector2.zero, holder.sizeDelta, state == MissionStatus.Claimed ? Theme.Hex("#E3F5D3") : Theme.Hex("#FFFBEF"), 4f);
            bool farm = m.category == "farming";
            string icon = m.category == "combat" ? "skull" : m.category == "territory" ? "flag" : farm ? "crop_dot" : "star";
            Ui.Icon(row, Icons.Get(icon, farm ? Theme.Hex("#F5D547") : Theme.Hex("#4DA6F5")), new Vector2(0, 0.5f), new Vector2(26, 0), 116);
            var text = Ui.Ink(row, m.text, 38, new Vector2(0, 1), new Vector2(165, -20), new Vector2(textW, 100), TextAnchor.MiddleLeft, false);
            text.resizeTextForBestFit = true; text.resizeTextMinSize = 26; text.resizeTextMaxSize = 38;
            var bar = Ui.Bar(row, new Vector2(0, 0), new Vector2(165, 32), new Vector2(textW, 48), Theme.Grass);
            Ui.SetBar(bar, (float)m.progress / Mathf.Max(1, m.target));
            Ui.Label(bar.parent, $"{m.progress}/{m.target}", 30, Theme.White, Ui.Center, Vector2.zero, new Vector2(300, 46));

            var corner = new Vector2(1, 0);
            Ui.RewardChip(row, new Reward("SeasonPoints", m.reward), new Vector2(1, 1), new Vector2(-40, -18), 68);
            if (state == MissionStatus.Completed)
            {
                var b = Ui.Button(row, "CLAIM", online ? ButtonStyle.Primary : ButtonStyle.Disabled, corner, new Vector2(-24, 20), new Vector2(220, 100), () =>
                {
                    if (CanClaimNow() && Svc.Missions.Claim(m)) Sfx.Play(Sfx.Kind.Claim);
                }, 44);
                if (online) b.Root.gameObject.AddComponent<Wiggle>().Amount = 3f;
            }
            else if (state == MissionStatus.Claimed)
                Ui.Label(row, "DONE", 42, Theme.GrassDark, corner, new Vector2(-24, 24), new Vector2(220, 80), TextAnchor.MiddleCenter, false, false);
            else if (M.RerollEnabled)
                Ui.Button(row, "Swap", ButtonStyle.Ad, corner, new Vector2(-24, 20), new Vector2(220, 96), () => M.Reroll(m, ok => { if (!ok) Toast.Show("The ad didn't play."); }), 36, "ad");
        }

        // ------------------------------------------------------------------ progression track
        private void Track(float y, Vector2? keep)
        {
            var S = Svc.Season;
            Ui.Ink(body, S.AutoFree ? "Free rewards arrive by themselves. Tap gold to claim." : "Tap a reward to claim it.",
                30, Ui.Top, new Vector2(0, y), new Vector2(W - 60, 44));
            y -= 56;
            const float labels = 120f;
            Ui.Label(body, "FREE", 40, Theme.GrassDark, new Vector2(0, 1), new Vector2(10, y - 110), new Vector2(labels, 60), TextAnchor.MiddleCenter, false, false);
            Ui.Label(body, "GOLD", 40, Theme.Hex("#C98500"), new Vector2(0, 1), new Vector2(10, y - TrackH + 170), new Vector2(labels, 60), TextAnchor.MiddleCenter, false, false);

            var content = Ui.ScrollList(body, new Vector2(1, 1), new Vector2(-12, y), new Vector2(W - labels - 26, TrackH + 20), Gap, out var scroll, true);
            trackContent = content;
            Node(content, 0);
            for (int l = 1; l <= S.LevelCount; l++) Node(content, l);
            var end = Ui.Row(content, 220, TrackH, "Endless");
            var endBox = Ui.Box(end, "End", Ui.Center, Vector2.zero, new Vector2(210, TrackH - 40), Theme.Disabled, 4f);
            Ui.Label(endBox, S.Endless.Label, 34, Theme.White, Ui.Center, Vector2.zero, new Vector2(190, 400));
            if (keep.HasValue) content.anchoredPosition = keep.Value;
            else StartCoroutine(ScrollToCurrent(scroll, content));

            float left = bodyH + y - TrackH - 20; // room under the track
            bool can = S.AnyClaimable;
            float bw = S.GoldOwned ? 0 : W * 0.25f;
            var claimAll = Ui.Button(body, "Claim all", can && online ? ButtonStyle.Primary : ButtonStyle.Disabled, Ui.Bottom, new Vector2(-bw, Mathf.Max(20, left * 0.5f - 65)), new Vector2(W * 0.5f - 40, 130), () =>
            {
                if (!Svc.Season.AnyClaimable) { Toast.Show("Nothing to claim yet"); return; }
                if (!CanClaimNow()) return;
                int n = Svc.Season.ClaimAll();
                Sfx.Play(Sfx.Kind.Claim);
                Toast.Show($"{n} reward{(n == 1 ? "" : "s")} claimed");
            }, 50);
            claimAll.Root.name = "ClaimAll";
            if (!S.GoldOwned)
                Ui.Button(body, "Unlock gold", ButtonStyle.Premium, Ui.Bottom, new Vector2(bw, Mathf.Max(20, left * 0.5f - 65)), new Vector2(W * 0.5f - 40, 130), Upgrade, 46, "lock").Root.name = "Unlock";
        }

        /// <summary>One level of the track (0 = the start sign): a badge on the progress line, the free reward above, the gold one below.</summary>
        private void Node(RectTransform content, int level)
        {
            var S = Svc.Season;
            bool start = level == 0, reached = level <= S.Level, current = level == S.Level;
            float w = start ? StartW : NodeW, half = (w + Gap) * 0.5f;
            var col = Ui.Row(content, w, TrackH, "Level" + level);

            // the line: the left half ends the way from the level before, the right half starts the way to the next one
            float toNext = S.Level >= S.LevelCount ? 0f : S.ProgressToNext(out _, out _);
            if (!start) Line(col, -half, half, reached ? 1f : level == S.Level + 1 ? Mathf.Clamp01(toNext * 2f - 1f) : 0f);
            if (level < S.LevelCount) Line(col, 0, half, level < S.Level ? 1f : current ? Mathf.Clamp01(toNext * 2f) : 0f);

            var badge = Ui.Box(col, current ? "Current" : "Badge", Ui.Center, Vector2.zero, current ? new Vector2(128, 96) : new Vector2(100, 72), current ? Theme.Wheat : reached ? Theme.Season : Theme.Disabled, current ? 6f : 4f, true);
            Ui.Label(badge, start ? "Start" : level.ToString(), start ? 34 : current ? 54 : 42, Theme.White, Ui.Center, Vector2.zero, new Vector2(128, 80));
            if (start) return;
            var def = S.LevelDef(level);
            Cell(col, def.free, level, false, new Vector2(0, 172));
            Cell(col, def.gold, level, true, new Vector2(0, -172));
        }

        private static void Line(RectTransform col, float x, float width, float fill)
        {
            for (int i = 0; i < 2; i++)
            {
                float w = i == 0 ? width : width * fill;
                if (w < 1f) continue;
                var img = Ui.Image(col, i == 0 ? "Line" : "LineFill", i == 0 ? Theme.WoodDark : Theme.Season, Icons.White);
                var rt = Ui.Rect(img.gameObject, col, Ui.Center, new Vector2(x, 0), new Vector2(w, i == 0 ? 26 : 16));
                rt.pivot = new Vector2(0, 0.5f);
                rt.anchoredPosition = new Vector2(x, 0);
            }
        }

        private void Cell(RectTransform col, Reward r, int level, bool gold, Vector2 pos)
        {
            var S = Svc.Season;
            bool claimed = S.Claimed(level, gold), can = S.CanClaim(level, gold), locked = gold && !S.GoldOwned;
            var box = Ui.Box(col, (gold ? "Gold" : "Free") + level, Ui.Center, pos, new Vector2(184, 216), claimed ? Theme.Hex("#CFE8B8") : gold ? Theme.Hex("#FBE7A1") : Theme.Hex("#E3F5D3"), 4f);
            Ui.Icon(box, Icons.ForReward(r), Ui.Top, new Vector2(0, -14), 100);
            Ui.Ink(box, "x" + Fmt.Num(r.amount), 36, Ui.Top, new Vector2(0, -114), new Vector2(170, 46), TextAnchor.MiddleCenter, false);
            if (claimed) Ui.Label(box, "DONE", 34, Theme.GrassDark, Ui.Bottom, new Vector2(0, 8), new Vector2(170, 46), TextAnchor.MiddleCenter, false, false);
            else if (locked)
            {
                Ui.Icon(box, Icons.Get("lock", Theme.Wood), new Vector2(1, 1), new Vector2(-6, -6), 58);
                Tappable(box, Upgrade);
            }
            else if (can)
            {
                var tag = Ui.Box(box, "Claim", Ui.Bottom, new Vector2(0, 8), new Vector2(160, 50), online ? Theme.Grass : Theme.Disabled, 4f, true);
                Ui.Label(tag, "CLAIM", 30, Theme.White, Ui.Center, Vector2.zero, new Vector2(156, 46));
                Tappable(box, () => { if (CanClaimNow() && Svc.Season.Claim(level, gold)) Sfx.Play(Sfx.Kind.Claim); });
                if (online) box.gameObject.AddComponent<Wiggle>().Amount = 2f;
            }
        }

        /// <summary>Opens the track with one level before the current one at the left edge, so the next rewards are in view.</summary>
        private IEnumerator ScrollToCurrent(ScrollRect scroll, RectTransform content)
        {
            yield return null;
            yield return null;
            if (scroll == null) yield break; // redrawn meanwhile
            Canvas.ForceUpdateCanvases();
            float w = content.rect.width, view = scroll.viewport.rect.width;
            if (w <= view) yield break;
            float x = Svc.Season.Level <= 1 ? 0f : StartW + Gap + (Svc.Season.Level - 2) * (NodeW + Gap);
            scroll.horizontalNormalizedPosition = Mathf.Clamp01(x / (w - view));
        }

        // ------------------------------------------------------------------ messages
        private void Intro()
        {
            var S = Svc.Season;
            Message("Season Pass",
                $"1. Do your <b>daily missions</b>. Each one gives {S.CurrencyName}.\n\n" +
                $"2. {S.CurrencyName} fill the <b>bar</b>. Every level you reach gives a free reward.\n\n" +
                "3. The <b>Gold Pass</b> adds a gold reward to every level, also to levels you already reached.\n\n" +
                $"When the season ends, {S.CurrencyName} and levels start again.", "GOT IT", () => Svc.Save.Data.seasonIntroSeen = true);
        }

        /// <summary>PRD 9: the season ended, maybe while the game was closed. Said once.</summary>
        private void TellSeasonEnded()
        {
            var D = Svc.Save.Data;
            if (D.endedLevel < 0) return;
            string lost = D.endedLost > 0 ? $"\n\n{D.endedLost} unclaimed {(D.endedLost == 1 ? "reward was" : "rewards were")} lost. Next time, claim them before the timer runs out." : "";
            Message("New season!", $"The last season is over. You reached <b>level {D.endedLevel}</b>.{lost}\n\nA new season starts now, with new rewards from level 1.", "LET'S GO", () => { D.endedLevel = -1; D.endedLost = 0; });
        }

        private void Message(string title, string text, string button, Action onOk)
        {
            var holder = new GameObject("Message", typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(canvas.transform, false);
            Ui.Stretch(holder);
            Ui.Dim(holder, null);
            var p = Ui.Panel(holder, title, new Vector2(860, 960), null, out var inside);
            Ui.Ink(inside, text, 38, Ui.Top, new Vector2(0, -80), new Vector2(700, 580), TextAnchor.MiddleLeft);
            Ui.Button(inside, button, ButtonStyle.Primary, Ui.Bottom, new Vector2(0, 40), new Vector2(420, 130), () =>
            {
                onOk();
                Svc.Save.MarkDirty();
                Destroy(holder.gameObject);
            }, 56);
            StartCoroutine(Tween.PopIn(p));
        }
    }
}
