# PRD check, one chapter per version

Amit's plan (2026-12-20): go through the PRD chapters one by one. Each version changes only one chapter,
and checks that every requirement in it works in the game (version 2, `Assets/_Project`).

| # | Chapter | Status | PR |
|---|---|---|---|
| 1 | PRD: Lobby Screen | Done, round 2 (Hay Day look) | #24, #25 |
| 2 | PRD: Store | Done | #28 |
| 3 | PRD: Season Pass | Done, waiting for Amit to try it in Unity | #29 |
| 4 | PRD: Core-Mode Produce, Crafting, and Trading | Done, waiting for Amit to try it in Unity | #30 |
| 5 | PRD: Live Ops Events | Done, waiting for Amit to try it in Unity | #31 |
| 6 | PRD: Difficulty and Excitement Metrics | Done, waiting for Amit to try it in Unity | #32 |

**Part 2 (Unity prompts)**: Architecture, Lobby, Season Pass, Store, and the Store update. Checked together, see [Part 2](#part-2-unity-prompts). Waiting for Amit to try it in Unity.

**Part 3 (framework, style guide, teardown)**: checked together, see [Part 3](#part-3-framework-style-guide-and-paperio-2-teardown). Waiting for Amit to try it in Unity.

## Chapter 1: Lobby Screen

Checked section by section against the PRD text as written (PRD app, "PRD: Lobby Screen", Draft v1).
Round 1 (PR #24) closed the first gaps. Round 2 (PR #25) follows Amit's notes of 2026-12-21:
the land must look like the Hay Day farm. (Amit first asked to remove the in-game settings, then decided to keep them for now.)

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
| Top bar: Coins, Gems, Fuel, Settings | Done |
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
| TB-5 | Settings button opens the settings panel | Done: name, sound, vibration, restore purchases, version 1, debug panel (development builds; also 4 fingers) | `SettingsPanel` |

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
| BB-5 | Each opens its own screen with a back button | Done (round 1); the phone's back key also works. Chapter 2: the Store is now a pop-up with an X, as its own chapter asks (PS-1, PS-2) |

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

## Chapter 2: Store

Checked section by section against the PRD text as written (PRD app, "PRD: Store", Draft v1). The Season Pass chapter
is not touched: only the gold pass **banner in the store** (6.2) belongs here. Preview: `Docs/v2-store-preview.png`
(drawn from the real store code outside Unity).

### 4 and 5. Presentation and layout
| ID | Requirement | Status |
|---|---|---|
| PS-1 | A pop-up that does not cover the whole screen, lobby dimmed behind | Fixed: it was a full screen that hid the lobby |
| PS-2 | X in the top corner; X or a tap outside closes | Fixed (it had a back arrow). The phone's back key works too |
| PS-3 | Roadside market: wooden stall, striped awning, crates and baskets | Redrawn: posts, counter, scalloped awning, sign, crates for gems and coins, woven baskets for harvest |
| PS-4 | Scrolls vertically | Done. The stall also fits narrow, tall phones |
| PS-5 | Open and close under 0.3 s | Done: 0.25 s and 0.12 s |
| 5 | Order: promo, gold pass, gems, coins, harvest, free gems, daily gift | Fixed. The Fuel section (needed by lobby TB-4) sits between harvest and free gems |

### 6.1 to 6.5 Selling
| ID | Requirement | Status |
|---|---|---|
| DP-1 | Title, reward preview, price, countdown | Done: the countdown is now live |
| DP-2, DP-3 | Changes daily from config; hidden with no gap when there is none | Done (sheet Daily promos, `showDailyPromo`) |
| DP-4 | Tapping the banner buys; purchased state | Fixed: the whole banner is tappable |
| SP-1, SP-2 | $5, 7 days, duration, price, benefits | Fixed: the price was $4.99, now $5.00 (`season.goldPassPrice`) |
| SP-3, SP-4 | Tap to buy, owned state with days left, unlocks levels already reached | Done; an owned pass can't be bought twice |
| GP-1 to GP-3 | 3 packs, growing icon, local price, optional tag, all from config | Done (sheet Gem packs) |
| GP-4 | Tapping the container buys; reward animation | Fixed: whole crate tappable, reward pops up and flies to the counter; a double tap buys once |
| CO-1, CO-4 | 3 coin offers priced in gems, from config | Done (sheet Coin offers) |
| CO-2 | Too few gems: a prompt that scrolls to the gem packs | Fixed: it used to scroll past them |
| CO-3 | Gems out, coins in at once, with feedback | Done |
| HO-1 to HO-4 | 3 goods bundles, amount, price, to the inventory, fixed or rotating | Done (sheet Harvest offers, `harvestRotation`) |

### 6.6 and 6.7 Daily gift and free gems
| ID | Requirement | Status |
|---|---|---|
| DG-1 to DG-3 | Free gift opens with an animation; then ad gifts, amount per day from config | Done (`adGiftsPerDay`) |
| DG-4 | Countdown after the last gift | Done, live |
| DG-5 | Separate weighted tables for free and ad gifts | Done (sheets Free gift, Ad gift) |
| DG-6, FG-6 | Ad fails or is unavailable: stays locked / available, a toast explains | Fixed: also when offline, where the button did nothing |
| DG-7 | Dot on the lobby's Store button | Done |
| FG-1 to FG-3 | Steps of 1, 2, 3 gems, amount and ad icon | Done |
| FG-4, FG-5, FG-7 | 24 h countdown, back to step 1, saved, mockable clock, from config | Done (`freeGemSteps`, `freeGemsCooldownHours`) |

### 8. States and edge cases
| Item | Status |
|---|---|
| Purchase fails or is cancelled | Done: toast, nothing changes |
| Offline: cached prices, buying off with an explanation | Fixed: prices are saved; tapping explains |
| Prices unavailable: skeleton, then retry | Fixed: it was only a fake delay. Retries every `priceRetrySeconds` (3) |
| Gift claimed, pass owned | Done |
| Restore purchases in Settings | Button is there; the mock store has nothing to restore until real purchases are connected |
| Midnight while the store is open | Fixed: could draw every section twice |

### 9. Analytics
All events are sent. Fixed: `store_opened` sources, `store_item_viewed` once per item when it is really on screen, `store_item_clicked`
with section and item, purchases with price and currency, `ad_gems_offered` when the slot is seen.

### 11. Open questions (defaults, all in the Excel)
- Harvest offers cost coins or gems, set per offer.
- Gem packs: 3 sizes in one row, as in 6.3.
- Gold pass: 7 days from purchase; the season is also 7 days.
- Daily promo: a fixed rotation of discounted bundles.
- Ad gifts: 1 a day after the free one.
- Free gems sit above the daily gift.
- Fuel refills are sold in the store (10 gems to fill, or an ad for 1) and in the "Not enough fuel" pop-up.
- No Ads purchase: not built.

## Chapter 3: Season Pass

Checked section by section against the PRD text as written (PRD app, "PRD: Season Pass", Draft v1).
Preview: `Docs/v2-season-pass-preview.png` (drawn from the real code outside Unity).

### 5. Daily missions
| ID | Requirement | Status |
|---|---|---|
| 5.1 | 7 mission types; "single loop" = one trail-and-close | Done (sheet Missions) |
| DM-1, DM-2 | Fixed number a day, balanced mix | Done: 3 a day from 3 different categories (`missionsPerDay`) |
| DM-3 | Description, progress bar, reward | Done |
| DM-4 | Progress in real time, in rounds and in the lobby | Fixed: the open screen did not refresh when progress changed |
| DM-5 | Claim adds the currency and updates the bar | Fixed: the bar now runs up through the levels; messages no longer cover it |
| DM-6 | Fixed daily reset; completed ones auto-claimed or lost | Done: 00:00 UTC, auto-claimed (`unclaimedAtReset`), also after several days closed |
| DM-7, DM-8 | Targets grow with the level; all from config | Done |
| 5.3 | Corn, levels, combat and land events exist | Done |

### 6. Progression bar and rewards
| ID | Requirement | Status |
|---|---|---|
| 6.1 | Track with the current level highlighted, free row on top, gold below, progress line | Fixed: the **next** level was highlighted, and there was no progress on the track |
| PB-1 | Always see level, progress and the next few rewards | Fixed: rewards were only in the Rewards tab, and the bar had no numbers |
| PB-2, PB-7 | One free and one gold reward per level, from config | Done (sheet Season levels) |
| PB-3 | Gold visible but locked, clear upgrade button | Fixed: opens a Gold Pass pop-up on this screen (it used to leave for the Store); tapping a locked reward opens it too |
| PB-4 | Buying unlocks gold for the current season, also for levels already passed | Done. Fixed: the pass always covers the whole season it was bought in, even if `goldPassDays` is short |
| PB-5 | Claimed state is saved | Done |
| PB-6 | Reaching a level grants the free reward immediately | Fixed: it had to be claimed by hand (`autoClaimFree`). Gold rewards are claimed by tap or "Claim all" |
| PB-8 | Season timer | Done |

### 7 and 8. Season currency, end of track
| Item | Status |
|---|---|
| Only from missions, only fills the bar, cannot be spent | Done |
| Themed name | **Seeds** for now (`currencyName`); the final name is open in the PRD |
| Resets at season end with a clear warning | Fixed: a red strip in the last 24 hours (`endWarningHours`), not only a red timer |
| Endless loop left open | Done: "More coming soon" at the end of the track |

### 9. States and edge cases
| Item | Status |
|---|---|
| All missions done | Done: live timer to the next ones |
| Season ended | Fixed: a "New season!" message says the level reached and what was lost; it also works when the game was closed for days |
| Offline | Fixed: last state shown, progress counts, claiming is off with an explanation |
| First open | Done: short intro |
| Tall and narrow phones | Fixed: the screen was wider than the phone |

### 10 and 11. Analytics
All events are sent. Fixed: `mission_shown` only when the player really sees the mission, once; `season_ended` knows if the
player had the gold pass even when the game was opened days later.

### Balance found while checking
The 30 levels needed 6,150 points, but a player who does every mission gets about 140 a day (970 a season), so nobody could pass level 9.
Now 885 in all: every mission every day reaches level 30 on the last day (sheet Season levels, column points).

### 12. Open questions (defaults, all in the Excel)
- Currency name: Seeds. Season: 7 days, 30 levels, 3 missions a day.
- Unclaimed rewards at season end: lost (`unclaimedAtEnd` = `lost` or `give`).
- Stars: a reward, not the unit of the bar.
- Reroll for an ad: built, off (`missions.rerollEnabled`). Gold pass: $5.00, no level skips.
- Endless loop: not designed, on purpose.

## Chapter 4: Core-Mode Produce, Crafting, and Trading

Checked section by section against the PRD text as written (PRD app, "PRD: Core-Mode Produce, Crafting, and Trading", Draft v1).
Preview: `Docs/v2-trading-preview.png` (drawn from the real code outside Unity).

### 6.1 Crops on territory
| ID | Requirement | Status |
|---|---|---|
| CP-1, CP-2 | Each territory grows a crop, set in config | Done (`crops.playerCrop`, `crops.botCrops`) |
| CP-3 | Readable pattern on the land besides the colour | Done: pictures of the land's crop, as in version 1 (Amit, 2026-12-26) |
| CP-4 | Every crop has its own id, name, icon, colour, silhouette | Fixed: pumpkin shared the shape of another crop, and crops were shown as plain shapes. Now each has a drawn picture, and `icon` in sheet Crops can point to your own PNG |

### 6.2 Capturing produce
| ID | Requirement | Status |
|---|---|---|
| CB-1, CB-4 | A loop adds the player's crop, by area x rate | Done (sheet Crops) |
| CB-2, CB-5 | A rival's land, or a kill, brings the rival's crop | Done |
| CB-3 | First time in a level: a new pill with a highlight | Done |
| CB-6 | Losing land follows a config rule | Done (`loseProduceWithLand`). Fixed: being knocked out no longer counts twice, only the EL-4 rule applies |

### 6.3 Balances in the round
| ID | Requirement | Status |
|---|---|---|
| HB-1, HB-2 | A pill per crop, live, with a bump | Done |
| HB-3 | Compact | Fixed: smaller pills |
| HB-4 | Largest or most recent first, clear overflow | Fixed: `hudProduceOrder` = `largest` or `recent`; 4 pills, then "+2" |
| HB-5 | Balances stay after an ad revive | Done, and the pop-up says so |

### 6.4 End of level
| ID | Requirement | Status |
|---|---|---|
| EL-1, EL-4 | Everything moves to Trading; dying follows a config rule | Done (100% kept, `produceKeptOnDeathPercent`). Fixed: falling behind in the Race event counts as dying too |
| EL-2 | Per crop, flying to the Trading button | Fixed: every crop is listed, and there is a real Trading button that opens the page |
| EL-3 | Dot on the lobby button | Done |
| EL-5 | Closing the app never loses or doubles produce | Fixed: closing the app in the middle of a game lost it. Now it is saved every 5 seconds and arrives at the next start, once |

### 6.5 Trading page
| ID | Requirement | Status |
|---|---|---|
| TR-1, TR-4 | Opened from the lobby; Sell, Orders, Exchange | Done |
| TR-2 | Inventory per crop | Fixed: a market shelf shows every crop on every tab |
| TR-3 | Roadside market look | Fixed: awning, wood posts, shelf, like the Store |
| TR-5 | Sell at config prices, total before confirming | Fixed: choose the amount (- / + / MAX), the button says the total |
| TR-6, TR-7 | Order board with slots, cooldown, reward formula from config | Fixed: orders had fixed amounts. Now they grow with the player's level (`orderGrowthPer10Levels`, `orderMaxPercent`, `orderRewardPercent`) |
| TR-8 | Skip an order | Done (`allowSkip`) |
| TR-9, TR-10 | Exchange at config rates | Done, plus a daily limit for swaps into fuel and gems (sheet Exchange, `dailyLimit`) |
| TR-11 | Selling corn counts for the mission | Done |

Also fixed: the page redrew itself every second, which could swallow a tap and jump the scroll. A new player who only had corn could see
an almost empty board, so two corn orders were added (12 corn for 35 coins, 40 corn for 2 gems).

### 6.6 Inventory, 7. Crafting
| ID | Requirement | Status |
|---|---|---|
| IV-1, IV-3 | One inventory for all, an event on every change | Done |
| IV-2 | Optional limit per crop, off by default | Done (`inventoryCapPerCrop`). Fixed: with a limit on, the store and swaps no longer take payment for goods that do not fit |
| 7 | Placeholder that leaves room for recipes | Done: "Crafting" tab, and an empty sheet **Recipes** that shows recipes on the tab. Making items is not built, because the PRD leaves it open |

### 10. States and analytics
Offline works from the save. Quitting follows the EL-4 rule. All events are sent; `produce_gained` now says own loop, captured
territory or kill, and `trade_completed` has the crop, amount and reward.
Seen on the same screens and fixed: "No thanks" overlapped REVIVE, and the land % ran out of its box.

### 11. Open questions (defaults, all in the Excel)
- Amount: captured area x rate per crop, up to 400 a level (`produceCapPerLevel`).
- The player grows corn; bots grow the other crops. A crop appears in orders only after the player has had it (`ordersOnlyKnownCrops`).
- Sell prices are fixed per crop, 100 a day per crop (`dailySellCapPerCrop`).
- 4 orders, a new one after 20 minutes. Orders and swaps do not count as "selling" for the mission (`ordersCountAsSell`).
- Live events: set per event in sheet Live events. Produce goes to Trading, not to the lobby land.

## Chapter 5: Live Ops Events

Checked section by section against the PRD text as written (PRD app, "PRD: Live Ops Events", Draft v1).
Preview: `Docs/v2-events-preview.png` (drawn from the real code outside Unity).

### 5. Calendar and lobby widgets
| ID | Requirement | Status |
|---|---|---|
| LC-1 | Type, start, end, repeat rule, rewards in a schedule | Fixed: `startDate` and `endDate` added, for one-time events; days, hour and length were there |
| LC-2, LC-3 | Several events at once, left rail from the top | Done |
| LC-4 | Icon, name, countdown, dot when new or claimable | Fixed: the dot stayed until a game was played; now it goes when the event is opened |
| LC-5 | Info screen: rules, rewards, entry cost, Play | Fixed: texts covered each other, and the leaderboard was under the button. Since 2026-12-26 (Amit): one short line with the goal instead of the long rules, and the entry cost is only on the Play button |
| LC-6 | Priority decides who gets a slot | Fixed: events with the same priority could swap places. Results to collect come first |
| LC-7 | Unclaimed rewards: auto-claim or grace period | Fixed: "grace" had no end. The tournament now waits 24 hours for the player (`graceHours`), then the prize is given automatically |
| LC-8 | Server time, mockable clock | Done |

### 6. Common framework
| ID | Requirement | Status |
|---|---|---|
| CF-1, CF-3 | One interface, one kill logic | Done |
| CF-2 | All parameters in config | Fixed: some were in the code. New: player speed, how bots see, react and hunt, the smallest frame, obstacle types |
| CF-4 | Event element in the HUD | Done, and moved so it no longer covers the top 3 |
| CF-5 | Revive per event by a flag | Fixed: a revive in the Race and the Maze landed in a random place. Now it goes back to the same place, with 3 safe seconds (`reviveProtectSeconds`) |
| CF-6 | Entry and rewards per event | Done |
| CF-7 | Same analytics for all | Fixed: widget shown / clicked and rewards were not sent |

### 7. The five events
| ID | Requirement | Status |
|---|---|---|
| SV-1..7 | Survivor | Done. New: the zone that closes next is marked on the ground. Fixed: most bots died in the first 5 seconds; they now wait 8 seconds before hunting, move in before the frame and avoid their own trail. In simulations the last one is found in 45 seconds or less |
| TB-1..6 | Team Battle | Done. The HUD has a panel per team: land and players alive |
| TB-7 | Icon or pattern per team | Fixed: a star or a gem on every player and on the team panel, besides the crop pictures on the land |
| RC-1..4, 7 | Race | Done: win at 300 m, then it goes on for distance |
| RC-5 | Obstacle types, speeds and patterns in config | Fixed: there was one type. Now `slide`, `spin` and `gate`, in the order written in `obstacleTypes` |
| RC-6 | Distance and best | Fixed: the best was forgotten when the event ended. The goal is shown too |
| MZ-1, 2, 4..6 | Maze | Done, 4 layouts in turn. All four were checked by a path search: the exit can be reached in 15 to 35 seconds. Fixed: the player could start facing a wall |
| MZ-3 | Moving parts with patterns in config | Fixed: only turning bars; now sliding walls too, never two in the same place |
| TN-1..5, 7 | Tournament | Done: kills of the whole day. Prizes by rank are shown. Fixed: the ranking changed the moment the tournament ended, and a game that ended after midnight was not counted |
| TN-6 | Rank and time left on the widget | Fixed: the rank was shown only after a game and replaced the name |

### 10. States
| Item | Status |
|---|---|
| Event ends during a game | Done: the game finishes and counts |
| No fuel | Done: the fuel pop-up |
| No events | Done: empty rail |
| Offline | Fixed: Play is off with the reason. The other events work offline once the server time is known (`eventsNeedServerTime`) |
| Phone clock changed | Done: server time |

### 11. Open questions (defaults, all in the Excel)
- Teammates and opponents are bots, also on the leaderboard. No real-time multiplayer.
- Survivor: outside the frame means death (`outsideKills`).
- Revive for an ad, once per game: **yes** in every event (`allowRevive`). Survivor and Team Battle had none until 2026-12-27, when Amit asked for it.
- Entry: 1 fuel. Rewards: 10 coins for playing (Tournament 5); win: Survivor and Team Battle 80 coins, Maze 70 coins, Race 3 gems.
- Events count for missions, and give no produce (`countsForMissions`, `givesProduce`).
- Calendar: Tournament every day, Survivor Mon Wed Fri Sun, Team Battle Tue Thu Sat, Race Sat Sun, Maze Wed Sun.
- On Sunday four events are on and there are three slots, so the last one by priority is not shown.

## Chapter 6: Difficulty and Excitement Metrics

Checked section by section against the PRD text as written (PRD app, "PRD: Difficulty and Excitement Metrics", Draft v1).
Preview: `Docs/v2-metrics-preview.png` (drawn from the real code outside Unity, with test games).

### 6. Difficulty levers
| ID | Requirement | Status |
|---|---|---|
| DF-1, DF-2 | Density per map and per free area, every second, saved as a time series | Fixed: it was computed only every 5 seconds, and only the last game kept its series. Now every second, written every 5, kept for the last 50 games |
| DF-3, DF-5, DF-8 | Bots, map, aggression, speed, reaction and vision per step, from config | Done (sheet Difficulty) |
| DF-4 | Peak free-area density and the share at that moment | Done |
| DF-6 | Every chase is logged | Done |
| DF-7 | Chases, per minute while exposed, share that ended in a kill | Fixed: it was per minute of the whole game; the share of kills was not saved, and a kill by a bot that had stopped chasing counted |
| DF-9, DF-10 | Spawn distance; early death and its cause | Done. Fixed: a second death overwrote the cause |
| DF-11 | Minimum spawn distance, protected period | Fixed: when no spot was found the distance dropped straight to 40%; now step by step. New column `calmSeconds`: bots do not hunt in the first seconds (8 from level 4, 0 = off). Protection is off, except 3 seconds in levels 1-3 |
| DF-12, DF-13 | Timer per step or none; how the game ended | Done. Fixed: declining a second revive was saved as a plain death |
| DF-14 | Time left on the HUD, clear last seconds | Done: red, jumps and beeps (`timerWarnSeconds`) |
| DF-15 | Land lost, time and cause of death | Fixed: the time was not in the record |
| DF-16, DF-18 | Revive offered, taken, declined, outcome, rates | Fixed: the log wrote 0:00 as the time; the rates are now in the dashboard |
| DF-17 | Revive rules from config | Done (`revivesPerGame`; no limit in main levels since 2026-12-25) |

### 7. Excitement metrics
| ID | Requirement | Status |
|---|---|---|
| EX-1 to EX-5 | Close calls, gain per loop, largest gain | Done |
| EX-6 | A gain above the threshold gets the strong feedback | Fixed: `bigCaptureThreshold` was not used anywhere |
| EX-7 | Leader every second, lead changes | Fixed: the player was leader at the start although all are equal, and the first crown counted as a change. In Team Battle the crown now belongs to the team |
| EX-8 | Time in the lead, won from behind, lowest share before the final lead | Fixed: the starting land counted as "behind", so almost every win was a comeback. Now a rival must have led by `comebackGap` (2%) |
| EX-9, EX-10 | Events per minute, longest gap | Fixed: lead changes were counted as events (the PRD does not count them), and a loop that is both a capture and a close call counted once |
| EX-11 | The dashboard marks games with long quiet gaps | Fixed: it only looked at the average. Now each game is marked (`quietGapSeconds`) |
| EX-12 to EX-14 | First try, first-try 100% rate, bonus level | Done |
| EX-15 | 100% over several tries | Added |
| FB-1, FB-3 | Three tiers by size; kills and lead changes at least medium | Fixed: a kill was always medium, also when it brought a lot of land |
| FB-2 | Animation, sound, haptics per tier | Fixed: the **fill effect** was missing. New land lights up and fades to your colour (column `fill`) |
| FB-4, FB-5 | A/B variants; sound and vibration off in Settings | Done |
| FB-6 | Compare retention, replay rate, games per session | Added: install, session, day and "play again" in every record, and an A/B tab |

### 8 to 11. Data, tuning, tools, edge cases
| Item | Status |
|---|---|
| 8.1 One record per game | Done, plus the new fields. A new CSV is started when the columns change |
| 8.2 Event log | Fixed: kept per game (`keepGameLogs` = 50), not only for the last one |
| TU-1 to TU-5 | Done. Every record also has the difficulty **numbers** it used, so games from before and after a change in the Excel are not mixed |
| 10 Debug overlay | Done. Off since 2026-12-26: turn it on in the debug panel, or `metrics.debugOverlay` in the Excel |
| 10 Log viewer | Added: pick a game, read its log with times |
| 10 Bot simulation on a chosen profile | Fixed: only the current level could be simulated, and the bot in the player's place changed with the step. Now any step or all, with the same stand-in |
| 10 Dashboard | Added: a card per step with charts. Settings > Debug panel > Metrics. "Copy as table" pastes into Excel |
| 11 Quit early | Fixed: closing the app in the middle of a game left no record. Now it is saved as abandoned at the next start, and counts as a try |
| 11 Ties | Added: whoever was first keeps the crown; ties are written in the log |
| 11 Simulations apart | Done |
| 11 Offline: saved now, uploaded later | Added. Off until there is an address in `metrics.uploadUrl` |

Also fixed on the same screens: the "Level" text in the round was hidden under its bar, and the Debug panel's buttons covered its messages.

### What the bot simulation shows (100 games per step; a simple bot plays instead of the player)
| Step | Levels | Out in the first 10 seconds, no calm seconds | With `calmSeconds` = 8 |
|---|---|---|---|
| step1 | 1-3 | 21% | not tested |
| step2 | 4-10 | 59% | 29% |
| step3 | 11-25 | 60% | 22% |
| step4 | 26+ | 90% | 40% |

The bot is weaker than a person, so compare the steps, not the exact numbers. Because of this, `calmSeconds` is now 8 from level 4.
This was our choice, not a PRD requirement: to turn it off, write 0 in column `calmSeconds` of sheet Difficulty. No other difficulty value was changed.

### 12. Open questions (defaults, all in the Excel)
- Target ranges: not set, on purpose; the PRD sets them after playtests.
- Close call radius: 4 units. Timer: none in the main levels. Revives: as many as the player wants, one ad each (Amit, 2026-12-25).
- First-try 100% target: open.
- Live events are recorded too, each on its own card.
- Leader: by land only. Aggression: one value.
- Data goes to a spreadsheet first (CSV on the phone).

## Part 2: Unity prompts

Asked for on 2026-12-25. Most of what the prompts ask for already existed from Part 1, so only the gaps were closed.
Screen sizes, events and analytics names: [Docs/V2_UNITY_SCREENS.md](Docs/V2_UNITY_SCREENS.md). Preview: `Docs/v2-part2-preview.png`.

### Architecture Overview
| Item | Status |
|---|---|
| 1 Scenes, 2 Services | Done in Part 1. Added `NavigationService` (`Svc.Nav`): one place opens and closes every screen, never the same one twice |
| 2 "Nothing is hardcoded" | Fixed: four numbers were still in the code. Now in the Excel: `landStartZoom`, `reviveOfferSeconds`, `interstitialSeconds`, `bootMaxWaitSeconds`, with the same values as before |
| 3 Main flow, economy | Done in Part 1 |
| 4 Ads through one service | Done in Part 1 |
| 5 No game logic in UI | Fixed: refilling fuel, starting a round and "new tier" were decided in the screens. Moved to the services |
| 5 Debug panel per feature | Added what was missing: jump to a season level, next purchase succeeds, new orders. "Reset save" works at once, without a restart |
| 7 Open points stay configurable | Done, all in the Excel |

### Lobby
| Item | Status |
|---|---|
| Layout, land, rails, bottom bar | Done in Part 1 |
| Reference 1080x1920, safe area | Fixed: on tall phones the coins icon was cut off at the left. The bars now shrink to fit |
| `OnPlayPressed`, `OnWidgetClicked` | Added |
| `CurrencyView`, `WidgetSlotView`, `NavButtonView`, `ToastView` | Added as reusable views (`ToastView` is our `Toast`) |
| `MockWidgetFeed`: random 0-3 items | Fixed: the number changed on every refresh |
| Placeholder screens for the other buttons | Real screens from Part 1 were kept |

### Season Pass
| Item | Status |
|---|---|
| Missions, bar, gold track, countdown, intro, dot | Done in Part 1 |
| Season end: Lost or GracePeriodDays | Added the grace option: `season.unclaimedAtEnd` = `grace`, for `season.gracePeriodDays` (2) days. A green strip collects the rewards of last season. Default is still `lost`, as the prompt asks |
| Debug: force daily reset | Fixed: it skipped the automatic claim and gave the same missions again |
| Claim by hand | Built, and off: see "Differences" |
| `MissionView`, `RewardView`, `LevelNodeView`, `CountdownView` | Added |
| Endless loop | Left open, as the prompt asks |

### Store, with the update (free gems and daily gift)
| Item | Status |
|---|---|
| Pop-up, order of the rows, crates, skeleton prices, offline | Done in Part 1 |
| `OnPurchaseStarted / Succeeded / Failed` | Fixed: only real-money purchases raised them. Now gem and coin prices do too |
| Free gems 1, 2, 3, then 24 hours | Done in Part 1 |
| Gift: 1 free, then 1 for an ad, own tables, no "double" ad | Done in Part 1 |
| `StoreContainerView`, `BannerView`, `GiftView`, `PriceView` | Added |

### Differences between the prompts and the game (kept on purpose)
| The prompt says | The game | Why |
|---|---|---|
| Season: claim free rewards by hand | Given at once | Part 1 (PB-6) says so. `season.autoClaimFree` = No switches to claiming by hand |
| Lobby: Store is a full screen with a back button | Pop-up with X | The Store prompt, the architecture and Part 1 say pop-up |
| Currency name "Season Points" | Seeds | The prompt calls it a placeholder. `season.currencyName` |
| TextMeshPro | Unity's built-in Text | TMP needs an import step in the editor |
| UI prefabs, separate config assets | UI built by code, one config with sections | Same result, nothing to connect by hand |
| Store rows | One more row, Fuel | The lobby chapter (TB-4) sends the fuel "+" there |

### How it was checked
Every screen and rule ran outside Unity with a small stand-in for the engine, on 1080x1920 and 1080x2400: all checks pass.
**Not run in the real Unity editor yet.**

---

## Round rules from the game schema (Amit, 2026-12-25)

| Rule | In the game |
|---|---|
| The whole map in one game opens the bonus level, whichever try it is; a revive continues the same game | Already so (`bonusOnlyOnFirstTry` = No) |
| Land adds up over tries (10 + 10 + 10 = 30), also when the map starts again | Already so (the best % of each game is added) |
| From 97% in one game (not added up) the round ends as a full win | `balance.winSharePercent` 100 -> 97; also ends the bonus level and a tournament game |
| As many revives as the player wants, one ad each | `revivesPerGame` 1 -> 999 in sheets Main and Difficulty. Events: unchanged that day (1 in Race, Maze, Tournament; none in Survivor, Team Battle, which got 1 on 2026-12-27) |
| A revive goes on from exactly the same point, with all the land (40% stays 40%), in the same try | Fixed: it gave a small new land. Now the map goes back to the moment before the death, with 3 safe seconds (`balance.reviveProtectSeconds`). Also in the Tournament; Race and Maze have no land |
| Touching the map edge does not kill | Already so in main levels (`balance.bordersKill` = No). Race and Maze edges still kill (RC-4, MZ-2) |
| Bug: Trading on the results screen, or closing the app, lost the bonus level and its coins | Fixed: the bonus level waits in the save; PLAY opens it, with no fuel |

---

## Prizes and the bonus level revive (Amit, 2026-12-27)
Not in the PRD: Amit asked for them after chapter 6.

| Amit asked for | Status |
|---|---|
| Bring back nitro | Done, version 1's rules and values, with its 15 s ad (`RoundPrizes`, sheet Prizes) |
| Bring back the ghost that protects you | Done, 8 s |
| A sword that gives 2 coins | Done, 2 coins for grabbing it, as in version 1. They stay yours also when you lose the game |
| Revive in the bonus level with a 45 s ad | Done. Before this the bonus level had no revive |
| 45 s ad for free gems, and for a revive in Maze and every other mode that is not a regular level | Done: the bonus level and every event |
| A revive in Survivor and Team Battle too | Done: once per game, 45 s ad. Out by the closing frame: back inside it on own land, and the frame waits 3 seconds. "No thanks" in Team Battle: the player watches, as before |
| Bring back the small map that shows the whole map | Done in every mode with land (`RoundMinimap`). Not in Race and Maze |

Prizes appear in the main levels only: not in the bonus level (as in version 1), not in live events, not in bot simulations.

## Part 3: framework, style guide and paper.io 2 teardown

Asked for on 2026-12-25. Three PRD sections: a way of working (framework), the look of the game (style guide), and
notes about another game (teardown). Only the style guide changes the game itself. Preview: `Docs/v2-part3-preview.png`.

### UI Theme and Style Guide
| Section | Status |
|---|---|
| 1 Principle: a warm farm, original art | Done in Part 1 |
| 2 Colour tokens, "no hardcoded colors in screens" | Fixed: many screens had their own colour codes. All of them now come from the theme, with 16 new values in the Excel (sheet Main, `theme`) |
| 2.2 Button colours | Fixed: tabs and "+" were green. Now blue, because they only open something |
| 2.3 Each currency keeps one colour | Fixed: on buttons the coin, gem and fuel icons were white |
| 3 Shapes: shadow, light top edge, ribbon titles | Added to pills, toasts and team boards. Ribbons have folded ends |
| 4 Text at least 28 px, numbers in the display font | Fixed: some text went down to 16 px |
| 5 Counters, pop-ups, progress bars, crates | Done in Part 1 |
| 5 Notification dot with a number | Added on Season: how many rewards are waiting |
| 5 Lobby widgets as wooden signs | Fixed: they were plain coloured squares |
| 5 Locked items: grey with a padlock | Fixed for gold rewards in the season |
| 6 Tap area at least 132 px, gaps at least 16 px | Fixed: small buttons have a bigger invisible area around them |
| 6 One green button per screen | Fixed, see "Differences" for lists |
| 7 Motion, sound, never block the player | Done in Part 1. Fixed: opening a reward can now be skipped with a tap |
| 8 One icon set | Added close, pause, plus and minus (they were letters). The flag was redrawn |
| 9 Round: thick rounded trail in a lighter tint | Fixed: the trail was a thin line of squares |
| 9 Round: HUD like the lobby | Fixed: kills and the top three were loose text. Now they sit on pills |
| 10 Event colour on the widget and in the round | Widget: Part 1. Added in the round: frames, event line, results ribbon |
| 11 Not by colour alone, sound and vibration switches | Done in Part 1 |
| 12 One theme for everything | Done: a section of `V2Config`, filled from the Excel |

### Game Development Framework
The working tables are in one place: https://claude.ai/artifact/C9REHwRkXzVg37HNjwvFF2

| The PRD asks for | Status |
|---|---|
| Ideas with a score, Features, Tasks, Experiments, Creatives, KPI targets, Decision log | Built, one tab each |
| Every feature links to a metric | Done for 18 features. The metric is a suggestion |
| Every stage has a gate, set before building | Suggested numbers with a published source. **Not confirmed yet** |
| Competitor table | 5 games. Items that were not checked are marked "To check" |
| Budget for the first creative test, date for the prototype | Open, in the first tab |

**Out of order:** the framework tests ads (stage 2) before the game is built (stages 3 and 4). The game was built first.
So the next useful step is the small ad test, with real footage of the game.

### paper.io 2 Teardown
Background, not a list of requirements. What it says, next to our game:

| Teardown | Our game |
|---|---|
| Land adds up over tries, bonus level after 100% in one try | The same |
| Revive for an ad, once per game | No limit, one ad each (Amit, 2026-12-25) |
| Touching the border kills | Does not kill in main levels (Amit, 2026-12-25) |
| Losing gives no coins (assumed) | The same: `balance.coinsOnLoss` = 0 (confirmed by Amit, 2026-12-25) |
| Banner always on, ads in the middle of a game | None, on purpose: the teardown calls this "a gap to design around". Interstitial after a round exists and is off |
| "Start x5 Bigger" for an ad, skins, leagues | Not built, no PRD chapter asks for them. In the Ideas tab with a score |
| No Ads purchase | Not built. The setting `store.noAdsOffer` is there for later, no screen shows it yet |
| Metrics for difficulty and excitement | Done in chapter 6 |
| Tagging 10 to 15 videos | A tab with the columns is ready (Footage). The videos were not watched |

### Differences between the style guide and the game (kept on purpose)
| The guide says | The game | Why |
|---|---|---|
| One green button per screen | Lists repeat it: Sell, Deliver, prices in the store | It is the same main action for each item |
| TextMeshPro, prefabs, 9-slice files, icon atlases | Built-in Text, UI and icons made by code | Same as Part 2: nothing to import or connect by hand |
| Art source, mascot, music | Open | The guide leaves them open too |

### How it was checked
- Every screen was measured by a script against the guide: text size, tap area, gaps, green buttons, contrast.
- The same checks as in the earlier parts ran on 1080x1920 and 1080x2400: 319 checks on each size, all pass.
- The code compiles against Unity's own library (2020.3), with no errors in version 2.
- **Not run in the real Unity editor yet.**
