using System;
using System.Collections.Generic;
using UnityEngine;

namespace TerritoryIO.V2
{
    /// <summary>
    /// The Trading page's rules (PRD TR-1..11): Sell produce for coins (prices and a daily cap per crop from config),
    /// an Orders board (NPC requests in a fixed number of slots, refill after a cooldown, skip allowed), and
    /// Exchange (produce for other items at config rates, with a daily limit). Crafting is open in the PRD: only a placeholder.
    /// Order size and pay follow one formula from config: the table's numbers, growing with the player's level.
    /// </summary>
    public class TradingService
    {
        public event Action OnChanged;

        private readonly SaveService save;
        private readonly TimeService time;
        private readonly TradingConfig cfg;
        private SaveData D => save.Data;

        public TradingService(SaveService save, TimeService time, TradingConfig cfg) { this.save = save; this.time = time; this.cfg = cfg; }

        public TradingConfig Config => cfg;
        public bool HasNew => D.tradingNew;
        public void SeenNew() { if (D.tradingNew) { D.tradingNew = false; save.MarkDirty(); } }

        public void Refresh()
        {
            int day = time.DayIndex(cfg.resetHourUtc);
            if (D.sellDay != day) { D.sellDay = day; D.soldToday.Clear(); D.exchangedToday.Clear(); save.MarkDirty(); OnChanged?.Invoke(); }
            while (D.orders.Count < cfg.orderSlots) D.orders.Add(new OrderState { empty = true, readyAt = 0 });
            if (D.orders.Count > cfg.orderSlots) D.orders.RemoveRange(cfg.orderSlots, D.orders.Count - cfg.orderSlots);
            bool changed = false;
            foreach (var o in D.orders)
            {
                if (!o.empty && Template(o.template) == null) { o.empty = true; o.readyAt = 0; } // the order was taken out of the table
                if (o.empty && time.Now >= o.readyAt)
                {
                    var t = PickTemplate();
                    if (t == null) continue;
                    o.template = t.id; o.empty = false; o.scale = ScaleNow(); changed = true;
                }
            }
            if (changed) { save.MarkDirty(); OnChanged?.Invoke(); }
        }

        public void DebugNewOrders()
        {
            foreach (var o in D.orders) { o.empty = true; o.readyAt = 0; }
            Refresh();
        }

        // ------------------------------------------------------------------ sell
        public int Price(string crop) => Svc.Config.crops.Get(crop).sellPrice;

        public TimeSpan UntilDailyReset => time.UntilNextReset(cfg.resetHourUtc);

        private static int Count(List<CropAmount> list, string id)
        {
            foreach (var c in list) if (c.crop == id) return c.amount;
            return 0;
        }

        private static void AddCount(List<CropAmount> list, string id, int n)
        {
            foreach (var c in list) if (c.crop == id) { c.amount += n; return; }
            list.Add(new CropAmount(id, n));
        }

        public int SoldToday(string crop)
        {
            return Count(D.soldToday, crop);
        }

        public int SellLeftToday(string crop) => cfg.dailySellCapPerCrop <= 0 ? int.MaxValue : Mathf.Max(0, cfg.dailySellCapPerCrop - SoldToday(crop));

        public int MaxSell(string crop) => Mathf.Min(Svc.Inventory.Get(crop), SellLeftToday(crop));

        public bool Sell(string crop, int amount, out int coins)
        {
            coins = 0;
            amount = Mathf.Min(amount, MaxSell(crop));
            if (amount <= 0 || !Svc.Inventory.TrySpend(crop, amount, "sell")) return false;
            coins = amount * Price(crop);
            Svc.Currency.Add(Currency.Coins, coins, "sell_" + crop);
            AddCount(D.soldToday, crop, amount);
            save.MarkDirty();
            if (crop == "corn") GameEventBus.CornSold(amount);
            Svc.Analytics.Log("trade_completed", "mode", "sell", "crop", crop, "amount", amount, "reward", coins);
            OnChanged?.Invoke();
            return true;
        }

        // ------------------------------------------------------------------ orders
        public IReadOnlyList<OrderState> Orders => D.orders;

        public OrderTemplate Template(string id)
        {
            foreach (var t in cfg.orderTemplates) if (t.id == id) return t;
            return null;
        }

        /// <summary>What an order asks for: the table's amounts times the order's size.</summary>
        public List<CropAmount> Needs(OrderState o)
        {
            var list = Needs(Template(o.template));
            foreach (var n in list) n.amount = Mathf.Max(1, Mathf.RoundToInt(n.amount * Scale(o)));
            return list;
        }

        /// <summary>What an order pays (PRD TR-7): table reward x order size x orderRewardPercent.</summary>
        public Reward RewardOf(OrderState o)
        {
            var t = Template(o.template);
            if (t == null) return new Reward("Coins", 0);
            return new Reward(t.reward.type, Mathf.Max(1, Mathf.RoundToInt(t.reward.amount * Scale(o) * cfg.orderRewardPercent / 100f)), t.reward.crop);
        }

        private static float Scale(OrderState o) => o.scale > 0f ? o.scale : 1f;

        /// <summary>The size of a new order at the player's level.</summary>
        public float ScaleNow()
        {
            float percent = 100f + cfg.orderGrowthPer10Levels * (Svc.Progress.PlayerLevel - 1) / 10f;
            return Mathf.Clamp(percent, 1f, Mathf.Max(100f, cfg.orderMaxPercent)) / 100f;
        }

        private static List<CropAmount> Needs(OrderTemplate t)
        {
            var res = new List<CropAmount>();
            if (t == null) return res;
            string[] c = t.crops.Split(','), a = t.amounts.Split(',');
            for (int i = 0; i < c.Length; i++)
            {
                int n = i < a.Length && int.TryParse(a[i].Trim(), out var v) ? v : 10;
                res.Add(new CropAmount(c[i].Trim(), n));
            }
            return res;
        }

        public bool CanFulfill(OrderState o)
        {
            if (o.empty || Template(o.template) == null) return false;
            foreach (var n in Needs(o)) if (Svc.Inventory.Get(n.crop) < n.amount) return false;
            return HasRoomFor(RewardOf(o));
        }

        public bool Fulfill(OrderState o)
        {
            if (!CanFulfill(o)) return false;
            var t = Template(o.template);
            var needs = Needs(o);
            var pay = RewardOf(o);
            foreach (var n in needs)
            {
                Svc.Inventory.TrySpend(n.crop, n.amount, "order_" + t.id);
                if (cfg.ordersCountAsSell && n.crop == "corn") GameEventBus.CornSold(n.amount);
            }
            Svc.Currency.Grant(pay, "order_" + t.id);
            Empty(o);
            foreach (var n in needs)
                Svc.Analytics.Log("trade_completed", "mode", "order", "order", t.id, "crop", n.crop, "amount", n.amount, "reward", pay.ToString());
            return true;
        }

        public void Skip(OrderState o)
        {
            if (!cfg.allowSkip || o.empty) return;
            Svc.Analytics.Log("order_skipped", "order", o.template);
            Empty(o);
        }

        private void Empty(OrderState o)
        {
            o.empty = true;
            o.template = "";
            o.readyAt = time.Now + (long)(cfg.orderCooldownMinutes * 60);
            save.MarkDirty();
            OnChanged?.Invoke();
        }

        public TimeSpan UntilRefill(OrderState o) => TimeSpan.FromSeconds(Math.Max(0, o.readyAt - time.Now));

        /// <summary>The slot's cooldown is over but no order fits yet: the player knows too few crops.</summary>
        public bool WaitsForNewCrop(OrderState o) => o.empty && time.Now >= o.readyAt;

        private OrderTemplate PickTemplate()
        {
            var pool = cfg.orderTemplates.FindAll(t =>
            {
                if (D.orders.Exists(o => !o.empty && o.template == t.id)) return false;
                if (!cfg.ordersOnlyKnownCrops) return true;
                foreach (var n in Needs(t)) if (!D.knownCrops.Contains(n.crop) && n.crop != Svc.Config.crops.playerCrop) return false;
                return true;
            });
            if (pool.Count == 0) return null;
            float total = 0; foreach (var t in pool) total += Mathf.Max(0.01f, t.weight);
            float r = UnityEngine.Random.value * total;
            foreach (var t in pool) { r -= Mathf.Max(0.01f, t.weight); if (r <= 0) return t; }
            return pool[pool.Count - 1];
        }

        // ------------------------------------------------------------------ exchange
        public IReadOnlyList<ExchangeRate> Rates => cfg.exchange;

        /// <summary>Swaps left today (PRD 9: what produce turns into is limited). No limit = int.MaxValue.</summary>
        public int ExchangesLeft(ExchangeRate rate) => rate.dailyLimit <= 0 ? int.MaxValue : Mathf.Max(0, rate.dailyLimit - Count(D.exchangedToday, rate.id));

        public bool HasRoomFor(Reward r) => r.type != "Produce" || Svc.Inventory.Room(r.crop) >= r.amount;

        public bool CanExchange(ExchangeRate rate) => Svc.Inventory.Get(rate.giveCrop) >= rate.giveAmount && ExchangesLeft(rate) > 0 && HasRoomFor(rate.get);

        public bool Exchange(ExchangeRate rate)
        {
            if (!CanExchange(rate)) return false;
            if (!Svc.Inventory.TrySpend(rate.giveCrop, rate.giveAmount, "exchange_" + rate.id)) return false;
            Svc.Currency.Grant(rate.get, "exchange_" + rate.id);
            AddCount(D.exchangedToday, rate.id, 1);
            save.MarkDirty();
            Svc.Analytics.Log("trade_completed", "mode", "exchange", "rate", rate.id, "crop", rate.giveCrop, "amount", rate.giveAmount, "reward", rate.get.ToString());
            OnChanged?.Invoke();
            return true;
        }
    }
}
