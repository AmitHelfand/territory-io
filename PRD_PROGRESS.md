# PRD check, one chapter per version

Amit's plan (2026-12-20): go through the PRD chapters one by one. Each version changes only one chapter,
and checks that every requirement in it works in the game (version 2, `Assets/_Project`).

| # | Chapter | Status | PR |
|---|---|---|---|
| 1 | PRD: Lobby Screen | Checked, gaps fixed | this PR |
| 2 | PRD: Store | Next | |
| 3 | PRD: Season Pass | | |
| 4 | PRD: Core-Mode Produce, Crafting, and Trading | | |
| 5 | PRD: Live Ops Events | | |
| 6 | PRD: Difficulty and Excitement Metrics | | |

## Chapter 1: Lobby Screen

Status of every requirement. "Already" = it was in version 2 before this check. "Fixed" = added in this version.

### Top bar
| ID | Requirement | Status | Where |
|---|---|---|---|
| TB-1 | Coins, Gems, Fuel with icon and number | Already | `Lobby/LobbyScene.cs` `Counter` |
| TB-2 | Fuel as current/max | Already. Fixed: the max now follows the back office if it changes | `LobbyScene.Update` |
| TB-3 | Currency changes count up | Already | `UI/Ui.cs` `CountUpText` |
| TB-4 | Tapping a currency opens its Store section | Already (Coins and Gems open those Store sections, Fuel opens the fuel refill) | `CurrencyTapped` |
| TB-5 | Settings button | Already | `SettingsPanel` |

### Land
| ID | Requirement | Status | Where |
|---|---|---|---|
| LD-1 | Scrollable, zoomable tiles with fields | Already (pinch and mouse wheel, `landMinZoom`/`landMaxZoom`) | `LandView`, `LandZoom` |
| LD-2 | Locked (fog) or unlocked (field) | Already | `LandView.Refresh` |
| LD-3 | New tiles open with a short reveal | Already | `LandView.PlayReveals` |
| LD-4 | Scroll clamped to the land, with inertia | Already | `LandView.Build` |
| LD-5 | Tapping a locked frontier tile says how to unlock it | Already | `LandProgressService.UnlockHint` |
| LD-6 | Land saved between sessions | Already | `SaveData.unlockedTiles`, `fields` |

### Left rail (live ops) and right rail (promos)
| ID | Requirement | Status | Where |
|---|---|---|---|
| LO-1 | 3 slots on the left | Already | `BuildRails` |
| LO-2 | Fill from the top, only when an event is on | Already | `FillRail`, `LiveOpsWidgetFeed` |
| LO-3 | Icon, label, optional timer, optional dot | Already | `WidgetView` |
| LO-4 | Tap opens the event | Already | `EventInfoPopup` |
| LO-5 | Empty slots hidden or placeholders (setting) | Already | `balance.showEmptyWidgetSlots` |
| PR-1 | 3 promo slots on the right, same behaviour | Already | `PromoWidgetFeed` |
| PR-2 | Timer and offer label | Already (daily promo shows its "-60%" tag and the time to reset) | `PromoWidgetFeed` |
| PR-3 | Tap opens the offer | Already | Store opens at that offer |

### Bottom bar
| ID | Requirement | Status | Where |
|---|---|---|---|
| BB-1 | Play is the biggest, in the centre | Already | `BuildBottomBar` |
| BB-2 | Store, Season Pass, Trading, Tiers, two on each side | Already | `BuildBottomBar` |
| BB-3 | Icon, label, optional dot on each | Fixed: Tiers had no dot. It now shows a dot when you reach a new tier, until you open Tiers | `TiersScreen.HasNewTier`, `SaveData.tierSeen` |
| BB-4 | Play costs fuel; no fuel = "Not enough fuel" popup with refills | Already (gems, rewarded ad, timer) | `Play`, `FuelPopup` |
| BB-5 | Each opens its own screen with a back button | Fixed: Store and Trading were pop-ups with an X. They are now full screens with a back button. The phone's back key (Escape on PC) also closes the top screen | `Ui.ScreenBackground`, `Ui.BackButton`, `BackKey` in `UI/Toast.cs` |

### Currencies, states, analytics
| Item | Status |
|---|---|
| Coins from bonus levels and from 100% over several tries | Already (`ProgressService`) |
| Gems sold in the store, Fuel regenerates (also while closed) | Already (`CurrencyService.TickFuel`) |
| First launch: only the first land open, rails mostly empty | Fixed: the rails stay empty until 1 game is played (Excel `liveOpsWidgetsAfterGames`, `promoWidgetsAfterGames`, 0 = from the start) |
| No live ops or promos: empty rails, no layout shift | Already |
| Offline: lobby loads from save; online features off with an explanation | Already (red bar "Offline: purchases, ads and the tournament are off", store says buying is off) |
| Fuel at zero: Play stays, popup on tap | Already |
| Safe areas | Already (`SafeAreaFitter`) |
| Analytics: lobby_opened, play_pressed (fuel), nav_button_pressed, widget_shown/clicked (id, rail, slot), currency_tapped, land_tile_unlocked, fuel_empty_popup_shown | Already. Fixed: the debug panel's "unlock tile" now also logs land_tile_unlocked |

### PRD open questions (answered by defaults, all in the Excel)
- Land grows by levels passed, 1 tile per level (`landUnlockRule`, `tilesPerLevelPassed`).
- Fuel: 5 max, 1 back every 20 minutes, 1 per round, refill 10 gems, ad = 1 fuel.
- Trading content: see the Trading chapter. Tiers: a star ladder, rewards still "coming soon".
- First live ops and promos: the Live events and Daily promos sheets.
- Ads in the lobby: fuel refill ad (Not enough fuel popup) and the Free gems promo.
