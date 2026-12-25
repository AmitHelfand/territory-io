using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace TerritoryIO.V2
{
    [Serializable] public class CropAmount { public string crop; public int amount; public CropAmount() { } public CropAmount(string c, int a) { crop = c; amount = a; } }
    [Serializable] public class CachedPrice { public string id; public string price; }
    [Serializable] public class FieldState { public int tile; public long plantedAt; }
    [Serializable] public class MissionState { public string id; public string type; public string category; public string text; public int target; public int progress; public int reward; public int state; public float exact; public bool shown; }
    [Serializable] public class OrderState { public string template; public long readyAt; public bool empty; public float scale; }
    [Serializable] public class EventProgress { public string key; public float best; public int kills; public int games; public bool claimed; public bool won; public bool seen; public long endsAt; public string type; }

    /// <summary>Everything version 2 remembers. Saved as JSON in persistentDataPath (PRD: versioned, auto-save on change).</summary>
    [Serializable]
    public class SaveData
    {
        public int version = SaveService.CurrentVersion;
        /// <summary>Longest distance ever in the Race event (PRD RC-6).</summary>
        public float raceBest;
        public string installId = "";
        public string playerName = "Farmer";
        public bool started;

        // currencies
        public int coins, gems, fuel, stars;
        public long fuelUpdatedAt;

        // inventory (produce)
        public List<CropAmount> inventory = new List<CropAmount>();
        public List<string> knownCrops = new List<string>();

        // land meta
        public int unlockedTiles;
        public int revealedTiles;
        public List<FieldState> fields = new List<FieldState>();

        // levels
        public int level = 1;
        public float levelProgress;
        public int levelTries;
        public int levelsPassed;
        /// <summary>A bonus level was won and not finished yet: it waits here, also when the app is closed.</summary>
        public bool bonusWaiting;
        public int gamesPlayed;
        public long firstGameAt; // when the first game started (the day number in the metrics)

        // season pass
        public int seasonId = -1;
        public int seasonPoints;
        public long goldPassUntil;
        public int goldSeason = -1; // the season the gold pass was bought in: it always covers that whole season (PRD PB-4)
        public List<int> claimedFree = new List<int>();
        public List<int> claimedGold = new List<int>();
        public bool seasonIntroSeen;
        public int endedLevel = -1; // level reached in the season that ended, until the player was told (-1 = nothing to tell)
        public int endedLost;       // rewards of that season that were not claimed in time

        public List<Reward> graceRewards = new List<Reward>(); // unclaimed rewards of the last season that can still be collected
        public long graceUntil;

        // tiers (lobby Tiers button dot)
        public int tierSeen;

        // daily missions
        public int missionDay = -1;
        public List<MissionState> missions = new List<MissionState>();

        // store
        public int giftDay = -1;
        public int giftsOpened;
        public int freeGemsStep;
        public long freeGemsCooldownUntil;
        public int promoDay = -1;
        public bool promoBought;
        public List<CachedPrice> priceCache = new List<CachedPrice>(); // last known store prices, shown while offline
        public bool noAds;

        // trading
        public int sellDay = -1;
        public List<CropAmount> soldToday = new List<CropAmount>();
        public List<CropAmount> exchangedToday = new List<CropAmount>(); // exchange rate id, times today
        public List<OrderState> orders = new List<OrderState>();
        public bool tradingNew;
        public List<CropAmount> lastDelivery = new List<CropAmount>();

        // produce on its way to Trading (PRD EL-5): the id of the last game whose produce was moved, and the
        // balances of the game being played now, delivered at the next start if the app was closed in the middle
        public string pendingTransferId = "";
        public List<CropAmount> pendingProduce = new List<CropAmount>();

        // live ops
        public List<EventProgress> events = new List<EventProgress>();

        // settings
        public bool sound = true;
        public bool haptics = true;
    }

    /// <summary>
    /// Loads and saves SaveData. Changes are saved at the end of the frame (MarkDirty), with a safe write:
    /// a temporary file is written first and then swapped in, so closing the app mid-save never corrupts it.
    /// </summary>
    public class SaveService
    {
        public const int CurrentVersion = 1;
        public SaveData Data { get; private set; }
        public bool Dirty { get; private set; }
        public event Action Saved;

        private readonly string path;

        public SaveService(string fileName = "territory_v2_save.json")
        {
            path = Path.Combine(Application.persistentDataPath, fileName);
            Load();
        }

        public void Load()
        {
            Data = null;
            try
            {
                if (File.Exists(path)) Data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
                else if (File.Exists(path + ".bak")) Data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path + ".bak"));
            }
            catch (Exception e)
            {
                Debug.LogWarning("Territory.io V2: save file unreadable, starting fresh (" + e.Message + ").");
            }
            if (Data == null) Data = new SaveData();
            Migrate(Data);
            if (string.IsNullOrEmpty(Data.installId)) Data.installId = Guid.NewGuid().ToString("N");
        }

        /// <summary>Upgrades older save files. Add a step here each time CurrentVersion goes up.</summary>
        private static void Migrate(SaveData d)
        {
            if (d.version < 1) d.version = 1;
            d.version = CurrentVersion;
        }

        public void MarkDirty() => Dirty = true;

        public void SaveNow()
        {
            Dirty = false;
            try
            {
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(Data));
                if (File.Exists(path))
                {
                    File.Copy(path, path + ".bak", true);
                    File.Delete(path);
                }
                File.Move(tmp, path);
                Saved?.Invoke();
            }
            catch (Exception e)
            {
                Debug.LogWarning("Territory.io V2: could not save (" + e.Message + ").");
            }
        }

        public void ResetAll()
        {
            string id = Data.installId;
            Data = new SaveData { installId = id };
            SaveNow();
        }

        public string FilePath => path;
    }
}
