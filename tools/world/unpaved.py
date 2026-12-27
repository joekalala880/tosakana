"""TOSAKANA world pipeline, Version 19c: the real dirt streets, and two test routes.

OpenStreetMap marks some of Kinshasa's streets as unpaved (dirt, sand, ground, mud...). The tiler did not read that tag, so
every street was drawn as asphalt. This sets one flag (16 = unpaved) on those streets in the finished tiles. Nothing else in a tile
changes: no point, width, building or name. A street with no surface tag (most of them) stays as it was: we do not guess.
Also adds two routes to routes.json (the old ones stay the same):
  dirt_test  the longest stretch we can drive on streets tagged unpaved
  hill_test  the 3 km of our existing long routes that climb and fall the most
Usage: python unpaved.py <osm.pbf> <tiles dir> <backup dir> [--dry]"""
import glob, json, math, os, shutil, struct, sys
from multiprocessing import Pool
import numpy as np, osmium
from shapely import STRtree, LineString, Point
sys.path.insert(0, os.path.dirname(__file__))
import tiler, routes

UNPAVED = {"unpaved", "dirt", "sand", "ground", "mud", "earth", "compacted", "gravel", "fine_gravel", "grass"}
CITY = 22000.0   # meters from the center of Gombe
FLAG, ROAD = 16, struct.calcsize("<BBBfiH")
TREE = None

class H(osmium.SimpleHandler):
    def __init__(s): super().__init__(); s.ways = []
    def way(s, w):
        if w.tags.get("highway") not in tiler.ROAD_CLASS or w.tags.get("surface") not in UNPAVED: return
        try: n = [(p.ref, p.lon, p.lat) for p in w.nodes]
        except osmium.InvalidLocationError: return
        if len(n) > 1 and any(routes.BOX[0] <= q[1] <= routes.BOX[2] and routes.BOX[1] <= q[2] <= routes.BOX[3] for q in n):
            s.ways.append((w.tags.get("highway"), n))

def init(lines):
    global TREE; TREE = STRtree(lines)

def tile(a):
    f, backup, dry = a
    b = bytearray(open(f, "rb").read())
    ver, ix, iz, size, hn = struct.unpack_from("<HiifH", b, 4); o = 4 + struct.calcsize("<HiifH") + hn * hn * 2
    cn = struct.unpack_from("<H", b, o)[0]; o += 2 + cn * cn
    nr = struct.unpack_from("<I", b, o)[0]; o += 4; m = 0.0; k = 0
    for _ in range(nr):
        cls, fl, ln, w, nm, n = struct.unpack_from("<BBBfiH", b, o)
        c = np.frombuffer(bytes(b[o + ROAD:o + ROAD + n * 8]), "<f4").reshape(n, 2).astype(float) + [ix * size, iz * size]
        if 4 <= cls <= 8 and n > 1 and not fl & 8:
            # the same street: several points along it lie on one tagged way (tiles only cut the line, they never move it)
            L = LineString(c); at = [L.interpolate(q, normalized=True) for q in (0.1, 0.3, 0.5, 0.7, 0.9)]
            if L.length > 0.5 and sum(len(TREE.query(p, "dwithin", 0.5)) > 0 for p in at) >= 5:
                b[o + 1] = fl | FLAG; m += L.length; k += 1
        o += ROAD + n * 8
    if k and not dry:
        bk = os.path.join(backup, os.path.basename(f))
        if not os.path.exists(bk): shutil.copy2(f, bk)
        open(f + ".tmp", "wb").write(b); os.replace(f + ".tmp", f)
    return k, m

def heights(D, xy):
    out = []; cache = {}
    for x, z in xy:
        k = (math.floor(x / 512), math.floor(z / 512))
        if k not in cache:
            f = os.path.join(D, f"t_{k[0]}_{k[1]}.bin")
            if os.path.exists(f):
                b = open(f, "rb").read(); hn = struct.unpack_from("<HiifH", b, 4)[4]
                cache[k] = np.frombuffer(b, "<u2", hn * hn, 4 + struct.calcsize("<HiifH")).reshape(hn, hn) / 100.0
            else: cache[k] = None
        h = cache[k]
        if h is None: out.append(np.nan); continue
        s = 512 / (len(h) - 1); fx, fz = (x - k[0] * 512) / s, (z - k[1] * 512) / s
        i, j = min(int(fx), len(h) - 2), min(int(fz), len(h) - 2); u, v = fx - i, fz - j
        out.append((h[j, i] * (1 - u) + h[j, i + 1] * u) * (1 - v) + (h[j + 1, i] * (1 - u) + h[j + 1, i + 1] * u) * v)
    return np.array(out)

def main(pbf, D, backup, dry):
    h = H(); h.apply_file(pbf, locations=True, idx="flex_mem")
    lines = []; adj = {}; pos = {}
    for hw, n in h.ways:
        x, z = tiler.world(np.array([q[1] for q in n]), np.array([q[2] for q in n])); lines.append(LineString(np.column_stack([x, z])))
        if hw not in routes.DRIVE: continue
        for i in range(len(n)): pos[n[i][0]] = (float(x[i]), float(z[i]))
        for i in range(len(n) - 1):
            if math.hypot(x[i], z[i]) > CITY or math.hypot(x[i + 1], z[i + 1]) > CITY: continue   # the test route: city streets, not far villages
            d = math.hypot(x[i + 1] - x[i], z[i + 1] - z[i]); a, b = n[i][0], n[i + 1][0]
            adj.setdefault(a, []).append((b, d)); adj.setdefault(b, []).append((a, d))
    print(f"{len(lines)} streets tagged unpaved, {sum(l.length for l in lines) / 1000:.0f} km", flush=True)
    os.makedirs(backup, exist_ok=True)
    if not dry and not os.path.exists(os.path.join(backup, "routes.json")): shutil.copy2(os.path.join(D, "routes.json"), backup)
    files = sorted(glob.glob(os.path.join(D, "t_*.bin")))
    with Pool(4, init, (lines,)) as p: r = p.map(tile, [(f, backup, dry) for f in files], chunksize=64)
    print(f"flagged {sum(q[0] for q in r)} street pieces, {sum(q[1] for q in r) / 1000:.0f} km, in {sum(q[0] > 0 for q in r)} of {len(files)} tiles", flush=True)
    # dirt_test: the longest shortest-path inside a connected group of dirt streets, outside the hand-built Gombe
    import heapq
    def far(s):
        dist = {s: 0.0}; prev = {}; q = [(0.0, s)]
        while q:
            d, u = heapq.heappop(q)
            if d > dist[u]: continue
            for v, w in adj[u]:
                if d + w < dist.get(v, 1e18): dist[v] = d + w; prev[v] = u; heapq.heappush(q, (d + w, v))
        e = max(dist, key=dist.get); return e, dist[e], prev, dist
    seen = set(); best = (0, None)
    for s in adj:
        if s in seen: continue
        e, _, _, dist = far(s); seen |= set(dist); e2, L, prev, _ = far(e)
        if L > best[0]:
            path = [e2]
            while path[-1] != e: path.append(prev[path[-1]])
            best = (L, [pos[k] for k in path])
    R = json.load(open(os.path.join(D, "routes.json"))); old = {k: json.dumps(v) for k, v in R["routes"].items() if k not in ("dirt_test", "hill_test")}
    def put(name, xy, extra):
        xy = [[round(float(a), 2), round(float(b), 2)] for a, b in xy]
        km = sum(math.dist(a, b) for a, b in zip(xy, xy[1:])) / 1000
        R["routes"][name] = xy; R["report"][name] = dict(km=round(km, 2), points=len(xy), **extra); print(name, R["report"][name], "from", xy[0], flush=True)
    put("dirt_test", best[1], {"surface": "unpaved in OpenStreetMap"})
    top = (0,)
    for name in ("loop", "province"):
        q = np.array(R["routes"][name]); s = np.r_[0, np.cumsum(np.hypot(*np.diff(q, axis=0).T))]
        g = np.arange(0, s[-1], 20.0); p = np.column_stack([np.interp(g, s, q[:, 0]), np.interp(g, s, q[:, 1])]); y = heights(D, p)
        dy = np.abs(np.diff(y)); dy = np.where(np.isfinite(dy), dy, -1e3); c = np.r_[0, np.cumsum(dy)]
        for i in range(0, len(g) - 151):
            up = c[i + 150] - c[i]
            if up > top[0]: top = (up, name, i, s, q, g, dy)
    up, name, i, s, q, g, dy = top
    keep = (s >= g[i]) & (s <= g[i + 150])
    put("hill_test", q[keep], {"from_route": name, "climb_and_fall_m": round(float(up)), "steepest_percent": round(float(dy[i:i + 150].max() / 20 * 100), 1)})
    assert all(json.dumps(R["routes"][k]) == v for k, v in old.items())
    if not dry: json.dump(R, open(os.path.join(D, "routes.json"), "w"))

if __name__ == "__main__": main(sys.argv[1], sys.argv[2], sys.argv[3], "--dry" in sys.argv)
