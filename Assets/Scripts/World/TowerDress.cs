using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Version 20, step 4: real shapes for Gombe's towers, added when a Gombe tile loads (no scene rebuild, no new assets).
// GombeBuilder merged every tower of a tile into one mesh per wall material ("Buildings Tower ... T<x>_<z>"): vertical
// walls plus one flat roof polygon per tower. This finds each roof, reads the tower's outline and height from it, and adds
// what the reference photos of Gombe show and the plain boxes lacked:
//  - balconies, one style per tower: continuous floor-long balconies, stacked balconies, or vertical concrete sun fins
//    (the 1960s-70s brise-soleil towers); glass towers get none;
//  - a concrete canopy over the ground-floor shops on the long sides;
//  - on the roof: the stair and lift room, black water tanks on stands, AC units, sometimes an antenna and a satellite dish.
// Sides that touch a neighbour (a collider within 3 m) get no balconies or canopy. No colliders are added (all of it is
// above head height or on the roof). One extra mesh per tower mesh, drawn only when big enough on screen.
// The same pieces go on the tall buildings of the streamed 4,250 km2 world: WorldMesher calls BuildInto on its worker
// thread (no physics there: a side counts as blocked when another building's outline is within 3 m), and KinshasaWorld
// draws the result with WorldMats.
// -noTowerDress turns it off (A/B speed tests).
public static class TowerDress
{
	public static readonly bool Off = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-noTowerDress") >= 0;
	public static int Towers, Meshes, WorldTowers, SidesOpen, SidesBlocked;
	public static float LastMs;
	static int logged, lastGroups, lastLow, lastOpen;
	// the Gombe towers, for the picture tests: the tile mesh's transform, the tower's centre at ground level, its height
	public static readonly List<(Transform tr, Vector3 local, float height)> Placed = new List<(Transform, Vector3, float)>();
	static Material concrete, metal, tank, glassDark;
	static readonly Dictionary<Material, Material> paints = new Dictionary<Material, Material>();
	static readonly Dictionary<Mesh, Mesh> done = new Dictionary<Mesh, Mesh>();   // tile meshes come back when a tile reloads

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	static void Boot()
	{
		if (Off) return;
		SceneManager.sceneLoaded += (s, m) => DressScene(s);
		for (int i = 0; i < SceneManager.sceneCount; i++) DressScene(SceneManager.GetSceneAt(i));
	}

	static void DressScene(Scene s)
	{
		if (!s.isLoaded) return;
		if (logged < 0) Debug.Log("TOSAKANA-TOWERS scene loaded: " + s.name);
		float t0 = Time.realtimeSinceStartup;
		Physics.SyncTransforms();   // (the new tile's colliders, for the neighbour check)
		foreach (GameObject root in s.GetRootGameObjects())
			foreach (MeshRenderer mr in root.GetComponentsInChildren<MeshRenderer>(true))
				if (mr.name.StartsWith("Buildings Tower") && mr.transform.Find("Tower Dress") == null) Dress(mr);
		LastMs = (Time.realtimeSinceStartup - t0) * 1000f;
	}

	static void Mats()
	{
		if (concrete != null) return;
		Shader lit = Shader.Find("Universal Render Pipeline/Lit");
		concrete = Lit(lit, new Color(0.74f, 0.72f, 0.68f), 0.15f, 0f);
		metal = Lit(lit, new Color(0.46f, 0.48f, 0.5f), 0.45f, 0.6f);
		tank = Lit(lit, new Color(0.07f, 0.07f, 0.08f), 0.35f, 0f);
		glassDark = Lit(lit, new Color(0.16f, 0.2f, 0.24f), 0.85f, 0.2f);
	}
	static Material Lit(Shader s, Color c, float smooth, float metallic)
	{
		var m = new Material(s); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metallic);
		m.enableInstancing = true; return m;
	}
	static Material Paint(Material wall)
	{
		Material m;
		if (paints.TryGetValue(wall, out m)) return m;
		Color c = wall.HasProperty("_Color") ? wall.GetColor("_Color") : Color.white;
		m = Lit(Shader.Find("Universal Render Pipeline/Lit"), new Color(Mathf.Min(1, c.r * 1.04f), Mathf.Min(1, c.g * 1.04f), Mathf.Min(1, c.b * 1.04f)), 0.12f, 0f);
		paints[wall] = m; return m;
	}

	// ---------------------------------------------------------------- one tower mesh (several towers of one tile)
	static void Dress(MeshRenderer mr)
	{
		MeshFilter mf = mr.GetComponent<MeshFilter>();
		if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) return;
		Mats();
		Mesh src = mf.sharedMesh, outMesh;
		bool glass = mr.sharedMaterial != null && mr.sharedMaterial.name.Contains("Glass Blue");   // style 3: curtain wall
		if (!done.TryGetValue(src, out outMesh))
		{
			var b = new B(new WorldMesher.Part(4), 0, 1, 2, 3);   // 0 paint (the tower's own colour), 1 concrete, 2 metal, 3 black tanks
			int n = 0;
			Transform tr = mr.transform;
			foreach (Tower t in Find(src)) { Build(b, t, glass, 0, (mid, o, h) => Open(tr, mid, o, h)); n++; Placed.Add((tr, new Vector3(t.centre.x, t.ground, t.centre.z), t.roof - t.ground)); }
			outMesh = n > 0 ? b.ToMesh(src.name + " dress") : null;
			done[src] = outMesh; Towers += n; if (outMesh != null) Meshes++;
			if (logged++ < 0) Debug.Log("TOSAKANA-TOWERS " + mr.name + ": mesh '" + src.name + "' " + src.vertexCount + " vertices, " + n + " towers (roof groups " + lastGroups + ", too low " + lastLow + ", open loops " + lastOpen + "), scene " + mr.gameObject.scene.name);
		}
		if (outMesh == null) return;
		var go = new GameObject("Tower Dress");
		go.transform.SetParent(mr.transform, false);
		go.isStatic = false;
		go.AddComponent<MeshFilter>().sharedMesh = outMesh;
		var r = go.AddComponent<MeshRenderer>();
		r.sharedMaterials = new[] { Paint(mr.sharedMaterial), concrete, metal, tank };
		var lod = go.AddComponent<LODGroup>();
		lod.SetLODs(new[] { new LOD(0.012f, new Renderer[] { r }) });
		lod.RecalculateBounds();
	}

	struct Tower { public List<Vector3> outline; public float ground, roof; public Vector3 centre; }

	// The roofs: upward-facing triangles, joined by shared vertices; their outer edges are the outline (counter-clockwise
	// seen from above, like GombeBuilder's polygons). The ground under a corner is the lowest vertex at that x,z.
	static List<Tower> Find(Mesh m)
	{
		Vector3[] v = m.vertices; int[] tri = m.triangles;
		var lowest = new Dictionary<long, float>();
		for (int i = 0; i < v.Length; i++)
		{
			long k = Key(v[i]); float y;
			if (!lowest.TryGetValue(k, out y) || v[i].y < y) lowest[k] = v[i].y;
		}
		var parent = new Dictionary<int, int>();
		System.Func<int, int> root = null;
		root = x => { int p; while (parent.TryGetValue(x, out p) && p != x) x = p; return x; };
		var roofTris = new List<int>();
		for (int i = 0; i + 2 < tri.Length; i += 3)
		{
			Vector3 a = v[tri[i]], b = v[tri[i + 1]], c = v[tri[i + 2]];
			Vector3 nrm = Vector3.Cross(b - a, c - a);
			if (nrm.sqrMagnitude < 1e-6f || Mathf.Abs(nrm.normalized.y) < 0.95f) continue;
			roofTris.Add(i);
			for (int k = 0; k < 3; k++) if (!parent.ContainsKey(tri[i + k])) parent[tri[i + k]] = tri[i + k];
			int r0 = root(tri[i]);
			for (int k = 1; k < 3; k++) { int rk = root(tri[i + k]); if (rk != r0) parent[rk] = r0; }
		}
		// group the triangles, count each edge
		var groups = new Dictionary<int, Dictionary<long, int>>();
		var edgeEnds = new Dictionary<long, (int, int)>();
		foreach (int i in roofTris)
		{
			int g = root(tri[i]);
			Dictionary<long, int> edges;
			if (!groups.TryGetValue(g, out edges)) groups[g] = edges = new Dictionary<long, int>();
			for (int k = 0; k < 3; k++)
			{
				int a = tri[i + k], b = tri[i + (k + 1) % 3];
				long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
				int c; edges.TryGetValue(key, out c); edges[key] = c + 1;
				edgeEnds[key] = (a, b);
			}
		}
		var list = new List<Tower>();
		lastGroups = groups.Count; lastLow = 0; lastOpen = 0;
		foreach (var g in groups)
		{
			// the boundary: edges used once, chained into a loop
			var next = new Dictionary<int, int>();
			foreach (var e in g.Value) if (e.Value == 1) { var ab = edgeEnds[e.Key]; next[ab.Item1] = ab.Item2; }
			if (next.Count < 3) continue;
			var loop = new List<Vector3>(); int start = -1; foreach (int k in next.Keys) { start = k; break; }
			int cur = start, guard = 0;
			do { loop.Add(v[cur]); if (!next.TryGetValue(cur, out cur)) break; } while (cur != start && ++guard < 400);
			if (loop.Count < 3 || cur != start) { lastOpen++; continue; }
			float roofY = loop[0].y, ground = roofY;
			foreach (Vector3 p in loop) { float y; if (lowest.TryGetValue(Key(p), out y)) ground = Mathf.Min(ground, y); }
			if (roofY - ground < 15f) { lastLow++; continue; }   // only towers (GombeBuilder: towers are over 20 m)
			if (SignedArea(loop) < 0) loop.Reverse();   // counter-clockwise (x right, z up)
			Vector3 c = Vector3.zero; foreach (Vector3 p in loop) c += p; c /= loop.Count;
			list.Add(new Tower { outline = loop, ground = ground, roof = roofY, centre = c });
		}
		return list;
	}
	static long Key(Vector3 p) { return ((long)Mathf.RoundToInt(p.x * 20f) << 32) ^ (uint)Mathf.RoundToInt(p.z * 20f); }
	static float SignedArea(List<Vector3> p) { float a = 0; for (int i = 0; i < p.Count; i++) { Vector3 q = p[i], r = p[(i + 1) % p.Count]; a += q.x * r.z - r.x * q.z; } return a * 0.5f; }
	static bool Inside(List<Vector3> poly, Vector3 p)
	{
		bool c = false;
		for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
			if (((poly[i].z > p.z) != (poly[j].z > p.z)) && (p.x < (poly[j].x - poly[i].x) * (p.z - poly[i].z) / (poly[j].z - poly[i].z) + poly[i].x)) c = !c;
		return c;
	}
	static float EdgeDist(List<Vector3> poly, Vector3 p)
	{
		float d = 1e9f;
		for (int i = 0; i < poly.Count; i++)
		{
			Vector3 a = poly[i], b = poly[(i + 1) % poly.Count]; Vector2 ab = new Vector2(b.x - a.x, b.z - a.z), ap = new Vector2(p.x - a.x, p.z - a.z);
			float t = Mathf.Clamp01(Vector2.Dot(ap, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
			d = Mathf.Min(d, (ap - ab * t).magnitude);
		}
		return d;
	}

	// ---------------------------------------------------------------- the pieces of one tower
	// The streamed world's tall buildings (WorldMesher, worker thread): outline counter-clockwise in tile space at ground y
	public static void BuildInto(WorldMesher.Part part, int paintSub, int concreteSub, List<Vector3> outline, float ground, float roof, bool glass, System.Func<Vector3, Vector3, float, bool> open)
	{
		Vector3 c = Vector3.zero; foreach (Vector3 q in outline) c += q; c /= outline.Count;
		var loop = new List<Vector3>(outline.Count); foreach (Vector3 q in outline) loop.Add(new Vector3(q.x, roof, q.z));
		Build(new B(part, paintSub, concreteSub, concreteSub + 1, concreteSub + 2), new Tower { outline = loop, ground = ground, roof = roof, centre = new Vector3(c.x, roof, c.z) }, glass, paintSub, open);
		System.Threading.Interlocked.Increment(ref WorldTowers);
	}

	// V20 step 4: the 2-4 storey blocks (5.5-15 m, flat roof) of the streamed city: what the street photos show on nearly
	// every one - a black water tank on a steel stand, sometimes a stair room, a slab over the door and a balcony or two
	// on the open side. Kept small (boxes, a 10-sided tank) as there are thousands of these.
	public static int MidRise;
	public static void BuildMid(WorldMesher.Part part, int paintSub, int concreteSub, List<Vector3> outline, float ground, float roof, uint hash, System.Func<Vector3, Vector3, float, bool> open)
	{
		var b = new B(part, paintSub, concreteSub, concreteSub + 1, concreteSub + 2);
		Vector3 c = Vector3.zero; foreach (Vector3 q in outline) c += q; c /= outline.Count;
		var loop = new List<Vector3>(outline.Count); foreach (Vector3 q in outline) loop.Add(new Vector3(q.x, roof, q.z));
		var t = new Tower { outline = loop, ground = ground, roof = roof, centre = new Vector3(c.x, roof, c.z) };
		var rnd = new System.Random((int)(hash & 0x7fffffff));
		float H = roof - ground; int floors = Mathf.Max(2, Mathf.RoundToInt(H / 3.2f));
		// the longest open side is the street side: a slab over the door, and maybe balconies above it
		int best = -1; float bestL = 0;
		for (int i = 0; i < loop.Count; i++) { float L = Len(t, i); if (L > bestL && L >= 4.5f) { bestL = L; best = i; } }
		if (best >= 0)
		{
			Vector3 a = loop[best], e = loop[(best + 1) % loop.Count];
			Vector3 d = e - a; d.y = 0; float L = d.magnitude; d /= L; Vector3 o = new Vector3(d.z, 0, -d.x);
			Vector3 mid = (a + e) * 0.5f; mid.y = ground;
			if (open(mid, o, 2.5f) && open(mid, o, 5f))
			{
				float doorAt = ((float)rnd.NextDouble() - 0.5f) * (L - 3f);
				b.Box(b.C, mid + d * doorAt + o * 0.6f + Vector3.up * 2.65f, d, o, 2.2f, 1.2f, 0.14f);   // the slab over the door
				b.Box(b.T, mid + d * doorAt + o * 0.02f + Vector3.up * 1.1f, d, o, 1.1f, 0.03f, 2.2f);   // the steel door
				if (rnd.NextDouble() < 0.55)
				{
					float w = Mathf.Min(L - 1.2f, 2.6f + (float)rnd.NextDouble() * 2.4f);
					float at = ((float)rnd.NextDouble() - 0.5f) * (L - w - 0.6f);
					for (int f = 1; f < floors; f++)
					{
						Vector3 y = Vector3.up * (f * 3.2f), p = mid + d * at + y;
						b.Box(b.C, p + o * 0.5f, d, o, w, 1f, 0.16f);
						if (rnd.NextDouble() < 0.6) b.Box(b.P, p + o * 0.97f + Vector3.up * 0.5f, d, o, w, 0.1f, 0.85f);   // solid parapet
						else { b.Box(b.M, p + o * 0.97f + Vector3.up * 0.95f, d, o, w, 0.06f, 0.06f); for (float s = -w * 0.5f; s <= w * 0.5f + 0.01f; s += w / 4f) b.Box(b.M, p + o * 0.97f + d * s + Vector3.up * 0.48f, d, o, 0.05f, 0.05f, 0.9f); }
					}
				}
			}
		}
		// the roof: a parapet lip, a tank or two, sometimes a stair room
		float area = 0; for (int i = 0; i < loop.Count; i++) { Vector3 q = loop[i], r = loop[(i + 1) % loop.Count]; area += q.x * r.z - r.x * q.z; }
		area = Mathf.Abs(area) * 0.5f;
		Vector3 d0 = loop[1] - loop[0]; d0.y = 0; d0.Normalize(); Vector3 o0 = new Vector3(d0.z, 0, -d0.x);
		Vector3 spot = Inside(loop, t.centre) && EdgeDist(loop, t.centre) > 1.6f ? t.centre : new Vector3(float.NaN, 0, 0);
		if (!float.IsNaN(spot.x))
		{
			if (area > 70f && rnd.NextDouble() < 0.4)
			{
				b.Box(b.P, spot + Vector3.up * 1.25f, d0, o0, 2.6f, 2.4f, 2.5f);
				b.Box(b.C, spot + Vector3.up * 2.57f, d0, o0, 2.9f, 2.7f, 0.14f);
				b.Box(b.T, spot + Vector3.up * 1f + o0 * 1.21f, d0, o0, 0.85f, 0.02f, 1.95f);
				spot += Vector3.up * 2.64f;   // the tank stands on the room
			}
			else
			{
				b.Box(b.M, spot + Vector3.up * 0.9f, d0, o0, 1.5f, 1.5f, 0.07f);
				for (int s = 0; s < 4; s++) b.Box(b.M, spot + (s < 2 ? d0 : -d0) * 0.68f + (s % 2 == 0 ? o0 : -o0) * 0.68f + Vector3.up * 0.45f, d0, o0, 0.07f, 0.07f, 0.9f);
				spot += Vector3.up * 0.94f;
			}
			b.Cylinder(b.T, spot, 0.62f, 1.25f, 10);
			if (area > 120f && rnd.NextDouble() < 0.45) b.Cylinder(b.T, spot + d0 * 1.45f, 0.55f, 1.1f, 10);
		}
		System.Threading.Interlocked.Increment(ref MidRise);
	}

	// materials for the world's dress part: one paint per wall material, then concrete, metal, black tanks
	public static Material[] WorldMats(Material[] walls)
	{
		Mats();
		var m = new Material[walls.Length + 3];
		for (int i = 0; i < walls.Length; i++) m[i] = Paint(walls[i]);
		m[walls.Length] = concrete; m[walls.Length + 1] = metal; m[walls.Length + 2] = tank;
		return m;
	}

	static void Build(B b, Tower t, bool glass, int paintSub, System.Func<Vector3, Vector3, float, bool> openAt)
	{
		var rnd = new System.Random(Mathf.RoundToInt(t.centre.x * 13.7f) ^ Mathf.RoundToInt(t.centre.z * 7.3f));
		float H = t.roof - t.ground; int floors = Mathf.Max(1, Mathf.RoundToInt(H / 3.3f));
		int style = glass ? -1 : rnd.Next(100) < 40 ? 0 : (rnd.Next(100) < 58 ? 1 : 2);   // continuous, stacked, fins
		var edges = new List<int>();
		for (int i = 0; i < t.outline.Count; i++) edges.Add(i);
		edges.Sort((x, y) => Len(t, y).CompareTo(Len(t, x)));   // longest first
		int balconySides = 0;
		foreach (int i in edges)
		{
			Vector3 a = t.outline[i], c = t.outline[(i + 1) % t.outline.Count];
			Vector3 d = c - a; d.y = 0; float L = d.magnitude; if (L < 6f) continue;
			d /= L; Vector3 o = new Vector3(d.z, 0, -d.x);   // outward (counter-clockwise outline)
			Vector3 mid = (a + c) * 0.5f; mid.y = t.ground;
			bool open = openAt(mid, o, 4.2f) && openAt(mid, o, Mathf.Min(H * 0.5f, 14f));
			if (!open) { System.Threading.Interlocked.Increment(ref SidesBlocked); continue; }
			System.Threading.Interlocked.Increment(ref SidesOpen);
			// shop canopy over the ground floor (the long sides only)
			if (L >= 9f && rnd.NextDouble() < 0.65)
				b.Box(b.C, mid + o * 1.25f + Vector3.up * 4.15f, d, o, L - 0.6f, 2.5f, 0.22f);
			if (glass || balconySides >= (style == 2 ? 4 : 2)) continue;
			balconySides++;
			if (style == 0)        // continuous balconies along the whole floor, with a solid parapet
				for (int f = 1; f < floors; f++)
				{
					Vector3 y = Vector3.up * (f * 3.3f);
					b.Box(b.C, mid + o * 0.65f + y, d, o, L - 0.5f, 1.3f, 0.18f);
					b.Box(b.P, mid + o * 1.25f + y + Vector3.up * 0.55f, d, o, L - 0.5f, 0.12f, 0.92f);
					b.Box(b.P, mid + d * (L * 0.5f - 0.31f) + o * 0.65f + y + Vector3.up * 0.55f, d, o, 0.12f, 1.2f, 0.92f);
					b.Box(b.P, mid - d * (L * 0.5f - 0.31f) + o * 0.65f + y + Vector3.up * 0.55f, d, o, 0.12f, 1.2f, 0.92f);
				}
			else if (style == 1)   // stacked balconies, every second bay, the same on each floor
			{
				int bays = Mathf.Max(1, Mathf.FloorToInt(L / 3.5f));
				float bay = L / bays; int phase = rnd.Next(2);
				for (int k = phase; k < bays; k += 2)
				{
					Vector3 at = a + d * (bay * (k + 0.5f)); at.y = t.ground;
					for (int f = 1; f < floors; f++)
					{
						Vector3 y = Vector3.up * (f * 3.3f);
						b.Box(b.C, at + o * 0.55f + y, d, o, bay - 0.5f, 1.1f, 0.18f);
						b.Box(b.P, at + o * 1.05f + y + Vector3.up * 0.55f, d, o, bay - 0.5f, 0.1f, 0.92f);
						b.Box(b.M, at + o * 1.08f + y + Vector3.up * 1.05f, d, o, bay - 0.5f, 0.06f, 0.06f);   // the steel hand rail
					}
				}
			}
			else                   // vertical concrete sun fins from the first floor to the roof
			{
				int fins = Mathf.Max(2, Mathf.FloorToInt(L / 1.75f));
				float step = L / fins;
				for (int k = 1; k < fins; k++)
				{
					Vector3 at = a + d * (step * k); at.y = t.ground;
					b.Box(b.C, at + o * 0.35f + Vector3.up * (3.3f + (H - 3.3f) * 0.5f), d, o, 0.16f, 0.7f, H - 3.3f);
				}
			}
		}
		Roof(b, t, rnd);
	}
	static float Len(Tower t, int i) { Vector3 d = t.outline[(i + 1) % t.outline.Count] - t.outline[i]; d.y = 0; return d.magnitude; }

	// Nothing within 3 m in front of this wall at this height (another building, a big tree trunk)
	static bool Open(Transform tr, Vector3 localMid, Vector3 localOut, float h)
	{
		Vector3 from = tr.TransformPoint(localMid + Vector3.up * h + localOut * 0.1f), dir = tr.TransformDirection(localOut);
		return !Physics.Raycast(from, dir, 3f, ~0, QueryTriggerInteraction.Ignore);
	}

	static void Roof(B b, Tower t, System.Random rnd)
	{
		float top = t.roof;
		// a point well inside the roof (the centre if it is inside, else the best of a few tries)
		Vector3 Spot(float margin)
		{
			Vector3 best = t.centre; float bestD = Inside(t.outline, t.centre) ? EdgeDist(t.outline, t.centre) : -1;
			float ext = 0; foreach (Vector3 p in t.outline) ext = Mathf.Max(ext, (p - t.centre).magnitude);
			for (int k = 0; k < 14 && bestD < margin; k++)
			{
				Vector3 q = t.centre + new Vector3((float)rnd.NextDouble() - 0.5f, 0, (float)rnd.NextDouble() - 0.5f) * ext * 1.2f;
				if (!Inside(t.outline, q)) continue;
				float dd = EdgeDist(t.outline, q); if (dd > bestD) { bestD = dd; best = q; }
			}
			best.y = top; return bestD >= margin ? best : new Vector3(float.NaN, 0, 0);
		}
		Vector3 d0 = t.outline[1] - t.outline[0]; d0.y = 0; d0.Normalize(); Vector3 o0 = new Vector3(d0.z, 0, -d0.x);
		// the stair / lift room
		Vector3 room = Spot(3f);
		if (!float.IsNaN(room.x))
		{
			float w = 3.2f + (float)rnd.NextDouble() * 1.5f, l = 4f + (float)rnd.NextDouble() * 2f;
			b.Box(b.P, room + Vector3.up * 1.6f, d0, o0, l, w, 3.2f);
			b.Box(b.C, room + Vector3.up * 3.28f, d0, o0, l + 0.3f, w + 0.3f, 0.16f);
			b.Box(b.T, room + Vector3.up * 1.05f + o0 * (w * 0.5f + 0.01f), d0, o0, 0.9f, 0.02f, 2.1f);   // the door
			// water tanks on a steel stand beside or on the room
			int tanks = 1 + rnd.Next(3);
			Vector3 at = room + d0 * (l * 0.5f + 1.6f);
			bool onRoom = !Inside(t.outline, at) || EdgeDist(t.outline, at) < 1.2f;
			if (onRoom) at = room + Vector3.up * 3.36f;
			for (int k = 0; k < tanks; k++)
			{
				Vector3 p = at + o0 * ((k - (tanks - 1) * 0.5f) * 1.9f);
				if (!onRoom) { b.Box(b.M, p + Vector3.up * 0.4f, d0, o0, 1.7f, 1.7f, 0.08f); for (int s = 0; s < 4; s++) b.Box(b.M, p + (s < 2 ? d0 : -d0) * 0.75f + (s % 2 == 0 ? o0 : -o0) * 0.75f + Vector3.up * 0.2f, d0, o0, 0.08f, 0.08f, 0.4f); p += Vector3.up * 0.44f; }
				b.Cylinder(b.T, p, 0.78f, 1.55f, 14);
			}
			if (rnd.NextDouble() < 0.55)   // antenna mast on the room
			{
				float mh = 5f + (float)rnd.NextDouble() * 5f;
				b.Box(b.M, room + d0 * (l * 0.3f) + Vector3.up * (3.36f + mh * 0.5f), d0, o0, 0.09f, 0.09f, mh);
				for (int s = 1; s <= 3; s++) b.Box(b.M, room + d0 * (l * 0.3f) + Vector3.up * (3.36f + mh * s / 4f), d0, o0, 0.05f, 0.9f - s * 0.18f, 0.04f);
			}
			if (rnd.NextDouble() < 0.5)    // a satellite dish
				b.Cylinder(b.C, room - d0 * (l * 0.5f - 0.6f) + o0 * (w * 0.5f - 0.6f) + Vector3.up * 3.75f, 0.55f, 0.08f, 12, true);
		}
		// AC units and vents along the parapet
		int acs = 3 + rnd.Next(6);
		for (int k = 0; k < acs; k++)
		{
			Vector3 p = Spot(1.2f); if (float.IsNaN(p.x)) break;
			b.Box(b.M, p + Vector3.up * 0.38f, d0, o0, 0.95f, 0.42f, 0.75f);
			b.Box(b.T, p + Vector3.up * 0.4f + o0 * 0.22f, d0, o0, 0.55f, 0.02f, 0.55f);   // the fan grille
		}
	}

	// ---------------------------------------------------------------- a small mesh builder (flat-shaded boxes, cylinders)
	class B
	{
		readonly List<Vector3> v, n; readonly List<Color32> col; readonly List<List<int>> t;
		public readonly int P, C, M, T;   // sub-meshes: paint, concrete, metal, black tanks
		public B(WorldMesher.Part part, int p, int c, int m, int tk) { v = part.v; n = part.n; col = part.c; t = part.sub; P = p; C = c; M = m; T = tk; }
		void Quad(int s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm)
		{
			int i = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d); for (int k = 0; k < 4; k++) { n.Add(nrm); col.Add(new Color32(255, 255, 255, 255)); }
			t[s].AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
		}
		// a box centred at c: size sx along d, sz along o (out of the wall), sy up
		public void Box(int s, Vector3 c, Vector3 d, Vector3 o, float sx, float sz, float sy)
		{
			Vector3 X = d * (sx * 0.5f), Z = o * (sz * 0.5f), Y = Vector3.up * (sy * 0.5f);
			Face(s, c + Z, X, Y, o); Face(s, c - Z, -X, Y, -o);
			Face(s, c + X, -Z, Y, d); Face(s, c - X, Z, Y, -d);
			Face(s, c + Y, X, -Z, Vector3.up); Face(s, c - Y, X, Z, Vector3.down);
		}
		// a face centred at c with half-axes u (right) and w (up as seen from outside), facing nrm
		void Face(int s, Vector3 c, Vector3 u, Vector3 w, Vector3 nrm)
		{
			Vector3 a = c - u - w, b = c - u + w, cc = c + u + w, d = c + u - w;
			if (Vector3.Dot(Vector3.Cross(b - a, cc - a), nrm) < 0) Quad(s, a, d, cc, b, nrm); else Quad(s, a, b, cc, d, nrm);
		}
		public void Cylinder(int s, Vector3 bottom, float r, float h, int seg, bool tilted = false)
		{
			Quaternion q = tilted ? Quaternion.Euler(55f, 30f, 0f) : Quaternion.identity;
			for (int i = 0; i < seg; i++)
			{
				float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
				Vector3 p0 = q * new Vector3(Mathf.Cos(a0) * r, 0, Mathf.Sin(a0) * r), p1 = q * new Vector3(Mathf.Cos(a1) * r, 0, Mathf.Sin(a1) * r), up = q * (Vector3.up * h);
				Vector3 nrm = q * new Vector3(Mathf.Cos((a0 + a1) * 0.5f), 0, Mathf.Sin((a0 + a1) * 0.5f));
				Quad(s, bottom + p0, bottom + p0 + up, bottom + p1 + up, bottom + p1, nrm);
				// the lid
				int k = v.Count; v.Add(bottom + up); v.Add(bottom + p1 + up); v.Add(bottom + p0 + up); for (int z = 0; z < 3; z++) { n.Add(q * Vector3.up); col.Add(new Color32(255, 255, 255, 255)); }
				t[s].AddRange(new[] { k, k + 1, k + 2 });
			}
		}
		public Mesh ToMesh(string name)
		{
			var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
			m.SetVertices(v); m.SetNormals(n); m.subMeshCount = t.Count;
			for (int i = 0; i < t.Count; i++) m.SetTriangles(t[i], i);
			m.RecalculateBounds(); m.UploadMeshData(true);
			return m;
		}
	}
}
