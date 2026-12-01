"""Checks for the world pipeline. Run: ~/Tosakana_Data/venv/bin/python tools/world/test_pipeline.py [tiles dir]"""
import math, os, struct, sys, glob, json
import numpy as np
sys.path.insert(0, os.path.dirname(__file__))
import tiler
from pyproj import Geod

fails = 0
def check(name, ok, detail=""):
    global fails
    print(("PASS " if ok else "FAIL ") + name + (" - " + detail if detail else ""))
    if not ok: fails += 1

# 1. the origin is (0, 0); true north is +z, east is +x
x, z = tiler.world(tiler.LON0, tiler.LAT0); check("origin at 0,0", abs(x) < 1e-6 and abs(z) < 1e-6, f"{x:.2e}, {z:.2e}")
x, z = tiler.world(tiler.LON0, tiler.LAT0 + 0.1); check("north is +z", abs(x) < 0.2 and z > 11000, f"x={x:.3f} m after 11 km north")
x, z = tiler.world(tiler.LON0 + 0.1, tiler.LAT0); check("east is +x", x > 11000 and abs(z) < 1.0, f"z={z:.3f} m after 11 km east (parallel curvature)")
# 2. round trip
r = np.random.default_rng(5); pts = r.uniform([13.4, -5.9], [16.6, -3.9], (500, 2))
x, z = tiler.world(pts[:, 0], pts[:, 1]); lo, la = tiler.lonlat(x, z)
err = np.max(np.hypot((np.asarray(lo) - pts[:, 0]) * 111000, (np.asarray(la) - pts[:, 1]) * 110574))
check("round trip lon/lat -> world -> lon/lat", err < 0.001, f"worst {err * 1000:.4f} mm (Kinshasa to Matadi)")
# 3. scale: in-game distance vs geodesic (to Matadi, 13.45 E)
g = Geod(ellps="WGS84"); a = r.uniform([13.4, -5.9], [16.6, -3.9], (300, 2)); b = r.uniform([13.4, -5.9], [16.6, -3.9], (300, 2))
_, _, d = g.inv(a[:, 0], a[:, 1], b[:, 0], b[:, 1])
ax, az = tiler.world(a[:, 0], a[:, 1]); bx, bz = tiler.world(b[:, 0], b[:, 1])
e = np.abs(np.hypot(ax - bx, az - bz) - d) / d * 100
check("scale error < 0.1 % (Kinshasa province)", e[(a[:, 0] > 15.0) & (b[:, 0] > 15.0)].max() < 0.1, f"worst {e[(a[:, 0] > 15.0) & (b[:, 0] > 15.0)].max():.4f} %")
check("scale error < 0.5 % (out to Matadi)", e.max() < 0.5, f"worst {e.max():.4f} %")
# 4. tiles read back
tdir = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "../../Assets/StreamingAssets/World/core")
files = sorted(glob.glob(os.path.join(tdir, "t_*.bin")))
check("tiles exist", len(files) > 0, f"{len(files)} in {tdir}")
bad = 0
for f in files[:: max(1, len(files) // 200)]:
    b_ = open(f, "rb").read()
    if b_[:4] != b"TKW1": bad += 1; continue
    ver, ix, iz, size, hn = struct.unpack_from("<HiifH", b_, 4)
    if f"t_{ix}_{iz}.bin" != os.path.basename(f) or size != 512.0 or hn != tiler.HN: bad += 1
check("tile headers match their names", bad == 0, f"{bad} bad of {len(files[:: max(1, len(files) // 200)])} checked")
m = json.load(open(os.path.join(tdir, "manifest.json")))
check("manifest lists every tile", len(m["tiles"]) == len(files), f'{len(m["tiles"])} listed, {len(files)} files')
print(f"\n{fails} failed")
sys.exit(1 if fails else 0)
