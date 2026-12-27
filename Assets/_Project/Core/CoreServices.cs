using System;
using System.Collections.Generic;
using UnityEngine;

namespace TerritoryIO.V2
{
    // ------------------------------------------------------------------------------------------ time
    /// <summary>
    /// The one clock every timer and daily reset uses (PRD: mockable clock). Uses the server's time once the
    /// back office download told us the difference (PRD LC-8: changing the phone's clock does not cheat events),
    /// plus a debug offset (the debug panel's "+1 hour" / "+1 day").
    /// </summary>
    public class TimeService
    {
        public TimeSpan ServerOffset = TimeSpan.Zero;
        public TimeSpan DebugOffset = TimeSpan.Zero;
        public bool HasServerTime;

        public DateTime UtcNow => DateTime.UtcNow + ServerOffset + DebugOffset;
        public long Now => ToUnix(UtcNow);

        public static long ToUnix(DateTime utc) => (long)(utc - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
        public static DateTime FromUnix(long s) => new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(s);

        /// <summary>Day number that changes at resetHourUtc every day (the daily reset).</summary>
        public int DayIndex(float resetHourUtc) => (int)Math.Floor((Now - resetHourUtc * 3600.0) / 86400.0);

        public TimeSpan UntilNextReset(float resetHourUtc)
        {
            long next = (long)((DayIndex(resetHourUtc) + 1) * 86400.0 + resetHourUtc * 3600.0);
            return TimeSpan.FromSeconds(Math.Max(0, next - Now));
        }

        public static string Format(TimeSpan t)
        {
            if (t.TotalSeconds < 0) t = TimeSpan.Zero;
            if (t.TotalDays >= 1) return $"{(int)t.TotalDays}d {t.Hours}h";
            if (t.TotalHours >= 1) return $"{(int)t.TotalHours}h {t.Minutes:00}m";
            return $"{t.Minutes}:{t.Seconds:00}";
        }
    }

    // ------------------------------------------------------------------------------------------ currencies
    public enum Currency { Coins, Gems, Fuel, Stars }

    /// <summary>Coins, Gems, Fuel and Stars (PRD: Get, Add, TrySpend, OnCurrencyChanged). Fuel comes back over time.</summary>
    public class CurrencyService
    {
        public event Action<Currency, int, int> OnCurrencyChanged; // currency, old, new

        private readonly SaveService save;
        private readonly TimeService time;
        private readonly BalanceConfig cfg;
        private SaveData D => save.Data;

        public CurrencyService(SaveService save, TimeService time, BalanceConfig cfg)
        {
            this.save = save; this.time = time; this.cfg = cfg;
            StartWallet();
        }

        /// <summary>A new player's first coins, gems and fuel (also after the debug panel's reset).</summary>
        public void StartWallet()
        {
            if (D.started) return;
            D.started = true;
            D.coins = cfg.startCoins; D.gems = cfg.startGems; D.fuel = cfg.fuelMax; D.stars = cfg.startStars;
            D.fuelUpdatedAt = time.Now;
            save.MarkDirty();
        }

        public int FuelMax => cfg.fuelMax;

        public int Get(Currency c)
        {
            switch (c)
            {
                case Currency.Coins: return D.coins;
                case Currency.Gems: return D.gems;
                case Currency.Fuel: return D.fuel;
                default: return D.stars;
            }
        }

        private void Set(Currency c, int v)
        {
            int old = Get(c);
            if (old == v) return;
            switch (c)
            {
                case Currency.Coins: D.coins = v; break;
                case Currency.Gems: D.gems = v; break;
                case Currency.Fuel:
                    if (old >= cfg.fuelMax && v < cfg.fuelMax) D.fuelUpdatedAt = time.Now; // regen clock starts now
                    D.fuel = v; break;
                default: D.stars = v; break;
            }
            save.MarkDirty();
            OnCurrencyChanged?.Invoke(c, old, v);
        }

        public void Add(Currency c, int amount, string source = "")
        {
            if (amount == 0) return;
            Set(c, Mathf.Max(0, Get(c) + amount));
            Svc.Analytics.Log("currency_changed", "currency", c.ToString(), "delta", amount, "source", source);
        }

        public bool TrySpend(Currency c, int amount, string reason = "")
        {
            if (amount <= 0) return true;
            if (Get(c) < amount) return false;
            Set(c, Get(c) - amount);
            if (c == Currency.Gems) Svc.Analytics.Log("gems_spent", "item", reason, "amount", amount);
            return true;
        }

        /// <summary>Gives back fuel for the time that passed (also the time the app was closed).</summary>
        public void TickFuel()
        {
            if (D.fuel >= cfg.fuelMax) { D.fuelUpdatedAt = time.Now; return; }
            double per = Math.Max(1, cfg.fuelRegenMinutes * 60.0);
            long passed = time.Now - D.fuelUpdatedAt;
            if (passed < per) return;
            int gained = (int)(passed / per);
            int nv = Mathf.Min(cfg.fuelMax, D.fuel + gained);
            D.fuelUpdatedAt += (long)(gained * per);
            Set(Currency.Fuel, nv);
            if (nv >= cfg.fuelMax) D.fuelUpdatedAt = time.Now;
        }

        public TimeSpan UntilNextFuel()
        {
            if (D.fuel >= cfg.fuelMax) return TimeSpan.Zero;
            double per = Math.Max(1, cfg.fuelRegenMinutes * 60.0);
            return TimeSpan.FromSeconds(Math.Max(0, D.fuelUpdatedAt + per - time.Now));
        }

        /// <summary>Gives a reward of any type (coins, gems, fuel, stars, season points, produce).</summary>
        public void Grant(Reward r, string source)
        {
            if (r == null || r.amount <= 0) return;
            switch (r.type)
            {
                case "Coins": Add(Currency.Coins, r.amount, source); break;
                case "Gems": Add(Currency.Gems, r.amount, source); break;
                case "Fuel": Add(Currency.Fuel, r.amount, source); break;
                case "Stars": Add(Currency.Stars, r.amount, source); break;
                case "SeasonPoints": Svc.Season.AddPoints(r.amount, source); break;
                case "Produce": Svc.Inventory.Add(r.crop, r.amount, source); break;
                default: Debug.LogWarning("Territory.io V2: unknown reward type " + r.type); break;
            }
        }
    }

    // ------------------------------------------------------------------------------------------ inventory
    /// <summary>All produce (PRD IV-1): shared by Trading, the Store's harvest offers and the missions.</summary>
    public class InventoryService
    {
        /// <summary>crop, delta, reason (PRD IV-3: every change raises an event).</summary>
        public event Action<string, int, string> OnInventoryChanged;

        private readonly SaveService save;
        private readonly TradingConfig cfg;
        private SaveData D => save.Data;

        public InventoryService(SaveService save, TradingConfig cfg) { this.save = save; this.cfg = cfg; }

        private CropAmount Find(string crop, bool create)
        {
            foreach (var c in D.inventory) if (c.crop == crop) return c;
            if (!create) return null;
            var n = new CropAmount(crop, 0);
            D.inventory.Add(n);
            if (!D.knownCrops.Contains(crop)) D.knownCrops.Add(crop);
            return n;
        }

        public int Get(string crop) => Find(crop, false)?.amount ?? 0;
        public IReadOnlyList<CropAmount> All => D.inventory;

        /// <summary>How much more of this crop fits (PRD IV-2: no limit unless the back office sets one).</summary>
        public int Room(string crop) => cfg.inventoryCapPerCrop > 0 ? Mathf.Max(0, cfg.inventoryCapPerCrop - Get(crop)) : int.MaxValue;
        public int Capacity => cfg.inventoryCapPerCrop;

        /// <summary>Adds produce. Returns how much fitted (the per-crop capacity, when set).</summary>
        public int Add(string crop, int amount, string reason)
        {
            if (string.IsNullOrEmpty(crop) || amount <= 0) return 0;
            var c = Find(crop, true);
            int added = Mathf.Min(Room(crop), amount);
            if (added <= 0) return 0;
            c.amount += added;
            save.MarkDirty();
            OnInventoryChanged?.Invoke(crop, added, reason);
            Svc.Analytics.Log("inventory_changed", "crop", crop, "delta", added, "reason", reason);
            return added;
        }

        public bool TrySpend(string crop, int amount, string reason)
        {
            var c = Find(crop, false);
            if (c == null || c.amount < amount) return false;
            c.amount -= amount;
            save.MarkDirty();
            OnInventoryChanged?.Invoke(crop, -amount, reason);
            Svc.Analytics.Log("inventory_changed", "crop", crop, "delta", -amount, "reason", reason);
            return true;
        }
    }

    // ------------------------------------------------------------------------------------------ events
    /// <summary>Gameplay events (PRD architecture). Missions, metrics and analytics listen to these.</summary>
    public static class GameEventBus
    {
        /// <summary>Kills made so far in this loop (1 = first kill of the loop).</summary>
        public static event Action<int> OnOpponentKilled;
        /// <summary>Land captured in percentage points, and true when it came from closing one loop.</summary>
        public static event Action<float, bool> OnLandCaptured;
        public static event Action<int> OnLevelPassed;
        public static event Action<int> OnCornHarvested;
        public static event Action<int> OnCornSold;
        /// <summary>The finished game's summary.</summary>
        public static event Action<GameResult> OnRoundEnded;

        public static void OpponentKilled(int killsThisLoop) => OnOpponentKilled?.Invoke(killsThisLoop);
        public static void LandCaptured(float pct, bool singleLoop) => OnLandCaptured?.Invoke(pct, singleLoop);
        public static void LevelPassed(int level) => OnLevelPassed?.Invoke(level);
        public static void CornHarvested(int n) => OnCornHarvested?.Invoke(n);
        public static void CornSold(int n) => OnCornSold?.Invoke(n);
        public static void RoundEnded(GameResult r) => OnRoundEnded?.Invoke(r);
    }

    // ------------------------------------------------------------------------------------------ analytics
    public interface IAnalytics
    {
        void Log(string evt, params object[] keyValues);
    }

    /// <summary>Log-only analytics (PRD): writes to the Console and keeps the last 300 for the debug panel.</summary>
    public class LogAnalytics : IAnalytics
    {
        public readonly List<string> Recent = new List<string>();
        public bool ToConsole = true;

        public void Log(string evt, params object[] kv)
        {
            var sb = new System.Text.StringBuilder(evt);
            for (int i = 0; i + 1 < kv.Length; i += 2) sb.Append(' ').Append(kv[i]).Append('=').Append(kv[i + 1]);
            string line = $"{DateTime.Now:HH:mm:ss} {sb}";
            Recent.Add(line);
            if (Recent.Count > 300) Recent.RemoveAt(0);
            if (ToConsole) Debug.Log("[analytics] " + sb);
        }
    }

    // ------------------------------------------------------------------------------------------ ads
    /// <summary>PRD: IAdService with ShowRewarded and ShowInterstitial. onComplete(true) = watched, give the reward.</summary>
    public interface IAdService
    {
        bool IsAvailable(string placement);
        /// <param name="seconds">Length of the placeholder ad; 0 = the usual balance.adSeconds. A real ad's length is set per placement in LevelPlay.</param>
        void ShowRewarded(string placement, Action<bool> onComplete, float seconds = 0f);
        void ShowInterstitial(string placement, Action onClosed);
    }

    /// <summary>
    /// Uses version 1's ad service (the placeholder ad screen in the Editor, Unity LevelPlay on phones once the
    /// back office has the keys), so version 2 needs no extra ad setup. The debug panel can make the next ad fail.
    /// </summary>
    public class SharedAdService : IAdService
    {
        public bool FailNext;
        public float Seconds = 15f;
        /// <summary>True while an ad is on screen (timers like the revive countdown wait).</summary>
        public static bool Showing;

        public bool IsAvailable(string placement) => Svc.Online.IsOnline;

        public SharedAdService() => Showing = false;

        public void ShowRewarded(string placement, Action<bool> onComplete, float seconds = 0f)
        {
            Svc.Analytics.Log("ad_rewarded_requested", "placement", placement);
            if (FailNext || !Svc.Online.IsOnline)
            {
                FailNext = false;
                onComplete?.Invoke(false);
                return;
            }
            Showing = true;
            TerritoryIO.Gameplay.Ads.Service.ShowRewarded(placement, seconds > 0f ? seconds : Seconds, true, ok =>
            {
                Showing = false;
                Svc.Analytics.Log(ok ? "ad_rewarded_completed" : "ad_rewarded_failed", "placement", placement);
                onComplete?.Invoke(ok);
            });
        }

        public void ShowInterstitial(string placement, Action onClosed)
        {
            if (Svc.Save.Data.noAds || !Svc.Online.IsOnline) { onClosed?.Invoke(); return; }
            TerritoryIO.Gameplay.Ads.Service.ShowRewarded(placement, Svc.Config.balance.interstitialSeconds, true, _ => onClosed?.Invoke());
        }
    }

    // ------------------------------------------------------------------------------------------ purchases
    /// <summary>PRD: IPurchaseService (mock now): Buy, GetLocalizedPrice, RestorePurchases.</summary>
    public interface IPurchaseService
    {
        void Buy(string productId, Action<bool> onDone);
        /// <summary>The price in the player's currency, or null while the store has not answered yet.</summary>
        string GetLocalizedPrice(string productId, string fallback);
        /// <summary>Asks the store for its prices (again).</summary>
        void RefreshPrices();
        void RestorePurchases(Action<int> onDone);
    }

    /// <summary>
    /// Pretend store: every purchase works after a short wait, and prices arrive a moment after they are asked for
    /// (the debug panel can make the next purchase fail, or make the prices unavailable).
    /// </summary>
    public class MockPurchaseService : IPurchaseService
    {
        public bool FailNext;
        public bool PricesUnavailable;
        private bool pricesReady;
        public readonly HashSet<string> Owned = new HashSet<string>();

        public void Buy(string productId, Action<bool> onDone)
        {
            bool ok = !FailNext && Svc.Online.IsOnline;
            FailNext = false;
            Svc.Runner.After(0.6f, () =>
            {
                if (ok) Owned.Add(productId);
                onDone?.Invoke(ok);
            });
        }

        public string GetLocalizedPrice(string productId, string fallback) => pricesReady && !PricesUnavailable ? fallback : null;

        public void RefreshPrices()
        {
            if (!pricesReady) Svc.Runner.After(0.6f, () => { if (Svc.Online.IsOnline) pricesReady = true; });
        }

        public void RestorePurchases(Action<int> onDone) => Svc.Runner.After(0.5f, () => onDone?.Invoke(0));
    }
}
