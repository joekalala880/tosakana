"""TOSAKANA world pipeline, Version 19: fit each street's drawn width to the real gap between its buildings.

Why: the 100 km drive hit real (OpenStreetMap) houses standing in the street. Measured on 400 random tiles of the
4,250 km2 region: 12.6 % of OSM buildings touched the paved width we draw (3.9 % reached > 1.5 m into it), almost all
on residential streets, which the tiler draws 6 m wide everywhere. Our generated houses never overlapped (0 of 5,404).
Real dense Kinshasa streets are narrower than 6 m between their houses. So we keep every real building and narrow
the street to fit: for each street piece of classes 5-8 (tertiary, residential, service, track), the width becomes
  min(its class width, 2 x (the distance from the centerline to the closest building along the piece) - 0.8 m)
and never less than one car lane (3.5 m; 4.5 m for tertiary). Big roads (classes 1-4) are never narrowed.
Buildings of the 8 neighbouring tiles are included, so streets along a tile edge are fitted too.

Big roads: a small structure (< 40 m2: a kiosk, a stall, a shed) standing in the lanes of a big road (classes 1-4) is
a mapping error (the 100 km drive hit 6-15 m2 "buildings" 0.5 m from a 12 m boulevard's centerline). It is kept and
moved sideways to just outside the paved edge (at most 8 m, never onto another road or a house; stalls may touch), and logged
("moved_kiosk", the shift in the last column). Bigger buildings in a big road are not moved: listed for review.

Usage: python fit_road_widths.py <tiles dir> [--dry]      (rewrites the tiles in place; --dry only reports)
"""
import glob, os, struct, sys
from multiprocessing import Pool
import numpy as np
import shapely
from shapely.geometry import Polygon, LineString

MINW = {5: 4.5, 6: 3.5, 7: 3.0, 8: 3.0}
D = None

def parse(b):
    t = {}
    ver, ix, iz, size, hn = struct.unpack_from("<HiifH", b, 4); o = 4 + struct.calcsize("<HiifH")
    t.update(ver=ver, ix=ix, iz=iz, size=size, hn=hn)
    t["heights"] = b[o:o + hn * hn * 2]; o += hn * hn * 2
    cn = struct.unpack_from("<H", b, o)[0]; t["cn"] = cn; o += 2
    t["cover"] = b[o:o + cn * cn]; o += cn * cn
    nr = struct.unpack_from("<I", b, o)[0]; o += 4; roads = []
    for _ in range(nr):
        cls, fl, ln, w, nm, n = struct.unpack_from("<BBBfiH", b, o); o += struct.calcsize("<BBBfiH")
        c = np.frombuffer(b, "<f4", n * 2, o).reshape(n, 2).copy(); o += n * 8
        roads.append([cls, fl, ln, w, nm, c])
    t["roads"] = roads
    nb = struct.unpack_from("<I", b, o)[0]; o0 = o; o += 4; blds = []; bofs = []
    for _ in range(nb):
        kind, lev, hh, n = struct.unpack_from("<BBfH", b, o); o += struct.calcsize("<BBfH")
        bofs.append(o - o0)
        blds.append(np.frombuffer(b, "<f4", n * 2, o).reshape(n, 2)); o += n * 8
    t["blds"] = blds; t["bofs"] = bofs; t["rest"] = b[o0:]   # buildings, places, names, water: copied unchanged
    return t

def write(t):
    buf = bytearray(b"TKW1") + struct.pack("<HiifH", t["ver"], t["ix"], t["iz"], t["size"], t["hn"]) + t["heights"]
    buf += struct.pack("<H", t["cn"]) + t["cover"] + struct.pack("<I", len(t["roads"]))
    for cls, fl, ln, w, nm, c in t["roads"]:
        buf += struct.pack("<BBBfiH", cls, fl, ln, w, nm, len(c)) + c.astype("<f4").tobytes()
    return bytes(buf + t["rest"])

def buildings_around(ix, iz, size):
    polys = []
    for dx in (-1, 0, 1):
        for dz in (-1, 0, 1):
            f = os.path.join(D, f"t_{ix + dx}_{iz + dz}.bin")
            if not os.path.exists(f): continue
            t = parse(open(f, "rb").read())
            for c in t["blds"]:
                if len(c) >= 3: polys.append(c + [dx * size, dz * size])   # in this tile's local frame
    return polys

def overlaps(roads, tree, polys):
    n = 0
    for cls, fl, ln, w, nm, c in roads:
        if cls > 8 or len(c) < 2 or fl & (2 | 4 | 8): continue
        B = LineString(c).buffer(w / 2)
        n += sum(1 for i in tree.query(B) if polys[i].intersects(B))
    return n

def classify(roads, tree, polys, ix, iz, size):
    """Every remaining road/building overlap, labeled:
       mapping_error: the building outline crosses the street's centerline (the street runs through the house in the
                      data; a real street cannot), kept as it is in the data and only listed
       narrow_street: the building only touches the edge of the paved width (an even narrower street than one lane)"""
    out = []
    for cls, fl, ln, w, nm, c in roads:
        if cls > 8 or len(c) < 2 or fl & (2 | 4 | 8): continue
        L = LineString(c); B = L.buffer(w / 2)
        for i in tree.query(B):
            P = polys[i]
            if not P.intersects(B): continue
            kind = ("big_road_building" if cls <= 4 else "mapping_error" if P.intersects(L) else "narrow_street")
            q = P.representative_point()
            out.append((kind, ix, iz, cls, round(w, 1), round(q.x + ix * size, 1), round(q.y + iz * size, 1)))
    return out

def move_kiosks(t, f):
    """Small structures in the lanes of a big road: moved to just outside the paved edge (see the top)."""
    from shapely import affinity
    big = [(cls, w, LineString(c)) for cls, fl, ln, w, nm, c in t["roads"] if cls <= 4 and len(c) >= 2 and not fl & (2 | 4 | 8)]
    if not big: return []
    allroads = [LineString(c).buffer(w / 2) for cls, fl, ln, w, nm, c in t["roads"] if cls <= 8 and len(c) >= 2 and not fl & (2 | 4)]
    others = [Polygon(c) for c in buildings_around(t["ix"], t["iz"], t["size"])]
    others = [q if q.is_valid else q.buffer(0) for q in others]
    others = [q for q in others if q.area >= 40]   # stalls may stand against each other (a roadside market); never against a house
    rest = bytearray(t["rest"]); log = []
    for i, c in enumerate(t["blds"]):
        if len(c) < 3: continue
        P = Polygon(c)
        if not P.is_valid or P.area >= 40: continue
        hit = next(((cls, w, L) for cls, w, L in big if P.intersects(L.buffer(w / 2))), None)
        if hit is None: continue
        cls, w, L = hit
        cen = P.centroid; q = L.interpolate(L.project(cen))
        d = np.array([cen.x - q.x, cen.y - q.y])
        if np.hypot(*d) < 0.05:
            a = L.interpolate(max(0.0, L.project(cen) - 1)); b2 = L.interpolate(min(L.length, L.project(cen) + 1))
            d = np.array([-(b2.y - a.y), b2.x - a.x])
        d = d / max(1e-6, np.hypot(*d))
        done = None
        for sign in (1, -1):
            for s in np.arange(0.25, 8.01, 0.25):
                v = d * s * sign
                P2 = affinity.translate(P, *v)
                if any(P2.intersects(R) for R in allroads): continue
                if any(P2.intersects(Q) for Q in others if not Q.equals(P)): continue
                done = v; break
            if done is not None: break
        if done is None:
            log.append(("kiosk_left", t["ix"], t["iz"], cls, round(w, 1), round(w, 1), round(cen.x + t["ix"] * t["size"], 1), round(cen.y + t["iz"] * t["size"], 1), ""))
            continue
        new = (np.asarray(c, np.float32) + done.astype(np.float32)).astype("<f4")
        rest[t["bofs"][i]:t["bofs"][i] + new.nbytes] = new.tobytes()
        t["blds"][i] = new
        log.append(("moved_kiosk", t["ix"], t["iz"], cls, round(w, 1), round(w, 1), round(cen.x + t["ix"] * t["size"], 1), round(cen.y + t["iz"] * t["size"], 1), round(float(np.hypot(*done)), 2)))
    t["rest"] = bytes(rest)
    return log

def one(f):
    b = open(f, "rb").read()
    t = parse(b)
    moved = move_kiosks(t, f)
    raw = buildings_around(t["ix"], t["iz"], t["size"])
    polys = []
    for c in raw:
        P = Polygon(c)
        if not P.is_valid: P = P.buffer(0)
        if not P.is_empty: polys.append(P)
    if not polys: return (len(t["roads"]), 0, 0, 0, [], [])
    tree = shapely.STRtree(polys)
    before = overlaps(t["roads"], tree, polys)
    changed = 0; log = list(moved)
    for r in t["roads"]:
        cls, fl, ln, w, nm, c = r
        if cls not in MINW or len(c) < 2 or fl & (2 | 4 | 8): continue
        L = LineString(c)
        n = max(2, int(L.length / 4.0) + 1)
        pts = shapely.points(np.array([L.interpolate(d).coords[0] for d in np.linspace(0, L.length, n)]))
        idx = tree.nearest(pts)
        dist = shapely.distance(pts, np.array(polys, dtype=object)[idx])
        fit = 2.0 * float(np.percentile(dist, 0)) - 0.8
        nw = float(np.clip(fit, MINW[cls], w))
        if nw < w - 0.05:
            r[3] = nw; changed += 1
            m = L.interpolate(0.5, normalized=True)
            log.append(("narrowed", t["ix"], t["iz"], cls, round(w, 1), round(nw, 1), round(m.x + t["ix"] * t["size"], 1), round(m.y + t["iz"] * t["size"], 1), round(L.length, 1)))
    after = overlaps(t["roads"], tree, polys)
    left = classify(t["roads"], tree, polys, t["ix"], t["iz"], t["size"])
    if (changed or any(m[0] == "moved_kiosk" for m in moved)) and not DRY:
        tmp = f + ".tmp"; open(tmp, "wb").write(write(t)); os.replace(tmp, f)   # atomic: neighbours read this file at the same time
    return (len(t["roads"]), changed, before, after, log, left)

def init(d, dry):
    global D, DRY; D, DRY = d, dry

if __name__ == "__main__":
    d = sys.argv[1]; dry = "--dry" in sys.argv
    fs = sorted(glob.glob(os.path.join(d, "t_*.bin")))
    if "--sample" in sys.argv:
        import random; random.seed(1); fs = random.sample(fs, int(sys.argv[sys.argv.index("--sample") + 1]))
    with Pool(max(1, os.cpu_count() - 2), initializer=init, initargs=(d, dry)) as p:
        res = p.map(one, fs, chunksize=32)
    r = np.array([x[:4] for x in res])
    import csv, collections
    out = os.path.join(d, "road_corrections.csv")
    with open(out, "w", newline="") as fo:
        wr = csv.writer(fo)
        wr.writerow(["what", "tile_x", "tile_z", "road_class", "width_before_m", "width_after_m", "x", "z", "length_or_shift_m"])
        for x in res:
            for row in x[4]: wr.writerow(row)
            for k, ix, iz, cls, w, px, pz in x[5]: wr.writerow([k, ix, iz, cls, w, w, px, pz, ""])
    kinds = collections.Counter(k for x in res for k, *_ in x[5])
    mk = collections.Counter(row[0] for x in res for row in x[4] if row[0] != "narrowed")
    print(f"big roads: {mk.get('moved_kiosk', 0)} small structures moved out of the lanes, {mk.get('kiosk_left', 0)} could not be moved (listed); "
          f"{kinds.get('big_road_building', 0)} buildings still touch a big road (listed for review)")
    print(f"left after fitting: {kinds.get('narrow_street', 0)} buildings at the edge of a narrow street, "
          f"{kinds.get('mapping_error', 0)} probable mapping errors (a building across a street centerline; kept, listed) -> {out}")
    print(f"{len(fs)} tiles: {int(r[:, 0].sum())} road pieces, {int(r[:, 1].sum())} narrowed to fit their buildings; "
          f"road/building overlaps {int(r[:, 2].sum())} -> {int(r[:, 3].sum())}{' (dry run, nothing written)' if dry else ''}")
