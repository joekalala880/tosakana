"""Find Kinshasa's recognizable landmarks in the OpenStreetMap file and write their real positions and footprints.

Usage: python landmarks.py <osm.pbf> <out.json>
Reads only; changes nothing in the map. Each landmark gets: OSM id, tags, centre (lat/lon and game metres),
footprint size and main direction, height / levels when mapped, and the outline (game metres) for building it.
Landmarks the game models by hand must sit on these footprints (Docs/V20_LANDMARKS.md).
"""
import json, math, re, sys, time
import osmium
sys.path.insert(0, __file__.rsplit("/", 1)[0])
from tiler import world   # the same projection as the world tiles

# Kinshasa (the 4,250 km2 game region, with margin)
BB = (15.05, -4.75, 15.75, -4.15)   # lon min, lat min, lon max, lat max

# name patterns (case-insensitive) and optional required tag; first match wins
WANT = [
    ("Stade des Martyrs", r"stade des martyrs", None),
    ("Palais du Peuple", r"palais du peuple|cit[ée] de la voix du peuple", None),
    ("Centre Financier", r"centre financier", None),
    ("Echangeur de Limete", r"[ée]changeur|tour de l.?[ée]changeur|monument lumumba", None),
    ("Aeroport de N'djili", r"n.?djili", "aeroway"),
    ("Gare Centrale", r"gare de l.?est|gare centrale", None),
    ("Cathedrale Notre-Dame du Congo", r"cath[ée]drale notre.dame du congo", None),
    ("Tour RTNC", r"tour rtnc|\brtnc\b", None),
    ("Palais de la Nation", r"palais de la nation", None),
    ("Banque Centrale du Congo", r"banque centrale du congo", "building"),
    ("Musee National", r"mus[ée]e national", None),
    ("Hotel de Ville", r"h[ôo]tel de ville de kinshasa", None),
    ("Marche Central (Grand Marche)", r"march[ée] central|grand march[ée]", None),
    ("Marche de la Liberte", r"march[ée] de la libert", None),
    ("Mausolee Kabila", r"mausol[ée]e", None),
    ("Rond-point Victoire", r"rond.?point victoire|place de la victoire", None),
    ("Stade Tata Raphael", r"tata rapha", None),
    ("Universite de Kinshasa (UNIKIN)", r"universit[ée] de kinshasa", None),
    ("Beach Ngobila", r"ngobila", None),
    ("Boulevard Triomphal", r"boulevard triomphal", "highway"),
    ("Pont Matete / Pont Kasa-Vubu", r"^pont ", "bridge"),
    ("Cite de l'OUA", r"cit[ée] de l.?o\.?u\.?a", None),
    ("Mont Ngaliema", r"mont ngaliema", None),
    ("Rond-point Ngaba", r"rond.?point ngaba", None),
    ("Kintambo Magasin", r"kintambo.?magasin", None),
]
PATS = [(label, re.compile(p, re.I), need) for label, p, need in WANT]


def inside(lon, lat):
    return BB[0] <= lon <= BB[2] and BB[1] <= lat <= BB[3]


def describe(label, otype, oid, tags, pts):
    lon = sum(p[0] for p in pts) / len(pts); lat = sum(p[1] for p in pts) / len(pts)
    x, z = world(lon, lat)
    d = {"landmark": label, "osm": f"{otype}/{oid}", "name": tags.get("name"), "lat": round(lat, 6), "lon": round(lon, 6),
         "x": round(float(x), 1), "z": round(float(z), 1),
         "tags": {k: v for k, v in tags.items() if k in ("building", "leisure", "amenity", "aeroway", "tourism", "historic", "man_made",
                                                          "highway", "bridge", "height", "building:levels", "wikidata", "wikipedia", "description")}}
    if len(pts) > 2:
        xy = [tuple(float(v) for v in world(p[0], p[1])) for p in pts]
        xs = [p[0] for p in xy]; zs = [p[1] for p in xy]
        d["size_m"] = [round(max(xs) - min(xs)), round(max(zs) - min(zs))]
        i = max(range(len(xy) - 1), key=lambda i: math.dist(xy[i], xy[i + 1]))
        d["main_direction_deg"] = round(math.degrees(math.atan2(xy[i + 1][1] - xy[i][1], xy[i + 1][0] - xy[i][0])) % 180, 1)
        d["outline"] = [[round(a, 1), round(b, 1)] for a, b in xy[:400]]
    return d


class H(osmium.SimpleHandler):
    def __init__(self):
        super().__init__(); self.found = []

    def match(self, tags):
        n = tags.get("name", "") + " | " + tags.get("name:fr", "") + " | " + tags.get("alt_name", "")
        for label, p, need in PATS:
            if p.search(n) and (need is None or need in tags):
                return label
        return None

    def node(self, n):
        if "name" not in n.tags or not n.location.valid() or not inside(n.location.lon, n.location.lat): return
        t = dict(n.tags); lab = self.match(t)
        if lab: self.found.append(describe(lab, "node", n.id, t, [(n.location.lon, n.location.lat)]))

    def way(self, w):
        if "name" not in w.tags: return
        t = dict(w.tags); lab = self.match(t)
        if not lab: return
        try: pts = [(nd.lon, nd.lat) for nd in w.nodes]
        except osmium.InvalidLocationError: return
        if pts and inside(*pts[0]): self.found.append(describe(lab, "way", w.id, t, pts))

    def area(self, a):   # multipolygon relations (stadiums, airports...)
        if not a.from_way() and "name" in a.tags:
            t = dict(a.tags); lab = self.match(t)
            if not lab: return
            pts = [(n.lon, n.lat) for ring in a.outer_rings() for n in ring]
            if pts and inside(*pts[0]): self.found.append(describe(lab, "relation", a.orig_id(), t, pts))


def main(pbf, out):
    t0 = time.time(); h = H()
    h.apply_file(pbf, locations=True, idx="flex_mem")
    found = h.found
    # the biggest feature per landmark first (the stadium bowl before a bus stop named after it)
    found.sort(key=lambda d: (d["landmark"], -(d.get("size_m", [0, 0])[0] * d.get("size_m", [0, 0])[1])))
    json.dump({"source": pbf.rsplit("/", 1)[-1], "bbox": BB, "landmarks": found}, open(out, "w"), ensure_ascii=False, indent=1)
    have = sorted({d["landmark"] for d in found}); miss = [l for l, _, _ in WANT if l not in have]
    print(f"{len(found)} features for {len(have)} of {len(WANT)} landmarks in {time.time() - t0:.0f} s")
    for d in found:
        print(f"  {d['landmark'][:28]:28} {d['osm']:18} {str(d.get('name'))[:40]:40} {d.get('size_m', '')} {d['tags'].get('height', '')}")
    print("not found:", ", ".join(miss) or "none")


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
