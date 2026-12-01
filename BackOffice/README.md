# Back office

`settings.json` in this folder is the game's **back office**. Every player's game downloads it when it
opens, so when you change a value here, every player gets the new value without a new version of the game.

## Change a value (2 minutes, in your web browser)

1. Open https://github.com/AmitHelfand/territory-io/blob/main/BackOffice/settings.json
2. Click the **pencil** icon (top right of the file, "Edit this file").
3. Change only the number (or `true` / `false`). Example: `"lifePrice": 40,` becomes `"lifePrice": 35,`
4. Click the green **Commit changes...** button, then **Commit changes** again in the window that opens.
5. Done. Players get it within about **5 minutes**, from their **next game or level** (a game that is
   already running keeps its values).

### Rules so nothing breaks

- Keep the quotes around names and the comma at the end of each line (except the very last line before `}`).
- Whole numbers only for coins, lives and counts (`40`, not `40.5`). Seconds can have a dot (`12.5`).
- `true` / `false` are lowercase, without quotes. `"enableGhost": false` switches ghosts off for everyone.
- Lines whose name starts with `_` are notes for you. The game ignores them.
- Made a mistake? The game ignores a broken file and keeps the last good values, and Unity's Console
  says what is wrong (for example a misspelled name). Fix the file and commit again.
- To undo: GitHub keeps every version. Open the file, click **History**, pick an older version.

## Which values can I put here?

Any field of the **GameSettings** file in Unity, with exactly the same name as in the code
(`Assets/Scripts/TerritoryIO/Gameplay/GameSettings.cs`). The Inspector shows names with spaces and
capitals ("Life Price"); here you write them like the code: `lifePrice`. A name that is not in the file
keeps the value of your GameSettings file in Unity.

| What | Names |
|---|---|
| Lives and coins | `lifePrice`, `maxLives`, `livesPerLevel`, `coinsPerKill`, `coinsPerLevel`, `winPercent` |
| Difficulty | `botCount`, `botSpeed`, `aggressionMin`, `aggressionMax` |
| Crown | `enableCrown`, `crownInterval` (how often), `crownLifetime` (how long on the map), `crownDuration` (how long it works), `crownInsideEnemy`, `crownMaxDistance` |
| Sword | `enableSword`, `swordInterval`, `swordAfterCrown`, `swordLifetime`, `coinsPerSword`, `minPrizeGap` |
| Nitro rocket | `enableNitro`, `nitroInterval`, `nitroLifetime`, `nitroDuration`, `nitroSpeedMultiplier`, `nitroAdSeconds` |
| Ghost | `enableGhost`, `ghostInterval`, `ghostLifetime`, `ghostDuration` |
| Explosion | `enableExplosion`, `explosionInterval`, `explosionLifetime`, `explosionGrow` |
| Enemy against the clock | `enableChallenge`, `challengeInterval`, `challengeSeconds`, `challengeCoins`, `challengeReach` |
| Ads | `offerAdForLife`, `adLivesPerLevel`, `adForLifeSeconds` |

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
