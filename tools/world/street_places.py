#!/usr/bin/env python3
"""V20 step 6: real bus stops and markets outside the hand-built Gombe area, for StreetPlaces.cs.

Reads the OpenStreetMap extract and writes one line per place, in world metres (the tiler's frame):

    stop <x> <z> <name>              highway=bus_stop, public_transport=platform/stop_position, amenity=bus_station
    market <x> <z> <radius> <name>   amenity=marketplace (a way: its centre and the radius of a circle of the same area)

Stops closer than 25 m to another stop are one stop (OSM often has the platform and the stop position).
Places inside Gombe (tiler.BAKED) are left out: Gombe already has its own stalls.

Usage: street_places.py <osm .pbf> Assets/Resources/World/StreetPlaces.txt
"""
import math, sys, osmium
sys.path.insert(0, __import__("os").path.dirname(__file__))
from tiler import world, BAKED

BOX = (15.0, -5.1, 16.6, -4.0)   # Kinshasa province, with room
def inside(lon, lat, b): return b[0] <= lon <= b[2] and b[1] <= lat <= b[3]

class H(osmium.SimpleHandler):
    def __init__(self):
        super().__init__(); self.stops = []; self.markets = []
    def node(self, n):
        t = n.tags; lon, lat = n.location.lon, n.location.lat
        if not inside(lon, lat, BOX) or inside(lon, lat, BAKED): return
        if t.get("highway") == "bus_stop" or t.get("public_transport") in ("platform", "stop_position") or t.get("amenity") == "bus_station":
            self.stops.append((lon, lat, t.get("name", "")))
        elif t.get("amenity") == "marketplace":
            self.markets.append((lon, lat, 0.0, t.get("name", "")))
    def way(self, w):
        t = w.tags
        if t.get("amenity") != "marketplace": return
        try: pts = [(n.lon, n.lat) for n in w.nodes]
        except osmium.InvalidLocationError: return
        if len(pts) < 3: return
        lon = sum(p[0] for p in pts) / len(pts); lat = sum(p[1] for p in pts) / len(pts)
        if not inside(lon, lat, BOX) or inside(lon, lat, BAKED): return
        xs, zs = world([p[0] for p in pts], [p[1] for p in pts])
        a = abs(sum(xs[i] * zs[i - 1] - xs[i - 1] * zs[i] for i in range(len(pts)))) / 2
        self.markets.append((lon, lat, math.sqrt(a / math.pi), t.get("name", "")))

h = H(); h.apply_file(sys.argv[1], locations=True, idx="flex_mem")
out, kept = [], []
for lon, lat, name in h.stops:
    x, z = world(lon, lat); x, z = float(x), float(z)
    if any((x - a) ** 2 + (z - b) ** 2 < 25 ** 2 for a, b in kept): continue
    kept.append((x, z)); out.append("stop %.1f %.1f %s" % (x, z, name.replace("\n", " ").strip()))
ms = []
for lon, lat, r, name in h.markets:
    x, z = world(lon, lat); x, z = float(x), float(z)
    if any((x - a) ** 2 + (z - b) ** 2 < 40 ** 2 for a, b, _ in ms): continue   # (a market drawn both as a point and an area)
    ms.append((x, z, r)); out.append("market %.1f %.1f %.0f %s" % (x, z, min(max(r, 15.0), 120.0), name.replace("\n", " ").strip()))
open(sys.argv[2], "w").write("\n".join(out) + "\n")
print(len(kept), "stops,", len(ms), "markets ->", sys.argv[2])
