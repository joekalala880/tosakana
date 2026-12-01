"""Step 2 of the TOSAKANA world pipeline: what OpenStreetMap, Copernicus DEM and ESA WorldCover hold for each commune.
Roads (km by class, named / unnamed, unique street names), buildings, places (markets, schools, hospitals, churches,
universities, businesses), elevation range, built-up / forest / cropland area, buildings per km2 of built-up land.
Usage: python province_report.py <osm.pbf> <boundaries.geojson> <dem dir> <worldcover.tif> <out dir>"""
import json, sys, glob, math, collections
import numpy as np
import osmium, shapely, tifffile
from shapely.geometry import shape
from shapely.ops import transform
from pyproj import Transformer

T = Transformer.from_crs("EPSG:4326", "EPSG:32733", always_xy=True)
DRIVE = {"motorway", "motorway_link", "trunk", "trunk_link", "primary", "primary_link", "secondary", "secondary_link",
         "tertiary", "tertiary_link", "residential", "unclassified", "living_street", "service", "road", "track"}
def poi_kind(t):
    a, s = t.get("amenity"), t.get("shop")
    if a == "marketplace": return "market"
    if a in ("school", "kindergarten"): return "school"
    if a in ("hospital", "clinic", "doctors"): return "health"
    if a == "place_of_worship": return "church" if t.get("religion", "christian") == "christian" else "worship_other"
    if a in ("university", "college"): return "university"
    if s or t.get("office") or a in ("bank", "restaurant", "bar", "fuel", "pharmacy", "cafe", "fast_food"): return "business"
    return None

class H(osmium.SimpleHandler):
    def __init__(self, box):
        super().__init__(); self.box = box
        self.seg = []      # (lon, lat, length m, class, named)
        self.names = []    # (lon, lat, name) per named drivable way
        self.bld = []; self.poi = []
    def inside(self, lon, lat):
        b = self.box; return b[0] <= lon <= b[2] and b[1] <= lat <= b[3]
    def node(self, n):
        k = poi_kind(n.tags) if len(n.tags) else None
        if k and self.inside(n.location.lon, n.location.lat): self.poi.append((n.location.lon, n.location.lat, k))
    def way(self, w):
        t = w.tags
        hw, b = t.get("highway"), t.get("building")
        k = poi_kind(t)
        if not hw and not b and not k: return
        try: pts = [(n.lon, n.lat) for n in w.nodes]
        except osmium.InvalidLocationError: return
        if not pts or not self.inside(*pts[0]): return
        if hw:
            lon = np.array([p[0] for p in pts]); lat = np.array([p[1] for p in pts])
            x, y = T.transform(lon, lat)
            L = np.hypot(np.diff(x), np.diff(y)); mlon = (lon[1:] + lon[:-1]) / 2; mlat = (lat[1:] + lat[:-1]) / 2
            named = "name" in t
            for i in range(len(L)): self.seg.append((mlon[i], mlat[i], L[i], hw, named))
            if named and hw in DRIVE: self.names.append((pts[len(pts) // 2][0], pts[len(pts) // 2][1], t["name"]))
        c = (sum(p[0] for p in pts) / len(pts), sum(p[1] for p in pts) / len(pts))
        if b: self.bld.append(c)
        if k: self.poi.append((c[0], c[1], k))

def raster_window(path, box):
    """Read a 1-degree (or 3-degree) GeoTIFF and cut out the box; returns array, lon0, lat0 (top-left), step."""
    with tifffile.TiffFile(path) as tf:
        page = tf.pages[0]; tags = page.tags
        sx, sy = tags["ModelPixelScaleTag"].value[:2]; tp = tags["ModelTiepointTag"].value
        lon0, lat0 = tp[3], tp[4]
        a = page.asarray()
    c0 = max(0, int((box[0] - lon0) / sx)); c1 = min(a.shape[1], int((box[2] - lon0) / sx) + 1)
    r0 = max(0, int((lat0 - box[3]) / sy)); r1 = min(a.shape[0], int((lat0 - box[1]) / sy) + 1)
    return a[r0:r1, c0:c1], lon0 + c0 * sx, lat0 - r0 * sy, sx, sy

def main(pbf, bfile, demdir, wc, out):
    feats = json.load(open(bfile))["features"]
    prov = [f for f in feats if f["properties"]["admin_level"] == "4" and f["properties"]["name"] == "Kinshasa"][0]
    communes = [f for f in feats if f["properties"]["admin_level"] == "7" and not f["properties"]["name"].startswith("Île")]
    polys = {f["properties"]["name"]: shape(f["geometry"]) for f in communes}
    pg = shape(prov["geometry"]); box = pg.bounds
    print("communes:", len(polys))
    h = H(box); h.apply_file(pbf, locations=True, idx="flex_mem")
    print(f"read: {len(h.seg)} road segments, {len(h.bld)} buildings, {len(h.poi)} places")

    def which(lon, lat):
        lon = np.asarray(lon); lat = np.asarray(lat); res = np.full(len(lon), "", dtype=object)
        for n, p in polys.items(): res[shapely.contains_xy(p, lon, lat)] = n
        return res
    R = {n: {"km2": round(transform(T.transform, p).area / 1e6, 1), "road_km": collections.Counter(), "named_km": 0.0, "unnamed_drive_km": 0.0,
             "streets": set(), "buildings": 0, "places": collections.Counter()} for n, p in polys.items()}
    seg = np.array([(s[0], s[1], s[2]) for s in h.seg]); cls = [s[3] for s in h.seg]; nm = [s[4] for s in h.seg]
    w = which(seg[:, 0], seg[:, 1])
    for i, n in enumerate(w):
        if not n: continue
        r = R[n]; r["road_km"][cls[i]] += seg[i, 2] / 1000
        if cls[i] in DRIVE:
            if nm[i]: r["named_km"] += seg[i, 2] / 1000
            else: r["unnamed_drive_km"] += seg[i, 2] / 1000
    if h.names:
        w = which([a[0] for a in h.names], [a[1] for a in h.names])
        for (lon, lat, name), n in zip(h.names, w):
            if n: R[n]["streets"].add(name)
    if h.bld:
        b = np.array(h.bld); w = which(b[:, 0], b[:, 1])
        for n in w:
            if n: R[n]["buildings"] += 1
    if h.poi:
        w = which([p[0] for p in h.poi], [p[1] for p in h.poi])
        for p, n in zip(h.poi, w):
            if n: R[n]["places"][p[2]] += 1

    # elevation (Copernicus DEM, 1 arc-second) and land cover (ESA WorldCover, 10 m)
    def raster_stats(arrays, fn):
        for n, p in polys.items():
            vals = []
            for a, lon0, lat0, sx, sy in arrays:
                b = p.bounds
                c0 = max(0, int((b[0] - lon0) / sx)); c1 = min(a.shape[1], int((b[2] - lon0) / sx) + 1)
                r0 = max(0, int((lat0 - b[3]) / sy)); r1 = min(a.shape[0], int((lat0 - b[1]) / sy) + 1)
                if c1 <= c0 or r1 <= r0: continue
                step = max(1, int(max(c1 - c0, r1 - r0) / 1500))   # sample big communes (Maluku) on a coarser grid
                sub = a[r0:r1:step, c0:c1:step]
                lons = lon0 + (np.arange(c0, c1, step)[:sub.shape[1]] + 0.5) * sx
                lats = lat0 - (np.arange(r0, r1, step)[:sub.shape[0]] + 0.5) * sy
                LON, LAT = np.meshgrid(lons, lats)
                m = shapely.contains_xy(p, LON.ravel(), LAT.ravel())
                vals.append(sub.ravel()[m])
            if vals: fn(n, np.concatenate(vals))
    dem = [raster_window(f, box) for f in sorted(glob.glob(f"{demdir}/*.tif"))]
    def demfn(n, v): R[n]["elev_m"] = [round(float(v.min()), 1), round(float(np.median(v)), 1), round(float(v.max()), 1)]
    raster_stats(dem, demfn); del dem
    wca = [raster_window(wc, box)]
    CL = {10: "tree", 20: "shrub", 30: "grass", 40: "cropland", 50: "built", 60: "bare", 80: "water", 90: "wetland"}
    def wcfn(n, v):
        tot = len(v); cnt = collections.Counter(v.tolist())
        R[n]["cover_pct"] = {CL.get(k, str(k)): round(100 * c / tot, 1) for k, c in cnt.most_common() if 100 * c / tot >= 0.5}
        R[n]["built_km2"] = round(R[n]["km2"] * cnt.get(50, 0) / tot, 1)
    raster_stats(wca, wcfn)

    rows = []
    for n in sorted(R):
        r = R[n]; total_km = sum(r["road_km"].values()); drive_km = sum(v for k, v in r["road_km"].items() if k in DRIVE)
        rows.append({"commune": n, "km2": r["km2"], "built_km2": r.get("built_km2"), "road_km_all": round(total_km, 1), "road_km_drivable": round(drive_km, 1),
                     "named_drivable_km": round(r["named_km"], 1), "unnamed_drivable_km": round(r["unnamed_drive_km"], 1),
                     "named_pct": round(100 * r["named_km"] / drive_km, 1) if drive_km else 0, "unique_streets": len(r["streets"]),
                     "buildings": r["buildings"], "buildings_per_built_km2": round(r["buildings"] / r["built_km2"]) if r.get("built_km2") else None,
                     "places": dict(r["places"]), "elev_m_min_median_max": r.get("elev_m"), "cover_pct": r.get("cover_pct"),
                     "road_km_by_class": {k: round(v, 1) for k, v in r["road_km"].most_common()}})
    allstreets = set().union(*[R[n]["streets"] for n in R])
    summary = {"province_osm_km2": round(transform(T.transform, pg).area / 1e6, 1), "communes": len(rows),
               "communes_km2_sum": round(sum(r["km2"] for r in rows), 1), "road_km_all": round(sum(r["road_km_all"] for r in rows), 1),
               "road_km_drivable": round(sum(r["road_km_drivable"] for r in rows), 1), "unique_street_names": len(allstreets),
               "buildings": sum(r["buildings"] for r in rows), "places": dict(sum((collections.Counter(r["places"]) for r in rows), collections.Counter())),
               "built_km2": round(sum(r["built_km2"] or 0 for r in rows), 1)}
    json.dump({"summary": summary, "communes": rows}, open(f"{out}/province_report.json", "w"), indent=1, ensure_ascii=False)
    print(json.dumps(summary, ensure_ascii=False))
    for r in rows:
        print(f'{r["commune"]:<14}{r["km2"]:>8}{r["built_km2"] or 0:>8}{r["road_km_drivable"]:>9}{r["named_pct"]:>6}%{r["unique_streets"]:>6}{r["buildings"]:>9}{str(r["buildings_per_built_km2"]):>7}  {r["elev_m_min_median_max"]}')

if __name__ == "__main__":
    main(*sys.argv[1:6])
