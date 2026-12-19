using System;
using System.Collections.Generic;
using UnityEngine;

namespace TerritoryIO.V2
{
    /// <summary>
    /// The store's rules (PRD Store): catalog from config, purchases through IPurchaseService, the daily promo,
    /// the gold pass, gem packs, coin offers (paid in gems), harvest offers, the free gems slot (1, 2, 3 gems for
    /// rewarded ads, then a 24 h timer) and the daily gift (first free, then N for a rewarded ad).
    /// </summary>
    public class StoreService
    {
        public event Action<string> OnPurchaseStarted;
        public event Action<string> OnPurchaseSucceeded;
        public event Action<string> OnPurchaseFailed;
        public event Action<Reward> OnDailyGiftClaimed;
        public event Action OnChanged;

        private readonly SaveService save;
        private readonly TimeService time;
        private readonly StoreConfig cfg;
        private SaveData D => save.Data;

        public StoreService(SaveService save, TimeService time, StoreConfig cfg) { this.save = save; this.time = time; this.cfg = cfg; }

        public StoreConfig Config => cfg;
        private int Day => time.DayIndex(cfg.giftResetHourUtc);

        public void Refresh()
        {
            int day = Day;
            if (D.giftDay != day) { D.giftDay = day; D.giftsOpened = 0; save.MarkDirty(); OnChanged?.Invoke(); }
            if (D.promoDay != day) { D.promoDay = day; D.promoBought = false; save.MarkDirty(); OnChanged?.Invoke(); }
            if (D.freeGemsStep >= cfg.freeGemSteps.Count && D.freeGemsCooldownUntil > 0 && time.Now >= D.freeGemsCooldownUntil)
            {
                D.freeGemsStep = 0; D.freeGemsCooldownUntil = 0; save.MarkDirty(); OnChanged?.Invoke();
            }
        }

        public TimeSpan UntilDailyReset => time.UntilNextReset(cfg.giftResetHourUtc);

        // ------------------------------------------------------------------ daily promo
        public DailyPromo TodaysPromo => cfg.showDailyPromo && cfg.promos.Count > 0 ? cfg.promos[Mathf.Abs(Day) % cfg.promos.Count] : null;
        public bool PromoBought => D.promoBought;

        public void BuyPromo(Action<bool> done)
        {
            var p = TodaysPromo;
            if (p == null || D.promoBought) { done?.Invoke(false); return; }
            Purchase("promo_" + p.id, ok =>
            {
                if (ok)
                {
                    foreach (var r in p.rewards) Svc.Currency.Grant(r, "daily_promo");
                    D.promoBought = true;
                    save.MarkDirty();
                    Svc.Analytics.Log("daily_promo_purchased", "id", p.id);
                }
                done?.Invoke(ok);
            });
        }

        // ------------------------------------------------------------------ gold pass
        public void BuyGoldPass(Action<bool> done)
        {
            Purchase(Svc.Season.GoldProductId, ok =>
            {
                if (ok) Svc.Season.UnlockGoldPass();
                done?.Invoke(ok);
            });
        }

        // ------------------------------------------------------------------ offers
        /// <summary>Buys an offer in its price currency. Returns a short reason when it can't ("not enough gems").</summary>
        public void BuyOffer(StoreOffer o, Action<bool, string> done)
        {
            Svc.Analytics.Log("store_item_clicked", "item", o.id);
            if (o.priceCurrency == "RealMoney")
            {
                Purchase(o.id, ok =>
                {
                    if (ok) Svc.Currency.Grant(o.reward, "store_" + o.id);
                    done?.Invoke(ok, ok ? "" : "Purchase failed");
                });
                return;
            }
            var cur = o.priceCurrency == "Coins" ? Currency.Coins : Currency.Gems;
            int price = Mathf.RoundToInt(o.price);
            if (!Svc.Currency.TrySpend(cur, price, o.id))
            {
                done?.Invoke(false, cur == Currency.Gems ? "not_enough_gems" : "not_enough_coins");
                return;
            }
            Svc.Currency.Grant(o.reward, "store_" + o.id);
            Svc.Analytics.Log("purchase_succeeded", "item", o.id, "price", price, "currency", cur);
            done?.Invoke(true, "");
        }

        /// <summary>The 3 harvest offers shown today (fixed, or rotating every day).</summary>
        public List<StoreOffer> HarvestToday()
        {
            var list = cfg.harvestOffers;
            if (cfg.harvestRotation != "rotate" || list.Count <= 3) return list.GetRange(0, Mathf.Min(3, list.Count));
            var res = new List<StoreOffer>();
            int start = (Mathf.Abs(Day) * 3) % list.Count;
            for (int i = 0; i < 3; i++) res.Add(list[(start + i) % list.Count]);
            return res;
        }

        public string PriceLabel(StoreOffer o)
        {
            if (o.priceCurrency == "RealMoney") return Svc.Purchases.GetLocalizedPrice(o.id, "$" + o.price.ToString("0.00"));
            return Mathf.RoundToInt(o.price).ToString();
        }

        private void Purchase(string productId, Action<bool> done)
        {
            if (!Svc.Online.IsOnline) { Toast.Show("You're offline: purchases are off"); done?.Invoke(false); return; }
            OnPurchaseStarted?.Invoke(productId);
            Svc.Purchases.Buy(productId, ok =>
            {
                if (ok) OnPurchaseSucceeded?.Invoke(productId); else { OnPurchaseFailed?.Invoke(productId); Toast.Show("Purchase cancelled. Nothing was charged."); }
                OnChanged?.Invoke();
                done?.Invoke(ok);
            });
        }

        // ------------------------------------------------------------------ free gems slot
        public int FreeGemsStep => D.freeGemsStep;
        public bool FreeGemsAvailable => D.freeGemsStep < cfg.freeGemSteps.Count;
        public int FreeGemsAmount => FreeGemsAvailable ? cfg.freeGemSteps[D.freeGemsStep] : 0;
        public TimeSpan FreeGemsCooldown => TimeSpan.FromSeconds(Math.Max(0, D.freeGemsCooldownUntil - time.Now));

        public void WatchForGems(Action<bool> done)
        {
            if (!FreeGemsAvailable) { done?.Invoke(false); return; }
            int step = D.freeGemsStep, gems = FreeGemsAmount;
            Svc.Analytics.Log("ad_gems_offered", "step", step + 1, "gems", gems);
            Svc.Ads.ShowRewarded("store_free_gems", ok =>
            {
                if (!ok) { Toast.Show("The ad didn't play. Try again in a moment."); done?.Invoke(false); return; }
                Svc.Currency.Add(Currency.Gems, gems, "free_gems_ad");
                D.freeGemsStep++;
                if (D.freeGemsStep >= cfg.freeGemSteps.Count) D.freeGemsCooldownUntil = time.Now + (long)(cfg.freeGemsCooldownHours * 3600);
                save.MarkDirty();
                Svc.Analytics.Log("ad_gems_claimed", "step", step + 1, "gems", gems);
                OnChanged?.Invoke();
                done?.Invoke(true);
            });
        }

        // ------------------------------------------------------------------ daily gift
        public bool FreeGiftReady => D.giftsOpened == 0;
        public bool AdGiftReady => D.giftsOpened >= 1 && D.giftsOpened <= cfg.adGiftsPerDay;
        public bool GiftsDone => D.giftsOpened > cfg.adGiftsPerDay;
        public int AdGiftsLeft => Mathf.Max(0, cfg.adGiftsPerDay - Mathf.Max(0, D.giftsOpened - 1));

        /// <summary>Opens the next gift: the free one, or the next one after a rewarded ad.</summary>
        public void OpenGift(Action<Reward> done)
        {
            if (GiftsDone) { done?.Invoke(null); return; }
            if (FreeGiftReady) { done?.Invoke(GiveGift(cfg.freeGiftTable, "free")); return; }
            Svc.Ads.ShowRewarded("store_ad_gift", ok =>
            {
                if (!ok) { Toast.Show("The ad didn't play, so the gift stays locked."); done?.Invoke(null); return; }
                done?.Invoke(GiveGift(cfg.adGiftTable, "ad"));
            });
        }

        private Reward GiveGift(List<WeightedReward> table, string kind)
        {
            float total = 0; foreach (var w in table) total += Mathf.Max(0, w.weight);
            float r = UnityEngine.Random.value * total;
            Reward pick = table.Count > 0 ? table[table.Count - 1].reward : new Reward("Coins", 10);
            foreach (var w in table) { r -= Mathf.Max(0, w.weight); if (r <= 0) { pick = w.reward; break; } }
            D.giftsOpened++;
            Svc.Currency.Grant(pick, "daily_gift_" + kind);
            save.MarkDirty();
            Svc.Analytics.Log("daily_gift_opened", "kind", kind, "reward", pick.ToString());
            OnDailyGiftClaimed?.Invoke(pick);
            OnChanged?.Invoke();
            return pick;
        }

        /// <summary>The lobby Store button's dot: the free gift is waiting (PRD DG-7).</summary>
        public bool HasDot => FreeGiftReady;

        public void DebugGiftAvailable() { D.giftsOpened = 0; save.MarkDirty(); OnChanged?.Invoke(); }
        public void DebugRotatePromo() { Svc.Time.DebugOffset += TimeSpan.FromDays(1); Refresh(); }
    }
}
