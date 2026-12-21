using System;
using UnityEngine;
using UnityEngine.UI;

namespace TerritoryIO.V2
{
    /// <summary>
    /// The debug panel (PRD: every feature has one; Editor and development builds only). Open it from
    /// Settings > Debug panel, or with F1 in the Editor.
    /// </summary>
    public class DebugPanel : Screen2
    {
        private RectTransform content;
        private Text output;

        public static void Hotkey()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.f1Key.wasPressedThisFrame && Debug.isDebugBuild && FindObjectOfType<DebugPanel>() == null) Create<DebugPanel>().Init();
            // on a phone (development builds only): touch the screen with 4 fingers, or Settings > Debug panel
            var ts = UnityEngine.InputSystem.Touchscreen.current;
            if (ts != null && Debug.isDebugBuild && FindObjectOfType<DebugPanel>() == null)
            {
                int down = 0, started = 0;
                foreach (var t in ts.touches)
                {
                    if (t.press.isPressed) down++;
                    if (t.press.wasPressedThisFrame) started++;
                }
                if (down >= 4 && started > 0) Create<DebugPanel>().Init();
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Debug.isDebugBuild && FindObjectOfType<DebugPanel>() == null && (Input.GetKeyDown(KeyCode.F1) || (Input.touchCount >= 4 && Input.GetTouch(Input.touchCount - 1).phase == TouchPhase.Began)))
                Create<DebugPanel>().Init();
#endif
        }

        public void Init()
        {
            if (!Debug.isDebugBuild) { Destroy(gameObject); return; }
            MakeCanvas(500);
            Ui.Dim(safe, Close);
            card = Ui.Panel(safe, "Debug", new Vector2(1020, 1800), Close, out var inside);
            output = Ui.Ink(inside, "", 26, Ui.Bottom, new Vector2(0, 200), new Vector2(900, 360), TextAnchor.UpperLeft);
            content = Ui.ScrollList(inside, Ui.Top, new Vector2(0, -560), new Vector2(920, 1080), 10, out _);

            Section("Currency and land");
            Add("+500 coins", () => Svc.Currency.Add(Currency.Coins, 500, "debug"));
            Add("+100 gems", () => Svc.Currency.Add(Currency.Gems, 100, "debug"));
            Add("+5 fuel", () => Svc.Currency.Add(Currency.Fuel, 5, "debug"));
            Add("Empty fuel", () => Svc.Currency.TrySpend(Currency.Fuel, Svc.Currency.Get(Currency.Fuel), "debug"));
            Add("+5 stars", () => Svc.Currency.Add(Currency.Stars, 5, "debug"));
            Add("+50 corn, +50 wheat", () => { Svc.Inventory.Add("corn", 50, "debug"); Svc.Inventory.Add("wheat", 50, "debug"); });
            Add("Unlock a land tile", () => Svc.Land.DebugUnlock());
            Add("Reset land", () => Svc.Land.DebugReset());
            Add("Pass this level", () => { var r = new GameResult { Mode = RoundMode.Main, Level = Svc.Progress.Level, Try = 2, BestShare = 100 }; Svc.Progress.Apply(r); });

            Section("Lobby rails");
            Add("Live ops rail: mock 0-3 (tap again)", () => Mock(true));
            Add("Promo rail: mock 0-3 (tap again)", () => Mock(false));
            Add("Rails back to real feeds", () => { if (LobbyScene.Instance != null) { LobbyScene.Instance.MockLeft = LobbyScene.Instance.MockRight = null; LobbyScene.Instance.ResetRails(); } });

            Section("Clock (mock time)");
            Add("+1 hour", () => Svc.Time.DebugOffset += TimeSpan.FromHours(1));
            Add("+1 day", () => Svc.Time.DebugOffset += TimeSpan.FromDays(1));
            Add("Clock back to now", () => Svc.Time.DebugOffset = TimeSpan.Zero);

            Section("Season pass");
            Add("+100 season points", () => Svc.Season.AddPoints(100, "debug"));
            Add("Jump to the next season level", () => Svc.Season.DebugNextLevel());
            Add("Complete all missions", () => Svc.Missions.DebugCompleteAll());
            Add("Force daily reset", () => Svc.Missions.ForceReset());
            Add("Force season end", () => Svc.Season.DebugEndSeason());
            Add("Toggle gold pass", () => Svc.Season.DebugToggleGold());
            Add("Event: kill opponent", () => GameEventBus.OpponentKilled(1));
            Add("Event: 2 kills in one loop", () => { GameEventBus.OpponentKilled(1); GameEventBus.OpponentKilled(2); });
            Add("Event: capture 5% in one loop", () => GameEventBus.LandCaptured(5f, true));
            Add("Event: level passed", () => GameEventBus.LevelPassed(Svc.Progress.Level));
            Add("Event: harvest 10 corn", () => GameEventBus.CornHarvested(10));
            Add("Event: sell 10 corn", () => GameEventBus.CornSold(10));
            Add("Show season intro again", () => { Svc.Save.Data.seasonIntroSeen = false; });

            Section("Store");
            Add("Daily gift available again", () => Svc.Store.DebugGiftAvailable());
            Add("Rotate daily promo (+1 day)", () => Svc.Store.DebugRotatePromo());
            Add("Toggle offline mode", () => { Svc.Online.ForcedOffline = !Svc.Online.ForcedOffline; Svc.Online.CheckNow(); Say("Offline forced: " + Svc.Online.ForcedOffline); });
            Add("Next purchase FAILS", () => { if (Svc.Purchases is MockPurchaseService m) m.FailNext = true; });
            Add("Store prices unavailable (on/off)", () => { if (Svc.Purchases is MockPurchaseService m) { m.PricesUnavailable = !m.PricesUnavailable; Svc.Save.Data.priceCache.Clear(); Say("Prices unavailable: " + m.PricesUnavailable); } });
            Add("Toggle owned gold pass", () => { Svc.Season.DebugToggleGold(); Say("Gold pass owned: " + Svc.Season.GoldOwned); });
            Add("Free gems slot: back to step 1", () => Svc.Store.DebugResetFreeGems());
            Add("Next ad FAILS", () => { if (Svc.Ads is SharedAdService a) a.FailNext = true; });

            Section("Metrics and tuning");
            Add("Show dashboard (your games)", () => Say(MetricsStore.Dashboard(false)));
            Add("Show dashboard (simulation)", () => Say(MetricsStore.Dashboard(true)));
            Add("Last game's event log", () => Say(MetricsStore.LastLog.Count == 0 ? "No game yet" : string.Join("\n", MetricsStore.LastLog.GetRange(Mathf.Max(0, MetricsStore.LastLog.Count - 40), Mathf.Min(40, MetricsStore.LastLog.Count)))));
            Add("Run bot simulation (this level's profile)", () =>
            {
                if (BotSimulation.Running) return;
                var prof = Svc.Config.difficulty.For(Svc.Progress.Level, Svc.AbGroup);
                Svc.Runner.StartCoroutine(BotSimulation.Run(prof, Svc.Config.metrics.simulationGames, s => { if (this != null) Say(s); }, () => { if (this != null) Say(MetricsStore.Dashboard(true)); }));
            });
            Add("Toggle round debug overlay", () => { Svc.Config.metrics.debugOverlay = !Svc.Config.metrics.debugOverlay; Say("Overlay: " + Svc.Config.metrics.debugOverlay); });
            Add("Analytics: last 25 events", () => { if (Svc.Analytics is LogAnalytics l) Say(string.Join("\n", l.Recent.GetRange(Mathf.Max(0, l.Recent.Count - 25), Mathf.Min(25, l.Recent.Count)))); });

            Section("Live ops");
            foreach (var d in Svc.Config.liveOps.events)
            {
                var def = d;
                Add("Play " + d.name + " now", () =>
                {
                    long now = Svc.Time.Now;
                    var ev = new ActiveEvent { Def = def, Start = now - 60, End = now + 3600, Key = def.id + "_debug" };
                    Close();
                    LobbyScene.Instance?.PlayEvent(ev);
                });
            }

            Section("Save");
            Add("RESET SAVE (start over)", () => { Svc.Save.ResetAll(); Say("Save reset. Restart the game."); });
            Say($"Save file: {Svc.Save.FilePath}\nBack office: {Svc.Online.LastStatus}");
            Open();
        }

        private void Mock(bool left)
        {
            var l = LobbyScene.Instance;
            if (l == null) return;
            var m = left ? (l.MockLeft ?? (l.MockLeft = new MockWidgetFeed("left"))) : (l.MockRight ?? (l.MockRight = new MockWidgetFeed("right")));
            m.Count = (m.Count + 1) % 4;
            l.ResetRails();
            Say($"{(left ? "Live ops" : "Promo")} rail: {m.Count} mock widgets");
        }

        private void Section(string title)
        {
            var row = Ui.Row(content, 900, 70);
            Ui.Ink(row, title, 38, Ui.Center, Vector2.zero, new Vector2(880, 70), TextAnchor.MiddleLeft, false);
        }

        private void Add(string label, Action act)
        {
            var row = Ui.Row(content, 900, 96);
            Ui.Button(row, label, ButtonStyle.Secondary, Ui.Center, Vector2.zero, new Vector2(880, 90), () =>
            {
                try { act(); if (output != null && !label.StartsWith("Show") && !label.StartsWith("Last") && !label.StartsWith("Analytics")) Say("Done: " + label); }
                catch (Exception e) { Say("Error: " + e.Message); }
            }, 34);
        }

        private void Say(string s) { if (output != null) output.text = s; }
    }
}
