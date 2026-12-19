using System;
using System.Collections.Generic;
using UnityEngine;

namespace TerritoryIO.V2
{
    /// <summary>
    /// The Trading page's rules (PRD TR-1..11): Sell produce for coins (prices and a daily cap per crop from config),
    /// an Orders board (NPC requests in a fixed number of slots, refill after a cooldown, skip allowed), and
    /// Exchange (produce for other items at config rates). Crafting is open in the PRD: only a placeholder.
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
            if (D.sellDay != day) { D.sellDay = day; D.soldToday.Clear(); save.MarkDirty(); }
            while (D.orders.Count < cfg.orderSlots) D.orders.Add(new OrderState { empty = true, readyAt = 0 });
            if (D.orders.Count > cfg.orderSlots) D.orders.RemoveRange(cfg.orderSlots, D.orders.Count - cfg.orderSlots);
            bool changed = false;
            for (int i = 0; i < D.orders.Count; i++)
            {
                var o = D.orders[i];
                if (o.empty && time.Now >= o.readyAt)
                {
                    var t = PickTemplate(i);
                    if (t == null) continue;
                    o.template = t.id; o.empty = false; changed = true;
                }
            }
            if (changed) { save.MarkDirty(); OnChanged?.Invoke(); }
        }

        // ------------------------------------------------------------------ sell
        public int Price(string crop) => Svc.Config.crops.Get(crop).sellPrice;

        public int SoldToday(string crop)
        {
            foreach (var s in D.soldToday) if (s.crop == crop) return s.amount;
            return 0;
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
            bool found = false;
            foreach (var s in D.soldToday) if (s.crop == crop) { s.amount += amount; found = true; }
            if (!found) D.soldToday.Add(new CropAmount(crop, amount));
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

        public static List<CropAmount> Needs(OrderTemplate t)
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
            if (o.empty) return false;
            foreach (var n in Needs(Template(o.template))) if (Svc.Inventory.Get(n.crop) < n.amount) return false;
            return true;
        }

        public bool Fulfill(OrderState o)
        {
            if (!CanFulfill(o)) return false;
            var t = Template(o.template);
            foreach (var n in Needs(t))
            {
                Svc.Inventory.TrySpend(n.crop, n.amount, "order_" + t.id);
                if (cfg.ordersCountAsSell && n.crop == "corn") GameEventBus.CornSold(n.amount);
            }
            Svc.Currency.Grant(t.reward, "order_" + t.id);
            Empty(o);
            Svc.Analytics.Log("trade_completed", "mode", "order", "order", t.id, "reward", t.reward.ToString());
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

        private OrderTemplate PickTemplate(int slot)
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

        public bool Exchange(ExchangeRate rate)
        {
            if (!Svc.Inventory.TrySpend(rate.giveCrop, rate.giveAmount, "exchange_" + rate.id)) return false;
            Svc.Currency.Grant(rate.get, "exchange_" + rate.id);
            Svc.Analytics.Log("trade_completed", "mode", "exchange", "rate", rate.id);
            OnChanged?.Invoke();
            return true;
        }
    }
}
