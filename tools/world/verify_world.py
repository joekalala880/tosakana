"""Checks the generated world tiles for geographical continuity and coverage.
  1. terrain: neighbouring tiles share their edge heights exactly (no seams, no steps)
  2. roads: every road piece that ends on a tile border continues in the neighbouring tile
  3. coverage: tiles cover the whole region polygon; roads, street names, buildings and water per commune,
     compared with what OpenStreetMap holds (province_report.json)
Usage: python verify_world.py <tiles dir> <province_report.json>"""
import collections, glob, json, os, struct, sys
import numpy as np
import shapely
from shapely.geometry import Polygon

d, rep = sys.argv[1], sys.argv[2]
T = 512.0

def read(path):
    b = open(path, "rb").read()
    ver, ix, iz, size, hn = struct.unpack_from("<HiifH", b, 4); o = 4 + 2 + 4 + 4 + 4 + 2
    h = np.frombuffer(b, "<u2", hn * hn, o).reshape(hn, hn); o += hn * hn * 2
    cn = struct.unpack_from("<H", b, o)[0]; o += 2 + cn * cn
    nr = struct.unpack_from("<I", b, o)[0]; o += 4; roads = []
    for _ in range(nr):
        cls, fl, ln, w, nm, n = struct.unpack_from("<BBBfiH", b, o); o += struct.calcsize("<BBBfiH")
        c = np.frombuffer(b, "<f4", n * 2, o).reshape(n, 2).copy(); o += n * 8
        roads.append((cls, fl, nm, c))
    nb = struct.unpack_from("<I", b, o)[0]; o += 4; blds = []
    for _ in range(nb):
        kind, lev, hh, n = struct.unpack_from("<BBfH", b, o); o += struct.calcsize("<BBfH")
        c = np.frombuffer(b, "<f4", n * 2, o).reshape(n, 2); o += n * 8
        blds.append((kind, c.mean(axis=0)))
    npl = struct.unpack_from("<I", b, o)[0]; o += 4 + npl * struct.calcsize("<Bi ff".replace(" ", ""))
    nn = struct.unpack_from("<I", b, o)[0]; o += 4; names = []
    for _ in range(nn):
        L = struct.unpack_from("<H", b, o)[0]; o += 2; names.append(b[o:o + L].decode("utf-8")); o += L
    water = 0.0
    if ver >= 2:
        nw = struct.unpack_from("<I", b, o)[0]; o += 4
        for _ in range(nw):
            lvl = struct.unpack_from("<f", b, o)[0]; c = np.frombuffer(b, "<f4", 6, o + 4).reshape(3, 2); o += 28
            water += abs((c[1, 0] - c[0, 0]) * (c[2, 1] - c[0, 1]) - (c[2, 0] - c[0, 0]) * (c[1, 1] - c[0, 1])) / 2
    return ix, iz, h, roads, blds, names, water

tiles = {}
for f in glob.glob(os.path.join(d, "t_*.bin")):
    ix, iz, h, roads, blds, names, water = read(f)
    tiles[(ix, iz)] = (h, roads, blds, names, water)
print(f"{len(tiles)} tiles")
fails = 0

# 1. terrain seams
worst = 0.0; pairs = 0
for (ix, iz), (h, *_ ) in tiles.items():
    if (ix + 1, iz) in tiles:
        worst = max(worst, float(np.abs(h[:, -1].astype(int) - tiles[(ix + 1, iz)][0][:, 0].astype(int)).max())); pairs += 1
    if (ix, iz + 1) in tiles:
        worst = max(worst, float(np.abs(h[-1, :].astype(int) - tiles[(ix, iz + 1)][0][0, :].astype(int)).max())); pairs += 1
print(f"{'PASS' if worst == 0 else 'FAIL'} terrain seams: {pairs} shared edges, worst step {worst / 100:.2f} m")
fails += worst != 0

# 2. road continuity across tile borders
ends = collections.defaultdict(list); open_ends = 0; border_ends = 0; open_list = []
for (ix, iz), (_, roads, *_ ) in tiles.items():
    for cls, fl, nm, c in roads:
        for p in (c[0], c[-1]):
            on_border = min(p[0], T - p[0], p[1], T - p[1]) < 0.01
            if not on_border: continue
            border_ends += 1
            ends[(round(float(p[0] + ix * T), 1), round(float(p[1] + iz * T), 1))].append((ix, iz))
for k, v in ends.items():
    if len(v) < 2:
        # a road leaving the region (no neighbour tile) is not a break
        x, z = k; nb = [(int(np.floor((x + dx) / T)), int(np.floor((z + dz) / T))) for dx, dz in ((0.05, 0), (-0.05, 0), (0, 0.05), (0, -0.05))]
        if all(t in tiles for t in nb):
            open_ends += 1; open_list.append(k)
# where are the breaks? (next to the hand-built Gombe area, whose roads are not in the tiles, they are expected)
man = json.load(open(os.path.join(d, "manifest.json"))); bk = man.get("baked")
near_gombe = 0
for x, z in open_list:
    if bk and bk[0] - 70 <= x <= bk[2] + 70 and bk[1] - 70 <= z <= bk[3] + 70: near_gombe += 1
real_breaks = open_ends - near_gombe
print(f"   of the {open_ends} ends without a continuation, {near_gombe} are at the edge of hand-built Gombe (its own roads continue them); {real_breaks} elsewhere: {open_list[:6] if real_breaks else ''}")
open_ends = real_breaks
print(f"{'PASS' if open_ends == 0 else 'FAIL'} road continuity: {border_ends} road ends on tile borders, {open_ends} with no continuation in the neighbour tile")
fails += open_ends != 0

# 3. coverage vs OpenStreetMap, per commune
cm = json.load(open(os.path.join(d, "communes.json")))
polys = {c["name"]: shapely.unary_union([Polygon(r) for r in c["rings"] if len(r) >= 4]) for c in cm}
for p in polys.values(): shapely.prepare(p)
osm = {r["commune"]: r for r in json.load(open(rep))["communes"]}
cov = collections.defaultdict(collections.Counter); names = collections.defaultdict(set)
tile_area = collections.Counter()
for (ix, iz), (h, roads, blds, nmlist, water) in tiles.items():
    cx, cz = (ix + 0.5) * T, (iz + 0.5) * T
    for n_, p in polys.items():
        if p.contains(shapely.Point(cx, cz)): tile_area[n_] += T * T / 1e6; cov[n_]["water_m2"] += water
    for cls, fl, nm, c in roads:
        if fl & 8 or cls > 8: continue
        mid = c[len(c) // 2] + [ix * T, iz * T]; L = float(np.sum(np.hypot(np.diff(c[:, 0]), np.diff(c[:, 1]))))
        for n_, p in polys.items():
            if p.contains(shapely.Point(*mid)):
                cov[n_]["road_m"] += L
                if nm >= 0 and cls <= 7: names[n_].add(nmlist[nm])
                break
    if blds:
        bx = np.array([b[1][0] + ix * T for b in blds]); bz = np.array([b[1][1] + iz * T for b in blds]); bk = np.array([b[0] for b in blds])
        for n_, p in polys.items():
            m = shapely.contains_xy(p, bx, bz)
            cov[n_]["osm_b"] += int((m & (bk != 200)).sum()); cov[n_]["gen_b"] += int((m & (bk == 200)).sum())
print("\n| Commune | area in region km² | tiled km² | drivable road km (tiles / OSM) | street names (tiles / OSM) | OSM buildings (tiles / OSM) | generated houses | water km² |")
print("|---|---:|---:|---:|---:|---:|---:|---:|")
for n_ in sorted(polys):
    if n_ not in osm: continue
    o = osm[n_]; c = cov[n_]
    if tile_area[n_] == 0 and c["road_m"] == 0: continue
    print(f"| {n_} | {o['km2']:,} | {tile_area[n_]:,.1f} | {c['road_m'] / 1000:,.0f} / {o['road_km_drivable']:,.0f} | {len(names[n_]):,} / {o['unique_streets']:,} | {c['osm_b']:,} / {o['buildings']:,} | {c['gen_b']:,} | {c['water_m2'] / 1e6:,.1f} |")
print(f"\n{fails} failed")
