"""Step 1 of the TOSAKANA world pipeline: find Kinshasa's province and commune boundaries in OpenStreetMap.
Writes boundaries.geojson (WGS84) and prints each area with its size in km2 (computed in UTM 33S).
Usage: python boundaries.py <osm.pbf> <out dir>"""
import json, sys
import osmium
from shapely.geometry import shape, mapping
from shapely.ops import transform
from pyproj import Transformer

BBOX = (14.9, -5.4, 16.8, -3.7)   # lon/lat box around the city-province (with margin)
to_utm = Transformer.from_crs("EPSG:4326", "EPSG:32733", always_xy=True).transform

def main(pbf, out):
    geo = osmium.geom.GeoJSONFactory()
    found = []
    fp = osmium.FileProcessor(pbf).with_areas(osmium.filter.TagFilter(("boundary", "administrative")))
    for o in fp:
        if not o.is_area(): continue
        t = o.tags
        if t.get("boundary") != "administrative": continue
        try:
            g = shape(json.loads(geo.create_multipolygon(o)))
        except Exception:
            continue
        x0, y0, x1, y1 = g.bounds
        if x1 < BBOX[0] or x0 > BBOX[2] or y1 < BBOX[1] or y0 > BBOX[3]: continue
        km2 = transform(to_utm, g).area / 1e6
        found.append({"type": "Feature", "geometry": mapping(g), "properties": {
            "name": t.get("name", ""), "admin_level": t.get("admin_level", ""), "km2": round(km2, 1),
            "osm": ("r" if o.from_way() is False else "w") + str(o.orig_id())}})
    found.sort(key=lambda f: (f["properties"]["admin_level"], f["properties"]["name"]))
    json.dump({"type": "FeatureCollection", "features": found}, open(f"{out}/boundaries.geojson", "w"))
    for f in found:
        p = f["properties"]
        print(f'{p["admin_level"]:>3}  {p["km2"]:>9.1f} km2  {p["name"]}  ({p["osm"]})')

if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
