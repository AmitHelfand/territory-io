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
        private const float TrackH = 600f, HeaderH = 520f;
        private const int NextShown = 3;

        private RectTransform body, next, goldCorner, levelBar;
        private Text levelText, nextLevelText, barText;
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
            CountdownView.On(Ui.Label(card, "", 34, Theme.Cream, new Vector2(0, 1), new Vector2(130, -98), new Vector2(W - 380, 48), TextAnchor.MiddleLeft), () => S.TimeLeft,
                l => (S.EndingSoon ? "<color=#FFD0C8>" : "") + "Season ends in " + TimeService.Format(l) + (S.EndingSoon ? "</color>" : ""));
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
            Svc.Season.OnGraceChanged += Redraw;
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
            Svc.Season.OnGraceChanged -= Redraw;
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

        private static void Upgrade() => Svc.Nav.GoldPass();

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

            trackContent = null;
            Empty(body);
            var face = Ui.Image(body, "Face", Theme.Cream, Icons.Rounded);
            Ui.Stretch(face.rectTransform, 4f);
            float y = -24;
            if (!online) y = Strip(y, "You're offline: missions still count, claiming is off until you're back online.");
            if (endingSoon) y = Strip(y, $"The season ends soon! Your {Svc.Season.CurrencyName} and level reset" + (Svc.Season.Unclaimed == SeasonService.AtEnd.Lost ? ", unclaimed rewards are lost." : "."));
            if (Svc.Season.GraceCount > 0) y = GraceStrip(y);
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

        /// <summary>Rewards left from the last season, while their grace days run (back office unclaimedAtEnd = grace).</summary>
        private float GraceStrip(float y)
        {
            var s = Ui.Box(body, "Grace", Ui.Top, new Vector2(0, y), new Vector2(W - 40, 92), online ? Theme.Grass : Theme.Disabled, 4f, true);
            CountdownView.On(Ui.Label(s, "", 32, Theme.White, Ui.Center, Vector2.zero, new Vector2(W - 70, 86)), () => Svc.Season.GraceLeft,
                l => $"Collect {Rewards(Svc.Season.GraceCount)} from last season  ({TimeService.Format(l)} left)");
            Ui.Tappable(s, () =>
            {
                if (!CanClaimNow()) return;
                int n = Svc.Season.ClaimGrace();
                if (n == 0) return;
                Sfx.Play(Sfx.Kind.Claim);
                Toast.Show($"{Rewards(n)} claimed");
            });
            return y - 106;
        }

        private static string Rewards(int n) => $"{n} {(n == 1 ? "reward" : "rewards")}";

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
                RewardView.Small(box, def.free, false, new Vector2(-w * 0.25f + 4, 10), w * 0.5f - 20);
                RewardView.Small(box, def.gold, true, new Vector2(w * 0.25f - 4, 10), w * 0.5f - 20);
            }
        }

        // ------------------------------------------------------------------ missions
        private static void MissionTimer(Text t, string before) => CountdownView.On(t, () => Svc.Missions.UntilReset, l => before + TimeService.Format(l));

        private void Missions(float y)
        {
            var M = Svc.Missions;
            if (M.AllClaimed || M.Today.Count == 0)
            {
                Ui.Icon(body, Icons.Get("timer", Theme.Season), Ui.Top, new Vector2(0, y - 90), 200);
                MissionTimer(Ui.Ink(body, "", 48, Ui.Top, new Vector2(0, y - 310), new Vector2(W - 80, 160), TextAnchor.MiddleCenter, false), "All done for today!\nNew missions in ");
                return;
            }
            MissionTimer(Ui.Ink(body, "", 34, Ui.Top, new Vector2(0, y), new Vector2(W - 80, 50)), "New missions in ");
            y -= 62;
            var list = Ui.ScrollList(body, Ui.Top, new Vector2(0, y), new Vector2(W - 20, bodyH + y - 16), 20, out _);
            foreach (var mission in M.Today)
            {
                var m = mission;
                M.MarkShown(m);
                Action reroll = null;
                if (M.RerollEnabled) reroll = () => M.Reroll(m, ok => { if (!ok) Toast.Show("The ad didn't play."); });
                MissionView.Create(Ui.Row(list, W - 40, 220, "Mission_" + m.type), m, online, () =>
                {
                    if (CanClaimNow() && Svc.Missions.Claim(m)) Sfx.Play(Sfx.Kind.Claim);
                }, reroll);
            }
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

            var content = Ui.ScrollList(body, new Vector2(1, 1), new Vector2(-12, y), new Vector2(W - labels - 26, TrackH + 20), LevelNodeView.Gap, out var scroll, true);
            trackContent = content;
            for (int l = 0; l <= S.LevelCount; l++)
                LevelNodeView.Create(content, l, TrackH, online, (level, gold) => { if (CanClaimNow() && Svc.Season.Claim(level, gold)) Sfx.Play(Sfx.Kind.Claim); }, Upgrade);
            var end = Ui.Row(content, 220, TrackH, "Endless");
            var endBox = Ui.Box(end, "End", Ui.Center, Vector2.zero, new Vector2(210, TrackH - 40), Theme.Disabled, 4f);
            Ui.Label(endBox, S.Endless.Label, 34, Theme.White, Ui.Center, Vector2.zero, new Vector2(190, 400));
            if (keep.HasValue) content.anchoredPosition = keep.Value;
            else StartCoroutine(ScrollToCurrent(scroll, content));

            float left = bodyH + y - TrackH - 20; // room under the track
            bool can = S.TrackClaimable;
            float bw = S.GoldOwned ? 0 : W * 0.25f;
            var claimAll = Ui.Button(body, "Claim all", can && online ? ButtonStyle.Primary : ButtonStyle.Disabled, Ui.Bottom, new Vector2(-bw, Mathf.Max(20, left * 0.5f - 65)), new Vector2(W * 0.5f - 40, 130), () =>
            {
                if (!Svc.Season.TrackClaimable) { Toast.Show("Nothing to claim yet"); return; }
                if (!CanClaimNow()) return;
                int n = Svc.Season.ClaimAll();
                Sfx.Play(Sfx.Kind.Claim);
                Toast.Show($"{n} reward{(n == 1 ? "" : "s")} claimed");
            }, 50);
            claimAll.Root.name = "ClaimAll";
            if (!S.GoldOwned)
                Ui.Button(body, "Unlock gold", ButtonStyle.Premium, Ui.Bottom, new Vector2(bw, Mathf.Max(20, left * 0.5f - 65)), new Vector2(W * 0.5f - 40, 130), Upgrade, 46, "lock").Root.name = "Unlock";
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
            float x = Svc.Season.Level <= 1 ? 0f : LevelNodeView.StartWidth + LevelNodeView.Gap + (Svc.Season.Level - 2) * (LevelNodeView.Width + LevelNodeView.Gap);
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
            if (Svc.Season.GraceCount > 0) lost = $"\n\n{Rewards(Svc.Season.GraceCount)} from it can still be collected here, for {TimeService.Format(Svc.Season.GraceLeft)}.";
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
