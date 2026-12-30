using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// V20 step 6: the real bus stops and markets outside Gombe (OpenStreetMap, tools/world/street_places.py ->
// Resources/World/StreetPlaces.txt, world metres). When a near tile is shown (KinshasaWorld.Show, level 0), each stop on
// it gets a small shelter at the side of its nearest street, facing it, and each market gets rows of vendor stalls
// (table, goods, pole, umbrella) inside its real area, kept off the streets and out of the buildings. Everything is
// made here from boxes, in one mesh per stop or market (a few materials), so nothing is added to the download; the
// objects are children of the tile and go with it. Stalls and shelters are solid, like the Gombe stalls.
public static class StreetPlaces
{
	public static readonly bool Off = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-noStreetPlaces") >= 0;
	public static int Stops, Markets, Stalls, StopsNoStreet;

	struct Place { public bool market; public Vector2 at; public float radius; public string name; }
	static Dictionary<long, List<Place>> byTile;
	static float loadedFor = -1f;
	static Material[] mats;   // 0 wood, 1 metal, 2 roof sheet, 3 sign, 4 goods, 5.. umbrellas
	static readonly Color[] Umbrella = { new Color(0.78f, 0.16f, 0.12f), new Color(0.12f, 0.36f, 0.7f), new Color(0.95f, 0.72f, 0.1f), new Color(0.16f, 0.55f, 0.25f), new Color(0.92f, 0.9f, 0.86f) };

	static void Load(float tileSize)
	{
		byTile = new Dictionary<long, List<Place>>(); loadedFor = tileSize;
		TextAsset t = Resources.Load<TextAsset>("World/StreetPlaces");
		if (t == null) return;
		var inv = System.Globalization.CultureInfo.InvariantCulture;
		foreach (string line in t.text.Split('\n'))
		{
			string[] w = line.Trim().Split(new[] { ' ' }, line.StartsWith("market") ? 5 : 4);
			if (w.Length < 3) continue;
			Place p = new Place { market = w[0] == "market" };
			p.at = new Vector2(float.Parse(w[1], inv), float.Parse(w[2], inv));
			if (p.market) { if (w.Length < 4) continue; p.radius = float.Parse(w[3], inv); p.name = w.Length > 4 ? w[4] : ""; }
			else p.name = w.Length > 3 ? w[3] : "";
			long k = Key(Mathf.FloorToInt(p.at.x / tileSize), Mathf.FloorToInt(p.at.y / tileSize));
			List<Place> l; if (!byTile.TryGetValue(k, out l)) byTile[k] = l = new List<Place>();
			l.Add(p);
		}
	}
	static long Key(int ix, int iz) { return ((long)ix << 32) ^ (uint)iz; }

	static void Mats()
	{
		if (mats != null) return;
		Shader lit = Shader.Find("Universal Render Pipeline/Lit");
		mats = new Material[5 + Umbrella.Length];
		mats[0] = Lit(lit, new Color(0.45f, 0.32f, 0.2f), 0.1f, 0f);
		mats[1] = Lit(lit, new Color(0.42f, 0.44f, 0.45f), 0.35f, 0.5f);
		mats[2] = Lit(lit, new Color(0.55f, 0.57f, 0.58f), 0.3f, 0.6f);
		mats[3] = Lit(lit, new Color(0.9f, 0.9f, 0.88f), 0.2f, 0f);
		mats[4] = Lit(lit, new Color(0.7f, 0.5f, 0.24f), 0.1f, 0f);
		for (int i = 0; i < Umbrella.Length; i++) mats[5 + i] = Lit(lit, Umbrella[i], 0.15f, 0f);
	}
	static Material Lit(Shader s, Color c, float smooth, float metallic)
	{
		var m = new Material(s); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metallic);
		m.enableInstancing = true; return m;
	}

	// called by KinshasaWorld.Show for a near tile
	public static void Build(int ix, int iz, WorldTile tile, Transform parent, float yOff)
	{
		if (Off || tile == null || tile.roads == null) return;
		if (byTile == null || loadedFor != tile.size) Load(tile.size);
		List<Place> list; if (!byTile.TryGetValue(Key(ix, iz), out list)) return;
		Mats();
		Vector2 o = new Vector2(ix * tile.size, iz * tile.size);
		foreach (Place p in list)
		{
			Vector2 l = p.at - o;
			if (p.market) Market(tile, parent, yOff, l, p.radius, p.name);
			else Stop(tile, parent, yOff, l, p.name);
		}
		Debug.Log("TOSAKANA-STREETPLACES tile " + ix + "_" + iz + ": " + list.Count + " places; so far " + Stops + " bus stops, " + Markets + " markets with " + Stalls + " stalls, " + StopsNoStreet + " stops with no street near");
	}

	// ---------- bus stops ----------
	static void Stop(WorldTile t, Transform parent, float yOff, Vector2 at, string name)
	{
		// the nearest driven street (not paths) within 40 m: the shelter stands at its edge, facing it
		float best = 40f; Vector2 near = at, dir = Vector2.right; float half = 3f;
		foreach (WorldTile.Road r in t.roads)
		{
			if (r.cls == 0 || r.cls > 7 || r.pts == null) continue;
			for (int i = 1; i < r.pts.Length; i++)
			{
				Vector2 a = r.pts[i - 1], b = r.pts[i], ab = b - a;
				float len2 = ab.sqrMagnitude; if (len2 < 0.01f) continue;
				Vector2 q = a + ab * Mathf.Clamp01(Vector2.Dot(at - a, ab) / len2);
				float d = (q - at).magnitude;
				if (d < best) { best = d; near = q; dir = ab.normalized; half = r.width * 0.5f; }
			}
		}
		if (best >= 40f) { StopsNoStreet++; return; }
		Vector2 side = new Vector2(-dir.y, dir.x);
		if (Vector2.Dot(at - near, side) < 0f) side = -side;   // (the side of the street the stop is mapped on)
		Vector2 pos = near + side * (half + 1.6f);
		if (InsideBuilding(t, pos)) pos = near + side * (half + 0.9f);
		float y = Ground(t, pos, yOff);
		var go = new GameObject("Bus Stop" + (string.IsNullOrEmpty(name) ? "" : " " + name));
		go.transform.SetParent(parent, false);
		go.transform.localPosition = new Vector3(pos.x, y, pos.y);
		go.transform.localRotation = Quaternion.LookRotation(new Vector3(-side.x, 0f, -side.y));   // (open towards the street)
		var mb = new Boxes(4);
		// shelter: 4 posts, a back panel, a sloped roof sheet, a bench; a sign post at the kerb end
		float w = 3.2f, dpt = 1.5f;
		for (int i = 0; i < 4; i++) mb.Box(1, new Vector3((i & 1) == 0 ? -w / 2 : w / 2, 1.2f, (i & 2) == 0 ? -dpt / 2 : dpt / 2), new Vector3(0.08f, 2.4f, 0.08f));
		mb.Box(1, new Vector3(0f, 1.25f, -dpt / 2), new Vector3(w, 1.5f, 0.04f));
		mb.Box(2, new Vector3(0f, 2.5f, 0f), new Vector3(w + 0.4f, 0.05f, dpt + 0.5f), Quaternion.Euler(-6f, 0f, 0f));
		mb.Box(0, new Vector3(0f, 0.45f, -dpt / 2 + 0.3f), new Vector3(w - 0.4f, 0.06f, 0.4f));
		mb.Box(1, new Vector3(w / 2 + 0.7f, 1.3f, dpt / 2 + 0.2f), new Vector3(0.07f, 2.6f, 0.07f));
		mb.Box(3, new Vector3(w / 2 + 0.7f, 2.4f, dpt / 2 + 0.2f), new Vector3(0.5f, 0.5f, 0.03f));
		mb.Make(go, new[] { mats[0], mats[1], mats[2], mats[3] });
		var c = go.AddComponent<BoxCollider>(); c.center = new Vector3(0f, 1.25f, -dpt / 2); c.size = new Vector3(w, 2.5f, 0.15f);
		var c2 = go.AddComponent<BoxCollider>(); c2.center = new Vector3(0f, 0.25f, -dpt / 2 + 0.3f); c2.size = new Vector3(w - 0.4f, 0.5f, 0.4f);
		Stops++;
	}

	// ---------- markets ----------
	static void Market(WorldTile t, Transform parent, float yOff, Vector2 at, float radius, string name)
	{
		var rnd = new System.Random(Mathf.RoundToInt(at.x * 7f + at.y * 13f));
		float yaw = (float)rnd.NextDouble() * 90f;
		Quaternion q = Quaternion.Euler(0f, yaw, 0f);
		float y0 = Ground(t, at, yOff);
		var go = new GameObject("Market" + (string.IsNullOrEmpty(name) ? "" : " " + name));
		go.transform.SetParent(parent, false);
		go.transform.localPosition = new Vector3(at.x, y0, at.y);
		go.transform.localRotation = q;
		var mb = new Boxes(5 + Umbrella.Length);
		int n = 0, max = Mathf.Clamp(Mathf.RoundToInt(Mathf.PI * radius * radius / 30f), 6, 90);
		const float step = 4.2f;
		int cells = Mathf.CeilToInt(radius / step);
		// the cells from the middle outwards: a big market fills its heart first, not one edge
		var cand = new List<Vector2>();
		for (int gz = -cells; gz <= cells; gz++)
			for (int gx = -cells; gx <= cells; gx++)
			{
				Vector2 c0 = new Vector2(gx * step + (float)(rnd.NextDouble() - 0.5) * 0.8f, gz * step + ((gx & 1) == 0 ? 0f : step * 0.5f));
				if (c0.magnitude <= radius) cand.Add(c0);
			}
		cand.Sort((a, b) => a.sqrMagnitude.CompareTo(b.sqrMagnitude));
		foreach (Vector2 lc in cand)
			{
				if (n >= max) break;
				Vector3 w3 = q * new Vector3(lc.x, 0f, lc.y);
				Vector2 p = at + new Vector2(w3.x, w3.z);
				if (p.x < 1f || p.y < 1f || p.x > t.size - 1f || p.y > t.size - 1f) continue;
				if (NearStreet(t, p, 2.6f) || InsideBuilding(t, p)) continue;
				float y = Ground(t, p, yOff) - y0;
				if (Mathf.Abs(y) > 1.5f) continue;   // (too steep a slope for a table)
				Stall(mb, new Vector3(lc.x, y, lc.y), (float)rnd.NextDouble() * 360f, 5 + rnd.Next(Umbrella.Length), rnd);
				var c = go.AddComponent<BoxCollider>(); c.center = new Vector3(lc.x, y + 0.45f, lc.y); c.size = new Vector3(1.8f, 0.9f, 1.8f);
				n++;
			}
		if (n == 0) { Object.Destroy(go); return; }
		var all = new Material[mats.Length]; System.Array.Copy(mats, all, mats.Length);
		mb.Make(go, all);
		Markets++; Stalls += n;
	}

	static void Stall(Boxes mb, Vector3 at, float turn, int cloth, System.Random rnd)
	{
		Quaternion r = Quaternion.Euler(0f, turn, 0f);
		mb.Box(0, at + new Vector3(0f, 0.8f, 0f), new Vector3(1.6f, 0.06f, 1.0f), r);
		for (int i = 0; i < 4; i++) mb.Box(0, at + r * new Vector3((i & 1) == 0 ? -0.72f : 0.72f, 0.4f, (i & 2) == 0 ? -0.42f : 0.42f), new Vector3(0.06f, 0.8f, 0.06f), r);
		for (int g = 0; g < 3; g++)   // goods: heaps and basins on the table
		{
			float s = 0.22f + (float)rnd.NextDouble() * 0.18f;
			mb.Box(4, at + r * new Vector3(-0.5f + g * 0.5f, 0.83f + s * 0.5f, (float)(rnd.NextDouble() - 0.5) * 0.4f), new Vector3(s * 1.4f, s, s * 1.2f), r);
		}
		mb.Box(1, at + new Vector3(0f, 1.25f, 0f), new Vector3(0.05f, 2.5f, 0.05f));
		// umbrella: a flat octagon, slightly domed
		for (int k = 0; k < 4; k++) mb.Box(cloth, at + new Vector3(0f, 2.45f, 0f), new Vector3(2.6f, 0.08f, 1.08f), Quaternion.Euler(0f, turn + k * 45f, 0f));
	}

	// ---------- tile tests ----------
	static float Ground(WorldTile t, Vector2 p, float yOff) { return t.Height(p.x, p.y, yOff); }

	static bool NearStreet(WorldTile t, Vector2 p, float margin)
	{
		foreach (WorldTile.Road r in t.roads)
		{
			if (r.pts == null || r.cls >= 10) continue;   // (footpaths may cross a market)
			float lim = r.width * 0.5f + margin;
			for (int i = 1; i < r.pts.Length; i++)
			{
				Vector2 a = r.pts[i - 1], b = r.pts[i], ab = b - a;
				float len2 = ab.sqrMagnitude; if (len2 < 0.01f) continue;
				Vector2 q = a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
				if ((q - p).sqrMagnitude < lim * lim) return true;
			}
		}
		return false;
	}

	static bool InsideBuilding(WorldTile t, Vector2 p)
	{
		if (t.buildings == null) return false;
		foreach (WorldTile.Building b in t.buildings)
		{
			Vector2[] v = b.pts; if (v == null || v.Length < 3) continue;
			bool inside = false;
			for (int i = 0, j = v.Length - 1; i < v.Length; j = i++)
				if ((v[i].y > p.y) != (v[j].y > p.y) && p.x < (v[j].x - v[i].x) * (p.y - v[i].y) / (v[j].y - v[i].y) + v[i].x) inside = !inside;
			if (inside) return true;
		}
		return false;
	}

	// ---------- mesh of boxes, one submesh per material ----------
	class Boxes
	{
		readonly List<Vector3> v = new List<Vector3>(); readonly List<Vector3> nm = new List<Vector3>();
		readonly List<int>[] sub;
		public Boxes(int subs) { sub = new List<int>[subs]; for (int i = 0; i < subs; i++) sub[i] = new List<int>(); }
		public void Box(int s, Vector3 c, Vector3 size) { Box(s, c, size, Quaternion.identity); }
		public void Box(int s, Vector3 c, Vector3 size, Quaternion r)
		{
			Vector3 h = size * 0.5f;
			for (int f = 0; f < 6; f++)
			{
				Vector3 n = f == 0 ? Vector3.right : f == 1 ? Vector3.left : f == 2 ? Vector3.up : f == 3 ? Vector3.down : f == 4 ? Vector3.forward : Vector3.back;
				Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up, w = Vector3.Cross(n, u);
				int b = v.Count;
				for (int k = 0; k < 4; k++)
				{
					float su = (k & 1) == 0 ? -1f : 1f, sw = (k & 2) == 0 ? -1f : 1f;
					Vector3 lp = Vector3.Scale(n + u * su + w * sw, h);
					v.Add(c + r * lp); nm.Add(r * n);
				}
				sub[s].AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 });   // (clockwise seen from outside: Unity's front face)
			}
		}
		public void Make(GameObject go, Material[] m)
		{
			var mesh = new Mesh { name = go.name };
			if (v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
			mesh.SetVertices(v); mesh.SetNormals(nm);
			var used = new List<Material>(); int si = 0;
			for (int i = 0; i < sub.Length; i++) if (sub[i].Count > 0) si++;
			mesh.subMeshCount = si; si = 0;
			for (int i = 0; i < sub.Length; i++) { if (sub[i].Count == 0) continue; mesh.SetTriangles(sub[i], si++, false); used.Add(m[i]); }
			mesh.RecalculateBounds();
			go.AddComponent<MeshFilter>().sharedMesh = mesh;
			var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = used.ToArray(); mr.shadowCastingMode = ShadowCastingMode.On;
		}
	}
}
