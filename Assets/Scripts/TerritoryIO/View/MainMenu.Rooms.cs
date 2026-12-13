using System.Collections.Generic;
using TerritoryIO.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace TerritoryIO.View
{
    /// <summary>
    /// Lobby part: the CHALLENGE ROOM and SUPERNOVA CHALLENGE buttons (the row under Shop / High scores) and their
    /// panels. The Challenge Room opens with enough stars and costs crop coins of one kind; Supernova opens on a day
    /// you earned 100 stars. The rules are in GameManager.Rooms.cs, the numbers in the Excel sheet "Main settings".
    /// </summary>
    public partial class MainMenu
    {
        private GameObject roomPanel, novaPanel;
        private Button roomButton, novaButton, roomEnter, roomBack, novaStart, novaBack;
        private Text roomInfo, novaInfo, starsText;
        private readonly List<Image> roomCards = new List<Image>();
        private readonly List<Text> roomCardTexts = new List<Text>();
        private int roomChoice = -1;

        private static readonly Color LockedColor = new Color(0.10f, 0.12f, 0.18f, 0.7f);
        private static readonly Color ChosenColor = new Color(0.55f, 0.42f, 0.05f, 0.95f);

        private GameSettings RoomValues => game.LobbyValues;

        /// <summary>The two buttons, in the row under SHOP / HIGH SCORES / QUIT.</summary>
        private void BuildRoomButtons(Transform t, float y)
        {
            var size = new Vector2(470, 76);
            roomButton = UiKit.Button(t, "", new Vector2(-250f, y), size, () => Show(roomPanel), 30);
            novaButton = UiKit.Button(t, "", new Vector2(250f, y), size, () => Show(novaPanel), 30);

            // Your stars, under the coins (top right).
            starsText = UiKit.Text(t, "Stars", "", 36, TextAnchor.UpperRight, new Vector2(1f, 1f),
                new Vector2(-50f, -110f), new Vector2(500, 50));
        }

        private void RefreshRoomButtons()
        {
            if (roomButton == null) return;
            GameSettings v = RoomValues;
            int stars = CropWallet.TotalStars;
            starsText.text = $"<color=#FFD54A>★</color> <b>{stars}</b> stars";

            bool roomOpen = GameManager.ChallengeRoomOpen(v);
            UiKit.SetLabel(roomButton, roomOpen ? "<b>CHALLENGE ROOM</b>"
                : $"<color=#FFFFFF77><b>CHALLENGE ROOM</b>  ★ {stars}/{v.challengeRoomUnlockStars}</color>");
            roomButton.GetComponent<Image>().color = roomOpen ? ReadyColor : LockedColor;

            bool novaOpen = GameManager.SupernovaOpen(v);
            UiKit.SetLabel(novaButton, novaOpen ? "<b>SUPERNOVA CHALLENGE</b>"
                : $"<color=#FFFFFF77><b>SUPERNOVA</b>  ★ {CropWallet.StarsToday}/{v.supernovaStarsPerDay} today</color>");
            novaButton.GetComponent<Image>().color = novaOpen ? new Color(0.45f, 0.18f, 0.6f, 0.95f) : LockedColor;
        }

        // ------------------------------------------------------------------ Challenge Room panel

        private void BuildRoomPanels()
        {
            roomPanel = Container("ChallengeRoom");
            Transform t = UiKit.Panel(roomPanel.transform, "Box", new Vector2(1500, 900), UiKit.PanelColor);
            UiKit.Text(t, "Header", "<b>CHALLENGE ROOM</b>", 64, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(1200, 90));
            roomInfo = UiKit.Text(t, "Info", "", 30, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f),
                new Vector2(0f, -170f), new Vector2(1400, 130));

            // Your crop coins and stars, one card per crop: pick the crop you play (and pay with).
            const float w = 250f, h = 170f, gap = 20f;
            for (int crop = 0; crop < Crops.CoinCrops; crop++)
            {
                int c = crop;
                int col = crop % 5, row = crop / 5;
                var pos = new Vector2((col - 2) * (w + gap), 60f - row * (h + gap));
                Button card = UiKit.Button(t, "", pos, new Vector2(w, h), () => { roomChoice = c; RefreshRoomPanel(); }, 30);
                Text label = card.GetComponentInChildren<Text>();
                var lt = (RectTransform)label.transform;
                lt.anchorMin = lt.anchorMax = new Vector2(0.5f, 0.5f);
                lt.anchoredPosition = new Vector2(38f, 0f);
                lt.sizeDelta = new Vector2(160f, h);
                var icon = new GameObject("Coin", typeof(RectTransform), typeof(Image));
                UiKit.Rect(icon, card.transform, new Vector2(0.5f, 0.5f), new Vector2(-62f, 10f), new Vector2(100, 100));
                var img = icon.GetComponent<Image>();
                img.sprite = SpriteFactory.CropCoin(crop);
                img.preserveAspect = true;
                img.raycastTarget = false;
                UiKit.Text(card.transform, "Name", Crops.Names[crop], 22, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f),
                    new Vector2(-62f, 22f), new Vector2(130, 30)).color = new Color(1f, 1f, 1f, 0.7f);
                roomCards.Add(card.GetComponent<Image>());
                roomCardTexts.Add(label);
            }

            roomEnter = UiKit.Button(t, "", new Vector2(-230f, 80f), new Vector2(560, 96), EnterRoom, 34, new Vector2(0.5f, 0f));
            roomBack = UiKit.Button(t, "BACK", new Vector2(290f, 80f), new Vector2(300, 96), () => Show(mainPanel),
                40, new Vector2(0.5f, 0f));

            // Supernova panel
            novaPanel = Container("Supernova");
            Transform n = UiKit.Panel(novaPanel.transform, "Box", new Vector2(1300, 720), UiKit.PanelColor);
            UiKit.Text(n, "Header", "<b>SUPERNOVA CHALLENGE</b>", 64, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1200, 90));
            novaInfo = UiKit.Text(n, "Info", "", 32, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f),
                new Vector2(0f, 30f), new Vector2(1200, 400));
            novaStart = UiKit.Button(n, "START", new Vector2(-200f, 80f), new Vector2(340, 96), StartNova, 44, new Vector2(0.5f, 0f));
            novaBack = UiKit.Button(n, "BACK", new Vector2(200f, 80f), new Vector2(340, 96), () => Show(mainPanel),
                40, new Vector2(0.5f, 0f));
        }

        private void RefreshRoomPanel()
        {
            GameSettings v = RoomValues;
            int entry = v.challengeRoomEntryCoins;
            bool open = GameManager.ChallengeRoomOpen(v);
            if (roomChoice < 0 || CropWallet.Coins(roomChoice) < entry) roomChoice = CropWallet.RichestCrop();

            for (int crop = 0; crop < Crops.CoinCrops; crop++)
            {
                int coins = CropWallet.Coins(crop), stars = CropWallet.Stars(crop);
                bool enough = coins >= entry;
                roomCardTexts[crop].text = $"<b>{coins}</b>\n<size=26><color=#FFD54A>★ {stars}</color></size>";
                roomCardTexts[crop].color = enough ? Color.white : new Color(1f, 1f, 1f, 0.45f);
                roomCards[crop].color = crop == roomChoice && enough && open ? ChosenColor : enough ? UiKit.ButtonColor : LockedColor;
            }

            string rules = $"You + {v.challengeRoomBots} enemies, every one a different crop. In {v.challengeRoomSeconds:0} s take as many crops " +
                           $"of YOUR kind as you can: touch them or take the land under them.\nMost crops = <color=#FFD54A>+{v.challengeRoomWinCoins} coins</color>.  " +
                           $"Every crop you take = {v.roomCoinsPerCrop} coin of it.  Entry: <b>{entry} coins of the crop you play</b>.";
            bool canPay = CropWallet.Coins(roomChoice) >= entry;
            if (!open)
                roomInfo.text = rules + $"\n<color=#FF8CA0>Locked: you need ★ {v.challengeRoomUnlockStars} stars (you have {CropWallet.TotalStars}).</color>";
            else
                roomInfo.text = rules;

            roomEnter.gameObject.SetActive(open);
            UiKit.SetLabel(roomEnter, canPay
                ? $"ENTER AS {Crops.Names[roomChoice].ToUpperInvariant()}   <size=28>(● {entry})</size>"
                : $"<color=#FFFFFF66>NEED {entry} COINS OF ONE CROP</color>");
        }

        private void EnterRoom()
        {
            if (roomChoice < 0 || !GameManager.ChallengeRoomOpen(RoomValues)) return;
            if (!game.StartChallengeRoom(roomChoice)) RefreshRoomPanel();
        }

        private void RefreshNovaPanel()
        {
            GameSettings v = RoomValues;
            bool open = GameManager.SupernovaOpen(v);
            novaInfo.text = $"Everyone for himself: you + {v.supernovaBots} players, {v.supernovaSeconds:0} seconds.\n" +
                            $"Nobody has land. You only drive, leaving a trail of your last {v.supernovaTrailSeconds:0} seconds.\n" +
                            "Touch someone's trail and he is out (they can do it to you too).\n" +
                            $"Take as many crops of your kind (Corn) as you can. Most crops = <color=#FFD54A>+{v.supernovaWinCoins} coins</color>.\n\n" +
                            (open ? "<color=#7CFF5C><b>OPEN TODAY!</b></color>"
                                : $"<color=#FF8CA0>Opens on a day you earn ★ {v.supernovaStarsPerDay} stars (today: {CropWallet.StarsToday}).</color>");
            novaStart.gameObject.SetActive(open);
        }

        private void StartNova()
        {
            if (!game.StartSupernova()) RefreshNovaPanel();
        }
    }
}
