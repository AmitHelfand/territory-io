# Back office

The back office is the Excel file **`Territory_BackOffice.xlsx`** in this folder. Every player's game
downloads the values when it opens, so when you change a value, every player gets it without a new version
of the game.

`settings.json` is made **automatically** from the Excel file by GitHub (the "Back office" action, about
1 minute after you upload). Don't edit `settings.json` by hand any more: the next Excel upload replaces it.

## Change a value (5 minutes)

1. Open the Excel file from your GitHub Desktop folder: `Documents\GitHub\territory-io\BackOffice\Territory_BackOffice.xlsx`
   (first click **Fetch origin** / **Pull origin** in GitHub Desktop so you have the newest copy).
2. Change what you want and **save** (keep the name and the .xlsx format).
3. In GitHub Desktop: write a summary (for example "Level 10 harder"), click **Commit to main**, then **Push origin**.
   (Or on github.com: open the BackOffice folder, **Add file > Upload files**, drop the Excel file, **Commit changes**.)
4. About 1 minute later GitHub adds a commit "Back office: settings.json from the Excel file" (click
   **Fetch origin** to see it). Players get the new values within about **5 minutes**, from their next game or level.

## The sheets

| Sheet | What is in it |
|---|---|
| Read me | These rules, short |
| Levels | One row per level (75 now): Map, Land to win % (100 = the whole map, added up over your lives), Enemies, Enemy speed, Aggression min/max, Greed min/max, Caution, Enemies hunt you, Ads (No in levels 1-3), Map size (units, grows level by level), Tutorial tip (text shown at the start; levels 1-3) |
| Features per level | One row per level: Crown, Sword, Nitro rocket, Ghost, Explosion, Enemy against the clock (Yes / No) |
| Main settings | Same in every level: lives, coins, your speed, prize timings, ad for a life |
| Vibration | Phone vibration on kill, on death, and the warning when an enemy gets close |

### Rules so nothing breaks

- Don't rename the sheets, the column titles (row 1) or anything in the **Key** column.
- Yes / No and true / false cells: pick from the little list in the cell.
- More levels: add rows at the bottom with the next numbers (on both level sheets). Fewer: delete rows at the bottom.
- **Map** must be one of: Colorado, Wyoming, Utah, California, Texas, Australia, South America, Africa, Europe, North America, Asia.
- A feature is on in a level only when its main switch in Main settings (for example `enableCrown`) is also `true`.
- Made a mistake? The action fails: a red X next to the commit on GitHub, and GitHub emails you. Click the red X,
  then **Details**, to read what is wrong (for example "Levels, level 12, Enemy speed: 'fast' should be a number").
  `settings.json` is not changed, so players keep the last good values. Fix the Excel file and upload again.
- To undo: GitHub keeps every version. Open the file on github.com, click **History**, pick an older version.

## Ads (Unity LevelPlay)

Put the two texts from the LevelPlay dashboard in **Main settings**: `levelPlayAppKey` (your Android app's
App Key) and `rewardedAdUnitId` (the rewarded ad unit). Players get real ads from their **next launch** of
the game after that. Empty = the placeholder ad screen. In the Unity Editor the placeholder is always used.

## Which values can I put in Main settings?

Any field of the **GameSettings** file in Unity, with exactly the same name as in the code
(`Assets/Scripts/TerritoryIO/Gameplay/GameSettings.cs`): add a row with the name in **Key** and the value
in **Value**. The Inspector shows names with spaces ("Life Price"); here you write them like the code: `lifePrice`.

## Good to know

- **The back office beats the Inspector.** A value written here replaces the GameSettings value, also in
  the Unity Editor. To try values in the Inspector, select the `Game` object and untick
  **Use Back Office In Editor** on GameManager (phones and PC builds always use the back office).
  Or delete that line from this file, then the GameSettings value is used again.
- **The game needs the internet.** Downloading this file is also how the game knows it is online.
  Without internet it shows a "You're offline" screen and waits; it continues by itself when the
  connection is back. (GameManager > Require Internet, untick only for testing.)
- This repository is public, so anyone can read this file. That is fine for prices and timings,
  but never put passwords or secret keys here.

## Version 2 has its own back office

`Territory_V2_BackOffice.xlsx` is the back office of **version 2** (the PRD game). GitHub turns it into
`settings_v2.json` with its own Action (`.github/workflows/backoffice_v2.yml`, script `tools/excel_v2_to_json.py`).
It works the same way as this file (change, save, push to main, wait for the green tick in **Actions**), and its
sheet **Read me** has the rules. The two files never affect each other. More in `VERSION2.md`.


## Version 2: change values from the PRD app

The values of sheet **Main** in `Territory_V2_BackOffice.xlsx` can also be changed from the PRD app
(button **🎮 ערכי משחק**). A GitHub robot (`prd_sync.yml`, about every 15 minutes) writes them into the Excel file
and `settings_v2.json` and commits to main. **Before you edit the version 2 Excel by hand, click Fetch origin / Pull
origin** in GitHub Desktop, because the robot may have changed it. Setup and details: `PrdApp/README.md`.
