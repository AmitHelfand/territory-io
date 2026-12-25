using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TerritoryIO.V2
{
    /// <summary>
    /// The store (PRD Store): a roadside market stall that pops up over the dimmed lobby and never covers all of
    /// it. X or a tap outside closes it. Top to bottom: daily promo, gold pass, 3 gem packs (real money), 3 coin
    /// offers (gems), 3 harvest offers, fuel (the lobby's fuel counter opens it), free gems, daily gift.
    /// UI only: every rule lives in StoreService.
    /// </summary>
    public class StorePopup : Screen2
    {
        internal const float AwningH = 150f;

        private RectTransform content;
        private ScrollRect scroll;
        private readonly Dictionary<string, RectTransform> sections = new Dictionary<string, RectTransform>();
        private float openedAt, W, nextViewCheck;
        private bool rebuilding;

        /// <summary>What is on the shelves now, to log each thing once when the player really sees it.</summary>
        private readonly List<(string section, string item, RectTransform rect, Action extra)> shelf = new List<(string, string, RectTransform, Action)>();
        private readonly HashSet<string> seen = new HashSet<string>();

        public void Init(string section)
        {
            openedAt = Time.unscaledTime;
            MakeCanvas(100);
            Ui.Dim(canvas.transform, Close).SetAsFirstSibling(); // the whole screen, also behind a notch
            BuildStall();
            Build();
            Svc.Store.OnChanged += Rebuild;
            Svc.Online.OnlineChanged += OnlineChanged;
            Svc.Analytics.Log("store_opened", "source", Source(section));
            Open();
            StartCoroutine(LoadPrices());
            if (!string.IsNullOrEmpty(section)) StartCoroutine(ScrollTo(section));
        }

        /// <summary>PRD Store 9: lobby button, currency tap, offer or promo.</summary>
        private static string Source(string section)
        {
            switch (section)
            {
                case null: case "": return "lobby_button";
                case "gems": case "coins": case "fuel": return "currency_tap";
                case "promo": return "promo";
                default: return "offer";
            }
        }

        private void OnDestroy()
        {
            if (Svc.Ready)
            {
                Svc.Store.OnChanged -= Rebuild;
                Svc.Online.OnlineChanged -= OnlineChanged;
            }
            Svc.Analytics?.Log("store_closed", "seconds", Mathf.RoundToInt(Time.unscaledTime - openedAt));
        }

        // ------------------------------------------------------------------ the stall
        private void BuildStall()
        {
            Vector2 room = Ui.SafeSize();
            // the lobby's top bar and a strip of the farm stay visible around the stall (PRD PS-1)
            var size = new Vector2(Mathf.Min(960, room.x - 60), Mathf.Min(1640, room.y - 360));
            var hit = Ui.Image(safe, "Stall", new Color(0, 0, 0, 0), Icons.White);
            hit.raycastTarget = true; // a tap on the stall itself must not close it
            card = Ui.Rect(hit.gameObject, safe, Ui.Center, new Vector2(0, -56), size);

            float postH = size.y - 40;
            Ui.Box(card, "PostLeft", new Vector2(0, 0), new Vector2(14, 0), new Vector2(46, postH), Theme.WoodDark, 5f, true);
            Ui.Box(card, "PostRight", new Vector2(1, 0), new Vector2(-14, 0), new Vector2(46, postH), Theme.WoodDark, 5f, true);
            var board = Ui.Box(card, "Board", Ui.Bottom, new Vector2(0, 34), new Vector2(size.x - 70, size.y - 90), Theme.Cream);
            var counter = Ui.Box(card, "Counter", Ui.Bottom, Vector2.zero, new Vector2(size.x, 60), Theme.Wood, 5f, true);
            Plank(counter, 0.5f);

            var listSize = new Vector2(size.x - 90, size.y - 34 - 90 - AwningH + 24);
            W = listSize.x - 24;
            content = Ui.ScrollList(board, Ui.Bottom, new Vector2(0, 34), listSize, 24, out scroll);

            Awning(card, size.x + 12);
            var sign = Ui.Box(card, "Sign", Ui.Top, new Vector2(0, 34), new Vector2(430, 112), Theme.Wood);
            Plank(sign, 0.5f);
            Ui.Label(sign, "Market", 64, Theme.White, Ui.Center, Vector2.zero, new Vector2(420, 100));
            Ui.Float(sign, false);
            var x = Ui.CloseButton(card, new Vector2(14, 34), Close);
            x.Root.name = "Close";
        }

        /// <summary>The striped awning with a scalloped edge (also used by the Trading page, PRD TR-3).</summary>
        internal static void Awning(RectTransform parent, float width)
        {
            var root = new GameObject("Awning", typeof(RectTransform));
            var rt = Ui.Rect(root, parent, Ui.Top, Vector2.zero, new Vector2(width, AwningH));
            const int stripes = 9;
            float s = width / stripes, straight = AwningH - s * 0.5f;
            for (int pass = 0; pass < 2; pass++) // the dark outline first, then the colours
            for (int i = 0; i < stripes; i++)
            {
                float grow = pass == 0 ? 6f : 0f;
                Color c = pass == 0 ? Theme.Outline : i % 2 == 0 ? Theme.BarnRed : Theme.White;
                float cx = (i + 0.5f) * s;
                var end = Ui.Image(rt, "Scallop", c, Icons.CircleSprite);
                Ui.Rect(end.gameObject, rt, new Vector2(0, 1), Vector2.zero, new Vector2(s + grow * 2, s + grow * 2)).pivot = Ui.Center;
                end.rectTransform.anchoredPosition = new Vector2(cx, -straight);
                var strip = Ui.Image(rt, "Stripe", c, Icons.White);
                Ui.Rect(strip.gameObject, rt, new Vector2(0, 1), new Vector2(cx - s * 0.5f - grow, grow), new Vector2(s + grow * 2, straight + grow));
            }
        }

        internal static void Plank(RectTransform box, float height, float line = 4f)
        {
            var p = Ui.Image(box, "Plank", Theme.WoodDark, Icons.White).rectTransform;
            p.anchorMin = new Vector2(0, height); p.anchorMax = new Vector2(1, height);
            p.sizeDelta = new Vector2(-16, line);
        }

        // ------------------------------------------------------------------ content
        private void OnlineChanged(bool online) => Rebuild();

        /// <summary>Redraws the shelves on the next frame, once, however many things changed in this one.</summary>
        private void Rebuild()
        {
            if (this == null || content == null || rebuilding) return;
            rebuilding = true;
            StartCoroutine(RebuildNext());
        }

        private IEnumerator RebuildNext()
        {
            yield return null;
            rebuilding = false;
            Vector2 pos = content.anchoredPosition;
            foreach (Transform old in content) old.gameObject.SetActive(false); // out of the layout now, destroyed at the end of the frame
            Ui.Clear(content);
            Build();
            Canvas.ForceUpdateCanvases();
            content.anchoredPosition = pos;
        }

        private void Build()
        {
            sections.Clear();
            shelf.Clear();
            if (!Svc.Online.IsOnline)
            {
                var row = Ui.Row(content, W, 84, "Offline");
                var box = Ui.Box(row, "Box", Ui.Center, Vector2.zero, new Vector2(W, 80), Theme.BarnRed, 4f, true);
                Ui.Label(box, "You're offline: buying and ads are off until you're back online.", 28, Theme.White, Ui.Center, Vector2.zero, new Vector2(W - 20, 76));
            }
            Promo();
            Pass();
            Header("gems", "Gems");
            OfferRow("gems", Svc.Store.Config.gemPacks);
            Header("coins", "Coins");
            OfferRow("coins", Svc.Store.Config.coinOffers);
            Header("harvest", "Harvest");
            OfferRow("harvest", Svc.Store.HarvestToday());
            Fuel();
            FreeGems();
            Gift();
        }

        private RectTransform Banner(string section, float height, Color color, Action onTap = null)
        {
            var v = BannerView.Create(content, section, W, height, color, onTap);
            if (!sections.ContainsKey(section)) sections[section] = v.Row;
            return v.Box;
        }

        /// <summary>A timer on a shelf reached zero: new promo, new gift, or gems back at step 1.</summary>
        private void TimerEnded() { Svc.Store.Refresh(); Rebuild(); }

        private void Header(string key, string title)
        {
            var row = Ui.Row(content, W, 72, "Header_" + key);
            var sign = Ui.Box(row, "Sign", Ui.Center, Vector2.zero, new Vector2(360, 70), Theme.Wood, 4f, true);
            Ui.Label(sign, title, 44, Theme.White, Ui.Center, Vector2.zero, new Vector2(350, 66));
            sections[key] = row;
        }

        private static void Clicked(string section, string item) => Svc.Analytics.Log("store_item_clicked", "section", section, "item", item);

        // ------------------------------------------------------------------ 6.1 daily promo
        private void Promo()
        {
            var S = Svc.Store;
            var p = S.TodaysPromo;
            if (p == null) return; // PRD DP-3: hidden, the layout closes the gap
            bool bought = S.PromoBought;
            var box = Banner("promo", 300, bought ? Theme.PaperGreen : Theme.PaperGold);
            Ui.Ink(box, "Daily deal: " + p.title, 44, Ui.Top, new Vector2(p.tag == "" ? 0 : 60, -20), new Vector2(W - 200, 60), TextAnchor.MiddleCenter, false);
            float step = Mathf.Min(230f, (W - 60) / Mathf.Max(1, p.rewards.Count)), x = -(p.rewards.Count - 1) * step * 0.5f;
            foreach (var r in p.rewards) { Ui.RewardChip(box, r, Ui.Center, new Vector2(x, 14), 76); x += step; }
            if (!string.IsNullOrEmpty(p.tag))
            {
                var tag = Ui.Box(box, "Tag", new Vector2(0, 1), new Vector2(18, -18), new Vector2(140, 66), Theme.BarnRed, 4f, true);
                Ui.Label(tag, p.tag, 36, Theme.White, Ui.Center, Vector2.zero, new Vector2(140, 60));
            }
            var t = Ui.Ink(box, "", 32, new Vector2(0, 0), new Vector2(30, 40), new Vector2(W - 340, 50), TextAnchor.MiddleLeft);
            CountdownView.On(t, () => S.UntilDailyReset, l => "New deal in " + TimeService.Format(l), TimerEnded);
            if (bought) Ui.Label(box, "PURCHASED", 46, Theme.Grass, new Vector2(1, 0), new Vector2(-24, 30), new Vector2(290, 70));
            else
            {
                string product = StoreService.ProductId(p);
                var plate = BannerView.Plate(box, "", ButtonStyle.Primary, new Vector2(1, 0), new Vector2(-24, 22), new Vector2(270, 100), 48);
                PriceView.On(plate, product, p.price);
                Ui.Tappable(box, () =>
                {
                    Clicked("promo", product);
                    S.BuyPromo(ok => { if (ok && this != null) StartCoroutine(Reveal(p.rewards, null)); });
                });
            }
            shelf.Add(("promo", StoreService.ProductId(p), box, () => Svc.Analytics.Log("daily_promo_shown", "id", p.id)));
        }

        // ------------------------------------------------------------------ 6.2 gold pass
        private void Pass()
        {
            var S = Svc.Season;
            var box = Banner("pass", 320, Theme.Premium);
            Ui.Icon(box, Icons.Get("pass", Theme.Wheat), new Vector2(0, 0.5f), new Vector2(20, 10), 160);
            Ui.Label(box, "GOLD PASS", 54, Theme.White, new Vector2(0, 1), new Vector2(200, -18), new Vector2(W - 220, 64), TextAnchor.MiddleLeft);
            Ui.Ink(box, "• " + string.Join("\n• ", S.GoldBenefits), 30, new Vector2(0, 1), new Vector2(200, -86), new Vector2(W - 220, 124), TextAnchor.UpperLeft);
            if (S.GoldOwned)
            {
                int days = Mathf.CeilToInt((float)S.GoldLeft.TotalDays);
                Ui.Label(box, $"OWNED  ·  {days} {(days == 1 ? "day" : "days")} left", 44, Theme.Grass, new Vector2(1, 0), new Vector2(-28, 30), new Vector2(W - 230, 70), TextAnchor.MiddleRight);
            }
            else
            {
                Ui.Ink(box, $"Valid for {S.GoldDays:0.#} days", 34, new Vector2(0, 0), new Vector2(200, 44), new Vector2(W - 510, 50), TextAnchor.MiddleLeft, false);
                var plate = BannerView.Plate(box, "", ButtonStyle.Primary, new Vector2(1, 0), new Vector2(-24, 22), new Vector2(270, 100), 48);
                PriceView.On(plate, S.GoldProductId, S.GoldPrice);
                Ui.Tappable(box, () =>
                {
                    Clicked("pass", S.GoldProductId);
                    Svc.Store.BuyGoldPass(ok => { if (ok) { Toast.Show("Gold pass unlocked! Claim your gold rewards."); Sfx.Play(Sfx.Kind.Claim); } });
                });
            }
            shelf.Add(("pass", S.GoldProductId, box, () => Svc.Analytics.Log("gold_pass_viewed", "source", "store")));
        }

        // ------------------------------------------------------------------ 6.3 to 6.5 crates and baskets
        private void OfferRow(string section, List<StoreOffer> offers)
        {
            var row = Ui.Row(content, W, StoreContainerView.Height, "Offers_" + section);
            float w = (W - StoreContainerView.Gap * 2) / 3f;
            for (int i = 0; i < Mathf.Min(3, offers.Count); i++)
            {
                var o = offers[i];
                var v = StoreContainerView.Create(row, o, i, w, section == "harvest", box => { Clicked(section, o.id); Buy(o, box.Box); });
                shelf.Add((section, o.id, v.Box, null));
            }
        }

        private void Buy(StoreOffer o, RectTransform from)
        {
            Vector3 at = from.position;
            Svc.Store.BuyOffer(o, (ok, why) =>
            {
                if (this == null) return; // closed while the store was answering; the goods were given anyway
                if (ok)
                {
                    if (o.priceCurrency == "RealMoney") { StartCoroutine(Reveal(new List<Reward> { o.reward }, null)); return; }
                    Toast.Show("You got " + Describe(o.reward));
                    Sfx.Play(Sfx.Kind.Claim);
                    FlyToLobby(o.reward, at);
                    return;
                }
                if (why == "not_enough_gems") { Toast.Show("Not enough gems. Get more here:"); StartCoroutine(ScrollTo("gems")); }
                else if (why == "not_enough_coins") { Toast.Show("Not enough coins. Get more here:"); StartCoroutine(ScrollTo("coins")); }
            });
        }

        private static string Describe(Reward r) => r.type == "Produce" ? $"{r.amount} {Svc.Config.crops.Get(r.crop).name}" : r.ToString();

        // ------------------------------------------------------------------ prices
        /// <summary>Asks for prices, and keeps asking while some are missing (PRD Store 8: skeleton, then retry).</summary>
        private IEnumerator LoadPrices()
        {
            while (true)
            {
                Svc.Purchases.RefreshPrices();
                yield return new WaitForSecondsRealtime(Mathf.Max(0.5f, Svc.Store.Config.priceRetrySeconds));
            }
        }

        // ------------------------------------------------------------------ fuel (the lobby's fuel counter opens it, PRD lobby TB-4)
        private void Fuel()
        {
            Header("fuel", "Fuel");
            var b = Svc.Config.balance;
            var box = Banner("fuel", 190, Theme.PaperOrange);
            Ui.Icon(box, Icons.Get("fuel", Theme.CurrencyColor(Currency.Fuel)), new Vector2(0, 0.5f), new Vector2(24, 0), 120);
            bool ad = b.fuelAdAmount > 0;
            float textW = W - 170 - (ad ? 430 : 260);
            var amount = Ui.Ink(box, "", 42, new Vector2(0, 0.5f), new Vector2(166, 28), new Vector2(textW, 60), TextAnchor.MiddleLeft, false);
            var timer = Ui.Ink(box, "", 28, new Vector2(0, 0.5f), new Vector2(166, -30), new Vector2(textW, 50), TextAnchor.MiddleLeft);
            CountdownView.On(amount, () => TimeSpan.Zero, _ => $"Fuel {Svc.Currency.Get(Currency.Fuel)}/{Svc.Currency.FuelMax}");
            CountdownView.On(timer, () => Svc.Currency.UntilNextFuel(), l => l <= TimeSpan.Zero ? "Tank full" : "+1 in " + TimeService.Format(l));
            var fill = Ui.Button(box, $"Fill  {b.fuelRefillGems}", ButtonStyle.Premium, new Vector2(1, 0.5f), new Vector2(ad ? -210 : -24, 0), new Vector2(220, 110), () =>
            {
                Clicked("fuel", "fuel_refill");
                string why = Svc.Store.RefillFuel();
                if (why == "tank_full") Toast.Show("Your tank is full");
                else if (why == "not_enough_gems") { Toast.Show("Not enough gems. Get more here:"); StartCoroutine(ScrollTo("gems")); }
                else Sfx.Play(Sfx.Kind.Claim);
            }, 40, "gem");
            fill.HitPad(8, 8, 11, 11);
            shelf.Add(("fuel", "fuel_refill", box, null));
            if (!ad) return;
            var watch = Ui.Button(box, $"+{b.fuelAdAmount}", ButtonStyle.Ad, new Vector2(1, 0.5f), new Vector2(-24, 0), new Vector2(170, 110), () =>
            {
                Clicked("fuel", "fuel_ad");
                Svc.Store.WatchForFuel(null);
            }, 44, "ad");
            if (!Svc.Online.IsOnline) watch.SetStyle(ButtonStyle.Disabled);
        }

        // ------------------------------------------------------------------ 6.7 free gems for a rewarded ad
        private void FreeGems()
        {
            var S = Svc.Store;
            var box = Banner("freegems", 200, Theme.PaperPink);
            Ui.Icon(box, Icons.Get("gem", S.FreeGemsAvailable ? Theme.CurrencyColor(Currency.Gems) : Theme.Disabled), new Vector2(0, 0.5f), new Vector2(24, 0), 130);
            float textW = W - 180 - 280;
            if (!S.FreeGemsAvailable)
            {
                Ui.Ink(box, "More free gems in", 38, new Vector2(0, 0.5f), new Vector2(180, 36), new Vector2(W - 200, 60), TextAnchor.MiddleLeft, false);
                var t = Ui.Ink(box, "", 54, new Vector2(0, 0.5f), new Vector2(180, -30), new Vector2(W - 200, 70), TextAnchor.MiddleLeft, false);
                CountdownView.On(t, () => S.FreeGemsCooldown, CountdownView.Clock, TimerEnded);
                return;
            }
            int step = S.FreeGemsStep + 1, gems = S.FreeGemsAmount;
            Ui.Ink(box, "Free gems", 44, new Vector2(0, 0.5f), new Vector2(180, 48), new Vector2(textW, 60), TextAnchor.MiddleLeft, false);
            Ui.Ink(box, $"Watch an ad, get {gems} {(gems == 1 ? "gem" : "gems")}.\nStep {step} of {S.Config.freeGemSteps.Count}", 28, new Vector2(0, 0.5f), new Vector2(180, -26), new Vector2(textW, 80), TextAnchor.MiddleLeft);
            var plate = BannerView.Plate(box, $"+{gems}", ButtonStyle.Ad, new Vector2(1, 0.5f), new Vector2(-24, 0), new Vector2(240, 120), 56, "ad");
            if (!Svc.Online.IsOnline) plate.SetStyle(ButtonStyle.Disabled); // still tappable: a toast says why (PRD FG-6)
            Ui.Tappable(box, () =>
            {
                Clicked("freegems", "step_" + step);
                Vector3 at = plate.Root.position;
                S.WatchForGems(ok =>
                {
                    if (!ok) return;
                    Toast.Show($"+{gems} {(gems == 1 ? "gem" : "gems")}!");
                    if (this != null) FlyToLobby(new Reward("Gems", gems), at);
                });
            });
            shelf.Add(("freegems", "step_" + step, box, () => Svc.Analytics.Log("ad_gems_offered", "step", step, "gems", gems)));
        }

        // ------------------------------------------------------------------ 6.6 daily gift
        private void Gift()
        {
            var S = Svc.Store;
            var box = Banner("gift", 280, Theme.PaperGreen);
            GiftView.Create(box, W, TimerEnded);
            if (S.GiftsDone) return;
            string item = S.FreeGiftReady ? "gift_free" : "gift_ad";
            Ui.Tappable(box, () =>
            {
                Clicked("gift", item);
                S.OpenGift(r => { if (r != null && this != null) StartCoroutine(Reveal(new List<Reward> { r }, "gift")); });
            });
            shelf.Add(("gift", item, box, null));
        }

        // ------------------------------------------------------------------ rewards
        /// <summary>The reward animation: an optional closed box shakes and opens, the rewards pop in, then fly to the lobby.</summary>
        private IEnumerator Reveal(List<Reward> rewards, string closed)
        {
            var holder = new GameObject("Reveal", typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(canvas.transform, false);
            Ui.Stretch(holder);
            bool skip = false;
            Ui.Dim(holder, () => skip = true); // a tap hurries it along (style guide 7: never block tapping through rewards)
            if (closed != null)
            {
                var box = Ui.Icon(holder, Icons.Get(closed, Theme.BarnRed), Ui.Center, Vector2.zero, 360);
                for (float t = 0; t < 0.6f && !skip; t += Time.unscaledDeltaTime)
                {
                    box.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 50f) * 12f);
                    yield return null;
                }
                Destroy(box.gameObject);
            }
            Sfx.Play(Sfx.Kind.Claim);
            float step = 300f, x = -(rewards.Count - 1) * step * 0.5f;
            var icons = new List<Image>();
            var texts = new List<string>();
            foreach (var r in rewards)
            {
                var i = Ui.Icon(holder, Icons.ForReward(r), Ui.Center, new Vector2(x, 0), rewards.Count == 1 ? 340 : 250);
                icons.Add(i);
                texts.Add(Describe(r));
                StartCoroutine(Tween.PopIn(i.rectTransform, 0.3f));
                x += step;
            }
            Ui.Label(holder, "You got\n" + string.Join(" + ", texts), 60, Theme.White, Ui.Center, new Vector2(0, -290), new Vector2(900, 220));
            skip = false;
            for (float t = 0; t < 1.3f && !skip; t += Time.unscaledDeltaTime) yield return null;
            for (int i = 0; i < rewards.Count; i++) FlyToLobby(rewards[i], icons[i].rectTransform.position);
            Destroy(holder.gameObject);
        }

        /// <summary>A few icons fly to the lobby's counter (coins, gems, fuel) or its Trading button (goods).</summary>
        private void FlyToLobby(Reward r, Vector3 from)
        {
            var lobby = LobbyScene.Instance;
            if (lobby == null) return;
            RectTransform to = r.type == "Coins" ? lobby.CounterOf(Currency.Coins) : r.type == "Gems" ? lobby.CounterOf(Currency.Gems)
                : r.type == "Fuel" ? lobby.CounterOf(Currency.Fuel) : r.type == "Produce" ? lobby.TradingButton : null;
            if (to != null) StartCoroutine(FlyMany(Icons.ForReward(r), Mathf.Clamp(r.amount, 1, 6), from, to.position));
        }

        private IEnumerator FlyMany(Sprite sprite, int count, Vector3 from, Vector3 to)
        {
            for (int i = 0; i < count; i++)
            {
                var img = Ui.Icon(canvas.transform, sprite, Ui.Center, Vector2.zero, 90);
                img.rectTransform.position = from;
                StartCoroutine(Tween.Fly(img.rectTransform, from, to, 0.55f, null));
                yield return new WaitForSecondsRealtime(0.07f);
            }
        }

        // ------------------------------------------------------------------ timers, scrolling, what the player saw
        private IEnumerator ScrollTo(string key)
        {
            yield return null;
            yield return null;
            if (!sections.TryGetValue(key, out var target) || target == null) yield break;
            Canvas.ForceUpdateCanvases();
            float room = content.rect.height - scroll.viewport.rect.height;
            if (room <= 0) yield break;
            float top = -target.anchoredPosition.y - target.rect.height * 0.5f - 12f;
            float from = scroll.verticalNormalizedPosition, goal = 1f - Mathf.Clamp01(top / room);
            scroll.velocity = Vector2.zero;
            for (float t = 0; t < 0.3f; t += Time.unscaledDeltaTime)
            {
                scroll.verticalNormalizedPosition = Mathf.Lerp(from, goal, t / 0.3f);
                yield return null;
            }
            scroll.verticalNormalizedPosition = goal;
            if (target != null) StartCoroutine(Tween.PopIn(target, 0.25f));
        }

        private void Update()
        {
            if (Time.unscaledTime < nextViewCheck || rebuilding) return;
            nextViewCheck = Time.unscaledTime + 0.3f;
            var view = scroll.viewport;
            foreach (var s in shelf)
            {
                string key = s.section + "/" + s.item;
                if (seen.Contains(key) || s.rect == null) continue;
                if (!view.rect.Contains(view.InverseTransformPoint(s.rect.TransformPoint(s.rect.rect.center)))) continue;
                seen.Add(key);
                Svc.Analytics.Log("store_item_viewed", "section", s.section, "item", s.item);
                s.extra?.Invoke();
            }
        }
    }
}
