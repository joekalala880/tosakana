"""TOSAKANA: the "sponsor_tour" route, along real one-way streets past the premium ad screens of central Kinshasa.
Each stop is a premium screen; it counts as seen only if the route passes within 45 m AND the car drives towards its face.
Adds the route to <tiles dir>/routes.json and keeps every other route as it is.
Usage: python sponsor_tour.py <osm.pbf> <tiles dir> [--write]"""
import json, math, os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(__file__))
import routes, tiler

TOUR = ["Boulevard du 30 Juin #1", "Boulevard du 30 Juin #2", "Boulevard du 30 Juin #3", "Boulevard du 30 Juin #4",
        "Avenue des Huileries #4", "Avenue des Huileries #3", "Avenue des Huileries #2", "Boulevard Triomphal #1", "Boulevard Sendwe #1",
        "Avenue de la Victoire #1", "Marché Gambela", "Avenue des Huileries #1", "Avenue de la Victoire #2", "Boulevard Triomphal #2"]

def main(pbf, out, write):
    slots = json.load(open(os.path.expanduser("~/Tosakana/Assets/StreamingAssets/Ads/premium_slots.json")))["slots"]
    by = {s["name"]: s for s in slots}
    g = routes.G(); g.apply_file(pbf, locations=True, idx="flex_mem")
    ids = [n for n in g.pos if n in g.adj]
    x, z = tiler.world(np.array([g.pos[n][0] for n in ids]), np.array([g.pos[n][1] for n in ids]))
    XY = {n: (float(a), float(b)) for n, a, b in zip(ids, x, z)}
    def node(s, m):
        """the road node nearest to the point m meters in front of the screen"""
        fx, fz = s["x"] + m * math.sin(math.radians(s["yaw"])), s["z"] + m * math.cos(math.radians(s["yaw"]))
        return ids[int(np.argmin((x - fx) ** 2 + (z - fz) ** 2))]
    # drive at each screen from 80 m in front of its face to 15 m; next = the screen with the shortest way to its approach
    pair = {n: (node(by[n], 80), node(by[n], 15)) for n in TOUR}
    def length(seg): return sum(math.dist(XY[a], XY[b]) for a, b in zip(seg, seg[1:]) if a in XY and b in XY)
    left = list(TOUR); cur = left.pop(0); full = routes.path(g, *pair[cur]) if pair[cur][0] != pair[cur][1] else [pair[cur][0]]
    while left:
        options = []
        for n in left:
            a, b = pair[n]
            try: way = routes.path(g, full[-1], a); way += routes.path(g, a, b)[1:] if a != b else []
            except (SystemExit, KeyError): continue
            options.append((length(way), n, way))
        if not options: break
        l, n, way = min(options); left.remove(n)
        if l > 4000: print(f"left out {n}: {l / 1000:.1f} km of detour"); continue
        full += way[1:]
    P = []
    for n in full:
        if n in XY: P.append(XY[n])
        else:
            a, b = tiler.world(np.array([g.pos[n][0]]), np.array([g.pos[n][1]])); P.append((float(a[0]), float(b[0])))
    km = sum(math.dist(a, b) for a, b in zip(P, P[1:])) / 1000
    seen = []
    for s in slots:
        best = None
        for (ax, az), (bx, bz) in zip(P, P[1:]):
            L = math.dist((ax, az), (bx, bz))
            for k in range(int(L // 5) + 1):
                px, pz = ax + (bx - ax) * min(1, k * 5 / max(L, .1)), az + (bz - az) * min(1, k * 5 / max(L, .1))
                dx, dz = s["x"] - px, s["z"] - pz; d = math.hypot(dx, dz)
                if not 15 < d < 90 or L < .1: continue
                ahead = (dx * (bx - ax) + dz * (bz - az)) / (d * L)                       # is the screen in front of the car?
                face = -(dx * math.sin(math.radians(s["yaw"])) + dz * math.cos(math.radians(s["yaw"]))) / d   # does it face the car?
                if ahead > .8 and face > .4: best = max(best or 0, ahead * face)
        if best: seen.append(s["name"])
    print(f"sponsor_tour: {km:.1f} km, {len(P)} points; premium screens in front of the car: {len(seen)} -> {', '.join(seen)}")
    print("on the tour but not faced:", [n for n in TOUR if n not in seen])
    if write:
        f = os.path.join(out, "routes.json"); d = json.load(open(f))
        d["routes"]["sponsor_tour"] = [[round(a, 2), round(b, 2)] for a, b in P]
        d.setdefault("report", {})["sponsor_tour"] = {"km": round(km, 2), "points": len(P), "premium_seen": len(seen)}
        json.dump(d, open(f + ".tmp", "w")); os.replace(f + ".tmp", f); print("written", f)

if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2], "--write" in sys.argv)
