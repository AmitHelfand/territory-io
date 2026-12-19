using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace TerritoryIO.V2
{
    /// <summary>
    /// The Season Pass screen (PRD Season Pass): header with the season name, countdown and gold pass button,
    /// two tabs: Daily Missions (progress bars, Claim) and Progression (a horizontal track, free row on top,
    /// gold row below with locks, current level highlighted, Claim all, the endless loop placeholder at the end).
    /// </summary>
    public class SeasonPassScreen : Screen2
    {
        private RectTransform body;
        private Text timer, levelText;
        private RectTransform levelBar;
        private bool missionsTab = true;
        private UButton tabMissions, tabTrack;

        public void Init()
        {
            MakeCanvas(100);
            var bg = Ui.Image(safe, "Bg", Theme.Sky, Icons.White);
            Ui.Stretch(bg.rectTransform);
            bg.raycastTarget = true;
            card = Ui.Box(safe, "Screen", Ui.Center, Vector2.zero, new Vector2(1040, 1840), Theme.Wood);
            var S = Svc.Season;

            var back = Ui.IconButton(card, "back", ButtonStyle.Secondary, new Vector2(0, 1), new Vector2(80, -80), 110, Close);
            Ui.Label(card, S.Name, 64, Theme.White, Ui.Top, new Vector2(40, -70), new Vector2(640, 90));
            timer = Ui.Label(card, "", 34, Theme.Cream, Ui.Top, new Vector2(40, -135), new Vector2(640, 50));

            if (S.GoldOwned)
                Ui.Label(card, "GOLD", 46, Theme.Wheat, new Vector2(1, 1), new Vector2(-150, -90), new Vector2(240, 80));
            else
                Ui.Button(card, "Gold Pass", ButtonStyle.Premium, new Vector2(1, 1), new Vector2(-150, -90), new Vector2(250, 100), () => { Svc.Analytics.Log("gold_pass_viewed", "source", "season_pass"); LobbyScene.Instance?.OpenStore("pass"); Close(); }, 40, "pass");

            var lvl = Ui.Box(card, "Level", Ui.Top, new Vector2(0, -230), new Vector2(960, 110), Theme.Cream, 4f);
            levelText = Ui.Ink(lvl, "", 40, new Vector2(0, 0.5f), new Vector2(170, 0), new Vector2(300, 90), TextAnchor.MiddleCenter, false);
            levelBar = Ui.Bar(lvl, new Vector2(1, 0.5f), new Vector2(-330, 0), new Vector2(600, 50), Theme.Season);

            tabMissions = Ui.Button(card, "Daily Missions", ButtonStyle.Primary, Ui.Top, new Vector2(-245, -350), new Vector2(470, 100), () => Show(true), 42);
            tabTrack = Ui.Button(card, "Rewards", ButtonStyle.Secondary, Ui.Top, new Vector2(245, -350), new Vector2(470, 100), () => Show(false), 42);

            body = Ui.Box(card, "Body", Ui.Bottom, new Vector2(0, 30), new Vector2(980, 1380), Theme.Cream, 4f);
            body.pivot = new Vector2(0.5f, 0); body.anchoredPosition = new Vector2(0, 30);

            Svc.Missions.OnMissionsRefreshed += Redraw;
            Svc.Season.OnRewardClaimed += OnClaimed;
            Svc.Analytics.Log("season_pass_opened");
            Show(true);
            Open();
            if (!Svc.Save.Data.seasonIntroSeen) StartCoroutine(Intro());
        }

        private void OnDestroy()
        {
            if (!Svc.Ready) return;
            Svc.Missions.OnMissionsRefreshed -= Redraw;
            Svc.Season.OnRewardClaimed -= OnClaimed;
        }

        private void OnClaimed(int l, bool g) => Redraw();
        private void Redraw() { if (this != null) Show(missionsTab); }

        private void Update()
        {
            var S = Svc.Season;
            timer.text = (S.EndingSoon ? "<color=#D9473B>Season ends in " : "Season ends in ") + TimeService.Format(S.TimeLeft) + (S.EndingSoon ? "</color>" : "");
            float t = S.ProgressToNext(out int have, out int need);
            levelText.text = $"Level {S.Level}";
            Ui.SetBar(levelBar, t);
        }

        private void Show(bool missions)
        {
            missionsTab = missions;
            tabMissions.SetStyle(missions ? ButtonStyle.Primary : ButtonStyle.Wood);
            tabTrack.SetStyle(missions ? ButtonStyle.Wood : ButtonStyle.Primary);
            Ui.Clear(body);
            if (missions) Missions(); else Track();
        }

        // ------------------------------------------------------------------ missions
        private void Missions()
        {
            var M = Svc.Missions;
            Ui.Ink(body, $"Missions refresh in {TimeService.Format(M.UntilReset)}", 32, Ui.Top, new Vector2(0, -50), new Vector2(900, 50));
            float y = -130;
            if (M.AllClaimed)
            {
                Ui.Ink(body, "All done for today! New missions in " + TimeService.Format(M.UntilReset), 40, Ui.Top, new Vector2(0, y - 100), new Vector2(860, 120), TextAnchor.MiddleCenter, false);
                return;
            }
            foreach (var m in M.Today)
            {
                var row = Ui.Box(body, "Mission", Ui.Top, new Vector2(0, y - 110), new Vector2(920, 220), Theme.Hex("#FFFBEF"), 4f);
                string icon = m.category == "combat" ? "skull" : m.category == "territory" ? "flag" : m.category == "farming" ? "crop_dot" : "star";
                Ui.Icon(row, Icons.Get(icon, m.category == "farming" ? Theme.Hex("#F5D547") : Theme.Hex("#4DA6F5")), new Vector2(0, 0.5f), new Vector2(80, 0), 110);
                Ui.Ink(row, m.text, 38, new Vector2(0, 1), new Vector2(420, -50), new Vector2(540, 70), TextAnchor.MiddleLeft, false);
                var bar = Ui.Bar(row, new Vector2(0, 0), new Vector2(420, 60), new Vector2(520, 44), Theme.Grass);
                Ui.SetBar(bar, (float)m.progress / Mathf.Max(1, m.target));
                Ui.Label(bar.parent, $"{m.progress}/{m.target}", 28, Theme.White, Ui.Center, Vector2.zero, new Vector2(300, 44));
                Ui.RewardChip(row, new Reward("SeasonPoints", m.reward), new Vector2(1, 1), new Vector2(-140, -50), 60);
                var state = (MissionStatus)m.state;
                var mission = m;
                if (state == MissionStatus.Completed)
                {
                    var b = Ui.Button(row, "CLAIM", ButtonStyle.Primary, new Vector2(1, 0), new Vector2(-130, 65), new Vector2(220, 96), () => { if (Svc.Missions.Claim(mission)) { Sfx.Play(Sfx.Kind.Claim); Redraw(); } }, 44);
                    b.Root.gameObject.AddComponent<Wiggle>().Amount = 3f;
                }
                else if (state == MissionStatus.Claimed)
                    Ui.Label(row, "DONE", 40, Theme.GrassDark, new Vector2(1, 0), new Vector2(-130, 65), new Vector2(220, 80), TextAnchor.MiddleCenter, false, false);
                else if (M.RerollEnabled)
                    Ui.Button(row, "Swap", ButtonStyle.Ad, new Vector2(1, 0), new Vector2(-130, 65), new Vector2(220, 90), () => Svc.Missions.Reroll(mission, ok => { if (!ok) Toast.Show("The ad didn't play."); }), 36, "ad");
                y -= 245;
            }
        }

        // ------------------------------------------------------------------ progression track
        private void Track()
        {
            var S = Svc.Season;
            Ui.Ink(body, $"{S.CurrencyName} come only from daily missions.", 30, Ui.Top, new Vector2(0, -45), new Vector2(900, 50));
            Ui.Label(body, "FREE", 40, Theme.GrassDark, new Vector2(0, 1), new Vector2(90, -230), new Vector2(160, 60), TextAnchor.MiddleCenter, false, false);
            Ui.Label(body, "GOLD", 40, Theme.Hex("#E8A317"), new Vector2(0, 1), new Vector2(90, -560), new Vector2(160, 60), TextAnchor.MiddleCenter, false, false);

            var content = Ui.ScrollList(body, Ui.Top, new Vector2(80, -420), new Vector2(800, 640), 16, out var scroll, true);
            for (int l = 1; l <= S.LevelCount; l++) Node(content, l);
            var end = Ui.Row(content, 220, 600, "Endless");
            var endBox = Ui.Box(end, "End", Ui.Center, Vector2.zero, new Vector2(210, 560), Theme.Disabled, 4f);
            Ui.Label(endBox, S.Endless.Label, 34, Theme.White, Ui.Center, Vector2.zero, new Vector2(190, 400));
            StartCoroutine(ScrollToCurrent(scroll, content));

            var claimAll = Ui.Button(body, "Claim all", ButtonStyle.Primary, Ui.Bottom, new Vector2(0, 180), new Vector2(480, 130), () =>
            {
                int n = Svc.Season.ClaimAll();
                if (n > 0) { Sfx.Play(Sfx.Kind.Claim); Toast.Show($"{n} reward{(n == 1 ? "" : "s")} claimed"); } else Toast.Show("Nothing to claim yet");
                Redraw();
            }, 52);
            claimAll.SetEnabled(S.AnyClaimable, ButtonStyle.Primary);
            if (!S.GoldOwned)
                Ui.Button(body, "Unlock gold rewards", ButtonStyle.Premium, Ui.Bottom, new Vector2(0, 50), new Vector2(560, 100), () => { LobbyScene.Instance?.OpenStore("pass"); Close(); }, 40, "lock");
        }

        private void Node(RectTransform content, int level)
        {
            var S = Svc.Season;
            var def = S.LevelDef(level);
            bool reached = level <= S.Level, current = level == S.Level + 1;
            var col = Ui.Row(content, 200, 600, "Level" + level);
            var badge = Ui.Box(col, "Badge", Ui.Center, new Vector2(0, 0), new Vector2(110, 80), current ? Theme.Wheat : reached ? Theme.Season : Theme.Disabled, 4f, true);
            Ui.Label(badge, level.ToString(), 44, Theme.White, Ui.Center, Vector2.zero, new Vector2(110, 80));
            if (current) badge.gameObject.AddComponent<Wiggle>().Amount = 3f;
            Cell(col, def.free, level, false, new Vector2(0, 160));
            Cell(col, def.gold, level, true, new Vector2(0, -160));
        }

        private void Cell(RectTransform col, Reward r, int level, bool gold, Vector2 pos)
        {
            var S = Svc.Season;
            bool claimed = S.Claimed(level, gold), can = S.CanClaim(level, gold), locked = gold && !S.GoldOwned;
            var box = Ui.Box(col, gold ? "Gold" : "Free", Ui.Center, pos, new Vector2(180, 230), locked ? Theme.Disabled : gold ? Theme.Hex("#FBE7A1") : Theme.Hex("#E3F5D3"), 4f);
            Ui.Icon(box, Icons.ForReward(r), Ui.Center, new Vector2(0, 30), 100);
            Ui.Ink(box, "x" + Fmt.Num(r.amount), 36, Ui.Center, new Vector2(0, -50), new Vector2(170, 50), TextAnchor.MiddleCenter, false);
            if (locked) Ui.Icon(box, Icons.Get("lock", Theme.Wood), new Vector2(1, 1), new Vector2(-30, -30), 60);
            if (claimed) Ui.Label(box, "DONE", 40, Theme.GrassDark, Ui.Center, new Vector2(0, 30), new Vector2(120, 100), TextAnchor.MiddleCenter, false, false);
            if (can)
            {
                var b = box.gameObject.AddComponent<Button>();
                box.GetComponent<Image>().raycastTarget = true;
                b.onClick.AddListener(() => { if (Svc.Season.Claim(level, gold)) { Sfx.Play(Sfx.Kind.Claim); Redraw(); } });
                box.gameObject.AddComponent<Wiggle>().Amount = 3f;
                Ui.Label(box, "CLAIM", 30, Theme.White, Ui.Bottom, new Vector2(0, 30), new Vector2(170, 40));
            }
        }

        private IEnumerator ScrollToCurrent(ScrollRect scroll, RectTransform content)
        {
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
            float w = content.rect.width, view = ((RectTransform)scroll.viewport).rect.width;
            if (w <= view) yield break;
            float x = 16 + Mathf.Max(0, Svc.Season.Level - 1) * 216f;
            scroll.horizontalNormalizedPosition = Mathf.Clamp01(x / (w - view));
        }

        private IEnumerator Intro()
        {
            yield return new WaitForSecondsRealtime(0.3f);
            RectTransform inside;
            var holder = new GameObject("Intro", typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(safe, false); Ui.Stretch(holder);
            Ui.Dim(holder, null);
            var p = Ui.Panel(holder, "Season Pass", new Vector2(900, 1000), null, out inside);
            Ui.Ink(inside,
                "1. Do your <b>daily missions</b>. Each one gives " + Svc.Season.CurrencyName + ".\n\n" +
                "2. " + Svc.Season.CurrencyName + " fill the <b>bar</b>. Every level of the bar has a free reward.\n\n" +
                "3. The <b>Gold Pass</b> adds a gold reward on every level, also for levels you already reached.\n\n" +
                "Points reset when the season ends.", 38, Ui.Top, new Vector2(0, -330), new Vector2(760, 600), TextAnchor.UpperLeft);
            Ui.Button(inside, "GOT IT", ButtonStyle.Primary, Ui.Bottom, new Vector2(0, 100), new Vector2(420, 130), () =>
            {
                Svc.Save.Data.seasonIntroSeen = true; Svc.Save.MarkDirty(); Destroy(holder.gameObject);
            }, 56);
            StartCoroutine(Tween.PopIn(p));
        }
    }
}
