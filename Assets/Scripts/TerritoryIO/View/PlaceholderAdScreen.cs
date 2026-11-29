using System;
using TerritoryIO.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace TerritoryIO.View
{
    /// <summary>
    /// Stand-in for a real ad network: shows a full-screen "ad" with a countdown at the bottom.
    /// No SDK, no internet, no money. Replace it by setting Ads.Service (see Gameplay/Ads.cs).
    /// </summary>
    public class PlaceholderAdService : IAdService
    {
        public void ShowRewarded(string placement, float seconds, bool skippable, Action<bool> onFinished)
        {
            new GameObject("PlaceholderAd_" + placement).AddComponent<PlaceholderAdScreen>()
                .Init(placement, seconds, skippable, onFinished);
        }
    }

    /// <summary>The placeholder ad's screen. Runs on unscaled time, so it works while the game is on hold.</summary>
    public class PlaceholderAdScreen : MonoBehaviour
    {
        private float duration;
        private float elapsed;
        private Action<bool> done;
        private Text timerText;
        private RectTransform bar;
        private RectTransform adBox;
        private bool finished;
        private const float BarWidth = 1400f;

        public void Init(string placement, float seconds, bool skippable, Action<bool> onFinished)
        {
            duration = Mathf.Max(1f, seconds);
            done = onFinished;
            UiKit.MakeCanvas(gameObject, 300); // above the HUD (100) and the start screen (200)

            // Dark background over the frozen game.
            var bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(transform, false);
            UiKit.Stretch((RectTransform)bg.transform);
            bg.GetComponent<Image>().color = new Color(0.02f, 0.02f, 0.05f, 0.94f);

            UiKit.Text(transform, "AdTag", "<b>AD</b>", 32, TextAnchor.UpperLeft, new Vector2(0f, 1f),
                new Vector2(30f, -24f), new Vector2(200, 50)).color = new Color(1f, 0.84f, 0.29f);

            // The "ad" itself: a colourful box. A real ad (video) would play here.
            adBox = UiKit.Panel(transform, "AdBox", new Vector2(1100, 560), new Color(0.05f, 0.55f, 0.75f, 1f));
            adBox.anchoredPosition = new Vector2(0f, 60f);
            string what = placement == "Nitro" ? "Nitro is charging..." : "Your extra life is on the way...";
            UiKit.Text(adBox, "Headline", "<b>YOUR AD HERE</b>", 96, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), new Vector2(1060, 130));
            UiKit.Text(adBox, "Sub", what, 44, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(1060, 70));
            UiKit.Text(adBox, "Note", "Placeholder: a real ad network will show a video here.", 28, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, -190f), new Vector2(1060, 50)).color = new Color(1f, 1f, 1f, 0.7f);

            // Countdown at the bottom: text + progress bar.
            timerText = UiKit.Text(transform, "Timer", "", 46, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f),
                new Vector2(0f, 120f), new Vector2(1400, 70));
            var track = new GameObject("BarTrack", typeof(RectTransform), typeof(Image));
            UiKit.Rect(track, transform, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(BarWidth, 18));
            track.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.15f);
            var fill = new GameObject("BarFill", typeof(RectTransform), typeof(Image));
            bar = UiKit.Rect(fill, track.transform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0f, 18));
            fill.GetComponent<Image>().color = new Color(1f, 0.84f, 0.29f);

            if (skippable)
                UiKit.Button(transform, "X  NO THANKS", new Vector2(-30f, -24f), new Vector2(330, 70), () => Finish(false), 30,
                    new Vector2(1f, 1f));

            Refresh();
        }

        private void Update()
        {
            if (finished) return;
            elapsed += Time.unscaledDeltaTime;
            Refresh();
            if (elapsed >= duration) Finish(true);
        }

        private void Refresh()
        {
            int left = Mathf.Max(0, Mathf.CeilToInt(duration - elapsed));
            timerText.text = $"Game continues in <b>{left}</b>";
            bar.sizeDelta = new Vector2(BarWidth * Mathf.Clamp01(elapsed / duration), 18f);
            float pulse = 1f + 0.02f * Mathf.Sin(elapsed * 4f);
            adBox.localScale = new Vector3(pulse, pulse, 1f);
        }

        private void Finish(bool rewarded)
        {
            if (finished) return;
            finished = true;
            Destroy(gameObject);
            done?.Invoke(rewarded);
        }
    }
}
