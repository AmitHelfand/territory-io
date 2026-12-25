using System.Collections;
using UnityEngine;

namespace TerritoryIO.V2
{
    /// <summary>The Boot scene (PRD): starts the services, loads the save, shows a loading bar, then opens the Lobby.</summary>
    /// <remarks>
    /// Must stay in a file named BootScene.cs: Unity only saves a component into a scene when its file has the
    /// same name as the class. (It used to live in Services.cs, so V2_Boot was saved without it: a blue screen.)
    /// </remarks>
    public class BootScene : MonoBehaviour
    {
        private RectTransform bar;

        private IEnumerator Start()
        {
            Screen.orientation = ScreenOrientation.Portrait;
            Application.targetFrameRate = 60;
            var canvas = Ui.Canvas("Boot", 0);
            var bg = Ui.Image(canvas.transform, "Sky", Theme.Sky);
            Ui.Stretch(bg.rectTransform);
            Ui.Label(canvas.transform, "TERRITORY.IO", 120, Theme.White, new Vector2(0.5f, 0.6f), Vector2.zero, new Vector2(1000, 200));
            Ui.Label(canvas.transform, "Version 2", 54, Theme.Cream, new Vector2(0.5f, 0.6f), new Vector2(0, -130), new Vector2(800, 80));
            var trough = Ui.Box(canvas.transform, "Bar", new Vector2(0.5f, 0.35f), Vector2.zero, new Vector2(700, 60), Theme.WoodDark);
            bar = Ui.Box(trough, "Fill", new Vector2(0f, 0.5f), new Vector2(0, 0), new Vector2(0, 44), Theme.Grass);
            bar.pivot = new Vector2(0, 0.5f);
            bar.anchoredPosition = new Vector2(8, 0);
            yield return null;

            SetBar(0.2f);
            Svc.Init();
            yield return null;
            SetBar(0.5f);
            float wait = 0f, most = Mathf.Max(0.1f, Svc.Config.balance.bootMaxWaitSeconds);
            while (!Svc.Online.ConfigLoaded && wait < most) // give the back office a moment, then go on with what we have
            {
                wait += UnityEngine.Time.unscaledDeltaTime;
                SetBar(0.5f + 0.45f * wait / most);
                yield return null;
            }
            SetBar(1f);
            yield return null;
            Scenes.Load(Scenes.Lobby);
        }

        private void SetBar(float t) => bar.sizeDelta = new Vector2(684 * Mathf.Clamp01(t), 44);
    }
}
