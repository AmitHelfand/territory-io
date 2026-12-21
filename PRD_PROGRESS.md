# PRD check, one chapter per version

Amit's plan (2026-12-20): go through the PRD chapters one by one. Each version changes only one chapter,
and checks that every requirement in it works in the game (version 2, `Assets/_Project`).

| # | Chapter | Status | PR |
|---|---|---|---|
| 1 | PRD: Lobby Screen | Done, round 2 (Hay Day look, no settings) | #24, round 2 PR |
| 2 | PRD: Store | Next | |
| 3 | PRD: Season Pass | | |
| 4 | PRD: Core-Mode Produce, Crafting, and Trading | | |
| 5 | PRD: Live Ops Events | | |
| 6 | PRD: Difficulty and Excitement Metrics | | |

## Chapter 1: Lobby Screen

Checked section by section against the PRD text as written (PRD app, "PRD: Lobby Screen", Draft v1).
Round 1 (PR #24) closed the first gaps. Round 2 follows Amit's notes of 2026-12-21:
the land must look like the Hay Day farm, and there are no settings in the game, only in the back office.

### 1-3. Purpose, goals, non-goals
| Item | Status |
|---|---|
| One tap to a round, Play is the dominant element | Done: the biggest button, centred on the bottom bar, wiggling |
| Long-term progress visible: the land reveals more territory | Done: fields open ring by ring around the farmyard, the fog lifts |
| Live ops and promos have a home without clutter | Done: 3 slots left, 3 right, empty slots hidden |
| Entry points to Store, Season Pass, Trading, Tiers | Done: bottom bar |
| Non-goals (final art, real SDKs, social) | Respected: art is drawn in code, ads and purchases are mock services |

### 4. Layout (portrait)
| Item | Status |
|---|---|
| Top bar: Coins, Gems, Fuel, Settings | Coins, Gems, Fuel done. **Settings removed** on Amit's decision (2026-12-21): see TB-5 |
| Centre: scrollable land with fields | Done |
| Left rail 3 live ops slots, right rail 3 promo slots | Done |
| Bottom bar: Play centre, Store, Season Pass, Trading, Tiers | Done |

### 5.1 Top bar
| ID | Requirement | Status | Where |
|---|---|---|---|
| TB-1 | Coins, Gems, Fuel with icon and number | Done | `Lobby/LobbyScene.cs` `Counter` |
| TB-2 | Fuel as current/max | Done (the max follows the back office) | `LobbyScene.Update` |
| TB-3 | Currency changes count up | Done | `UI/Ui.cs` `CountUpText` |
| TB-4 | Tapping a currency opens its Store section | Done. Round 2: Fuel now opens the Store's new **Fuel** section (fill up with gems, or a rewarded ad) instead of a pop-up | `CurrencyTapped`, `StorePopup.Fuel` |
| TB-5 | Settings button opens the settings panel | **Removed by Amit** (2026-12-21): "the only setting will be at the back office". Sound and vibration are Excel values for everyone (`soundOn`, `vibrationOn`). The player name stays "Farmer". The debug panel opens with 4 fingers in development builds | `Core/Services.cs` `ApplyFeel` |

### 5.2 Land ("similar in spirit to the Hay Day meta")
Drawn like a farm seen from above at an angle: diamond tiles, a farmyard with a barn, a farmhouse and a silo in
the middle, ploughed fields with growing crops around it, wild forest with pines, bushes and rocks under fog beyond,
water around the island. All art is drawn in code (`UI/FarmArt.cs`); a sprite in `Resources/Farm/<name>` replaces any piece.

| ID | Requirement | Status | Where |
|---|---|---|---|
| LD-1 | Scrollable, zoomable land of tiles with fields | Done (drag, pinch, mouse wheel; zoom limits in the Excel) | `Lobby/LandView.cs`, `LandZoom` |
| LD-2 | Tiles locked (fogged) or unlocked (visible field) | Done: locked = forest under fog, the ring next to the farm under light fog; unlocked = ploughed field with crops | `LandView.Rebuild` |
| LD-3 | Territory exposed as the player progresses, short reveal animation | Done: on new fields the fog lifts and the trees fade, then the field pops in | `LandView.Reveal` |
| LD-4 | Scrolling clamped to the land, with inertia | Done | `LandView.Build` |
| LD-5 | Tapping a locked frontier tile explains how to unlock it | Done: a toast says how; a wooden sign stands on the next field to open | `LandProgressService.UnlockHint` |
| LD-6 | Land state persists across sessions | Done | `SaveData.unlockedTiles`, `fields` |

### 5.3 and 5.4 Rails
| ID | Requirement | Status |
|---|---|---|
| LO-1 | 3 vertical slots on the left | Done |
| LO-2 | Fill from the top down, only when an event is available | Done |
| LO-3 | Icon, short label, optional countdown, optional dot | Done |
| LO-4 | Tap opens the event | Done (event screen with rules, rewards, Play) |
| LO-5 | Empty slots hidden or placeholders (configurable) | Done: Excel `showEmptyWidgetSlots` |
| PR-1 | 3 slots on the right, same behaviour | Done |
| PR-2 | Timer and visible offer label | Done ("-60%" tag, time to reset) |
| PR-3 | Tap opens the offer | Done (Store opens at that offer) |

### 5.5 Bottom bar
| ID | Requirement | Status |
|---|---|---|
| BB-1 | Play is the largest element, centred | Done |
| BB-2 | Store, Season Pass, Trading, Tiers, two on each side | Done |
| BB-3 | Icon, label, optional dot on each | Done (Tiers dot added in round 1) |
| BB-4 | Play starts a round and uses fuel; no fuel = "Not enough fuel" popup with refills | Done (gems, rewarded ad, timer) |
| BB-5 | Each opens its own screen with a back button | Done (round 1); the phone's back key also works |

### 6. Currencies
| Item | Status |
|---|---|
| Coins from bonus levels and from reaching 100% over several tries | Done (`ProgressService`) |
| Gems sold in the store | Done (mock purchases) |
| Fuel to start rounds, regenerates | Done: 5 max, +1 every 20 minutes, also while closed |

### 7. States and edge cases
| Item | Status |
|---|---|
| First launch: only the first land area open, widget slots mostly empty | Done: the farmyard and 4 fields; before the first game each rail shows at most 1 widget (Excel `firstLaunchWidgetsPerRail`) |
| No live ops or promos: empty rails, no layout shift | Done |
| Offline: lobby loads from the save; online features off with an explanation | Done (red bar; buttons that need the internet are greyed with a note) |
| Fuel at zero: Play stays, popup on tap | Done |
| Notch and safe areas | Done (`SafeAreaFitter`) |

### 8. Analytics events
All 7 are sent: lobby_opened, play_pressed (with fuel), nav_button_pressed, widget_shown and widget_clicked (id, rail, slot), currency_tapped, land_tile_unlocked, fuel_empty_popup_shown.

### 9. Success metrics
The events above measure them. Round 2 adds `seconds_in_lobby` to play_pressed for "time from lobby open to Play".
Store open rate: `store_opened` with its source. Retention: `app_started` with the install id.

### 10. Open questions (answered by defaults, all in the Excel)
- Land grows by levels passed, 1 field per level (`landUnlockRule`, `tilesPerLevelPassed`).
- Fuel: 5 max, 1 back every 20 minutes, 1 per round, refill 10 gems, ad = 1 fuel.
- Trading and Tiers content: their own chapters.
- First live ops and promos: sheets Live events and Daily promos.
- Ads in the lobby: the fuel refill ad (popup and Store Fuel section) and the Free gems promo.
