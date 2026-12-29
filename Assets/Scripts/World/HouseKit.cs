using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// V20: detailed Kinshasa houses (Naija Surulere Free Pack by Melange Studio, Fab Standard License; made game-ready by
// tools/blender/env/make_houses.py and Editor/V20HouseSetup) standing on real OpenStreetMap outlines.
// WorldMesher picks the buildings a house fits (same place, size and direction) and puts their plain boxes in a separate
// "Houses" mesh per tile. Here, near you, those boxes are hidden (their colliders stay) and the houses are drawn with GPU
// instancing: a few dozen draw calls for thousands of houses, four detail levels by distance, only the ones in view.
// Without the house prefabs in the build nothing changes (WorldMesher.HouseSizes stays null).
public class HouseKit : MonoBehaviour
{
	public static HouseKit Instance { get; private set; }
	static readonly string[] Types = { "Bungalow_3Bed", "FaceMeIFaceYou", "Duplex", "BlockOfFlats_3Storey" };
	public static bool Off = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-noHouses") >= 0;   // (speed tests)

	// (speed tests: which part of the houses costs what) -houseShadowLod N: only levels below N throw shadows (normal 3);
	// -houseNoFar: the far level is not drawn (leaves holes: tests only); -houseNoCards; -houseNoTint: one plain call per part
	static string Arg(string a) { string[] g = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(g, a); return i >= 0 && i + 1 < g.Length ? g[i + 1] : null; }
	static bool Has(string a) { return System.Array.IndexOf(System.Environment.GetCommandLineArgs(), a) >= 0; }
	public static int ShadowLevels = Arg("-houseShadowLod") != null ? int.Parse(Arg("-houseShadowLod")) : 3;
	static readonly bool LogEvery = Has("-houseLog"); float nextLog;
	public static bool NoFar = Has("-houseNoFar"), NoCards = Has("-houseNoCards"), NoTint = Has("-houseNoTint");
	public static bool FarBoxes = Has("-houseFarBoxes");   // (being measured: off until it is proven)
	public float detailRadius = 650f;
	float baseDetail = -1f;
	public void ApplyGraphics() { if (baseDetail < 0f) baseDetail = detailRadius; detailRadius = baseDetail * (GameSettings.Level == 2 ? 1f : GameSettings.Level == 1 ? 0.8f : 0.62f); }            // tiles whose middle is this close show houses instead of boxes
	static readonly float[] LodDist = { 45f, 130f, 340f };   // LOD0 up to 45 m, LOD1 to 130 m, LOD2 to 340 m, then LOD3

	// local: each part's place in the house (the import turns the models -90 degrees: a bare mesh would lie on its side)
	class Kind { public Mesh[] mesh = new Mesh[4]; public Material[][] mats = new Material[4][]; public Material[][] tintMats = new Material[4][]; public Matrix4x4[] local = new Matrix4x4[4]; public Mesh cards; public Material[] cardMats; public Matrix4x4 cardLocal = Matrix4x4.identity; }
	readonly List<Kind> kinds = new List<Kind>();

	class Tile { public Transform t; public MeshRenderer boxes; public List<WorldMesher.HousePlace> places; public bool detailed; }
	readonly Dictionary<long, Tile> tiles = new Dictionary<long, Tile>();
	static readonly List<long> forgotten = new List<long>();

	// matrices per type and level (+ cards for the near levels), rebuilt a few times a second
	List<Matrix4x4>[,] draw;
	// V20 step 4: each house's commune colours (CommuneLooks), in the same order as draw: the plaster tint and the roof colour,
	// read per instance by Tosakana/HouseTint, so all the colours of a house type and level still draw in one call
	List<Vector4>[,] wallTint, roofTint;
	readonly Dictionary<Material, Material> tinted = new Dictionary<Material, Material>();
	Material tintBase;
	readonly Matrix4x4[] chunkM = new Matrix4x4[1023];
	readonly Vector4[] chunkT = new Vector4[1023];
	MaterialPropertyBlock mpb;
	static readonly int TintId = Shader.PropertyToID("_Tint");
	float shadowFar = 245f;
	List<Matrix4x4>[] cardDraw;
	readonly Plane[] planes = new Plane[6];
	float nextRebuild; Vector3 lastCam;
	public int Shown { get; private set; }
	public int Total { get; private set; }

	public static void Ensure()
	{
		if (Instance != null || Off) return;
		GameObject go = new GameObject("House Kit");
		HouseKit k = go.AddComponent<HouseKit>();
		if (!k.Load()) { Destroy(go); WorldMesher.HouseSizes = null; return; }
		Instance = k;
	}

	public static void Forget(long key) { if (Instance != null) Instance.Remove(key); }

	bool Load()
	{
		Vector2[] sizes = new Vector2[Types.Length];
		int found = 0;
		for (int i = 0; i < Types.Length; i++)
		{
			Kind k = new Kind();
			kinds.Add(k);
			GameObject pf = Resources.Load<GameObject>("V20Houses/" + Types[i]);
			if (pf == null) continue;
			foreach (MeshRenderer r in pf.GetComponentsInChildren<MeshRenderer>(true))
			{
				MeshFilter f = r.GetComponent<MeshFilter>();
				if (f == null || f.sharedMesh == null) continue;
				Matrix4x4 loc = pf.transform.worldToLocalMatrix * r.transform.localToWorldMatrix;
				for (int l = 0; l < 4; l++) if (r.name == "House_LOD" + l) { k.mesh[l] = f.sharedMesh; k.mats[l] = r.sharedMaterials; k.local[l] = loc; }
				if (r.name == "Cards_LOD0") { k.cards = f.sharedMesh; k.cardMats = r.sharedMaterials; k.cardLocal = loc; }
			}
			if (k.mesh[0] == null) continue;
			for (int l = 1; l < 4; l++) if (k.mesh[l] == null) { k.mesh[l] = k.mesh[l - 1]; k.mats[l] = k.mats[l - 1]; k.local[l] = k.local[l - 1]; }
			foreach (Material[] ms in k.mats) foreach (Material m in ms) if (m != null) m.enableInstancing = true;
			for (int l = 0; l < 4; l++) k.tintMats[l] = Tinted(k.mats[l]);
			if (k.cardMats != null) foreach (Material m in k.cardMats) if (m != null) m.enableInstancing = true;
			Bounds b = HouseSpace(k.local[0], k.mesh[0].bounds);
			sizes[i] = new Vector2(b.size.x, b.size.z);
			// (the model's middle at ground level: the mesher places houses by the outline's middle)
			Matrix4x4 centre = Matrix4x4.Translate(new Vector3(-b.center.x, -b.min.y, -b.center.z));
			for (int l = 0; l < 4; l++) k.local[l] = centre * k.local[l];
			k.cardLocal = centre * k.cardLocal;
			// V20p: the far level (past 340 m) was a copy of level 2 (2,000-8,700 triangles a house, often a thousand houses
			// in view). Now it is the house's own shape as a painted box with its roof: 18-30 triangles, same colours.
			if (FarBoxes) { Mesh far = FarBox(HouseSpace(k.local[2], k.mesh[2].bounds), i == 3); if (far != null) { k.mesh[3] = far; k.local[3] = Matrix4x4.identity; k.mats[3] = FarMats(); k.tintMats[3] = k.mats[3]; } }
			found++;
		}
		if (found == 0) return false;
		WorldMesher.HouseSizes = sizes;
		draw = new List<Matrix4x4>[Types.Length, 5];   // (slot 4: LOD2 houses beyond the shadow distance, drawn without shadows)
		int looks = CommuneLooks.HouseLooks;
		wallTint = new List<Vector4>[Types.Length, 5]; roofTint = new List<Vector4>[Types.Length, 5];
		for (int i = 0; i < Types.Length; i++) for (int l = 0; l < 5; l++) { wallTint[i, l] = new List<Vector4>(); roofTint[i, l] = new List<Vector4>(); }
		cardDraw = new List<Matrix4x4>[Types.Length];
		for (int i = 0; i < Types.Length; i++) { cardDraw[i] = new List<Matrix4x4>(); for (int l = 0; l < 5; l++) draw[i, l] = new List<Matrix4x4>(); }
		string s = "";
		for (int i = 0; i < Types.Length; i++) s += Types[i] + " " + sizes[i].x.ToString("0.0") + " x " + sizes[i].y.ToString("0.0") + " m; ";
		Debug.Log("TOSAKANA-HOUSES " + found + " house types: " + s);
		return true;
	}

	// the far box: walls up to the eaves, then a ridge roof along the long side (the block of flats: a flat roof)
	static Mesh FarBox(Bounds b, bool flat)
	{
		if (b.size.x < 1f || b.size.z < 1f) return null;
		float x0 = b.min.x, x1 = b.max.x, z0 = b.min.z, z1 = b.max.z, y0 = b.min.y, h = b.size.y;
		float eave = flat ? b.max.y : y0 + h * 0.72f, top = b.max.y;
		var v = new List<Vector3>(); var n = new List<Vector3>(); var walls = new List<int>(); var roof = new List<int>();
		void Quad(List<int> to, Vector3 a, Vector3 bb, Vector3 c, Vector3 d)
		{
			Vector3 nn = Vector3.Cross(bb - a, c - a).normalized; int i = v.Count;
			v.Add(a); v.Add(bb); v.Add(c); v.Add(d); for (int k = 0; k < 4; k++) n.Add(nn);
			to.Add(i); to.Add(i + 1); to.Add(i + 2); to.Add(i); to.Add(i + 2); to.Add(i + 3);
		}
		void Tri(List<int> to, Vector3 a, Vector3 bb, Vector3 c)
		{
			Vector3 nn = Vector3.Cross(bb - a, c - a).normalized; int i = v.Count;
			v.Add(a); v.Add(bb); v.Add(c); for (int k = 0; k < 3; k++) n.Add(nn);
			to.Add(i); to.Add(i + 1); to.Add(i + 2);
		}
		// walls (clockwise seen from outside, Unity's front faces)
		Quad(walls, new Vector3(x0, y0, z0), new Vector3(x0, eave, z0), new Vector3(x1, eave, z0), new Vector3(x1, y0, z0));
		Quad(walls, new Vector3(x1, y0, z0), new Vector3(x1, eave, z0), new Vector3(x1, eave, z1), new Vector3(x1, y0, z1));
		Quad(walls, new Vector3(x1, y0, z1), new Vector3(x1, eave, z1), new Vector3(x0, eave, z1), new Vector3(x0, y0, z1));
		Quad(walls, new Vector3(x0, y0, z1), new Vector3(x0, eave, z1), new Vector3(x0, eave, z0), new Vector3(x0, y0, z0));
		if (flat) Quad(roof, new Vector3(x0, top, z0), new Vector3(x0, top, z1), new Vector3(x1, top, z1), new Vector3(x1, top, z0));
		else if (b.size.x >= b.size.z)
		{
			float zm = (z0 + z1) * 0.5f;   // ridge along x
			Quad(roof, new Vector3(x0, eave, z0), new Vector3(x0, top, zm), new Vector3(x1, top, zm), new Vector3(x1, eave, z0));
			Quad(roof, new Vector3(x1, eave, z1), new Vector3(x1, top, zm), new Vector3(x0, top, zm), new Vector3(x0, eave, z1));
			Tri(walls, new Vector3(x0, eave, z1), new Vector3(x0, top, zm), new Vector3(x0, eave, z0));
			Tri(walls, new Vector3(x1, eave, z0), new Vector3(x1, top, zm), new Vector3(x1, eave, z1));
		}
		else
		{
			float xm = (x0 + x1) * 0.5f;   // ridge along z
			Quad(roof, new Vector3(x1, eave, z0), new Vector3(xm, top, z0), new Vector3(xm, top, z1), new Vector3(x1, eave, z1));
			Quad(roof, new Vector3(x0, eave, z1), new Vector3(xm, top, z1), new Vector3(xm, top, z0), new Vector3(x0, eave, z0));
			Tri(walls, new Vector3(x0, eave, z0), new Vector3(xm, top, z0), new Vector3(x1, eave, z0));
			Tri(walls, new Vector3(x1, eave, z1), new Vector3(xm, top, z1), new Vector3(x0, eave, z1));
		}
		Mesh m = new Mesh { name = "House far box" };
		m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, new List<Vector2>(new Vector2[v.Count])); m.subMeshCount = 2; m.SetTriangles(walls, 0); m.SetTriangles(roof, 1);
		m.RecalculateBounds();
		return m;
	}

	// the far box's two materials: the house tint shader with the colour replaced by each house's wall / roof colour
	// (names: Draw picks the roof colours for a material named "Roof")
	Material[] farMats;
	Material[] FarMats()
	{
		if (farMats != null) return farMats;
		if (tintBase == null) tintBase = Resources.Load<Material>("World/HouseTint");
		if (tintBase == null) return farMats = new Material[2];
		Material w = new Material(tintBase) { name = "House far walls", enableInstancing = true }, r = new Material(tintBase) { name = "House far Roof", enableInstancing = true };
		w.SetFloat("_Replace", 1f); r.SetFloat("_Replace", 1f);
		w.SetColor("_BaseColor", new Color(0.86f, 0.82f, 0.72f)); r.SetColor("_BaseColor", new Color(0.45f, 0.3f, 0.22f));
		return farMats = new[] { w, r };
	}

	// V20 step 4: for the plaster shell and the roof sheets, a Tosakana/HouseTint copy that takes each house's colour
	// (null: the part keeps its material; all null if the tint shader is missing from the build)
	Material[] Tinted(Material[] mats)
	{
		if (tintBase == null) tintBase = Resources.Load<Material>("World/HouseTint");
		var r = new Material[mats.Length];
		if (tintBase == null || CommuneLooks.Off) return r;
		for (int s = 0; s < mats.Length; s++)
		{
			Material m = mats[s];
			if (m == null) continue;
			bool shell = m.name.Contains("_Shell"), roof = m.name.Contains("Roof");
			if (!shell && !roof) continue;
			Material v;
			if (!tinted.TryGetValue(m, out v))
			{
				v = new Material(tintBase) { name = m.name + " (commune tint)", enableInstancing = true };
				if (m.HasProperty("_BaseMap")) v.SetTexture("_BaseMap", m.GetTexture("_BaseMap"));
				if (m.HasProperty("_BaseColor")) v.SetColor("_BaseColor", m.GetColor("_BaseColor"));
				v.SetFloat("_Replace", roof ? 1f : 0f);
				tinted[m] = v;
			}
			r[s] = v;
		}
		return r;
	}

	static Bounds HouseSpace(Matrix4x4 to, Bounds mb)
	{
		Bounds b = new Bounds(to.MultiplyPoint3x4(mb.min), Vector3.zero);
		for (int i = 0; i < 8; i++)
			b.Encapsulate(to.MultiplyPoint3x4(new Vector3((i & 1) == 0 ? mb.min.x : mb.max.x, (i & 2) == 0 ? mb.min.y : mb.max.y, (i & 4) == 0 ? mb.min.z : mb.max.z)));
		return b;
	}

	public void Add(long key, Transform tile, MeshRenderer boxes, List<WorldMesher.HousePlace> places)
	{
		if (places == null || places.Count == 0) return;
		tiles[key] = new Tile { t = tile, boxes = boxes, places = places };
		Total += places.Count;
		nextRebuild = 0f;
	}

	void Remove(long key)
	{
		Tile t;
		if (!tiles.TryGetValue(key, out t)) return;
		Total -= t.places.Count;
		tiles.Remove(key);
		nextRebuild = 0f;
	}

	public static Camera ViewOverride;   // (the picture tests: cull and pick detail levels for their own camera)
	void LateUpdate()
	{
		System.Diagnostics.Stopwatch pw = PerfClock.Start();
		try { DrawAll(); } finally { PerfClock.Add("houses", pw); }
	}

	void DrawAll()
	{
		Camera cam = ViewOverride != null ? ViewOverride : Camera.main;
		if (cam == null || draw == null) return;
		Vector3 cp = cam.transform.position;
		if (Time.unscaledTime >= nextRebuild || (cp - lastCam).sqrMagnitude > 16f) { System.Diagnostics.Stopwatch rw = PerfClock.Start(); Rebuild(cam); PerfClock.Add("house list", rw); }
		if (LogEvery && Time.unscaledTime >= nextLog) { nextLog = Time.unscaledTime + 10f; Debug.Log("TOSAKANA-HOUSES at " + (cp + FloatingOrigin.WorldOffset).ToString("F0") + ": " + Report()); }
		for (int i = 0; i < kinds.Count; i++)
		{
			Kind k = kinds[i];
			if (k.mesh[0] == null) continue;
			for (int l = 0; l < 4; l++) if (l < 3 || !NoFar) Draw(i, l, k.mesh[l], k.mats[l], NoTint ? null : k.tintMats[l], l, l < ShadowLevels ? ShadowCastingMode.On : ShadowCastingMode.Off, cam);
			Draw(i, 4, k.mesh[2], k.mats[2], NoTint ? null : k.tintMats[2], 2, ShadowCastingMode.Off, cam);   // V20p: past the shadow distance their shadows were never seen
			if (k.cards != null && !NoCards) Draw(k.cards, k.cardMats, cardDraw[i], ShadowCastingMode.Off, cam);
		}
	}

	// a house level: one instanced call per part; the painted parts (shell, roof) with each house's colour, and their
	// shadow drawn once with the plain material (the colour does not change the shadow)
	void Draw(int type, int slot, Mesh mesh, Material[] mats, Material[] tints, int level, ShadowCastingMode shadows, Camera cam)
	{
		List<Matrix4x4> all = draw[type, slot];
		if (all.Count == 0 || mesh == null) return;
		Bounds wb = new Bounds(cam.transform.position, Vector3.one * 2500f);
		for (int s = 0; s < mesh.subMeshCount && s < mats.Length; s++)
		{
			if (mats[s] == null) continue;
			Material t = tints != null && s < tints.Length ? tints[s] : null;
			if (t == null)
			{
				Graphics.RenderMeshInstanced(new RenderParams(mats[s]) { shadowCastingMode = shadows, receiveShadows = true, layer = 0, worldBounds = wb }, mesh, s, all);
				continue;
			}
			if (shadows != ShadowCastingMode.Off)
				Graphics.RenderMeshInstanced(new RenderParams(mats[s]) { shadowCastingMode = ShadowCastingMode.ShadowsOnly, receiveShadows = false, layer = 0, worldBounds = wb }, mesh, s, all);
			List<Vector4> colours = t.name.Contains("Roof") ? roofTint[type, slot] : wallTint[type, slot];
			if (mpb == null) mpb = new MaterialPropertyBlock();
			for (int start = 0; start < all.Count; start += 1023)
			{
				int n = Mathf.Min(1023, all.Count - start);
				all.CopyTo(start, chunkM, 0, n); colours.CopyTo(start, chunkT, 0, n);
				mpb.Clear(); mpb.SetVectorArray(TintId, chunkT);
				Graphics.DrawMeshInstanced(mesh, s, t, chunkM, n, mpb, ShadowCastingMode.Off, true, 0);
			}
		}
	}

	void Draw(Mesh mesh, Material[] mats, List<Matrix4x4> list, ShadowCastingMode shadows, Camera cam)
	{
		if (list.Count == 0 || mesh == null) return;
		for (int s = 0; s < mesh.subMeshCount && s < mats.Length; s++)
		{
			if (mats[s] == null) continue;
			RenderParams rp = new RenderParams(mats[s])
			{
				shadowCastingMode = shadows, receiveShadows = true, layer = 0,
				worldBounds = new Bounds(cam.transform.position, Vector3.one * 2500f)   // (each house was already culled on its own)
			};
			Graphics.RenderMeshInstanced(rp, mesh, s, list);
		}
	}

	void Rebuild(Camera cam)
	{
		nextRebuild = Time.unscaledTime + 0.25f;
		Vector3 cp = cam.transform.position; lastCam = cp;
		shadowFar = QualitySettings.shadowDistance + 25f;   // (+25 m: a tall house just past the line still throws its shadow inside it)
		GeometryUtility.CalculateFrustumPlanes(cam, planes);
		for (int i = 0; i < kinds.Count; i++) { cardDraw[i].Clear(); for (int l = 0; l < 5; l++) { draw[i, l].Clear(); wallTint[i, l].Clear(); roofTint[i, l].Clear(); } }
		int shown = 0;
		forgotten.Clear();
		foreach (KeyValuePair<long, Tile> kv in tiles)
		{
			Tile t = kv.Value;
			if (t.t == null) { forgotten.Add(kv.Key); continue; }
			Vector3 mid = t.t.position + new Vector3(256f, 0, 256f);
			bool detail = (new Vector2(mid.x - cp.x, mid.z - cp.z)).magnitude < detailRadius;
			if (detail != t.detailed) { t.detailed = detail; if (t.boxes != null) t.boxes.enabled = !detail; }
			if (!detail) continue;
			Vector3 o = t.t.position;
			for (int j = 0; j < t.places.Count; j++)
			{
				WorldMesher.HousePlace h = t.places[j];
				Vector3 p = o + h.pos;
				// in view (with room for shadows falling into it)
				bool inView = true;
				for (int q = 0; q < 6; q++) if (planes[q].GetDistanceToPoint(p + Vector3.up * 5f) < -22f) { inView = false; break; }
				if (!inView) continue;
				float d = Vector3.Distance(cp, p);
				int l = d < LodDist[0] ? 0 : d < LodDist[1] ? 1 : d < LodDist[2] ? 2 : 3;
				Matrix4x4 m = Matrix4x4.TRS(p, Quaternion.Euler(0, h.yaw, 0), h.scale);
				Kind kk = kinds[h.type];
				int slot = l == 2 && d > shadowFar ? 4 : l;
				Matrix4x4 w = m * kk.local[l];
				draw[h.type, slot].Add(w);
				int lk = Mathf.Min(h.look, CommuneLooks.HouseLooks - 1);
				wallTint[h.type, slot].Add(CommuneLooks.HouseWall[lk]); roofTint[h.type, slot].Add(CommuneLooks.HouseRoof[lk]);
				if (l <= 1) cardDraw[h.type].Add(m * kk.cardLocal);
				shown++;
			}
		}
		foreach (long k in forgotten) Remove(k);
		Shown = shown;
	}

	System.Collections.IEnumerator Start()
	{
		for (int i = 0; i < 3; i++)
		{
			yield return new WaitForSecondsRealtime(i == 0 ? 20f : 40f);
			int det = 0; foreach (Tile t in tiles.Values) if (t.detailed) det++;
			Debug.Log("TOSAKANA-HOUSES " + Report() + " (" + tiles.Count + " tiles with houses, " + det + " showing them)");
		}
	}

	// for the film: the nearest house standing on a real outline (world position and the direction it faces)
	public bool Nearest(Vector3 from, out Vector3 pos, out float yaw)
	{
		pos = Vector3.zero; yaw = 0f; float best = float.MaxValue;
		foreach (Tile t in tiles.Values)
		{
			if (t.t == null) continue;
			foreach (WorldMesher.HousePlace h in t.places)
			{
				Vector3 p = t.t.position + h.pos;
				float d = (p - from).sqrMagnitude;
				if (d < best) { best = d; pos = p; yaw = h.yaw; }
			}
		}
		return best < float.MaxValue;
	}

	// V20p, for the speed checks: triangles the houses draw per frame (camera) and the share that also goes into the shadow maps
	public long DrawnTriangles(out long shadowTris)
	{
		long all = 0; shadowTris = 0;
		for (int i = 0; i < kinds.Count; i++)
			for (int l = 0; l < 4; l++)
			{
				Mesh m = kinds[i].mesh[l];
				if (m == null) continue;
				long n = 0; for (int s = 0; s < m.subMeshCount; s++) n += (long)m.GetIndexCount(s) / 3;
				all += n * draw[i, l].Count;
				if (l <= 2) shadowTris += n * draw[i, l].Count;
				if (l == 2) all += n * draw[i, 4].Count;
			}
		return all;
	}
	public string Report() { return Total + " detailed houses on real outlines nearby, " + Shown + " in view" + Levels(); }
	string Levels()
	{
		if (draw == null) return "";
		int[] n = new int[5]; long tri = 0;
		for (int i = 0; i < kinds.Count; i++) for (int l = 0; l < 5; l++) { n[l] += draw[i, l].Count; Mesh m = kinds[i].mesh[l == 4 ? 2 : l]; if (m != null) tri += (long)draw[i, l].Count * TriCount(m); }
		return " (levels " + n[0] + "/" + n[1] + "/" + n[2] + "+" + n[4] + " no shadow/" + n[3] + ", " + (tri / 1000) + "k triangles)";
	}
	readonly Dictionary<Mesh, long> tris = new Dictionary<Mesh, long>();
	long TriCount(Mesh m) { long t; if (!tris.TryGetValue(m, out t)) { t = 0; for (int s = 0; s < m.subMeshCount; s++) t += m.GetIndexCount(s) / 3; tris[m] = t; } return t; }
}
