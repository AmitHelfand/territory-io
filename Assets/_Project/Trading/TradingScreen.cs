using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TerritoryIO.V2
{
    /// <summary>
    /// The Trading page (PRD TR-1..11): a roadside market stall like the Store's, but a full screen with a back
    /// button. Your produce stands on the shelf at the top, then the tabs: Sell (for coins, the total is on the
    /// button before you confirm, daily cap per crop), Orders (NPC order board: deliver or skip, a new order after
    /// a cooldown) and Exchange (produce for fuel, gems or other crops, some with a daily limit).
    /// Crafting is open in the PRD: a "coming soon" tab. UI only: every rule lives in TradingService.
    /// </summary>
    public class TradingScreen : Screen2
    {
        private const float ShelfH = 210f, TabH = 96f;
        private const int SellStep = 5;

        private RectTransform shelf, content;
        private ScrollRect scroll;
        private string tab = "sell";
        private readonly Dictionary<string, int> sellAmount = new Dictionary<string, int>();
        private readonly Dictionary<string, UButton> tabs = new Dictionary<string, UButton>();
        private readonly List<(Text text, Func<string> value)> timers = new List<(Text, Func<string>)>();
        private RectTransform ordersDot;
        private float W, nextTick;
        private bool dirty;

        /// <summary>source: where it was opened from ("lobby_button" or "round_results"), for "open rate after levels".</summary>
        public void Init(string source = "lobby_button")
        {
            MakeCanvas(100);
            Ui.ScreenBackground(canvas.transform).transform.SetAsFirstSibling(); // the whole screen, also behind a notch
            Svc.Trading.Refresh();
            BuildStall();
            Svc.Trading.OnChanged += Redraw;
            Svc.Inventory.OnInventoryChanged += OnInventory;
            Svc.Analytics.Log("trading_opened", "source", source, "new_produce", Svc.Trading.HasNew);
            Svc.Trading.SeenNew();
            Show("sell");
            Open();
        }

        private void OnDestroy()
        {
            if (!Svc.Ready) return;
            Svc.Trading.OnChanged -= Redraw;
            Svc.Inventory.OnInventoryChanged -= OnInventory;
        }

        private void OnInventory(string crop, int delta, string reason) => dirty = true;

        /// <summary>Redraws on the next frame, once, however many things changed in this one.</summary>
        private void Redraw() => dirty = true;

        private void Update()
        {
            if (dirty) Draw(true);
            if (Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + 1f;
            foreach (var t in timers) if (t.text != null) t.text.text = t.value(); // only the texts: a redraw would eat a tap
        }

        // ------------------------------------------------------------------ the stall
        private void BuildStall()
        {
            Vector2 room = Ui.SafeSize();
            var size = new Vector2(Mathf.Min(1040, room.x - 24), Mathf.Min(1960, room.y - 110));
            card = Ui.Rect(new GameObject("Stall", typeof(RectTransform)), safe, Ui.Center, new Vector2(0, -30), size);

            float postH = size.y - 40;
            Ui.Box(card, "PostLeft", new Vector2(0, 0), new Vector2(14, 0), new Vector2(46, postH), Theme.WoodDark, 5f, true);
            Ui.Box(card, "PostRight", new Vector2(1, 0), new Vector2(-14, 0), new Vector2(46, postH), Theme.WoodDark, 5f, true);
            var board = Ui.Box(card, "Board", Ui.Bottom, new Vector2(0, 34), new Vector2(size.x - 70, size.y - 90), Theme.Cream);
            var counter = Ui.Box(card, "Counter", Ui.Bottom, Vector2.zero, new Vector2(size.x, 60), Theme.Wood, 5f, true);
            StorePopup.Plank(counter, 0.5f);

            W = size.x - 110;
            float top = StorePopup.AwningH - 30; // the board starts under the awning's edge
            shelf = Ui.Box(board, "Shelf", Ui.Top, new Vector2(0, -top), new Vector2(W, ShelfH), Theme.Wood, 5f, true);
            StorePopup.Plank(shelf, 0.24f);

            var names = new List<string> { "sell", "orders", "exchange" };
            var labels = new List<string> { "Sell", "Orders", "Exchange" };
            if (Svc.Config.crafting.showTab) { names.Add("crafting"); labels.Add("Crafting"); }
            float tw = W / names.Count, ty = -top - ShelfH - 14;
            for (int i = 0; i < names.Count; i++)
            {
                string n = names[i];
                tabs[n] = Ui.Button(board, labels[i], ButtonStyle.Wood, Ui.Top, new Vector2((i + 0.5f) * tw - W * 0.5f, ty), new Vector2(tw - 16, TabH), () => Show(n), 38);
                tabs[n].Root.name = "Tab_" + n;
            }
            ordersDot = Ui.Dot(tabs["orders"].Root);

            float listH = size.y - 90 - 34 + ty - TabH - 6;
            content = Ui.ScrollList(board, Ui.Bottom, new Vector2(0, 34), new Vector2(W + 16, listH), 16, out scroll);

            StorePopup.Awning(card, size.x + 12);
            var sign = Ui.Box(card, "Sign", Ui.Top, new Vector2(0, 34), new Vector2(430, 112), Theme.Wood);
            StorePopup.Plank(sign, 0.5f);
            Ui.Label(sign, "Trading", 64, Theme.White, Ui.Center, Vector2.zero, new Vector2(420, 100));
            Ui.BackButton(card, Close); // its own screen with a back button (PRD lobby BB-5)
        }

        private void Show(string t)
        {
            bool same = t == tab && content.childCount > 0;
            tab = t;
            foreach (var kv in tabs) kv.Value.SetStyle(kv.Key == t ? ButtonStyle.Secondary : ButtonStyle.Wood); // green is only for the main action
            Draw(same);
        }

        private void Draw(bool keepScroll)
        {
            dirty = false;
            timers.Clear();
            Shelf();
            Vector2 pos = content.anchoredPosition;
            foreach (Transform old in content) old.gameObject.SetActive(false); // out of the layout now, destroyed at the end of the frame
            Ui.Clear(content);
            if (tab == "sell") Sell();
            else if (tab == "orders") Orders();
            else if (tab == "exchange") Exchange();
            else Crafting();
            Canvas.ForceUpdateCanvases();
            content.anchoredPosition = keepScroll ? pos : new Vector2(pos.x, 0);
            bool ready = false;
            foreach (var o in Svc.Trading.Orders) ready |= Svc.Trading.CanFulfill(o);
            ordersDot.gameObject.SetActive(ready && tab != "orders");
        }

        private Text Timer(Text t, Func<string> value)
        {
            t.text = value();
            timers.Add((t, value));
            return t;
        }

        private RectTransform Card(string name, float height)
        {
            var row = Ui.Row(content, W, height, name);
            return Ui.Box(row, "Box", Ui.Center, Vector2.zero, new Vector2(W, height), Theme.Paper, 4f);
        }

        private void Note(string text, float height = 200)
        {
            var row = Ui.Row(content, W, height, "Note");
            Ui.Ink(row, text, 38, Ui.Center, Vector2.zero, new Vector2(W - 80, height), TextAnchor.MiddleCenter, false);
        }

        // ------------------------------------------------------------------ your produce (PRD TR-2)
        private List<CropAmount> Held()
        {
            var list = new List<CropAmount>();
            foreach (var c in Svc.Inventory.All) if (c.amount > 0) list.Add(c);
            list.Sort((a, b) => a.amount != b.amount ? b.amount.CompareTo(a.amount) : string.CompareOrdinal(a.crop, b.crop));
            return list;
        }

        private void Shelf()
        {
            for (int i = shelf.childCount - 1; i >= 0; i--)
                if (shelf.GetChild(i).name == "Goods") { shelf.GetChild(i).gameObject.SetActive(false); Destroy(shelf.GetChild(i).gameObject); }
            var goods = Ui.Rect(new GameObject("Goods", typeof(RectTransform)), shelf, Ui.Center, Vector2.zero, new Vector2(W - 20, ShelfH - 16));
            var held = Held();
            if (held.Count == 0)
            {
                Ui.Label(goods, "No produce yet. Capture land in a round, or harvest your fields on the farm.", 32, Theme.White, Ui.Center, new Vector2(0, 20), new Vector2(W - 100, 140));
                return;
            }
            // every crop is always visible: the baskets get narrower when there are many
            float step = Mathf.Min(170f, (W - 30) / held.Count), icon = Mathf.Min(112f, step - 8);
            float x = -(held.Count - 1) * step * 0.5f;
            int cap = Svc.Inventory.Capacity;
            foreach (var c in held)
            {
                Ui.Icon(goods, Icons.Crop(c.crop), Ui.Bottom, new Vector2(x, 54), icon).name = "Good_" + c.crop;
                var tag = Ui.Box(goods, "Tag", Ui.Bottom, new Vector2(x, 0), new Vector2(Mathf.Min(140, step - 8), 54), Theme.Cream, 4f, true);
                var t = Ui.Ink(tag, cap > 0 ? $"{Fmt.Num(c.amount)}/{Fmt.Num(cap)}" : Fmt.Num(c.amount), 34, Ui.Center, Vector2.zero, new Vector2(tag.sizeDelta.x - 12, 50), TextAnchor.MiddleCenter, false);
                t.resizeTextForBestFit = true; t.resizeTextMinSize = Ui.MinText; t.resizeTextMaxSize = 34;
                x += step;
            }
        }

        // ------------------------------------------------------------------ sell (PRD TR-5)
        private void Sell()
        {
            var T = Svc.Trading;
            var held = Held();
            if (held.Count == 0) { Note("Nothing to sell yet."); return; }
            foreach (var c in held)
            {
                string crop = c.crop;
                int max = T.MaxSell(crop);
                int n = Mathf.Clamp(sellAmount.TryGetValue(crop, out int chosen) ? chosen : max, 0, max);
                var box = Card("Sell_" + crop, 216);
                Ui.Icon(box, Icons.Crop(crop), new Vector2(0, 0.5f), new Vector2(18, 0), 116);
                var def = Svc.Config.crops.Get(crop);
                Ui.Ink(box, $"{def.name}  ·  {T.Price(crop)} coins each", 36, new Vector2(0, 1), new Vector2(150, -16), new Vector2(W - 450, 50), TextAnchor.MiddleLeft, false);
                bool capped = T.Config.dailySellCapPerCrop > 0;
                var info = Ui.Ink(box, "", 28, new Vector2(0, 1), new Vector2(150, -64), new Vector2(W - 450, 36), TextAnchor.MiddleLeft);
                if (capped && max <= 0) Timer(info, () => "Sold out. Again in " + TimeService.Format(T.UntilDailyReset));
                else if (capped) info.text = $"{T.SellLeftToday(crop)} more today";

                void Pick(int v) { sellAmount[crop] = Mathf.Clamp(v, 0, T.MaxSell(crop)); Redraw(); }
                Stepper(box, "Less", "minus", 150, 90, n > 0, () => Pick((n - 1) / SellStep * SellStep), 21, 21);
                Ui.Ink(box, n.ToString(), 44, new Vector2(0, 0), new Vector2(240, 14), new Vector2(90, 96), TextAnchor.MiddleCenter, false).name = "Amount";
                Stepper(box, "More", "plus", 330, 90, n < max, () => Pick((n / SellStep + 1) * SellStep), 34, 8);
                Stepper(box, "Max", "", 436, 104, n < max, () => Pick(max), 8, 8);

                var b = Ui.Button(box, $"Sell for {Fmt.Num(n * T.Price(crop))}", ButtonStyle.Primary, new Vector2(1, 0.5f), new Vector2(-18, 0), new Vector2(264, 120), () =>
                {
                    if (!T.Sell(crop, n, out int coins)) return;
                    Sfx.Play(Sfx.Kind.Coin);
                    Toast.Show($"Sold {n} {def.name.ToLowerInvariant()} for {coins} coins");
                    sellAmount.Remove(crop);
                }, 38, "coin");
                b.Root.name = "Confirm";
                b.SetEnabled(n > 0, ButtonStyle.Primary);
            }
        }

        private static void Stepper(RectTransform box, string name, string icon, float x, float width, bool on, Action act, float padLeft, float padRight)
        {
            var b = Ui.Button(box, icon == "" ? "MAX" : "", ButtonStyle.Wood, new Vector2(0, 0), new Vector2(x, 14), new Vector2(width, 96), act, 34);
            if (icon != "") Ui.Icon(b.Face.rectTransform, Icons.Get(icon, Theme.White), Ui.Center, Vector2.zero, 56);
            b.HitPad(padLeft, padRight, 14, 22);
            b.Root.name = name;
            b.SetEnabled(on, ButtonStyle.Wood);
        }

        // ------------------------------------------------------------------ orders (PRD TR-6..8)
        private void Orders()
        {
            var T = Svc.Trading;
            const float h = 500f;
            float w = (W - 16) * 0.5f;
            RectTransform row = null;
            for (int i = 0; i < T.Orders.Count; i++)
            {
                var order = T.Orders[i];
                if (i % 2 == 0) row = Ui.Row(content, W, h, "OrderRow");
                var slot = Ui.Box(row, "Order" + (i + 1), new Vector2(i % 2, 0.5f), Vector2.zero, new Vector2(w, h), order.empty ? Theme.PaperShade : Theme.Paper, 4f);
                var t = T.Template(order.template);
                if (order.empty || t == null) { EmptyOrder(slot, order, w); continue; }

                var sign = Ui.Box(slot, "Npc", Ui.Top, new Vector2(0, -16), new Vector2(w - 50, 76), Theme.Wood, 4f, true);
                Ui.Label(sign, t.npc, 38, Theme.White, Ui.Center, Vector2.zero, new Vector2(w - 60, 70));
                var needs = T.Needs(order);
                float step = Mathf.Min(100f, 200f / needs.Count), icon = Mathf.Min(88f, step - 4);
                float y = -112 - (200f - step * needs.Count) * 0.5f;
                foreach (var need in needs)
                {
                    int have = Svc.Inventory.Get(need.crop);
                    Ui.Icon(slot, Icons.Crop(need.crop), Ui.Top, new Vector2(-90, y - (step - icon) * 0.5f), icon);
                    Ui.Ink(slot, $"{Mathf.Min(have, need.amount)}/{need.amount}", 42, Ui.Top, new Vector2(60, y), new Vector2(180, step), TextAnchor.MiddleCenter, false)
                        .color = have >= need.amount ? Theme.GrassDark : Theme.Outline;
                    y -= step;
                }
                Ui.Ink(slot, "Pays", 34, Ui.Bottom, new Vector2(-w * 0.25f, 132), new Vector2(140, 60), TextAnchor.MiddleCenter);
                Ui.RewardChip(slot, T.RewardOf(order), Ui.Bottom, new Vector2(60, 130), 64);
                bool skip = T.Config.allowSkip;
                var deliver = Ui.Button(slot, "Deliver", ButtonStyle.Primary, new Vector2(0, 0), new Vector2(18, 16), new Vector2(skip ? w - 178 : w - 36, 104), () =>
                {
                    var pay = T.RewardOf(order);
                    if (T.Fulfill(order)) { Sfx.Play(Sfx.Kind.Claim); Toast.Show("Order delivered! You got " + pay); }
                }, 42);
                deliver.Root.name = "Deliver";
                deliver.SetEnabled(T.CanFulfill(order), ButtonStyle.Primary);
                if (skip) Ui.Button(slot, "Skip", ButtonStyle.Wood, new Vector2(1, 0), new Vector2(-18, 16), new Vector2(126, 104), () => T.Skip(order), 34).Root.name = "Skip";
            }
            if (T.Orders.Count == 0) Note("No orders today.");
        }

        private void EmptyOrder(RectTransform slot, OrderState order, float w)
        {
            var T = Svc.Trading;
            Ui.Icon(slot, Icons.Get("timer", Theme.Info), Ui.Center, new Vector2(0, 90), 110);
            var text = Ui.Ink(slot, "", 36, Ui.Center, new Vector2(0, -50), new Vector2(w - 50, 200), TextAnchor.MiddleCenter, false);
            Timer(text, () => T.WaitsForNewCrop(order)
                ? "More orders come when you find new crops: take a rival's land in a round"
                : "New order in\n" + TimeService.Format(T.UntilRefill(order)));
        }

        // ------------------------------------------------------------------ exchange (PRD TR-9)
        private void Exchange()
        {
            var T = Svc.Trading;
            foreach (var rate in T.Rates)
            {
                var r = rate;
                int left = T.ExchangesLeft(r);
                bool enough = Svc.Inventory.Get(r.giveCrop) >= r.giveAmount;
                var box = Card("Rate_" + r.id, 180);
                Ui.RewardChip(box, new Reward("Produce", r.giveAmount, r.giveCrop), new Vector2(0, 1), new Vector2(24, -20), 86);
                var arrow = Ui.Icon(box, Icons.Get("back", Theme.Wheat), new Vector2(0, 1), new Vector2(264, -30), 66);
                arrow.rectTransform.localScale = new Vector3(-1, 1, 1);
                arrow.rectTransform.pivot = Ui.Center;
                arrow.rectTransform.anchoredPosition = new Vector2(292, -63);
                Ui.RewardChip(box, r.get, new Vector2(0, 1), new Vector2(352, -20), 86);
                var info = Ui.Ink(box, "", 28, new Vector2(0, 0), new Vector2(28, 16), new Vector2(W - 270, 44), TextAnchor.MiddleLeft);
                if (left <= 0) Timer(info, () => "Done for today. Again in " + TimeService.Format(T.UntilDailyReset));
                else if (!enough) info.text = $"You have {Svc.Inventory.Get(r.giveCrop)}";
                else if (!T.HasRoomFor(r.get)) info.text = "No room in your storage";
                else if (left < int.MaxValue) info.text = $"{left} more today";
                var b = Ui.Button(box, "Swap", ButtonStyle.Secondary, new Vector2(1, 0.5f), new Vector2(-18, 0), new Vector2(200, 110), () =>
                {
                    if (T.Exchange(r)) { Sfx.Play(Sfx.Kind.Claim); Toast.Show("You got " + r.get); }
                }, 44);
                b.Root.name = "Swap";
                b.SetEnabled(T.CanExchange(r), ButtonStyle.Secondary);
            }
        }

        // ------------------------------------------------------------------ crafting (PRD 7: open)
        private void Crafting()
        {
            Note("Crafting is coming soon.\nYou'll turn produce into new goods here.", 260);
            foreach (var r in Svc.Config.crafting.recipes)
            {
                var box = Card("Recipe_" + r.id, 150);
                Ui.Ink(box, r.name, 38, new Vector2(0, 0.5f), new Vector2(30, 0), new Vector2(W - 330, 100), TextAnchor.MiddleLeft, false);
                Ui.RewardChip(box, r.get, new Vector2(1, 0.5f), new Vector2(-40, 0), 80);
            }
        }
    }
}
