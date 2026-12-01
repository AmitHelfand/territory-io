using System;
using TerritoryIO.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace TerritoryIO.View
{
    /// <summary>
    /// Full-screen "You're offline" message (and "Connecting..." while the game opens). It sits above
    /// everything (start screen, HUD, ads) and catches every click, so nothing can be played under it.
    /// OnlineGate shows and hides it.
    /// </summary>
    public class OfflineScreen : MonoBehaviour
    {
        private GameObject root;
        private Text title;
        private Text message;
        private Text detail;
        private Button retry;
        private RectTransform icon;
        private bool busy;

        public void Init(Action onRetry)
        {
            UiKit.MakeCanvas(gameObject, 400); // above the ads (300), start screen (200) and HUD (100)

            root = new GameObject("Root", typeof(RectTransform));
            root.transform.SetParent(transform, false);
            UiKit.Stretch((RectTransform)root.transform);

            // Solid background: hides the game and blocks every click/touch under it.
            var bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(root.transform, false);
            UiKit.Stretch((RectTransform)bg.transform);
            bg.GetComponent<Image>().color = new Color(0.02f, 0.03f, 0.07f, 0.97f);

            // A simple "no signal" mark: a ring with a dot, drawn with UI boxes.
            icon = UiKit.Panel(root.transform, "Icon", new Vector2(120, 120), new Color(1f, 0.84f, 0.29f, 1f));
            icon.anchoredPosition = new Vector2(0f, 230f);
            icon.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var hole = UiKit.Panel(icon, "Hole", new Vector2(84, 84), new Color(0.02f, 0.03f, 0.07f, 1f));
            hole.anchoredPosition = Vector2.zero;
            var bang = UiKit.Text(root.transform, "Mark", "<b>!</b>", 70, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 230f), new Vector2(120, 120), false);
            bang.color = new Color(1f, 0.84f, 0.29f, 1f);

            title = UiKit.Text(root.transform, "Title", "", 84, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), new Vector2(1600, 110));
            message = UiKit.Text(root.transform, "Message", "", 40, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(1600, 120));
            message.horizontalOverflow = HorizontalWrapMode.Wrap;
            detail = UiKit.Text(root.transform, "Detail", "", 26, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(1600, 50), false);
            detail.color = new Color(1f, 1f, 1f, 0.45f);

            retry = UiKit.Button(root.transform, "TRY AGAIN", new Vector2(0f, -170f), new Vector2(460, 110),
                () => onRetry?.Invoke(), 44);
        }

        /// <summary>Shows the screen for Checking / Offline, hides it when Online.</summary>
        public void Show(OnlineGate.State state, string status)
        {
            if (root == null) return;
            root.SetActive(state != OnlineGate.State.Online);
            bool offline = state == OnlineGate.State.Offline;
            title.text = offline ? "<b>You're offline</b>" : "<b>Connecting...</b>";
            message.text = offline
                ? "Territory.io needs the internet.\nTurn on Wi-Fi or mobile data. The game continues by itself when you're back."
                : "";
            detail.text = offline ? status : "";
            retry.gameObject.SetActive(offline);
            icon.gameObject.SetActive(offline);
            var mark = root.transform.Find("Mark");
            if (mark != null) mark.gameObject.SetActive(offline);
        }

        /// <summary>While a check runs the button says CHECKING... and can't be pressed again.</summary>
        public void SetBusy(bool isBusy)
        {
            busy = isBusy;
            if (retry == null) return;
            retry.interactable = !isBusy;
            UiKit.SetLabel(retry, isBusy ? "CHECKING..." : "TRY AGAIN");
        }

        private void Update()
        {
            // Gentle pulse on the "!" so the screen doesn't look frozen.
            if (icon == null || !icon.gameObject.activeInHierarchy) return;
            float s = busy ? 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 8f) : 1f;
            icon.localScale = new Vector3(s, s, 1f);
        }
    }
}
