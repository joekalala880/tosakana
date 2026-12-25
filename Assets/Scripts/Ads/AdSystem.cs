using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;

// Version 19 (milestone M2.5, see Docs/SPONSORSHIP.md): advertising slots in the streamed Kinshasa world.
//   * Roadside billboards are placed by rule along the big roads (motorway, trunk, primary, secondary) of every tile near
//     the player, the same way every time (a slot keeps its id, so reports can be compared).
//   * Premium slots (big LED screens at landmarks) come from StreamingAssets/Ads/premium_slots.json.
//   * A campaign is a folder StreamingAssets/Ads/<campaign>/ with campaign.json and the pictures. Swapping a campaign
//     changes every slot at once, with no new build: -adCampaign <name>, or F7 in the game to go to the next one.
//   * Impressions are measured per slot and per creative: seconds in view, share of the screen, closest distance,
//     day or night. F8 (and quitting) writes Downloads/Tosakana_Files/ad_report.txt. Totals only, no personal data.
// All brands shipped with the game are made up ("placeholder"). Real brands only with a written license.
// Performance: boards are pooled (never created and destroyed while you move), share 1 mesh and 1 frame material,
// pictures load off the main thread (UnityWebRequestTexture) and at most `maxPictures` stay in memory.
public class AdSystem : MonoBehaviour
{
	public static AdSystem Instance { get; private set; }
	public float radius = 650f;            // boards exist within this distance of the player
	public float spacing = 420f;           // meters of big road between two roadside boards
	public int maxBoards = 60;
	public int maxPictures = 32;
	public float screenSeconds = 8f;       // LED screens change their creative this often

	public class Slot
	{
		public string id; public bool premium; public string name;
		public Vector3 real; public float yaw; public float w, h;
		public Board board;
		// impressions
		public float seconds, coverageSum, closest = 1e9f, nightSeconds; public int views;
	}
	public class Board { public GameObject go; public Renderer face; public Transform t; public int creative = -1; }
	public class Creative { public string id, brand, category, file; public Material mat; public bool loading; public float lastUsed; public float seconds; public int views; }

	readonly Dictionary<string, Slot> slots = new Dictionary<string, Slot>();
	readonly Dictionary<long, List<Slot>> slotsOfTile = new Dictionary<long, List<Slot>>();
	readonly List<Slot> active = new List<Slot>();
	readonly Stack<Board> pool = new Stack<Board>();
	readonly List<Slot> premium = new List<Slot>();
	List<Creative> creatives = new List<Creative>();
	List<string> campaigns = new List<string>();
	public string Campaign { get; private set; } = "placeholder";
	public int SlotsKnown { get { return slots.Count; } }
	public int BoardsShown { get { return active.Count; } }
	public int PicturesLoaded { get; private set; }
	Transform root;
	Mesh boardMesh, screenMesh, faceMesh;
	Material frameMat;
	Shader lit;
	float scanTimer, seenTimer, screenTimer; int screenStep;
	string adsDir;
	static readonly int BaseMap = Shader.PropertyToID("_BaseMap"), MainTex = Shader.PropertyToID("_MainTex");

	static bool HasArg(string a) { return Array.IndexOf(Environment.GetCommandLineArgs(), a) >= 0; }
	static string Arg(string a, string fallback) { string[] s = Environment.GetCommandLineArgs(); int i = Array.IndexOf(s, a); return i >= 0 && i + 1 < s.Length ? s[i + 1] : fallback; }
	public static bool Wanted { get { return !HasArg("-noAds"); } }

	void Awake() { Instance = this; }
	void OnDestroy() { if (Instance == this) Instance = null; }

	void Start()
	{
		adsDir = Path.Combine(Application.streamingAssetsPath, "Ads");
		if (Directory.Exists(adsDir))
			foreach (string d in Directory.GetDirectories(adsDir)) if (File.Exists(Path.Combine(d, "campaign.json"))) campaigns.Add(Path.GetFileName(d));
		campaigns.Sort();
		string want = Arg("-adCampaign", "placeholder");
		Campaign = campaigns.Contains(want) ? want : campaigns.Count > 0 ? campaigns[0] : "";
		lit = Shader.Find("Universal Render Pipeline/Lit");
		root = new GameObject("Ad Boards").transform;
		frameMat = new Material(lit) { name = "Ad Board Frame" };
		frameMat.SetColor("_BaseColor", new Color(0.16f, 0.17f, 0.19f));
		frameMat.SetFloat("_Smoothness", 0.3f);
		boardMesh = MakeFrame(false); screenMesh = MakeFrame(true); faceMesh = MakeFace();
		LoadCampaign(Campaign);
		LoadPremium();
		Debug.Log("TOSAKANA-ADS campaign " + Campaign + " (" + creatives.Count + " creatives), campaigns: " + string.Join(", ", campaigns) + ", premium slots " + premium.Count);
	}

	// ---------- campaigns ----------
	void LoadCampaign(string name)
	{
		foreach (Creative c in creatives) if (c.mat != null) { Destroy(c.mat.GetTexture(BaseMap)); Destroy(c.mat); }
		creatives = new List<Creative>();
		PicturesLoaded = 0;
		string dir = Path.Combine(adsDir, name), json = Path.Combine(dir, "campaign.json");
		if (!File.Exists(json)) return;
		CampaignFile f = JsonUtility.FromJson<CampaignFile>(File.ReadAllText(json));
		if (f == null || f.creatives == null) return;
		foreach (CreativeFile c in f.creatives)
		{
			string file = Path.Combine(dir, string.IsNullOrEmpty(c.file) ? c.id + ".jpg" : c.file);
			if (File.Exists(file)) creatives.Add(new Creative { id = c.id, brand = c.brand, category = c.category, file = file });
		}
		foreach (Slot s in active) if (s.board != null) s.board.creative = -1;   // re-dress every board
	}

	[Serializable] class CampaignFile { public string campaign; public bool real_brands; public CreativeFile[] creatives; }
	[Serializable] class CreativeFile { public string id, brand, category, file; }
	[Serializable] class PremiumFile { public PremiumSlot[] slots; }
	[Serializable] class PremiumSlot { public string id, name; public float x, z, yaw, w, h; }

	public void NextCampaign()
	{
		if (campaigns.Count < 2) return;
		Campaign = campaigns[(campaigns.IndexOf(Campaign) + 1) % campaigns.Count];
		LoadCampaign(Campaign);
		Debug.Log("TOSAKANA-ADS campaign now " + Campaign + " (" + creatives.Count + " creatives)");
	}

	void LoadPremium()
	{
		string p = Path.Combine(adsDir, "premium_slots.json");
		if (!File.Exists(p)) return;
		PremiumFile f = JsonUtility.FromJson<PremiumFile>(File.ReadAllText(p));
		if (f == null || f.slots == null) return;
		foreach (PremiumSlot ps in f.slots)
		{
			Slot s = new Slot { id = ps.id, name = ps.name, premium = true, real = new Vector3(ps.x, float.NaN, ps.z), yaw = ps.yaw, w = ps.w > 0 ? ps.w : 14f, h = ps.h > 0 ? ps.h : 7f };
			slots[s.id] = s; premium.Add(s);
		}
	}

	// ---------- where the roadside boards go (same rule, same result, every time) ----------
	List<Slot> SlotsOf(int ix, int iz, WorldTile tile)
	{
		long key = ((long)ix << 32) ^ (uint)iz;
		List<Slot> list;
		if (slotsOfTile.TryGetValue(key, out list)) return list;
		list = new List<Slot>();
		float tx = ix * tile.size, tz = iz * tile.size;
		for (int r = 0; r < tile.roads.Length; r++)
		{
			WorldTile.Road road = tile.roads[r];
			if (road.cls < 1 || road.cls > 4 || (road.flags & (2 | 4)) != 0 || road.pts == null || road.pts.Length < 2) continue;   // big roads, not bridges or tunnels
			// start at a fixed phase from the tile so two tiles do not crowd their boards at the seam
			float along = spacing * 0.5f, walked = 0f; int k = 0;
			for (int i = 1; i < road.pts.Length; i++)
			{
				Vector2 a = road.pts[i - 1], b = road.pts[i]; float len = Vector2.Distance(a, b);
				while (len > 0.01f && along <= walked + len)
				{
					Vector2 dir = (b - a) / len, at = a + dir * (along - walked);
					int side = ((r + k) & 1) == 0 ? 1 : -1;
					Vector2 right = new Vector2(dir.y, -dir.x);
					Vector2 p = at + right * side * (road.width * 0.5f + 6f);
					if (p.x >= 0 && p.y >= 0 && p.x < tile.size && p.y < tile.size && !InsideBuilding(tile, p))
					{
						// DRC drives on the right: a board on the right faces the drivers coming along +dir, one on the left the
						// other way (one-way roads: both face +dir); the picture is turned 25 degrees toward the road
						Vector2 travel = side == 1 || (road.flags & 1) != 0 ? dir : -dir;
						Vector2 n = (-travel * Mathf.Cos(25f * Mathf.Deg2Rad) + (-right * side) * Mathf.Sin(25f * Mathf.Deg2Rad)).normalized;
						float yaw = Mathf.Atan2(-n.x, -n.y) * Mathf.Rad2Deg;   // the face looks along -forward
						string id = "r" + ix + "_" + iz + "_" + r + "_" + k;
						Slot s = new Slot { id = id, real = new Vector3(tx + p.x, float.NaN, tz + p.y), yaw = yaw, w = 9f, h = 3f };
						list.Add(s); slots[id] = s;
					}
					along += spacing; k++;
				}
				walked += len;
			}
		}
		slotsOfTile[key] = list;
		return list;
	}

	static bool InsideBuilding(WorldTile tile, Vector2 p)
	{
		foreach (WorldTile.Building b in tile.buildings)
		{
			Vector2[] q = b.pts; if (q == null || q.Length < 3) continue;
			bool inside = false;
			for (int i = 0, j = q.Length - 1; i < q.Length; j = i++)
				if ((q[i].y > p.y) != (q[j].y > p.y) && p.x < (q[j].x - q[i].x) * (p.y - q[i].y) / (q[j].y - q[i].y) + q[i].x) inside = !inside;
			if (inside) return true;
		}
		return false;
	}

	// ---------- every frame ----------
	void Update()
	{
		KinshasaWorld world = KinshasaWorld.Instance;
		if (world == null || creatives.Count == 0) return;
		root.position = -FloatingOrigin.WorldOffset;
		if (Input.GetKeyDown(KeyCode.F7)) NextCampaign();
		if (Input.GetKeyDown(KeyCode.F8)) WriteReport();
		scanTimer -= Time.unscaledDeltaTime;
		if (scanTimer <= 0f) { scanTimer = 0.5f; Scan(world); }
		screenTimer += Time.deltaTime;
		if (screenTimer >= screenSeconds) { screenTimer = 0; screenStep++; foreach (Slot s in active) if (s.premium && s.board != null) s.board.creative = -1; }
		Dress();
		seenTimer -= Time.unscaledDeltaTime;
		if (seenTimer <= 0f) { Measure(0.2f - seenTimer); seenTimer = 0.2f; }
	}

	readonly List<Slot> want = new List<Slot>();
	void Scan(KinshasaWorld world)
	{
		Vector3 focus = FloatingOrigin.Focus() + FloatingOrigin.WorldOffset;   // real coordinates
		want.Clear();
		float ts = 512f;
		WorldTile here = world.TileAt(focus);
		if (here != null) ts = here.size;
		int r = Mathf.CeilToInt(radius / ts);
		int cx = Mathf.FloorToInt(focus.x / ts), cz = Mathf.FloorToInt(focus.z / ts);
		for (int dz = -r; dz <= r; dz++)
			for (int dx = -r; dx <= r; dx++)
			{
				WorldTile t = world.TileAt(new Vector3((cx + dx + 0.5f) * ts, 0, (cz + dz + 0.5f) * ts));
				if (t == null || t.roads == null) continue;
				foreach (Slot s in SlotsOf(cx + dx, cz + dz, t))
					if ((s.real.x - focus.x) * (s.real.x - focus.x) + (s.real.z - focus.z) * (s.real.z - focus.z) < radius * radius) want.Add(s);
			}
		foreach (Slot s in premium)
			if ((s.real.x - focus.x) * (s.real.x - focus.x) + (s.real.z - focus.z) * (s.real.z - focus.z) < (radius * 1.5f) * (radius * 1.5f)) want.Add(s);
		// nearest first, up to the cap (premium screens always win)
		want.Sort((a, b) => (b.premium ? 1 : 0) - (a.premium ? 1 : 0) != 0 ? (b.premium ? 1 : 0) - (a.premium ? 1 : 0) : Dist2(a, focus).CompareTo(Dist2(b, focus)));
		if (want.Count > maxBoards) want.RemoveRange(maxBoards, want.Count - maxBoards);
		// free the boards no longer wanted, then place the new ones
		for (int i = active.Count - 1; i >= 0; i--)
			if (!want.Contains(active[i])) { Free(active[i]); active.RemoveAt(i); }
		foreach (Slot s in want)
			if (s.board == null && Place(world, s)) active.Add(s);
	}

	static float Dist2(Slot s, Vector3 f) { return (s.real.x - f.x) * (s.real.x - f.x) + (s.real.z - f.z) * (s.real.z - f.z); }

	bool Place(KinshasaWorld world, Slot s)
	{
		if (float.IsNaN(s.real.y))
		{
			WorldTile t = world.TileAt(s.real);
			if (t == null) return false;
			s.real.y = t.Height(s.real.x - Mathf.Floor(s.real.x / t.size) * t.size, s.real.z - Mathf.Floor(s.real.z / t.size) * t.size, world.YOffset);
		}
		Board b = pool.Count > 0 ? pool.Pop() : NewBoard();
		b.go.SetActive(true);
		b.t.localPosition = s.real;
		b.t.localRotation = Quaternion.Euler(0, s.yaw, 0);
		b.t.localScale = Vector3.one * (s.w / 9f);
		b.go.GetComponent<MeshFilter>().sharedMesh = s.premium ? screenMesh : boardMesh;
		b.creative = -1;
		s.board = b;
		return true;
	}

	void Free(Slot s) { if (s.board == null) return; s.board.go.SetActive(false); pool.Push(s.board); s.board = null; }

	Board NewBoard()
	{
		GameObject go = new GameObject("Ad Board");
		go.transform.SetParent(root, false);
		go.AddComponent<MeshFilter>();
		MeshRenderer mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = frameMat;
		GameObject f = new GameObject("Face");
		f.transform.SetParent(go.transform, false);
		f.AddComponent<MeshFilter>().sharedMesh = faceMesh;
		MeshRenderer fr = f.AddComponent<MeshRenderer>(); fr.shadowCastingMode = ShadowCastingMode.Off;
		return new Board { go = go, t = go.transform, face = fr };
	}

	// which creative a slot shows: fixed for roadside boards, changing on screens
	int CreativeFor(Slot s)
	{
		int h = s.id.GetHashCode() & 0x7fffffff;
		return (h + (s.premium ? screenStep : 0)) % creatives.Count;
	}

	void Dress()
	{
		foreach (Slot s in active)
		{
			Board b = s.board; if (b == null) continue;
			int want = CreativeFor(s);
			if (b.creative == want) continue;
			Creative c = creatives[want];
			c.lastUsed = Time.unscaledTime;
			if (c.mat == null) { if (!c.loading) StartCoroutine(LoadPicture(c)); b.face.enabled = false; continue; }
			b.face.sharedMaterial = c.mat; b.face.enabled = true; b.creative = want;
		}
	}

	IEnumerator LoadPicture(Creative c)
	{
		c.loading = true;
		if (PicturesLoaded >= maxPictures) ForgetOldest();
		using (UnityWebRequest req = UnityWebRequestTexture.GetTexture(new Uri(c.file).AbsoluteUri, true))
		{
			yield return req.SendWebRequest();
			if (req.result == UnityWebRequest.Result.Success)
			{
				// decoded off the main thread; then the GPU scales it to 1024 x 352 with mipmaps (no shimmer far away,
				// about 1.9 MB of video memory per picture)
				Texture2D tex = DownloadHandlerTexture.GetContent(req);
				RenderTexture rt = new RenderTexture(1024, 352, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { useMipMap = true, autoGenerateMips = true, anisoLevel = 4, wrapMode = TextureWrapMode.Clamp, name = "Ad " + c.id };
				rt.Create();
				Graphics.Blit(tex, rt);
				Destroy(tex);
				Material m = new Material(lit) { name = "Ad " + c.id };
				m.SetTexture(BaseMap, rt); m.SetTexture(MainTex, rt);
				m.SetFloat("_Smoothness", 0.25f);
				c.mat = m; PicturesLoaded++;
			}
			else Debug.LogWarning("TOSAKANA-ADS could not load " + c.file + ": " + req.error);
		}
		c.loading = false;
	}

	void ForgetOldest()
	{
		Creative old = null;
		foreach (Creative c in creatives)
			if (c.mat != null && (old == null || c.lastUsed < old.lastUsed) && !InUse(c)) old = c;
		if (old == null) return;
		Destroy(old.mat.GetTexture(BaseMap)); Destroy(old.mat); old.mat = null; PicturesLoaded--;
	}

	bool InUse(Creative c) { foreach (Slot s in active) if (s.board != null && s.board.creative >= 0 && creatives[s.board.creative] == c) return true; return false; }

	// ---------- impressions ----------
	readonly Plane[] planes = new Plane[6];
	void Measure(float dt)
	{
		Camera cam = Camera.main; if (cam == null) return;
		GeometryUtility.CalculateFrustumPlanes(cam, planes);
		bool night = DayNightIsNight();
		Vector3 eye = cam.transform.position;
		int casts = 0;
		foreach (Slot s in active)
		{
			Board b = s.board; if (b == null || !b.face.enabled || b.creative < 0) continue;
			Bounds bb = b.face.bounds;
			if (!GeometryUtility.TestPlanesAABB(planes, bb)) continue;
			Vector3 c = bb.center, toEye = eye - c; float d = toEye.magnitude;
			if (d > 300f) continue;
			if (Vector3.Dot(b.face.transform.forward * -1f, toEye / d) < 0.15f) continue;   // seen from the back or edge-on
			// hidden behind a building? (the ray starts 10 m out, past the player's own car)
			Vector3 dirTo = -toEye / d;
			if (d > 14f && casts++ < 10 && Physics.Linecast(eye + dirTo * 10f, c - dirTo * 2f, ~0, QueryTriggerInteraction.Ignore)) continue;
			// share of the screen: the face's projected size
			Vector3 a0 = cam.WorldToViewportPoint(bb.min), a1 = cam.WorldToViewportPoint(bb.max);
			float cover = Mathf.Clamp01(Mathf.Abs(a1.x - a0.x)) * Mathf.Clamp01(Mathf.Abs(a1.y - a0.y));
			if (s.seconds == 0f || Time.unscaledTime - lastSeen.GetValueOrDefault(s.id) > 1f) { s.views++; creatives[b.creative].views++; }
			lastSeen[s.id] = Time.unscaledTime;
			s.seconds += dt; s.coverageSum += cover * dt; s.closest = Mathf.Min(s.closest, d);
			if (night) s.nightSeconds += dt;
			creatives[b.creative].seconds += dt;
		}
	}
	readonly Dictionary<string, float> lastSeen = new Dictionary<string, float>();

	static bool DayNightIsNight()
	{
		Light sun = RenderSettings.sun;
		return sun != null && sun.transform.forward.y > -0.05f;   // the sun is below the horizon
	}

	public string Report()
	{
		StringBuilder t = new StringBuilder();
		float total = 0; int seen = 0, premiumSeen = 0;
		foreach (Slot s in slots.Values) if (s.seconds > 0) { total += s.seconds; seen++; if (s.premium) premiumSeen++; }
		t.AppendLine("TOSAKANA ad impression report, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ", campaign " + Campaign + " (totals only, no personal data)");
		t.AppendLine(string.Format("slots known {0} (premium {1}), boards shown now {2}, slots seen {3} (premium {4}), seconds in view {5:0}", slots.Count, premium.Count, active.Count, seen, premiumSeen, total));
		t.AppendLine("by creative (brand: views, seconds in view):");
		Dictionary<string, float[]> brand = new Dictionary<string, float[]>();
		foreach (Creative c in creatives)
		{
			if (c.views == 0) continue;
			if (!brand.ContainsKey(c.brand)) brand[c.brand] = new float[2];
			brand[c.brand][0] += c.views; brand[c.brand][1] += c.seconds;
		}
		List<KeyValuePair<string, float[]>> rows = new List<KeyValuePair<string, float[]>>(brand);
		rows.Sort((a, b) => b.Value[1].CompareTo(a.Value[1]));
		foreach (var kv in rows) t.AppendLine(string.Format("  {0}: {1} views, {2:0.0} s", kv.Key, kv.Value[0], kv.Value[1]));
		t.AppendLine("premium screens:");
		foreach (Slot s in premium)
			t.AppendLine(string.Format("  {0}: {1} views, {2:0.0} s, average screen share {3:0.0}%, closest {4}, at night {5:0.0} s", s.name, s.views, s.seconds, s.seconds > 0 ? 100f * s.coverageSum / s.seconds : 0, s.closest < 1e8f ? s.closest.ToString("0") + " m" : "-", s.nightSeconds));
		return t.ToString();
	}

	public void WriteReport()
	{
		string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads/Tosakana_Files");
		Directory.CreateDirectory(folder);
		string text = Report();
		File.WriteAllText(Path.Combine(folder, "ad_report.txt"), text);
		Debug.Log("TOSAKANA-ADS report\n" + text);
	}

	void OnApplicationQuit() { if (slots.Count > 0) WriteReport(); }

	// ---------- the shared meshes (made once) ----------
	// a 9 x 3 m board on two posts, its top 9 m above the ground (screens: one thick pillar, a deeper box)
	static Mesh MakeFrame(bool screen)
	{
		List<Vector3> v = new List<Vector3>(); List<int> t = new List<int>();
		void Box(Vector3 c, Vector3 s)
		{
			Vector3[] o = { new Vector3(-1, -1, -1), new Vector3(1, -1, -1), new Vector3(1, 1, -1), new Vector3(-1, 1, -1), new Vector3(-1, -1, 1), new Vector3(1, -1, 1), new Vector3(1, 1, 1), new Vector3(-1, 1, 1) };
			int[][] faces = { new[] { 0, 3, 2, 1 }, new[] { 5, 6, 7, 4 }, new[] { 4, 7, 3, 0 }, new[] { 1, 2, 6, 5 }, new[] { 3, 7, 6, 2 }, new[] { 4, 0, 1, 5 } };
			foreach (int[] f in faces)
			{
				int b = v.Count;
				foreach (int i in f) v.Add(c + Vector3.Scale(o[i], s * 0.5f));
				t.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
			}
		}
		if (screen) { Box(new Vector3(0, 3f, 0.4f), new Vector3(1.2f, 6f, 1.2f)); Box(new Vector3(0, 7.5f, 0.35f), new Vector3(9.4f, 3.4f, 0.6f)); }
		else
		{
			Box(new Vector3(-2.8f, 3f, 0.25f), new Vector3(0.3f, 6f, 0.3f)); Box(new Vector3(2.8f, 3f, 0.25f), new Vector3(0.3f, 6f, 0.3f));
			Box(new Vector3(0, 7.5f, 0.15f), new Vector3(9.3f, 3.3f, 0.2f));
		}
		Mesh m = new Mesh { name = screen ? "Ad Screen Frame" : "Ad Board Frame" };
		m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
		return m;
	}

	// the picture: 9 x 3 m, facing -z (the side the traffic sees), UVs 0..1
	static Mesh MakeFace()
	{
		Mesh m = new Mesh { name = "Ad Face" };
		m.vertices = new[] { new Vector3(-4.5f, 6f, -0.02f), new Vector3(4.5f, 6f, -0.02f), new Vector3(4.5f, 9f, -0.02f), new Vector3(-4.5f, 9f, -0.02f) };
		m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
		m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
		m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
		m.RecalculateBounds();
		return m;
	}
}
