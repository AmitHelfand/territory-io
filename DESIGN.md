# Territory.io — Design Schematic (v0.1)

An original territory-capture game for Unity. You steer a block around a grid
arena. Leaving your zone draws a trail; returning to your zone closes the loop
and claims everything the loop encloses. If anyone touches your trail while you
are outside, you are cut and lose everything.

> **Assumptions (v0.1)** — change any of these and the design still holds:
> 1. **2D top-down**, orthographic camera, grid-based logic (1 cell = 1 world unit).
> 2. **4-direction grid movement** (turns happen on cell boundaries). Crisp, readable,
>    and easy to make deterministic for multiplayer later.
> 3. **Single player vs bots**, offline. Rules code is plain C# with no rendering, so it can
>    later run on a server.
> 4. **Platform: PC + mobile.** Keyboard (WASD / arrows) and swipe / mouse drag.
> 5. **Walls kill.** Driving into the arena edge is death.
> 6. **Win at 50% of the map** (configurable), like a "round" goal.
> 7. Unity **2022.3 LTS or Unity 6**, built-in or URP renderer; works with the old Input
>    Manager, the new Input System, or both.

---

## 1. Architecture

```
                         ┌──────────────────────────┐
                         │       GameManager         │  only component you add to the scene:
                         │                           │  builds everything, game loop, rules
                         └─┬──────┬──────┬──────┬───┘
         ┌─────────────────┘      │      │      └─────────────────┐
 ┌───────▼───────┐   ┌────────────▼─┐  ┌─▼──────────────┐  ┌───────▼────────┐
 │   GridMap     │   │ CaptureSolver │  │ Player (xN)    │  │ HudController  │
 │ owner[] trail[]│◄──│ flood fill    │  │ cell, dir,     │  │ score, board,  │
 │ area counts   │   └───────────────┘  │ trail list     │  │ game over      │
 └───────┬───────┘                      └──┬──────────┬──┘  └────────────────┘
         │ CellChanged event               │ brain    │ visuals
 ┌───────▼──────────┐            ┌─────────▼──┐  ┌────▼─────────┐
 │ TerritoryRenderer │            │ IPlayerBrain│  │ head sprite  │
 │ Texture2D 1px/cell│            ├────────────┤  └──────────────┘
 └──────────────────┘            │ HumanInput  │
                                 │ BotBrain    │
                                 └────────────┘
        CameraFollow ── follows the human player
```

| Layer | Files | Unity dependency |
|---|---|---|
| **Model** (pure rules data) | `GridMap`, `CaptureSolver` | none (plain C#) |
| **Simulation** | `GameManager`, `Player`, `BotBrain` | MonoBehaviour for the tick only |
| **Input** | `HumanInput`, `InputUtil` | old or new input system |
| **View** | `TerritoryRenderer`, `CameraFollow`, `HudController`, `SpriteFactory`, `Palette` | rendering + uGUI |

Why this split: the model never touches GameObjects, so it is testable in edit-mode
tests and can be moved to a server for multiplayer.

---

## 2. Game loop

```
GameManager.Start
  └─ build grid, renderer, camera, HUD → StartRound()

StartRound
  ├─ clear grid
  ├─ spawn human + N bots on free spots, each with a 7×7 disc of territory
  └─ state = Playing

Every frame (Update)
  for each alive player:
      steps = player.Advance(dt)          // speed × dt, in cells
      repeat steps times: StepPlayer(p)   // discrete rules happen here
  update head visuals (lerp between cells)
  HUD refresh (4× per second)
  if state != Playing and restart pressed → StartRound()

LateUpdate
  TerritoryRenderer uploads dirty pixels once
```

### StepPlayer(p) — the core rule pipeline

```
target = p.Cell + p.Dir
if target outside arena            → Kill(p, "hit the wall")
p.Cell = target
t = grid.Trail[target]
if t == p.Id                       → Kill(p, "crossed own trail")
if t != 0                          → Kill(owner of t, killer = p)   // cut!
head-on: another head q on target  → q is in its own zone, so p dies
                                     (a head outside its zone sits on its own
                                      trail, so it was already cut above)
if grid.Owner[target] == p.Id
     if p.Trail not empty          → Capture(p)
else
     grid.Trail[target] = p.Id; p.Trail.Add(target)
p.Dir = brain.ChooseDirection()    // no 180° reversal
```

---

## 3. Core systems

### 3.1 Grid / territory (`GridMap`)
- Two flat `int[]` arrays of size W×H (default 160×160):
  - `owner[i]` — player id owning the cell (0 = neutral)
  - `trail[i]` — player id whose trail is on the cell (0 = none)
- `area[id]` keeps a running cell count per player, so score is O(1).
- Every write raises `CellChanged(x, y)`; the renderer listens.
- Trail and owner are independent: you can draw a trail over someone else's land.

### 3.2 Player movement (`Player`)
- State: `Cell` (Vector2Int), `Dir`, `progress` (0..1 toward the next cell), `Speed` (cells/s).
- `Advance(dt)` accumulates progress and returns how many cell boundaries were crossed,
  so slow frames never skip rules.
- Visual position = `lerp(Cell, Cell + Dir, progress)`, so motion is smooth while rules stay
  on the grid.
- Direction changes apply only on arrival at a cell. A reverse (180°) is ignored.

### 3.3 Trail
- `Player.Trail` is an ordered `List<Vector2Int>`; the same cells are stamped into `grid.trail`.
- The trail starts at the first cell **outside** your zone.
- On capture or death the trail is wiped from the grid.

### 3.4 Capture fill algorithm (`CaptureSolver`)
When the player re-enters their zone with a trail:

1. Convert every trail cell to owner = p.
2. Take the bounding box of p's land, grown by 1 cell on each side (the ring may be outside
   the arena; it counts as "outside").
3. **Flood fill (BFS) from the ring** through every cell that is *not* owned by p.
   These cells are reachable from outside, so they are not enclosed.
4. Every cell in the box that was **not reached** and is not already p's → becomes p's.
5. Any player whose area drops to 0 is eliminated (credited to p).

Cost: O(box area), only on capture (not per frame). 160×160 worst case = 25.6k cells, well under 1 ms.

```
  before close          flood from ring (.)       result
  . . . . . .           . . . . . .               . . . . . .
  . # # # # .           . # # # # .               . # # # # .
  . # . . T .    →      . # ? ? T .       →       . # # # # .
  . # T T T .           . # T T T .               . # # # # .
  . . . . . .           . . . . . .               . . . . . .
  # = own land, T = trail, ? = not reached → captured
```

### 3.5 Collision / death
| Event | Result |
|---|---|
| Head enters own trail | You die |
| Head enters enemy trail | Enemy dies, you get a kill |
| Head enters arena edge | You die |
| Head enters an enemy head | Enemy outside its zone: enemy is cut. Enemy inside its zone: you die |
| All your land captured | You die |

Death clears your trail and **all your land** returns to neutral. Bots respawn after 3 s;
the human gets the game-over panel.

*Known v0.1 limitation:* two heads swapping cells in the same frame pass through each other.

### 3.6 Bots (`BotBrain`)
A small state machine that runs on every cell arrival:

```
        ┌──────────┐  plan done & inside   ┌────────────┐
        │  Roam     │◄──────────────────────│   Return    │
        │ (in zone) │──── leaves zone ─────►│ Expedition  │
        └──────────┘                        └─────┬──────┘
             ▲                                     │ legs done / danger / trail too long
             │          back in zone               ▼
             └──────────────────────────────── ReturnHome (BFS to nearest own cell)
```
- **Expedition:** a planned rectangle: go out L1 cells, turn, go L2 cells, then return.
  L1/L2 scale with the bot's `greed` (randomised per bot).
- **ReturnHome:** BFS from the head to the nearest own cell, never through own trail,
  never reversing. Takes the first step of the path.
- **Danger:** if an enemy head is within `fear` cells of the bot's head or trail → ReturnHome now.
- **Hunt:** if an enemy trail cell is within 6 BFS steps → go for it.
- **Safety filter:** whatever is chosen, the final direction must not hit a wall or own trail;
  otherwise it tries straight / left / right.

### 3.7 Scoring
- Score = owned cells ÷ total cells, shown as %.
- Kills counted per player.
- Leaderboard: top 5 by area, the human is always shown.
- Win: reach `winPercent` (default 50%).

### 3.8 UI (`HudController`, built in code — no prefabs needed)
- Top-left: your area % and kills.
- Top-right: leaderboard with colour chips.
- Centre: game-over / victory panel with the cause ("Cut by Vortex"), final %, and
  "Press Space or tap to play again".

---

## 4. Visual identity (original)
- Dark ink-blue arena with a subtle two-tone checker, bright "neon" player colours.
- Land is drawn at full colour, trails at a lighter tint over whatever is underneath.
- Heads are squares with a dark outline. Bots have their own name list (Vortex, Pixel,
  Comet, …).

## 5. Data / config (GameManager inspector)
| Field | Default |
|---|---|
| gridWidth / gridHeight | 160 / 160 |
| botCount | 9 |
| startRadius | 3 |
| humanSpeed / botSpeed | 8 / 7 cells/s |
| respawnDelay | 3 s |
| winPercent | 50 |
| cameraSize | 14 |

## 6. Roadmap after v0.1
1. Main menu with name + colour picker, skins.
2. Free-angle movement option (sub-cell trail rasterising).
3. Online multiplayer: run `GridMap` + rules on a server tick (Netcode for GameObjects / Photon Fusion),
   clients send direction only.
4. Power-ups (speed boost, shield), sounds, particles on capture.
5. Edit-mode unit tests for `CaptureSolver` and the collision table.

---

## v0.2 changes (2026-11-23)

**Free movement.** Players no longer move only along X/Y. Each player has a continuous
`Position` and a `Heading` that turns toward the wanted direction at `TurnRate` degrees per second
(`Player.Steer`). Speed ÷ turn rate sets the tightest circle you can drive.
The rules still run on the grid: `GameManager.Move` advances in sub-steps of 0.4 cells, and
every time the head crosses into a new cell, `EnterCell` runs the same pipeline as before
(wall, own trail, enemy trail, head-on, capture). Two extra rules make curves work:
- **Corner fill:** a diagonal cell change also visits the corner cell between, so trails are
  always 4-connected and nobody can slip through a diagonal trail.
- **Neck grace:** the last 4 trail cells behind the head can't kill you, so tight turns don't
  count as crossing your own trail.

**Human input:** keyboard (WASD/arrows, diagonals allowed), floating joystick (touch or mouse drag),
or point-toward-finger. Holding a sideways drag drives a circle.

**Bots** plan circular loops of waypoints (size from *greed*, direction from *ExpansionStyle*),
aim a few cells down BFS paths when returning home or hunting (smooth curves, no stairs),
and look 3 cells ahead to swerve from walls and their own trail.

**GameSettings asset** (`ScriptableObject`) holds every tunable value; GameManager only has a
`Settings` slot. Speeds, turn rates and camera zoom apply live.

**Map shapes:** Rectangle, Circle, Diamond, Hexagon, Donut, Cross, or a custom black/white image.
`GridMap` has a playable mask; wall cells are never claimed and count as "outside" for the
capture fill. Score % is a share of playable cells.

**Skins:** optional sprite for the human and a list for bots, with tint, size, rotation and
angle offset.

---

## v0.3 changes (2026-11-23): smooth resolution

- **Resolution R** (`GameSettings.resolution`, default 4) = grid cells per world unit. The game
  still runs in cell space (1 Unity unit = 1 cell), and every setting given in units (arena size,
  speeds, head size, start size, caution, camera size, trail width) is multiplied by R at start.
  Bot distances (loop radius, max trail, hunt range, look-ahead, path aim) are scaled by R too.
- **Smooth trails:** each player has a `LineRenderer` that follows the real head path; trail
  cells are still stored in the grid for the rules but not painted in the texture.
- **Neck grace** scales with R (`2 + ceil(2.5·R)` cells ≈ 3 units).
- **Head-on** uses a touch radius of 0.5 units instead of "same cell".
- **Performance:** the renderer writes straight into the texture memory (`GetRawTextureData`),
  skips unchanged pixels, and uploads once per frame only when something changed.
  Bots think about twice per unit travelled instead of every cell. Default arena 120×120 units
  at R=4 = 480×480 cells.

---

## v0.4 changes (2026-11-26): start screen and sharper picture

**Start screen** (`View/MainMenu.cs`), built in code in the same scene, shown when
`GameSettings.showStartScreen` is on: START, SETTINGS, HIGH SCORES, QUIT.
- `GameManager` now has a lifecycle: `ShowMenu()` → `StartFromMenu()` → `BuildWorld()`;
  `TearDownWorld()` destroys players, renderer and HUD so the menu can start a fresh game.
- The game runs on a **copy** of the GameSettings asset (`Instantiate`). Start-screen options are
  applied to the copy, so the asset never changes; (live) fields are copied from the asset every frame.
- **Settings** (`Gameplay/PlayerOptions.cs`, PlayerPrefs JSON): name, bots, difficulty
  (Default/Easy/Normal/Hard → aggression, greed, caution, hunt, bot speed factor), map shape,
  graphics preset (Default/Low/Medium/High/Ultra), controls.
- **High scores** (`Gameplay/HighScores.cs`, PlayerPrefs JSON): top 10 by land %, then kills;
  games, wins, win rate, total kills. A round is recorded when the human dies or wins.
- **Pause:** Esc / Android Back / II button → `Time.timeScale = 0`, panel with Resume, Restart, Menu.
  Game over panel has Play again / Menu buttons; Space/Enter still restarts (tap-anywhere restart
  removed so buttons can be pressed).
- `View/UiKit.cs` builds canvases, texts, buttons, panels, input fields, and an EventSystem with the
  right input module for the active input system.

**Sharper picture**
- **Land Detail** (`landDetail`, default 4): the territory texture has D×D pixels per cell. Each pixel
  takes the key (owner / empty / wall) with the biggest bilinear weight among its 4 nearest cell
  centres (ties → its own cell). This is a 0.5-threshold of the bilinear field, i.e. crisp smooth
  contours instead of a bilinear blur. Changed cells mark their 3×3 neighbourhood dirty; dirty blocks
  are redrawn in `LateUpdate`. D is capped so the texture stays ≤ 2048 px (mobile) / 4096 px (PC).
- `View/DisplaySetup.cs`: MSAA (URP asset `msaaSampleCount`, or QualitySettings for built-in),
  URP `renderScale`, native screen resolution on phones, `Application.targetFrameRate`.
  Original URP values are restored when GameManager is destroyed (stop Play).

## v0.5 changes (2026-11-26): crown power-up (first prize)

- **Pickup** (`Gameplay/Pickup.cs`): a small reusable "prize on the map" object (kind, position, lifetime,
  bob/pulse, blinking at the end, edge-of-screen marker when off screen). `PickupKind` lists the prize types;
  GameManager owns the rules (where it spawns, who can grab it, what it does). Future prizes reuse it.
- **Crown rules** (GameManager "crown power-up" section):
  - One crown every `crownInterval` (30 s) of play; it stays `crownLifetime` (10 s), blinks the last `crownBlinkTime` (3 s).
  - Spawn spot: chance of "just outside an enemy's land" grows from 0 at round start to 100% at
    `crownNearEnemyAfter` (120 s); otherwise a random free spot away from walls.
  - Grab it (head within `crownPickupRadius`) → `crownDuration` (10 s) of crown mode, shown above the head and in the HUD.
  - Any kill during crown mode transfers the victim's whole land to the killer (`GridMap.TransferOwner`) instead of
    clearing it; can trigger victory. Crown mode ends on death or round restart.
  - Human only by default; `botsCanGrabCrown` lets bots grab it too (they don't steer toward it yet).

## v0.7 changes (2026-11-26): live minimap

- `View/Minimap.cs`, created by HudController inside the HUD canvas (top right under the leaderboard by default).
- Land + trails: one RGBA32 texture of at most `minimapDetail` (160) texels on the long side, each texel = the
  owner of the centre cell of its block; trail cells of every player are painted on top so thin trails show.
  Redrawn `minimapUpdatesPerSecond` (5) times a second, skipped while paused. No second camera.
- Player dots (colour + dark outline), your dot bigger with a pulsing white ring, a small crown over a crown
  holder, and the crown on the map (blinks with `Pickup.Visible`): UI images moved every frame.
- All images have `raycastTarget = false`, so the minimap never blocks touches or the floating joystick.
- Settings (section Minimap): `showMinimap`, `minimapSize`, `minimapCorner`, `minimapOpacity`,
  `minimapUpdatesPerSecond` are live; `minimapDetail` applies at Play. Start screen Settings has
  Minimap Default/On/Off (`PlayerOptions.minimap`), which overrides `showMinimap`.

## v0.8 changes (2026-11-29): zoom, levels, lives, coins, sword, nitro, ads

- **Zoom / sharpness:** `cameraSize` 16 → 24; `resolution` 6 → 8; `renderScale` 1.5 on PC, new
  `mobileRenderScale` (1) on phones (`DisplaySetup.Apply`). Graphics presets set both.
- **Enemies:** `botCount` 9 → 6. `PlayerOptions.version` (2) migrates saved start-screen options once.
- **Levels** (`Gameplay/Levels.cs`): 8 outlines simplified from public-domain Natural Earth data (largest
  landmass only, so every part is reachable), scaled to `Size` units on the long side.
  `MapShapes.BuildLevel` fills the outline with a scanline (even-odd) fill plus a 3-unit wall margin.
  Finish a level = own `winPercent` (50%) → +`coinsPerLevel`, next level unlocked (`Progress`).
  Start screen: level chooser (unlocked levels), coins; Settings → Map has "Levels" as first choice.
- **Lives:** `livesPerLevel` (3). The human's land is never cleared or stolen on death; respawn after
  `humanRespawnDelay` in the cell of its land furthest from the border (BFS distance), or on new start land
  if it has none. Last life lost → `GameState.GameOver` = everything frozen, land kept, panel: watch ad /
  buy life / restart level / menu. High score is recorded on restart / menu (or victory).
- **Coins** (`Progress`, PlayerPrefs): kill +3, level +5, sword +2. **+1 LIFE** costs `lifePrice` (10), up to `maxLives`.
- **Sword** (`PickupKind.Sword`): every `swordInterval` (20 s), human only, +2 coins.
- **Nitro** (`PickupKind.Nitro`, rocket): every `nitroInterval` (45 s), human only. Grab → game holds for a
  `nitroAdSeconds` (10 s) ad with a countdown at the bottom → `nitroDuration` (12 s) at `nitroSpeedMultiplier` (2.2×).
  The first enemy whose land, trail or head the human touches: its land is transferred (`TransferOwner`)
  to the human, then it is killed; nitro ends. Disconnected land is fine (two bases).
- **Ads** (`Gameplay/Ads.cs`): `IAdService.ShowRewarded(placement, seconds, skippable, onFinished)`;
  `Ads.Service` defaults to `PlaceholderAdService` (full-screen fake ad, unscaled-time countdown, optional
  "No thanks"). GameManager sets `InAd` + `Time.timeScale = 0` while it shows. Out of lives → "Watch ad +1 life"
  (`adLivesPerLevel` = 1 per level). Swap in a real SDK by assigning `Ads.Service`.

### v0.8.1 (2026-11-29): fewer surprises
- Every ad 10 s (`adForLifeSeconds` 5 → 10). Life price 10 → 25 coins.
- Crown every 45 s, always at an enemy (`crownNearEnemyAfter` 0), INSIDE its land 3 units from the border
  (`crownInsideEnemy`), up to 40 units from you. Sword every 45 s, first at crown + `swordAfterCrown` (15 s), so it
  never comes with the crown. Rocket every 60 s. Sword/rocket wait for `minPrizeGap` (10 s) after any prize.

## v0.9 changes (2026-12-01): ghost and explosion prizes, life costs 40
- Life price 25 → 40 coins.
- **Ghost** (`PickupKind.Ghost`, `SpriteFactory.Ghost`): every `ghostInterval` (50 s), human only, `ghostDuration` (8 s).
  `Player.HasGhost`: head blinks, trail line see-through. In `EnterCell`: crossing a ghost's trail does NOT cut it
  (the crosser just lays its own trail there); any head-to-head touch with a ghost is ignored (both pass through).
  The ghost still cuts other trails as usual, and still dies on walls and on its own trail. Bots don't hunt ghost trails.
- **Explosion** (`PickupKind.Explosion`, `SpriteFactory.Explosion`): every `explosionInterval` (35 s), human only.
  `GrowLand`: `explosionGrow` × Res rings (1 unit), each ring = every playable cell touching your land, alternating
  4-neighbour and 8-neighbour steps so a disc stays round. Takes empty and enemy land, skips your own trail;
  an enemy trail in a ring is cut (killed by you). Then the usual after-capture step (`AfterLandGrew`): fill
  enclosed holes, enemies left with no land die, win check.
- Both use `UpdatePrize` / `minPrizeGap` like sword and nitro, and show on the minimap. HUD shows "GHOST 8s".

## v0.10 changes (2026-12-01): Enemy against the clock
- (First version) HUD button **CHALLENGE**. Code in
  `Gameplay/GameManager.Challenge.cs` (GameManager is now `partial`); marker in `View/TargetMarker.cs`.
- Target pick (`PickChallengeTarget`): alive enemies sorted by distance to you; the nearest is skipped (at least one
  enemy between), then the 2nd or 3rd nearest among those within `challengeMaxDistance` (45 units). None in reach =
  the 2nd nearest. Only one enemy alive = that one.
- `challengeTime` (12 s) per target. Killed by you in time: +`challengeCoins` (30, on top of `coinsPerKill`), next
  target, fresh timer. Target killed by someone else / a wall: new target, fresh timer, no coins.
  Timer at 0, you lose a life, or the level ends = challenge over (result line shown 4 s).
- Timer stops while paused or during an ad. Settings in GameSettings section "Enemy against the clock (challenge)".
- v0.10 update: no button. `TryStartChallenge` starts one every `challengeInterval` (90 s, first at 90 s; +3 s if you
  are dead, +5 s if no enemy). Easier: `challengeSeconds` 15 (was `challengeTime` 12), target = 2nd nearest, 3rd
  nearest only 1 in 4 and only within `challengeReach` (35, was `challengeMaxDistance` 45). Fields renamed so old
  GameSettings files get the new defaults. Timeout = gone, no penalty. HUD +1 LIFE button removed (BUY LIFE stays on
  the Out of lives panel); power-up timers moved up. Start screen Settings: Challenge Default/On/Off
  (`PlayerOptions.challenge`).

## v0.12 Farm theme and new rules (2026-12-11)

- **Farm look**: every player is a tractor; its land is a field of its crop, drawn as repeated crop pictures
  (you = corn, enemies = tomato, potato, eggplant, carrot, blueberry, strawberry, wheat, cabbage, plum,
  cauliflower, watermelon). Bright grass, wooden fence, blue water around. All drawn in code
  (View/Crops.cs, View/SpriteFactory.Farm.cs, Resources/TerritoryLand.shader `_Crops`).
- **Kill = all its land**: when you kill an enemy, ALL of its land becomes yours (no crown needed).
- **Progress adds up**: when you die you start again on a small piece of land, but the most land you had in that
  life is added to the level progress (10% + 15% = 25%). The level is finished at `winPercent` (100%).
- **Crown challenge**: a crown appears close to you (`crownMaxDistance` 14). Take the land under it = `crownCoins` (3).
- **75% in one life** (`bonusPercent`): the level is finished, a big "75%" rises up the screen, then the
  **bonus level** (Antarctica): no enemies, `bonusSeconds` (40) on the clock, `bonusCrops` crops lying around,
  each corn you take = `bonusCoinsPerCrop` (2) coins (GameManager.Bonus.cs).
- **Daily challenges**: play 10+ minutes a day, 3 days in a row: 100 kills today = 50 coins, 80% in one life =
  50 coins (Gameplay/DailyChallenges.cs, lobby button under the daily reward).
- **Levels**: same difficulty everywhere (the original defaults: enemy speed 8, aggression 0.2-0.7, greed 0.2-0.9,
  caution 5). Levels 1-3 are tutorials (Colorado 110, Wyoming 120, Utah 130 units, 2-4 enemies, a tip on
  screen); later levels use each map's own size (110-170), as before. Excel Levels columns "Map size", "Tutorial tip".
- The start screen has no Difficulty setting any more (v0.12.1): difficulty comes only from the back office.


## v0.13 Second round of farm changes (2026-12-11)

- Bigger maps: Excel "Map size" x1.3 (143-221 units). 6 enemies in every level (tutorials too).
- Faster: humanSpeed 12, enemy speed 10.5, turning 380 / 300 degrees per second (Excel).
- Walls don't kill: heads slide along the map edge (GameManager.SlideAlongWall), or turn round in a corner.
- Kill an enemy: its land AND its trail become yours, so its land joins yours.
- No crown (enableCrown false, Crown = No in every level).
- Explosion prize: flash, shock wave, sparks and a camera shake (View/ExplosionEffect.cs).
- Ads: nitro ad 15 s; after the 2nd death in a level a 30 s ad (deathAdAfter, deathAdSeconds; only where Ads = Yes).
- Bonus level = team battle in Antarctica: you + 3 corn tractors vs 4 potatoes, 60 s; teammates can't kill each
  other; 5 coins a kill; your team owns 75% = 30 coins and it ends; you die = it ends.
- Daily challenges: the lobby button shows only when they are open; how to open them is not shown.


## v0.14 Ads, crop coins, stars, Challenge Room, Supernova Challenge (2026-12-13)

- **Ads** (only where Excel Ads = Yes; lobby ads from level 4): nitro 15 s; ad for a life 45 s (`adForLifeSeconds`);
  free gift x2 ad 45 s (`giftAdSeconds`, was a fixed 10 s); an ad every 2nd death (`deathAdAfter`), 45 s
  (`deathAdSeconds`), at least 60 s apart (`deathAdMinGap`: if sooner, it waits for the next death; the count goes on
  across levels); a 45 s ad before a Challenge Room / Supernova (`challengeAdSeconds`).
- **Crop coins** (Gameplay/CropWallet.cs, GameManager.Crops.cs): you kill an enemy = its land + 1 coin of its crop for
  every `cropPercentPerCoin` (4%) of the map it owned (tomato with 8% = 2 tomato coins), so big enemies pay more.
  Shown in the HUD under the gold coins (coin picture + count). Pictures: Assets/Resources/CropCoins/<crop>.png.
- **Crops renamed** so every enemy has a coin: Corn, Tomato, Potato, Grapes, Carrot, Olives, Strawberry, Wheat,
  Sunflower, Pumpkin (+ Cauliflower, Watermelon without coins). New field pictures for grapes, olives, sunflower, pumpkin.
- **Crop stars**: `cropCoinsPerStar` (5) coins of one crop in ONE level (or room) = 1 star of that crop. Coins are
  kept. Star pictures: drop <crop>.png in Assets/Resources/CropStars; until then a placeholder star is drawn.
- **Lobby**: under SHOP / HIGH SCORES / QUIT a new row: CHALLENGE ROOM (opens at `challengeRoomUnlockStars` stars)
  and SUPERNOVA CHALLENGE (opens on a day with `supernovaStarsPerDay` (100) stars). Your stars under the coins.
- **Challenge Room** (GameManager.Rooms.cs): pay `challengeRoomEntryCoins` (10) coins of one crop and play that crop.
  You + 2 enemies, each its own crop/team, Colorado, `challengeRoomSeconds` (90). Crops (coin pictures, prize size)
  come and go (`roomCropInterval` 2 s, `roomCropLifetime` 10 s, max `roomMaxCrops` 12). Take one of YOUR kind by
  touching it or by taking the land under it. Each = `roomCoinsPerCrop` (1) coin of it. Most crops = 30 coins.
  No lives: you come back after dying. Bots go for their crops (BotBrain).
- **Supernova Challenge**: you (corn) + 5 others, everyone for himself, Australia, 90 s. Nobody has land: only a
  trail of the last `supernovaTrailSeconds` (4 s). Touch someone's trail = he dies (they can do it to you); your own
  trail is harmless; you come back after dying. Most crops of your kind = `supernovaWinCoins` (100). Bots: SupernovaBrain.

