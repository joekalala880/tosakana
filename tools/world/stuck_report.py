"""Sort the stuck events of one or two drive logs by cause, for a before/after comparison.

Each "why:" line of WorldDriveTaker lists the car position, speed and every collider the car touches.
Causes (first match wins):
  traffic      - touching a traffic vehicle or a person: congestion, not a navigation failure
  tree         - touching a tree or a pole on the sidewalk (the autopilot left the road)
  curb         - touching Gombe sidewalks / curbs (a car body that cannot climb them)
  building     - touching a building (streamed tile or Gombe): off the road, or a house mapped into the street
  road seam    - touching only road and ground: a small step between meshes caught the car body
  other        - anything else
  no cause     - "put back on the road" events in older logs that have no "why:" line (counted, never dropped)
Usage: python stuck_report.py before.log [after.log]
"""
import collections, re, sys

def cause(line):
    t = line.split("touching:", 1)[1].split("|", 1)[0] if "touching:" in line else ""
    low = t.lower()
    if re.search(r"traffic|gombe car|taxi|bus|car \d|wewa|person|people|pedestrian|crowd", low) and "your car" not in low: return "traffic"
    # (word match: "OpenStreetMap" and "street" contain the letters "tree", which counted plain ground as trees)
    if re.search(r"\btrees?\b|palm|mango|\bpoles?\b|lamp|trunk", low): return "tree"   # (before curb: trees stand on sidewalks)
    if "sidewalk" in low or "curb" in low or "kerb" in low: return "curb"
    if "building" in low or "house" in low: return "building"
    parts = [p.strip() for p in t.split(";") if p.strip()]
    if parts and all(p.lower().startswith("ground") for p in parts): return "only ground"   # (nothing in the way: stopped on open road)
    if ("road" in low or "ground" in low) and t.strip(): return "road seam"
    return "other"

def read(path):
    rows = []
    for line in open(path, errors="replace"):
        if "why:" not in line: continue
        m = re.search(r"car at \(([-\d.]+), ([-\d.]+), ([-\d.]+)\)", line)
        ground = "Gombe" if "Gombe" in line.split("touching:")[0] else "streamed"
        rows.append((cause(line), ground, m.groups() if m else None))
    events = sum(1 for line in open(path, errors="replace") if "put back on the road" in line)
    rows += [("no cause", "?", None)] * max(0, events - len(rows))
    km = None
    for line in open(path, errors="replace"):
        m = re.search(r"heartbeat ([\d.]+) km", line)
        if m: km = float(m.group(1))
        m = re.search(r"DRIVEN ([\d.]+) km", line)
        if m: km = float(m.group(1))
    return rows, km

def main(paths):
    data = [read(p) for p in paths]
    names = ["before", "after"][:len(paths)]
    kinds = ["traffic", "curb", "tree", "building", "road seam", "only ground", "other", "no cause"]
    print("cause".ljust(12) + "".join(n.rjust(10) for n in names))
    for k in kinds:
        print(k.ljust(12) + "".join(str(sum(1 for c, _, _ in rows if c == k)).rjust(10) for rows, _ in data))
    print("total".ljust(12) + "".join(str(len(rows)).rjust(10) for rows, _ in data))
    print("km driven".ljust(12) + "".join(("%.1f" % km if km else "?").rjust(10) for _, km in data))
    print("per 10 km".ljust(12) + "".join(("%.1f" % (10 * len(rows) / km) if km else "?").rjust(10) for rows, km in data))
    nav = ["unknown (no causes logged)" if any(c == "no cause" for c, _, _ in rows) else str(sum(1 for c, _, _ in rows if c != "traffic")) for rows, _ in data]
    print("navigation failures (all but traffic):", " -> ".join(nav))

if __name__ == "__main__":
    main(sys.argv[1:])
