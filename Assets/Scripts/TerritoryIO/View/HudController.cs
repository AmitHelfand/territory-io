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
        private Text challengeText;
        private Text tipText;
        private Text bonusSign;
        private GameObject restartButton;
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
            titleText.text = game.InBonus ? $"<b>BONUS TEAM BATTLE · {game.Level.Name.ToUpperInvariant()}</b>"
                : game.Level != null ? $"<b>LEVEL {game.LevelIndex + 1} · {game.Level.Name.ToUpperInvariant()}</b>"
                : "<b>TERRITORY.IO</b>";
            titleText.color = new Color(1f, 1f, 1f, game.Level != null ? 0.6f : 0.35f);

            // Score, kills, lives and coins (top left).
            scoreText = MakeText(transform, "Score", 40, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(30f, -24f), new Vector2(700, 170));

            // (No +1 LIFE button while playing, to keep the screen clean: lives are bought on the Out of lives panel.)

            // "Enemy against the clock" challenge (starts by itself): target name and timer (top centre).
            challengeText = MakeText(transform, "Challenge", 40, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -250f), new Vector2(1000, 110));

            boardText = MakeText(transform, "Leaderboard", 30, TextAnchor.UpperRight,
                new Vector2(1f, 1f), new Vector2(-30f, -24f), new Vector2(500, 400));

            // Crown / nitro / ghost timers (under the score) and a short news line (top centre).
            crownText = MakeText(transform, "CrownTimer", 34, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(30f, -195f), new Vector2(800, 100));
            newsText = MakeText(transform, "News", 34, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(1000, 60));
            newsText.color = new Color(1f, 0.84f, 0.29f);

            // Tutorial tip (levels 1-3), bottom centre, for the first seconds of the level.
            tipText = MakeText(transform, "Tip", 38, TextAnchor.LowerCenter,
                new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(1400, 140));

            // The big "75%" sign that rises up the screen before the bonus level.
            bonusSign = MakeText(transform, "BonusSign", 220, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 400));
            bonusSign.color = new Color(1f, 0.84f, 0.29f);
            bonusSign.GetComponent<Outline>().effectDistance = new Vector2(6f, -6f);

            // Pause button (top centre, under the title). Esc / Android Back also pauses.
            pauseButton = UiKit.Button(transform, "II", new Vector2(0f, -100f), new Vector2(110, 80),
                () => game.SetPaused(true), 40, new Vector2(0.5f, 1f)).gameObject;

            // Pause panel
            var pp = UiKit.Panel(transform, "PausePanel", new Vector2(700, 560), UiKit.PanelColor);
            pausePanel = pp.gameObject;
            MakeText(pp, "PauseTitle", 72, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f),
                new Vector2(0f, 190f), new Vector2(680, 100)).text = "<b>PAUSED</b>";
            UiKit.Button(pp, "RESUME", new Vector2(0f, 50f), new Vector2(440, 96), () => game.SetPaused(false), 42);
            restartButton = UiKit.Button(pp, "RESTART", new Vector2(0f, -70f), new Vector2(440, 96), () => game.StartRound(), 42).gameObject;
            restartButton.SetActive(!game.InBonus); // the bonus level can't be played twice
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
            bonusSign.transform.SetAsLastSibling();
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

            UpdateBonusSign(); // smooth: every frame

            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.25f;

            Player human = game.Human;
            float pct = game.Grid.AreaPercent(human.Id);
            string coinLine = $"<color=#FFD54A>\u25CF</color> {Progress.Coins}";
            if (game.InBonus)
            {
                // Bonus level (team battle): the clock, both teams' land and your kills.
                int left = Mathf.CeilToInt(game.BonusTimeLeft);
                string clock = left <= 5 ? $"<color=#FF5C7A>{left}s</color>" : $"{left}s";
                scoreText.text = $"<color=#{Hex(human.Color)}><b>{clock}</b></color>\n" +
                                 $"<size=30>{Crops.Names[game.MyTeamCrop]} <b>{game.TeamPercent(true):0}%</b>  vs  " +
                                 $"{Crops.Names[game.OtherTeamCrop]} {game.TeamPercent(false):0}%   ·   Kills {game.BonusKills}</size>\n" +
                                 $"<size=34>{coinLine}</size>";
            }
            else
            {
                // Level progress adds up over your lives; "this life" is the land you have now.
                scoreText.text = $"<color=#{Hex(human.Color)}><b>{game.LevelProgress:0.0}%</b></color><size=26> / {game.Settings.winPercent:0}%</size>\n" +
                                 $"<size=26>This life {pct:0.0}%   ·   Kills {human.Kills}</size>\n" +
                                 $"<size=34>{Hearts(game.Lives)}   {coinLine}</size>";
            }
            bool showTip = playing && game.Tip.Length > 0 && game.RoundTime < 14f;
            tipText.text = showTip ? $"<size=28><color=#FFD54A>TUTORIAL</color></size>\n<b>{game.Tip}</b>" : "";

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
            if (playing && game.Crown != null)
                power += $"<color=#FFD54A><b>CROWN {Mathf.CeilToInt(game.Crown.TimeLeft)}s</b></color>\n" +
                         $"<size=24>Take the land around it: +{game.Settings.crownCoins} coins</size>\n";
            if (human.Alive && human.HasNitro)
                power += $"<color=#FF8C3A><b>NITRO {Mathf.CeilToInt(human.NitroTimeLeft)}s</b></color>\n" +
                         "<size=24>Touch ANY enemy: its land becomes yours!</size>\n";
            if (human.Alive && human.HasGhost)
                power += $"<color=#BFE3FF><b>GHOST {Mathf.CeilToInt(human.GhostTimeLeft)}s</b></color>\n" +
                         "<size=24>Nobody can cut you!</size>";
            crownText.text = power;
            bool showNews = playing && !string.IsNullOrEmpty(game.News) && game.RoundTime - game.NewsTime < game.NewsSeconds;
            newsText.text = showNews ? $"<b>{game.News}</b>" : "";

            bool ended = game.State != GameState.Playing && !game.ShowingBonusSign;
            panel.SetActive(ended);
            if (ended)
            {
                RefreshEndPanel(human);
                CenterLoneButtons();
            }
        }

        private void RefreshChallenge(bool playing)
        {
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

        /// <summary>The "75%" sign: rises from the bottom to the top of the screen, growing, then fades.</summary>
        private void UpdateBonusSign()
        {
            bool show = game.ShowingBonusSign;
            if (bonusSign.gameObject.activeSelf != show) bonusSign.gameObject.SetActive(show);
            if (!show) return;
            float t = game.BonusSignProgress;
            float ease = 1f - (1f - t) * (1f - t);
            var rt = (RectTransform)bonusSign.transform;
            rt.anchoredPosition = new Vector2(0f, Mathf.Lerp(-520f, 330f, ease));
            rt.localScale = Vector3.one * Mathf.Lerp(0.6f, 1.15f, ease);
            Color c = bonusSign.color;
            c.a = t < 0.8f ? 1f : Mathf.Clamp01((1f - t) / 0.2f);
            bonusSign.color = c;
            bonusSign.text = $"<b>{game.Settings.bonusPercent:0}%</b>\n<size=70><b>BONUS LEVEL!</b></size>";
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
            if (game.State == GameState.Victory && game.InBonus)
            {
                panelTitle.text = "<b>BONUS OVER</b>";
                panelTitle.color = new Color(0.55f, 0.85f, 1f);
                panelBody.text = $"{game.EndReason}\n{coins}\n" +
                                 "<size=26><color=#8890A8>Space / Enter = next level   ·   Esc = menu</color></size>";
                SetPanelButton(0, $"NEXT: LEVEL {game.LevelIndex + 1}", game.NextLevel);
                SetPanelButton(1, "MENU", game.ShowMenu);
                SetPanelButton(2, null, null);
                SetPanelButton(3, null, null);
            }
            else if (game.State == GameState.Victory)
            {
                bool levels = game.Level != null;
                panelTitle.text = levels ? "<b>LEVEL COMPLETE</b>" : "<b>VICTORY</b>";
                panelTitle.color = new Color(0.5f, 1f, 0.6f);
                string rank = game.EndRank == 1 ? "<color=#FFD54A><b>NEW HIGH SCORE!</b></color>"
                    : game.EndRank > 1 ? $"<color=#FFD54A>#{game.EndRank} in your high scores</color>" : "";
                string earned = game.CoinsThisRound > 0 ? $"<color=#FFD54A>+{game.CoinsThisRound} coins this level</color>   ·   " : "";
                panelBody.text = $"{game.EndReason}\nProgress: {game.EndPercent:0.0}%   Kills: {human.Kills}\n" +
                                 $"{earned}{coins}\n{rank}\n" +
                                 "<size=26><color=#8890A8>Space / Enter = next   ·   Esc = menu</color></size>";
                string next = !levels ? "PLAY AGAIN"
                    : game.LevelIndex + 1 < LevelPlan.Count ? $"NEXT: LEVEL {game.LevelIndex + 2}"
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
                panelBody.text = $"{game.EndReason}\nLevel progress: {game.EndPercent:0.0}%   Kills: {human.Kills}   ·   {coins}\n" +
                                 (game.CanWatchAdForLife ? "Watch a short ad for one more life? Your progress stays.\n"
                                     : "Keep your progress with one more life, or start the level again.\n") +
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
