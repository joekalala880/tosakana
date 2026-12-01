"""TOSAKANA world pipeline, step 3: cut a region of Kinshasa into 512 m world tiles for the game.

World frame (1 Unity unit = 1 m): UTM zone 33S (EPSG:32733), shifted so the origin is the Gombe origin
(lat -4.3045, lon 15.3060), turned by the grid convergence and divided by the UTM scale there. Near Gombe this
matches the hand-built Gombe world (its local projection) to millimetres, and stays a true conformal map across
the whole province.

Each tile file (StreamingAssets/World/<region>/t_<ix>_<iz>.bin, little-endian):
  'TKW1', u16 version, i32 ix, i32 iz, f32 tileSize
  u16 heightN, then heightN*heightN u16 heights (cm above HBASE), row by row from the tile's -x,-z corner
  u16 coverN, then coverN*coverN u8 ESA WorldCover classes
  u32 roads:     u8 class, u8 flags (1 oneway, 2 bridge, 4 tunnel), u8 lanes, f32 width, i32 name, u16 n, n*(f32 x, f32 z)
  u32 buildings: u8 kind, u8 levels, f32 height, u16 n, n*(f32 x, f32 z)       (outline, no repeated last point)
  u32 places:    u8 kind, i32 name, f32 x, f32 z
  u32 names:     u16 bytes, utf-8
Coordinates inside a tile are local: (0,0) is the tile's -x,-z corner.

Usage: python tiler.py <osm.pbf> <dem dir> <worldcover.tif> <out dir> [region]
"""
import json, math, os, struct, sys, glob, time, collections, hashlib
import numpy as np
import osmium, shapely, tifffile
from shapely.geometry import LineString, box as sbox
from pyproj import Transformer, Proj

LAT0, LON0 = -4.3045, 15.3060
TILE = 512.0
HN, CN = 65, 64                  # height samples (8 m apart) and land-cover cells (8 m) per tile
HBASE = 150.0                    # heights are stored in cm above this
REGIONS = {
    # the urban core around Gombe: from Kintambo / Ngaliema in the west to N'djili airport and Masina in the east
    "core": {"box": (15.200, -4.470, 15.460, -4.280)},
    # the intermediate target: the province (OSM boundary) west of a meridian chosen so the area is 4,250 km2
    "target4250": {"province_km2": 4250.0},
    "province": {"province_km2": None},
}
# the hand-built Gombe area (GombeBuilder: lat -4.335..-4.288, lon 15.255..15.340): the new world leaves it alone
BAKED = (15.255, -4.335, 15.340, -4.288)

ROAD_CLASS = {"motorway": 1, "motorway_link": 1, "trunk": 2, "trunk_link": 2, "primary": 3, "primary_link": 3,
              "secondary": 4, "secondary_link": 4, "tertiary": 5, "tertiary_link": 5, "residential": 6, "unclassified": 6,
              "living_street": 6, "road": 6, "service": 7, "track": 8, "pedestrian": 9, "footway": 10, "path": 10,
              "steps": 10, "cycleway": 10, "bridleway": 10}
ROAD_WIDTH = {1: 14, 2: 12, 3: 11, 4: 9, 5: 7.5, 6: 6, 7: 4, 8: 3.5, 9: 4, 10: 1.8, 11: 45, 12: 20}
AEROWAY = {"runway": 11, "taxiway": 12}
GENERATED = 200          # building kind for houses the pipeline adds where OSM has none (flagged, counted apart)
PLACE = {"market": 1, "school": 2, "health": 3, "church": 4, "university": 5, "business": 6, "worship_other": 7, "fuel": 8, "police": 9}
BKIND = {"house": 1, "residential": 1, "apartments": 2, "commercial": 3, "retail": 3, "industrial": 4, "warehouse": 4,
         "church": 5, "school": 6, "university": 6, "hospital": 7, "yes": 0}

# ---------- the world frame ----------
_utm = Transformer.from_crs("EPSG:4326", "EPSG:32733", always_xy=True)
E0, N0 = _utm.transform(LON0, LAT0)
# scale and grid convergence at the origin, measured from the projection itself (the same way as WorldFrame.cs)
def _meridian_radius(lat):
    a, f = 6378137.0, 1 / 298.257223563; e2 = f * (2 - f); s = math.sin(math.radians(lat))
    return a * (1 - e2) / (1 - e2 * s * s) ** 1.5
_d = 1e-5
_en, _nn = _utm.transform(LON0, LAT0 + _d); _es, _ns = _utm.transform(LON0, LAT0 - _d)
_de, _dn = _en - _es, _nn - _ns
GAMMA = math.atan2(_de, _dn)                   # grid direction of true north
K0 = math.hypot(_de, _dn) / (2 * _d * math.pi / 180 * _meridian_radius(LAT0))
_c, _s = math.cos(GAMMA), math.sin(GAMMA)

def world(lon, lat):
    """lon/lat (arrays or numbers) -> world x (east), z (north) in meters"""
    e, n = _utm.transform(lon, lat)
    de, dn = (np.asarray(e) - E0) / K0, (np.asarray(n) - N0) / K0
    # turn grid north to true north at the origin (checked: a point due north lands on x = 0)
    return de * _c - dn * _s, de * _s + dn * _c

def gombe_local(lon, lat):
    """the hand-built Gombe world's own projection (GombeBuilder.LatLon)"""
    mpl = 111320.0 * math.cos(math.radians(LAT0))
    return (np.asarray(lon) - LON0) * mpl, (np.asarray(lat) - LAT0) * 111320.0

# ---------- rasters ----------
def read_geotiff(path):
    with tifffile.TiffFile(path) as tf:
        p = tf.pages[0]; sx, sy = p.tags["ModelPixelScaleTag"].value[:2]; tp = p.tags["ModelTiepointTag"].value
        return p.asarray(), tp[3], tp[4], sx, sy     # array, lon of left edge, lat of top edge, step x, step y

def cut(a, lon0, lat0, sx, sy, bb, pad=0.02):
    c0 = max(0, int((bb[0] - pad - lon0) / sx)); c1 = min(a.shape[1], int((bb[2] + pad - lon0) / sx) + 1)
    r0 = max(0, int((lat0 - bb[3] - pad) / sy)); r1 = min(a.shape[0], int((lat0 - bb[1] + pad) / sy) + 1)
    return a[r0:r1, c0:c1], lon0 + c0 * sx, lat0 - r0 * sy, sx, sy

def mosaic(tiles, bb, pad=0.02):
    """join 1 x 1 degree DEM tiles (same step) into one array covering the box"""
    sx, sy = tiles[0][3], tiles[0][4]
    lon0 = math.floor((bb[0] - pad) / sx) * sx; lat0 = math.ceil((bb[3] + pad) / sy) * sy
    w = int(round((bb[2] + pad - lon0) / sx)) + 1; h = int(round((lat0 - (bb[1] - pad)) / sy)) + 1
    out = np.full((h, w), np.nan, dtype=np.float32)
    for a, tl, tt, tsx, tsy in tiles:
        c0 = int(round((tl - lon0) / sx)); r0 = int(round((lat0 - tt) / sy))
        ac0, ar0 = max(0, -c0), max(0, -r0); oc0, or0 = max(0, c0), max(0, r0)
        cw = min(a.shape[1] - ac0, w - oc0); rh = min(a.shape[0] - ar0, h - or0)
        if cw > 0 and rh > 0: out[or0:or0 + rh, oc0:oc0 + cw] = a[ar0:ar0 + rh, ac0:ac0 + cw]
    if np.isnan(out).any():
        missing = np.isnan(out).mean() * 100
        if missing > 1: raise SystemExit(f"DEM tiles cover only {100 - missing:.1f}% of the region: download more tiles")
        out[np.isnan(out)] = np.nanmedian(out)
    return out, lon0, lat0, sx, sy

def opening_and_blur(h, size=3, sigma=1.2):
    """Copernicus is a surface model (roofs, trees): a grey opening removes bumps narrower than ~3 cells, then a blur"""
    def filt(a, fn):
        p = np.pad(a, size // 2, mode="edge"); out = a.copy()
        for dy in range(size):
            for dx in range(size):
                out = fn(out, p[dy:dy + a.shape[0], dx:dx + a.shape[1]])
        return out
    h = filt(filt(h, np.minimum), np.maximum)
    r = int(3 * sigma); k = np.exp(-0.5 * (np.arange(-r, r + 1) / sigma) ** 2); k /= k.sum()
    h = np.apply_along_axis(lambda m: np.convolve(np.pad(m, r, mode="edge"), k, mode="valid"), 1, h)
    h = np.apply_along_axis(lambda m: np.convolve(np.pad(m, r, mode="edge"), k, mode="valid"), 0, h)
    return h

def sampler(a, lon0, lat0, sx, sy):
    """bilinear sample at lon/lat arrays"""
    def s(lon, lat):
        fx = (np.asarray(lon) - lon0) / sx - 0.5; fy = (lat0 - np.asarray(lat)) / sy - 0.5
        x0 = np.clip(np.floor(fx).astype(int), 0, a.shape[1] - 2); y0 = np.clip(np.floor(fy).astype(int), 0, a.shape[0] - 2)
        tx = np.clip(fx - x0, 0, 1); ty = np.clip(fy - y0, 0, 1)
        return (a[y0, x0] * (1 - tx) * (1 - ty) + a[y0, x0 + 1] * tx * (1 - ty) + a[y0 + 1, x0] * (1 - tx) * ty + a[y0 + 1, x0 + 1] * tx * ty)
    return s

# inverse of world(): world x,z -> lon/lat (to sample the rasters at tile grid points)
_inv = Transformer.from_crs("EPSG:32733", "EPSG:4326", always_xy=True)
def lonlat(x, z):
    x = np.asarray(x); z = np.asarray(z)
    de = x * _c + z * _s; dn = -x * _s + z * _c
    return _inv.transform(de * K0 + E0, dn * K0 + N0)

# ---------- OSM ----------
def place_kind(t):
    a, s = t.get("amenity"), t.get("shop")
    if a == "marketplace": return "market"
    if a in ("school", "kindergarten"): return "school"
    if a in ("hospital", "clinic", "doctors"): return "health"
    if a == "place_of_worship": return "church" if t.get("religion", "christian") == "christian" else "worship_other"
    if a in ("university", "college"): return "university"
    if a == "fuel": return "fuel"
    if a == "police": return "police"
    if s or t.get("office") or a in ("bank", "restaurant", "bar", "pharmacy", "cafe", "fast_food"): return "business"
    return None

class Reader(osmium.SimpleHandler):
    def __init__(self, bb):
        super().__init__(); self.bb = bb; self.roads = []; self.blds = []; self.places = []
    def ok(self, lon, lat):
        b = self.bb; return b[0] - 0.01 <= lon <= b[2] + 0.01 and b[1] - 0.01 <= lat <= b[3] + 0.01
    def node(self, n):
        if not len(n.tags): return
        k = place_kind(n.tags)
        if k and self.ok(n.location.lon, n.location.lat): self.places.append((k, n.tags.get("name", ""), n.location.lon, n.location.lat))
    def way(self, w):
        t = w.tags; hw = t.get("highway"); b = t.get("building"); k = place_kind(t); aw = t.get("aeroway")
        if not hw and not b and not k and aw not in AEROWAY: return
        try: pts = [(n.lon, n.lat) for n in w.nodes]
        except osmium.InvalidLocationError: return
        if len(pts) < 2 or not any(self.ok(*p) for p in pts[:: max(1, len(pts) // 4)]): return
        if hw and hw in ROAD_CLASS:
            flags = (1 if t.get("oneway") in ("yes", "1", "true") else 0) | (2 if t.get("bridge") not in (None, "no") else 0) | (4 if t.get("tunnel") not in (None, "no") else 0)
            try: lanes = int(t.get("lanes", "0").split(";")[0])
            except ValueError: lanes = 0
            self.roads.append((ROAD_CLASS[hw], flags, lanes, t.get("name", ""), pts, w.id, 0.0))
        if aw in AEROWAY:
            try: wd = float(t.get("width", "0").replace("m", ""))
            except ValueError: wd = 0.0
            self.roads.append((AEROWAY[aw], 0, 0, (t.get("ref") or t.get("name") or ""), pts, w.id, wd))
        if b and len(pts) >= 4 and pts[0] == pts[-1]:
            def num(v):
                try: return float(v.replace("m", "").replace(",", ".").split(";")[0])
                except Exception: return 0.0
            self.blds.append((b, num(t.get("building:levels", "0")), num(t.get("height", "0")), pts[:-1], w.id))
        if k:
            cx = sum(p[0] for p in pts) / len(pts); cy = sum(p[1] for p in pts) / len(pts)
            self.places.append((k, t.get("name", ""), cx, cy))

# ---------- filling the gaps ----------
FILL = os.environ.get("TOSAKANA_FILL", "1") == "1"
def fill_gaps(T, cover, seed):
    """Small houses on both sides of streets, only on built-up land (WorldCover 50) and only where there is no OSM
    building and no road. Kinshasa's neighborhoods are rows of one-storey houses on parcels facing the street."""
    from shapely import STRtree
    from shapely.geometry import Polygon
    roads = [r for r in T["roads"] if not (r[1] & 8) and 4 <= r[0] <= 7]
    if not roads: return []
    rng = np.random.default_rng(seed)
    # where OSM is already well mapped (> 2,500 buildings per km2 of built-up land) nothing is added
    built_km2 = (cover == 50).sum() * (TILE / CN) ** 2 / 1e6
    if built_km2 < 0.005 or len(T["blds"]) / built_km2 > 2500: return []
    blocked = [Polygon(b[3]).buffer(4.0) for b in T["blds"] if len(b[3]) >= 3]
    blocked += [LineString(r[5]).buffer(r[3] / 2 + 1.5) for r in T["roads"] if not (r[1] & 8) and len(r[5]) >= 2]
    blocked = [g for g in blocked if g.is_valid and not g.is_empty]
    tree = STRtree(blocked) if blocked else None
    made, out = [], []
    for cls, flags, lanes, width, nm, c in roads:
        line = LineString(c)
        d = rng.uniform(0, 6)
        while d < line.length:
            p = np.array(line.interpolate(d).coords[0]); q = np.array(line.interpolate(min(d + 1, line.length)).coords[0])
            a = q - p; n_ = np.linalg.norm(a)
            if n_ < 1e-6: break
            a /= n_; side_v = np.array([-a[1], a[0]])
            w = rng.uniform(7, 10.5); dep = rng.uniform(8, 12)
            for sd in (1, -1):
                cen = p + side_v * sd * (width / 2 + 3.0 + dep / 2)
                if not (2 < cen[0] < TILE - 2 and 2 < cen[1] < TILE - 2): continue
                ci, cj = int(cen[0] / TILE * CN), int(cen[1] / TILE * CN)
                if cover[min(cj, CN - 1), min(ci, CN - 1)] != 50: continue
                corners = [cen + a * u * w / 2 + side_v * v * dep / 2 for u, v in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
                poly = Polygon(corners)
                if tree is not None and len(tree.query(poly, predicate="intersects")): continue
                if any(poly.intersects(m) for m in made[-40:]): continue
                made.append(poly)
                lev = 1 if rng.random() < 0.85 else 2
                pts = np.array(corners if Polygon(corners).exterior.is_ccw else corners[::-1])
                out.append((GENERATED, lev, lev * 3.1 + 0.4, pts))
            d += w + rng.uniform(0.8, 3.0)
    return out

def read_water(pbf, bb):
    """water areas (natural=water, waterway=riverbank, landuse=reservoir) as shapely polygons in world meters"""
    from shapely.geometry import shape as _shape
    from shapely.ops import transform as _tr
    geo = osmium.geom.GeoJSONFactory(); out = []
    fp = osmium.FileProcessor(pbf).with_areas(osmium.filter.TagFilter(("natural", "water"), ("waterway", "riverbank"), ("landuse", "reservoir")))
    for o in fp:
        if not o.is_area(): continue
        t = o.tags
        if not (t.get("natural") == "water" or t.get("waterway") == "riverbank" or t.get("landuse") == "reservoir"): continue
        try: g = _shape(json.loads(geo.create_multipolygon(o)))
        except Exception: continue
        x0, y0, x1, y1 = g.bounds
        if x1 < bb[0] or x0 > bb[2] or y1 < bb[1] or y0 > bb[3]: continue
        g = _tr(lambda x, y: world(np.asarray(x), np.asarray(y)), g)
        if not g.is_valid: g = g.buffer(0)
        out.append(g)
    return out

# ---------- main ----------
def main(pbf, demdir, wc, out, region="core"):
    t0 = time.time()
    R = REGIONS[region]
    area_poly = None
    if "box" in R:
        bb = R["box"]
    else:
        from shapely.geometry import shape as _shape
        from shapely.ops import transform as _tr
        bfile = os.environ.get("TOSAKANA_BOUNDARIES", os.path.expanduser("~/Tosakana_Data/work/boundaries.geojson"))
        prov = [f for f in json.load(open(bfile))["features"] if f["properties"]["admin_level"] == "4" and f["properties"]["name"] == "Kinshasa"][0]
        P = _shape(prov["geometry"])
        def km2(g): return _tr(lambda x, y: tuple(np.asarray(v) for v in _utm.transform(x, y)), g).area / 1e6
        if R["province_km2"]:
            lo, hi = P.bounds[0], P.bounds[2]
            for _ in range(40):   # find the meridian that leaves the wanted area to its west
                mid = (lo + hi) / 2
                if km2(P.intersection(sbox(P.bounds[0] - 1, P.bounds[1] - 1, mid, P.bounds[3] + 1))) < R["province_km2"]: lo = mid
                else: hi = mid
            P = P.intersection(sbox(P.bounds[0] - 1, P.bounds[1] - 1, hi, P.bounds[3] + 1))
            print(f"region {region}: province west of lon {hi:.4f} = {km2(P):.1f} km2", flush=True)
        area_poly = P
        bb = P.bounds
    outdir = os.path.join(out, region); os.makedirs(outdir, exist_ok=True)
    for f in glob.glob(os.path.join(outdir, "t_*.bin")): os.remove(f)

    # accuracy check: the new frame vs the hand-built Gombe projection, inside Gombe
    lons = np.random.default_rng(1).uniform(BAKED[0], BAKED[2], 2000); lats = np.random.default_rng(2).uniform(BAKED[1], BAKED[3], 2000)
    wx, wz = world(lons, lats); gx, gz = gombe_local(lons, lats)
    seam_err = np.hypot(wx - gx, wz - gz)
    # scale check: 50 random pairs across the region, geodesic distance vs in-game distance
    from pyproj import Geod
    g = Geod(ellps="WGS84"); r = np.random.default_rng(3)
    a = r.uniform([bb[0], bb[1]], [bb[2], bb[3]], (50, 2)); b2 = r.uniform([bb[0], bb[1]], [bb[2], bb[3]], (50, 2))
    _, _, geod = g.inv(a[:, 0], a[:, 1], b2[:, 0], b2[:, 1])
    ax, az = world(a[:, 0], a[:, 1]); bx, bz = world(b2[:, 0], b2[:, 1])
    scale_err = np.abs(np.hypot(ax - bx, az - bz) - geod) / geod * 100

    # rasters
    dems = [read_geotiff(f) for f in sorted(glob.glob(os.path.join(demdir, "*.tif")))]
    dem = mosaic(dems, bb)
    dem = (opening_and_blur(dem[0].astype(np.float32)),) + dem[1:]
    hs = sampler(*dem)
    lc = cut(*read_geotiff(wc), bb)
    # Gombe's ground height (the hand-built world is flat at y = 0 there)
    gl, gt = np.meshgrid(np.linspace(BAKED[0], BAKED[2], 40), np.linspace(BAKED[1], BAKED[3], 40))
    H0 = float(np.median(hs(gl.ravel(), gt.ravel())))
    bx0, bz0 = world(BAKED[0], BAKED[1]); bx1, bz1 = world(BAKED[2], BAKED[3])
    baked_world = (min(bx0, bx1) + 60, min(bz0, bz1) + 60, max(bx0, bx1) - 60, max(bz0, bz1) - 60)   # GombeBuilder insets 60 m

    def baked_dist(x, z):
        dx = np.maximum(0, np.maximum(baked_world[0] - x, x - baked_world[2])); dz = np.maximum(0, np.maximum(baked_world[1] - z, z - baked_world[3]))
        return np.hypot(dx, dz)

    # OSM
    rd = Reader(bb); rd.apply_file(pbf, locations=True, idx="flex_mem")
    water = read_water(pbf, bb)
    from shapely import STRtree as _STR
    water_tree = _STR(water) if water else None
    print(f"water: {len(water)} areas, {sum(w.area for w in water) / 1e6:.1f} km2", flush=True)
    print(f"read {len(rd.roads)} roads, {len(rd.blds)} buildings, {len(rd.places)} places in {time.time() - t0:.0f}s", flush=True)

    x0, z0 = world(bb[0], bb[1]); x1, z1 = world(bb[2], bb[3])
    ix0, iz0, ix1, iz1 = int(math.floor(min(x0, x1) / TILE)), int(math.floor(min(z0, z1) / TILE)), int(math.floor(max(x0, x1) / TILE)), int(math.floor(max(z0, z1) / TILE))
    tiles = collections.defaultdict(lambda: {"roads": [], "blds": [], "places": []})
    names = {}
    def nid(n):
        if not n: return -1
        if n not in names: names[n] = len(names)
        return names[n]
    def inside_baked(x, z): return baked_dist(np.asarray(x), np.asarray(z)) <= 0

    stats = collections.Counter(); road_km = collections.Counter(); street_names = set(); skipped_baked = collections.Counter()
    for cls, flags, lanes, name, pts, wid, wd in rd.roads:
        lon = np.array([p[0] for p in pts]); lat = np.array([p[1] for p in pts]); x, z = world(lon, lat)
        line = LineString(np.column_stack([x, z]))
        bxs = range(int(math.floor(line.bounds[0] / TILE)), int(math.floor(line.bounds[2] / TILE)) + 1)
        bzs = range(int(math.floor(line.bounds[1] / TILE)), int(math.floor(line.bounds[3] / TILE)) + 1)
        for ix in bxs:
            if ix < ix0 or ix > ix1: continue
            for iz in bzs:
                if iz < iz0 or iz > iz1: continue
                piece = shapely.clip_by_rect(line, ix * TILE, iz * TILE, (ix + 1) * TILE, (iz + 1) * TILE)
                if piece.is_empty: continue
                for part in getattr(piece, "geoms", [piece]):
                    if part.geom_type != "LineString" or part.length < 0.01: continue   # (keep tiny corner pieces: roads must continue across tiles)
                    c = np.array(part.coords)
                    if inside_baked(c[:, 0], c[:, 1]).all():
                        # hand-built Gombe draws its own roads: keep only the name (flag 8 = not drawn) for the street labels
                        skipped_baked["road_km"] += part.length / 1000
                        if name and cls <= 7: tiles[(ix, iz)]["roads"].append((cls, flags | 8, lanes, ROAD_WIDTH[cls], nid(name), c - [ix * TILE, iz * TILE]))
                        continue
                    tiles[(ix, iz)]["roads"].append((cls, flags, lanes, wd if wd > 0 else ROAD_WIDTH[cls], nid(name), c - [ix * TILE, iz * TILE]))
                    road_km[cls] += part.length / 1000
                    if name and cls <= 7: street_names.add(name)
    for b, lev, hgt, pts, wid in rd.blds:
        lon = np.array([p[0] for p in pts]); lat = np.array([p[1] for p in pts]); x, z = world(lon, lat)
        cx, cz = x.mean(), z.mean()
        if inside_baked(cx, cz): skipped_baked["buildings"] += 1; continue
        ix, iz = int(math.floor(cx / TILE)), int(math.floor(cz / TILE))
        if ix < ix0 or ix > ix1 or iz < iz0 or iz > iz1: continue
        area = abs(0.5 * np.sum(x * np.roll(z, -1) - np.roll(x, -1) * z))
        if area < 6: continue
        rnd = (wid * 2654435761) % 1000 / 1000.0
        levels = int(lev) if lev > 0 else (1 if area < 160 else 1 + int(rnd * (2 if area < 600 else 4)))
        height = hgt if hgt > 0 else levels * 3.2 + 0.6
        tiles[(ix, iz)]["blds"].append((BKIND.get(b, 0), min(levels, 255), height, np.column_stack([x - ix * TILE, z - iz * TILE])))
        stats["buildings"] += 1
    for k, name, lon, lat in rd.places:
        x, z = world(lon, lat); x = float(x); z = float(z)
        if inside_baked(x, z): continue
        ix, iz = int(math.floor(x / TILE)), int(math.floor(z / TILE))
        if ix0 <= ix <= ix1 and iz0 <= iz <= iz1:
            tiles[(ix, iz)]["places"].append((PLACE[k], nid(name), x - ix * TILE, z - iz * TILE)); stats["places_" + k] += 1

    # write every tile of the region box (terrain everywhere, even where the map has nothing)
    namelist = sorted(names, key=names.get)
    manifest = {"region": region, "tileSize": TILE, "heightN": HN, "coverN": CN, "hBase": HBASE, "groundRef": H0,
                "origin": [LAT0, LON0], "frame": {"utm": "EPSG:32733", "k0": K0, "convergenceDeg": math.degrees(GAMMA)},
                "baked": list(baked_world), "tiles": []}
    total_bytes = 0
    poly_w = None
    if area_poly is not None:
        from shapely.ops import transform as _tr
        poly_w = _tr(lambda x, y: world(np.asarray(x), np.asarray(y)), area_poly)
        shapely.prepare(poly_w)
    for ix in range(ix0, ix1 + 1):
        for iz in range(iz0, iz1 + 1):
            if poly_w is not None and not poly_w.intersects(sbox(ix * TILE, iz * TILE, (ix + 1) * TILE, (iz + 1) * TILE)):
                tiles.pop((ix, iz), None); continue
            T = tiles.get((ix, iz), {"roads": [], "blds": [], "places": []})
            gx = ix * TILE + np.arange(HN) * (TILE / (HN - 1)); gz = iz * TILE + np.arange(HN) * (TILE / (HN - 1))
            GX, GZ = np.meshgrid(gx, gz)
            lo, la = lonlat(GX.ravel(), GZ.ravel())
            h = hs(lo, la)
            # the ground is shown relative to Gombe's ground (y = 0 there); near the hand-built area it eases to 0
            d = baked_dist(GX.ravel(), GZ.ravel()); blend = np.clip(d / 800.0, 0, 1); blend = blend * blend * (3 - 2 * blend)
            y = (h - H0) * blend
            y[d <= 0] = -3.0                                    # under the hand-built ground: hidden
            wtris = []
            if water_tree is not None:
                tb = sbox(ix * TILE, iz * TILE, (ix + 1) * TILE, (iz + 1) * TILE)
                for wi in water_tree.query(tb, predicate="intersects"):
                    piece = water[wi].intersection(tb)
                    if piece.is_empty or piece.area < 20: continue
                    # the water level: the low end of the ground along its banks (the DEM is flat on water)
                    gy = y.reshape(HN, HN)
                    inside = shapely.contains_xy(piece, GX.ravel(), GZ.ravel())
                    lvl = float(np.percentile(y[inside], 15)) if inside.any() else float(np.min(y))
                    y[inside] -= 1.5                               # the ground goes under the water surface
                    for tri in shapely.get_parts(shapely.constrained_delaunay_triangles(piece)):
                        cc = np.array(tri.exterior.coords)[:3]
                        if inside_baked(cc[:, 0].mean(), cc[:, 1].mean()): continue   # hand-built Gombe has its own river
                        wtris.append((lvl, cc - [ix * TILE, iz * TILE]))
                stats["water_triangles"] += len(wtris)
            hcm = np.clip((y + (H0 - HBASE)) * 100, 0, 65535).astype("<u2")
            cx = ix * TILE + (np.arange(CN) + 0.5) * (TILE / CN); cz = iz * TILE + (np.arange(CN) + 0.5) * (TILE / CN)
            CX, CZ = np.meshgrid(cx, cz); lo, la = lonlat(CX.ravel(), CZ.ravel())
            la_, lon0, lat0, sx, sy = lc
            ci = np.clip(((lon0 - 0) * 0 + (np.asarray(lo) - lon0) / sx).astype(int), 0, la_.shape[1] - 1)
            ri = np.clip(((lat0 - np.asarray(la)) / sy).astype(int), 0, la_.shape[0] - 1)
            cover = la_[ri, ci].astype("u1")
            gen = fill_gaps(T, cover.reshape(CN, CN), (ix * 7919 + iz * 104729) & 0xFFFFFFF) if FILL else []
            T["blds"].extend(gen); stats["generated"] += len(gen)
            used = sorted({r[4] for r in T["roads"] if r[4] >= 0} | {p[1] for p in T["places"] if p[1] >= 0})
            local = {n: i for i, n in enumerate(used)}
            buf = bytearray(b"TKW1") + struct.pack("<HiifH", 2, ix, iz, TILE, HN) + hcm.tobytes() + struct.pack("<H", CN) + cover.tobytes()
            buf += struct.pack("<I", len(T["roads"]))
            for cls, flags, lanes, width, nm, c in T["roads"]:
                buf += struct.pack("<BBBfiH", cls, flags, min(lanes, 255), width, local.get(nm, -1), len(c)) + c.astype("<f4").tobytes()
            buf += struct.pack("<I", len(T["blds"]))
            for kind, lev, hgt, c in T["blds"]:
                buf += struct.pack("<BBfH", kind, lev, hgt, len(c)) + c.astype("<f4").tobytes()
            buf += struct.pack("<I", len(T["places"]))
            for k, nm, x, z in T["places"]:
                buf += struct.pack("<Bi ff".replace(" ", ""), k, local.get(nm, -1), x, z)
            buf += struct.pack("<I", len(used))
            for n in used:
                e = namelist[n].encode("utf-8")[:65535]; buf += struct.pack("<H", len(e)) + e
            buf += struct.pack("<I", len(wtris))                    # water: level, then 3 corners (x, z)
            for lvl, c in wtris: buf += struct.pack("<f", lvl) + c.astype("<f4").tobytes()
            name = f"t_{ix}_{iz}.bin"
            with open(os.path.join(outdir, name), "wb") as fh: fh.write(buf)
            total_bytes += len(buf)
            manifest["tiles"].append([ix, iz, len(T["roads"]), len(T["blds"])])
    w_ = (ix1 - ix0 + 1) * TILE; h_ = (iz1 - iz0 + 1) * TILE
    # counts only for what was written (tiles outside the region polygon were dropped)
    if poly_w is not None:
        road_km.clear(); street_names.clear(); stats["buildings"] = 0
        for T in tiles.values():
            for cls, flags, lanes, width, nm, c in T["roads"]:
                if flags & 8: continue
                road_km[cls] += float(np.sum(np.hypot(np.diff(c[:, 0]), np.diff(c[:, 1])))) / 1000
                if nm >= 0 and cls <= 7: street_names.add(nm)
            stats["buildings"] += sum(1 for b in T["blds"] if b[0] != GENERATED)
    report = {
        "region": region, "box_lonlat": bb, "tiles": len(manifest["tiles"]), "tile_grid": [ix1 - ix0 + 1, iz1 - iz0 + 1],
        "size_km": [round(w_ / 1000, 2), round(h_ / 1000, 2)], "area_km2": round(len(manifest["tiles"]) * TILE * TILE / 1e6, 1),
        "region_polygon_km2": round(poly_w.area / 1e6, 1) if poly_w is not None else None,
        "road_km_by_class": {str(k): round(v, 1) for k, v in sorted(road_km.items())}, "road_km_total": round(sum(road_km.values()), 1),
        "road_km_drivable": round(sum(v for k, v in road_km.items() if k <= 8), 1),
        "street_names": len(street_names), "buildings": stats["buildings"], "generated_houses": stats["generated"], "water_triangles": stats["water_triangles"], "water_km2": round(sum(w.area for w in water) / 1e6, 1) if water else 0,
        "places": {k[7:]: v for k, v in stats.items() if k.startswith("places_")},
        "left_to_hand_built_gombe": {k: round(v, 1) for k, v in skipped_baked.items()},
        "ground_ref_m": round(H0, 1), "files_mb": round(total_bytes / 1e6, 1),
        "accuracy": {"old_gombe_projection_offset_m": {"mean": round(float(seam_err.mean()), 4), "max": round(float(seam_err.max()), 4)},
                     "scale_error_pct": {"mean": round(float(scale_err.mean()), 4), "max": round(float(scale_err.max()), 4)},
                     "utm_k0": K0, "convergence_deg": round(math.degrees(GAMMA), 5)},
        "seconds": round(time.time() - t0, 1),
    }
    # control points: the game's C# WorldFrame must give the same x, z (checked by an edit-mode test)
    cp = np.random.default_rng(7).uniform([bb[0], bb[1]], [bb[2], bb[3]], (20, 2))
    cx_, cz_ = world(cp[:, 0], cp[:, 1])
    manifest["controlPoints"] = [[float(la), float(lo), float(x), float(z)] for (lo, la), x, z in zip(cp, cx_, cz_)]
    manifest["report"] = report
    try:
        from shapely.geometry import shape as _shape
        from shapely.ops import transform as _tr
        bfile = os.environ.get("TOSAKANA_BOUNDARIES", os.path.expanduser("~/Tosakana_Data/work/boundaries.geojson"))
        cm = []
        for f in json.load(open(bfile))["features"]:
            pr = f["properties"]
            if pr["admin_level"] != "7": continue
            g = _tr(lambda x, y: world(np.asarray(x), np.asarray(y)), _shape(f["geometry"])).simplify(15.0)
            rings = [list(map(lambda q: [round(q[0], 1), round(q[1], 1)], poly.exterior.coords)) for poly in getattr(g, "geoms", [g])]
            cm.append({"name": pr["name"], "rings": rings})
        json.dump(cm, open(os.path.join(outdir, "communes.json"), "w"), ensure_ascii=False)
        print(f"communes.json: {len(cm)} communes", flush=True)
    except FileNotFoundError:
        print("no boundaries.geojson: no commune labels", flush=True)
    json.dump(manifest, open(os.path.join(outdir, "manifest.json"), "w"), ensure_ascii=False)
    print(json.dumps(report, ensure_ascii=False, indent=1))

if __name__ == "__main__":
    main(*sys.argv[1:])
