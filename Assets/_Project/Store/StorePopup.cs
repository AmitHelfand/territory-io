using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TerritoryIO.V2
{
    /// <summary>
    /// The store pop-up (PRD Store): a roadside market stall over the dimmed lobby. Top to bottom: daily promo,
    /// gold season pass, 3 gem packs (real money), 3 coin offers (gems), 3 harvest offers, the free gems slot
    /// and the daily gift. X or a tap outside closes it.
    /// </summary>
    public class StorePopup : Screen2
    {
        private RectTransform content;
        private ScrollRect scroll;
        private readonly Dictionary<string, RectTransform> sections = new Dictionary<string, RectTransform>();
        private float openedAt;
        private string source;

        public void Init(string section)
        {
            source = string.IsNullOrEmpty(section) ? "lobby_button" : section == "gems" || section == "coins" ? "currency_tap" : "promo";
            openedAt = Time.unscaledTime;
            MakeCanvas(100);
            Ui.ScreenBackground(safe);
            card = Ui.Panel(safe, "Market", new Vector2(1000, 1700), null, out var inside);
            Ui.BackButton(card, Close); // its own screen with a back button (PRD lobby BB-5)
            // awning stripes on top of the stall (roadside market look)
            var awning = new GameObject("Awning", typeof(RectTransform)).GetComponent<RectTransform>();
            Ui.Rect(awning.gameObject, card, Ui.Top, new Vector2(0, -70), new Vector2(940, 60));
            for (int i = 0; i < 10; i++)
            {
                var s = Ui.Image(awning, "Stripe", i % 2 == 0 ? Theme.BarnRed : Theme.Cream, Icons.RoundedSmall);
                Ui.Rect(s.gameObject, awning, new Vector2(0, 0.5f), new Vector2(47 + i * 94, 0), new Vector2(94, 60));
            }
            awning.SetAsFirstSibling();
            content = Ui.ScrollList(inside, Ui.Center, new Vector2(0, -10), inside.sizeDelta - new Vector2(20, 40), 28, out scroll);
            Build();
            Svc.Store.OnChanged += Rebuild;
            Svc.Analytics.Log("store_opened", "source", source);
            Open();
            if (!string.IsNullOrEmpty(section)) StartCoroutine(ScrollTo(section));
        }

        private void OnDestroy()
        {
            if (Svc.Ready) Svc.Store.OnChanged -= Rebuild;
            Svc.Analytics?.Log("store_closed", "seconds", Mathf.RoundToInt(Time.unscaledTime - openedAt));
        }

        private void Rebuild()
        {
            if (this == null || content == null) return;
            float pos = scroll.verticalNormalizedPosition;
            Ui.Clear(content);
            sections.Clear();
            StartCoroutine(RebuildNext(pos));
        }

        private IEnumerator RebuildNext(float pos)
        {
            yield return null;
            Build();
            yield return null;
            scroll.verticalNormalizedPosition = pos;
        }

        private float W => content.parent is RectTransform p ? p.rect.width - 40 : 900;

        private void Build()
        {
            bool online = Svc.Online.IsOnline;
            if (!online)
            {
                var row = Ui.Row(content, W, 80);
                Ui.Label(row, "You're offline: buying is off until you're back online.", 34, Theme.BarnRed, Ui.Center, Vector2.zero, new Vector2(W, 80), TextAnchor.MiddleCenter, true, false);
            }
            Promo(); Pass();
            Fuel();
            Header("gems", "Gems");
            OfferRow(Svc.Store.Config.gemPacks, true);
            Header("coins", "Coins");
            OfferRow(Svc.Store.Config.coinOffers, false);
            Header("harvest", "Harvest");
            OfferRow(Svc.Store.HarvestToday(), false);
            FreeGems();
            Gift();
            Ui.Row(content, W, 40);
        }

        private void Header(string key, string title)
        {
            var row = Ui.Row(content, W, 80, "Header_" + key);
            var sign = Ui.Box(row, "Sign", Ui.Center, Vector2.zero, new Vector2(420, 76), Theme.Wood, 4f, true);
            Ui.Label(sign, title, 46, Theme.White, Ui.Center, Vector2.zero, new Vector2(400, 70));
            sections[key] = row;
            Svc.Analytics.Log("store_item_viewed", "section", key);
        }

        // ------------------------------------------------------------------ daily promo
        private void Promo()
        {
            var p = Svc.Store.TodaysPromo;
            if (p == null) return; // PRD DP-3: hidden, the layout closes the gap
            var row = Ui.Row(content, W, 300, "Promo");
            sections["promo"] = row;
            var box = Ui.Box(row, "Promo", Ui.Center, Vector2.zero, new Vector2(W, 290), Theme.Hex("#FFE7A8"));
            Ui.Ink(box, "Daily deal: " + p.title, 44, Ui.Top, new Vector2(0, -40), new Vector2(W - 60, 60), TextAnchor.MiddleCenter, false);
            float x = -(p.rewards.Count - 1) * 120f;
            foreach (var r in p.rewards) { Ui.RewardChip(box, r, Ui.Center, new Vector2(x + 30, 10), 70); x += 240f; }
            var tag = Ui.Box(box, "Tag", new Vector2(0, 1), new Vector2(80, -10), new Vector2(130, 64), Theme.BarnRed, 4f, true);
            Ui.Label(tag, p.tag, 34, Theme.White, Ui.Center, Vector2.zero, new Vector2(130, 60));
            Ui.Ink(box, "New deal in " + TimeService.Format(Svc.Store.UntilDailyReset), 28, Ui.Bottom, new Vector2(-230, 50), new Vector2(380, 50));
            if (Svc.Store.PromoBought)
                Ui.Label(box, "PURCHASED", 46, Theme.GrassDark, Ui.Bottom, new Vector2(220, 60), new Vector2(380, 80));
            else
            {
                var b = Ui.Button(box, Svc.Purchases.GetLocalizedPrice("promo_" + p.id, p.price), ButtonStyle.Primary, Ui.Bottom, new Vector2(220, 60), new Vector2(340, 100), () => Svc.Store.BuyPromo(ok => { if (ok) Toast.Show("Deal bought!"); }), 46);
                b.SetEnabled(Svc.Online.IsOnline, ButtonStyle.Primary);
            }
            Svc.Analytics.Log("daily_promo_shown", "id", p.id);
        }

        // ------------------------------------------------------------------ gold pass banner
        private void Pass()
        {
            var row = Ui.Row(content, W, 300, "Pass");
            sections["pass"] = row;
            var S = Svc.Season;
            var box = Ui.Box(row, "Pass", Ui.Center, Vector2.zero, new Vector2(W, 290), Theme.Hex("#F9D349"));
            Ui.Icon(box, Icons.Get("pass", Theme.Wheat), new Vector2(0, 0.5f), new Vector2(110, 20), 160);
            Ui.Ink(box, $"GOLD PASS  ·  {S.GoldDays:0} days", 46, new Vector2(0, 1), new Vector2(540, -45), new Vector2(620, 60), TextAnchor.MiddleLeft, false);
            Ui.Ink(box, "• " + string.Join("\n• ", S.GoldBenefits), 30, new Vector2(0, 0.5f), new Vector2(540, -10), new Vector2(620, 150), TextAnchor.MiddleLeft);
            if (S.GoldOwned)
                Ui.Label(box, $"Owned, {Mathf.CeilToInt((float)S.GoldLeft.TotalDays)} days left", 40, Theme.GrassDark, Ui.Bottom, new Vector2(200, 45), new Vector2(560, 70), TextAnchor.MiddleCenter, false, false);
            else
            {
                var b = Ui.Button(box, Svc.Purchases.GetLocalizedPrice(S.GoldProductId, S.GoldPrice), ButtonStyle.Premium, Ui.Bottom, new Vector2(300, 55), new Vector2(300, 96), () =>
                {
                    Svc.Analytics.Log("gold_pass_viewed", "source", "store");
                    Svc.Store.BuyGoldPass(ok => { if (ok) Toast.Show("Gold pass unlocked! Claim your gold rewards."); });
                }, 46);
                b.SetEnabled(Svc.Online.IsOnline, ButtonStyle.Premium);
            }
        }

        // ------------------------------------------------------------------ offer rows (crates and baskets)
        private void OfferRow(List<StoreOffer> offers, bool growIcons)
        {
            var row = Ui.Row(content, W, 380, "Offers");
            float cw = (W - 40) / 3f;
            for (int i = 0; i < Mathf.Min(3, offers.Count); i++)
            {
                var o = offers[i];
                float x = -cw + i * cw;
                var crate = Ui.Box(row, "Crate_" + o.id, Ui.Center, new Vector2(x, 0), new Vector2(cw - 16, 370), Theme.Wood);
                var face = crate.Find("Face");
                for (int k = 0; k < 3; k++) // crate planks
                {
                    var plank = Ui.Image(face, "Plank", Theme.WoodDark, Icons.White);
                    plank.rectTransform.anchorMin = new Vector2(0, 0.28f + k * 0.2f); plank.rectTransform.anchorMax = new Vector2(1, 0.28f + k * 0.2f);
                    plank.rectTransform.sizeDelta = new Vector2(0, 4);
                }
                float iconSize = growIcons ? 100 + 30 * i : 130;
                Ui.Icon(crate, Icons.ForReward(o.reward), Ui.Center, new Vector2(0, 70), iconSize);
                Ui.Label(crate, Fmt.Num(o.reward.amount) + (o.reward.type == "Produce" ? " " + Svc.Config.crops.Get(o.reward.crop).name : ""), 40, Theme.White, Ui.Center, new Vector2(0, -50), new Vector2(cw - 30, 60));
                if (!string.IsNullOrEmpty(o.tag))
                {
                    var tag = Ui.Box(crate, "Tag", Ui.Top, new Vector2(0, 6), new Vector2(cw - 50, 52), Theme.BarnRed, 3f, true);
                    Ui.Label(tag, o.tag, 28, Theme.White, Ui.Center, Vector2.zero, new Vector2(cw - 60, 50));
                }
                var offer = o;
                var price = Ui.Button(crate, Svc.Store.PriceLabel(o), o.priceCurrency == "RealMoney" ? ButtonStyle.Primary : ButtonStyle.Secondary, Ui.Bottom, new Vector2(0, 62), new Vector2(cw - 50, 96), () => Buy(offer), 40,
                    o.priceCurrency == "Gems" ? "gem" : o.priceCurrency == "Coins" ? "coin" : null);
                if (o.priceCurrency == "RealMoney") price.SetEnabled(Svc.Online.IsOnline, ButtonStyle.Primary);
                if (price.IconImage != null) price.IconImage.sprite = Icons.Get(price.IconImage.sprite.name, o.priceCurrency == "Gems" ? Theme.CurrencyColor(Currency.Gems) : Theme.CurrencyColor(Currency.Coins));
                StartCoroutine(Skeleton(price));
            }
        }

        /// <summary>PRD: prices show a loading skeleton until the store answers.</summary>
        private IEnumerator Skeleton(UButton b)
        {
            string label = b.Text.text;
            b.Text.text = "...";
            yield return new WaitForSecondsRealtime(0.25f);
            if (b.Text != null) b.Text.text = label;
        }

        private void Buy(StoreOffer o)
        {
            Svc.Store.BuyOffer(o, (ok, why) =>
            {
                if (ok) { Toast.Show("You got " + o.reward); Sfx.Play(Sfx.Kind.Claim); return; }
                if (why == "not_enough_gems") { Toast.Show("Not enough gems. Get more here:"); StartCoroutine(ScrollTo("gems")); }
                else if (why == "not_enough_coins") { Toast.Show("Not enough coins"); StartCoroutine(ScrollTo("coins")); }
            });
        }

        // ------------------------------------------------------------------ fuel (the lobby's fuel counter opens here, PRD lobby TB-4)
        private void Fuel()
        {
            Header("fuel", "Fuel");
            var b = Svc.Config.balance;
            var row = Ui.Row(content, W, 220, "Fuel");
            var box = Ui.Box(row, "Fuel", Ui.Center, Vector2.zero, new Vector2(W, 210), Theme.Hex("#FBE3C8"));
            Ui.Icon(box, Icons.Get("fuel", Theme.CurrencyColor(Currency.Fuel)), new Vector2(0, 0.5f), new Vector2(100, 0), 130);
            int fuel = Svc.Currency.Get(Currency.Fuel);
            Ui.Ink(box, $"Fuel {fuel}/{b.fuelMax}", 44, new Vector2(0, 0.5f), new Vector2(330, 30), new Vector2(300, 60), TextAnchor.MiddleLeft, false);
            var timer = Ui.Ink(box, "", 28, new Vector2(0, 0.5f), new Vector2(330, -30), new Vector2(300, 50), TextAnchor.MiddleLeft);
            StartCoroutine(FuelTimer(timer));
            var fill = Ui.Button(box, $"Fill  {b.fuelRefillGems}", ButtonStyle.Premium, new Vector2(1, 0.5f), new Vector2(b.fuelAdAmount > 0 ? -330 : -150, 0), new Vector2(230, 110), () =>
            {
                int missing = b.fuelMax - Svc.Currency.Get(Currency.Fuel);
                if (missing <= 0) { Toast.Show("Your tank is full"); return; }
                if (!Svc.Currency.TrySpend(Currency.Gems, b.fuelRefillGems, "fuel_refill")) { Toast.Show("Not enough gems. Get more here:"); StartCoroutine(ScrollTo("gems")); return; }
                Svc.Currency.Add(Currency.Fuel, missing, "fuel_refill");
                Sfx.Play(Sfx.Kind.Claim);
                Rebuild();
            }, 40, "gem");
            if (fill.IconImage != null) fill.IconImage.sprite = Icons.Get("gem", Theme.CurrencyColor(Currency.Gems));
            if (b.fuelAdAmount > 0)
            {
                var ad = Ui.Button(box, $"+{b.fuelAdAmount}", ButtonStyle.Ad, new Vector2(1, 0.5f), new Vector2(-110, 0), new Vector2(180, 110), () =>
                    Svc.Ads.ShowRewarded("fuel_refill", ok =>
                    {
                        if (!ok) { Toast.Show("The ad didn't play. Try again later."); return; }
                        Svc.Currency.Add(Currency.Fuel, b.fuelAdAmount, "fuel_ad");
                        Rebuild();
                    }), 44, "ad");
                ad.SetEnabled(Svc.Online.IsOnline, ButtonStyle.Ad);
            }
        }

        private IEnumerator FuelTimer(Text t)
        {
            while (t != null)
            {
                t.text = Svc.Currency.Get(Currency.Fuel) >= Svc.Currency.FuelMax ? "Tank full" : "+1 in " + TimeService.Format(Svc.Currency.UntilNextFuel());
                yield return new WaitForSecondsRealtime(0.5f);
            }
        }

        // ------------------------------------------------------------------ free gems slot
        private void FreeGems()
        {
            var row = Ui.Row(content, W, 220, "FreeGems");
            sections["freegems"] = row;
            var box = Ui.Box(row, "FreeGems", Ui.Center, Vector2.zero, new Vector2(W, 210), Theme.Hex("#F4D9F0"));
            Ui.Icon(box, Icons.Get("gem", Theme.CurrencyColor(Currency.Gems)), new Vector2(0, 0.5f), new Vector2(100, 0), 130);
            var S = Svc.Store;
            int steps = S.Config.freeGemSteps.Count;
            if (S.FreeGemsAvailable)
            {
                Ui.Ink(box, $"Free gems  ·  step {S.FreeGemsStep + 1} of {steps}", 40, new Vector2(0, 0.5f), new Vector2(390, 30), new Vector2(420, 60), TextAnchor.MiddleLeft, false);
                Ui.Ink(box, "Watch an ad, get gems. Each ad gives more.", 28, new Vector2(0, 0.5f), new Vector2(390, -30), new Vector2(420, 60), TextAnchor.MiddleLeft);
                var b = Ui.Button(box, $"+{S.FreeGemsAmount}", ButtonStyle.Ad, new Vector2(1, 0.5f), new Vector2(-150, 0), new Vector2(240, 120), () => S.WatchForGems(ok => { if (ok) Toast.Show("Gems added!"); }), 52, "ad");
                b.SetEnabled(Svc.Online.IsOnline, ButtonStyle.Ad);
            }
            else
            {
                Ui.Ink(box, "Free gems are back in", 38, new Vector2(0, 0.5f), new Vector2(390, 25), new Vector2(420, 60), TextAnchor.MiddleLeft, false);
                var t = Ui.Ink(box, TimeService.Format(S.FreeGemsCooldown), 48, new Vector2(0, 0.5f), new Vector2(390, -35), new Vector2(420, 60), TextAnchor.MiddleLeft, false);
                StartCoroutine(Countdown(t, () => S.FreeGemsCooldown));
            }
        }

        // ------------------------------------------------------------------ daily gift
        private void Gift()
        {
            var row = Ui.Row(content, W, 300, "Gift");
            sections["gift"] = row;
            var S = Svc.Store;
            var box = Ui.Box(row, "Gift", Ui.Center, Vector2.zero, new Vector2(W, 290), Theme.Hex("#DDF3C8"));
            var icon = Ui.Icon(box, Icons.Get("gift", S.GiftsDone ? Theme.Disabled : Theme.BarnRed), new Vector2(0, 0.5f), new Vector2(150, 0), 200);
            if (!S.GiftsDone) icon.gameObject.AddComponent<Wiggle>();
            if (S.GiftsDone)
            {
                Ui.Ink(box, "Next free gift in", 40, new Vector2(0, 0.5f), new Vector2(560, 30), new Vector2(520, 60), TextAnchor.MiddleLeft, false);
                var t = Ui.Ink(box, TimeService.Format(S.UntilDailyReset), 52, new Vector2(0, 0.5f), new Vector2(560, -35), new Vector2(520, 70), TextAnchor.MiddleLeft, false);
                StartCoroutine(Countdown(t, () => S.UntilDailyReset));
                return;
            }
            bool free = S.FreeGiftReady;
            Ui.Ink(box, free ? "Daily gift: FREE" : $"Another gift ({S.AdGiftsLeft} left today)", 40, new Vector2(0, 0.5f), new Vector2(560, 50), new Vector2(520, 60), TextAnchor.MiddleLeft, false);
            Ui.Ink(box, "Tap to open. What's inside?", 30, new Vector2(0, 0.5f), new Vector2(560, -5), new Vector2(520, 50), TextAnchor.MiddleLeft);
            var b = Ui.Button(box, free ? "OPEN" : "OPEN", free ? ButtonStyle.Primary : ButtonStyle.Ad, new Vector2(1, 0), new Vector2(-170, 70), new Vector2(260, 100), () => OpenGift(icon.rectTransform), 46, free ? null : "ad");
            if (!free) b.SetEnabled(Svc.Online.IsOnline, ButtonStyle.Ad);
        }

        private void OpenGift(RectTransform icon)
        {
            Svc.Store.OpenGift(r =>
            {
                if (r == null) return;
                StartCoroutine(GiftReveal(icon, r));
            });
        }

        private IEnumerator GiftReveal(RectTransform icon, Reward r)
        {
            var holder = new GameObject("Reveal", typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(safe, false); Ui.Stretch(holder);
            Ui.Dim(holder, null);
            var big = Ui.Icon(holder, Icons.Get("gift", Theme.BarnRed), Ui.Center, Vector2.zero, 360);
            for (float t = 0; t < 0.6f; t += Time.unscaledDeltaTime)
            {
                big.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 50f) * 12f);
                yield return null;
            }
            Sfx.Play(Sfx.Kind.Claim);
            big.sprite = Icons.ForReward(r);
            big.rectTransform.localRotation = Quaternion.identity;
            yield return Tween.PopIn(big.rectTransform, 0.3f);
            Ui.Label(holder, "You got " + r, 70, Theme.White, Ui.Center, new Vector2(0, -280), new Vector2(1000, 120));
            yield return new WaitForSecondsRealtime(1.4f);
            Destroy(holder.gameObject);
        }

        private IEnumerator Countdown(Text t, Func<TimeSpan> left)
        {
            while (t != null)
            {
                var l = left();
                t.text = TimeService.Format(l);
                if (l.TotalSeconds <= 0) { Svc.Store.Refresh(); Rebuild(); yield break; }
                yield return new WaitForSecondsRealtime(1f);
            }
        }

        private IEnumerator ScrollTo(string key)
        {
            yield return null;
            yield return null;
            RectTransform target;
            if (!sections.TryGetValue(key, out target) || target == null) yield break;
            Canvas.ForceUpdateCanvases();
            float contentH = content.rect.height, viewH = ((RectTransform)scroll.viewport).rect.height;
            if (contentH <= viewH) yield break;
            float y = -target.anchoredPosition.y - target.rect.height * 0.5f;
            float goal = 1f - Mathf.Clamp01(y / (contentH - viewH));
            for (float t = 0; t < 0.3f; t += Time.unscaledDeltaTime)
            {
                scroll.verticalNormalizedPosition = Mathf.Lerp(scroll.verticalNormalizedPosition, goal, t / 0.3f);
                yield return null;
            }
            scroll.verticalNormalizedPosition = goal;
        }
    }
}
