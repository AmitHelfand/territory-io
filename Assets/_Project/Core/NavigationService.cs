using System;
using System.Collections.Generic;

namespace TerritoryIO.V2
{
    /// <summary>
    /// Opens and closes every screen and pop-up over the lobby (PRD Unity prompt: Lobby, "NavigationService").
    /// The lobby only says which one. The same one is never opened twice, and every open and close raises an event.
    /// </summary>
    public class NavigationService
    {
        public event Action<string> OnPanelOpened;
        public event Action<string> OnPanelClosed;

        private readonly List<Screen2> open = new List<Screen2>();

        /// <summary>Name of the panel on top ("" = only the lobby).</summary>
        public string Current { get { Clean(); return open.Count > 0 ? open[open.Count - 1].GetType().Name : ""; } }
        public int OpenCount { get { Clean(); return open.Count; } }

        public bool IsOpen<T>() where T : Screen2
        {
            Clean();
            foreach (var s in open) if (s is T && !s.Closing) return true;
            return false;
        }

        public void Store(string section = "") => Open<StorePopup>(p => p.Init(section));
        public void SeasonPass() => Open<SeasonPassScreen>(p => p.Init());
        public void GoldPass() => Open<GoldPassPopup>(p => p.Init());
        public void Trading(string source = "lobby_button") => Open<TradingScreen>(p => p.Init(source));
        public void Tiers() => Open<TiersScreen>(p => p.Init());
        public void Settings() => Open<SettingsPanel>(p => p.Init());
        public void Fuel() => Open<FuelPopup>(p => p.Init());
        public void Event(ActiveEvent ev) => Open<EventInfoPopup>(p => p.Init(ev));

        public void Open<T>(Action<T> init) where T : Screen2
        {
            if (IsOpen<T>()) return;
            init(Screen2.Create<T>());
        }

        public void CloseAll()
        {
            Clean();
            foreach (var s in open.ToArray()) s.Close();
        }

        /// <summary>Called by Screen2 itself, so panels opened in any other way are counted too.</summary>
        internal void Opened(Screen2 s) { open.Add(s); OnPanelOpened?.Invoke(s.GetType().Name); }
        internal void Closed(Screen2 s) { if (open.Remove(s)) OnPanelClosed?.Invoke(s.GetType().Name); }

        private void Clean() => open.RemoveAll(s => s == null); // panels that went away with their scene
    }
}
