# Version 2: screens, sizes and events

The guide the PRD's Unity prompts ask for (Architecture, Lobby, Season Pass, Store).

**You do not need to build anything by hand.** The screens are built by code when the game runs, so the scenes stay
almost empty. Use this page to know what is where, to change a size, or to rebuild a screen as a prefab later.

## 1. Folders

```
Assets/_Project/
  Core/        services, save, navigation between screens, boot
  Lobby/       lobby screen, land, currency pills, widgets, bottom bar
  Round/       the game itself, results, levels and coins
  Store/       store pop-up, offers, daily gift, free gems
  SeasonPass/  missions, reward track, Gold Pass
  Trading/  LiveOps/  Metrics/
  Config/      V2Config: every number (filled from the Excel)
  UI/          shared buttons, bars, icons, countdown, price, toast
  Debug/       debug panel
  Editor/      menu Territory.io > Version 2 (creates the scenes)
```

## 2. How it fits together

- Scenes: `V2_Boot` -> `V2_Lobby` -> `V2_Round` -> `V2_Lobby`. Everything else opens over the lobby.
- `Svc` holds the services. They are created once in Boot and stay alive.
- Screens only draw and pass taps on. Rules, prices and rewards are in the services.
- `Svc.Nav` opens and closes screens: `Store(section)`, `SeasonPass()`, `GoldPass()`, `Trading()`, `Tiers()`, `Settings()`, `Fuel()`, `Event(ev)`.
- Every number comes from `V2Config`, which is filled from `BackOffice/Territory_V2_BackOffice.xlsx`.

## 3. Settings for every screen

1. Canvas: Screen Space - Overlay.
2. Canvas Scaler: **Scale With Screen Size**, reference **1080 x 1920**, match **0.5**.
3. Child `SafeArea`: stretched, then fitted to the phone's safe area by `SafeAreaFitter`. All content goes inside it.

In the tables: *anchor* is min = max unless it says stretch (x, y; 0,0 = bottom left). *Pivot* is the same as the anchor
unless written. Position and size are in reference pixels.

## 4. Lobby (`Lobby/LobbyScene.cs`)

| Object | Anchor | Pivot | Position | Size |
|---|---|---|---|---|
| Sky | stretch | | 0, 0 | full screen |
| SafeArea / Land (scroll view, both axes, pinch zoom) | stretch | | 0, 65 | full, 470 less in height |
| Land / Content | 0.5, 0.5 | | 0, 0 | 3620 x 2300, scale 0.85 (`landStartZoom`) |
| SafeArea / TopBar | stretch on top | 0.5, 1 | 0, 0 | full width x 170 |
| TopBar / Row | 0.5, 0.5 | | 0, 0 | 1080 x 170 |
| Row / Pill_Coins, Pill_Gems, Pill_Fuel | 0.5, 1 | | -396 / -92 / 212, -37 | 262 x 96 |
| Row / Settings button | 1, 1 | 0.5, 0.5 | -79, -85 | 120 x 120 |
| SafeArea / LeftRail | 0, 1 | 0.5, 1 | 100, -330 | 180 x 640 |
| SafeArea / RightRail | 1, 1 | 0.5, 1 | -100, -330 | 180 x 640 |
| Rail / Widget 1, 2, 3 | 0.5, 1 | | 0, -100 / -310 / -520 | 170 x 170 |
| Widget / Timer | 0.5, 0 | | 0, -14 | 150 x 46 |
| Widget / Dot | 1, 1 | | -6, -6 | 44 x 44 |
| SafeArea / BottomBar | 0.5, 0 | | 0, -20 | 1120 x 330 |
| BottomBar / Store, Season, Trading, Tiers | 0.5, 0 | | -448 / -280 / 280 / 448, 160 | 150 x 190 |
| BottomBar / PLAY | 0.5, 0 | | 0, 170 | 360 x 250 |

A widget is a wooden sign on two ropes: the picture sits on a 140 x 100 plate in the widget's own colour.
The dot shows a number when more than one thing can wait (Season).

On tall, narrow phones the top and bottom bars get smaller together so nothing is cut off at the sides.

## 5. Store pop-up (`Store/StorePopup.cs`)

| Object | Anchor | Pivot | Position | Size |
|---|---|---|---|---|
| Dim (tap closes) | stretch | | 0, 0 | full screen |
| SafeArea / Stall | 0.5, 0.5 | | 0, -56 | 960 x 1560 |
| Stall / PostLeft, PostRight | 0, 0 and 1, 0 | | 14 / -14, 0 | 46 x 1520 |
| Stall / Board | 0.5, 0 | | 0, 34 | 890 x 1470 |
| Board / Scroll (vertical) | 0.5, 0 | | 0, 34 | 870 x 1310 |
| Stall / Awning | 0.5, 1 | | 0, 0 | 972 x 150 |
| Stall / Sign | 0.5, 1 | | 0, 34 | 430 x 112 |
| Stall / Close (X) | 1, 1 | | 14, 34 | 110 x 110 |
| Stall / Counter | 0.5, 0 | | 0, 0 | 960 x 60 |

Rows inside Scroll / Content, from top to bottom, each 846 wide. A row that is not needed is not created and the gap closes.

| Row | Height | Inside |
|---|---|---|
| Row_promo | 300 | title, up to 2 rewards, tag 140 x 66, countdown, price button 270 x 100 |
| Row_pass | 320 | icon 160, title, benefits, "Valid for 7 days" or "Owned, N days left", price button 270 x 100 |
| Header_gems + Offers_gems | 72 + 390 | 3 crates of 271 x 390, 16 apart |
| Header_coins + Offers_coins | 72 + 390 | the same |
| Header_harvest + Offers_harvest | 72 + 390 | the same, with baskets |
| Header_fuel + Row_fuel | 72 + 190 | fill button 220 x 110, ad button 170 x 110 |
| Row_freegems | 200 | icon 130, step text, ad button 240 x 120, or a 24 hour countdown |
| Row_gift | 280 | gift 200, title, OPEN button 290 x 108, or a countdown |

A crate: picture area 239 x 190 at the top, amount 251 x 60, price button 241 x 96 at the bottom, tag 241 x 50 on top.

## 6. Season Pass (`SeasonPass/SeasonPassScreen.cs`)

| Object | Anchor | Pivot | Position | Size |
|---|---|---|---|---|
| SafeArea / Screen | 0.5, 0.5 | | 0, 0 | 1040 x 1860 |
| Screen / Back | 0, 1 | 0.3, 0.7 | 10, -10 | 110 x 110 |
| Screen / season name | 0, 1 | | 130, -22 | 600 x 80 |
| Screen / countdown | 0, 1 | | 130, -98 | 600 x 48 |
| Screen / GoldCorner (Get Gold) | 1, 1 | | -30, -30 | 270 x 110 |
| Screen / Level | 0.5, 1 | | 0, -165 | 980 x 330 |
| Level / Badge now, Badge next | 0, 1 and 1, 1 | | 24 / -24, -24 | 110 x 84 |
| Level / Bar | 0.5, 1 | | 0, -36 | 680 x 60 |
| Level / Next (3 cards of 303 x 166) | 0.5, 0 | | 0, 16 | 940 x 170 |
| Screen / tabs Daily Missions, Rewards | 0.5, 1 | | -245 / 245, -510 | 480 x 100 |
| Screen / Body | 0.5, 0 | | 0, 28 | 980 x 1210 |

**Daily Missions tab** (in Body): Scroll (vertical), anchor 0.5, 1, position 0, -86, size 960 x 1108. Each mission is 940 x 220, 20 apart.

**Rewards tab** (in Body): Scroll (horizontal), anchor 1, 1, position -12, -80, size 834 x 620. One column of 200 x 600 per level,
216 from one to the next: free reward on top (184 x 216 at y 172), level badge in the middle, gold reward below (184 x 216 at y -172).
Below it, **Claim all** and **Unlock**: anchor 0.5, 0, position -245 / 245, 190, size 450 x 130.

## 7. Round (`Round/RoundHud.cs`)

| Object | Anchor | Pivot | Position | Size |
|---|---|---|---|---|
| SharePill (land %) | 0, 1 | same | 30, -30 | 300 x 110 |
| TimerPill (when there is a clock) | 0.5, 1 | same | 0, -30 | 250 x 110 |
| Button_Pause | 1, 1 | same | -30, -30 | 110 x 110 |
| KillsPill | 0, 1 | same | 30, -160 | 170 x 76 |
| TopThree (three biggest lands) | 1, 1 | same | -30, -160 | 370 x 170 |
| EventLine (live events) | 0.5, 1 | same | 0, -346 with the top three, -170 without | 820 x 80 |

In a live event the pills, the event line and the results ribbon take the event's own colour.

## 8. Style rules built into the shared parts (`UI/Ui.cs`, `UI/Theme.cs`)

- **Colours and fonts** come only from the theme: sheet **Main**, section `theme`, in the version 2 Excel. Screens hold no colour codes.
- **Text** is never smaller than 28 (`Ui.MinText`). Text that shrinks to fit stops there. Numbers use the display font.
- **Tap area** is at least 132 x 132 (`Ui.MinTap`). A smaller button gets a bigger invisible area around it (`Ui.GrowTap`), and it never covers its neighbour.
- **Gaps** between things you can tap: at least 16.
- **Green** is only for the main action of a screen. Things that open a screen, and tabs, are blue. Purple always means an ad.
- **Floating parts** (pills, toasts) have a drop shadow and a light top edge (`Ui.Float`).

### The sharper, more colourful look (Amit, 2027-01-01)
- **Lands are plain strong colours.** The crops are only a faint pattern in the land's own colour. Every land has a light top edge, a darker side and a thin dark line around it. Trails have a dark rim, heads have a shadow.
- **Sharp:** borders are smooth lines without the grid's steps (`Resources/TerritoryLandV2.shader`), 4x anti-aliasing and the phone's own resolution are on (`DisplaySetup.Apply` in `Svc.Init`), icons and farm drawings are made 1.5 times larger than they show.
- **Gloss:** `Ui.Box`, `Ui.Button` and the icons are lighter at the top and deeper at the bottom (`Gloss` in `UI/Ui.cs`).
- Values, in the back office (`Territory_V2_BackOffice.xlsx`, sheet Main, section `theme`): `landCropStrength` 0.1 (0 = no crops), `landDepth` 0.28, `landEdge` 0.1, `gloss` 1, and all the colours.

## 9. Reusable views

| View | File | What it shows |
|---|---|---|
| `CurrencyView` | Lobby/LobbyViews.cs | icon, number that counts up, "+" |
| `WidgetSlotView`, `NavButtonView` | Lobby/LobbyViews.cs | rail widget; bottom button with a dot |
| `MissionView`, `RewardView`, `LevelNodeView` | SeasonPass/SeasonViews.cs | a mission; a reward; one level of the track |
| `BannerView`, `StoreContainerView`, `GiftView` | Store/StoreViews.cs | a wide row; a crate; the daily gift |
| `CountdownView`, `PriceView` | UI/Views.cs | a clock that calls back at zero; a price with a loading state |
| `Toast` (the prompts' ToastView) | UI/Toast.cs | a short message |

## 10. Events in the code

| Script | Events |
|---|---|
| `LobbyScene` | `OnPlayPressed`, `OnWidgetClicked(id)` |
| `NavigationService` | `OnPanelOpened(name)`, `OnPanelClosed(name)` |
| `CurrencyService` | `OnCurrencyChanged(currency, old, new)` |
| `InventoryService` | `OnInventoryChanged(crop, change, reason)` |
| `LandProgressService` | `OnTileUnlocked(tile)`, `OnHarvested(tile, crop, amount)` |
| `StoreService` | `OnPurchaseStarted`, `OnPurchaseSucceeded`, `OnPurchaseFailed` (id), `OnDailyGiftClaimed(reward)`, `OnChanged` |
| `SeasonService` | `OnSeasonCurrencyChanged`, `OnLevelReached(level)`, `OnGoldPassUnlocked`, `OnRewardClaimed(level, gold)`, `OnSeasonEnded`, `OnGraceChanged` |
| `MissionService` | `OnMissionProgress`, `OnMissionCompleted`, `OnMissionClaimed` (mission), `OnMissionsRefreshed` |
| `TradingService`, `LiveOpsService` | `OnChanged` |
| `SaveService`, `OnlineService` | `Saved`, `OnlineChanged(online)` |
| `GameEventBus` | `OnOpponentKilled`, `OnLandCaptured(amount, inSingleLoop)`, `OnLevelPassed`, `OnCornHarvested`, `OnCornSold`, `OnRoundEnded(result)` |

Red dots read these: `Svc.Season.AnyClaimable`, `Svc.Missions.AnyClaimable`, `Svc.Progress.HasNewTier`, `Svc.Store.HasDot`.

## 11. Analytics names (written to the log for now)

- **Lobby**: `lobby_opened`, `play_pressed`, `nav_button_pressed`, `currency_tapped`, `currency_changed`, `widget_shown`, `widget_clicked`,
  `fuel_empty_popup_shown`, `land_tile_unlocked`, `field_harvested`, `settings_opened`, `tiers_opened`
- **Store**: `store_opened`, `store_closed`, `store_item_viewed`, `store_item_clicked`, `purchase_started`, `purchase_succeeded`, `purchase_failed`,
  `gems_spent`, `daily_gift_opened`, `daily_promo_shown`, `daily_promo_purchased`, `ad_gems_offered`, `ad_gems_claimed`
- **Season Pass**: `season_pass_opened`, `mission_shown`, `mission_progress`, `mission_completed`, `mission_claimed`, `season_currency_earned`,
  `level_reached`, `reward_claimed`, `gold_pass_viewed`, `gold_pass_purchased`, `season_ended`, `season_grace_expired`
