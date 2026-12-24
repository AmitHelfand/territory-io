using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace TerritoryIO.V2
{
    /// <summary>
    /// The lobby (PRD Lobby Screen), portrait: top bar (Coins, Gems, Fuel x/max, Settings), the scrollable and
    /// zoomable land in the middle, 3 live ops widgets on the left, 3 promo widgets on the right, and the
    /// bottom bar with a big Play in the centre and Store, Season Pass, Trading and Tiers around it.
    /// UI only: every rule lives in the services (PRD convention).
    /// </summary>
    public class LobbyScene : MonoBehaviour
    {
        /// <summary>A pop-up to open when the lobby loads ("fuel", "store", "trading").</summary>
        public static string PendingPopup = "";

        public static LobbyScene Instance { get; private set; }
        public IWidgetFeed LiveOpsFeed, PromoFeed;
        public MockWidgetFeed MockLeft, MockRight;

        private RectTransform safe, root, leftRail, rightRail;
        private readonly Dictionary<Currency, (RectTransform pill, CountUpText count, Text extra)> counters = new Dictionary<Currency, (RectTransform, CountUpText, Text)>();
        private RectTransform storeDot, seasonDot, tradingDot, tiersDot, tradingButton, offlineBar;
        private Text playLevel, seasonTimer;
        private LandView land;
        private string leftKeys = "", rightKeys = "";
        private float nextRefresh, openedAt;

        /// <summary>PRD lobby 7: on first launch (no game played yet) the widget slots are mostly empty.</summary>
        private static List<WidgetItem> FirstLaunchCap(List<WidgetItem> items)
        {
            int cap = Svc.Config.balance.firstLaunchWidgetsPerRail;
            if (Svc.Save.Data.gamesPlayed > 0 || cap < 0 || items.Count <= cap) return items;
            return items.GetRange(0, cap);
        }

        private void Start()
        {
            Instance = this;
            openedAt = Time.realtimeSinceStartup;
            Svc.Init();
            Screen.orientation = ScreenOrientation.Portrait;
            if (Camera.main == null) new GameObject("Main Camera", typeof(Camera)).tag = "MainCamera";
            Camera.main.backgroundColor = Theme.Sky;
            Camera.main.clearFlags = CameraClearFlags.SolidColor;

            LiveOpsFeed = new LiveOpsWidgetFeed(this);
            PromoFeed = new PromoWidgetFeed(this);

            var canvas = Ui.Canvas("Lobby", 0);
            canvas.transform.SetParent(transform, false);
            var bg = Ui.Image(canvas.transform, "Sky", Theme.Sky, Icons.White);
            Ui.Stretch(bg.rectTransform);
            safe = Ui.SafeArea(canvas.transform);
            root = safe;

            land = LandView.Build(safe, this);
            BuildTopBar();
            BuildRails();
            BuildBottomBar();

            Svc.Currency.OnCurrencyChanged += OnCurrency;
            Svc.Analytics.Log("lobby_opened", "coins", Svc.Currency.Get(Currency.Coins), "gems", Svc.Currency.Get(Currency.Gems), "fuel", Svc.Currency.Get(Currency.Fuel));
            Svc.Land.Recompute();
            StartCoroutine(AfterOpen());
        }

        private void OnDestroy()
        {
            if (Svc.Ready) Svc.Currency.OnCurrencyChanged -= OnCurrency;
            if (Instance == this) Instance = null;
        }

        private IEnumerator AfterOpen()
        {
            yield return null;
            land.PlayReveals(Svc.Land.TakeNewReveals());
            if (Svc.Trading.HasNew && tradingButton != null) StartCoroutine(Tween.Punch(tradingButton, 1f, 0.4f));
            string p = PendingPopup;
            PendingPopup = "";
            if (p == "fuel") OpenFuel();
            else if (p == "store") OpenStore("");
            else if (p == "trading") OpenTrading("round_results");
            if (!Svc.Save.Data.seasonIntroSeen && Svc.Save.Data.gamesPlayed >= 1) { }
        }

        // ------------------------------------------------------------------ top bar
        private void BuildTopBar()
        {
            var bar = Ui.Image(safe, "TopBar", new Color(Theme.Outline.r, Theme.Outline.g, Theme.Outline.b, 0.25f), Icons.White).rectTransform;
            bar.anchorMin = new Vector2(0, 1); bar.anchorMax = new Vector2(1, 1); bar.pivot = new Vector2(0.5f, 1);
            bar.sizeDelta = new Vector2(0, 170); bar.anchoredPosition = Vector2.zero;
            Counter(bar, Currency.Coins, new Vector2(-390, -85));
            Counter(bar, Currency.Gems, new Vector2(-80, -85));
            Counter(bar, Currency.Fuel, new Vector2(230, -85));
            var gear = Ui.IconButton(bar, "gear", ButtonStyle.Wood, new Vector2(1, 1), new Vector2(-75, -85), 120, OpenSettings); // PRD TB-5
            gear.Root.pivot = Ui.Center;

            offlineBar = Ui.Box(safe, "Offline", Ui.Top, new Vector2(0, -200), new Vector2(980, 80), Theme.BarnRed, 4f, true);
            Ui.Label(offlineBar, "Offline: purchases, ads and " + (Svc.Config.liveOps.eventsNeedServerTime && !Svc.Time.HasServerTime ? "events are off" : "the tournament are off"), 32, Theme.White, Ui.Center, Vector2.zero, new Vector2(960, 70));
            offlineBar.gameObject.SetActive(false);
        }

        private void Counter(RectTransform bar, Currency c, Vector2 pos)
        {
            var pill = Ui.Box(bar, "Pill_" + c, Ui.Top, pos, new Vector2(270, 96), Theme.Cream, 5f);
            var icon = Ui.Icon(pill, Icons.Get(Icons.ForCurrency(c), Theme.CurrencyColor(c)), new Vector2(0, 0.5f), new Vector2(0, 0), 110);
            var t = Ui.Ink(pill, "0", 48, Ui.Center, new Vector2(10, 0), new Vector2(160, 90), TextAnchor.MiddleCenter, false);
            var cu = t.gameObject.AddComponent<CountUpText>();
            cu.Target = t;
            Text extra = null;
            if (c == Currency.Fuel)
            {
                cu.Suffix = "/" + Svc.Currency.FuelMax;
                extra = Ui.Label(pill, "", 26, Theme.White, Ui.Bottom, new Vector2(0, -22), new Vector2(240, 40));
            }
            cu.Set(Svc.Currency.Get(c), true);
            var plus = Ui.Button(pill, "+", ButtonStyle.Primary, new Vector2(1, 0.5f), new Vector2(-6, 0), new Vector2(76, 76), () => CurrencyTapped(c), 50);
            plus.Root.pivot = new Vector2(0.5f, 0.5f);
            // the whole pill is tappable (PRD TB-4)
            var b = pill.gameObject.AddComponent<Button>();
            b.targetGraphic = pill.GetComponent<Image>();
            pill.GetComponent<Image>().raycastTarget = true;
            b.onClick.AddListener(() => CurrencyTapped(c));
            counters[c] = (pill, cu, extra);
        }

        private void OnCurrency(Currency c, int old, int now)
        {
            if (counters.TryGetValue(c, out var v)) v.count.Set(now);
            if (now > old && (c == Currency.Coins || c == Currency.Gems)) Sfx.Play(c == Currency.Coins ? Sfx.Kind.Coin : Sfx.Kind.Gem, 0.5f);
        }

        private void CurrencyTapped(Currency c)
        {
            Svc.Analytics.Log("currency_tapped", "currency", c);
            // PRD TB-4: every currency opens its own section of the Store
            OpenStore(c == Currency.Gems ? "gems" : c == Currency.Coins ? "coins" : c == Currency.Fuel ? "fuel" : "");
        }

        // ------------------------------------------------------------------ rails
        private void BuildRails()
        {
            leftRail = RailRoot("LeftRail", new Vector2(0, 1), new Vector2(100, -330));
            rightRail = RailRoot("RightRail", new Vector2(1, 1), new Vector2(-100, -330));
        }

        private RectTransform RailRoot(string name, Vector2 anchor, Vector2 pos)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = Ui.Rect(go, safe, anchor, pos, new Vector2(180, 640));
            rt.pivot = new Vector2(0.5f, 1);
            rt.anchoredPosition = pos;
            return rt;
        }

        private void FillRail(RectTransform rail, List<WidgetItem> items, string side, ref string keys)
        {
            string k = string.Join("|", items.ConvertAll(i => i.Id + i.Dot + i.Label + i.Note));
            if (k == keys) { UpdateTimers(rail, items); return; }
            keys = k;
            Ui.Clear(rail);
            int slots = 3;
            for (int i = 0; i < slots; i++)
            {
                Vector2 pos = new Vector2(0, -100 - i * 210);
                if (i >= items.Count)
                {
                    if (Svc.Config.balance.showEmptyWidgetSlots)
                        Ui.Box(rail, "Empty", Ui.Top, pos, new Vector2(170, 170), new Color(1, 1, 1, 0.25f), 4f);
                    continue;
                }
                var it = items[i];
                var w = WidgetView(rail, it, pos);
                Svc.Analytics.Log("widget_shown", "widget", it.Id, "rail", side, "slot", i + 1);
                if (it.EventType != null) Svc.Analytics.Log("event_widget_shown", "event", it.EventType, "slot", i + 1);
                int slot = i + 1;
                if (it.EventType != null) w.Button.onClick.AddListener(() => Svc.Analytics.Log("event_widget_clicked", "event", it.EventType, "slot", slot));
                w.Button.onClick.AddListener(() => Svc.Analytics.Log("widget_clicked", "widget", it.Id, "rail", side, "slot", slot));
            }
        }

        /// <summary>A small wooden sign: icon, short label, optional timer pill, optional dot (style guide).</summary>
        private UButton WidgetView(RectTransform rail, WidgetItem it, Vector2 pos)
        {
            var b = Ui.Button(rail, "", ButtonStyle.Wood, Ui.Top, pos, new Vector2(170, 170), it.OnClick, 30);
            Ui.SetFace(b.Root, it.Color);
            b.Face.color = it.Color;
            Ui.Icon(b.Face.rectTransform, Icons.Get(it.Icon, Theme.White), Ui.Center, new Vector2(0, 18), 96);
            var lbl = Ui.Label(b.Root, it.Label, 28, Theme.White, Ui.Bottom, new Vector2(0, 36), new Vector2(190, 40));
            lbl.resizeTextForBestFit = true; lbl.resizeTextMinSize = 18; lbl.resizeTextMaxSize = 28;
            if (!string.IsNullOrEmpty(it.Note))
            {
                var note = Ui.Box(b.Root, "Note", Ui.Top, new Vector2(-22, 10), new Vector2(120, 46), Theme.Cream, 3f, true);
                Ui.Ink(note, it.Note, 28, Ui.Center, Vector2.zero, new Vector2(116, 42), TextAnchor.MiddleCenter, false);
            }
            if (it.Ends.HasValue)
            {
                var pill = Ui.Box(b.Root, "Timer", Ui.Bottom, new Vector2(0, -14), new Vector2(150, 46), Theme.Outline, 0f, true);
                var t = Ui.Label(pill, TimeService.Format(it.Ends.Value - Svc.Time.UtcNow), 28, Theme.White, Ui.Center, Vector2.zero, new Vector2(150, 44));
                t.name = "TimerText";
            }
            var dot = Ui.Dot(b.Root);
            dot.gameObject.SetActive(it.Dot);
            b.Root.name = "Widget_" + it.Id;
            return b;
        }

        private void UpdateTimers(RectTransform rail, List<WidgetItem> items)
        {
            for (int i = 0; i < items.Count && i < rail.childCount; i++)
            {
                if (!items[i].Ends.HasValue) continue;
                var t = rail.GetChild(i).Find("Timer/TimerText");
                if (t != null) t.GetComponent<Text>().text = TimeService.Format(items[i].Ends.Value - Svc.Time.UtcNow);
            }
        }

        // ------------------------------------------------------------------ bottom bar
        private void BuildBottomBar()
        {
            var bar = Ui.Box(safe, "BottomBar", Ui.Bottom, new Vector2(0, -20), new Vector2(1120, 330), Theme.Wood, 6f);
            bar.pivot = new Vector2(0.5f, 0); bar.anchoredPosition = new Vector2(0, -20);
            storeDot = Nav(bar, "Store", "store", new Vector2(-440, 160), () => OpenStore(""));
            seasonDot = Nav(bar, "Season", "pass", new Vector2(-270, 160), OpenSeason);
            tradingDot = Nav(bar, "Trading", "crate", new Vector2(270, 160), () => OpenTrading());
            tradingButton = (RectTransform)tradingDot.parent;
            tiersDot = Nav(bar, "Tiers", "trophy", new Vector2(440, 160), OpenTiers);
            seasonTimer = Ui.Label(seasonDot.parent, "", 24, Theme.White, Ui.Top, new Vector2(0, 26), new Vector2(200, 40));

            var play = Ui.Button(bar, "PLAY", ButtonStyle.Primary, Ui.Bottom, new Vector2(0, 170), new Vector2(360, 250), Play, 96);
            play.Text.rectTransform.offsetMin = new Vector2(0, 60);
            playLevel = Ui.Label(play.Face.rectTransform, "", 36, Theme.White, Ui.Bottom, new Vector2(0, 50), new Vector2(340, 50));
            play.Root.gameObject.AddComponent<Wiggle>().Amount = 1.5f;
        }

        private RectTransform Nav(RectTransform bar, string label, string icon, Vector2 pos, Action onClick)
        {
            var b = Ui.Button(bar, "", ButtonStyle.Secondary, Ui.Bottom, pos, new Vector2(160, 190), () =>
            {
                Svc.Analytics.Log("nav_button_pressed", "button", label);
                onClick();
            }, 30);
            Ui.Icon(b.Face.rectTransform, Icons.Get(icon, Theme.White), Ui.Center, new Vector2(0, 22), 100);
            Ui.Label(b.Face.rectTransform, label, 32, Theme.White, Ui.Bottom, new Vector2(0, 26), new Vector2(170, 44));
            return Ui.Dot(b.Root);
        }

        private void Update()
        {
            DebugPanel.Hotkey();
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.5f;
            FillRail(leftRail, MockLeft != null ? MockLeft.Items() : FirstLaunchCap(LiveOpsFeed.Items()), "left", ref leftKeys);
            FillRail(rightRail, MockRight != null ? MockRight.Items() : FirstLaunchCap(PromoFeed.Items()), "right", ref rightKeys);
            storeDot.gameObject.SetActive(Svc.Store.HasDot);
            seasonDot.gameObject.SetActive(Svc.Missions.AnyClaimable || Svc.Season.AnyClaimable);
            tradingDot.gameObject.SetActive(Svc.Trading.HasNew);
            tiersDot.gameObject.SetActive(TiersScreen.HasNewTier);
            seasonTimer.text = Svc.Season.EndingSoon ? "ends " + TimeService.Format(Svc.Season.TimeLeft) : "";
            playLevel.text = $"Level {Svc.Progress.Level}  ·  {Svc.Config.balance.fuelPerRound} fuel";
            if (counters.TryGetValue(Currency.Fuel, out var f) && f.extra != null)
            {
                int fuel = Svc.Currency.Get(Currency.Fuel);
                f.count.Suffix = "/" + Svc.Currency.FuelMax; // the back office can change the tank size
                f.extra.text = fuel < Svc.Currency.FuelMax ? "+1 in " + TimeService.Format(Svc.Currency.UntilNextFuel()) : "";
                f.count.Set(fuel);
            }
            offlineBar.gameObject.SetActive(!Svc.Online.IsOnline);
            land.Refresh();
        }

        // ------------------------------------------------------------------ actions
        public void Play()
        {
            int fuel = Svc.Currency.Get(Currency.Fuel);
            Svc.Analytics.Log("play_pressed", "fuel", fuel, "seconds_in_lobby", Mathf.RoundToInt(Time.realtimeSinceStartup - openedAt)); // PRD lobby 9: time from lobby open to Play
            if (!Svc.Currency.TrySpend(Currency.Fuel, Svc.Config.balance.fuelPerRound, "round")) { OpenFuel(); return; }
            RoundSetup.Next = Svc.Progress.MainSetup();
            Scenes.Load(Scenes.Round);
        }

        public void PlayEvent(ActiveEvent ev)
        {
            string why = Svc.LiveOps.Blocked(ev);
            if (why != "") { Toast.Show(why); return; }
            if (!Svc.Currency.TrySpend(Currency.Fuel, ev.Def.entryFuel, "event_" + ev.Def.id)) { OpenFuel(); return; }
            RoundSetup.Next = Svc.LiveOps.SetupFor(ev);
            Scenes.Load(Scenes.Round);
        }

        public void OpenStore(string section) => Screen2.Create<StorePopup>().Init(section);
        public void OpenSeason() => Screen2.Create<SeasonPassScreen>().Init();
        public void OpenTrading(string source = "lobby_button") => Screen2.Create<TradingScreen>().Init(source);
        public void OpenTiers() => Screen2.Create<TiersScreen>().Init();
        public void OpenSettings() => Screen2.Create<SettingsPanel>().Init();
        public void OpenFuel() => Screen2.Create<FuelPopup>().Init();
        public void OpenEvent(ActiveEvent ev) => Screen2.Create<EventInfoPopup>().Init(ev);

        public RectTransform TradingButton => tradingButton;
        /// <summary>The top bar counter of a currency (null for stars): the Store's rewards fly there.</summary>
        public RectTransform CounterOf(Currency c) => counters.TryGetValue(c, out var v) ? v.pill : null;
        public void ResetRails() { leftKeys = rightKeys = "~"; }
    }

    /// <summary>Pinch to zoom on phones, mouse wheel on PC (PRD: min/max configurable).</summary>
    public class LandZoom : MonoBehaviour
    {
        private LandView view;
        private float startDist, startZoom;

        public void Init(LandView v) { view = v; }

        private void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var ts = Touchscreen.current;
            if (ts != null)
            {
                int n = 0; Vector2 a = default, b = default;
                foreach (var t in ts.touches)
                {
                    if (!t.press.isPressed) continue;
                    if (n == 0) a = t.position.ReadValue(); else if (n == 1) b = t.position.ReadValue();
                    n++;
                }
                if (n >= 2)
                {
                    float d = Vector2.Distance(a, b);
                    if (startDist <= 0f) { startDist = d; startZoom = view.Zoom; }
                    else view.SetZoom(startZoom * d / Mathf.Max(1f, startDist));
                }
                else startDist = 0f;
            }
            var m = Mouse.current;
            if (m != null)
            {
                float s = m.scroll.ReadValue().y;
                if (Mathf.Abs(s) > 0.01f) view.SetZoom(view.Zoom * (1f + Mathf.Sign(s) * 0.1f));
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            float s = Input.mouseScrollDelta.y;
            if (Mathf.Abs(s) > 0.01f) view.SetZoom(view.Zoom * (1f + Mathf.Sign(s) * 0.1f));
            if (Input.touchCount >= 2)
            {
                float d = Vector2.Distance(Input.GetTouch(0).position, Input.GetTouch(1).position);
                if (startDist <= 0f) { startDist = d; startZoom = view.Zoom; }
                else view.SetZoom(startZoom * d / Mathf.Max(1f, startDist));
            }
            else startDist = 0f;
#endif
        }
    }

    // ============================================================================================ feeds
    /// <summary>Left rail: the live ops events that are on now (PRD LC-3, LC-4).</summary>
    public class LiveOpsWidgetFeed : IWidgetFeed
    {
        private readonly LobbyScene lobby;
        public LiveOpsWidgetFeed(LobbyScene l) { lobby = l; }

        public List<WidgetItem> Items()
        {
            var list = new List<WidgetItem>();
            foreach (var ev in Svc.LiveOps.Active())
            {
                if (list.Count >= 3) break;
                var e = ev;
                string label = ev.Def.name;
                if (ev.Finished) label = "Results!";
                list.Add(new WidgetItem
                {
                    Id = ev.Key, Icon = Icons.ForEvent(ev.Def.type), Label = label, Color = Theme.EventAccent(ev.Def.type),
                    Ends = ev.Finished ? (DateTime?)null : TimeService.FromUnix(ev.End), Dot = Svc.LiveOps.HasDot(ev),
                    EventType = ev.Def.type, Note = ev.Def.type == "Tournament" ? "#" + Svc.LiveOps.PlayerRank(ev) : "", // TN-6: the rank now
                    OnClick = () => lobby.OpenEvent(e),
                });
            }
            return list;
        }
    }

    /// <summary>Right rail: promos (daily promo, gold pass, free gems), each opening its offer (PRD PR-1..3).</summary>
    public class PromoWidgetFeed : IWidgetFeed
    {
        private readonly LobbyScene lobby;
        public PromoWidgetFeed(LobbyScene l) { lobby = l; }

        public List<WidgetItem> Items()
        {
            var list = new List<WidgetItem>();
            var reset = Svc.Time.UtcNow + Svc.Store.UntilDailyReset;
            var promo = Svc.Store.TodaysPromo;
            if (promo != null && !Svc.Store.PromoBought)
                list.Add(new WidgetItem { Id = "promo_" + promo.id, Icon = "gift", Label = promo.tag, Color = Theme.BarnRed, Ends = reset, Dot = true, OnClick = () => lobby.OpenStore("promo") });
            if (!Svc.Season.GoldOwned)
                list.Add(new WidgetItem { Id = "gold_pass", Icon = "pass", Label = "Gold Pass", Color = Theme.Hex("#F9D349"), Ends = Svc.Season.EndsAt, OnClick = () => lobby.OpenStore("pass") });
            if (Svc.Store.FreeGemsAvailable)
                list.Add(new WidgetItem { Id = "free_gems", Icon = "gem", Label = "Free gems", Color = Theme.CurrencyColor(Currency.Gems), Dot = true, OnClick = () => lobby.OpenStore("freegems") });
            if (list.Count > 3) list.RemoveRange(3, list.Count - 3);
            return list;
        }
    }
}
