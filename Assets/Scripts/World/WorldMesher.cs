using System.Collections.Generic;
using UnityEngine;

// Turns a WorldTile into mesh data (vertices, normals, colors, triangles) on a worker thread.
// No Unity objects are touched here; the streamer uploads the result on the main thread within a time budget.
public class WorldMesher
{
	public class Part
	{
		public List<Vector3> v = new List<Vector3>();
		public List<Vector3> n = new List<Vector3>();
		public List<Color32> c = new List<Color32>();
		public List<List<int>> sub = new List<List<int>>();
		public Part(int subMeshes) { for (int i = 0; i < subMeshes; i++) sub.Add(new List<int>()); }
		public bool Empty { get { return v.Count == 0; } }
	}

	public class Result
	{
		public WorldTile tile;
		public Part ground, roads, buildings, water;
		public Part houses;                     // V20: the boxes of the buildings a detailed house replaces near you
		public Part dress;                      // V20 step 4: balconies, canopies and roof clutter on the tall buildings (TowerDress)
		public Part blockDress;                 // V20 step 4: tanks, door slabs and balconies of the 2-4 storey blocks (no shadows)
		public List<HousePlace> housePlaces;    // V20: where those houses stand (tile space)
		public int lod;            // 0 = full, 1 = far
		public int roadCount, buildingCount;
	}

	public const int RoadAsphalt = 0, RoadDirt = 1;

	// ---------- V20: detailed Kinshasa houses on real outlines ----------
	// HouseKit fills HouseSizes (footprint of each house model: x along the model's X, y along its Z) before tiles are built;
	// while it is null nothing changes. A building gets a house when its OpenStreetMap outline is a rectangle the model
	// fits with at most -30 % / +45 % stretch: its position, size and direction stay the real ones.
	public struct HousePlace { public Vector3 pos; public float yaw; public Vector3 scale; public byte type, look; }
	public static Vector2[] HouseSizes;
	public static bool[] GlassWalls;
	// V20p: far tiles (past the near radius) drew their buildings with one call per wall paint (12 and more a tile, about a
	// hundred far tiles). With FarOneMaterial their walls go into one part with each wall's average colour in its vertices
	// (the shop paint stays), drawn with one vertex-colour material. FarTones: the average colour of each wall material.
	// Far tiles draw all walls with one material (vertex tones). A/B 2026-12-29: 3-5 ms faster in Makala and Ngaba. -farManyMaterials turns it off.
	public static bool FarOneMaterial = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-farManyMaterials") < 0;
	public static Color32[] FarTones;
	static Part OneMaterial(Part p)
	{
		Part o = new Part(1);
		List<int> into = o.sub[0];
		var map = new Dictionary<int, int>();
		for (int s = 0; s < p.sub.Count; s++)
		{
			Color32 tone = s < FarTones.Length ? FarTones[s] : new Color32(200, 190, 170, 255);
			map.Clear();
			foreach (int i in p.sub[s])
			{
				int j;
				if (!map.TryGetValue(i, out j))
				{
					j = o.v.Count; map[i] = j;
					Color32 c = p.c[i];
					o.v.Add(p.v[i]); o.n.Add(p.n[i]);
					o.c.Add(c.a == 102 ? new Color32(c.r, c.g, c.b, 255) : new Color32((byte)(tone.r * c.r / 255), (byte)(tone.g * c.g / 255), (byte)(tone.b * c.b / 255), 255));
				}
				into.Add(j);
			}
		}
		return o;
	}   // V20 step 4: which wall materials are glass towers (no balconies); set by KinshasaWorld

	static bool FitHouse(Vector2[] pts, float area, int levels, float baseY, uint hash, out HousePlace hp)
	{
		hp = new HousePlace();
		Vector2[] sizes = HouseSizes;
		if (sizes == null || pts.Length != 4 || area < 45f || area > 520f || levels > 4) return false;
		Vector2 e0 = pts[1] - pts[0], e1 = pts[2] - pts[1], e2 = pts[3] - pts[2], e3 = pts[0] - pts[3];
		float L = e0.magnitude, W = e1.magnitude;
		if (L < 4f || W < 4f) return false;
		// a rectangle: right angles and opposite sides alike
		if (Mathf.Abs(Vector2.Dot(e0 / L, e1 / W)) > 0.17f || Mathf.Abs(e2.magnitude - L) > 0.2f * L || Mathf.Abs(e3.magnitude - W) > 0.2f * W) return false;
		// which house: storeys first, then the shape (long narrow plots: the rooms-around-a-yard house)
		int want = levels >= 3 ? 3 : levels == 2 ? 2 : Mathf.Max(L, W) / Mathf.Min(L, W) >= 1.7f ? 1 : (hash % 3 == 0 ? 2 : 0);
		int[] order = { want, 0, 1, 2, 3 };
		foreach (int k in order)
		{
			if (k >= sizes.Length || sizes[k].x <= 0f) continue;
			Vector2 sA = new Vector2(L / sizes[k].x, W / sizes[k].y), sB = new Vector2(W / sizes[k].x, L / sizes[k].y);
			float bA = Mathf.Max(Mathf.Abs(Mathf.Log(sA.x)), Mathf.Abs(Mathf.Log(sA.y))), bB = Mathf.Max(Mathf.Abs(Mathf.Log(sB.x)), Mathf.Abs(Mathf.Log(sB.y)));
			bool useA = bA <= bB;
			Vector2 sc = useA ? sA : sB;
			if (sc.x < 0.7f || sc.x > 1.45f || sc.y < 0.7f || sc.y > 1.45f) continue;
			Vector2 d = (useA ? e0 / L : e1 / W);
			if ((hash & 4u) != 0) d = -d;   // (which side faces the street is not in the data: vary it)
			hp.type = (byte)k;
			hp.yaw = Mathf.Atan2(-d.y, d.x) * Mathf.Rad2Deg;
			float ys = Mathf.Clamp(Mathf.Sqrt(sc.x * sc.y), 0.85f, 1.2f);
			hp.scale = new Vector3(sc.x, ys, sc.y);
			Vector2 c = (pts[0] + pts[1] + pts[2] + pts[3]) * 0.25f;
			hp.pos = new Vector3(c.x, baseY + 0.3f, c.y);
			return true;
		}
		return false;
	}
	public readonly int wallMaterials;
	readonly float yOff;

	public WorldMesher(int wallMaterials, float yOffset) { this.wallMaterials = wallMaterials; yOff = yOffset; }

	// ESA WorldCover classes -> ground color
	static Color32 CoverColor(byte c)
	{
		switch (c)
		{
			case 10: return new Color32(48, 74, 30, 255);     // trees
			case 20: return new Color32(98, 96, 52, 255);     // shrubs
			case 30: return new Color32(112, 116, 58, 255);   // grass / savanna
			case 40: return new Color32(122, 112, 66, 255);   // farmland
			case 50: return new Color32(150, 112, 84, 255);   // built-up: red earth and dust
			case 60: return new Color32(168, 132, 96, 255);   // bare
			case 80: return new Color32(52, 70, 70, 255);     // water
			case 90: return new Color32(70, 92, 60, 255);     // wetland
			default: return new Color32(130, 110, 80, 255);
		}
	}

	public Result Build(WorldTile t, int lod)
	{
		Result r = new Result { tile = t, lod = lod };
		r.ground = Ground(t, lod == 0 ? 1 : 4);
		if (lod == 0) r.roads = Roads(t, out r.roadCount);
		r.buildings = Buildings(t, lod, out r.buildingCount, r);
		if (lod > 0 && FarOneMaterial && FarTones != null) r.buildings = OneMaterial(r.buildings);
		r.water = Water(t);
		return r;
	}

	// ---------- ground: a height grid colored by the land cover ----------
	Part Ground(WorldTile t, int stride)
	{
		Part p = new Part(1);
		int n = (t.heightN - 1) / stride + 1;
		float step = t.size / (t.heightN - 1) * stride;
		for (int z = 0; z < n; z++)
			for (int x = 0; x < n; x++)
			{
				float lx = x * step, lz = z * step;
				p.v.Add(new Vector3(lx, t.Height(lx, lz, yOff), lz));
				// the land cover blended over about 20 m, so its 10 m pixels don't show as steps
				int r0 = 0, g0 = 0, b0 = 0, k = 0;
				for (int ox = -1; ox <= 1; ox++)
					for (int oz = -1; oz <= 1; oz++)
					{
						Color32 cc = CoverColor(t.CoverAt(Mathf.Clamp(lx + ox * 9f, 0, t.size - 1), Mathf.Clamp(lz + oz * 9f, 0, t.size - 1)));
						r0 += cc.r; g0 += cc.g; b0 += cc.b; k++;
					}
				p.c.Add(new Color32((byte)(r0 / k), (byte)(g0 / k), (byte)(b0 / k), 255));
			}
		for (int z = 0; z < n; z++)
			for (int x = 0; x < n; x++)
			{
				float hl = p.v[z * n + Mathf.Max(0, x - 1)].y, hr = p.v[z * n + Mathf.Min(n - 1, x + 1)].y;
				float hd = p.v[Mathf.Max(0, z - 1) * n + x].y, hu = p.v[Mathf.Min(n - 1, z + 1) * n + x].y;
				float dx = (x > 0 && x < n - 1 ? 2 : 1) * step, dz = (z > 0 && z < n - 1 ? 2 : 1) * step;
				p.n.Add(new Vector3(-(hr - hl) / dx, 1f, -(hu - hd) / dz).normalized);
			}
		List<int> tri = p.sub[0];
		for (int z = 0; z < n - 1; z++)
			for (int x = 0; x < n - 1; x++)
			{
				int a = z * n + x;
				tri.Add(a); tri.Add(a + n); tri.Add(a + 1);
				tri.Add(a + 1); tri.Add(a + n); tri.Add(a + n + 1);
			}
		return p;
	}

	// ---------- water: flat surfaces at the river's level ----------
	Part Water(WorldTile t)
	{
		Part p = new Part(1);
		foreach (WorldTile.Water w in t.water)
		{
			int s = p.v.Count;
			p.v.Add(new Vector3(w.a.x, w.level, w.a.y)); p.v.Add(new Vector3(w.b.x, w.level, w.b.y)); p.v.Add(new Vector3(w.c.x, w.level, w.c.y));
			for (int i = 0; i < 3; i++) { p.n.Add(Vector3.up); p.c.Add(new Color32(255, 255, 255, 255)); }
			// clockwise seen from above (Unity's front face)
			float cross = (w.b.x - w.a.x) * (w.c.y - w.a.y) - (w.c.x - w.a.x) * (w.b.y - w.a.y);
			if (cross > 0) { p.sub[0].Add(s); p.sub[0].Add(s + 2); p.sub[0].Add(s + 1); }
			else { p.sub[0].Add(s); p.sub[0].Add(s + 1); p.sub[0].Add(s + 2); }
		}
		return p;
	}

	// ---------- roads: ribbons laid on the ground, cut every 6 m so they follow the hills ----------
	Part Roads(WorldTile t, out int count)
	{
		Part p = new Part(2);
		count = 0;
		foreach (WorldTile.Road r in t.roads)
		{
			if (r.pts.Length < 2 || (r.flags & 8) != 0) continue;   // 8 = only a name (hand-built Gombe draws the road)
			if (InHandBuilt(t, r.pts[0]) && InHandBuilt(t, r.pts[r.pts.Length - 1])) continue;   // (V20p: its own streets there)
			count++;
			bool dirt = (r.cls >= 8 && r.cls <= 10) || r.Unpaved;   // tracks, paths (11 runway, 12 taxiway are asphalt)
			float half = r.width * 0.5f;
			float lift = 0.14f + (10 - r.cls) * 0.006f;   // bigger roads drawn on top where they meet
			List<Vector2> pts = new List<Vector2>();
			for (int i = 0; i < r.pts.Length - 1; i++)
			{
				Vector2 a = r.pts[i], b = r.pts[i + 1];
				int cuts = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 6f));
				for (int k = 0; k < cuts; k++) pts.Add(Vector2.Lerp(a, b, k / (float)cuts));
			}
			pts.Add(r.pts[r.pts.Length - 1]);
			List<int> tri = p.sub[dirt ? RoadDirt : RoadAsphalt];
			int start = p.v.Count;
			for (int i = 0; i < pts.Count; i++)
			{
				Vector2 d = (pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized;
				Vector2 side = new Vector2(-d.y, d.x) * half;
				Vector2 L = pts[i] + side, R = pts[i] - side;
				p.v.Add(new Vector3(L.x, t.Height(L.x, L.y, yOff) + lift, L.y));
				p.v.Add(new Vector3(R.x, t.Height(R.x, R.y, yOff) + lift, R.y));
				p.n.Add(Vector3.up); p.n.Add(Vector3.up);
				p.c.Add(new Color32(0, 255, 255, 255)); p.c.Add(new Color32(255, 255, 255, 255));   // red = across the street (DirtRoad shader)
				if (i > 0)
				{
					int a = start + (i - 1) * 2;
					tri.Add(a); tri.Add(a + 2); tri.Add(a + 1);
					tri.Add(a + 1); tri.Add(a + 2); tri.Add(a + 3);
				}
			}
		}
		return p;
	}

	// ---------- buildings: real OpenStreetMap outlines pulled up to their height ----------
	// Small one-storey houses get a sloped roof (most of Kinshasa); the rest a flat roof.
	Part Buildings(WorldTile t, int lod, out int count, Result res)
	{
		Part all = new Part(wallMaterials);
		List<(Vector2[] pts, Rect box)> others = null;   // (filled when the first tall building needs it)
		Part houses = lod == 0 && HouseSizes != null ? new Part(wallMaterials) : null;
		if (houses != null) { res.houses = houses; res.housePlaces = new List<HousePlace>(); }
		count = 0;
		foreach (WorldTile.Building b in t.buildings)
		{
			int n = b.pts.Length;
			if (n < 3) continue;
			// far away: only the bigger buildings
			float area = SignedArea(b.pts);
			if (lod > 0 && Mathf.Abs(area) < 120f && b.levels <= 1) continue;
			// V20p: the hand-built Gombe reaches further (into Kintambo) than the map pipeline cut out: buildings there came out
			// twice, the streamed ones sunk under Gombe's flat ground and standing in its streets
			if (InHandBuilt(t, b.pts[0]) && InHandBuilt(t, b.pts[n / 2])) { System.Threading.Interlocked.Increment(ref SkippedInGombe); continue; }
			count++;
			Vector2[] pts = b.pts;
			if (area < 0) { pts = (Vector2[])pts.Clone(); System.Array.Reverse(pts); }   // counter-clockwise
			// V20p: on a slope the building stands at its UPHILL corner, with the foundation showing on the downhill side
			// (it stood at the lowest corner: on Selembao's hills the uphill side was buried and a roof could be level with the road)
			float lowY = float.MaxValue, highY = float.MinValue;
			foreach (Vector2 q in pts) { float h = t.Height(q.x, q.y, yOff); lowY = Mathf.Min(lowY, h); highY = Mathf.Max(highY, h); }
			float baseY = lowY - 0.3f;
			float top = highY + Mathf.Max(2.8f, b.height);
			// (V20 step 4: from whole decimetres; the float-to-uint cast it used overflowed past ~58 m and clamped on ARM, so most
			// buildings of a tile had the same number: the same paint, roof and house type side by side)
			uint hash = (uint)Mathf.RoundToInt(pts[0].x * 10f) * 73856093u ^ (uint)Mathf.RoundToInt(pts[0].y * 10f) * 19349663u;
			hash ^= hash >> 13; hash *= 0x5bd1e995u; hash ^= hash >> 15;
			// V20 step 4: the commune's look (wall paint, sloped roofs, house colours)
			int wm; float gableChance; byte houseLook; Color32 shopPaint;
			CommuneLooks.Pick(new Vector2(t.ix * t.size + pts[0].x, t.iz * t.size + pts[0].y), hash, wallMaterials, out wm, out gableChance, out houseLook, out shopPaint);
			Part p = all;
			HousePlace hp;
			if (houses != null && FitHouse(b.pts.Length == 4 ? b.pts : pts, Mathf.Abs(area), b.levels, highY - 0.3f, hash, out hp))
			{
				hp.look = houseLook;
				p = houses; res.housePlaces.Add(hp);
				// the detailed house stands on its floor at the uphill level: a plinth under it down to the lowest ground
				if (highY - lowY > 0.35f)
				{
					List<int> plinth = all.sub[wm];
					Walls(all, plinth, pts, baseY, highY + 0.02f);
					FlatRoof(all, plinth, pts, highY + 0.02f);
				}
			}
			List<int> tri = p.sub[wm];
			Walls(p, tri, pts, baseY, top, shopPaint, Mathf.Min(highY + 3.1f, top - 0.9f));   // (the shop front band: the ground floor at the uphill side, under a plain top)
			// roof (how many small houses get a sloped one depends on the commune)
			if (n == 4 && b.levels <= 1 && Mathf.Abs(area) < 260f && ((hash >> 24) & 255) / 256f < gableChance) GableRoof(p, tri, pts, top);
			else FlatRoof(p, tri, pts, top);
			// V20 step 4: the tall ones get balconies, a shop canopy and roof clutter (near tiles only)
			if (lod == 0 && !TowerDress.Off && top - highY >= 15f && n >= 4)
			{
				if (res.dress == null) res.dress = new Part(wallMaterials + 3);
				if (others == null) others = Outlines(t);
				var outline = new List<Vector3>(n); foreach (Vector2 q in pts) outline.Add(new Vector3(q.x, baseY + 0.3f, q.y));
				Vector2[] self = pts;
				TowerDress.BuildInto(res.dress, wm, wallMaterials, outline, highY, top, GlassWalls != null && wm < GlassWalls.Length && GlassWalls[wm],
					(mid, o, h) => !NearOther(others, self, new Vector2(mid.x + o.x * 1.5f, mid.z + o.z * 1.5f)));
			}
			// V20 step 4: the 2-4 storey blocks with a flat roof: tanks, door slab, small balconies (not the detailed houses)
			else if (lod == 0 && !TowerDress.Off && p == all && b.levels >= 2 && top - highY >= 5.5f && n >= 4 && n <= 8)
			{
				if (res.blockDress == null) res.blockDress = new Part(wallMaterials + 3);
				if (others == null) others = Outlines(t);
				var outline = new List<Vector3>(n); foreach (Vector2 q in pts) outline.Add(new Vector3(q.x, baseY + 0.3f, q.y));
				Vector2[] self = pts;
				TowerDress.BuildMid(res.blockDress, wm, wallMaterials, outline, highY, top, hash,
					(mid, o, h) => !NearOther(others, self, new Vector2(mid.x + o.x * 1.5f, mid.z + o.z * 1.5f)));
			}
		}
		return all;
	}

	// V20 step 4: the tile's building outlines with their bounds, to see if a tall building's side faces a neighbour
	static List<(Vector2[] pts, Rect box)> Outlines(WorldTile t)
	{
		var l = new List<(Vector2[], Rect)>(t.buildings.Length);
		foreach (WorldTile.Building b in t.buildings)
		{
			if (b.pts.Length < 3) continue;
			Vector2 lo = b.pts[0], hi = b.pts[0];
			foreach (Vector2 q in b.pts) { lo = Vector2.Min(lo, q); hi = Vector2.Max(hi, q); }
			l.Add((b.pts, new Rect(lo, hi - lo)));
		}
		return l;
	}
	static bool NearOther(List<(Vector2[] pts, Rect box)> others, Vector2[] self, Vector2 p)
	{
		foreach (var o in others)
		{
			if (!o.box.Contains(p) || ReferenceEquals(o.pts, self)) continue;
			bool c = false; Vector2[] q = o.pts;
			for (int i = 0, j = q.Length - 1; i < q.Length; j = i++)
				if (((q[i].y > p.y) != (q[j].y > p.y)) && (p.x < (q[j].x - q[i].x) * (p.y - q[i].y) / (q[j].y - q[i].y) + q[i].x)) c = !c;
			if (c) return true;
		}
		return false;
	}

	// V20 step 4: paint (alpha 102) marks a painted shop front: the walls get a band of that colour up to bandTop (the Facade
	// shader reads it; any other alpha is plain wall)
	static void Walls(Part p, List<int> tri, Vector2[] pts, float baseY, float top, Color32 paint = default, float bandTop = 0f)
	{
		if (paint.a == 102 && bandTop > baseY + 0.5f && bandTop < top - 0.3f)
		{
			Walls(p, tri, pts, baseY, bandTop, paint, top + 1f);
			Walls(p, tri, pts, bandTop, top);
			return;
		}
		Color32 col = paint.a == 102 ? paint : new Color32(255, 255, 255, 255);
		int n = pts.Length;
		for (int i = 0; i < n; i++)
		{
			Vector2 a = pts[i], c = pts[(i + 1) % n];
			Vector2 e = c - a;
			if (e.sqrMagnitude < 0.0001f) continue;
			Vector3 normal = new Vector3(e.y, 0, -e.x).normalized;
			int s = p.v.Count;
			p.v.Add(new Vector3(a.x, baseY, a.y)); p.v.Add(new Vector3(c.x, baseY, c.y));
			p.v.Add(new Vector3(a.x, top, a.y)); p.v.Add(new Vector3(c.x, top, c.y));
			for (int k = 0; k < 4; k++) { p.n.Add(normal); p.c.Add(col); }
			tri.Add(s); tri.Add(s + 2); tri.Add(s + 1);
			tri.Add(s + 1); tri.Add(s + 2); tri.Add(s + 3);
		}
	}

	// the hand-built Gombe's ground, in real metres (KinshasaWorld reads it from the scene at the start); empty = none
	public static Rect HandBuilt;
	public static int SkippedInGombe;   // (for the log)
	public static bool InHandBuilt(WorldTile t, Vector2 local)
	{
		if (HandBuilt.width <= 0f) return false;
		return HandBuilt.Contains(new Vector2(t.ix * t.size + local.x, t.iz * t.size + local.y));
	}

	static float SignedArea(Vector2[] p)
	{
		float a = 0;
		for (int i = 0; i < p.Length; i++) { Vector2 u = p[i], w = p[(i + 1) % p.Length]; a += u.x * w.y - w.x * u.y; }
		return a * 0.5f;
	}

	static void FlatRoof(Part p, List<int> tri, Vector2[] pts, float top)
	{
		int s = p.v.Count;
		foreach (Vector2 q in pts) { p.v.Add(new Vector3(q.x, top, q.y)); p.n.Add(Vector3.up); p.c.Add(new Color32(255, 255, 255, 255)); }
		List<int> t = Triangulate(pts);
		for (int i = 0; i < t.Count; i += 3) { tri.Add(s + t[i]); tri.Add(s + t[i + 2]); tri.Add(s + t[i + 1]); }
	}

	// A tin roof with its ridge along the long side, 1.1 m high
	static void GableRoof(Part p, List<int> tri, Vector2[] q, float top)
	{
		int k = (q[1] - q[0]).sqrMagnitude >= (q[2] - q[1]).sqrMagnitude ? 0 : 1;   // the long side starts at q[k]
		Vector2 a = q[k], b = q[k + 1], c = q[(k + 2) % 4], d = q[(k + 3) % 4];
		Vector2 r1 = (a + d) * 0.5f, r2 = (b + c) * 0.5f;
		float ridge = top + 1.1f;
		Vector3 A = new Vector3(a.x, top, a.y), B = new Vector3(b.x, top, b.y), C = new Vector3(c.x, top, c.y), D = new Vector3(d.x, top, d.y);
		Vector3 R1 = new Vector3(r1.x, ridge, r1.y), R2 = new Vector3(r2.x, ridge, r2.y);
		Quad(p, tri, A, B, R2, R1);   // one slope
		Quad(p, tri, C, D, R1, R2);   // the other
		Tri(p, tri, B, C, R2);        // gable ends
		Tri(p, tri, D, A, R1);
	}

	static void Quad(Part p, List<int> tri, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
	{
		Vector3 nrm = Vector3.Cross(b - a, d - a).normalized;
		if (nrm.y < 0) nrm = -nrm;
		int s = p.v.Count;
		p.v.Add(a); p.v.Add(b); p.v.Add(c); p.v.Add(d);
		for (int i = 0; i < 4; i++) { p.n.Add(nrm); p.c.Add(new Color32(255, 255, 255, 255)); }
		tri.Add(s); tri.Add(s + 3); tri.Add(s + 1); tri.Add(s + 1); tri.Add(s + 3); tri.Add(s + 2);
	}

	static void Tri(Part p, List<int> tri, Vector3 a, Vector3 b, Vector3 c)
	{
		Vector3 nrm = Vector3.Cross(c - a, b - a).normalized;
		int s = p.v.Count;
		p.v.Add(a); p.v.Add(b); p.v.Add(c);
		for (int i = 0; i < 3; i++) { p.n.Add(nrm); p.c.Add(new Color32(255, 255, 255, 255)); }
		tri.Add(s); tri.Add(s + 2); tri.Add(s + 1);
	}

	// Ear clipping for a counter-clockwise outline (small building outlines; falls back to a fan if stuck)
	static List<int> Triangulate(Vector2[] pts)
	{
		List<int> res = new List<int>();
		List<int> idx = new List<int>();
		for (int i = 0; i < pts.Length; i++) idx.Add(i);
		int guard = pts.Length * pts.Length;
		while (idx.Count > 3 && guard-- > 0)
		{
			bool cut = false;
			for (int i = 0; i < idx.Count; i++)
			{
				int i0 = idx[(i + idx.Count - 1) % idx.Count], i1 = idx[i], i2 = idx[(i + 1) % idx.Count];
				Vector2 a = pts[i0], b = pts[i1], c = pts[i2];
				if ((b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y) <= 0) continue;   // not convex
				bool inside = false;
				foreach (int j in idx)
				{
					if (j == i0 || j == i1 || j == i2) continue;
					if (InTri(pts[j], a, b, c)) { inside = true; break; }
				}
				if (inside) continue;
				res.Add(i0); res.Add(i1); res.Add(i2);
				idx.RemoveAt(i);
				cut = true;
				break;
			}
			if (!cut) break;
		}
		if (idx.Count == 3) { res.Add(idx[0]); res.Add(idx[1]); res.Add(idx[2]); }
		else for (int i = 1; i < idx.Count - 1; i++) { res.Add(idx[0]); res.Add(idx[i]); res.Add(idx[i + 1]); }
		return res;
	}

	static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
	{
		float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
		float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
		float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
		bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
		return !(neg && pos);
	}
}
