# Territory.io version 2 (from the PRD)

Version 2 is a **second, separate game** built from "Game PRDs and Unity Prompts". Version 1 is not changed:
its scene (`Assets/Scenes/SampleScene.unity`), its code (`Assets/Scripts/TerritoryIO`) and its back office
(`BackOffice/Territory_BackOffice.xlsx`) work exactly as before. You can open either one any time.

| | Version 1 | Version 2 |
|---|---|---|
| Code | `Assets/Scripts/TerritoryIO` | `Assets/_Project` |
| Scenes | `Assets/Scenes/SampleScene` | `Assets/_Project/Scenes/V2_Boot`, `V2_Lobby`, `V2_Round` |
| Back office | `BackOffice/Territory_BackOffice.xlsx` → `settings.json` | `BackOffice/Territory_V2_BackOffice.xlsx` → `settings_v2.json` |
| Save file | PlayerPrefs | `territory_v2_save.json` (separate, so they never mix) |

Version 2 reuses only the parts of version 1 that are not game rules: the grid and capture maths
(`Core/GridMap`, `Core/CaptureSolver`), the input helpers, the ad service (placeholder or LevelPlay) and vibration.

## Play version 2 in Unity (first time)

1. **GitHub Desktop**: Current branch **main** → **Fetch origin** → **Pull origin** (after the pull request is merged).
2. Open the project in **Unity Hub** as always. Wait until the bar at the bottom right is gone.
   The first time, Unity creates the 3 version 2 scenes by itself (Console: "Territory.io V2: scenes ready").
3. Top menu **Territory.io → Version 2 → Open version 2 (then press Play)**.
4. Press **Play** (▶). In the **Game** tab pick a portrait size (for example 1080x1920) so it looks like a phone.
5. Back to version 1: **Territory.io → Version 2 → Open version 1**, or in the game Settings → **Play version 1**.

If the menu is missing: look at the Console for red errors and send me a screenshot.
If the scenes are missing: **Territory.io → Version 2 → Set up scenes**.
If Play shows only an empty blue screen: stop Play, choose **Open version 2** again (it repairs the scenes), then press Play.

## Which version the phone build starts with

Version 1 stays first (nothing changes for phone builds) until you choose:
**Territory.io → Version 2 → Phone build starts with version 2** (or **…with version 1** to go back).
Then build as always (File → Build Profiles → Android → Build).

## What is inside (PRD sections)

- **Lobby**: top bar (coins, gems, fuel with timer, settings), a
  farm in the spirit of Hay Day seen from above at an angle: a farmyard with a barn, farmhouse and silo in the
  middle, ploughed fields with crops around it, wild forest under fog beyond, opening field by field as you pass
  levels (scroll, pinch or mouse wheel to zoom, tap a ripe field to harvest), left and right rails with live events and
  offers, bottom bar Market / Season / **PLAY** / Trading / Tiers with red dots when something is waiting.
- **Round**: capture land with your crop (corn). Kills, loops, trails, revive with a rewarded ad, results with
  produce flying into your crate. A level is passed when your best % adds up to 100% over tries; 97% of the map in a
  single game (any try, revives included) ends the round as a full win and opens the **bonus level** (timed round,
  coins by land %). A bonus level that was not finished waits in the lobby: PLAY opens it, with no fuel.
- **Prizes on the map** (main levels, as in version 1; Amit, 2026-12-27): a **sword** gives 2 coins at once; a **ghost**
  protects you for 8 seconds (nobody can cut your trail, heads pass through you; crossing your own trail still knocks you
  out); a **nitro** rocket plays a 15 second ad, then you drive 2.2 times faster for 12 seconds and the first enemy you
  touch loses all its land to you. An arrow at the edge of the screen points to a prize that is out of view. Only you
  can take prizes. Without internet the rocket does not appear, because it needs an ad.
- **Bomb** (Amit, 2026-12-28, as in paper.io): a smiling pink bomb. Drive over it and the tractor dances on it while three
  growing waves turn all the land around into yours, also the enemies' land; an enemy whose open trail is in the circle is
  knocked out. You can't be hurt until a second after the last wave. It ends with confetti and a big BOOM!
- **Small map** (as in version 1; Amit, 2026-12-27): under the top 3, live: everyone's land and trails, a dot for each
  player (yours has a white ring), the leader's crown and the prizes. In every mode with land, so not in Race and Maze.
- **Feedback tiers** (small / medium / large capture): new land lights up, screen pulse, particles, sound, vibration; A/B strength.
- **Difficulty steps** by level range with A/B groups, and **metrics** of every game (close calls, largest gain, lead
  changes, early deaths, quiet gaps...). Settings → Debug panel → **Metrics** shows them: a dashboard per step, the event
  log of each game, an A/B comparison, and a **bot simulation** that plays many games on a chosen step. The files are in
  the app's `metrics` folder (`games.csv` opens in Excel).
- **Season Pass**: 30 levels, free and Gold track, filled by Seeds (the season currency) that come only from daily missions. Free rewards arrive at once, gold rewards are tapped. Gold Pass (mock purchase) can be bought right on the screen.
- **Daily missions**: 3 per day from 7 types, scaled by level, reset at 00:00 UTC.
- **Market (store)**: a market stall that pops up over the dimmed lobby (X or a tap outside closes it): daily promo, Gold Pass, gem packs, coin offers, harvest offers, free gems for ads (1, 2, 3,
  then 24 hours), daily free gift + 1 ad gift. Purchases are **mock** (no real money) until a store is connected.
- **Trading**: a roadside market stall with a shelf of all your produce. Sell (choose how many, daily limit per crop), orders
  from farm characters that grow with your level, and exchange for fuel/gems/crops (daily limit). Crafting is a "coming soon"
  tab, as in the PRD; rows in sheet **Recipes** appear there.
- **Live ops events**: Survivor (closing frame, the next zone is marked), Team Battle (5 v 5, an icon per team), Race
  (scrolling, three kinds of obstacles, win at 300 m), Maze (4 layouts, moving parts), and a daily Tournament with a
  leaderboard and prizes by rank. A weekly calendar in the Excel decides which day each one is on; start and end dates
  make a one-time event.
- **Tiers**: placeholder ladder by stars (the PRD leaves its content open).
- **Debug panel** (development builds only): Settings → Debug panel, 4 fingers on a phone, or **F1** in the Editor: add currencies, skip time, force offline,
  finish missions, season points, start any event, run the bot simulation, reset the save.

## Change values: the version 2 back office

Same idea as version 1, separate file: `BackOffice/Territory_V2_BackOffice.xlsx`. Change a value, save, commit and
push to main. GitHub makes `BackOffice/settings_v2.json` (tab **Actions**, 1-2 minutes) and players get it the next
time the game opens. The sheet **Read me** explains the rules. Sheet **Main** has the single values (fuel, coins,
bonus level, ads, speeds, season, missions, store, trading, colours); the other sheets are tables (crops,
difficulty steps, level sizes, season levels, missions, offers, gifts, orders, exchange, recipes, live events, tournament prizes, tiers).

To try values in the Editor only: **Territory.io → Version 2 → Create config asset**, select
`Assets/_Project/Resources/V2Config` and change values in the Inspector. The back office still wins when it is online.

Sizes of every screen, and the list of events: [Docs/V2_UNITY_SCREENS.md](Docs/V2_UNITY_SCREENS.md).

## Offline

Following the PRD, version 2 does **not** block the game when offline (version 1 does): the lobby and rounds work,
a bar says "Offline", and purchases, ads and the tournament are turned off until the connection is back.

## Choices I made where the PRD leaves a question open

All are values in the version 2 Excel, so you can change them without code:

| Question | My default | Excel (sheet Main unless named) |
|---|---|---|
| Fuel | 5 max, 1 back every 20 minutes, 1 per round, refill 10 gems, ad = 1 fuel | `balance.fuelMax`, `fuelRegenMinutes`, `fuelPerRound`, `fuelRefillGems`, `fuelAdAmount` |
| Speed in rounds (Amit, 2026-12-28: faster) | you 13.5 units a second, enemies 11.8 (version 1: 12 and 10.5) | `balance.humanSpeed`, sheet **Difficulty** `speedMultiplier` (0.875 x 13.5) |
| Speed in live events | not changed: you 9 (Maze 7.2), enemies 8.1 | sheet **Live events** `playerSpeedMultiplier`, `botSpeedMultiplier` (times `humanSpeed`) |
| Map and enemies of the main levels (Amit, 2026-12-28: 75 maps, small countries may be as big as large ones) | 75 maps, one per level: 38 countries, 24 cities, 5 US states (`WorldMaps.cs`) and the 8 maps of version 1 (`Levels.cs`), see `Docs/v2-75-maps.png`. The size follows the level, not the real country: 5,900 to 9,100 square units of land with 10 to 16 enemies: one per 570 (70% of the density of his paper.io recordings, which felt too full), one row per level. An enemy that is out comes back after 3 seconds, on a full map in the middle of another enemy's land (never on yours), so about 4 of 5 are in the game at any time; after level 75 the maps start again from level 1, with the land and enemies of level 75 | sheet **Level sizes** `map` (all names in sheet **Maps**), `mapSize` (longest side), `enemies` |
| Land the enemies hold when a round starts (main levels) | together 40% of the map, the strongest about 16% | sheet **Difficulty** `enemyStartLand` |
| Aggression (Amit, 2026-12-28) | one step per 7 levels, a little above paper.io from level 8. Levels 1-7: 30% of the enemies hunt, the others are calm (never hunt, do not cross trails, keep away from you). Levels 8-14: 45%, then 5% more at each step, up to 90% from level 71, and those also get sharper. In the first 10 seconds of every game nobody hunts or cuts on purpose | sheet **Difficulty** `aggressivePercent`, `aggression`, `reactionDelay`, `visionRadius`, `botGreed`; the calm ones: `calmGreed`, `keepAway` |
| Bonus level map, produce of a whole map | the bonus level has the map of the level that was won, with as much land as its round map had. Both still follow the old step size (50 to 80) | sheet **Difficulty** `mapSize` |
| How the farm grows | 1 tile per level passed, 4 open at start | `balance.landUnlockRule`, `tilesPerLevelPassed`, `landStartUnlocked` |
| Stars per level | 1 | `balance.starsPerLevelPassed` |
| Land in one game that ends the round as a full win | 97% | `balance.winSharePercent` |
| Revives in one game (main levels) | no limit, one ad each (`999`) | sheet **Difficulty** `revivesPerGame` |
| After a revive | the game goes on from the same point: all the land, the open trail and the place, with 3 safe seconds | `balance.reviveProtectSeconds` |
| Bonus level | 40 s, 3 bots, coins 30 + 1 per land % | `balance.bonusSeconds`, `bonusBots`, `bonusCoinsMin`, `bonusCoinsPerPercent` |
| Revive in the bonus level (Amit, 2026-12-27) | yes, no limit; the bonus clock waits during the ad | `balance.bonusRevives` |
| Ad for a revive outside the regular levels: the bonus level and every event (Amit, 2026-12-27) | 45 seconds each | `balance.specialReviveAdSeconds` |
| Ad for free gems (Amit, 2026-12-27) | 45 seconds each | `store.freeGemsAdSeconds` |
| Sword | first at 60 s, then every 45 s, stays 12 s, 2 coins | sheet **Prizes** |
| Ghost | first at 50 s, then every 50 s, stays 12 s, protects 8 s | sheet **Prizes** |
| Nitro | first at 60 s, then every 60 s, stays 12 s, 15 s ad, 12 s at 2.2 x speed | sheet **Prizes** |
| Bomb (Amit, 2026-12-28) | first at 15 s, then every 35 s, stays 12 s, no ad; 3 waves in 2.1 s, up to 10 units around | sheet **Prizes** `radius`, `waves`, `effectSeconds` |
| All prizes | from level 1, at least 10 s apart, up to 14 units from you | sheet **Prizes** `fromLevel`, `prizes.minGapSeconds`, `maxDistance` |
| Sound, vibration and shake (Amit, 2026-12-28: more of them) | captures and kills in 3 strengths; also when you leave your land, a beat while a rival is within 5 units of your open trail, when land is taken from you, prizes, bomb waves, death. Captures within 5 s of each other sound higher and higher | sheets **Feedback tiers**, **Feedback events**; `feedback.dangerRadius`, `dangerEverySeconds`, `comboSeconds` |
| Small map | on, 260 of 1080 wide, 85% solid, land redrawn 5 times a second | `balance.showMinimap`, `minimapSize`, `minimapOpacity`, `minimapUpdatesPerSecond` |
| Produce when you die | kept 100%, max 400 per level | `balance.produceKeptOnDeathPercent`, `produceCapPerLevel` |
| Order size | +20% every 10 levels, up to 300%; the pay grows the same | `trading.orderGrowthPer10Levels`, `orderMaxPercent`, `orderRewardPercent` |
| Swaps into fuel or gems | 5 a day each | sheet **Exchange**, `dailyLimit` |
| Produce pills in a round | 4, largest first, then "+N" | `balance.hudMaxProducePills`, `hudProduceOrder` |
| Map edge in the main game | does not kill, you slide along it | `balance.bordersKill` |
| Season | 7 days, 30 levels, first season 2026-12-14; 885 Seeds in all, about 6.5 days of doing every mission | `season.*`, sheet **Season levels** |
| Season currency name | Seeds | `season.currencyName` |
| Free rewards | given the moment the level is reached | `season.autoClaimFree` |
| Rewards not claimed when the season ends | lost, with a warning 24 hours before (`give` = given automatically, `grace` = can be collected for 2 more days) | `season.unclaimedAtEnd`, `endWarningHours`, `gracePeriodDays` |
| Seconds to choose a revive, longest wait on the loading screen, first zoom of the farm | 8, 3, 0.85 | `balance.reviveOfferSeconds`, `bootMaxWaitSeconds`, `landStartZoom` |
| Missions | 3 a day, autoclaim at reset, no reroll | `missions.*`, sheet **Missions** |
| Ads | revive, nitro, free gems, ad gift, fuel; placeholder ad 15 s (45 s for free gems and for a revive outside the regular levels), no interstitial (5 s when it is on), no "x2 for an ad" in events | `balance.adSeconds`, `interstitialAfterGameOver`, `interstitialSeconds`, sheet **Live events** `doubleRewardAd` |
| Tournament players | bots fill a 30 place leaderboard | `liveOps.leaderboardSize`, `leaderboardTopKills` |
| Revive for an ad in events | yes in every event, once per game (Survivor and Team Battle since 2026-12-27). Out by the frame in Survivor: back inside it, on own land, and the frame waits 3 seconds | sheet **Live events**, `allowRevive`, `reviveProtectSeconds` |
| Tournament prize not collected | waits 24 hours, then given automatically | sheet **Live events**, `unclaimedAtEnd`, `graceHours` |
| Events while offline | off until the server time is known; the tournament always needs the internet | `liveOps.eventsNeedServerTime` |
| Obstacles in Race and Maze | slide, spin, gate, in turn | sheet **Live events**, `obstacleTypes` |
| Lobby rails on first launch (PRD: "mostly empty") | 1 widget per rail until the first game | `balance.firstLaunchWidgetsPerRail` |
| Gold Pass price and length | $5.00, 7 days | `season.goldPassPrice`, `goldPassDays` |
| Store prices not loaded | try again every 3 seconds | `store.priceRetrySeconds` |
| Colours and fonts of every screen | the style guide's | `theme.*` |
| Farmyard in the middle of the land | 2 x 2 tiles | `balance.landYardSize` |

### Look (Amit, 2027-01-01)
Sharper and juicier, with stronger colours everywhere. The crops inside the lands are only a faint pattern, because they have no role in the round. My choices: lighter grass so the lands stand out, no brown or grey lands any more, thinner fog in the lobby. Details and values: `Docs/V2_UNITY_SCREENS.md`, part 8. Pictures: `Docs/v2-sharper-look.png`.

## Not real yet (needs accounts or decisions)

- **Purchases** are mock: buying gives the items for free after a short wait. Real purchases need
  Unity IAP and Google Play products with the ids in the Excel.
- **Ads** use the same service as version 1 (LevelPlay on phones when it is set up, otherwise the placeholder).
  The seconds in the Excel are for the placeholder. A real ad's length is set in LevelPlay, per placement: `revive`, `revive_long` (outside the regular levels), `store_free_gems`, `Nitro`.
- **Tournament and season** are on the phone only (no server): the leaderboard is bots.
- **Text** uses Unity's built-in Text with an outline and two free fonts (Lilita One, Nunito), not TextMeshPro,
  so no extra package import is needed.
- Art: icons are drawn by code; the fields and the player's tractor are version 1's (`TerritoryRenderer`, `SpriteFactory.Farm.cs`). To use a picture, put a PNG with the icon's name in
  `Assets/_Project/Resources/Icons/` (for example `coin.png`).
