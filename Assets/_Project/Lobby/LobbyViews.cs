using System;
using UnityEngine;
using UnityEngine.UI;

namespace TerritoryIO.V2
{
    // The lobby's reusable views (PRD Unity prompt: Lobby). They only draw and pass taps on; the rules are in the services.

    /// <summary>One currency in the top bar: icon, a number that counts up, a + button; for fuel also "/max" and the time to the next one.</summary>
    public class CurrencyView : MonoBehaviour
    {
        public Currency Currency { get; private set; }
        public RectTransform Pill { get; private set; }
        private CountUpText count;
        private Text timer;

        public static CurrencyView Create(Transform parent, Currency c, Vector2 pos, Action<Currency> onTap)
        {
            var pill = Ui.Box(parent, "Pill_" + c, Ui.Top, pos, new Vector2(262, 96), Theme.Cream, 5f);
            Ui.Float(pill);
            var v = pill.gameObject.AddComponent<CurrencyView>();
            v.Currency = c;
            v.Pill = pill;
            Ui.Icon(pill, Icons.Get(Icons.ForCurrency(c), Theme.CurrencyColor(c)), new Vector2(0, 0.5f), Vector2.zero, 110);
            var t = Ui.Ink(pill, "0", 42, Ui.Center, new Vector2(25, 0), new Vector2(94, 90), TextAnchor.MiddleCenter, false); // between the icon and the +
            t.resizeTextForBestFit = true; t.resizeTextMinSize = Ui.MinText; t.resizeTextMaxSize = 42;
            v.count = t.gameObject.AddComponent<CountUpText>();
            v.count.Target = t;
            if (c == Currency.Fuel) v.timer = Ui.Label(pill, "", Ui.MinText, Theme.White, Ui.Bottom, new Vector2(0, -26), new Vector2(240, 40));
            v.Suffix();
            v.count.Set(Svc.Currency.Get(c), true);
            // blue, like everything that only opens a screen: PLAY is the one green button here (style guide 6)
            var plus = Ui.Button(pill, "", ButtonStyle.Secondary, new Vector2(1, 0.5f), new Vector2(-20, 0), new Vector2(76, 76), null);
            plus.Root.name = "Button_+";
            plus.Root.pivot = Ui.Center;
            plus.Passive();
            Ui.Icon(plus.Face.rectTransform, Icons.Get("plus", Theme.White), Ui.Center, Vector2.zero, 48);
            Ui.GrowTap(pill);
            // the whole pill is tappable (PRD TB-4)
            var b = pill.gameObject.AddComponent<Button>();
            b.targetGraphic = pill.GetComponent<Image>();
            b.targetGraphic.raycastTarget = true;
            b.onClick.AddListener(() => { Sfx.Play(Sfx.Kind.Tap); onTap(c); });
            pill.gameObject.AddComponent<PressPunch>();
            return v;
        }

        public void Set(int value) => count.Set(value);

        /// <summary>Fuel only: the tank size (the back office can change it) and the timer.</summary>
        public void Refresh()
        {
            if (timer == null) return;
            Suffix();
            int fuel = Svc.Currency.Get(Currency.Fuel);
            timer.text = fuel < Svc.Currency.FuelMax ? "+1 in " + TimeService.Format(Svc.Currency.UntilNextFuel()) : "";
            count.Set(fuel);
        }

        private void Suffix() { if (Currency == Currency.Fuel) count.Suffix = "/" + Svc.Currency.FuelMax; }
    }

    /// <summary>One widget of a side rail, a small wooden sign: icon, short label, optional note, optional countdown, optional dot.</summary>
    public class WidgetSlotView : MonoBehaviour
    {
        public UButton Button { get; private set; }

        public static WidgetSlotView Create(RectTransform rail, WidgetItem it, Vector2 pos, Action onClick)
        {
            var b = Ui.Button(rail, "", ButtonStyle.Wood, Ui.Top, pos, new Vector2(170, 170), onClick, 30);
            b.Root.name = "Widget_" + it.Id;
            var v = b.Root.gameObject.AddComponent<WidgetSlotView>();
            v.Button = b;
            // a wooden sign on two ropes, with the picture on a plate in the widget's own colour (style guide 5 and 10)
            for (int side = -1; side <= 1; side += 2)
            {
                var rope = Ui.Image(b.Root, "Rope", Theme.WoodDark, Icons.White);
                Ui.Rect(rope.gameObject, b.Root, Ui.Top, new Vector2(side * 48, 26), new Vector2(8, 28));
            }
            var plate = Ui.Box(b.Face.rectTransform, "Plate", Ui.Top, new Vector2(0, -10), new Vector2(140, 100), it.Color, 4f, true);
            Ui.Icon(plate, Icons.Get(it.Icon, Theme.IconColor(it.Icon)), Ui.Center, Vector2.zero, 88);
            var lbl = Ui.Label(b.Root, it.Label, 30, Theme.White, Ui.Bottom, new Vector2(0, it.Ends.HasValue ? 30 : 20), new Vector2(196, 40));
            lbl.horizontalOverflow = HorizontalWrapMode.Overflow;
            if (it.Label.Length > 9) lbl.fontSize = Ui.MinText;
            if (!string.IsNullOrEmpty(it.Note))
            {
                var note = Ui.Box(b.Root, "Note", Ui.Top, new Vector2(-22, 10), new Vector2(120, 46), Theme.Cream, 3f, true);
                Ui.Ink(note, it.Note, 28, Ui.Center, Vector2.zero, new Vector2(116, 42), TextAnchor.MiddleCenter, false);
            }
            if (it.Ends.HasValue)
            {
                var ends = it.Ends.Value;
                var pill = Ui.Box(b.Root, "Timer", Ui.Bottom, new Vector2(0, -14), new Vector2(150, 46), Theme.Outline, 0f, true);
                CountdownView.On(Ui.Label(pill, "", 28, Theme.White, Ui.Center, Vector2.zero, new Vector2(150, 44)), () => ends - Svc.Time.UtcNow);
            }
            Ui.Dot(b.Root).gameObject.SetActive(it.Dot);
            return v;
        }

        /// <summary>An empty slot (only when the back office shows them: showEmptyWidgetSlots).</summary>
        public static void Empty(RectTransform rail, Vector2 pos) => Ui.Box(rail, "Empty", Ui.Top, pos, new Vector2(170, 170), new Color(1, 1, 1, 0.25f), 4f);
    }

    /// <summary>A bottom bar button: icon, label, optional dot, optional small note above it.</summary>
    public class NavButtonView : MonoBehaviour
    {
        public RectTransform Root { get; private set; }
        private RectTransform dot;
        private Text note;

        public static NavButtonView Create(RectTransform bar, string label, string icon, Vector2 pos, Action onClick)
        {
            var b = Ui.Button(bar, "", ButtonStyle.Secondary, Ui.Bottom, pos, new Vector2(150, 190), onClick, 30);
            b.Root.name = "Nav_" + label;
            var v = b.Root.gameObject.AddComponent<NavButtonView>();
            v.Root = b.Root;
            Ui.Icon(b.Face.rectTransform, Icons.Get(icon, Theme.White), Ui.Center, new Vector2(0, 22), 100);
            Ui.Label(b.Face.rectTransform, label, 32, Theme.White, Ui.Bottom, new Vector2(0, 26), new Vector2(170, 44));
            v.dot = Ui.Dot(b.Root);
            v.note = Ui.Label(b.Root, "", Ui.MinText, Theme.White, Ui.Top, new Vector2(0, 30), new Vector2(200, 40));
            return v;
        }

        public bool Dot { set => Ui.SetDot(dot, value ? -1 : 0); }
        /// <summary>The dot with the number of things waiting; 0 hides it.</summary>
        public int Count { set => Ui.SetDot(dot, value); }
        public string Note { set => note.text = value; }
    }
}
