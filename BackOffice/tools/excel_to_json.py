"""
Turns the back office Excel file into settings.json (the file the game downloads).
GitHub runs this by itself whenever the Excel file changes (.github/workflows/backoffice.yml).
By hand:  pip install openpyxl  then  python BackOffice/tools/excel_to_json.py
"""
import json, os, sys
from openpyxl import load_workbook

HERE = os.path.dirname(os.path.abspath(__file__))
XLSX = os.path.join(HERE, "..", "Territory_BackOffice.xlsx")
JSON = os.path.join(HERE, "..", "settings.json")

LEVEL_COLS = {  # Excel column title -> JSON name, type
    "Level": ("level", int), "Map": ("map", str), "Land to win %": ("winPercent", float),
    "Enemies": ("botCount", int), "Enemy speed": ("botSpeed", float),
    "Aggression min": ("aggressionMin", float), "Aggression max": ("aggressionMax", float),
    "Greed min": ("greedMin", float), "Greed max": ("greedMax", float), "Caution": ("caution", int),
    "Enemies hunt you": ("huntPlayer", bool), "Ads": ("ads", bool),
    "Map size": ("mapSize", int), "Tutorial tip": ("tip", str),
}
FEATURE_COLS = {"Crown": "crown", "Sword": "sword", "Nitro rocket": "nitro", "Ghost": "ghost",
                "Explosion": "explosion", "Enemy against the clock": "challenge"}
INT_KEYS = {"lifePrice", "maxLives", "livesPerLevel", "coinsPerKill", "coinsPerLevel", "coinsPerSword",
            "challengeCoins", "adLivesPerLevel", "vibrateKillMs", "vibrateDeathMs", "proximityTickMs",
            "dailyRewardDay1", "dailyRewardDay2", "dailyRewardDay3", "dailyRewardDay4", "dailyRewardDay5",
            "dailyRewardDay6", "dailyRewardDay7", "giftCoins", "giftAdMultiplier", "crownCoins",
            "bonusMapSize", "bonusTeamSize", "bonusKillCoins", "bonusWinCoins", "deathAdAfter", "dailyChallengeDays", "dailyKillsGoal",
            "dailyKillsCoins", "dailyPercentCoins",
            "cropCoinsPerStar", "challengeRoomUnlockStars", "challengeRoomEntryCoins", "challengeRoomBots",
            "challengeRoomMapSize", "challengeRoomWinCoins", "roomCoinsPerCrop", "roomMaxCrops", "supernovaStarsPerDay",
            "supernovaBots", "supernovaMapSize", "supernovaWinCoins"}

STRING_KEYS = {"levelPlayAppKey", "rewardedAdUnitId", "humanName"}

errors = []

def to_bool(v, where):
    s = str(v).strip().lower()
    if s in ("yes", "true", "1", "on", "v"): return True
    if s in ("no", "false", "0", "off", "", "none"): return False
    errors.append(f"{where}: '{v}' should be Yes or No"); return False

def convert(v, kind, where):
    if kind is bool: return to_bool(v, where)
    if kind is str:
        if v is None: return ""
        if isinstance(v, float) and v.is_integer(): v = int(v)  # Excel turned a number-only key into 123.0
        return str(v).strip()
    try:
        n = float(str(v).replace("%", "").strip())
    except (TypeError, ValueError):
        errors.append(f"{where}: '{v}' should be a number"); return 0
    return int(round(n)) if kind is int else round(n, 4)

def table(ws):
    rows = list(ws.iter_rows(values_only=True))
    head = [str(h).strip() if h is not None else "" for h in rows[0]]
    for r in rows[1:]:
        if r and r[0] not in (None, ""):
            yield dict(zip(head, r)), head

def need(wb, name):
    if name not in wb.sheetnames:
        errors.append(f"sheet '{name}' is missing (do not rename sheets)"); return None
    return wb[name]

def main():
    wb = load_workbook(XLSX, data_only=True)
    out = {"_about": "MADE AUTOMATICALLY from Territory_BackOffice.xlsx, do not edit here: edit the Excel file. "
                     "See BackOffice/README.md."}
    for sheet in ("Main settings", "Vibration"):
        ws = need(wb, sheet)
        if ws is None: continue
        out["_" + sheet.lower().replace(" ", "_")] = "from sheet " + sheet
        for row, _ in table(ws):
            key = str(row.get("Key", "")).strip()
            v = row.get("Value")
            where = f"{sheet}, {key}"
            if key in STRING_KEYS:
                out[key] = convert(v, str, where)
            elif isinstance(v, bool) or str(v).strip().lower() in ("true", "false", "yes", "no"):
                out[key] = to_bool(v, where)
            else:
                out[key] = convert(v, int if key in INT_KEYS else float, where)

    levels = {}
    ws = need(wb, "Levels")
    if ws is not None:
        for row, head in table(ws):
            for col in LEVEL_COLS:
                if col not in head: errors.append(f"Levels: column '{col}' is missing")
            n = convert(row.get("Level"), int, "Levels, Level")
            lv = {}
            for col, (key, kind) in LEVEL_COLS.items():
                if col in row: lv[key] = convert(row[col], kind, f"Levels, level {n}, {col}")
            levels[n] = lv
            if errors: break
    ws = need(wb, "Features per level")
    if ws is not None:
        for row, head in table(ws):
            n = convert(row.get("Level"), int, "Features per level, Level")
            if n not in levels:
                errors.append(f"Features per level: level {n} is not on the Levels sheet"); continue
            for col, key in FEATURE_COLS.items():
                if col not in head: errors.append(f"Features per level: column '{col}' is missing"); continue
                levels[n][key] = to_bool(row[col], f"Features per level, level {n}, {col}")
    numbers = sorted(levels)
    if numbers and numbers != list(range(1, len(numbers) + 1)):
        errors.append("Levels: level numbers must be 1, 2, 3... with no gaps or repeats")
    out["_levels"] = f"{len(numbers)} levels, from sheets Levels and Features per level"
    out["levels"] = [levels[n] for n in numbers]

    if errors:
        print("BACK OFFICE EXCEL HAS MISTAKES, settings.json was NOT changed:")
        for e in dict.fromkeys(errors): print("  -", e)
        sys.exit(1)
    # One line per setting and one line per level, so GitHub shows clearly what changed.
    lines = []
    for k, v in out.items():
        if k == "levels":
            rows = [json.dumps(r, ensure_ascii=False) for r in v]
            lines.append(' "levels": [\n  ' + ",\n  ".join(rows) + "\n ]")
        else:
            lines.append(" " + json.dumps(k) + ": " + json.dumps(v, ensure_ascii=False))
    text = "{\n" + ",\n".join(lines) + "\n}\n"
    json.loads(text)  # make sure it is valid
    open(JSON, "w", encoding="utf-8", newline="\n").write(text)
    print(f"settings.json written: {len(out['levels'])} levels.")

main()
