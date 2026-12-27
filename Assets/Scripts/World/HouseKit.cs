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

	public float detailRadius = 650f;
	float baseDetail = -1f;
	public void ApplyGraphics() { if (baseDetail < 0f) baseDetail = detailRadius; detailRadius = baseDetail * (GameSettings.Level == 2 ? 1f : GameSettings.Level == 1 ? 0.8f : 0.62f); }            // tiles whose middle is this close show houses instead of boxes
	static readonly float[] LodDist = { 45f, 130f, 340f };   // LOD0 up to 45 m, LOD1 to 130 m, LOD2 to 340 m, then LOD3

	// local: each part's place in the house (the import turns the models -90 degrees: a bare mesh would lie on its side)
	class Kind { public Mesh[] mesh = new Mesh[4]; public Material[][] mats = new Material[4][]; public Matrix4x4[] local = new Matrix4x4[4]; public Mesh cards; public Material[] cardMats; public Matrix4x4 cardLocal = Matrix4x4.identity; }
	readonly List<Kind> kinds = new List<Kind>();

	class Tile { public Transform t; public MeshRenderer boxes; public List<WorldMesher.HousePlace> places; public bool detailed; }
	readonly Dictionary<long, Tile> tiles = new Dictionary<long, Tile>();
	static readonly List<long> forgotten = new List<long>();

	// matrices per type and level (+ cards for the near levels), rebuilt a few times a second
	List<Matrix4x4>[,] draw;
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
			if (k.cardMats != null) foreach (Material m in k.cardMats) if (m != null) m.enableInstancing = true;
			Bounds b = HouseSpace(k.local[0], k.mesh[0].bounds);
			sizes[i] = new Vector2(b.size.x, b.size.z);
			// (the model's middle at ground level: the mesher places houses by the outline's middle)
			Matrix4x4 centre = Matrix4x4.Translate(new Vector3(-b.center.x, -b.min.y, -b.center.z));
			for (int l = 0; l < 4; l++) k.local[l] = centre * k.local[l];
			k.cardLocal = centre * k.cardLocal;
			found++;
		}
		if (found == 0) return false;
		WorldMesher.HouseSizes = sizes;
		draw = new List<Matrix4x4>[Types.Length, 5];   // (slot 4: LOD2 houses beyond the shadow distance, drawn without shadows)
		cardDraw = new List<Matrix4x4>[Types.Length];
		for (int i = 0; i < Types.Length; i++) { cardDraw[i] = new List<Matrix4x4>(); for (int l = 0; l < 5; l++) draw[i, l] = new List<Matrix4x4>(); }
		string s = "";
		for (int i = 0; i < Types.Length; i++) s += Types[i] + " " + sizes[i].x.ToString("0.0") + " x " + sizes[i].y.ToString("0.0") + " m; ";
		Debug.Log("TOSAKANA-HOUSES " + found + " house types: " + s);
		return true;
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

	void LateUpdate()
	{
		Camera cam = Camera.main;
		if (cam == null || draw == null) return;
		Vector3 cp = cam.transform.position;
		if (Time.unscaledTime >= nextRebuild || (cp - lastCam).sqrMagnitude > 16f) Rebuild(cam);
		for (int i = 0; i < kinds.Count; i++)
		{
			Kind k = kinds[i];
			if (k.mesh[0] == null) continue;
			for (int l = 0; l < 4; l++) Draw(k.mesh[l], k.mats[l], draw[i, l], l <= 2 ? ShadowCastingMode.On : ShadowCastingMode.Off, cam);
			Draw(k.mesh[2], k.mats[2], draw[i, 4], ShadowCastingMode.Off, cam);   // V20p: past the shadow distance their shadows were never seen
			if (k.cards != null) Draw(k.cards, k.cardMats, cardDraw[i], ShadowCastingMode.Off, cam);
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
		for (int i = 0; i < kinds.Count; i++) { cardDraw[i].Clear(); for (int l = 0; l < 5; l++) draw[i, l].Clear(); }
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
				draw[h.type, l == 2 && d > shadowFar ? 4 : l].Add(m * kk.local[l]);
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
	public string Report() { return Total + " detailed houses on real outlines nearby, " + Shown + " in view"; }
}
