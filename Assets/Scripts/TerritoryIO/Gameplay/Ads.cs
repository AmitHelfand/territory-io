using System;
using TerritoryIO.View;

namespace TerritoryIO.Gameplay
{
    /// <summary>
    /// Anything that can show a rewarded ad. The game only talks to this interface, so a real ad
    /// network (Unity LevelPlay, Google AdMob...) can be plugged in later without touching the game:
    /// write a class that implements IAdService with that network's SDK, then at startup set
    /// <c>Ads.Service = new YourAdService();</c>
    /// </summary>
    public interface IAdService
    {
        /// <summary>
        /// Shows an ad. The game is on hold while it plays.
        /// </summary>
        /// <param name="placement">Why the ad is shown ("ExtraLife", "Nitro"). Real ad SDKs call this a placement.</param>
        /// <param name="seconds">How long the placeholder ad lasts (a real ad decides its own length).</param>
        /// <param name="skippable">The player may close it early (then there is no reward).</param>
        /// <param name="onFinished">Called once when the ad is over: true = watched to the end (give the reward).</param>
        void ShowRewarded(string placement, float seconds, bool skippable, Action<bool> onFinished);
    }

    /// <summary>Where the game finds its ad service: LevelPlayAdService on phones once the back office has the LevelPlay keys, otherwise the placeholder ad screen.</summary>
    public static class Ads
    {
        private static IAdService service;

        public static IAdService Service
        {
            get
            {
                if (service == null) service = new PlaceholderAdService();
                return service;
            }
            set => service = value;
        }
    }
}
