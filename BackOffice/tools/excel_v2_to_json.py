"""
VERSION 2 back office: turns Territory_V2_BackOffice.xlsx into settings_v2.json (the file version 2 downloads).
GitHub runs this by itself whenever the Excel file changes (.github/workflows/backoffice_v2.yml).
By hand:  pip install openpyxl  then  python BackOffice/tools/excel_v2_to_json.py
Version 1 has its own file and script (Territory_BackOffice.xlsx, excel_to_json.py); this one does not touch them.
"""
import json, os, re, sys
from openpyxl import load_workbook

HERE = os.path.dirname(os.path.abspath(__file__))
XLSX = os.path.join(HERE, "..", "Territory_V2_BackOffice.xlsx")
JSON = os.path.join(HERE, "..", "settings_v2.json")

# sheet name -> (section, list name in V2Config.cs)
TABLES = {
    "Crops": ("crops", "list"),
    "Difficulty": ("difficulty", "profiles"),
    "Level sizes": ("difficulty", "levelSizes"),
    "Prizes": ("prizes", "list"),
    "Feedback tiers": ("feedback", "tiers"),
    "Feedback variants": ("feedback", "variants"),
    "Feedback events": ("feedback", "events"),
    "Season levels": ("season", "levels"),
    "Missions": ("missions", "list"),
    "Daily promos": ("store", "promos"),
    "Gem packs": ("store", "gemPacks"),
    "Coin offers": ("store", "coinOffers"),
    "Harvest offers": ("store", "harvestOffers"),
    "Free gift": ("store", "freeGiftTable"),
    "Ad gift": ("store", "adGiftTable"),
    "Orders": ("trading", "orderTemplates"),
    "Exchange": ("trading", "exchange"),
    "Recipes": ("crafting", "recipes"),
    "Live events": ("liveOps", "events"),
    "Tournament prizes": ("liveOps", "tournamentRewards"),
    "Tiers": ("tiers", "list"),
}
REWARD_COLS = {"free", "gold", "reward", "get", "participation", "win"}  # one reward: "50 Coins", "30 corn"
REWARD_LIST_COLS = {"rewards"}                                           # several, joined with +
YES_NO_COLS = {"allowRevive", "countsForMissions", "givesProduce", "doubleRewardAd", "outsideKills", "on"}
TEXT_COLS = {"id", "obstacleTypes", "startDate", "endDate", "name", "type", "category", "text", "color", "silhouette", "group", "mapShape", "map", "npc", "crops",
             "amounts", "giveCrop", "days", "unclaimedAtEnd", "mazeSeeds", "icon", "station", "title", "tag", "priceCurrency"}
SKIP_COLS = {"level"}  # Season levels, Level sizes: row number shown only for people
TEXT_COLS_PER_SHEET = {"Daily promos": {"price"}}  # promo price is text ("$0.99"); offer price is a number
NUMBER_COLS_PER_SHEET = {"Missions": {"reward"}}  # mission reward = season points, a plain number
CURRENCIES = {"coins": "Coins", "gems": "Gems", "fuel": "Fuel", "stars": "Stars", "star": "Stars",
              "seasonpoints": "SeasonPoints", "season points": "SeasonPoints", "points": "SeasonPoints"}

# maps of the main levels: the names in the game's code (version 1's maps and the 67 of version 2)
MAP_FILES = {"Assets/Scripts/TerritoryIO/Gameplay/Levels.cs": r'\bName = "([^"]+)"',
             "Assets/_Project/Round/WorldMaps.cs": r'\bMap\("([^"]+)"'}

def map_names():
    root = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
    names = []
    for path, pattern in MAP_FILES.items():
        with open(os.path.join(root, path), encoding="utf-8") as f: names += re.findall(pattern, f.read())
    return [n for n in names if n != "Antarctica"]  # version 1's bonus map, not in Levels.All

MAPS = map_names()

errors = []
crop_ids = set()

def is_blank(v): return v is None or str(v).strip() == ""

def to_bool(v, where):
    s = str(v).strip().lower()
    if s in ("yes", "true", "1", "on", "v"): return True
    if s in ("no", "false", "0", "off", "", "none"): return False
    errors.append(f"{where}: '{v}' should be Yes or No"); return False

def to_number(v, where, whole=False):
    try:
        n = float(str(v).replace("%", "").replace(",", "").strip())
    except (TypeError, ValueError):
        errors.append(f"{where}: '{v}' should be a number"); return 0
    if whole:
        if not n.is_integer(): errors.append(f"{where}: '{v}' should be a whole number")
        return int(round(n))
    return int(n) if n.is_integer() else round(n, 4)

def to_text(v):
    if v is None: return ""
    if hasattr(v, "strftime"): return v.strftime("%Y-%m-%d")  # a date typed in Excel
    if isinstance(v, float) and v.is_integer(): v = int(v)
    return str(v).strip()

def reward(v, where):
    m = re.fullmatch(r"\s*(-?\d+)\s+(.+?)\s*", to_text(v))
    if not m:
        errors.append(f"{where}: '{v}' should look like '50 Coins' or '30 corn'")
        return {"type": "Coins", "amount": 0, "crop": ""}
    amount, what = int(m.group(1)), m.group(2).strip()
    cur = CURRENCIES.get(what.lower())
    if cur: return {"type": cur, "amount": amount, "crop": ""}
    if crop_ids and what.lower() not in crop_ids:
        errors.append(f"{where}: '{what}' is not a currency (Coins, Gems, Fuel, Stars, SeasonPoints) or a crop id from sheet Crops")
    return {"type": "Produce", "amount": amount, "crop": what.lower()}

def cell(col, v, sheet, where):
    if sheet == "Level sizes" and col == "map":
        name = to_text(v)
        if name and name not in MAPS: errors.append(f"{where}: '{name}' is not a map. The names are in sheet Maps")
        return name
    if col in NUMBER_COLS_PER_SHEET.get(sheet, ()): return to_number(v, where, whole=True)
    if col in REWARD_COLS: return reward(v, where)
    if col in REWARD_LIST_COLS: return [reward(p, where) for p in to_text(v).split("+") if p.strip()]
    if col in YES_NO_COLS: return to_bool(v, where)
    if col in TEXT_COLS or col in TEXT_COLS_PER_SHEET.get(sheet, ()): return to_text(v)
    if isinstance(v, str):
        if v.strip().lower() in ("yes", "no"): return to_bool(v, where)
        return to_number(v, where)
    if isinstance(v, bool): return v
    return to_number(v, where)

def rows(ws):
    data = list(ws.iter_rows(values_only=True))
    if not data: return [], []
    head = [to_text(h) for h in data[0]]
    return head, [r for r in data[1:] if r and any(not is_blank(x) for x in r)]

def main():
    if not os.path.exists(XLSX):
        sys.exit(f"cannot find {XLSX}")
    wb = load_workbook(XLSX, data_only=True)
    out = {"_about": "MADE AUTOMATICALLY from Territory_V2_BackOffice.xlsx (version 2), do not edit here: "
                     "edit the Excel file. See BackOffice/README.md."}

    if "Crops" in wb.sheetnames:
        head, data = rows(wb["Crops"])
        if "id" in head:
            crop_ids.update(to_text(r[head.index("id")]).lower() for r in data)

    if "Main" not in wb.sheetnames:
        errors.append("sheet 'Main' is missing (do not rename sheets)")
    else:
        head, data = rows(wb["Main"])
        for need in ("Section", "Key", "Value", "Type"):
            if need not in head: errors.append(f"sheet Main: column '{need}' is missing")
        if not errors:
            S, K, V, T = (head.index(x) for x in ("Section", "Key", "Value", "Type"))
            for r in data:
                section, key, v, kind = to_text(r[S]), to_text(r[K]), r[V], to_text(r[T]).lower()
                if not section or not key: continue
                where = f"Main, {section}.{key}"
                if kind == "whole number": val = to_number(v, where, whole=True)
                elif kind == "number": val = to_number(v, where)
                elif kind == "yes/no": val = to_bool(v, where)
                elif kind == "list of numbers":
                    val = [to_number(p, where, whole=True) for p in to_text(v).split(",") if p.strip()]
                else: val = to_text(v)
                out.setdefault(section, {})[key] = val

    for sheet, (section, field) in TABLES.items():
        if sheet not in wb.sheetnames:
            errors.append(f"sheet '{sheet}' is missing (do not rename sheets)"); continue
        head, data = rows(wb[sheet])
        items = []
        for n, r in enumerate(data, start=2):
            item = {}
            for col, v in zip(head, r):
                if not col or col in SKIP_COLS: continue
                if is_blank(v) and (col in TEXT_COLS or col in TEXT_COLS_PER_SHEET.get(sheet, ())):
                    item[col] = ""; continue
                if is_blank(v):
                    errors.append(f"{sheet}, row {n}, {col}: empty"); continue
                item[col] = cell(col, v, sheet, f"{sheet}, row {n}, {col}")
            items.append(item)
        out.setdefault(section, {})[field] = items  # an empty sheet = [] = the game's built-in list

    if errors:
        print("The back office Excel file has mistakes, settings_v2.json was NOT changed:")
        for e in errors: print("  - " + e)
        sys.exit(1)
    with open(JSON, "w", encoding="utf-8") as f:
        json.dump(out, f, indent=2, ensure_ascii=False)
        f.write("\n")
    print(f"settings_v2.json written: {len(out) - 1} sections")

if __name__ == "__main__":
    main()
