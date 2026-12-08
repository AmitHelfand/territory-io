using UnityEngine;

namespace TerritoryIO.Gameplay
{
    /// <summary>
    /// GameManager part 3: the back office (values changed online, see BackOffice.cs) and the
    /// "online only" rule (see OnlineGate.cs).
    /// </summary>
    public partial class GameManager
    {
        [Header("Back office and internet")]
        [Tooltip("Address of the back office file. Its values replace the GameSettings values for every player, " +
                 "without a new version of the game. Empty = no back office (GameSettings only).")]
        public string backOfficeUrl = BackOffice.DefaultUrl;
        [Tooltip("Editor only: untick to ignore the back office while you test values in the Inspector " +
                 "(then (live) Inspector changes apply instantly again). Phones and PC builds always use it.")]
        public bool useBackOfficeInEditor = true;
        [Tooltip("The game can only be played online. Without internet a \"You're offline\" screen covers " +
                 "the game until the connection is back. Untick only for testing.")]
        public bool requireInternet = true;
        [Tooltip("Seconds between connection checks while online. The back office values are refreshed at the same time " +
                 "(they apply from the next game or level).")]
        [Range(5f, 120f)] public float secondsBetweenChecks = 15f;

        /// <summary>The connection checker (null when Require Internet is off).</summary>
        public OnlineGate Gate { get; private set; }

        /// <summary>True while the "You're offline" (or "Connecting...") screen covers the game.</summary>
        public bool OfflineBlocked => Gate != null && Gate.Blocking;

        /// <summary>Your GameSettings file with the back office values on top (a copy, your file never changes).</summary>
        private GameSettings tuned;

        private bool UseBackOffice => !string.IsNullOrEmpty(backOfficeUrl) && (!Application.isEditor || useBackOfficeInEditor);

        /// <summary>The settings a new game starts from: the back office values, or just your GameSettings file.</summary>
        private GameSettings Tuned => UseBackOffice && tuned != null ? tuned : settings;

        /// <summary>Called once from Start(): starts the connection checks and loads the last known back office values.</summary>
        private void StartBackOffice()
        {
            BackOffice.Url = UseBackOffice ? backOfficeUrl : "";
            RefreshTuned();
            if (!requireInternet) return;

            Gate = new GameObject("OnlineGate").AddComponent<OnlineGate>();
            Gate.Changed = OnConnectionChanged;
            Gate.Init(secondsBetweenChecks);
        }

        /// <summary>Rebuilds "tuned" from your GameSettings file + the newest back office values. Called before every game.</summary>
        private void RefreshTuned()
        {
            if (tuned != null) Destroy(tuned);
            tuned = null;
            if (UseBackOffice)
            {
                tuned = Instantiate(settings);
                tuned.name = settings.name + " (back office)";
                BackOffice.ApplyTo(tuned);
            }
            LevelPlan.SetRows(Tuned.levels); // the level list (75 levels from the Excel file)
        }

        private void OnConnectionChanged(OnlineGate.State state)
        {
            // First download done: the start screen (or the game) uses the fresh values.
            if (state == OnlineGate.State.Online && !InGame) RefreshTuned();
            // Offline in the middle of a game: hold it. Update stops while OfflineBlocked; time stops too, so
            // timers (respawn, prizes) wait as well. Back online: it continues exactly where it was.
            if (!InGame) return;
            if (state == OnlineGate.State.Offline) Time.timeScale = 0f;
            else if (state == OnlineGate.State.Online) Time.timeScale = Paused || InAd ? 0f : 1f;
        }

        private void DestroyBackOffice()
        {
            if (tuned != null) Destroy(tuned);
            if (Gate != null) Destroy(Gate.gameObject);
        }
    }
}
