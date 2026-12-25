"""TOSAKANA Voice Engine, step 1: the dialogue table.
Reads every line of Assets/Scripts/Lingala.cs (Lingala + English) and writes tools/voice/dialogue_table.tsv with:
  key (= the recording's file name, same rule as Lingala.Line.Key), group, lingala, english, french (to fill),
  speakers (which kinds of voices say it), recorded (you / computer / none), review status.
Existing values in the french / speakers / review columns are kept when the table is made again.
Usage: python3 export_dialogue.py <Tosakana project dir>
"""
import csv, os, re, sys

# which kinds of voices say each group (used to pick generated voices later)
SPEAKERS = {
    "PlayerSays": "player", "Answers": "man,woman,elder,young", "SellerSays": "vendor_woman,vendor_man",
    "Greetings": "man,woman,elder,young", "WatchOut": "man,woman,young", "Hit": "man,woman,young",
    "Thief": "man,woman,vendor_woman", "Honk": "driver,taxi_driver", "Police": "police", "Help": "man,woman,elder",
    "FightBack": "man,young", "PoliceOnFoot": "police", "Roulage": "police_roulage", "Pickup": "taxi_driver,receveur,wewa",
    "Blessings": "elder,woman,pastor", "Messages": "narrator", "single": "narrator",
}

def key(lingala):
    t = lingala.lower().replace("ï", "i").replace("é", "e").replace("è", "e")
    k = "".join(ch if ("a" <= ch <= "z" or "0" <= ch <= "9") else "_" for ch in t)
    while "__" in k: k = k.replace("__", "_")
    return k.strip("_")

def main(proj):
    src = open(os.path.join(proj, "Assets/Scripts/Lingala.cs"), encoding="utf-8").read()
    rows, group = [], "single"
    for line in src.splitlines():
        m = re.search(r"public static readonly Line(?:\[\])*\s+(\w+)", line)
        if m: group = m.group(1)
        for lg, en in re.findall(r'L\("((?:[^"\\]|\\.)*)",\s*"((?:[^"\\]|\\.)*)"\)', line):
            if "Line L(string" in line: continue
            rows.append((key(lg), group, lg, en))
    vo = os.path.join(proj, "Assets/Resources/Voices")
    out = os.path.join(os.path.dirname(os.path.abspath(__file__)), "dialogue_table.tsv")
    old = {}
    if os.path.exists(out):
        for r in csv.DictReader(open(out, encoding="utf-8"), delimiter="\t"): old[r["key"]] = r
    seen, n_you, n_comp = set(), 0, 0
    with open(out, "w", encoding="utf-8", newline="") as f:
        w = csv.writer(f, delimiter="\t")
        w.writerow(["key", "group", "lingala", "english", "french", "speakers", "recorded", "review"])
        for k, g, lg, en in rows:
            if k in seen: continue
            seen.add(k)
            rec = "you" if os.path.exists(os.path.join(vo, k + ".wav")) else "computer" if os.path.exists(os.path.join(vo, "Computer", k + ".wav")) else "none"
            n_you += rec == "you"; n_comp += rec == "computer"
            o = old.get(k, {})
            w.writerow([k, g, lg, en, o.get("french", ""), o.get("speakers") or SPEAKERS.get(g, "man,woman"), rec, o.get("review") or "to review by Kinois"])
    print(f"{len(seen)} distinct lines in {len(set(r[1] for r in rows))} groups; recorded by you {n_you}, computer voice {n_comp}, none {len(seen) - n_you - n_comp} -> {out}")

if __name__ == "__main__":
    main(sys.argv[1])
