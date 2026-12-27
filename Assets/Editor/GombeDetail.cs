using System.Collections.Generic;
using UnityEngine;

// Version 17 step 2: street detail for Gombe. Raised sidewalks with curbs (cut open at the crossroads), lane markings,
// zebra crossings, buildings along every street where OpenStreetMap has none, and building details
// (floor ledges, water tanks and AC units on the roofs, shop awnings).
public static partial class CityBuilder
{
	class RoadInfo { public List<Vector3> pts; public float w; public int rank; public string name; public string kind; public bool oneway; public List<bool> nearJunction; }
	static List<RoadInfo> gombeRoads;
	static List<Vector4> junctions;     // x, z, radius
	static bool[,] occ;
	const float OccCell = 2.5f;
	static int occNX, occNZ;
	static float occOriginX, occOriginZ;
	static Dictionary<Vector2Int, List<Vector4>> junctionHash;
	static Material ledgeMat, paintMat, tankMat;
	public static int GombeFilled;

	const float SidewalkY = 0.22f, RoadY = 0.1f;

	static float SidewalkWidth(int rank) { return rank >= 2 ? 4.5f : rank == 1 ? 3.5f : 2.5f; }

	// ---------- Where things already are (so new buildings never sit on a road or another building) ----------
	static void OccInit()
	{
		occOriginX = areaXMin - 100f;
		occOriginZ = areaZMin - 100f;
		occNX = Mathf.CeilToInt((areaXMax - areaXMin + 200f) / OccCell);
		occNZ = Mathf.CeilToInt((areaZMax - areaZMin + 200f) / OccCell);
		occ = new bool[occNX, occNZ];
	}

	static bool OccFree(Vector3 p)
	{
		int x = Mathf.FloorToInt((p.x - occOriginX) / OccCell), z = Mathf.FloorToInt((p.z - occOriginZ) / OccCell);
		return x >= 0 && z >= 0 && x < occNX && z < occNZ && !occ[x, z];
	}

	static void OccMarkCircle(Vector3 p, float r)
	{
		int x0 = Mathf.FloorToInt((p.x - r - occOriginX) / OccCell), x1 = Mathf.FloorToInt((p.x + r - occOriginX) / OccCell);
		int z0 = Mathf.FloorToInt((p.z - r - occOriginZ) / OccCell), z1 = Mathf.FloorToInt((p.z + r - occOriginZ) / OccCell);
		float rr = (r + OccCell * 0.5f) * (r + OccCell * 0.5f);
		for (int x = Mathf.Max(0, x0); x <= Mathf.Min(occNX - 1, x1); x++)
			for (int z = Mathf.Max(0, z0); z <= Mathf.Min(occNZ - 1, z1); z++)
			{
				// a real circle (a square reaches too far along diagonal roads)
				float cx = occOriginX + (x + 0.5f) * OccCell - p.x, cz = occOriginZ + (z + 0.5f) * OccCell - p.z;
				if (cx * cx + cz * cz <= rr) occ[x, z] = true;
			}
	}

	static void OccMarkPoly(List<Vector3> poly)
	{
		Vector3 min = poly[0], max = poly[0];
		foreach (Vector3 v in poly) { min = Vector3.Min(min, v); max = Vector3.Max(max, v); }
		for (float x = min.x - OccCell; x <= max.x + OccCell; x += OccCell * 0.5f)
			for (float z = min.z - OccCell; z <= max.z + OccCell; z += OccCell * 0.5f)
				if (InPoly(new Vector3(x, 0, z), poly)) OccMarkCircle(new Vector3(x, 0, z), OccCell);
	}

	static bool InPoly(Vector3 p, List<Vector3> poly)
	{
		bool inside = false;
		for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
			if ((poly[i].z > p.z) != (poly[j].z > p.z) && p.x < (poly[j].x - poly[i].x) * (p.z - poly[i].z) / (poly[j].z - poly[i].z) + poly[i].x)
				inside = !inside;
		return inside;
	}

	static List<Vector3> Resample(List<Vector3> pts, float step)
	{
		List<Vector3> r = new List<Vector3> { pts[0] };
		for (int i = 1; i < pts.Count; i++)
		{
			Vector3 a = pts[i - 1], b = pts[i];
			float len = Vector3.Distance(a, b);
			int n = Mathf.Max(1, Mathf.CeilToInt(len / step));
			for (int k = 1; k <= n; k++) r.Add(Vector3.Lerp(a, b, k / (float)n));
		}
		return r;
	}

	static Vector3 SideAt(List<Vector3> pts, int i)
	{
		Vector3 d = pts[Mathf.Min(pts.Count - 1, i + 1)] - pts[Mathf.Max(0, i - 1)];
		d.y = 0;
		d = d.sqrMagnitude < 1e-6f ? Vector3.forward : d.normalized;
		return new Vector3(-d.z, 0, d.x);   // to the left of the way the road goes
	}

	// A strip between two side offsets (a < b, left is positive)
	static void Strip(MeshPart p, List<Vector3> pts, int from, int to, float a, float b, float y)
	{
		if (to - from < 1) return;
		int s = p.v.Count;
		for (int i = from; i <= to; i++)
		{
			Vector3 side = SideAt(pts, i);
			p.v.Add(pts[i] + side * b + Vector3.up * y);
			p.v.Add(pts[i] + side * a + Vector3.up * y);
		}
		for (int i = 0; i < to - from; i++)
		{
			int l0 = s + i * 2, r0 = l0 + 1, l1 = l0 + 2, r1 = l0 + 3;
			p.t.AddRange(new[] { l0, l1, r0, r0, l1, r1 });
		}
	}

	// The vertical face of the curb, facing the road
	static void Curb(MeshPart p, List<Vector3> pts, int from, int to, float offset, bool leftSide)
	{
		for (int i = from; i < to; i++)
		{
			Vector3 a = pts[i] + SideAt(pts, i) * offset, b = pts[i + 1] + SideAt(pts, i + 1) * offset;
			Vector3 lo = Vector3.up * RoadY, hi = Vector3.up * SidewalkY;
			if (leftSide) Quad(p, a + lo, a + hi, b + hi, b + lo);
			else Quad(p, b + lo, b + hi, a + hi, a + lo);
		}
	}

	// A flat rectangle on the ground (zebra stripes, dashes)
	static void FlatRect(MeshPart p, Vector3 c, Vector3 along, float halfAlong, float halfAcross, float y)
	{
		Vector3 side = new Vector3(-along.z, 0, along.x);
		Vector3 up = Vector3.up * y;
		Vector3 a = c - along * halfAlong + side * halfAcross + up, b = c + along * halfAlong + side * halfAcross + up;
		Vector3 cc = c + along * halfAlong - side * halfAcross + up, d = c - along * halfAlong - side * halfAcross + up;
		int s = p.v.Count;
		p.v.Add(a); p.v.Add(b); p.v.Add(d); p.v.Add(cc);
		p.t.AddRange(new[] { s, s + 1, s + 2, s + 2, s + 1, s + 3 });
	}

	// A box made of 5 faces (no bottom)
	static void Box(MeshPart p, Vector3 c, Vector3 size, float yaw)
	{
		Quaternion r = Quaternion.Euler(0, yaw, 0);
		Vector3 hx = r * Vector3.right * size.x / 2f, hz = r * Vector3.forward * size.z / 2f, hy = Vector3.up * size.y;
		Vector3 b0 = c - hx - hz, b1 = c + hx - hz, b2 = c + hx + hz, b3 = c - hx + hz;
		Quad(p, b0, b0 + hy, b1 + hy, b1);
		Quad(p, b1, b1 + hy, b2 + hy, b2);
		Quad(p, b2, b2 + hy, b3 + hy, b3);
		Quad(p, b3, b3 + hy, b0 + hy, b0);
		int s = p.v.Count;
		p.v.Add(b0 + hy); p.v.Add(b1 + hy); p.v.Add(b2 + hy); p.v.Add(b3 + hy);
		p.t.AddRange(new[] { s, s + 3, s + 2, s, s + 2, s + 1 });
	}

	// A round tank (8 sides) on a roof
	static void Tank(MeshPart p, Vector3 c, float r, float h)
	{
		int n = 8;
		for (int i = 0; i < n; i++)
		{
			float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
			Vector3 p0 = c + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * r, p1 = c + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * r;
			Quad(p, p0, p0 + Vector3.up * h, p1 + Vector3.up * h, p1);
			int s = p.v.Count;
			p.v.Add(c + Vector3.up * h); p.v.Add(p0 + Vector3.up * h); p.v.Add(p1 + Vector3.up * h);
			p.t.AddRange(new[] { s, s + 2, s + 1 });
		}
	}

	// ---------- Roads: surface, raised sidewalks with curbs, markings, zebra crossings ----------
	static void FindJunctions()
	{
		var count = new Dictionary<Vector2Int, int>();
		var widest = new Dictionary<Vector2Int, float>();
		foreach (RoadInfo r in gombeRoads)
			for (int i = 0; i < r.pts.Count; i++)
			{
				Vector2Int k = new Vector2Int(Mathf.RoundToInt(r.pts[i].x * 10f), Mathf.RoundToInt(r.pts[i].z * 10f));
				int c;
				count.TryGetValue(k, out c);
				count[k] = c + (i == 0 || i == r.pts.Count - 1 ? 1 : 2);
				float w;
				widest.TryGetValue(k, out w);
				widest[k] = Mathf.Max(w, r.w);
			}
		junctions = new List<Vector4>();
		junctionHash = new Dictionary<Vector2Int, List<Vector4>>();
		foreach (var kv in count)
			if (kv.Value >= 3)
			{
				Vector4 j = new Vector4(kv.Key.x / 10f, kv.Key.y / 10f, widest[kv.Key] / 2f + 4.5f, 0);
				junctions.Add(j);
				Vector2Int cell = new Vector2Int(Mathf.FloorToInt(j.x / 50f), Mathf.FloorToInt(j.y / 50f));
				List<Vector4> list;
				if (!junctionHash.TryGetValue(cell, out list)) { list = new List<Vector4>(); junctionHash[cell] = list; }
				list.Add(j);
			}
	}

	// Version 19c: avenues with two carriageways (Avenue des Huileries, Boulevard du 30 Juin...) are two roads in the map. Each
	// got sidewalks, palms and lamps on BOTH sides, so the inner ones landed on the lanes of the other carriageway.
	// Everything beside a road now asks first: is this spot on the lanes of another road? (No road or building is changed.)
	struct RoadSeg { public Vector3 a, b; public float half; public RoadInfo road; }
	static Dictionary<Vector2Int, List<RoadSeg>> roadHash;
	const float RoadCell = 20f;
	public static int KeptOffRoads;

	static void HashRoads()
	{
		roadHash = new Dictionary<Vector2Int, List<RoadSeg>>();
		KeptOffRoads = 0;
		foreach (RoadInfo r in gombeRoads)
			for (int i = 1; i < r.pts.Count; i++)
			{
				int n = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(r.pts[i - 1], r.pts[i]) / 10f));
				for (int k = 0; k < n; k++)
				{
					RoadSeg s = new RoadSeg { a = Vector3.Lerp(r.pts[i - 1], r.pts[i], k / (float)n), b = Vector3.Lerp(r.pts[i - 1], r.pts[i], (k + 1) / (float)n), half = r.w / 2f, road = r };
					Vector3 mid = (s.a + s.b) / 2f;
					Vector2Int cell = new Vector2Int(Mathf.FloorToInt(mid.x / RoadCell), Mathf.FloorToInt(mid.z / RoadCell));
					List<RoadSeg> list;
					if (!roadHash.TryGetValue(cell, out list)) { list = new List<RoadSeg>(); roadHash[cell] = list; }
					list.Add(s);
				}
			}
	}

	// Is p on the asphalt of a road other than 'own'? (margin > 0: also this close to its edge)
	static bool OnOtherRoad(RoadInfo own, Vector3 p, float margin)
	{
		int cx = Mathf.FloorToInt(p.x / RoadCell), cz = Mathf.FloorToInt(p.z / RoadCell);
		for (int i = -1; i <= 1; i++)
			for (int j = -1; j <= 1; j++)
			{
				List<RoadSeg> list;
				if (!roadHash.TryGetValue(new Vector2Int(cx + i, cz + j), out list)) continue;
				foreach (RoadSeg s in list)
				{
					if (s.road == own) continue;
					float dx = s.b.x - s.a.x, dz = s.b.z - s.a.z, l = dx * dx + dz * dz;
					float t = l < 1e-6f ? 0f : Mathf.Clamp01(((p.x - s.a.x) * dx + (p.z - s.a.z) * dz) / l);
					float ex = p.x - s.a.x - t * dx, ez = p.z - s.a.z - t * dz, m = s.half + margin;
					if (m > 0f && ex * ex + ez * ez < m * m) return true;
				}
			}
		return false;
	}

	// Would the sidewalk of r on this side (+1 left, -1 right) lie on another road at point i?
	static bool WalkBlocked(RoadInfo r, List<Vector3> pts, int i, float sideSign)
	{
		Vector3 side = SideAt(pts, i) * sideSign;
		float sw = SidewalkWidth(r.rank);
		for (int k = 0; k <= 3; k++)
			if (OnOtherRoad(r, pts[i] + side * (r.w / 2f + 0.3f + (sw - 0.3f) * k / 3f), -0.2f)) return true;
		return false;
	}

	static bool NearJunction(Vector3 p, float extra)
	{
		int cx = Mathf.FloorToInt(p.x / 50f), cz = Mathf.FloorToInt(p.z / 50f);
		for (int a = -1; a <= 1; a++)
			for (int b = -1; b <= 1; b++)
			{
				List<Vector4> list;
				if (!junctionHash.TryGetValue(new Vector2Int(cx + a, cz + b), out list)) continue;
				foreach (Vector4 j in list)
				{
					float dx = p.x - j.x, dz = p.z - j.y, r = j.z + extra;
					if (dx * dx + dz * dz < r * r) return true;
				}
			}
		return false;
	}

	static void RoadDetail(RoadInfo r)
	{
		List<Vector3> all = Resample(r.pts, 2f);
		r.pts = all;
		r.nearJunction = new List<bool>();
		foreach (Vector3 p in all) r.nearJunction.Add(NearJunction(p, 0f));
		// Cut the road where it crosses into another tile (each tile is its own scene)
		int from = 0;
		for (int i = 1; i <= all.Count; i++)
		{
			if (i < all.Count && TileOf(all[i]) == TileOf(all[from])) continue;
			int to = Mathf.Min(i, all.Count - 1);   // overlap one point so the pieces join
			if (to - from >= 1)
			{
				curTile = TileOf(all[from]);
				RoadPiece(r, all.GetRange(from, to - from + 1), r.nearJunction.GetRange(from, to - from + 1));
			}
			from = i;
		}
	}

	static void RoadPiece(RoadInfo r, List<Vector3> pts, List<bool> nearJunction)
	{
		float w = r.w, sw = SidewalkWidth(r.rank);
		Ribbon(Part("Roads", asphalt, false), pts, w, RoadY + r.rank * 0.002f);

		// Raised sidewalks with curbs, open at the crossroads
		MeshPart walk = Part("Sidewalks", sidewalk, true), curb = Part("Curbs", concrete, false);
		for (int s = 1; s >= -1; s -= 2)   // each side on its own: the side towards a second carriageway may have no room
		{
			int start = -1;
			for (int i = 0; i <= pts.Count; i++)
			{
				bool ok = i < pts.Count && !nearJunction[i];
				if (ok && WalkBlocked(r, pts, i, s)) { ok = false; KeptOffRoads++; }
				if (ok && start < 0) start = i;
				if (!ok && start >= 0)
				{
					int end = i - 1;
					if (end - start >= 1)
					{
						if (s > 0) Strip(walk, pts, start, end, w / 2f, w / 2f + sw, SidewalkY);
						else Strip(walk, pts, start, end, -w / 2f - sw, -w / 2f, SidewalkY);
						Curb(curb, pts, start, end, s * w / 2f, s > 0);
					}
					start = -1;
				}
			}
		}

		// Lane markings: dashes in the middle, solid lines at the edges of the big avenues
		if (r.rank >= 1)
		{
			MeshPart paint = Part("Road Paint", paintMat, false);
			float dist = 0;
			for (int i = 1; i < pts.Count; i++)
			{
				Vector3 a = pts[i - 1], b = pts[i];
				float len = Vector3.Distance(a, b);
				dist += len;
				if (nearJunction[i] || nearJunction[i - 1] || len < 0.01f) continue;
				Vector3 along = (b - a).normalized, mid = (a + b) / 2f;
				Vector3 side = new Vector3(-along.z, 0, along.x);
				float y = RoadY + 0.02f + r.rank * 0.002f;
				if (dist % 9f < 4f) FlatRect(paint, mid, along, len / 2f, 0.08f, y);
				if (r.rank >= 3 && dist % 9f < 4f)
				{
					FlatRect(paint, mid + side * w / 4f, along, len / 2f, 0.07f, y);
					FlatRect(paint, mid - side * w / 4f, along, len / 2f, 0.07f, y);
				}
				if (r.rank >= 2)
				{
					FlatRect(paint, mid + side * (w / 2f - 0.5f), along, len / 2f, 0.07f, y);
					FlatRect(paint, mid - side * (w / 2f - 0.5f), along, len / 2f, 0.07f, y);
				}
			}
			// Zebra crossings where the avenue meets a crossroad
			for (int i = 1; i < pts.Count; i++)
			{
				if (nearJunction[i] == nearJunction[i - 1]) continue;
				Vector3 at = nearJunction[i] ? pts[i - 1] : pts[i];
				Vector3 along = (pts[i] - pts[i - 1]).normalized;
				Vector3 side = new Vector3(-along.z, 0, along.x);
				for (float o = -w / 2f + 0.8f; o < w / 2f - 0.5f; o += 1.2f)
					FlatRect(paint, at + side * o, along, 1.6f, 0.28f, RoadY + 0.03f + r.rank * 0.002f);
			}
		}
	}

	// ---------- Buildings with details ----------
	static void BuildingMesh(List<Vector3> poly, float floors, Material m, bool frontShops, Vector3 frontDir)
	{
		float h = Mathf.Max(3.2f, floors * 3.3f);
		Vector3 c = Vector3.zero;
		foreach (Vector3 v in poly) c += v;
		c /= poly.Count;
		curTile = TileOf(c);
		string cell = "";
		MeshPart p = Part("Buildings " + m.name, m, true);
		// Small houses (most of Kinshasa): a sloped roof of rusty tin or orange tiles instead of a flat roof
		if (floors <= 2 && poly.Count == 4 && Area(poly) < 260f && rng.NextDouble() < 0.8)
		{
			for (int i = 0; i < poly.Count; i++)
			{
				Vector3 a = poly[i], b = poly[(i + 1) % poly.Count];
				Quad(p, a, a + Vector3.up * h, b + Vector3.up * h, b);
			}
			if (GableRoof(poly, h, p)) return;
			// (not a rectangle after all: give it a flat roof below)
			int s0 = p.v.Count;
			List<int> t0 = Triangulate(poly);
			foreach (Vector3 v in poly) p.v.Add(v + Vector3.up * h);
			for (int k = 0; k + 2 < t0.Count; k += 3) p.t.AddRange(new[] { s0 + t0[k], s0 + t0[k + 2], s0 + t0[k + 1] });
			return;
		}
		float top = h + (h > 6f ? 1f : 0.5f);
		MeshPart parapet = Part("Parapets " + cell, ledgeMat, false);
		for (int i = 0; i < poly.Count; i++)
		{
			Vector3 a = poly[i], b = poly[(i + 1) % poly.Count];
			Quad(p, a, a + Vector3.up * h, b + Vector3.up * h, b);                                                 // the wall with windows
			Quad(parapet, a + Vector3.up * h, a + Vector3.up * top, b + Vector3.up * top, b + Vector3.up * h);       // the low wall around the roof
			Quad(parapet, b + Vector3.up * h, b + Vector3.up * top, a + Vector3.up * top, a + Vector3.up * h);
		}
		List<int> tri = Triangulate(poly);
		int s = p.v.Count;
		foreach (Vector3 v in poly) p.v.Add(v + Vector3.up * h);
		for (int k = 0; k + 2 < tri.Count; k += 3)
			p.t.AddRange(new[] { s + tri[k], s + tri[k + 2], s + tri[k + 1] });

		// Floor ledges (a thin concrete band at every floor) on buildings of 3 floors and more
		if (floors >= 3)
		{
			MeshPart ledges = Part("Ledges " + cell, ledgeMat, false);
			for (int f = 1; f < (int)floors; f++)
			{
				float y = f * 3.3f - 0.15f;
				for (int i = 0; i < poly.Count; i++)
				{
					Vector3 a = poly[i], b = poly[(i + 1) % poly.Count];
					Vector3 d = (b - a);
					if (d.magnitude < 1.5f) continue;
					d.Normalize();
					Vector3 o = new Vector3(d.z, 0, -d.x) * 0.25f;   // outward (the polygon goes counter-clockwise)
					Vector3 a2 = a + o + Vector3.up * y, b2 = b + o + Vector3.up * y;
					Quad(ledges, a2, a2 + Vector3.up * 0.3f, b2 + Vector3.up * 0.3f, b2);
					int q = ledges.v.Count;
					ledges.v.Add(a + Vector3.up * (y + 0.3f)); ledges.v.Add(a2 + Vector3.up * 0.3f); ledges.v.Add(b2 + Vector3.up * 0.3f); ledges.v.Add(b + Vector3.up * (y + 0.3f));
					ledges.t.AddRange(new[] { q, q + 2, q + 1, q, q + 3, q + 2 });
				}
			}
		}

		// Water tanks and AC units on flat roofs (every Kinshasa roof has them)
		MeshPart props = Part("Roof Props " + cell, tankMat, false);
		float area = Area(poly);
		int tanks = area > 60f ? 1 + rng.Next(Mathf.Clamp((int)(area / 400f), 1, 4)) : 0;
		for (int k = 0; k < tanks; k++)
		{
			Vector3 at = Vector3.Lerp(c, poly[rng.Next(poly.Count)], (float)rng.NextDouble() * 0.55f);
			if (!InPoly(at, poly)) continue;
			if (rng.NextDouble() < 0.6) Tank(props, at + Vector3.up * h, 0.75f, 1.5f);
			else Box(props, at + Vector3.up * h, new Vector3(1.1f, 0.8f, 0.7f), rng.Next(4) * 90f);
		}

		// Shop awnings over the ground floor facing the street
		if (frontShops && floors >= 2)
		{
			Material cloth = Pick(stallMats);
			MeshPart awn = Part("Awnings " + cloth.name, cloth, false);
			for (int i = 0; i < poly.Count; i++)
			{
				Vector3 a = poly[i], b = poly[(i + 1) % poly.Count];
				Vector3 d = b - a;
				if (d.magnitude < 4f) continue;
				Vector3 outward = new Vector3(d.z, 0, -d.x).normalized;
				if (Vector3.Dot(outward, frontDir) < 0.7f) continue;
				Vector3 mid = (a + b) / 2f + outward * 0.9f + Vector3.up * 3.0f;
				Box(awn, mid, new Vector3(d.magnitude * 0.9f, 0.12f, 1.8f), Quaternion.LookRotation(outward).eulerAngles.y);
			}
		}
	}

	static float FloorsFor(int rank, float frontage)
	{
		if (rank >= 2)
		{
			if (rng.NextDouble() < 0.12) return 10 + rng.Next(11);   // a Gombe tower
			return 3 + rng.Next(6);
		}
		if (rank == 1) return 2 + rng.Next(4);
		return 1 + rng.Next(3);
	}

	// Buildings along every street where the map has none (the real Gombe is full of buildings)
	static void FillStreets()
	{
		GombeFilled = 0;
		foreach (RoadInfo r in gombeRoads)
		{
			if (r.kind == "service" || r.w < 7f) continue;
			List<Vector3> pts = r.pts;
			float setback = r.w / 2f + SidewalkWidth(r.rank) + 0.6f;
			foreach (float sideSign in new[] { 1f, -1f })
			{
				int i = 2;
				while (i < pts.Count - 2 && GombeFilled < 40000)
				{
					if (r.nearJunction[i]) { i++; continue; }
					Vector3 along = (pts[Mathf.Min(pts.Count - 1, i + 1)] - pts[i - 1]).normalized;
					Vector3 side = SideAt(pts, i) * sideSign;
					float bw = r.rank >= 2 ? 14f + (float)rng.NextDouble() * 12f : 9f + (float)rng.NextDouble() * 8f;
					float bd = r.rank >= 2 ? 14f + (float)rng.NextDouble() * 10f : 9f + (float)rng.NextDouble() * 7f;
					// small streets: a walled yard (parcelle) in front of the house
					float yard = r.rank == 0 ? 3.5f : 0f;
					Vector3 front = pts[i] + side * (setback + yard);
					Vector3 c = front + along * (bw / 2f) + side * (bd / 2f);
					bool free = Inside(c, -20f);
					// (the first 3 m from the sidewalk is not checked: the sidewalk's own cells reach a little past it)
					for (float u = -bw / 2f + 0.5f; u <= bw / 2f - 0.5f && free; u += 1.5f)
						for (float v = -bd / 2f + 3f - yard; v <= bd / 2f && free; v += 1.5f)
							if (!OccFree(c + along * u + side * v)) free = false;
					if (!free) { i += 2; continue; }
					// the four corners, counter-clockwise
					List<Vector3> poly = new List<Vector3>
					{
						front, front + along * bw, front + along * bw + side * bd, front + side * bd,
					};
					if (Area(poly) < 0) poly.Reverse();
					OccMarkPoly(poly);
					float floors = FloorsFor(r.rank, bw);
					float h = floors * 3.3f;
					Material m = h > 20f ? Pick(towerMats) : rng.NextDouble() < 0.7 ? Pick(houseMats) : Pick(brightMats);
					bool shops = r.rank >= 1 && floors >= 2 && rng.NextDouble() < 0.7;
					BuildingMesh(poly, floors, m, shops, -side);
					if (shops) ShopFronts(front, along, bw, -side);
					if (yard > 0f) ParcelWall(pts[i] + side * (setback + 0.15f), along, bw, yard, side);
					GombeFilled++;
					i += Mathf.CeilToInt((bw + 1f + (float)rng.NextDouble() * 3f) / 2f);
				}
			}
		}
	}

	// ---------- Life: lanes for the cars, sidewalk paths for people, vendors with their stalls ----------
	static void MakeGombeLife(GameObject play, Transform street)
	{
		GameObject carPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/TrafficCar.prefab");
		GameObject personPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Pedestrian.prefab");
		if (carPrefab == null || personPrefab == null) { Debug.LogWarning("TOSAKANA-GOMBE: build the main city first (it makes the car and people templates)"); return; }
		List<Vector3> lp = new List<Vector3>(), wp = new List<Vector3>();
		List<int> ls = new List<int>(), ll = new List<int>(), ws = new List<int>(), wl = new List<int>();
		List<float> speed = new List<float>();
		List<Vector3> vendors = new List<Vector3>();
		List<float> vendorYaw = new List<float>();
		foreach (RoadInfo r in gombeRoads)
		{
			if (r.kind == "service" || r.pts.Count < 4) continue;
			float sp = r.rank >= 3 ? 15f : r.rank == 2 ? 13f : r.rank == 1 ? 11f : 8f;   // m/s (54, 47, 40, 29 km/h)
			// Lanes: on the right (two-way streets get one lane each way)
			if (r.oneway)
				AddPath(lp, ls, ll, r.pts, 0f, false);
			else
			{
				AddPath(lp, ls, ll, r.pts, -r.w * 0.25f, false);
				AddPath(lp, ls, ll, r.pts, r.w * 0.25f, true);
			}
			speed.Add(sp);
			if (!r.oneway) speed.Add(sp);
			// Sidewalk paths (the same pieces as the raised sidewalks)
			float off = r.w / 2f + SidewalkWidth(r.rank) * 0.5f;
			for (int sd = 1; sd >= -1; sd -= 2)
			{
			int start = -1;
			for (int i = 0; i <= r.pts.Count; i++)
			{
				bool ok = i < r.pts.Count && !r.nearJunction[i] && !WalkBlocked(r, r.pts, i, sd);
				if (ok && start < 0) start = i;
				if (!ok && start >= 0)
				{
					if (i - 1 - start >= 5)
					{
						List<Vector3> run = r.pts.GetRange(start, i - start);
						AddPath(wp, ws, wl, run, sd * off, false, SidewalkY);
						// a vendor with a stall now and then on the busy avenues
						if (r.rank >= 1 && vendors.Count < 600 && rng.NextDouble() < 0.25)
						{
							int k = start + (i - start) / 2;
							Vector3 side = SideAt(r.pts, k) * sd;
							Vector3 at = r.pts[k] + side * (r.w / 2f + SidewalkWidth(r.rank) - 1.1f) + Vector3.up * SidewalkY;
							if (Inside(at, -15f))
							{
								Stall(TileRoot(TileOf(at)), at, side);
								vendors.Add(at - side * 1.2f);
								vendorYaw.Add(Quaternion.LookRotation(-side).eulerAngles.y);
							}
						}
					}
					start = -1;
				}
			}
			}
		}
		GombeLife life = play.AddComponent<GombeLife>();
		life.lanePoints = lp.ToArray(); life.laneStart = ls.ToArray(); life.laneLength = ll.ToArray(); life.laneSpeed = speed.ToArray();
		life.walkPoints = wp.ToArray(); life.walkStart = ws.ToArray(); life.walkLength = wl.ToArray();
		vendors.AddRange(marketVendors);
		vendorYaw.AddRange(marketVendorYaw);
		life.vendorSpots = vendors.ToArray(); life.vendorYaw = vendorYaw.ToArray();
		life.carPrefab = carPrefab;
		life.personPrefab = personPrefab;
		life.policePrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/PoliceCar.prefab");
		life.carColors = carMats;
		life.taxiColor = yellow;
		Debug.Log("TOSAKANA-GOMBE life: " + ls.Count + " lanes, " + ws.Count + " sidewalk paths, " + vendors.Count + " vendors");
	}

	static void AddPath(List<Vector3> all, List<int> starts, List<int> counts, List<Vector3> pts, float offset, bool reverse, float y = RoadY)
	{
		starts.Add(all.Count);
		int n = pts.Count;
		for (int k = 0; k < n; k++)
		{
			int i = reverse ? n - 1 - k : k;
			all.Add(pts[i] + SideAt(pts, i) * offset + Vector3.up * y);
		}
		counts.Add(n);
	}

	// A vendor's stall: a small table with goods and a big umbrella
	static void Stall(Transform parent, Vector3 at, Vector3 side)
	{
		Material cloth = Pick(stallMats);
		Shape(parent, PrimitiveType.Cube, "Stall Table", wood, at + Vector3.up * 0.45f, new Vector3(1.6f, 0.9f, 0.9f), Quaternion.LookRotation(side).eulerAngles, false);
		Shape(parent, PrimitiveType.Cube, "Stall Goods", Pick(fruitMats), at + Vector3.up * 0.98f, new Vector3(1.3f, 0.16f, 0.65f), Quaternion.LookRotation(side).eulerAngles, false);
		Shape(parent, PrimitiveType.Cylinder, "Umbrella Pole", darkMetal, at + Vector3.up * 1.2f, new Vector3(0.06f, 1.2f, 0.06f), Vector3.zero, false);
		Shape(parent, PrimitiveType.Cylinder, "Umbrella", cloth, at + Vector3.up * 2.4f, new Vector3(2.6f, 0.05f, 2.6f), Vector3.zero, false);
	}
}
