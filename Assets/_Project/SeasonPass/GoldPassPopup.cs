using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace TerritoryIO.V2
{
    /// <summary>
    /// The upgrade pop-up of the Season Pass screen (PRD PB-3, PB-4): what the gold pass gives, how many gold
    /// rewards open right away, and the price button. The purchase itself is the Store's (StoreService.BuyGoldPass).
    /// </summary>
    public class GoldPassPopup : Screen2
    {
        public void Init()
        {
            var S = Svc.Season;
            MakeCanvas(120);
            Ui.Dim(canvas.transform, Close).SetAsFirstSibling();
            card = Ui.Panel(safe, "Gold Pass", new Vector2(860, 1080), Close, out var inside);
            Ui.Icon(inside, Icons.Get("pass", Theme.Wheat), Ui.Top, new Vector2(0, -70), 230);
            Ui.Ink(inside, "• " + string.Join("\n• ", S.GoldBenefits), 38, Ui.Top, new Vector2(0, -320), new Vector2(700, 200), TextAnchor.UpperLeft);
            int now = S.GoldWaiting;
            if (now > 0)
            {
                var strip = Ui.Box(inside, "Now", Ui.Top, new Vector2(0, -545), new Vector2(700, 90), Theme.Hex("#FBE7A1"), 4f, true);
                Ui.Ink(strip, $"Opens now: {now} gold {(now == 1 ? "reward" : "rewards")}", 40, Ui.Center, Vector2.zero, new Vector2(680, 80), TextAnchor.MiddleCenter, false);
            }
            Ui.Ink(inside, $"Valid for {S.GoldDays:0.#} days", 36, Ui.Top, new Vector2(0, -660), new Vector2(700, 60));
            var buy = Ui.Button(inside, "", ButtonStyle.Primary, Ui.Bottom, new Vector2(0, 60), new Vector2(480, 150), () => Svc.Store.BuyGoldPass(ok =>
            {
                if (!ok) return;
                Toast.Show("Gold pass unlocked! Claim your gold rewards.");
                Sfx.Play(Sfx.Kind.Claim);
                if (this != null) Close();
            }), 64);
            buy.Root.name = "Buy";
            StartCoroutine(Price(buy));
            Svc.Analytics.Log("gold_pass_viewed", "source", "season_pass");
            Open();
        }

        /// <summary>Keeps asking until the store gives the price; grey while offline (tapping still explains).</summary>
        private IEnumerator Price(UButton buy)
        {
            while (buy.Text != null)
            {
                Svc.Purchases.RefreshPrices();
                string price = Svc.Store.RealPrice(Svc.Season.GoldProductId, Svc.Season.GoldPrice);
                buy.SetLabel(price ?? "...");
                buy.SetStyle(price != null && Svc.Online.IsOnline ? ButtonStyle.Primary : ButtonStyle.Disabled);
                yield return new WaitForSecondsRealtime(0.5f);
            }
        }
    }
}
