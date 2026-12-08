using System;
using System.Collections;
using Unity.Services.LevelPlay;
using UnityEngine;

namespace TerritoryIO.Gameplay
{
    /// <summary>
    /// REAL rewarded ads with Unity LevelPlay (SDK 9.x, package "Ads Mediation").
    /// GameManager turns it on at startup on Android / iPhone when the back office has an App Key
    /// (levelPlayAppKey) and a rewarded ad unit id (rewardedAdUnitId). In the Unity Editor, or without
    /// the keys, the placeholder ad screen is used instead.
    ///
    /// How it works: the SDK starts (Init), then one rewarded ad is loaded and kept ready. When the game
    /// asks for an ad, it is shown; when the player closes it we report "watched" only if LevelPlay said
    /// the reward was earned. Then the next ad is loaded.
    /// </summary>
    public class LevelPlayAdService : IAdService
    {
        private readonly string adUnitId;
        private LevelPlayRewardedAd rewarded;
        private Action<bool> pending;
        private bool rewardEarned;
        private readonly Runner runner;

        public static bool Initialized { get; private set; }

        public LevelPlayAdService(string appKey, string rewardedAdUnitId)
        {
            adUnitId = rewardedAdUnitId;
            var go = new GameObject("LevelPlayAds");
            UnityEngine.Object.DontDestroyOnLoad(go);
            runner = go.AddComponent<Runner>();

            LevelPlay.OnInitSuccess += OnInitSuccess;
            LevelPlay.OnInitFailed += OnInitFailed;
            LevelPlay.Init(appKey);
        }

        private void OnInitSuccess(LevelPlayConfiguration config)
        {
            Initialized = true;
            Debug.Log("Territory.io ads: LevelPlay ready.");
            rewarded = new LevelPlayRewardedAd(adUnitId);
            rewarded.OnAdLoadFailed += error => Debug.LogWarning("Territory.io ads: no ad to load (" + error + ")");
            rewarded.OnAdRewarded += (info, reward) => rewardEarned = true;
            rewarded.OnAdClosed += info => runner.StartCoroutine(FinishSoon());
            rewarded.OnAdDisplayFailed += (info, error) =>
            {
                Debug.LogWarning("Territory.io ads: the ad could not be shown (" + error + ")");
                Finish(false);
            };
            rewarded.LoadAd();
        }

        private void OnInitFailed(LevelPlayInitError error)
        {
            Debug.LogWarning("Territory.io ads: LevelPlay could not start (" + error + "). Check the App Key.");
        }

        public void ShowRewarded(string placement, float seconds, bool skippable, Action<bool> onFinished)
        {
            if (rewarded == null || !rewarded.IsAdReady())
            {
                // No ad right now (still loading, no internet, no ad from the network): no reward this time.
                Debug.Log("Territory.io ads: no ad ready for " + placement + ".");
                if (rewarded != null) rewarded.LoadAd();
                runner.Message("No ad right now, try again in a moment");
                onFinished?.Invoke(false);
                return;
            }
            pending = onFinished;
            rewardEarned = false;
            rewarded.ShowAd(placement);
        }

        /// <summary>Some ad networks send "rewarded" a moment AFTER "closed", so wait a little before deciding.</summary>
        private IEnumerator FinishSoon()
        {
            yield return new WaitForSecondsRealtime(0.5f);
            Finish(rewardEarned);
        }

        private void Finish(bool watched)
        {
            Action<bool> done = pending;
            pending = null;
            rewarded?.LoadAd(); // get the next one ready
            done?.Invoke(watched);
        }

        /// <summary>Runs the short wait (coroutines need a GameObject) and shows short messages.</summary>
        private class Runner : MonoBehaviour
        {
            private string message;
            private float until;

            public void Message(string text)
            {
                message = text;
                until = Time.unscaledTime + 2.5f;
            }

            private void OnGUI()
            {
                if (Time.unscaledTime > until || string.IsNullOrEmpty(message)) return;
                var style = new GUIStyle(GUI.skin.box) { fontSize = Mathf.RoundToInt(Screen.height * 0.035f) };
                style.normal.textColor = Color.white;
                float w = Screen.width * 0.6f, h = Screen.height * 0.08f;
                GUI.Box(new Rect((Screen.width - w) / 2f, Screen.height * 0.75f, w, h), message, style);
            }
        }
    }
}
