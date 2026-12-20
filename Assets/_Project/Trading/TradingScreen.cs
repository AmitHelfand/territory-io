using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TerritoryIO.V2
{
    /// <summary>
    /// The Trading page (PRD TR-1..11), roadside market look: your produce at the top, then three tabs:
    /// Sell (for coins, total shown before you confirm, daily cap per crop), Orders (NPC order board with slots,
    /// deliver or skip, refill after a cooldown) and Exchange (produce for fuel, gems or other crops).
    /// Crafting is open in the PRD: a "coming soon" note.
    /// </summary>
    public class TradingScreen : Screen2
    {
        private RectTransform body, inventoryRow;
        private string tab = "sell";
        private readonly Dictionary<string, int> sellAmount = new Dictionary<string, int>();
        private readonly Dictionary<string, UButton> tabs = new Dictionary<string, UButton>();
        private float nextTick;

        public void Init()
        {
            MakeCanvas(100);
            Ui.ScreenBackground(safe);
            card = Ui.Panel(safe, "Trading", new Vector2(1020, 1760), null, out var inside);
            Ui.BackButton(card, Close); // its own screen with a back button (PRD lobby BB-5)
            inventoryRow = Ui.Box(inside, "Inventory", Ui.Top, new Vector2(0, -90), new Vector2(inside.sizeDelta.x - 40, 150), Theme.Hex("#FFFBEF"), 4f);
            string[] names = { "sell", "orders", "exchange", "crafting" };
            string[] labels = { "Sell", "Orders", "Exchange", "Crafting" };
            for (int i = 0; i < names.Length; i++)
            {
                string n = names[i];
                tabs[n] = Ui.Button(inside, labels[i], ButtonStyle.Wood, Ui.Top, new Vector2(-345 + i * 230, -240), new Vector2(220, 96), () => Show(n), 38);
            }
            body = new GameObject("Body", typeof(RectTransform)).GetComponent<RectTransform>();
            Ui.Rect(body.gameObject, inside, Ui.Top, new Vector2(0, -300), new Vector2(inside.sizeDelta.x - 40, inside.sizeDelta.y - 330));
            body.pivot = new Vector2(0.5f, 1); body.anchoredPosition = new Vector2(0, -300);
            Svc.Trading.Refresh();
            Svc.Trading.SeenNew();
            Svc.Trading.OnChanged += Redraw;
            Svc.Inventory.OnInventoryChanged += OnInv;
            Svc.Analytics.Log("trading_opened");
            Show("sell");
            Open();
        }

        private void OnDestroy()
        {
            if (!Svc.Ready) return;
            Svc.Trading.OnChanged -= Redraw;
            Svc.Inventory.OnInventoryChanged -= OnInv;
        }

        private void OnInv(string c, int d, string r) => Redraw();
        private void Redraw() { if (this != null) Show(tab); }

        private void Update()
        {
            if (Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + 1f;
            if (tab == "orders") Redraw(); // refill timers
        }

        private void Inventory()
        {
            Ui.Clear(inventoryRow);
            var all = Svc.Inventory.All;
            if (all.Count == 0)
            {
                Ui.Ink(inventoryRow, "No produce yet. Capture land in a round, or harvest your fields in the lobby.", 32, Ui.Center, Vector2.zero, new Vector2(880, 140));
                return;
            }
            float x = 30;
            foreach (var c in all)
            {
                if (c.amount <= 0) continue;
                var chip = Ui.RewardChip(inventoryRow, new Reward("Produce", c.amount, c.crop), new Vector2(0, 0.5f), new Vector2(x + 110, 0), 80);
                x += 220;
                if (x > 900) break;
            }
        }

        private void Show(string t)
        {
            tab = t;
            foreach (var kv in tabs) kv.Value.SetStyle(kv.Key == t ? ButtonStyle.Primary : ButtonStyle.Wood);
            Inventory();
            Ui.Clear(body);
            if (t == "sell") Sell();
            else if (t == "orders") Orders();
            else if (t == "exchange") Exchange();
            else Ui.Ink(body, "Crafting is coming soon.\nYou'll turn produce into new goods here.", 42, Ui.Top, new Vector2(0, -200), new Vector2(800, 200), TextAnchor.MiddleCenter, false);
        }

        // ------------------------------------------------------------------ sell
        private void Sell()
        {
            var T = Svc.Trading;
            float y = -20;
            foreach (var c in Svc.Inventory.All)
            {
                if (c.amount <= 0) continue;
                string crop = c.crop;
                int max = T.MaxSell(crop);
                if (!sellAmount.ContainsKey(crop)) sellAmount[crop] = max;
                int n = Mathf.Clamp(sellAmount[crop], 0, max);
                sellAmount[crop] = n;
                var row = Ui.Box(body, "Sell_" + crop, Ui.Top, new Vector2(0, y - 95), new Vector2(920, 190), Theme.Hex("#FFFBEF"), 4f);
                Ui.Icon(row, Icons.Crop(crop), new Vector2(0, 0.5f), new Vector2(75, 0), 100);
                var def = Svc.Config.crops.Get(crop);
                int cap = T.Config.dailySellCapPerCrop;
                Ui.Ink(row, $"{def.name}  ·  {T.Price(crop)} coins each", 34, new Vector2(0, 1), new Vector2(330, -45), new Vector2(380, 50), TextAnchor.MiddleLeft, false);
                Ui.Ink(row, cap > 0 ? $"You can sell {T.SellLeftToday(crop)} more today" : "", 26, new Vector2(0, 1), new Vector2(330, -95), new Vector2(380, 40), TextAnchor.MiddleLeft);
                Ui.Button(row, "-", ButtonStyle.Wood, new Vector2(0, 0), new Vector2(200, 50), new Vector2(80, 70), () => { sellAmount[crop] = Mathf.Max(0, sellAmount[crop] - 5); Redraw(); }, 50);
                Ui.Ink(row, n.ToString(), 40, new Vector2(0, 0), new Vector2(300, 50), new Vector2(110, 60), TextAnchor.MiddleCenter, false);
                Ui.Button(row, "+", ButtonStyle.Wood, new Vector2(0, 0), new Vector2(400, 50), new Vector2(80, 70), () => { sellAmount[crop] = Mathf.Min(T.MaxSell(crop), sellAmount[crop] + 5); Redraw(); }, 50);
                var b = Ui.Button(row, $"Sell for {n * T.Price(crop)}", ButtonStyle.Primary, new Vector2(1, 0.5f), new Vector2(-150, 0), new Vector2(260, 110), () =>
                {
                    if (T.Sell(crop, sellAmount[crop], out int coins)) { Sfx.Play(Sfx.Kind.Coin); Toast.Show($"Sold for {coins} coins"); sellAmount.Remove(crop); }
                }, 36, "coin");
                if (b.IconImage != null) b.IconImage.sprite = Icons.Get("coin", Theme.CurrencyColor(Currency.Coins));
                b.SetEnabled(n > 0, ButtonStyle.Primary);
                y -= 210;
                if (y < -1100) break;
            }
            if (y == -20) Ui.Ink(body, "Nothing to sell yet.", 40, Ui.Top, new Vector2(0, -150), new Vector2(800, 100), TextAnchor.MiddleCenter, false);
        }

        // ------------------------------------------------------------------ orders
        private void Orders()
        {
            var T = Svc.Trading;
            T.Refresh();
            int i = 0;
            foreach (var o in T.Orders)
            {
                float x = (i % 2 == 0) ? -230 : 230, y = -20 - (i / 2) * 560;
                var slot = Ui.Box(body, "Order", Ui.Top, new Vector2(x, y - 270), new Vector2(440, 540), o.empty ? Theme.Disabled : Theme.Hex("#FFFBEF"), 4f);
                if (o.empty)
                {
                    Ui.Ink(slot, "New order in\n" + TimeService.Format(T.UntilRefill(o)), 38, Ui.Center, Vector2.zero, new Vector2(400, 200), TextAnchor.MiddleCenter, false);
                }
                else
                {
                    var t = T.Template(o.template);
                    if (t == null) { i++; continue; }
                    var sign = Ui.Box(slot, "Npc", Ui.Top, new Vector2(0, -50), new Vector2(380, 76), Theme.Wood, 4f, true);
                    Ui.Label(sign, t.npc, 36, Theme.White, Ui.Center, Vector2.zero, new Vector2(370, 70));
                    float ny = -150;
                    foreach (var need in TradingService.Needs(t))
                    {
                        int have = Svc.Inventory.Get(need.crop);
                        Ui.Icon(slot, Icons.Crop(need.crop), Ui.Top, new Vector2(-120, ny), 80);
                        Ui.Ink(slot, $"{Mathf.Min(have, need.amount)}/{need.amount}", 38, Ui.Top, new Vector2(60, ny), new Vector2(220, 60), TextAnchor.MiddleCenter, false)
                            .color = have >= need.amount ? Theme.GrassDark : Theme.Outline;
                        ny -= 95;
                    }
                    Ui.Ink(slot, "Pays", 30, Ui.Bottom, new Vector2(-110, 190), new Vector2(120, 50));
                    Ui.RewardChip(slot, t.reward, Ui.Bottom, new Vector2(60, 190), 64);
                    var order = o;
                    var deliver = Ui.Button(slot, "Deliver", ButtonStyle.Primary, Ui.Bottom, new Vector2(-70, 75), new Vector2(250, 100), () =>
                    {
                        if (T.Fulfill(order)) { Sfx.Play(Sfx.Kind.Claim); Toast.Show("Order delivered!"); }
                    }, 40);
                    deliver.SetEnabled(T.CanFulfill(o), ButtonStyle.Primary);
                    if (T.Config.allowSkip)
                        Ui.Button(slot, "Skip", ButtonStyle.Wood, Ui.Bottom, new Vector2(140, 75), new Vector2(130, 100), () => T.Skip(order), 34);
                }
                i++;
            }
        }

        // ------------------------------------------------------------------ exchange
        private void Exchange()
        {
            var T = Svc.Trading;
            float y = -20;
            foreach (var r in T.Rates)
            {
                var row = Ui.Box(body, "Rate", Ui.Top, new Vector2(0, y - 85), new Vector2(920, 170), Theme.Hex("#FFFBEF"), 4f);
                Ui.RewardChip(row, new Reward("Produce", r.giveAmount, r.giveCrop), new Vector2(0, 0.5f), new Vector2(150, 0), 80);
                Ui.Ink(row, "for", 40, new Vector2(0, 0.5f), new Vector2(340, 0), new Vector2(80, 80), TextAnchor.MiddleCenter, false);
                Ui.RewardChip(row, r.get, new Vector2(0, 0.5f), new Vector2(510, 0), 80);
                var rate = r;
                var b = Ui.Button(row, "Swap", ButtonStyle.Secondary, new Vector2(1, 0.5f), new Vector2(-120, 0), new Vector2(200, 100), () =>
                {
                    if (T.Exchange(rate)) { Sfx.Play(Sfx.Kind.Claim); Toast.Show("You got " + rate.get); }
                }, 40);
                b.SetEnabled(Svc.Inventory.Get(r.giveCrop) >= r.giveAmount, ButtonStyle.Secondary);
                y -= 190;
            }
        }
    }
}
