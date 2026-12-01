using System.Collections.Generic;
using System.Text;
using TerritoryIO.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace TerritoryIO.View
{
    /// <summary>
    /// HUD built entirely in code (no prefabs): your score, a leaderboard, a pause button,
    /// the pause panel, the game-over / victory panel and the minimap. Uses uGUI with Unity's built-in font.
    /// </summary>
    public class HudController : MonoBehaviour
    {
        private GameManager game;
        private GameObject pausePanel;
        private GameObject pauseButton;
        private Text scoreText;
        private Text boardText;
        private Text crownText;
        private Text newsText;
        private GameObject panel;
        private Text panelTitle;
        private Text panelBody;
        private Text titleText;
        private Button buyLifeButton;
        private Button challengeButton;
        private Text challengeText;
        /// <summary>End panel buttons: two rows of two. Labels and actions change with the situation.</summary>
        private readonly Button[] panelButtons = new Button[4];
        private readonly System.Action[] panelActions = new System.Action[4];
        private float nextRefresh;
        private readonly List<Player> sorted = new List<Player>();
        private readonly StringBuilder sb = new StringBuilder(256);

        public void Init(GameManager gameManager)
        {
            game = gameManager;
            UiKit.MakeCanvas(gameObject, 100);

            // Title tag
            // Title tag: the level's name when playing levels.
            titleText = MakeText(transform, "Title", 30, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(900, 50));
            titleText.text = game.Level != null
                ? $"<b>LEVEL {game.LevelIndex + 1} · {game.Level.Name.ToUpperInvariant()}</b>"
                : "<b>TERRITORY.IO</b>";
            titleText.color = new Color(1f, 1f, 1f, game.Level != null ? 0.6f : 0.35f);

            // Score, kills, lives and coins (top left).
            scoreText = MakeText(transform, "Score", 40, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(30f, -24f), new Vector2(700, 170));

            // Buy a life with coins (under the score).
            buyLifeButton = UiKit.Button(transform, "+1 LIFE", new Vector2(30f, -190f), new Vector2(300, 64),
                () => game.BuyLife(), 30, new Vector2(0f, 1f));

            // "Enemy against the clock" challenge: start button (next to +1 LIFE) and its timer (top centre).
            challengeButton = UiKit.Button(transform, "CHALLENGE", new Vector2(350f, -190f), new Vector2(300, 64),
                () => game.StartChallenge(), 30, new Vector2(0f, 1f));
            challengeText = MakeText(transform, "Challenge", 40, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -250f), new Vector2(1000, 110));

            boardText = MakeText(transform, "Leaderboard", 30, TextAnchor.UpperRight,
                new Vector2(1f, 1f), new Vector2(-30f, -24f), new Vector2(500, 400));

            // Crown mode timer (under the score) and a short news line (top centre).
            crownText = MakeText(transform, "CrownTimer", 34, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(30f, -275f), new Vector2(800, 100));
            newsText = MakeText(transform, "News", 34, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(1000, 60));
            newsText.color = new Color(1f, 0.84f, 0.29f);

            // Pause button (top centre, under the title). Esc / Android Back also pauses.
            pauseButton = UiKit.Button(transform, "II", new Vector2(0f, -100f), new Vector2(110, 80),
                () => game.SetPaused(true), 40, new Vector2(0.5f, 1f)).gameObject;

            // Pause panel
            var pp = UiKit.Panel(transform, "PausePanel", new Vector2(700, 560), UiKit.PanelColor);
            pausePanel = pp.gameObject;
            MakeText(pp, "PauseTitle", 72, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f),
                new Vector2(0f, 190f), new Vector2(680, 100)).text = "<b>PAUSED</b>";
            UiKit.Button(pp, "RESUME", new Vector2(0f, 50f), new Vector2(440, 96), () => game.SetPaused(false), 42);
            UiKit.Button(pp, "RESTART", new Vector2(0f, -70f), new Vector2(440, 96), () => game.StartRound(), 42);
            UiKit.Button(pp, "MENU", new Vector2(0f, -190f), new Vector2(440, 96), () => game.ShowMenu(), 42);
            pausePanel.SetActive(false);

            // Game over / victory panel
            // Game over (out of lives) / level complete panel
            var prt = UiKit.Panel(transform, "EndPanel", new Vector2(1000, 640), UiKit.PanelColor);
            panel = prt.gameObject;
            panelTitle = MakeText(panel.transform, "PanelTitle", 72, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 230f), new Vector2(980, 100));
            panelBody = MakeText(panel.transform, "PanelBody", 34, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 75f), new Vector2(960, 200));
            for (int i = 0; i < panelButtons.Length; i++)
            {
                int index = i;
                var pos = new Vector2(i % 2 == 0 ? -225f : 225f, i < 2 ? -125f : -240f);
                panelButtons[i] = UiKit.Button(panel.transform, "", pos, new Vector2(430, 96),
                    () => panelActions[index]?.Invoke(), 36);
            }
            panel.SetActive(false);

            // Minimap of the whole arena (top right, under the leaderboard by default).
            new GameObject("Minimap", typeof(RectTransform)).AddComponent<Minimap>().Init(game, transform);
            // Panels must stay on top of the minimap.
            pausePanel.transform.SetAsLastSibling();
            panel.transform.SetAsLastSibling();
        }

        private Text MakeText(Transform parent, string name, int size, TextAnchor align,
            Vector2 anchor, Vector2 pos, Vector2 boxSize)
        {
            return UiKit.Text(parent, name, "", size, align, anchor, pos, boxSize);
        }

        private void Update()
        {
            if (game == null || game.Grid == null || game.Human == null) return;

            bool playing = game.State == GameState.Playing;
            if (pausePanel.activeSelf != game.Paused) pausePanel.SetActive(game.Paused);
            if (pauseButton.activeSelf != (playing && !game.Paused)) pauseButton.SetActive(playing && !game.Paused);

            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.25f;

            Player human = game.Human;
            float pct = game.Grid.AreaPercent(human.Id); // your land stays while you wait to come back
            scoreText.text = $"<color=#{Hex(human.Color)}><b>{pct:0.00}%</b></color>\n" +
                             $"<size=26>Kills {human.Kills}   Goal {game.Settings.winPercent:0}%</size>\n" +
                             $"<size=34>{Hearts(game.Lives)}   <color=#FFD54A>\u25CF</color> {Progress.Coins}</size>";

            bool showBuy = playing && !game.Paused && game.CanBuyLife;
            if (buyLifeButton.gameObject.activeSelf != showBuy) buyLifeButton.gameObject.SetActive(showBuy);
            UiKit.SetLabel(buyLifeButton, Progress.Coins >= game.LifePrice
                ? $"+1 LIFE   <color=#FFD54A>\u25CF</color> {game.LifePrice}"
                : $"<color=#FFFFFF66>+1 LIFE   \u25CF {game.LifePrice}</color>");

            RefreshChallenge(playing);

            sorted.Clear();
            foreach (Player p in game.Players) if (p.Alive) sorted.Add(p);
            sorted.Sort((a, b) => game.Grid.Area(b.Id).CompareTo(game.Grid.Area(a.Id)));

            sb.Clear();
            int shown = 0;
            bool humanShown = false;
            for (int i = 0; i < sorted.Count && shown < 5; i++, shown++)
            {
                AppendRow(i + 1, sorted[i]);
                if (sorted[i] == human) humanShown = true;
            }
            if (!humanShown && human.Alive)
                AppendRow(sorted.IndexOf(human) + 1, human);
            boardText.text = sb.ToString();

            string power = "";
            if (human.Alive && human.HasCrown)
                power += $"<color=#FFD54A><b>CROWN {Mathf.CeilToInt(human.CrownTimeLeft)}s</b></color>\n" +
                         "<size=24>Kill an enemy to take ALL their land!</size>\n";
            if (human.Alive && human.HasNitro)
                power += $"<color=#FF8C3A><b>NITRO {Mathf.CeilToInt(human.NitroTimeLeft)}s</b></color>\n" +
                         "<size=24>Touch ANY enemy: its land becomes yours!</size>\n";
            if (human.Alive && human.HasGhost)
                power += $"<color=#BFE3FF><b>GHOST {Mathf.CeilToInt(human.GhostTimeLeft)}s</b></color>\n" +
                         "<size=24>Nobody can cut you!</size>";
            crownText.text = power;
            bool showNews = playing && !string.IsNullOrEmpty(game.News) && game.RoundTime - game.NewsTime < 2.5f;
            newsText.text = showNews ? $"<b>{game.News}</b>" : "";

            bool ended = game.State != GameState.Playing;
            panel.SetActive(ended);
            if (ended)
            {
                RefreshEndPanel(human);
                CenterLoneButtons();
            }
        }

        private void RefreshChallenge(bool playing)
        {
            bool showButton = game.CanStartChallenge;
            if (challengeButton.gameObject.activeSelf != showButton) challengeButton.gameObject.SetActive(showButton);
            if (showButton)
                UiKit.SetLabel(challengeButton, $"CHALLENGE  <color=#FFD54A>\u25CF</color> {game.Settings.challengeCoins}");

            if (playing && game.ChallengeActive)
            {
                Player t = game.ChallengeTarget;
                int left = Mathf.CeilToInt(game.ChallengeTimeLeft);
                string clock = left <= 3 ? $"<color=#FF5C7A>{left}s</color>" : $"{left}s";
                challengeText.text = $"<b>KILL  <color=#{Hex(t.Color)}>{t.DisplayName}</color>   {clock}</b>\n" +
                                     $"<size=26>+{game.Settings.challengeCoins} coins each   ·   {game.ChallengeKills} killed</size>";
            }
            else if (playing && !string.IsNullOrEmpty(game.ChallengeResult) && game.RoundTime - game.ChallengeResultTime < 4f)
            {
                challengeText.text = $"<size=32><b>{game.ChallengeResult}</b></size>";
            }
            else
            {
                challengeText.text = "";
            }
        }

        /// <summary>A row with only one button shows it in the middle.</summary>
        private void CenterLoneButtons()
        {
            for (int row = 0; row < 2; row++)
            {
                Button left = panelButtons[row * 2], right = panelButtons[row * 2 + 1];
                bool both = left.gameObject.activeSelf && right.gameObject.activeSelf;
                float y = row == 0 ? -125f : -240f;
                ((RectTransform)left.transform).anchoredPosition = new Vector2(both ? -225f : 0f, y);
                ((RectTransform)right.transform).anchoredPosition = new Vector2(both ? 225f : 0f, y);
            }
        }

        private void RefreshEndPanel(Player human)
        {
            string coins = $"<color=#FFD54A>\u25CF</color> {Progress.Coins} coins";
            if (game.State == GameState.Victory)
            {
                bool levels = game.Level != null;
                panelTitle.text = levels ? "<b>LEVEL COMPLETE</b>" : "<b>VICTORY</b>";
                panelTitle.color = new Color(0.5f, 1f, 0.6f);
                string rank = game.EndRank == 1 ? "<color=#FFD54A><b>NEW HIGH SCORE!</b></color>"
                    : game.EndRank > 1 ? $"<color=#FFD54A>#{game.EndRank} in your high scores</color>" : "";
                string earned = game.CoinsThisRound > 0 ? $"<color=#FFD54A>+{game.CoinsThisRound} coins this level</color>   ·   " : "";
                panelBody.text = $"{game.EndReason}\nTerritory: {game.EndPercent:0.00}%   Kills: {human.Kills}\n" +
                                 $"{earned}{coins}\n{rank}\n" +
                                 "<size=26><color=#8890A8>Space / Enter = next   ·   Esc = menu</color></size>";
                string next = !levels ? "PLAY AGAIN"
                    : game.LevelIndex + 1 < Levels.Count ? $"NEXT: {Levels.Get(game.LevelIndex + 1).Name.ToUpperInvariant()}"
                    : "BACK TO LEVEL 1";
                SetPanelButton(0, next, game.NextLevel);
                SetPanelButton(1, "MENU", game.ShowMenu);
                SetPanelButton(2, levels ? "PLAY AGAIN" : null, game.StartRound);
                SetPanelButton(3, null, null);
            }
            else
            {
                panelTitle.text = "<b>OUT OF LIVES</b>";
                panelTitle.color = new Color(1f, 0.4f, 0.5f);
                panelBody.text = $"{game.EndReason}\nYour land: {game.EndPercent:0.00}%   Kills: {human.Kills}   ·   {coins}\n" +
                                 (game.CanWatchAdForLife ? "Watch a short ad for one more life? Your land stays.\n"
                                     : "Keep playing with your land, or start the level again.\n") +
                                 "<size=26><color=#8890A8>Space / Enter = restart level   ·   Esc = menu</color></size>";
                bool afford = Progress.Coins >= game.LifePrice;
                SetPanelButton(0, afford ? $"BUY LIFE   <color=#FFD54A>\u25CF</color> {game.LifePrice}"
                    : $"<color=#FFFFFF66>BUY LIFE   \u25CF {game.LifePrice}</color>", () => game.BuyLife());
                SetPanelButton(1, game.CanWatchAdForLife ? "WATCH AD   +1 LIFE" : null, game.WatchAdForLife);
                SetPanelButton(2, "RESTART LEVEL", game.RestartLevel);
                SetPanelButton(3, "MENU", game.QuitToMenu);
            }
        }

        /// <summary>Shows end panel button i with a label and action, or hides it (label null).</summary>
        private void SetPanelButton(int i, string label, System.Action action)
        {
            bool show = label != null;
            if (panelButtons[i].gameObject.activeSelf != show) panelButtons[i].gameObject.SetActive(show);
            panelActions[i] = action;
            if (show) UiKit.SetLabel(panelButtons[i], label);
        }

        /// <summary>One heart per life (red), e.g. "♥♥♥".</summary>
        private static string Hearts(int lives)
        {
            if (lives <= 0) return "<color=#FF5C7A>0 lives</color>";
            return lives <= 5 ? $"<color=#FF5C7A>{new string('\u2665', lives)}</color>"
                : $"<color=#FF5C7A>\u2665</color> x{lives}";
        }

        private void AppendRow(int rank, Player p)
        {
            string name = p.IsHuman ? $"<b>{p.DisplayName}</b>" : p.DisplayName;
            sb.Append($"<color=#{Hex(p.Color)}>{rank}. {name}  {game.Grid.AreaPercent(p.Id):0.0}%</color>\n");
        }

        private static string Hex(Color32 c) => UiKit.Hex(c);
    }
}
