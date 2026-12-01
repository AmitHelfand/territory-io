using System.Collections;
using TerritoryIO.View;
using UnityEngine;

namespace TerritoryIO.Gameplay
{
    /// <summary>
    /// The game can only be played online. This checks the connection when the game opens and every
    /// few seconds after that (by downloading the back office file, see BackOffice). While there is no
    /// connection it shows the "You're offline" screen over everything and the game stands still.
    /// When the connection is back the screen disappears and the game continues by itself.
    /// GameManager creates it; nothing to set up in the scene.
    /// </summary>
    public class OnlineGate : MonoBehaviour
    {
        public enum State { Checking, Online, Offline }

        /// <summary>Checking (first check, game not ready yet), Online or Offline.</summary>
        public State Current { get; private set; } = State.Checking;

        /// <summary>True while the game must not be played (first check running, or offline).</summary>
        public bool Blocking => Current != State.Online;

        /// <summary>Called on the main thread every time Current changes.</summary>
        public System.Action<State> Changed;

        private float onlineInterval = 15f;
        private const float OfflineInterval = 3f;
        /// <summary>A single slow answer is not enough to call it offline: it takes this many failed checks in a row.</summary>
        private const int FailsBeforeOffline = 2;

        private OfflineScreen screen;
        private bool checking;
        private int fails;
        private float nextCheck;

        public void Init(float secondsBetweenChecks)
        {
            onlineInterval = Mathf.Max(5f, secondsBetweenChecks);
            screen = new GameObject("OfflineScreen").AddComponent<OfflineScreen>();
            screen.transform.SetParent(transform, false);
            screen.Init(CheckNow);
            Set(State.Checking);
            CheckNow();
        }

        /// <summary>Checks the connection right away (the RETRY button).</summary>
        public void CheckNow()
        {
            if (checking) return;
            StartCoroutine(RunCheck());
        }

        private void Update()
        {
            // Wi-Fi and mobile data both off: no need to wait for a download to fail.
            if (Current == State.Online && Application.internetReachability == NetworkReachability.NotReachable)
            {
                Debug.Log("Territory.io: the device has no network.");
                Set(State.Offline);
                nextCheck = Time.unscaledTime + OfflineInterval;
            }

            if (!checking && Time.unscaledTime >= nextCheck) CheckNow();
        }

        private IEnumerator RunCheck()
        {
            checking = true;
            if (screen != null) screen.SetBusy(true);
            bool online = false;
            yield return BackOffice.Check(ok => online = ok);
            checking = false;
            if (screen != null) screen.SetBusy(false);

            if (online)
            {
                fails = 0;
                Set(State.Online);
                nextCheck = Time.unscaledTime + onlineInterval;
            }
            else
            {
                fails++;
                if (Current == State.Checking || fails >= FailsBeforeOffline ||
                    Application.internetReachability == NetworkReachability.NotReachable)
                    Set(State.Offline);
                nextCheck = Time.unscaledTime + OfflineInterval;
            }
        }

        private void Set(State s)
        {
            if (screen != null) screen.Show(s, BackOffice.LastStatus);
            if (s == Current) return;
            Current = s;
            if (s == State.Offline) Debug.Log("Territory.io: offline (" + BackOffice.LastStatus + "). The game is on hold.");
            else if (s == State.Online) Debug.Log("Territory.io: online (" + BackOffice.LastStatus + ").");
            Changed?.Invoke(s);
        }
    }
}
