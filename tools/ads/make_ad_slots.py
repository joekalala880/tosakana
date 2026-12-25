"""TOSAKANA Version 19: premium advertising locations (big LED screens) for the sponsor system, and a count of
the roadside billboard slots the game places by rule (AdSystem.cs: every 420 m of motorway/trunk/primary/secondary,
alternating sides, not on bridges or tunnels, not inside a building).

Premium screens go on Kinshasa's best-known boulevards and at the big markets:
  - along each listed boulevard, one screen every ~1.2 km (at most 6 per boulevard), beside the road, facing traffic
  - at each named market on the list, one screen at the nearest big road
Output: <ads dir>/premium_slots.json (world coordinates in the game's true frame, meters), and a summary on stdout.
Usage: python make_ad_slots.py <tiles dir> <ads dir>
"""
import glob, json, math, os, struct, sys
import numpy as np

TILE = 512.0
# (name to look for in street names, label shown in reports)
BOULEVARDS = [
    ("boulevard du 30 juin", "Boulevard du 30 Juin"),
    ("boulevard lumumba", "Boulevard Lumumba"),
    ("boulevard triomphal", "Boulevard Triomphal"),
    ("avenue de la victoire", "Avenue de la Victoire"),
    ("avenue kasa-vubu", "Avenue Kasa-Vubu"),
    ("avenue kasavubu", "Avenue Kasa-Vubu"),
    ("avenue de l'université", "Avenue de l'Université"),
    ("boulevard sendwe", "Boulevard Sendwe"),
    ("avenue de la libération", "Avenue de la Libération"),
    ("avenue des huileries", "Avenue des Huileries"),
    ("avenue by pass", "By-Pass"),
    ("route de matadi", "Route de Matadi"),
    ("avenue des poids lourds", "Avenue des Poids Lourds"),
]
MARKETS = ["marché central", "grand marché", "zando", "marché gambela", "marché de la liberté", "marché liberté", "marché de matete", "marché type k", "marché de lemba"]
SPACING, PER_STREET = 1200.0, 6

def read(path):
    b = open(path, "rb").read()
    ver, ix, iz, size, hn = struct.unpack_from("<HiifH", b, 4); o = 4 + 2 + 4 + 4 + 4 + 2 + hn * hn * 2
    cn = struct.unpack_from("<H", b, o)[0]; o += 2 + cn * cn
    nr = struct.unpack_from("<I", b, o)[0]; o += 4; roads = []
    for _ in range(nr):
        cls, fl, ln, w, nm, n = struct.unpack_from("<BBBfiH", b, o); o += struct.calcsize("<BBBfiH")
        c = np.frombuffer(b, "<f4", n * 2, o).reshape(n, 2).copy(); o += n * 8
        roads.append((cls, fl, w, nm, c))
    nb = struct.unpack_from("<I", b, o)[0]; o += 4
    for _ in range(nb):
        kind, lev, hh, n = struct.unpack_from("<BBfH", b, o); o += struct.calcsize("<BBfH") + n * 8
    npl = struct.unpack_from("<I", b, o)[0]; o += 4; places = []
    for _ in range(npl):
        k, nm, x, z = struct.unpack_from("<Biff", b, o); o += struct.calcsize("<Biff"); places.append((k, nm, x, z))
    nn = struct.unpack_from("<I", b, o)[0]; o += 4; names = []
    for _ in range(nn):
        L = struct.unpack_from("<H", b, o)[0]; o += 2; names.append(b[o:o + L].decode("utf-8")); o += L
    return ix, iz, size, roads, places, names

def roadside_count(roads, size):
    """The same rule as AdSystem.SlotsOf (without the building test): how many roadside boards this tile gets."""
    n = 0
    for r, (cls, fl, w, nm, c) in enumerate(roads):
        if cls < 1 or cls > 4 or fl & 6 or len(c) < 2: continue
        along, walked = 210.0, 0.0
        for i in range(1, len(c)):
            seg = float(np.hypot(*(c[i] - c[i - 1])))
            while seg > 0.01 and along <= walked + seg:
                d = (c[i] - c[i - 1]) / seg; p = c[i - 1] + d * (along - walked)
                if 0 <= p[0] < size and 0 <= p[1] < size: n += 1
                along += 420.0
            walked += seg
    return n

def main(tdir, adir):
    pts = {lab: [] for _, lab in BOULEVARDS}   # (x, z, dir x, dir z, width) every 50 m along the boulevard
    big = []                                    # points on big roads, for snapping markets
    markets = []
    roadside = 0
    for f in glob.glob(os.path.join(tdir, "t_*.bin")):
        ix, iz, size, roads, places, names = read(f)
        ox, oz = ix * size, iz * size
        roadside += roadside_count(roads, size)
        for cls, fl, w, nm, c in roads:
            if cls > 4 or len(c) < 2: continue
            name = names[nm].lower() if 0 <= nm < len(names) else ""
            lab = next((l for key, l in BOULEVARDS if key in name), None)
            for i in range(1, len(c)):
                a, b = c[i - 1], c[i]; seg = float(np.hypot(*(b - a)))
                if seg < 0.01: continue
                d = (b - a) / seg
                for s in np.arange(0, seg, 50.0):
                    p = a + d * s
                    rec = (ox + p[0], oz + p[1], d[0], d[1], w, fl)
                    if not fl & 8 and cls <= 3: big.append(rec)
                    if lab and not fl & 6: pts[lab].append(rec)
        for k, nm, x, z in places:
            name = names[nm].lower() if 0 <= nm < len(names) else ""
            if k == 1 and any(m in name for m in MARKETS): markets.append((names[nm], ox + x, oz + z))
    slots = []
    def add(sid, label, x, z, dx, dz, w, fl):
        # beside the road on the right of the travel direction, facing the drivers, turned 25 degrees to the road
        right = np.array([dz, -dx]); travel = np.array([dx, dz])
        p = np.array([x, z]) + right * (w * 0.5 + 9.0)
        n = -travel * math.cos(math.radians(25)) + (-right) * math.sin(math.radians(25)); n /= np.linalg.norm(n)
        yaw = math.degrees(math.atan2(-n[0], -n[1]))
        slots.append({"id": sid, "name": label, "x": round(float(p[0]), 2), "z": round(float(p[1]), 2), "yaw": round(yaw, 1), "w": 14.0, "h": 4.7})
    for lab, P in pts.items():
        if not P: print(f"  not found: {lab}"); continue
        A = np.array([(p[0], p[1]) for p in P])
        chosen = []
        # walk the boulevard's points in order of distance from its first point, keeping 1.2 km apart
        order = np.argsort(np.hypot(A[:, 0] - A[0, 0], A[:, 1] - A[0, 1]))
        for i in order:
            if len(chosen) >= PER_STREET: break
            if all(np.hypot(A[i, 0] - A[j, 0], A[i, 1] - A[j, 1]) >= SPACING for j in chosen): chosen.append(i)
        for k, i in enumerate(chosen):
            x, z, dx, dz, w, fl = P[i]; add(f"p_{lab.lower().replace(' ', '_')}_{k}", f"{lab} #{k + 1}", x, z, dx, dz, w, fl)
    B = np.array([(p[0], p[1]) for p in big]) if big else np.zeros((0, 2))
    seen = []
    for name, x, z in markets:
        if any(math.hypot(x - a, z - b) < 800 for a, b in seen) or not len(B): continue
        i = int(np.argmin(np.hypot(B[:, 0] - x, B[:, 1] - z)))
        if math.hypot(B[i, 0] - x, B[i, 1] - z) > 400: continue
        seen.append((x, z)); bx, bz, dx, dz, w, fl = big[i]
        add(f"p_market_{len(seen)}", name, bx, bz, dx, dz, w, fl)
    os.makedirs(adir, exist_ok=True)
    json.dump({"note": "premium LED screen locations, made by tools/ads/make_ad_slots.py; world meters, true frame", "slots": slots},
              open(os.path.join(adir, "premium_slots.json"), "w"), ensure_ascii=False, indent=1)
    print(f"premium screens: {len(slots)} ({sum(1 for s in slots if s['id'].startswith('p_market'))} at markets)")
    for s in slots: print(f"  {s['name']}: ({s['x']:.0f}, {s['z']:.0f})")
    print(f"roadside billboard slots by rule in this region: about {roadside} (before the building test)")

if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
