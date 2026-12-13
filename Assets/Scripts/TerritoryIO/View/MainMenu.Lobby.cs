using System;
using System.Collections.Generic;
using TerritoryIO.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace TerritoryIO.View
{
    /// <summary>
    /// The lobby (main page): big PLAY button with your character on its land, name, coins, small
    /// Settings / Sound / Vibration icons, DAILY REWARD (7 days), FREE GIFT (every few hours) and SHOP.
    /// Coins and timings come from the back office (Excel sheet "Main settings").
    /// </summary>
    public partial class MainMenu
    {
        private InputField lobbyName;
        private Text levelFeatures;
        private Text soundIcon, soundCaption, vibrationIcon, vibrationCaption;
        private Text dailyButtonText, giftButtonText;
        private Image dailyButtonImage, giftButtonImage;
        private RectTransform previewHead;
        private float previewAngle;
        private float lobbyClock;

        private GameObject dailyPanel, giftPanel, shopPanel, challengePanel;
        private Button dailyClaim, dailyBack, giftOpen, giftAd, giftBack, shopBack, challengeBack;
        private Text challengeButtonText, challengeInfo;
        private Image challengeButtonImage;
        private readonly List<Image> dayCards = new List<Image>();
        private readonly List<Text> dayTexts = new List<Text>();
        private Text dailyInfo, giftInfo;

        private static readonly Color Gold = new Color(1f, 0.84f, 0.29f);
        private static readonly Color ReadyColor = new Color(0.12f, 0.45f, 0.22f, 0.95f);

        private GameSettings Values => game.Settings;

        // ------------------------------------------------------------------ main page

        private void BuildMain()
        {
            mainPanel = Container("Main");
            Transform t = mainPanel.transform;

            UiKit.Text(t, "Title", "<b>TERRITORY<color=#00E5FF>.IO</color></b>", 110,
                TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 420f), new Vector2(1400, 150));

            // Small icons, top left: Settings, Sound, Vibration.
            IconButton(t, "≡", "SETTINGS", new Vector2(90f, -90f), () => Show(settingsPanel), out _, out _);
            IconButton(t, "♪", "SOUND", new Vector2(230f, -90f), ToggleSound, out soundIcon, out soundCaption);
            IconButton(t, "≋", "VIBRATE", new Vector2(370f, -90f), ToggleVibration, out vibrationIcon, out vibrationCaption);

            // Coins, top right.
            coinsText = UiKit.Text(t, "Coins", "", 52, TextAnchor.UpperRight, new Vector2(1f, 1f),
                new Vector2(-50f, -45f), new Vector2(500, 70));

            BuildPreview(t, new Vector2(0f, 150f));

            // Name above the PLAY button.
            lobbyName = UiKit.InputField(t, options.playerName, new Vector2(0f, -70f), new Vector2(480, 76), 38, 16,
                v =>
                {
                    options.playerName = v;
                    options.Clamped();
                    options.Save();
                    if (nameField != null) nameField.text = options.playerName;
                });

            // Level chooser: < LEVEL 3 · AFRICA >  (only levels you have reached). Hidden when Map isn't "Levels".
            levelRow = new GameObject("LevelRow", typeof(RectTransform));
            UiKit.Rect(levelRow, t, new Vector2(0.5f, 0.5f), new Vector2(0f, -160f), new Vector2(1000, 70));
            levelText = UiKit.Text(levelRow.transform, "Level", "", 38, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760, 70));
            levelText.color = UiKit.Accent;
            UiKit.Button(levelRow.transform, "<", new Vector2(-430f, 0f), new Vector2(80, 64), () => ChangeLevel(-1), 40);
            UiKit.Button(levelRow.transform, ">", new Vector2(430f, 0f), new Vector2(80, 64), () => ChangeLevel(+1), 40);
            // What is in this level (from the Excel sheet "Features per level").
            levelFeatures = UiKit.Text(levelRow.transform, "Features", "", 26, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, -48f), new Vector2(1200, 36));
            levelFeatures.color = new Color(1f, 1f, 1f, 0.6f);
            RefreshLevel();

            // Big PLAY button.
            startButton = UiKit.Button(t, "PLAY", new Vector2(0f, -287f), new Vector2(540, 116), StartGame, 76);
            startButton.GetComponent<Image>().color = new Color(0f, 0.55f, 0.65f, 0.95f);

            // Daily reward (left) and free gift (right).
            Button daily = UiKit.Button(t, "", new Vector2(-640f, 150f), new Vector2(340, 170), () => Show(dailyPanel), 36);
            dailyButtonText = daily.GetComponentInChildren<Text>();
            dailyButtonImage = daily.GetComponent<Image>();
            Button gift = UiKit.Button(t, "", new Vector2(640f, 150f), new Vector2(340, 170), OpenGiftPanel, 36);
            giftButtonText = gift.GetComponentInChildren<Text>();
            giftButtonImage = gift.GetComponent<Image>();

            // Today's challenges (under the daily reward): open after 3 days in a row of 10+ minutes.
            Button challenge = UiKit.Button(t, "", new Vector2(-640f, -80f), new Vector2(340, 170), () => Show(challengePanel), 30);
            challengeButtonText = challenge.GetComponentInChildren<Text>();
            challengeButtonImage = challenge.GetComponent<Image>();

            // Bottom row.
            var small = new Vector2(300, 84);
            UiKit.Button(t, "SHOP", new Vector2(-330f, -400f), small, () => Show(shopPanel), 40);
            UiKit.Button(t, "HIGH SCORES", new Vector2(0f, -400f), small, () => { RefreshScores(); Show(scoresPanel); }, 36);
            UiKit.Button(t, "QUIT", new Vector2(330f, -400f), small, Quit, 40);

            // Under that line: CHALLENGE ROOM and SUPERNOVA CHALLENGE (MainMenu.Rooms.cs).
            BuildRoomButtons(t, -492f);

            var table = HighScores.Load();
            if (table.games > 0)
                UiKit.Text(t, "Best", $"Best {table.bestPercent:0.0}%   ·   Games {table.games}   ·   Win rate {table.WinRate:0}%", 26,
                    TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 330f), new Vector2(1400, 40))
                    .color = new Color(1f, 1f, 1f, 0.45f);

            RefreshLobby();
        }

        private void IconButton(Transform parent, string icon, string caption, Vector2 pos, Action onClick,
            out Text iconText, out Text captionText)
        {
            Button b = UiKit.Button(parent, icon, pos, new Vector2(110, 110), onClick, 64, new Vector2(0f, 1f));
            iconText = b.GetComponentInChildren<Text>();
            captionText = UiKit.Text(b.transform, "Caption", caption, 20, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0f, -22f), new Vector2(160, 30));
        }

        /// <summary>Your character: your colour's land with your head driving round on it.</summary>
        private void BuildPreview(Transform parent, Vector2 pos)
        {
            Color player = game.settings.humanColor;
            var holder = new GameObject("Preview", typeof(RectTransform));
            UiKit.Rect(holder, parent, new Vector2(0.5f, 0.5f), pos, new Vector2(320, 320));

            var land = new GameObject("Land", typeof(RectTransform), typeof(Image));
            UiKit.Rect(land, holder.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300, 300));
            var landImg = land.GetComponent<Image>();
            landImg.sprite = SpriteFactory.Dot;
            landImg.color = (Color)Palette.Land(player);
            landImg.raycastTarget = false;

            // A few corn pictures on your field.
            Vector2[] spots = { new Vector2(-50f, 30f), new Vector2(45f, 45f), new Vector2(0f, -40f), new Vector2(-30f, -95f), new Vector2(70f, -40f) };
            foreach (Vector2 spot in spots)
            {
                var corn = new GameObject("Corn", typeof(RectTransform), typeof(Image));
                UiKit.Rect(corn, holder.transform, new Vector2(0.5f, 0.5f), spot, new Vector2(64, 64));
                var cornImg = corn.GetComponent<Image>();
                cornImg.sprite = SpriteFactory.Crop(Crops.Corn);
                cornImg.raycastTarget = false;
            }

            // Your tractor (or your own picture, if one is set in GameSettings).
            var head = new GameObject("Head", typeof(RectTransform), typeof(Image));
            previewHead = UiKit.Rect(head, holder.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(110, 110));
            var headImg = head.GetComponent<Image>();
            headImg.sprite = game.settings.humanSprite != null ? game.settings.humanSprite : SpriteFactory.Tractor(player);
            headImg.color = game.settings.humanSprite != null && game.settings.tintSprites ? player : Color.white;
            headImg.raycastTarget = false;
        }

        private void ToggleSound()
        {
            options.sound = options.sound == 0 ? 1 : 0;
            options.Save();
            options.ApplySound();
            RefreshLobby();
        }

        private void ToggleVibration()
        {
            options.vibration = options.vibration == 0 ? 1 : 0;
            options.Save();
            Haptics.Enabled = options.vibration == 0;
            if (Haptics.Enabled) Haptics.Vibrate(60, 0.6f, true); // a little buzz so you feel it is on
            RefreshLobby();
            RefreshSettings();
        }

        /// <summary>Updates icons, coins and the daily / gift buttons.</summary>
        private void RefreshLobby()
        {
            if (soundIcon == null) return;
            SetIcon(soundIcon, soundCaption, "SOUND", options.sound == 0);
            SetIcon(vibrationIcon, vibrationCaption, "VIBRATE", options.vibration == 0);
            coinsText.text = $"<color=#FFD54A>●</color> <b>{Progress.Coins}</b>";

            bool dailyReady = Rewards.DailyReady;
            dailyButtonText.text = $"<b>DAILY REWARD</b>\n<size=30>Day {Rewards.DailyToday + 1} of {Rewards.Days}</size>\n" +
                                   (dailyReady ? "<color=#FFD54A><b>READY!</b></color>" : "<size=28><color=#FFFFFF88>Come back tomorrow</color></size>");
            dailyButtonImage.color = dailyReady ? ReadyColor : UiKit.ButtonColor;
            RefreshChallengeButton();
            RefreshGiftButton();
            RefreshRoomButtons();
        }

        private void RefreshGiftButton()
        {
            bool ready = Rewards.GiftReady;
            giftButtonText.text = "<b>FREE GIFT</b>\n" + (ready
                ? $"<size=30>+{Values.giftCoins} coins</size>\n<color=#FFD54A><b>OPEN!</b></color>"
                : $"<size=30>Opens in</size>\n<b>{Countdown(Rewards.GiftWait)}</b>");
            giftButtonImage.color = ready ? ReadyColor : UiKit.ButtonColor;
        }

        private static void SetIcon(Text icon, Text caption, string name, bool on)
        {
            icon.color = on ? Color.white : new Color(1f, 1f, 1f, 0.3f);
            caption.text = on ? name : "<color=#FF6680>OFF</color>";
        }

        private static string Countdown(TimeSpan t)
        {
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            return $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}";
        }

        /// <summary>Called every frame from Update(): moves the character and ticks the gift countdown.</summary>
        private void UpdateLobby(float dt)
        {
            if (previewHead != null && mainPanel.activeSelf)
            {
                // Drive round a circle on the land, facing where it goes.
                previewAngle += dt * 1.6f;
                previewHead.anchoredPosition = new Vector2(Mathf.Cos(previewAngle), Mathf.Sin(previewAngle)) * 95f;
                previewHead.localRotation = Quaternion.Euler(0f, 0f, previewAngle * Mathf.Rad2Deg + 90f);
            }

            lobbyClock += dt;
            if (lobbyClock < 0.5f) return;
            lobbyClock = 0f;
            if (mainPanel.activeSelf && giftButtonText != null) RefreshGiftButton();
            if (giftPanel != null && giftPanel.activeSelf) RefreshGiftPanel();
        }

        /// <summary>"Explosion · Sword · No ads" for the chosen level.</summary>
        private static string FeaturesText(int levelIndex)
        {
            LevelTuning row = LevelPlan.Row(levelIndex);
            if (row == null) return "";
            var names = new List<string>();
            if (row.crown) names.Add("Crown");
            if (row.sword) names.Add("Sword");
            if (row.nitro) names.Add("Nitro");
            if (row.ghost) names.Add("Ghost");
            if (row.explosion) names.Add("Explosion");
            if (row.challenge) names.Add("Enemy against the clock");
            string list = names.Count > 0 ? string.Join(" · ", names) : "No prizes";
            return $"{list}   ·   {row.botCount} enemies   ·   Goal {row.winPercent:0}%" + (row.ads ? "" : "   ·   No ads");
        }

        // ------------------------------------------------------------------ daily reward, gift, shop

        private void BuildLobbyPanels()
        {
            BuildChallenges();
            BuildRoomPanels();
            BuildDaily();
            BuildGift();
            BuildShop();
        }

        private void ShowLobbyPanel(GameObject panel)
        {
            if (dailyPanel == null) return;
            dailyPanel.SetActive(panel == dailyPanel);
            giftPanel.SetActive(panel == giftPanel);
            shopPanel.SetActive(panel == shopPanel);
            challengePanel.SetActive(panel == challengePanel);
            roomPanel.SetActive(panel == roomPanel);
            novaPanel.SetActive(panel == novaPanel);
            if (panel == roomPanel) RefreshRoomPanel();
            if (panel == novaPanel) RefreshNovaPanel();
            if (panel == challengePanel) RefreshChallenges();
            if (panel == dailyPanel) RefreshDaily();
            if (panel == giftPanel) RefreshGiftPanel();
        }

        private GameObject LobbyPanelButton(GameObject panel)
        {
            if (panel == dailyPanel) return (Rewards.DailyReady ? dailyClaim : dailyBack).gameObject;
            if (panel == giftPanel) return (Rewards.GiftReady ? giftOpen : giftBack).gameObject;
            if (panel == challengePanel) return challengeBack.gameObject;
            if (panel == roomPanel) return (roomEnter.gameObject.activeSelf ? roomEnter : roomBack).gameObject;
            if (panel == novaPanel) return (novaStart.gameObject.activeSelf ? novaStart : novaBack).gameObject;
            return shopBack.gameObject;
        }

        // ------------------------------------------------------------------ today's challenges

        private void BuildChallenges()
        {
            challengePanel = Container("Challenges");
            Transform t = UiKit.Panel(challengePanel.transform, "Box", new Vector2(1300, 680), UiKit.PanelColor);
            UiKit.Text(t, "Header", "<b>TODAY'S CHALLENGES</b>", 64, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1200, 90));
            challengeInfo = UiKit.Text(t, "Info", "", 36, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f),
                new Vector2(0f, 30f), new Vector2(1200, 380));
            challengeBack = UiKit.Button(t, "BACK", new Vector2(0f, 80f), new Vector2(340, 96), () => Show(mainPanel),
                40, new Vector2(0.5f, 0f));
        }

        private void RefreshChallenges()
        {
            GameSettings v = Values;
            if (!DailyChallenges.Open(v))
            {
                challengeInfo.text = "No challenges today.";
                return;
            }
            challengeInfo.text =
                ChallengeLine($"Kill {v.dailyKillsGoal} enemies", $"{Mathf.Min(DailyChallenges.KillsToday, v.dailyKillsGoal)} / {v.dailyKillsGoal}",
                    v.dailyKillsCoins, DailyChallenges.KillsDone) + "\n\n" +
                ChallengeLine($"Own {v.dailyPercentGoal:0}% of a map in one life", $"best {DailyChallenges.BestToday:0}%",
                    v.dailyPercentCoins, DailyChallenges.PercentDone) + "\n\n" +
                "<size=28><color=#FFFFFF88>New challenges every day.</color></size>";
        }

        private static string ChallengeLine(string what, string progress, int coins, bool done)
        {
            string prize = $"<color=#FFD54A>●</color> {coins}";
            return done ? $"<b>{what}</b>   <color=#7CFF5C>DONE</color>  {prize}"
                : $"<b>{what}</b>   <color=#FFD54A>{progress}</color>   {prize}";
        }

        private void RefreshChallengeButton()
        {
            if (challengeButtonText == null) return;
            // The button shows only on days the challenges are open (how to open them is not shown).
            bool open = DailyChallenges.Open(Values);
            if (challengeButtonImage.gameObject.activeSelf != open) challengeButtonImage.gameObject.SetActive(open);
            if (!open) return;
            int done = (DailyChallenges.KillsDone ? 1 : 0) + (DailyChallenges.PercentDone ? 1 : 0);
            challengeButtonText.text = $"<b>TODAY'S\nCHALLENGES</b>\n<color=#FFD54A>{done} / 2 done</color>";
            challengeButtonImage.color = done < 2 ? ReadyColor : UiKit.ButtonColor;
        }

        private void BuildDaily()
        {
            dailyPanel = Container("Daily");
            Transform t = UiKit.Panel(dailyPanel.transform, "Box", new Vector2(1500, 720), UiKit.PanelColor);
            UiKit.Text(t, "Header", "<b>DAILY REWARD</b>", 64, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1000, 90));
            UiKit.Text(t, "Hint", "Come back every day: the prize grows. Miss a day and it starts again from day 1.", 28,
                TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -135f), new Vector2(1400, 40))
                .color = new Color(1f, 1f, 1f, 0.55f);

            const float w = 180f, gap = 18f;
            float x0 = -(Rewards.Days - 1) * (w + gap) * 0.5f;
            for (int d = 0; d < Rewards.Days; d++)
            {
                var card = new GameObject("Day" + (d + 1), typeof(RectTransform), typeof(Image));
                UiKit.Rect(card, t, new Vector2(0.5f, 0.5f), new Vector2(x0 + d * (w + gap), 40f), new Vector2(w, 230));
                var img = card.GetComponent<Image>();
                img.raycastTarget = false;
                dayCards.Add(img);
                dayTexts.Add(UiKit.Text(card.transform, "Text", "", 34, TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w, 230)));
            }

            dailyInfo = UiKit.Text(t, "Info", "", 34, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f),
                new Vector2(0f, 190f), new Vector2(1300, 50));
            dailyClaim = UiKit.Button(t, "CLAIM", new Vector2(-200f, 80f), new Vector2(340, 96), () =>
            {
                int coins = Rewards.ClaimDaily(Values);
                if (coins > 0) Haptics.Vibrate(80, 0.6f, true);
                RefreshDaily();
                if (coins > 0) dailyInfo.text = $"<color=#FFD54A><b>+{coins} coins!</b></color>  See you tomorrow.";
            }, 44, new Vector2(0.5f, 0f));
            dailyBack = UiKit.Button(t, "BACK", new Vector2(200f, 80f), new Vector2(340, 96), () => Show(mainPanel),
                40, new Vector2(0.5f, 0f));
        }

        private void RefreshDaily()
        {
            int today = Rewards.DailyToday;
            bool ready = Rewards.DailyReady;
            for (int d = 0; d < Rewards.Days; d++)
            {
                bool done = d < today || (d == today && !ready);
                bool isToday = d == today;
                dayCards[d].color = isToday && ready ? ReadyColor
                    : done ? new Color(0.08f, 0.1f, 0.18f, 0.9f) : UiKit.ButtonColor;
                string coins = $"<color=#FFD54A>●</color> {Rewards.DailyCoins(Values, d)}";
                dayTexts[d].text = $"<size=28>DAY {d + 1}</size>\n\n<b>{coins}</b>\n\n" +
                                   (done ? "<size=26><color=#7CFF5C>TAKEN</color></size>"
                                       : isToday ? "<size=26><color=#FFD54A>TODAY</color></size>" : "<size=26> </size>");
                dayTexts[d].color = done ? new Color(1f, 1f, 1f, 0.5f) : Color.white;
            }
            dailyClaim.gameObject.SetActive(ready);
            dailyInfo.text = ready ? $"Today: <color=#FFD54A><b>+{Rewards.DailyCoins(Values, today)} coins</b></color>"
                : "Already taken today. Come back tomorrow!";
            coinsText.text = $"<color=#FFD54A>●</color> <b>{Progress.Coins}</b>";
        }

        private void OpenGiftPanel() => Show(giftPanel);

        /// <summary>Ads in the lobby only once the player has reached level 4 (levels 1-3 are ad-free).</summary>
        private static bool LobbyAdsAllowed => Progress.Unlocked >= 3;

        private void BuildGift()
        {
            giftPanel = Container("Gift");
            Transform t = UiKit.Panel(giftPanel.transform, "Box", new Vector2(1000, 600), UiKit.PanelColor);
            UiKit.Text(t, "Header", "<b>FREE GIFT</b>", 64, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(900, 90));
            giftInfo = UiKit.Text(t, "Info", "", 44, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f),
                new Vector2(0f, 40f), new Vector2(900, 160));

            giftOpen = UiKit.Button(t, "OPEN", new Vector2(-230f, 200f), new Vector2(400, 96), () => ClaimGift(1),
                44, new Vector2(0.5f, 0f));
            giftAd = UiKit.Button(t, "", new Vector2(230f, 200f), new Vector2(400, 96), () =>
            {
                if (!Rewards.GiftReady) return;
                Ads.Service.ShowRewarded("Gift", Values.giftAdSeconds, true, watched => ClaimGift(watched ? Values.giftAdMultiplier : 1));
            }, 36, new Vector2(0.5f, 0f));
            giftBack = UiKit.Button(t, "BACK", new Vector2(0f, 75f), new Vector2(340, 90), () => Show(mainPanel),
                40, new Vector2(0.5f, 0f));
        }

        /// <summary>Real time until which the "+coins" message stays on the gift panel.</summary>
        private float giftMessageUntil;

        private void ClaimGift(int multiplier)
        {
            int coins = Rewards.ClaimGift(Values, multiplier);
            RefreshGiftPanel();
            if (coins <= 0) return;
            Haptics.Vibrate(80, 0.6f, true);
            giftInfo.text = $"<color=#FFD54A><b>+{coins} coins!</b></color>\n<size=32>Next gift in {Values.giftHours:0.#} hours</size>";
            giftMessageUntil = Time.unscaledTime + 3f;
            coinsText.text = $"<color=#FFD54A>\u25CF</color> <b>{Progress.Coins}</b>";
        }

        private void RefreshGiftPanel()
        {
            bool ready = Rewards.GiftReady;
            giftOpen.gameObject.SetActive(ready);
            giftAd.gameObject.SetActive(ready && LobbyAdsAllowed && Values.giftAdMultiplier > 1);
            UiKit.SetLabel(giftAd, $"x{Values.giftAdMultiplier}  WATCH AD");
            if (Time.unscaledTime < giftMessageUntil) return; // keep showing "+10 coins!" for a moment
            giftInfo.text = ready
                ? $"Your gift: <color=#FFD54A><b>+{Values.giftCoins} coins</b></color>"
                : $"Next gift in\n<b>{Countdown(Rewards.GiftWait)}</b>";
        }

        private void BuildShop()
        {
            shopPanel = Container("Shop");
            Transform t = UiKit.Panel(shopPanel.transform, "Box", new Vector2(1400, 720), UiKit.PanelColor);
            UiKit.Text(t, "Header", "<b>SHOP</b>", 64, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(900, 90));

            string[] items = { "SMALL COIN PACK\n<color=#FFD54A>●</color> 200", "BIG COIN PACK\n<color=#FFD54A>●</color> 1000",
                               "NO ADS\n<size=28>forever</size>" };
            for (int i = 0; i < items.Length; i++)
            {
                var card = new GameObject("Item" + i, typeof(RectTransform), typeof(Image));
                UiKit.Rect(card, t, new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 420f, 40f), new Vector2(380, 300));
                card.GetComponent<Image>().color = UiKit.ButtonColor;
                UiKit.Text(card.transform, "Text", $"<b>{items[i]}</b>\n\n<size=30><color=#FFFFFF77>COMING SOON</color></size>", 38,
                    TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(380, 300));
            }
            UiKit.Text(t, "Note", "Buying with real money needs the Google Play store set up. It comes in a later update.", 28,
                TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 175f), new Vector2(1300, 40))
                .color = new Color(1f, 1f, 1f, 0.55f);
            shopBack = UiKit.Button(t, "BACK", new Vector2(0f, 80f), new Vector2(340, 96), () => Show(mainPanel),
                40, new Vector2(0.5f, 0f));
        }
    }
}
