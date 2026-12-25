"""TOSAKANA world pipeline: benchmark routes along real roads (shortest path on the OSM drivable network).
Writes <tiles dir>/routes.json: {"name": [[x, z], ...], ...} in world meters, plus each route's length.
Usage: python routes.py <osm.pbf> <tiles dir>"""
import heapq, json, math, os, sys
import numpy as np
import osmium
sys.path.insert(0, os.path.dirname(__file__))
import tiler

DRIVE = {"motorway", "motorway_link", "trunk", "trunk_link", "primary", "primary_link", "secondary", "secondary_link",
         "tertiary", "tertiary_link", "residential", "unclassified"}
# prefer big roads (cost per meter), like a driver would
COST = {"motorway": 0.6, "trunk": 0.6, "primary": 0.7, "secondary": 0.8, "tertiary": 0.9}
BOX = (15.10, -4.90, 15.82, -3.95)   # the 4,250 km2 target region (west of 15.818 E)

class G(osmium.SimpleHandler):
    def __init__(self):
        super().__init__(); self.adj = {}; self.pos = {}
    def way(self, w):
        hw = w.tags.get("highway")
        if hw not in DRIVE: return
        try: nodes = [(n.ref, n.lon, n.lat) for n in w.nodes]
        except osmium.InvalidLocationError: return
        if not any(BOX[0] <= n[1] <= BOX[2] and BOX[1] <= n[2] <= BOX[3] for n in nodes): return
        oneway = w.tags.get("oneway") in ("yes", "1", "true")
        c = COST.get(hw.replace("_link", ""), 1.0)
        for (a, lo1, la1), (b, lo2, la2) in zip(nodes, nodes[1:]):
            self.pos[a] = (lo1, la1); self.pos[b] = (lo2, la2)
            d = math.hypot((lo2 - lo1) * 111000 * math.cos(math.radians(la1)), (la2 - la1) * 110574) * c
            self.adj.setdefault(a, []).append((b, d))
            if not oneway: self.adj.setdefault(b, []).append((a, d))

def nearest(g, lon, lat):
    best, bd = None, 1e18
    for n, (lo, la) in g.pos.items():
        if n not in g.adj: continue
        d = (lo - lon) ** 2 + (la - lat) ** 2
        if d < bd: bd, best = d, n
    return best

def path(g, a, b):
    dist = {a: 0.0}; prev = {}; q = [(0.0, a)]
    while q:
        d, u = heapq.heappop(q)
        if u == b: break
        if d > dist.get(u, 1e18): continue
        for v, w in g.adj.get(u, ()):
            nd = d + w
            if nd < dist.get(v, 1e18): dist[v] = nd; prev[v] = u; heapq.heappush(q, (nd, v))
    if b not in prev and a != b: raise SystemExit(f"no road path {a} -> {b}")
    out = [b]
    while out[-1] != a: out.append(prev[out[-1]])
    return out[::-1]

ROUTES = {
    # Boulevard du 30 Juin (Gombe) -> Limete -> Matete -> N'djili airport
    "benchmark": [(15.3060, -4.3045), (15.3420, -4.3380), (15.3750, -4.3720), (15.4446, -4.3858)],
    # a loop around the urban core: Gombe, Kintambo, Ngaliema, Mont Ngafula (UNIKIN), Lemba, Kimbanseke, Masina,
    # N'djili airport, Limete and back (driven twice for the 100 km test)
    "loop": [(15.3060, -4.3045), (15.2780, -4.3260), (15.2500, -4.3480), (15.3080, -4.4140), (15.3200, -4.4050),
             (15.3700, -4.4350), (15.3950, -4.3950), (15.4446, -4.3858), (15.3420, -4.3380), (15.3060, -4.3045)],
    # across the 4,250 km2 region: Gombe, Ngaliema, Mont Ngafula (Kimwenza), Lemba, Kimbanseke, N'djili airport,
    # N'sele, then east along the N1 to the edge of the region, and back to the airport
    # through the hand-built Gombe at street level: Boulevard du 30 Juin, the Grand Marche side, Kintambo side, back
    # Version 19 sponsor showcase: Gare Centrale -> Boulevard du 30 Juin -> Kintambo -> Victoire -> Matonge -> Gombe
    "showcase": [(15.3165, -4.3020), (15.2950, -4.3110), (15.3110, -4.3290), (15.3170, -4.3330), (15.3060, -4.3045)],
    "gombe": [(15.3060, -4.3045), (15.3150, -4.3110), (15.3050, -4.3200), (15.2900, -4.3150), (15.2780, -4.3060), (15.3060, -4.3045)],
    "province": [(15.3060, -4.3045), (15.2600, -4.3400), (15.2900, -4.4800), (15.3200, -4.4050), (15.3800, -4.4500),
                 (15.4446, -4.3858), (15.5500, -4.3800), (15.7800, -4.4300), (15.4446, -4.3858)],
}

def main(pbf, out):
    g = G(); g.apply_file(pbf, locations=True, idx="flex_mem")
    print(f"road graph: {len(g.adj)} junction/shape nodes", flush=True)
    res = {}; report = {}
    for name, pts in ROUTES.items():
        ids = [nearest(g, lo, la) for lo, la in pts]
        full = []
        for a, b in zip(ids, ids[1:]):
            seg = path(g, a, b)
            full += seg if not full else seg[1:]
        lon = np.array([g.pos[n][0] for n in full]); lat = np.array([g.pos[n][1] for n in full])
        x, z = tiler.world(lon, lat)
        xy = np.column_stack([x, z])
        length = float(np.sum(np.hypot(np.diff(xy[:, 0]), np.diff(xy[:, 1]))))
        res[name] = [[round(float(a), 2), round(float(b), 2)] for a, b in xy]
        report[name] = {"km": round(length / 1000, 2), "points": len(xy)}
        print(f"{name}: {length / 1000:.2f} km, {len(xy)} points", flush=True)
    json.dump({"routes": res, "report": report}, open(os.path.join(out, "routes.json"), "w"))

if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
