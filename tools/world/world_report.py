"""Per-commune contents of the generated world tiles: OSM buildings, generated houses, drawn road km.
Usage: python world_report.py <tiles dir>"""
import sys, os, glob, json, struct, collections
import numpy as np, shapely
from shapely.geometry import shape, Polygon
d = sys.argv[1]
cm = json.load(open(os.path.join(d, "communes.json")))
polys = {c["name"]: shapely.unary_union([Polygon(r) for r in c["rings"] if len(r) >= 4]) for c in cm}
for p in polys.values(): shapely.prepare(p)
R = collections.defaultdict(lambda: collections.Counter())
for f in glob.glob(os.path.join(d, "t_*.bin")):
    b = open(f, "rb").read(); ix, iz = struct.unpack_from("<ii", b, 6); o = 4 + 2 + 4 + 4 + 4
    hn = struct.unpack_from("<H", b, o)[0]; o += 2 + hn * hn * 2; cn = struct.unpack_from("<H", b, o)[0]; o += 2 + cn * cn
    nr = struct.unpack_from("<I", b, o)[0]; o += 4
    rx, rz, rl = [], [], []
    for i in range(nr):
        cls, fl, ln, w, nm, n = struct.unpack_from("<BBBfiH", b, o); o += struct.calcsize("<BBBfiH")
        c = np.frombuffer(b, "<f4", n * 2, o).reshape(n, 2); o += n * 8
        if fl & 8 or cls > 8: continue
        seg = np.hypot(np.diff(c[:, 0]), np.diff(c[:, 1])); m = (c[1:] + c[:-1]) / 2
        rx += list(m[:, 0] + ix * 512); rz += list(m[:, 1] + iz * 512); rl += list(seg)
    nb = struct.unpack_from("<I", b, o)[0]; o += 4
    bx, bz, bk = [], [], []
    for i in range(nb):
        kind, lev, h, n = struct.unpack_from("<BBfH", b, o); o += struct.calcsize("<BBfH")
        c = np.frombuffer(b, "<f4", n * 2, o).reshape(n, 2); o += n * 8
        bx.append(c[:, 0].mean() + ix * 512); bz.append(c[:, 1].mean() + iz * 512); bk.append(kind)
    for name, p in polys.items():
        if bx:
            inside = shapely.contains_xy(p, np.array(bx), np.array(bz)); k = np.array(bk)[inside]
            R[name]["osm"] += int((k != 200).sum()); R[name]["generated"] += int((k == 200).sum())
        if rx:
            inside = shapely.contains_xy(p, np.array(rx), np.array(rz)); R[name]["road_m"] += float(np.array(rl)[inside].sum())
rows = []
for n in sorted(R):
    r = R[n]; tot = r["osm"] + r["generated"]
    if tot == 0 and r["road_m"] == 0: continue
    rows.append((n, r["osm"], r["generated"], round(100 * r["generated"] / tot, 1) if tot else 0, round(r["road_m"] / 1000, 1)))
print("| Commune (part in the region) | OSM buildings | generated houses | generated % | drivable road km |\n|---|---:|---:|---:|---:|")
for row in rows: print(f"| {row[0]} | {row[1]:,} | {row[2]:,} | {row[3]} | {row[4]:,} |")
t = [sum(r[i] for r in rows) for i in (1, 2, 4)]
print(f"| **Total** | **{t[0]:,}** | **{t[1]:,}** | **{round(100 * t[1] / (t[0] + t[1]), 1)}** | **{round(t[2], 1):,}** |")
