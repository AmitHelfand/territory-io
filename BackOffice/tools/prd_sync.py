"""
PRD app -> game (VERSION 2). GitHub runs this every 15 minutes (.github/workflows/prd_sync.yml).

1. Game values: in the PRD app, screen "ערכי משחק" (game values), Amit or Inbar changes a number.
   The app saves the change in Firebase (collection valueChanges, status "pending").
   This script checks the value, writes it into sheet Main of Territory_V2_BackOffice.xlsx,
   rebuilds settings_v2.json (excel_v2_to_json.py) and marks the change "applied" (or "error" with the reason).
   The workflow then commits the Excel + settings_v2.json to main, and the game picks the value up on its next start.
2. Mirror: it copies every value of sheet Main back to Firebase (document game/values), so the app always
   shows what the game really uses, also after someone edits the Excel file by hand.

Needs the secret FIREBASE_SERVICE_ACCOUNT (the Firebase service account key file, pasted whole).
Without it the script says so and stops without an error, so nothing turns red.
Local test without Firebase:  python prd_sync.py --fake changes.json   (a list of {section,key,value})
Local test with the Firebase emulator:  FIRESTORE_EMULATOR_HOST=127.0.0.1:8080 python prd_sync.py --emulator <project id>
"""
import datetime, json, os, subprocess, sys
from openpyxl import load_workbook

HERE = os.path.dirname(os.path.abspath(__file__))
XLSX = os.path.join(HERE, "..", "Territory_V2_BackOffice.xlsx")
CONVERTER = os.path.join(HERE, "excel_v2_to_json.py")
NOW = datetime.datetime.now(datetime.timezone.utc).isoformat(timespec="seconds")


def text(v):
    if v is None: return ""
    if isinstance(v, float) and v.is_integer(): v = int(v)
    return str(v).strip()


def parse(value, kind):
    """App value (text) -> Excel cell value. Returns (cell, None) or (None, Hebrew error)."""
    s = text(value)
    if kind in ("whole number", "number"):
        try: n = float(s.replace(",", "").replace("%", ""))
        except ValueError: return None, f"'{s}' צריך להיות מספר"
        if kind == "whole number":
            if not n.is_integer(): return None, f"'{s}' צריך להיות מספר שלם"
            return int(n), None
        return (int(n) if n.is_integer() else n), None
    if kind == "yes/no":
        low = s.lower()
        if low in ("yes", "true", "1", "on", "כן"): return "Yes", None
        if low in ("no", "false", "0", "off", "לא"): return "No", None
        return None, f"'{s}' צריך להיות כן או לא"
    if kind == "list of numbers":
        parts = [p.strip() for p in s.split(",") if p.strip()]
        try: [int(p) for p in parts]
        except ValueError: return None, f"'{s}' צריך להיות מספרים שלמים מופרדים בפסיק, למשל 1,2,3"
        return ",".join(parts), None
    return s, None


def main_rows(ws):
    head = [text(h) for h in next(ws.iter_rows(min_row=1, max_row=1, values_only=True))]
    S, K, V, T = (head.index(x) for x in ("Section", "Key", "Value", "Type"))
    D = head.index("What it does") if "What it does" in head else None
    rows = {}
    for n, r in enumerate(ws.iter_rows(min_row=2, values_only=True), start=2):
        if not r or not text(r[S]) or not text(r[K]): continue
        rows[(text(r[S]), text(r[K]))] = {"row": n, "col": V + 1, "type": text(r[T]).lower(),
                                          "desc": text(r[D]) if D is not None else "", "value": text(r[V])}
    return rows


class FakeStore:  # --fake: read changes from a file, print what would be written to Firebase
    def __init__(self, path):
        with open(path, encoding="utf-8") as f: self.items = [dict(id=str(i), **c) for i, c in enumerate(json.load(f))]
    def pending(self): return self.items
    def mark(self, cid, data): print("  change", cid, "->", json.dumps(data, ensure_ascii=False))
    def mirror(self, data): print(f"  game/values <- {len(data['rows'])} rows")


class FirebaseStore:
    def __init__(self, key=None, emulator_project=None):
        from google.cloud import firestore
        from google.cloud.firestore_v1.base_query import FieldFilter
        self.FieldFilter = FieldFilter
        if emulator_project:  # local test against the Firebase emulator (FIRESTORE_EMULATOR_HOST=127.0.0.1:8080)
            from google.auth.credentials import AnonymousCredentials
            self.db = firestore.Client(project=emulator_project, credentials=AnonymousCredentials()); return
        from google.oauth2 import service_account
        info = json.loads(key)
        cred = service_account.Credentials.from_service_account_info(info)
        self.db = firestore.Client(project=info["project_id"], credentials=cred)
    def pending(self):
        docs = self.db.collection("valueChanges").where(filter=self.FieldFilter("status", "==", "pending")).stream()
        return sorted(({"id": d.id, **d.to_dict()} for d in docs), key=lambda c: str(c.get("at", "")))
    def mark(self, cid, data): self.db.collection("valueChanges").document(cid).update(data)
    def mirror(self, data): self.db.collection("game").document("values").set(data)


def main():
    if "--fake" in sys.argv:
        store = FakeStore(sys.argv[sys.argv.index("--fake") + 1])
    elif "--emulator" in sys.argv:
        store = FirebaseStore(emulator_project=sys.argv[sys.argv.index("--emulator") + 1])
    else:
        key = os.environ.get("FIREBASE_SERVICE_ACCOUNT", "").strip()
        if not key:
            print("FIREBASE_SERVICE_ACCOUNT secret is not set yet: nothing to do (see PrdApp/README.md, 'PRD -> game').")
            return
        store = FirebaseStore(key)

    wb = load_workbook(XLSX)
    ws = wb["Main"]
    rows = main_rows(ws)
    applied, failed = [], []
    for c in store.pending():
        k = (text(c.get("section")), text(c.get("key")))
        r = rows.get(k)
        if not r:
            failed.append((c, f"אין ערך בשם {k[0]}.{k[1]} בגיליון Main")); continue
        val, err = parse(c.get("value"), r["type"])
        if err:
            failed.append((c, err)); continue
        old = r["value"]
        ws.cell(row=r["row"], column=r["col"], value=val)
        r["value"] = text(val)
        applied.append((c, old))

    if applied:
        wb.save(XLSX)
        res = subprocess.run([sys.executable, CONVERTER], capture_output=True, text=True)
        print(res.stdout, res.stderr)
        if res.returncode != 0:  # should not happen (values were checked), but never ship a broken file
            subprocess.run(["git", "checkout", "--", XLSX], cwd=HERE)
            reason = "ה-Excel דחה את השינוי: " + (res.stdout.strip().splitlines() or ["?"])[-1]
            failed += [(c, reason) for c, _ in applied]
            applied = []
            wb = load_workbook(XLSX); rows = main_rows(wb["Main"])

    for c, old in applied:
        store.mark(c["id"], {"status": "applied", "appliedAt": NOW, "oldValue": old})
        print(f"applied {c.get('section')}.{c.get('key')}: {old} -> {c.get('value')}")
    for c, why in failed:
        store.mark(c["id"], {"status": "error", "error": why, "checkedAt": NOW})
        print(f"refused {c.get('section')}.{c.get('key')} = {c.get('value')}: {why}")

    store.mirror({"syncedAt": NOW, "rows": [
        {"section": s, "key": k, "type": r["type"], "desc": r["desc"], "value": r["value"]}
        for (s, k), r in rows.items()]})
    print(f"done: {len(applied)} applied, {len(failed)} refused, {len(rows)} values mirrored")


if __name__ == "__main__":
    main()
