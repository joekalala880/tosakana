using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

// Version 18: the streamed Kinshasa world around the hand-built Gombe.
// Tiles of 512 m (made by tools/world/tiler.py from OpenStreetMap, Copernicus DEM and ESA WorldCover) are read and
// turned into meshes on worker threads, then uploaded on the main thread within a few milliseconds per frame.
//   ring 0 (<= 1.1 km): ground, roads, every building, collisions near you
//   ring 1 (<= 3.2 km): a lighter ground and the bigger buildings, no shadows
// It starts by itself in the Gombe scene when the world files are there (StreamingAssets/World/<region>).
public class KinshasaWorld : MonoBehaviour
{
	public static KinshasaWorld Instance { get; private set; }
	public static bool Disabled;
	public string region = "core";
	public float nearRadius = 1100f, farRadius = 3200f, colliderRadius = 700f;
	float baseNear = -1f, baseFar;
	// V20: the graphics level sets how far the detailed and the far world reach (High = as designed)
	public void ApplyGraphics()
	{
		if (baseNear < 0f) { baseNear = nearRadius; baseFar = farRadius; }
		nearRadius = baseNear * GameSettings.Reach; farRadius = baseFar * GameSettings.Reach;
	}
	public float uploadBudgetMs = 3f;
	public int maxJobs = 4;

	class TileState
	{
		public int ix, iz, lod = -1, wantLod = -1;
		public bool busy, collider;
		public GameObject go;
		public WorldTile data;
		public int buildings, roads, triangles;
	}

	float tileSize = 512f, yOffset;
	public float YOffset { get { return yOffset; } }
	string dir;
	WorldLook look;
	WorldMesher mesher;
	readonly Dictionary<long, TileState> tiles = new Dictionary<long, TileState>();
	readonly ConcurrentQueue<WorldMesher.Result> done = new ConcurrentQueue<WorldMesher.Result>();
	readonly ConcurrentQueue<KeyValuePair<long, int>> baked = new ConcurrentQueue<KeyValuePair<long, int>>();
	readonly ConcurrentQueue<string> errors = new ConcurrentQueue<string>();
	int jobs;
	float timer;
	readonly HashSet<long> candidates = new HashSet<long>(), active = new HashSet<long>();
	Transform root;
	readonly Stopwatch watch = new Stopwatch();

	// what the benchmarks and tests read
	public bool Settled { get; private set; }
	public int TileCount { get { return tiles.Count; } }
	public int LoadedNear { get; private set; }
	public int LoadedFar { get; private set; }
	public int BuildingsShown { get; private set; }
	public int TrianglesShown { get; private set; }
	public float WorstUploadMs { get; private set; }
	public int UploadsThisFrame { get; private set; }
	public int CollidersThisFrame { get; private set; }
	public bool PlannedThisFrame { get; private set; }
	public float PlanMs { get; private set; }
	public int UnloadsThisFrame { get; private set; }
	public int DropsThisFrame { get; private set; }
	public float AverageBuildMs { get; private set; }
	int builds; double buildMsTotal;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	static void Boot() { SceneManager.sceneLoaded += (s, m) => TryStart(); TryStart(); }

	public static void TryStart()
	{
		if (Instance != null || Disabled) return;
		if (FindObjectOfType<BenchmarkPlay>() == null) return;
		string d = Path.Combine(Application.streamingAssetsPath, "World", Region());   // (target4250, else core)
		if (!File.Exists(Path.Combine(d, "manifest.json"))) return;
		GameObject go = new GameObject("Kinshasa World");
		if (FindObjectOfType<FloatingOrigin>() == null) go.AddComponent<FloatingOrigin>();
		go.AddComponent<KinshasaWorld>();
		if (AdSystem.Wanted) go.AddComponent<AdSystem>();   // Version 19: ad slots (-noAds to leave them out)
	}

	// which region to stream: -tosakanaRegion <name> on the command line, else "core"
	public static string Region()
	{
		string[] a = System.Environment.GetCommandLineArgs();
		int i = System.Array.IndexOf(a, "-tosakanaRegion");
		if (i >= 0 && i + 1 < a.Length) return a[i + 1];
		// the biggest region that is in the game: the 4,250 km2 target if its tiles are there, else the urban core
		return File.Exists(Path.Combine(Application.streamingAssetsPath, "World", "target4250", "manifest.json")) ? "target4250" : "core";
	}

	void Awake()
	{
		ApplyGraphics();
		FeedbackPanel.Ensure();   // V20: F1 = report a bug, suggest, rate
		Instance = this;
		// V20p: where the hand-built Gombe's flat ground is: the streamed world puts no buildings or streets of its own there.
		// The same corners GombeBuilder used (-4.335 / 15.255 to -4.288 / 15.340, 60 m in), so it never depends on finding the scene
		// object (the first try read it from the scene and the rectangle was still empty when the tiles were made)
		{
			Vector3 sw = WorldFrame.ToWorld(-4.335, 15.255), ne = WorldFrame.ToWorld(-4.288, 15.340);
			float x0 = Mathf.Min(sw.x, ne.x) + 60f, x1 = Mathf.Max(sw.x, ne.x) - 60f, z0 = Mathf.Min(sw.z, ne.z) + 60f, z1 = Mathf.Max(sw.z, ne.z) - 60f;
			WorldMesher.HandBuilt = GameObject.Find("Gombe (OpenStreetMap)") != null ? Rect.MinMaxRect(x0, z0, x1, z1) : new Rect();
			Debug.Log("TOSAKANA-WORLD hand-built Gombe " + WorldMesher.HandBuilt.xMin.ToString("0") + ".." + WorldMesher.HandBuilt.xMax.ToString("0") + " x " + WorldMesher.HandBuilt.yMin.ToString("0") + ".." + WorldMesher.HandBuilt.yMax.ToString("0") + " m: no streamed buildings or streets there (instance " + GetInstanceID() + ")");
		}
		region = Region();
		dir = Path.Combine(Application.streamingAssetsPath, "World", region);
		string m = File.ReadAllText(Path.Combine(dir, "manifest.json"));
		tileSize = Num(m, "tileSize", 512f);
		yOffset = Num(m, "hBase", 150f) - Num(m, "groundRef", 278f);   // heights are stored above hBase; Gombe's ground is y = 0
		// every tile file of the region
		foreach (string f in Directory.GetFiles(dir, "t_*.bin"))
		{
			string[] p = Path.GetFileNameWithoutExtension(f).Split('_');
			int ix = int.Parse(p[1]), iz = int.Parse(p[2]);
			tiles[Key(ix, iz)] = new TileState { ix = ix, iz = iz };
		}
		look = Resources.Load<WorldLook>("World/WorldLook");
		if (look == null) look = Fallback();
		Weather.Ensure();   // rain, wet roads (Version 19c)
		HouseKit.Ensure();   // V20: detailed houses on real outlines (sets the house sizes before any tile is built)
		mesher = new WorldMesher(look.walls.Length, yOffset);
		WorldMesher.GlassWalls = new bool[look.walls.Length];
		for (int i = 0; i < look.walls.Length; i++) WorldMesher.GlassWalls[i] = look.walls[i] != null && look.walls[i].name.Contains("Glass Blue");
		gameObject.AddComponent<WorldLabels>().Load(dir);   // street and commune names
		CommuneLooks.Setup(look.walls);   // V20 step 4: wall paints, roofs and house colours per commune
		if (WorldMesher.FarOneMaterial) FarSetup();
		root = new GameObject("Kinshasa Tiles").transform;
		root.SetParent(transform, false);
		Debug.Log("TOSAKANA-WORLD " + region + ": " + tiles.Count + " tiles of " + tileSize + " m, ground offset " + yOffset.ToString("0.0") + " m");
	}

	float fogStart0 = -1f, fogEnd0;
	void Start()
	{
		Camera cam = Camera.main;
		if (cam != null && cam.farClipPlane < farRadius + 800f) cam.farClipPlane = farRadius + 800f;
		fogStart0 = RenderSettings.fogStartDistance; fogEnd0 = RenderSettings.fogEndDistance;
	}

	// the haze reaches as far as the far ring at street level, and thins out as the camera goes up (the view from the sky)
	void LateUpdate()
	{
		Camera cam = Camera.main;
		if (cam == null || fogStart0 < 0f || RenderSettings.fogMode != FogMode.Linear) return;
		float h = Mathf.Max(0f, cam.transform.position.y);
		RenderSettings.fogStartDistance = fogStart0 + h * 1.5f;
		RenderSettings.fogEndDistance = Mathf.Max(fogEnd0, farRadius * 0.95f) + h * 3f;
		float need = RenderSettings.fogEndDistance + 300f;
		if (cam.farClipPlane < need) cam.farClipPlane = need;
	}

	void OnDestroy()
	{
		if (Instance == this) Instance = null;
		if (fogStart0 >= 0f) { RenderSettings.fogStartDistance = fogStart0; RenderSettings.fogEndDistance = fogEnd0; }
	}

	static float Num(string json, string key, float fallback)
	{
		Match m = Regex.Match(json, "\"" + key + "\":\\s*(-?[0-9.eE+-]+)");
		return m.Success ? float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) : fallback;
	}

	static long Key(int ix, int iz) { return ((long)ix << 32) ^ (uint)iz; }

	// ---------- which tiles we want ----------
	void Update()
	{
		System.Diagnostics.Stopwatch pw = PerfClock.Start();
		try { UpdateWorld(); } finally { PerfClock.Add("world", pw); }
	}

	void UpdateWorld()
	{
		timer -= Time.unscaledDeltaTime;
		UploadsThisFrame = 0; CollidersThisFrame = 0; PlannedThisFrame = false; UnloadsThisFrame = 0; DropsThisFrame = 0; PlanMs = 0f;
		if (timer <= 0f) { timer = 0.25f; watch.Restart(); Plan(); PlanMs = (float)watch.Elapsed.TotalMilliseconds; PlannedThisFrame = true; }
		Upload();
		string e;
		while (errors.TryDequeue(out e)) Debug.LogWarning("TOSAKANA-WORLD " + e);
	}

	void Plan()
	{
		Vector3 f = FloatingOrigin.Focus() + FloatingOrigin.WorldOffset;   // real coordinates
		bool sky = BenchmarkPlay.Instance != null && BenchmarkPlay.Instance.aerial;
		float near = nearRadius, far = sky ? farRadius * 1.6f : farRadius;
		bool any = false;
		int nearCount = 0, farCount = 0, bld = 0, tris = 0;
		// only the tiles around you (and the ones still shown) are looked at: works for 16,000+ tiles
		candidates.Clear();
		int r = Mathf.CeilToInt((far + 300f) / tileSize) + 1, fx = Mathf.FloorToInt(f.x / tileSize), fz = Mathf.FloorToInt(f.z / tileSize);
		for (int x = fx - r; x <= fx + r; x++)
			for (int z = fz - r; z <= fz + r; z++)
			{
				long k = Key(x, z);
				if (tiles.ContainsKey(k)) candidates.Add(k);
			}
		foreach (long k in active) candidates.Add(k);
		foreach (long key in candidates)
		{
			KeyValuePair<long, TileState> kv = new KeyValuePair<long, TileState>(key, tiles[key]);
			TileState t = kv.Value;
			float dx = Mathf.Max(0f, Mathf.Abs(f.x - (t.ix + 0.5f) * tileSize) - tileSize / 2f);
			float dz = Mathf.Max(0f, Mathf.Abs(f.z - (t.iz + 0.5f) * tileSize) - tileSize / 2f);
			float d = Mathf.Sqrt(dx * dx + dz * dz);
			float hold = t.lod >= 0 ? 150f : 0f;   // a little stickiness so tiles don't flip at the edge
			int want = d < near + (t.lod == 0 ? hold : 0f) ? 0 : d < far + hold ? 1 : -1;
			t.wantLod = want;
			if (t.lod == 0) nearCount++; else if (t.lod == 1) farCount++;
			if (t.lod >= 0) { bld += t.buildings; tris += t.triangles; }
			if (want != t.lod && !t.busy)
			{
				if (want < 0) { Unload(t); continue; }
				any = true;
				if (jobs < maxJobs) Request(kv.Key, t, want);
			}
			else if (want != t.lod) any = true;
			// collisions only close to you
			if (t.lod == 0 && !t.collider && d < colliderRadius && t.go != null && !t.busy) Bake(kv.Key, t);
			if (t.collider && d > colliderRadius + 300f && t.go != null) DropColliders(t);
		}
		LoadedNear = nearCount; LoadedFar = farCount; BuildingsShown = bld; TrianglesShown = tris;
		active.Clear();
		foreach (long k in candidates) { TileState t = tiles[k]; if (t.lod >= 0 || t.busy) active.Add(k); }
		Settled = !any && jobs == 0 && done.IsEmpty;
	}

	static readonly bool oldEdge = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-oldGombeEdge") >= 0;   // (to compare)
	void Request(long key, TileState t, int lod)
	{
		t.busy = true;
		jobs++;
		string path = Path.Combine(dir, "t_" + t.ix + "_" + t.iz + ".bin");
		WorldTile cached = t.data;
		Task.Run(() =>
		{
			try
			{
				Stopwatch w = Stopwatch.StartNew();
				WorldTile data = cached;
				if (data == null) { data = WorldTile.Read(File.ReadAllBytes(path)); if (!oldEdge) data.LevelGombeEdge(WorldMesher.HandBuilt, yOffset); }
				WorldMesher.Result r = mesher.Build(data, lod);
				lock (this) { builds++; buildMsTotal += w.Elapsed.TotalMilliseconds; }
				done.Enqueue(r);
			}
			catch (System.Exception ex)
			{
				errors.Enqueue(path + ": " + ex.Message);
				done.Enqueue(new WorldMesher.Result { tile = new WorldTile { ix = t.ix, iz = t.iz }, lod = -2 });
			}
		});
	}

	// ---------- main thread: make the meshes, within the budget ----------
	void Upload()
	{
		watch.Restart();
		float worst = 0f;
		WorldMesher.Result r;
		while (watch.Elapsed.TotalMilliseconds < uploadBudgetMs && done.TryDequeue(out r))
		{
			float t0 = (float)watch.Elapsed.TotalMilliseconds;
			jobs--;
			TileState t;
			if (!tiles.TryGetValue(Key(r.tile.ix, r.tile.iz), out t)) continue;
			t.busy = false;
			if (r.lod == -2) { t.lod = -1; continue; }
			t.data = r.tile;
			if (t.wantLod != r.lod) continue;   // you moved on while it was being made
			Show(t, r);
			UploadsThisFrame++;
			worst = Mathf.Max(worst, (float)watch.Elapsed.TotalMilliseconds - t0);
		}
		KeyValuePair<long, int> b;
		while (baked.TryDequeue(out b))
		{
			TileState t;
			if (!tiles.TryGetValue(b.Key, out t) || t.go == null || t.lod != 0) continue;
			foreach (MeshFilter mf in t.go.GetComponentsInChildren<MeshFilter>())
				if (mf.sharedMesh != null && mf.sharedMesh.GetInstanceID() == b.Value)
				{
					MeshCollider mc = mf.gameObject.GetComponent<MeshCollider>();
					if (mc == null) mc = mf.gameObject.AddComponent<MeshCollider>();
					mc.sharedMesh = mf.sharedMesh;
					CollidersThisFrame++;
				}
		}
		if (worst > WorstUploadMs) WorstUploadMs = worst;
		if (builds > 0) AverageBuildMs = (float)(buildMsTotal / builds);
	}

	void Show(TileState t, WorldMesher.Result r)
	{
		if (t.go != null) Destroy(t.go, r.tile, false);
		GameObject go = new GameObject("Tile " + t.ix + "_" + t.iz + (r.lod == 0 ? "" : " far"));
		go.transform.SetParent(root, false);
		go.transform.position = new Vector3(t.ix * tileSize, 0, t.iz * tileSize) - FloatingOrigin.WorldOffset;
		int tris = 0;
		tris += Piece(go, "Ground", r.ground, new[] { look.ground }, true, ShadowCastingMode.Off);
		if (r.roads != null) tris += Piece(go, "Roads", r.roads, new[] { look.asphalt, look.dirt }, true, ShadowCastingMode.Off);
		tris += Piece(go, "Buildings", r.buildings, r.lod > 0 && farMats != null ? farMats : look.walls, true, r.lod == 0 ? ShadowCastingMode.On : ShadowCastingMode.Off);
		if (r.dress != null) { if (dressMats == null) dressMats = TowerDress.WorldMats(look.walls); tris += Piece(go, "Tower Dress", r.dress, dressMats, true, ShadowCastingMode.On); }
		if (r.blockDress != null) { if (dressMats == null) dressMats = TowerDress.WorldMats(look.walls); tris += Piece(go, "Block Dress", r.blockDress, dressMats, true, ShadowCastingMode.Off); }
		if (look.water != null) tris += Piece(go, "Water", r.water, new[] { look.water }, true, ShadowCastingMode.Off);
		// V20: the buildings a detailed house replaces: their boxes stay (far view, collisions) and HouseKit hides them near you
		HouseKit.Forget(Key(t.ix, t.iz));
		if (r.houses != null && !r.houses.Empty)
		{
			tris += Piece(go, "Houses", r.houses, look.walls, true, ShadowCastingMode.On);
			Transform h = go.transform.Find("Houses");
			if (h != null && HouseKit.Instance != null) HouseKit.Instance.Add(Key(t.ix, t.iz), go.transform, h.GetComponent<MeshRenderer>(), r.housePlaces);
		}
		// V20p: traffic and people on this tile's real streets (GombeLife had lanes for Gombe only)
		if (r.lod == 0 && r.tile != null && GombeLife.Instance != null)
			GombeLife.Instance.AddStreets(((long)t.ix << 32) ^ (uint)t.iz, r.tile, go.transform.position, YOffset);
		// V20 step 6: real bus stops and markets outside Gombe (built from boxes, children of the tile)
		if (r.lod == 0 && r.tile != null) StreetPlaces.Build(t.ix, t.iz, r.tile, go.transform, YOffset);
		t.go = go; t.lod = r.lod; t.collider = false;
		t.buildings = r.buildingCount; t.roads = r.roadCount; t.triangles = tris;
	}

	Material[] dressMats;   // V20 step 4 (TowerDress.WorldMats)

	// V20p: the far tiles' one building material (WorldMesher.FarOneMaterial) and each wall material's average colour
	Material[] farMats;
	void FarSetup()
	{
		Shader sh = Shader.Find("Tosakana/VertexColorLit");
		if (sh == null) { WorldMesher.FarOneMaterial = false; Debug.Log("TOSAKANA-WORLD far buildings: no vertex colour shader, kept one call per wall paint"); return; }
		farMats = new[] { new Material(sh) { name = "Far Buildings", enableInstancing = true } };
		var tones = new Color32[look.walls.Length];
		string say = "";
		for (int i = 0; i < tones.Length; i++) { tones[i] = Average(look.walls[i]); say += (look.walls[i] != null ? look.walls[i].name : "-") + " " + tones[i].r + "/" + tones[i].g + "/" + tones[i].b + "; "; }
		WorldMesher.FarTones = tones;
		Debug.Log("TOSAKANA-WORLD far buildings in one material, wall tones: " + say);
	}

	static Color32 Average(Material m)
	{
		if (m == null) return new Color32(200, 190, 170, 255);
		Color tint = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.color : Color.white;
		Texture tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.mainTexture;
		Color avg = Color.white;
		if (tex != null)
		{
			RenderTexture rt = RenderTexture.GetTemporary(32, 32, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
			Graphics.Blit(tex, rt);
			RenderTexture was = RenderTexture.active; RenderTexture.active = rt;
			Texture2D read = new Texture2D(32, 32, TextureFormat.RGBA32, false);
			read.ReadPixels(new Rect(0, 0, 32, 32), 0, 0); read.Apply();
			RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt);
			Color sum = Color.clear; Color[] px = read.GetPixels();
			foreach (Color c in px) sum += c;
			avg = sum / px.Length;
			Destroy(read);
		}
		Color c2 = avg * tint; c2.a = 1f;
		return c2;
	}
	int Piece(GameObject parent, string name, WorldMesher.Part p, Material[] mats, bool receive, ShadowCastingMode cast)
	{
		if (p == null || p.Empty) return 0;
		Mesh m = new Mesh { name = parent.name + " " + name };
		m.indexFormat = p.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
		m.SetVertices(p.v);
		m.SetNormals(p.n);
		m.SetColors(p.c);
		List<Material> used = new List<Material>();
		int subs = 0, tris = 0;
		for (int i = 0; i < p.sub.Count; i++) if (p.sub[i].Count > 0) subs++;
		m.subMeshCount = subs;
		int s = 0;
		for (int i = 0; i < p.sub.Count; i++)
		{
			if (p.sub[i].Count == 0) continue;
			m.SetTriangles(p.sub[i], s++, false);
			used.Add(mats[Mathf.Min(i, mats.Length - 1)]);
			tris += p.sub[i].Count / 3;
		}
		m.RecalculateBounds();
		GameObject g = new GameObject(name);
		g.transform.SetParent(parent.transform, false);
		g.AddComponent<MeshFilter>().sharedMesh = m;
		MeshRenderer mr = g.AddComponent<MeshRenderer>();
		mr.sharedMaterials = used.ToArray();
		mr.shadowCastingMode = cast;
		mr.receiveShadows = receive;
		return tris;
	}

	void Bake(long key, TileState t)
	{
		t.collider = true;
		foreach (MeshFilter mf in t.go.GetComponentsInChildren<MeshFilter>())
		{
			int id = mf.sharedMesh.GetInstanceID();
			Task.Run(() => { Physics.BakeMesh(id, false); baked.Enqueue(new KeyValuePair<long, int>(key, id)); });
		}
	}

	void DropColliders(TileState t)
	{
		DropsThisFrame++;
		foreach (MeshCollider mc in t.go.GetComponentsInChildren<MeshCollider>()) Object.Destroy(mc);
		t.collider = false;
	}

	void Unload(TileState t)
	{
		UnloadsThisFrame++;
		if (t.go != null) Destroy(t.go, null, true);
		HouseKit.Forget(Key(t.ix, t.iz));
		t.go = null; t.lod = -1; t.collider = false; t.buildings = t.roads = t.triangles = 0;
		t.data = null;   // free the tile's data too (it is read again when you come back)
	}

	static void Destroy(GameObject go, WorldTile keep, bool all)
	{
		foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>()) if (mf.sharedMesh != null) Object.Destroy(mf.sharedMesh);
		Object.Destroy(go);
	}

	static WorldLook Fallback()
	{
		WorldLook l = ScriptableObject.CreateInstance<WorldLook>();
		Shader lit = Shader.Find("Universal Render Pipeline/Lit");
		l.ground = new Material(Shader.Find("Tosakana/WorldTerrain") ?? lit);
		l.asphalt = new Material(lit) { color = new Color(0.22f, 0.22f, 0.23f) };
		Shader dirt = Shader.Find("Tosakana/DirtRoad");
		l.dirt = dirt != null ? new Material(dirt) : new Material(lit) { color = new Color(0.55f, 0.35f, 0.25f) };
		l.walls = new[] { new Material(lit) { color = new Color(0.85f, 0.8f, 0.7f) } };
		return l;
	}

	// The street names and places in the tile under a point (real coordinates), for the map and the checks
	static Vector3 gombeSW, gombeNE; static bool gombeKnown;
	public static bool InHandBuiltGombe(Vector3 real)
	{
		if (!gombeKnown) { gombeSW = WorldFrame.ToWorld(-4.335, 15.255); gombeNE = WorldFrame.ToWorld(-4.288, 15.340); gombeKnown = true; }
		return real.x > gombeSW.x && real.x < gombeNE.x && real.z > gombeSW.z && real.z < gombeNE.z;
	}

	public WorldTile TileAt(Vector3 real)
	{
		TileState t;
		return tiles.TryGetValue(Key(Mathf.FloorToInt(real.x / tileSize), Mathf.FloorToInt(real.z / tileSize)), out t) ? t.data : null;
	}

	public string Report()
	{
		return string.Format("{0} tiles near + {1} far loaded (of {2}), {3:N0} buildings and {4:N0} triangles shown, tile build {5:0.0} ms on a worker, worst upload {6:0.0} ms, origin shifts {7}",
			LoadedNear, LoadedFar, tiles.Count, BuildingsShown, TrianglesShown, AverageBuildMs, WorstUploadMs, FloatingOrigin.Instance != null ? FloatingOrigin.Instance.Shifts : 0);
	}
}
