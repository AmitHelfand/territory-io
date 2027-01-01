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
        public static NavigationService Nav { get; } = new NavigationService();
        public static bool Ready { get; private set; }

        /// <summary>"A" or "B": this install's A/B test group (PRD TU-4, FB-4).</summary>
        public static string AbGroup { get; private set; } = "A";

        /// <summary>Debug panel: play as the other A/B group until the app is closed.</summary>
        public static void DebugSwitchGroup() => AbGroup = AbGroup == "A" ? "B" : "A";

        public static void Init()
        {
            if (Ready) return;
            Config = V2Config.Load();
            // sharp picture: smooth edges (4x anti-aliasing), the phone's own resolution, a little extra detail on a PC
            TerritoryIO.View.DisplaySetup.Apply(4, 1.5f, 1f, true, 60);
            Application.quitting += TerritoryIO.View.DisplaySetup.Restore; // Editor: leaves the project's settings as they were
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
            if (Progress.RecoverProduce().Count > 0) Runner.After(1.5f, () => Toast.Show("The produce from your last game is in Trading"));
            Progress.CountClosedTry(MetricsStore.RecoverDraft());
            Online.Begin(Config.balance.backOfficeUrl, Config.balance.onlineCheckSeconds);
        }

        /// <summary>Debug panel: a new player, right away, without restarting the game.</summary>
        public static void ResetSave()
        {
            Nav.CloseAll();
            Time.DebugOffset = TimeSpan.Zero;
            Save.ResetAll();
            Currency.StartWallet();
            Land.StartLand();
            Season.Refresh();
            Missions.Refresh();
            Store.Refresh();
            Trading.Refresh();
            LiveOps.Refresh();
            ApplyFeel();
            Save.SaveNow();
            Scenes.Load(Scenes.Lobby);
        }

        /// <summary>Sound and vibration: the player's choice in Settings.</summary>
        private static void ApplyFeel()
        {
            TerritoryIO.Gameplay.Haptics.Enabled = Save.Data.haptics;
            Sfx.Enabled = Save.Data.sound;
        }

        /// <summary>Called after the back office values arrived: lets services re-read lists that changed.</summary>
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
                Svc.Missions.Refresh(); // before the season: missions auto-claimed at midnight still count for the season they were done in
                Svc.Season.Refresh();
                Svc.Store.Refresh();
                Svc.Trading.Refresh();
                Svc.LiveOps.Refresh();
                MetricsUploader.Tick(this);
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
}
