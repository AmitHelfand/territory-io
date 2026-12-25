using System;
using UnityEngine;
using UnityEngine.UI;

namespace TerritoryIO.V2
{
    /// <summary>
    /// A live countdown on a text (PRD Unity prompts: "CountdownView"), used by the lobby widgets, the Store, the
    /// Season Pass and the fuel pop-up. At zero, or when the timer starts again, it calls onEnd once and stops.
    /// </summary>
    public class CountdownView : MonoBehaviour
    {
        private Text text;
        private Func<TimeSpan> left;
        private Func<TimeSpan, string> format;
        private Action onEnd;
        private TimeSpan last;
        private float next;

        public static CountdownView On(Text text, Func<TimeSpan> left, Func<TimeSpan, string> format = null, Action onEnd = null)
        {
            var v = text.gameObject.AddComponent<CountdownView>();
            v.text = text; v.left = left; v.format = format ?? TimeService.Format; v.onEnd = onEnd;
            v.last = left();
            text.text = v.format(v.last);
            return v;
        }

        /// <summary>23:59:59</summary>
        public static string Clock(TimeSpan t) => $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}";

        private void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.25f;
            var l = left();
            text.text = format(l);
            if (onEnd != null && (l.TotalSeconds <= 0 || l > last)) { enabled = false; onEnd(); return; }
            last = l;
        }
    }

    /// <summary>
    /// The price of a real-money product on a button: a pulsing skeleton until the store answers, then the local
    /// price; greyed while offline (PRD Unity prompt: Store, "Prices unavailable" and "Offline").
    /// </summary>
    public class PriceView : MonoBehaviour
    {
        private UButton plate;
        private string product, fallback;
        private Image bone;
        private float next;

        public static void On(UButton plate, string product, string fallback)
        {
            var v = plate.Root.gameObject.AddComponent<PriceView>();
            v.plate = plate; v.product = product; v.fallback = fallback;
            v.Refresh();
        }

        private void Update()
        {
            if (bone != null) bone.color = new Color(1, 1, 1, 0.45f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f));
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.25f;
            Refresh();
        }

        private void Refresh()
        {
            string price = Svc.Store.RealPrice(product, fallback);
            plate.SetLabel(price ?? "");
            plate.SetEnabled(price != null && Svc.Online.IsOnline, ButtonStyle.Primary);
            if (price == null && bone == null)
            {
                bone = Ui.Image(plate.Face.rectTransform, "Skeleton", Theme.White, Icons.RoundedSmall);
                Ui.Rect(bone.gameObject, plate.Face.rectTransform, Ui.Center, Vector2.zero, new Vector2(130, 34));
            }
            else if (price != null && bone != null) { Destroy(bone.gameObject); bone = null; }
        }
    }
}
