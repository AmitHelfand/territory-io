using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

namespace TerritoryIO.V2
{
    /// <summary>
    /// The service locator (PRD: "no scene-to-scene singletons beyond the service locator").
    /// Svc.Init() creates every service once (the Boot scene does it; the Lobby and Round scenes call it too,
    /// so pressing Play in any version 2 scene works).
    /// </summary>
    public static class Svc
    {
        public static V2Config Config { get; private set; }
        public static SaveService Save { get; private set; }
        public static TimeService Time { get; private set; }
        public static CurrencyService Currency { get; private set; }
        public static InventoryService Inventory { get; private set; }
        public static LandProgressService Land { get; private set; }
        public static SeasonService Season { get; private set; }
        public static MissionService Missions { get; private set; }
        public static StoreService Store { get; private set; }
        public static TradingService Trading { get; private set; }
        public static LiveOpsService LiveOps { get; private set; }
        public static ProgressService Progress { get; private set; }
        public static IAdService Ads { get; set; }
        public static IPurchaseService Purchases { get; set; }
        public static IAnalytics Analytics { get; set; } = new LogAnalytics();
        public static OnlineService Online { get; private set; }
        public static ServiceRunner Runner { get; private set; }
        public static bool Ready { get; private set; }

        /// <summary>"A" or "B": this install's A/B test group (PRD TU-4, FB-4).</summary>
        public static string AbGroup { get; private set; } = "A";

        public static void Init()
        {
            if (Ready) return;
            Config = V2Config.Load();
            Time = new TimeService();
            Save = new SaveService();
            AbGroup = (Math.Abs(Save.Data.installId.GetHashCode()) % 2 == 0) ? "A" : "B";

            var go = new GameObject("V2 Services");
            UnityEngine.Object.DontDestroyOnLoad(go);
            Runner = go.AddComponent<ServiceRunner>();
            Online = go.AddComponent<OnlineService>();

            Currency = new CurrencyService(Save, Time, Config.balance);
            Inventory = new InventoryService(Save, Config.trading);
            Land = new LandProgressService(Save, Time, Config.balance);
            Season = new SeasonService(Save, Time, Config.season);
            Missions = new MissionService(Save, Time, Config.missions);
            Store = new StoreService(Save, Time, Config.store);
            Trading = new TradingService(Save, Time, Config.trading);
            LiveOps = new LiveOpsService(Save, Time, Config.liveOps);
            Progress = new ProgressService(Save, Config.balance);
            Ads = new SharedAdService { Seconds = Config.balance.adSeconds };
            Purchases = new MockPurchaseService();

            ApplyFeel();
            Ready = true;
            Svc.Analytics.Log("app_started", "install", Save.Data.installId.Substring(0, 8), "group", AbGroup);
            Online.Begin(Config.balance.backOfficeUrl, Config.balance.onlineCheckSeconds);
        }

        /// <summary>Called after the back office values arrived: lets services re-read lists that changed.</summary>
        /// <summary>Sound and vibration come from the back office only (Amit, 2026-12-21: no settings screen in the game).</summary>
        private static void ApplyFeel()
        {
            TerritoryIO.Gameplay.Haptics.Enabled = Config.balance.vibrationOn;
            Sfx.Enabled = Config.balance.soundOn;
        }

        public static void ConfigChanged()
        {
            Config.EnsureDefaults();
            Ads = Ads ?? new SharedAdService();
            if (Ads is SharedAdService s) s.Seconds = Config.balance.adSeconds;
            ApplyFeel();
            Missions.Refresh();
            Trading.Refresh();
        }
    }

    /// <summary>Keeps the services ticking across scenes: fuel coming back, auto-save, delayed calls.</summary>
    public class ServiceRunner : MonoBehaviour
    {
        private readonly List<(float time, Action act)> later = new List<(float, Action)>();
        private float nextSlowTick;

        public void After(float seconds, Action act) => later.Add((UnityEngine.Time.unscaledTime + seconds, act));

        private void Update()
        {
            for (int i = later.Count - 1; i >= 0; i--)
            {
                if (UnityEngine.Time.unscaledTime < later[i].time) continue;
                var a = later[i].act;
                later.RemoveAt(i);
                try { a?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
            }

            if (UnityEngine.Time.unscaledTime >= nextSlowTick)
            {
                nextSlowTick = UnityEngine.Time.unscaledTime + 1f;
                Svc.Currency.TickFuel();
                Svc.Missions.Refresh();
                Svc.Season.Refresh();
                Svc.Store.Refresh();
                Svc.Trading.Refresh();
                Svc.LiveOps.Refresh();
            }
            if (Svc.Save.Dirty) Svc.Save.SaveNow();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && Svc.Ready) Svc.Save.SaveNow();
        }

        private void OnApplicationQuit()
        {
            if (Svc.Ready) Svc.Save.SaveNow();
        }
    }

    /// <summary>
    /// Online check + back office: downloads BackOffice/settings_v2.json (made from the version 2 Excel file)
    /// when the game opens and every few seconds. Unlike version 1, the game still works offline (PRD:
    /// the lobby loads from the save; purchases, ads and the tournament are switched off with a message).
    /// The download's Date header gives the server time for live ops.
    /// </summary>
    public class OnlineService : MonoBehaviour
    {
        public bool IsOnline { get; private set; }
        public bool ForcedOffline;
        public bool ConfigLoaded { get; private set; }
        public string LastStatus { get; private set; } = "not checked";
        public event Action<bool> OnlineChanged;

        private const string CacheKey = "TerritoryIO.V2.BackOffice";
        private string url;
        private float interval = 30f;
        private float next;
        private bool busy;

        public void Begin(string url, float seconds)
        {
            this.url = url;
            interval = Mathf.Max(5f, seconds);
            string cached = PlayerPrefs.GetString(CacheKey, "");
            if (!string.IsNullOrEmpty(cached)) Apply(cached, false);
            IsOnline = Application.internetReachability != NetworkReachability.NotReachable;
            CheckNow();
        }

        public void CheckNow()
        {
            if (!busy) StartCoroutine(Run());
        }

        private void Update()
        {
            if (!busy && UnityEngine.Time.unscaledTime >= next) CheckNow();
        }

        private IEnumerator Run()
        {
            busy = true;
            bool ok = false;
            if (!ForcedOffline && !string.IsNullOrEmpty(url))
            {
                using (var req = UnityWebRequest.Get(url + "?t=" + DateTime.UtcNow.Ticks))
                {
                    req.timeout = 8;
                    yield return req.SendWebRequest();
                    ok = req.result == UnityWebRequest.Result.Success;
                    LastStatus = ok ? "back office loaded" : req.error;
                    string date = req.GetResponseHeader("Date");
                    DateTime server;
                    if (!string.IsNullOrEmpty(date) && DateTime.TryParse(date, null,
                            System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out server))
                    {
                        Svc.Time.ServerOffset = server - DateTime.UtcNow;
                        Svc.Time.HasServerTime = true;
                    }
                    if (ok)
                    {
                        string text = req.downloadHandler.text;
                        if (Apply(text, true)) PlayerPrefs.SetString(CacheKey, text);
                    }
                    else if (req.responseCode == 404)
                    {
                        ok = true; // the file is not on GitHub yet: we are online, defaults are used
                        LastStatus = "settings_v2.json not on GitHub yet, using the defaults";
                    }
                }
            }
            else LastStatus = ForcedOffline ? "offline (debug)" : "no back office url";
            busy = false;
            next = UnityEngine.Time.unscaledTime + (ok ? interval : 5f);
            if (ok != IsOnline)
            {
                IsOnline = ok;
                Svc.Analytics.Log(ok ? "online" : "offline", "status", LastStatus);
                OnlineChanged?.Invoke(ok);
            }
        }

        private bool Apply(string json, bool fresh)
        {
            try
            {
                JsonUtility.FromJsonOverwrite(json, Svc.Config);
                Svc.Config.EnsureDefaults(); // a sheet left empty keeps the built-in list
                ConfigLoaded = true;
                if (Svc.Ready) Svc.ConfigChanged();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Territory.io V2 back office: could not read settings_v2.json (" + e.Message + ")");
                return false;
            }
        }
    }

    /// <summary>Scene names of version 2 and how to move between them.</summary>
    public static class Scenes
    {
        public const string Boot = "V2_Boot";
        public const string Lobby = "V2_Lobby";
        public const string Round = "V2_Round";
        public const string Version1 = "SampleScene";

        public static void Load(string name)
        {
            if (Svc.Ready && Svc.Save.Dirty) Svc.Save.SaveNow();
            if (!Application.CanStreamedLevelBeLoaded(name))
            {
                Debug.LogError($"Territory.io V2: scene '{name}' is not in the build. In Unity use the menu " +
                               "Territory.io > Version 2 > Set up scenes.");
                return;
            }
            SceneManager.LoadScene(name);
        }
    }

    /// <summary>The Boot scene (PRD): starts the services, loads the save, shows a loading bar, then opens the Lobby.</summary>
    public class BootScene : MonoBehaviour
    {
        private RectTransform bar;

        private IEnumerator Start()
        {
            Screen.orientation = ScreenOrientation.Portrait;
            Application.targetFrameRate = 60;
            var canvas = Ui.Canvas("Boot", 0);
            var bg = Ui.Image(canvas.transform, "Sky", Theme.Sky);
            Ui.Stretch(bg.rectTransform);
            Ui.Label(canvas.transform, "TERRITORY.IO", 120, Theme.White, new Vector2(0.5f, 0.6f), Vector2.zero, new Vector2(1000, 200));
            Ui.Label(canvas.transform, "Version 2", 54, Theme.Cream, new Vector2(0.5f, 0.6f), new Vector2(0, -130), new Vector2(800, 80));
            var trough = Ui.Box(canvas.transform, "Bar", new Vector2(0.5f, 0.35f), Vector2.zero, new Vector2(700, 60), Theme.WoodDark);
            bar = Ui.Box(trough, "Fill", new Vector2(0f, 0.5f), new Vector2(0, 0), new Vector2(0, 44), Theme.Grass);
            bar.pivot = new Vector2(0, 0.5f);
            bar.anchoredPosition = new Vector2(8, 0);
            yield return null;

            SetBar(0.2f);
            Svc.Init();
            yield return null;
            SetBar(0.5f);
            float wait = 0f;
            while (!Svc.Online.ConfigLoaded && wait < 3f) // give the back office up to 3 s, then go on with what we have
            {
                wait += UnityEngine.Time.unscaledDeltaTime;
                SetBar(0.5f + 0.45f * wait / 3f);
                yield return null;
            }
            SetBar(1f);
            yield return null;
            Scenes.Load(Scenes.Lobby);
        }

        private void SetBar(float t) => bar.sizeDelta = new Vector2(684 * Mathf.Clamp01(t), 44);
    }
}
