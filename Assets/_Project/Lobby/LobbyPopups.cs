using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace TerritoryIO.V2
{
    /// <summary>"Not enough fuel" (PRD BB-4): refill with gems, watch an ad for fuel, or wait for the timer.</summary>
    public class FuelPopup : Screen2
    {
        private Text timer;

        public void Init()
        {
            MakeCanvas(110);
            Ui.Dim(safe, Close);
            var b = Svc.Config.balance;
            bool empty = Svc.Currency.Get(Currency.Fuel) < b.fuelPerRound;
            card = Ui.Panel(safe, empty ? "Not enough fuel" : "Fuel", new Vector2(880, 1080), Close, out var inside);
            if (empty) Svc.Analytics.Log("fuel_empty_popup_shown");
            Ui.Icon(inside, Icons.Get("fuel", Theme.CurrencyColor(Currency.Fuel)), Ui.Top, new Vector2(0, -150), 200);
            Ui.Ink(inside, $"Fuel {Svc.Currency.Get(Currency.Fuel)}/{b.fuelMax}.  A round costs {b.fuelPerRound}.", 40, Ui.Top, new Vector2(0, -300), new Vector2(760, 60), TextAnchor.MiddleCenter, false);
            timer = Ui.Ink(inside, "", 36, Ui.Top, new Vector2(0, -370), new Vector2(760, 60));

            var refill = Ui.Button(inside, $"Fill up  {b.fuelRefillGems}", ButtonStyle.Premium, Ui.Center, new Vector2(0, -60), new Vector2(560, 140), () =>
            {
                int missing = b.fuelMax - Svc.Currency.Get(Currency.Fuel);
                if (missing <= 0) { Toast.Show("Your tank is full"); return; }
                if (!Svc.Currency.TrySpend(Currency.Gems, b.fuelRefillGems, "fuel_refill")) { Toast.Show("Not enough gems"); LobbyScene.Instance?.OpenStore("gems"); Close(); return; }
                Svc.Currency.Add(Currency.Fuel, missing, "fuel_refill");
                Sfx.Play(Sfx.Kind.Claim);
                Close();
            }, 50, "gem");
            if (refill.IconImage != null) refill.IconImage.sprite = Icons.Get("gem", Theme.CurrencyColor(Currency.Gems));

            if (b.fuelAdAmount > 0)
            {
                var ad = Ui.Button(inside, $"Watch ad: +{b.fuelAdAmount} fuel", ButtonStyle.Ad, Ui.Center, new Vector2(0, -230), new Vector2(560, 130), () =>
                {
                    Svc.Ads.ShowRewarded("fuel_refill", ok =>
                    {
                        if (!ok) { Toast.Show("The ad didn't play. Try again later."); return; }
                        Svc.Currency.Add(Currency.Fuel, b.fuelAdAmount, "fuel_ad");
                        Close();
                    });
                }, 44, "ad");
                ad.SetEnabled(Svc.Online.IsOnline, ButtonStyle.Ad);
            }
            Open();
        }

        private void Update()
        {
            if (timer == null) return;
            timer.text = Svc.Currency.Get(Currency.Fuel) >= Svc.Currency.FuelMax ? "Tank full" : "+1 fuel in " + TimeService.Format(Svc.Currency.UntilNextFuel());
        }
    }

    /// <summary>Settings: sound, haptics (PRD FB-5), restore purchases, your name, switch to version 1, debug panel in dev builds.</summary>
    public class SettingsPanel : Screen2
    {
        private UButton sound, haptics;

        public void Init()
        {
            MakeCanvas(110);
            Ui.Dim(safe, Close);
            card = Ui.Panel(safe, "Settings", new Vector2(880, 1300), Close, out var inside);
            var D = Svc.Save.Data;
            Ui.Ink(inside, "Your name", 36, Ui.Top, new Vector2(0, -80), new Vector2(600, 50));
            var field = TerritoryIO.View.UiKit.InputField(inside, D.playerName, new Vector2(0, 0), new Vector2(560, 100), 44, 14, v =>
            {
                if (!string.IsNullOrWhiteSpace(v)) { Svc.Save.Data.playerName = v.Trim(); Svc.Save.MarkDirty(); }
            });
            var frt = (RectTransform)field.transform;
            frt.anchorMin = frt.anchorMax = Ui.Top; frt.anchoredPosition = new Vector2(0, -160);
            field.textComponent.font = Ui.Body;

            sound = Ui.Button(inside, "", ButtonStyle.Secondary, Ui.Top, new Vector2(0, -310), new Vector2(560, 120), () =>
            {
                Svc.Save.Data.sound = !Svc.Save.Data.sound; Sfx.Enabled = Svc.Save.Data.sound; Svc.Save.MarkDirty(); Labels();
            }, 46);
            haptics = Ui.Button(inside, "", ButtonStyle.Secondary, Ui.Top, new Vector2(0, -450), new Vector2(560, 120), () =>
            {
                Svc.Save.Data.haptics = !Svc.Save.Data.haptics; TerritoryIO.Gameplay.Haptics.Enabled = Svc.Save.Data.haptics; Svc.Save.MarkDirty(); Labels();
            }, 46);
            Labels();
            Ui.Button(inside, "Restore purchases", ButtonStyle.Wood, Ui.Top, new Vector2(0, -590), new Vector2(560, 110), () =>
                Svc.Purchases.RestorePurchases(n => Toast.Show(n > 0 ? $"{n} purchases restored" : "Nothing to restore")), 40);
            Ui.Button(inside, "Play version 1", ButtonStyle.Wood, Ui.Top, new Vector2(0, -720), new Vector2(560, 110), () =>
            {
                Screen.orientation = ScreenOrientation.AutoRotation;
                Scenes.Load(Scenes.Version1);
            }, 40);
            if (Debug.isDebugBuild)
                Ui.Button(inside, "Debug panel", ButtonStyle.Danger, Ui.Top, new Vector2(0, -850), new Vector2(560, 110), () => { Close(); Screen2.Create<DebugPanel>().Init(); }, 40);
            Ui.Ink(inside, $"Version 2  ·  {Application.version}  ·  group {Svc.AbGroup}\n{Svc.Online.LastStatus}", 26, Ui.Bottom, new Vector2(0, 60), new Vector2(760, 90));
            Open();
        }

        private void Labels()
        {
            sound.SetLabel("Sound: " + (Svc.Save.Data.sound ? "ON" : "OFF"));
            haptics.SetLabel("Vibration: " + (Svc.Save.Data.haptics ? "ON" : "OFF"));
        }
    }

    /// <summary>Tiers (PRD: content open). A placeholder ladder by stars, with a back button.</summary>
    public class TiersScreen : Screen2
    {
        /// <summary>The tier the player's stars reach now (0 = the first).</summary>
        public static int CurrentTier()
        {
            int stars = Svc.Currency.Get(Currency.Stars), current = 0;
            var list = Svc.Config.tiers.list;
            for (int i = 0; i < list.Count; i++) if (stars >= list[i].stars) current = i;
            return current;
        }

        /// <summary>A new tier was reached since the Tiers screen was last opened (the dot on the Tiers button, PRD BB-3).</summary>
        public static bool HasNewTier => CurrentTier() > Svc.Save.Data.tierSeen;

        public void Init()
        {
            if (Svc.Save.Data.tierSeen != CurrentTier()) { Svc.Save.Data.tierSeen = CurrentTier(); Svc.Save.MarkDirty(); }
            MakeCanvas(100);
            var bg = Ui.Image(safe, "Bg", Theme.Sky, Icons.White);
            Ui.Stretch(bg.rectTransform);
            bg.raycastTarget = true;
            card = Ui.Box(safe, "Screen", Ui.Center, Vector2.zero, new Vector2(1000, 1700), Theme.Wood);
            Ui.IconButton(card, "back", ButtonStyle.Secondary, new Vector2(0, 1), new Vector2(80, -80), 110, Close);
            Ui.Label(card, "Tiers", 70, Theme.White, Ui.Top, new Vector2(0, -80), new Vector2(600, 100));
            var inside = Ui.Box(card, "Inside", Ui.Center, new Vector2(0, -60), new Vector2(920, 1460), Theme.Cream, 4f);
            int stars = Svc.Currency.Get(Currency.Stars);
            var list = Svc.Config.tiers.list;
            int current = 0;
            for (int i = 0; i < list.Count; i++) if (stars >= list[i].stars) current = i;
            Ui.Ink(inside, $"You have {stars} stars", 44, Ui.Top, new Vector2(0, -70), new Vector2(800, 70), TextAnchor.MiddleCenter, false);
            float y = -170;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var t = list[i];
                bool on = i == current, reached = i <= current;
                var row = Ui.Box(inside, "Tier", Ui.Top, new Vector2(0, y - 85), new Vector2(820, 160), on ? Theme.Wheat : reached ? Theme.Hex("#E3F5D3") : Theme.Disabled, 4f);
                Ui.Icon(row, Icons.Get(reached ? "trophy" : "lock", reached ? Theme.Wheat : Theme.Wood), new Vector2(0, 0.5f), new Vector2(90, 0), 110);
                Ui.Ink(row, t.name, 46, new Vector2(0, 0.5f), new Vector2(380, 0), new Vector2(400, 80), TextAnchor.MiddleLeft, false);
                Ui.RewardChip(row, new Reward("Stars", t.stars), new Vector2(1, 0.5f), new Vector2(-150, 0), 70);
                y -= 190;
            }
            Ui.Ink(inside, "Tier rewards are coming soon.", 32, Ui.Bottom, new Vector2(0, 60), new Vector2(800, 60));
            Open();
        }
    }

    /// <summary>A live ops event's info screen (PRD LC-5): rules, rewards, entry cost, time left, Play; the tournament leaderboard.</summary>
    public class EventInfoPopup : Screen2
    {
        private ActiveEvent ev;
        private Text left, blockedText;
        private UButton play;
        private string blocked = "";

        public void Init(ActiveEvent e)
        {
            ev = e;
            Svc.LiveOps.MarkSeen(ev);
            MakeCanvas(110);
            Ui.Dim(safe, Close);
            var d = ev.Def;
            bool tournament = d.type == "Tournament";
            card = Ui.Panel(safe, d.name, new Vector2(940, tournament ? 1700 : 1200), Close, out var inside);
            Ui.SetFace((RectTransform)card.Find("Ribbon"), Theme.EventAccent(d.type));
            Ui.Icon(inside, Icons.Get(Icons.ForEvent(d.type), Theme.EventAccent(d.type)), Ui.Top, new Vector2(0, -60), 170);
            left = Ui.Ink(inside, "", 36, Ui.Top, new Vector2(0, -245), new Vector2(800, 50), TextAnchor.MiddleCenter, false);
            Ui.Ink(inside, Rules(d), 34, Ui.Top, new Vector2(0, -305), new Vector2(800, 190));
            if (!ev.Finished) Ui.Ink(inside, Entry(d), 30, Ui.Top, new Vector2(0, -500), new Vector2(800, 44));
            float y = -570;
            if (!tournament)
            {
                Ui.Ink(inside, "Rewards", 38, Ui.Top, new Vector2(0, y), new Vector2(800, 50), TextAnchor.MiddleCenter, false);
                y -= 75;
                if (d.participation != null && d.participation.amount > 0) { Ui.Ink(inside, "Play:", 32, Ui.Top, new Vector2(-290, y), new Vector2(120, 70)); Ui.RewardChip(inside, d.participation, Ui.Top, new Vector2(-140, y), 70); }
                if (d.win != null && d.win.amount > 0) { Ui.Ink(inside, "Win:", 32, Ui.Top, new Vector2(80, y), new Vector2(120, 70)); Ui.RewardChip(inside, d.win, Ui.Top, new Vector2(230, y), 70); }
            }
            else Leaderboard(inside, ref y);

            if (ev.Finished)
            {
                Ui.Button(inside, "CLAIM", ButtonStyle.Primary, Ui.Bottom, new Vector2(0, 110), new Vector2(520, 150), () =>
                {
                    if (Svc.LiveOps.ClaimTournament(ev)) Sfx.Play(Sfx.Kind.Claim);
                    LobbyScene.Instance?.ResetRails();
                    Close();
                }, 60);
            }
            else
            {
                string cost = d.entryFuel > 0 ? $"PLAY  ·  {d.entryFuel} fuel" : "PLAY";
                var play = Ui.Button(inside, cost, ButtonStyle.Primary, Ui.Bottom, new Vector2(0, 110), new Vector2(560, 150), () => { Close(); LobbyScene.Instance?.PlayEvent(ev); }, 56);
                play.Root.name = "PlayEvent";
                this.play = play;
                blockedText = Ui.Ink(inside, "", 30, Ui.Bottom, new Vector2(0, 275), new Vector2(800, 80));
                blockedText.name = "Blocked";
                ShowBlocked();
            }
            Open();
        }

        private void Update()
        {
            if (left != null) left.text = ev.Finished ? "Finished" : ev.Left.TotalSeconds > 0 ? "Ends in " + TimeService.Format(ev.Left) : "This event has ended";
            if (play != null) ShowBlocked();
        }

        /// <summary>Offline or over: Play is off and the screen says why (PRD 10).</summary>
        private void ShowBlocked()
        {
            string why = Svc.LiveOps.Blocked(ev);
            if (why == blocked) return;
            blocked = why;
            blockedText.text = why;
            play.SetEnabled(why == "", ButtonStyle.Primary);
        }

        private static string Entry(LiveEventDef d) =>
            (d.entryFuel > 0 ? $"Entry: {d.entryFuel} fuel a game" : "Free entry") + (d.allowRevive ? "   ·   1 revive for a short ad" : "   ·   no revive");

        private static string Rules(LiveEventDef d)
        {
            switch (d.type)
            {
                case "Survivor": return "Everyone starts at once on a round land. After a few seconds the frame starts closing in. Stay inside: the last one alive wins.";
                case "TeamBattle": return $"You're in a team of {d.teamSize} sharing one colour and one land. You can't hurt teammates. Knock out the other team, or own more when the map is full.";
                case "Race": return $"Race up a long strip. The screen scrolls up: stay ahead of the bottom edge. The sides and the moving bars knock you out. Reach {(d.finishDistance > 0 ? d.finishDistance : d.winDistance):0} m to win.";
                case "Maze": return "Find the way out of the maze. Don't touch the walls or the moving bars. Reach the golden exit before the time runs out.";
                case "Tournament": return "Get as many kills as you can before the tournament ends. Every kill in every game counts. The best ranks win prizes.";
                default: return "";
            }
        }

        private void Leaderboard(RectTransform inside, ref float y)
        {
            var rows = Svc.LiveOps.Leaderboard(ev);
            var me = rows.Find(r => r.IsPlayer);
            Ui.Ink(inside, $"Your rank: {me.Rank}   ·   {me.Kills} kills", 40, Ui.Top, new Vector2(0, y), new Vector2(800, 60), TextAnchor.MiddleCenter, false);
            y -= 70;
            // the prizes by final rank (PRD TN-5)
            var prizes = Svc.LiveOps.Config.tournamentRewards;
            for (int i = 0; i < prizes.Count && i < 4; i++)
            {
                var t = prizes[i];
                float x = (i - (Mathf.Min(4, prizes.Count) - 1) / 2f) * 205f;
                string who = t.fromRank == t.toRank ? "#" + t.fromRank : t.toRank >= rows.Count ? $"#{t.fromRank}+" : $"#{t.fromRank}-{t.toRank}";
                Ui.Ink(inside, who, 32, Ui.Top, new Vector2(x, y), new Vector2(200, 44), TextAnchor.MiddleCenter, false);
                Ui.RewardChip(inside, t.reward, Ui.Top, new Vector2(x, y - 46), 54);
            }
            y -= 125;
            // down to the line above the button
            var content = Ui.ScrollList(inside, Ui.Top, new Vector2(0, y), new Vector2(820, inside.rect.height + y - 365), 8, out _);
            foreach (var r in rows)
            {
                var row = Ui.Row(content, 800, 64);
                var box = Ui.Box(row, "Row", Ui.Center, Vector2.zero, new Vector2(800, 60), r.IsPlayer ? Theme.Wheat : Theme.Hex("#FFFBEF"), 3f, true);
                Ui.Ink(box, $"{r.Rank}.  {r.Name}", 32, new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(480, 56), TextAnchor.MiddleLeft, !r.IsPlayer);
                Ui.Ink(box, $"{r.Kills} kills", 32, new Vector2(1, 0.5f), new Vector2(-90, 0), new Vector2(200, 56), TextAnchor.MiddleRight);
                var rw = Svc.LiveOps.RankReward(r.Rank);
                if (rw != null && r.Rank <= 10) Ui.Icon(box, Icons.ForReward(rw), new Vector2(1, 0.5f), new Vector2(-20, 0), 48);
            }
        }
    }
}
