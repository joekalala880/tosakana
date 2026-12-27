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
//     day or night. F8 (and quitting) writes ad_report.txt in the game's data folder (DevFiles). Totals only, no personal data.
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
		string vc = Arg("-adVehicleCampaign", null);
		if (vc != null && campaigns.Contains(vc) && vc != Campaign) SetVehicleCampaign(vc);
		LoadPremium();
		Debug.Log("TOSAKANA-ADS campaign " + Campaign + " (" + creatives.Count + " creatives), campaigns: " + string.Join(", ", campaigns) + ", premium slots " + premium.Count);
	}

	// ---------- campaigns ----------
	void LoadCampaign(string name)
	{
		Unload(creatives);
		creatives = ReadCampaign(name);
		if (VehicleCampaign == null) vehicleCreatives = creatives;   // vehicles follow the board campaign unless given their own
		foreach (Slot s in active) if (s.board != null) s.board.creative = -1;   // re-dress every board
		foreach (Panel p in panels) p.creative = -1;
	}

	List<Creative> ReadCampaign(string name)
	{
		List<Creative> list = new List<Creative>();
		string dir = Path.Combine(adsDir, name), json = Path.Combine(dir, "campaign.json");
		if (!File.Exists(json)) return list;
		CampaignFile f = JsonUtility.FromJson<CampaignFile>(File.ReadAllText(json));
		if (f == null || f.creatives == null) return list;
		foreach (CreativeFile c in f.creatives)
		{
			string file = Path.Combine(dir, string.IsNullOrEmpty(c.file) ? c.id + ".jpg" : c.file);
			if (File.Exists(file)) list.Add(new Creative { id = c.id, brand = c.brand, category = c.category, file = file });
		}
		return list;
	}

	void Unload(List<Creative> list)
	{
		if (list == null) return;
		foreach (Creative c in list) if (c.mat != null) { Destroy(c.mat.GetTexture(BaseMap)); Destroy(c.mat); c.mat = null; PicturesLoaded--; }
		if (PicturesLoaded < 0) PicturesLoaded = 0;
	}

	// ---------- vehicle ads (Version 19): bus side panels, taxi roof signs, delivery boxes ----------
	// Every vehicle part named "Ad Slot..." gets a picture face. They are dressed apart from the billboards and can run
	// their own campaign (-adVehicleCampaign <folder>, or F6 to switch), so a sponsor can buy only the buses, say.
	public class Panel { public Renderer r; public int seed; public int creative = -1; public float seconds; public int views; public bool seen; }
	static readonly List<Panel> panels = new List<Panel>();
	List<Creative> vehicleCreatives = new List<Creative>();
	public string VehicleCampaign { get; private set; }
	public static int PanelCount { get { return panels.Count; } }
	static readonly int BaseMapST = Shader.PropertyToID("_BaseMap_ST");
	MaterialPropertyBlock panelBlock;

	public static void RegisterVehicle(GameObject vehicle, int seed)
	{
		List<Transform> found = new List<Transform>();
		foreach (Transform t in vehicle.GetComponentsInChildren<Transform>(true))
			if (t.name.StartsWith("Ad Slot") && t.name != "Ad Slot Face") found.Add(t);
		int k = 0;
		foreach (Transform slot in found)
		{
			float x = slot.localPosition.x;
			if (Mathf.Abs(x) < 0.05f) { AddFace(slot, -1f, seed * 7 + k++); AddFace(slot, 1f, seed * 7 + k++); }   // a roof sign: both sides
			else AddFace(slot, Mathf.Sign(x), seed * 7 + k++);                                                     // a side panel: the outer face
		}
	}

	static void AddFace(Transform slot, float side, int seed)
	{
		// a quad, not the cube's own face: a cube side shows the picture mirrored on one side of the vehicle
		GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
		UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
		q.name = "Ad Slot Face"; q.layer = slot.gameObject.layer;
		q.transform.SetParent(slot.parent, false);
		q.transform.localPosition = slot.localPosition + slot.localRotation * new Vector3(side * (slot.localScale.x * 0.5f + 0.004f), 0, 0);
		q.transform.localRotation = slot.localRotation * Quaternion.LookRotation(new Vector3(-side, 0, 0));
		q.transform.localScale = new Vector3(slot.localScale.z, slot.localScale.y, 1f);
		MeshRenderer mr = q.GetComponent<MeshRenderer>();
		mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
		mr.enabled = false;   // white panel until a picture is ready
		panels.Add(new Panel { r = mr, seed = seed & 0x7fffffff });
	}

	// For the tests: does every ad face on this vehicle show the picture it was given, from the campaign the vehicles run now?
	public string CheckVehicle(GameObject vehicle, int expectedFaces, out bool ok)
	{
		int faces = 0, right = 0; string wrong = "", ids = "";
		foreach (Panel p in panels)
		{
			if (p.r == null || !p.r.transform.IsChildOf(vehicle.transform)) continue;
			faces++;
			Creative c = vehicleCreatives.Count > 0 ? vehicleCreatives[p.seed % vehicleCreatives.Count] : null;
			Vector3 outward = p.r.transform.position - vehicle.transform.position; outward -= vehicle.transform.up * Vector3.Dot(outward, vehicle.transform.up) + vehicle.transform.forward * Vector3.Dot(outward, vehicle.transform.forward);
			if (c == null) wrong += " no-creative";
			else if (!p.r.enabled || !p.r.gameObject.activeInHierarchy) wrong += " hidden:" + c.id;
			else if (c.mat == null || p.r.sharedMaterial != c.mat || c.mat.GetTexture(BaseMap) == null) wrong += " wrong-picture:" + c.id;
			else if (Vector3.Dot(-p.r.transform.forward, outward) <= 0f) wrong += " faces-inward:" + c.id;
			else { right++; ids += " " + c.id; }
		}
		ok = faces == expectedFaces && right == faces;
		return string.Format("{0} of {1} faces right (expected {2}), campaign {3}:{4}{5}", right, faces, expectedFaces, VehicleCampaign ?? Campaign, ids, wrong);
	}

	// All vehicles near the camera, the traffic too: how many faces show their picture
	public string CheckTraffic(out bool ok)
	{
		int near = 0, right = 0;
		Vector3 eye = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
		foreach (Panel p in panels)
		{
			if (p.r == null || !p.r.gameObject.activeInHierarchy || (p.r.transform.position - eye).sqrMagnitude > radius * radius * 0.64f || vehicleCreatives.Count == 0) continue;
			near++;
			Creative c = vehicleCreatives[p.seed % vehicleCreatives.Count];
			if (p.r.enabled && c.mat != null && p.r.sharedMaterial == c.mat && c.mat.GetTexture(BaseMap) != null) right++;
		}
		ok = right >= near * 0.9f;   // (a few may just have come near and still be loading)
		return right + " of " + near + " ad faces near the camera show their own picture";
	}

	public void NextVehicleCampaign()
	{
		if (campaigns.Count < 1) return;
		string now = VehicleCampaign ?? Campaign;
		string next = campaigns[(campaigns.IndexOf(now) + 1) % campaigns.Count];
		SetVehicleCampaign(next == Campaign ? null : next);
	}

	void SetVehicleCampaign(string name)
	{
		if (vehicleCreatives != creatives) Unload(vehicleCreatives);
		VehicleCampaign = name;
		vehicleCreatives = name == null ? creatives : ReadCampaign(name);
		foreach (Panel p in panels) p.creative = -1;
		Debug.Log("TOSAKANA-ADS vehicle campaign now " + (name ?? Campaign + " (same as the boards)") + " (" + vehicleCreatives.Count + " creatives)");
	}

	void DressPanels()
	{
		if (vehicleCreatives.Count == 0) return;
		if (panelBlock == null) panelBlock = new MaterialPropertyBlock();
		Vector3 eye = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
		for (int i = panels.Count - 1; i >= 0; i--)
		{
			Panel p = panels[i];
			if (p.r == null) { panels.RemoveAt(i); continue; }
			if (!p.r.gameObject.activeInHierarchy || (p.r.transform.position - eye).sqrMagnitude > radius * radius) continue;
			int want = p.seed % vehicleCreatives.Count;
			if (p.creative == want) continue;
			Creative c = vehicleCreatives[want];
			c.lastUsed = Time.unscaledTime;
			if (c.mat == null) { if (!c.loading) StartCoroutine(LoadPicture(c)); continue; }
			p.r.sharedMaterial = c.mat;
			// the pictures are 2.9 : 1; a long bus panel shows two copies side by side, a little cropped top and bottom
			Vector3 sc = p.r.transform.localScale; float aspect = sc.x / Mathf.Max(0.01f, sc.y);
			// (a square delivery box shows the middle of the picture)
			Vector4 st;
			if (aspect >= 2.9f) { float copies = Mathf.Max(1f, Mathf.Round(aspect / 2.9f)), keep = Mathf.Clamp01(2.9f * copies / aspect); st = new Vector4(copies, keep, 0, (1f - keep) * 0.5f); }
			else { float part = aspect / 2.9f; st = new Vector4(part, 1f, (1f - part) * 0.5f, 0); }
			p.r.GetPropertyBlock(panelBlock);
			panelBlock.SetVector(BaseMapST, st);
			p.r.SetPropertyBlock(panelBlock);
			p.r.enabled = true; p.creative = want;
		}
	}

	void MeasurePanels(float dt, Vector3 eye)
	{
		foreach (Panel p in panels)
		{
			bool now = p.r != null && p.r.enabled && p.r.isVisible && p.creative >= 0 && p.creative < vehicleCreatives.Count
				&& (p.r.transform.position - eye).sqrMagnitude < 120f * 120f
				&& Vector3.Dot(-p.r.transform.forward, eye - p.r.transform.position) > 0f;
			if (now) { p.seconds += dt; vehicleCreatives[p.creative].seconds += dt; if (!p.seen) { p.views++; vehicleCreatives[p.creative].views++; } }
			p.seen = now;
		}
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
		if (Input.GetKeyDown(KeyCode.F6)) NextVehicleCampaign();
		scanTimer -= Time.unscaledDeltaTime;
		if (scanTimer <= 0f) { scanTimer = 0.5f; Scan(world); }
		screenTimer += Time.deltaTime;
		if (screenTimer >= screenSeconds) { screenTimer = 0; screenStep++; foreach (Slot s in active) if (s.premium && s.board != null) s.board.creative = -1; }
		Dress();
		DressPanels();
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
				rt.wrapModeU = TextureWrapMode.Repeat;   // (long bus panels show two copies side by side)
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
		List<Creative> all = new List<Creative>(creatives);
		if (vehicleCreatives != creatives) all.AddRange(vehicleCreatives);
		foreach (Creative c in all)
			if (c.mat != null && (old == null || c.lastUsed < old.lastUsed) && !InUse(c)) old = c;
		if (old == null) return;
		Destroy(old.mat.GetTexture(BaseMap)); Destroy(old.mat); old.mat = null; PicturesLoaded--;
	}

	bool InUse(Creative c)
	{
		foreach (Slot s in active) if (s.board != null && s.board.creative >= 0 && creatives[s.board.creative] == c) return true;
		foreach (Panel p in panels) if (p.r != null && p.creative >= 0 && p.creative < vehicleCreatives.Count && vehicleCreatives[p.creative] == c) return true;
		return false;
	}

	// ---------- impressions ----------
	readonly Plane[] planes = new Plane[6];
	void Measure(float dt)
	{
		Camera cam = Camera.main; if (cam == null) return;
		GeometryUtility.CalculateFrustumPlanes(cam, planes);
		bool night = DayNightIsNight();
		Vector3 eye = cam.transform.position;
		MeasurePanels(dt, eye);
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
		float vs = 0; int vseen = 0; foreach (Panel p in panels) if (p.seconds > 0) { vs += p.seconds; vseen++; }
		t.AppendLine(string.Format("vehicle ads: campaign {0}, {1} panels on vehicles now, {2} seen, {3:0.0} s in view", VehicleCampaign ?? Campaign + " (same as boards)", panels.Count, vseen, vs));
		if (vehicleCreatives != creatives)
		{
			Dictionary<string, float[]> vb = new Dictionary<string, float[]>();
			foreach (Creative c in vehicleCreatives) { if (c.views == 0) continue; if (!vb.ContainsKey(c.brand)) vb[c.brand] = new float[2]; vb[c.brand][0] += c.views; vb[c.brand][1] += c.seconds; }
			foreach (var kv in vb) t.AppendLine(string.Format("  vehicles, {0}: {1} views, {2:0.0} s", kv.Key, kv.Value[0], kv.Value[1]));
		}
		t.AppendLine("premium screens:");
		foreach (Slot s in premium)
			t.AppendLine(string.Format("  {0}: {1} views, {2:0.0} s, average screen share {3:0.0}%, closest {4}, at night {5:0.0} s", s.name, s.views, s.seconds, s.seconds > 0 ? 100f * s.coverageSum / s.seconds : 0, s.closest < 1e8f ? s.closest.ToString("0") + " m" : "-", s.nightSeconds));
		return t.ToString();
	}

	public void WriteReport()
	{
		string folder = DevFiles.Folder();   // (V20p: not Downloads: macOS privacy froze the game there)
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
