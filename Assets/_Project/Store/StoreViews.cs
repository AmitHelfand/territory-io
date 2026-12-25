using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TerritoryIO.V2
{
    // The Store's reusable views (PRD Unity prompt: Store). They only draw and pass taps on; the rules are in StoreService.

    /// <summary>A wide shelf in the Store (promo, gold pass, fuel, free gems, gift): one row of the list with a coloured box.</summary>
    public class BannerView : MonoBehaviour
    {
        public RectTransform Row { get; private set; }
        public RectTransform Box { get; private set; }

        public static BannerView Create(RectTransform list, string section, float width, float height, Color color, Action onTap = null)
        {
            var row = Ui.Row(list, width, height, "Row_" + section);
            var v = row.gameObject.AddComponent<BannerView>();
            v.Row = row;
            v.Box = Ui.Box(row, "Banner_" + section, Ui.Center, Vector2.zero, new Vector2(width, height), color);
            if (onTap != null) Ui.Tappable(v.Box, onTap);
            return v;
        }

        /// <summary>The price or action plate on a banner or crate. The whole box is the button, the plate only shows.</summary>
        public static UButton Plate(RectTransform box, string label, ButtonStyle style, Vector2 anchor, Vector2 pos, Vector2 size, int font, string icon = null)
        {
            var b = Ui.Button(box, label, style, anchor, pos, size, null, font, icon);
            b.Root.GetComponent<Image>().raycastTarget = false;
            if (icon == "gem") b.IconImage.sprite = Icons.Get("gem", Theme.CurrencyColor(Currency.Gems));
            if (icon == "coin") b.IconImage.sprite = Icons.Get("coin", Theme.CurrencyColor(Currency.Coins));
            return b;
        }
    }

    /// <summary>One of the three offers side by side: a crate (gems, coins) or a woven basket (harvest) with icon, amount, tag and price.</summary>
    public class StoreContainerView : MonoBehaviour
    {
        public const float Height = 390f, Gap = 16f;
        public RectTransform Box { get; private set; }

        /// <param name="index">0 to 2, from the left: goods grow with the pack size.</param>
        public static StoreContainerView Create(RectTransform row, StoreOffer o, int index, float w, bool basket, Action<StoreContainerView> onTap)
        {
            bool real = o.priceCurrency == "RealMoney";
            var box = Ui.Box(row, (basket ? "Basket_" : "Crate_") + o.id, new Vector2(0, 0.5f), new Vector2(index * (w + Gap), 0), new Vector2(w, Height), basket ? Theme.Hex("#DDB06A") : Theme.Wood);
            var v = box.gameObject.AddComponent<StoreContainerView>();
            v.Box = box;

            // the open top with the goods in it: more and bigger goods in the bigger packs
            var hole = Ui.Image(box, "Inside", Theme.WoodDark, Icons.RoundedSmall);
            Ui.Rect(hole.gameObject, box, Ui.Top, new Vector2(0, -16), new Vector2(w - 32, 190));
            var goods = Icons.ForReward(o.reward);
            float size = basket ? 120 : 112 + 22 * index;
            if (basket || index > 0)
            {
                Ui.Icon(box, goods, Ui.Top, new Vector2(-w * 0.24f, -100), size * 0.68f);
                Ui.Icon(box, goods, Ui.Top, new Vector2(w * 0.24f, -100), size * 0.68f);
            }
            Ui.Icon(box, goods, Ui.Top, new Vector2(0, -200 + size), size);

            if (basket) Weave(box, w); else { StorePopup.Plank(box, 0.44f); StorePopup.Plank(box, 0.3f); }
            string amount = Fmt.Num(o.reward.amount) + (o.reward.type == "Produce" ? " " + Svc.Config.crops.Get(o.reward.crop).name : "");
            var label = Ui.Label(box, amount, 46, Theme.White, Ui.Bottom, new Vector2(0, 116), new Vector2(w - 20, 60));
            label.resizeTextForBestFit = true; label.resizeTextMinSize = 24; label.resizeTextMaxSize = 46;
            if (!string.IsNullOrEmpty(o.tag))
            {
                var tag = Ui.Box(box, "Tag", Ui.Top, new Vector2(0, -4), new Vector2(w - 30, 50), Theme.BarnRed, 4f, true);
                Ui.Label(tag, o.tag, 28, Theme.White, Ui.Center, Vector2.zero, new Vector2(w - 34, 46));
            }

            var plate = BannerView.Plate(box, real ? "" : Fmt.Num(Mathf.RoundToInt(o.price)), real ? ButtonStyle.Primary : ButtonStyle.Secondary, Ui.Bottom, new Vector2(0, 14), new Vector2(w - 30, 96), 44,
                real ? null : o.priceCurrency == "Coins" ? "coin" : "gem");
            if (real) PriceView.On(plate, o.id, StoreService.FallbackPrice(o));
            Ui.Tappable(box, () => onTap(v));
            return v;
        }

        /// <summary>Wicker: rows of short strips, every other row shifted.</summary>
        private static void Weave(RectTransform box, float w)
        {
            var rim = Ui.Image(box, "Rim", Theme.WoodDark, Icons.RoundedSmall);
            Ui.Rect(rim.gameObject, box, Ui.Top, new Vector2(0, -198), new Vector2(w - 12, 20));
            Color strip = Theme.Hex("#C08F47");
            float sw = (w - 40) / 5f;
            for (int r = 0; r < 3; r++)
            for (int c = r % 2; c < 5; c += 2)
            {
                var s = Ui.Image(box, "Strip", strip, Icons.RoundedSmall);
                Ui.Rect(s.gameObject, box, new Vector2(0, 1), new Vector2(20 + c * sw, -222 - r * 20), new Vector2(sw, 14));
            }
        }
    }

    /// <summary>The daily gift at the bottom of the Store: free, then for an ad, then a countdown to the next free one.</summary>
    public class GiftView : MonoBehaviour
    {
        public static GiftView Create(RectTransform box, float width, Action onEnd)
        {
            var S = Svc.Store;
            var v = box.gameObject.AddComponent<GiftView>();
            var icon = Ui.Icon(box, Icons.Get("gift", S.GiftsDone ? Theme.Disabled : Theme.BarnRed), new Vector2(0, 0.5f), new Vector2(34, 0), 200);
            float x = 266, textW = width - x - 20;
            if (S.GiftsDone)
            {
                Ui.Ink(box, "Next free gift in", 42, new Vector2(0, 0.5f), new Vector2(x, 38), new Vector2(textW, 60), TextAnchor.MiddleLeft, false);
                var t = Ui.Ink(box, "", 60, new Vector2(0, 0.5f), new Vector2(x, -32), new Vector2(textW, 80), TextAnchor.MiddleLeft, false);
                CountdownView.On(t, () => S.UntilDailyReset, CountdownView.Clock, onEnd);
                return v;
            }
            icon.gameObject.AddComponent<Wiggle>();
            bool free = S.FreeGiftReady;
            Ui.Ink(box, free ? "Daily gift: FREE" : "One more gift?", 46, new Vector2(0, 1), new Vector2(x, -24), new Vector2(textW, 60), TextAnchor.MiddleLeft, false);
            Ui.Ink(box, free ? "What's inside? Tap to open." : $"Watch an ad to unlock it. {S.AdGiftsLeft} left today.", 28, new Vector2(0, 1), new Vector2(x, -84), new Vector2(textW, 50), TextAnchor.MiddleLeft);
            var plate = BannerView.Plate(box, "OPEN", free ? ButtonStyle.Primary : ButtonStyle.Ad, new Vector2(1, 0), new Vector2(-24, 24), new Vector2(290, 108), 50, free ? null : "ad");
            if (!free && !Svc.Online.IsOnline) plate.SetStyle(ButtonStyle.Disabled); // still tappable: a toast says why (PRD DG-6)
            return v;
        }
    }
}
