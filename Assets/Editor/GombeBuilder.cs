using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

// Version 17: the Gombe benchmark. The real streets and buildings of Gombe (OpenStreetMap, © OpenStreetMap contributors, ODbL)
// in a 1.5 km x 1.5 km area around Boulevard du 30 Juin, built in its own scene: Assets/Scenes/Gombe.unity.
// Tools > Tosakana > Build Gombe (V17 benchmark)
public static partial class CityBuilder
{
	const double GombeLat = -4.3045, GombeLon = 15.3060;   // downtown Gombe: Boulevard du 30 Juin toward the river (the most buildings)
	const float GombeHalf = 750f;
	static double metersPerLon;

	class MeshPart { public List<Vector3> v = new List<Vector3>(); public List<int> t = new List<int>(); public Material mat; public bool solid; public Vector2Int tile; public string kind; public List<Vector2> uv = new List<Vector2>(); }
	static Dictionary<string, MeshPart> parts;
	public static int GombeBuildings, GombeRoads;

	static MeshPart Part(string key, Material m, bool solid)
	{
		string full = key + " T" + curTile.x + "_" + curTile.y;   // every piece belongs to the tile being built
		MeshPart p;
		if (!parts.TryGetValue(full, out p)) { p = new MeshPart { mat = m, solid = solid, tile = curTile, kind = key }; parts[full] = p; }
		return p;
	}

	static Vector3 LatLon(Dictionary<string, object> g)
	{
		double lat = (double)g["lat"], lon = (double)g["lon"];
		// Version 18: the true Kinshasa world frame (UTM 33S at the Gombe origin). The old flat projection used
		// 111,320 m per degree of latitude, about 0.7 % too much here; the whole province now uses one frame.
		return WorldFrame.ToWorld(lat, lon);
	}

	// The playable area: the whole OpenStreetMap download (lat -4.335..-4.288, lon 15.255..15.340), about 9.4 km x 5.2 km
	static float areaXMin, areaXMax, areaZMin, areaZMax;
	static bool Inside(Vector3 p, float margin) { return p.x > areaXMin - margin && p.x < areaXMax + margin && p.z > areaZMin - margin && p.z < areaZMax + margin; }

	// ---------- Tiles (world streaming): 400 m x 400 m, each one its own scene ----------
	const float TileSize = 400f;
	static Vector2Int curTile;
	static Dictionary<Vector2Int, Transform> tileRoots;
	static Vector2Int TileOf(Vector3 p) { return new Vector2Int(Mathf.FloorToInt((p.x - areaXMin) / TileSize), Mathf.FloorToInt((p.z - areaZMin) / TileSize)); }
	static Transform TileRoot(Vector2Int t)
	{
		Transform r;
		if (!tileRoots.TryGetValue(t, out r))
		{
			r = new GameObject("Tile " + t.x + "_" + t.y).transform;   // a root object: it becomes its own scene
			tileRoots[t] = r;
		}
		return r;
	}

	static float RoadWidthOf(string kind)
	{
		switch (kind)
		{
			case "trunk": case "motorway": return 22f;
			case "primary": return 17f;
			case "secondary": return 13f;
			case "tertiary": return 10f;
			case "residential": case "unclassified": case "living_street": return 7.5f;
			case "service": return 5f;
			default: return 0f;   // footways and paths: just a sidewalk
		}
	}

	// A flat strip along a line (roads, sidewalks); the photo textures are laid by world position
	static void Ribbon(MeshPart p, List<Vector3> pts, float width, float y)
	{
		int n = pts.Count;
		if (n < 2) return;
		int start = p.v.Count;
		for (int i = 0; i < n; i++)
		{
			Vector3 a = pts[Mathf.Max(0, i - 1)], b = pts[Mathf.Min(n - 1, i + 1)];
			Vector3 d = b - a; d.y = 0;
			if (d.sqrMagnitude < 0.0001f) d = Vector3.forward;
			d.Normalize();
			Vector3 side = new Vector3(-d.z, 0, d.x) * (width / 2f);
			// keep the strip the same width around bends
			if (i > 0 && i < n - 1)
			{
				Vector3 d0 = (pts[i] - pts[i - 1]).normalized, d1 = (pts[i + 1] - pts[i]).normalized;
				float c = Mathf.Max(0.5f, Vector3.Dot(d0, d1) * 0.5f + 0.5f);
				side /= Mathf.Sqrt(c);
			}
			p.v.Add(pts[i] + side + Vector3.up * y);
			p.v.Add(pts[i] - side + Vector3.up * y);
		}
		for (int i = 0; i < n - 1; i++)
		{
			int l0 = start + i * 2, r0 = l0 + 1, l1 = l0 + 2, r1 = l0 + 3;
			p.t.AddRange(new[] { l0, l1, r0, r0, l1, r1 });
		}
	}

	static float Area(List<Vector3> poly)
	{
		float a = 0;
		for (int i = 0; i < poly.Count; i++) { Vector3 p = poly[i], q = poly[(i + 1) % poly.Count]; a += p.x * q.z - q.x * p.z; }
		return a / 2f;
	}

	// Ear clipping: the roof of any shape of building
	static List<int> Triangulate(List<Vector3> poly)
	{
		List<int> idx = new List<int>(), result = new List<int>();
		// leave out points in the middle of a straight wall (OSM outlines have many), they stop ear clipping
		for (int i = 0; i < poly.Count; i++)
		{
			Vector3 a = poly[(i + poly.Count - 1) % poly.Count], b = poly[i], c = poly[(i + 1) % poly.Count];
			float cross = (b.x - a.x) * (c.z - a.z) - (b.z - a.z) * (c.x - a.x);
			if (Mathf.Abs(cross) > 0.05f) idx.Add(i);
		}
		if (idx.Count < 3) return result;
		int guard = 0;
		while (idx.Count > 3 && guard++ < 5000)
		{
			bool clipped = false;
			for (int k = 0; k < idx.Count; k++)
			{
				int ia = idx[(k + idx.Count - 1) % idx.Count], ib = idx[k], ic = idx[(k + 1) % idx.Count];
				Vector3 a = poly[ia], b = poly[ib], c = poly[ic];
				if ((b.x - a.x) * (c.z - a.z) - (b.z - a.z) * (c.x - a.x) <= 0) continue;   // not convex here
				bool empty = true;
				foreach (int j in idx)
				{
					if (j == ia || j == ib || j == ic) continue;
					if (InTri(poly[j], a, b, c)) { empty = false; break; }
				}
				if (!empty) continue;
				result.AddRange(new[] { ia, ib, ic });
				idx.RemoveAt(k);
				clipped = true;
				break;
			}
			if (!clipped) break;
		}
		if (idx.Count == 3) result.AddRange(new[] { idx[0], idx[1], idx[2] });
		else if (idx.Count > 3)   // an odd shape: close the rest like a fan, so the roof is never open
			for (int k = 1; k + 1 < idx.Count; k++) result.AddRange(new[] { idx[0], idx[k], idx[k + 1] });
		return result;
	}

	static bool InTri(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
	{
		float d1 = (p.x - b.x) * (a.z - b.z) - (a.x - b.x) * (p.z - b.z);
		float d2 = (p.x - c.x) * (b.z - c.z) - (b.x - c.x) * (p.z - c.z);
		float d3 = (p.x - a.x) * (c.z - a.z) - (c.x - a.x) * (p.z - a.z);
		bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
		return !(neg && pos);
	}

	static void Quad(MeshPart p, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
	{
		int s = p.v.Count;
		p.v.Add(a); p.v.Add(b); p.v.Add(c); p.v.Add(d);
		p.t.AddRange(new[] { s, s + 3, s + 2, s, s + 2, s + 1 });
	}

	// A building from its real outline: walls, a flat roof and a low wall around the roof (parapet)
	static void OsmBuilding(List<Vector3> poly, Dictionary<string, object> tags)
	{
		if (poly.Count > 3 && (poly[0] - poly[poly.Count - 1]).sqrMagnitude < 0.01f) poly.RemoveAt(poly.Count - 1);
		if (poly.Count < 3) return;
		float area = Area(poly);
		if (area < 0) { poly.Reverse(); area = -area; }
		if (area < 12f) return;

		string kind = tags.ContainsKey("building") ? (string)tags["building"] : "yes";
		float floors;
		object lv;
		if (tags.TryGetValue("building:levels", out lv) && float.TryParse(lv.ToString(), out floors)) { }
		else if (kind == "house" || kind == "residential" || kind == "hut" || kind == "garage" || kind == "shed") floors = 1 + rng.Next(2);
		else if (kind == "apartments" || kind == "commercial" || kind == "office" || kind == "hotel" || kind == "government" || kind == "public") floors = 3 + rng.Next(7);
		else if (area > 900 && rng.NextDouble() < 0.18) floors = 10 + rng.Next(14);   // a Gombe tower
		else if (area > 500) floors = 3 + rng.Next(6);
		else if (area < 120) floors = 1 + rng.Next(2);
		else floors = 2 + rng.Next(3);
		float h = Mathf.Max(3.2f, floors * 3.3f);

		Material m = h > 20f ? Pick(towerMats) : rng.NextDouble() < 0.7 ? Pick(houseMats) : Pick(brightMats);
		OccMarkPoly(poly);
		BuildingMesh(poly, Mathf.Max(1f, h / 3.3f), m, false, Vector3.zero);
		GombeBuildings++;
	}

	static void FlushParts(Transform parent)
	{
		foreach (var kv in parts)
		{
			MeshPart p = kv.Value;
			if (p.v.Count == 0) continue;
			Mesh mesh = new Mesh { name = kv.Key, indexFormat = IndexFormat.UInt32 };
			mesh.SetVertices(p.v);
			mesh.SetTriangles(p.t, 0);
			if (p.uv.Count > 0) { while (p.uv.Count < p.v.Count) p.uv.Add(Vector2.zero); mesh.SetUVs(0, p.uv); }
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			Folder("Assets", "Gombe");
			string path = "Assets/Gombe/" + kv.Key.Replace(",", "_").Replace(" ", "_") + ".asset";
			mesh = SaveAsset(mesh, path);
			GameObject go = new GameObject(kv.Key);
			go.transform.SetParent(TileRoot(p.tile), false);
			go.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer mr = go.AddComponent<MeshRenderer>();
			mr.sharedMaterial = p.mat;
			if (p.solid) go.AddComponent<MeshCollider>().sharedMesh = mesh;
			Static(go);
			// Far away the small things are not drawn (LOD): roof props and awnings early, buildings when very small
			bool small = p.kind.StartsWith("Roof Props") || p.kind.StartsWith("Awnings") || p.kind.StartsWith("Ledges") || p.kind.StartsWith("Road Paint") ||
				p.kind.StartsWith("Wires") || p.kind.StartsWith("Shutters") || p.kind.StartsWith("Shop Signs") || p.kind.StartsWith("Gates");
			if (small || p.kind.StartsWith("Buildings") || p.kind.StartsWith("Parapets"))
			{
				LODGroup lod = go.AddComponent<LODGroup>();
				lod.SetLODs(new[] { new LOD(small ? 0.06f : 0.01f, new Renderer[] { mr }) });
				lod.RecalculateBounds();
			}
		}
	}

	static void LampAt(Transform parent, Vector3 at, Vector3 toRoad)
	{
		Shape(parent, PrimitiveType.Cylinder, "Lamp Post", darkMetal, at + Vector3.up * 4f, new Vector3(0.16f, 4f, 0.16f), Vector3.zero, false);
		GameObject bulb = Shape(parent, PrimitiveType.Sphere, "Lamp Bulb", lampGlow, at + toRoad * 1.6f + Vector3.up * 7.8f, new Vector3(0.6f, 0.3f, 0.6f), Vector3.zero, false);
		bulb.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
		GameObject lg = new GameObject("Lamp Light");
		lg.transform.SetParent(parent);
		lg.transform.position = at + toRoad * 1.6f + Vector3.up * 7.4f;
		Light l = lg.AddComponent<Light>();
		l.type = LightType.Point;
		l.range = 26f;
		l.intensity = 30f;
		l.color = new Color(1f, 0.74f, 0.45f);
		l.shadows = LightShadows.None;
		l.enabled = false;
		lg.AddComponent<StreetLight>();   // switched on at night even in a tile loaded later
		lampLights.Add(l);
	}

	[MenuItem("Tools/Tosakana/Build Gombe (V17 benchmark)")]
	public static void BuildGombe()
	{
		rng = new System.Random(243);
		font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
		Folder("Assets", "Materials");
		Folder("Assets", "Textures");
		Folder("Assets", "Scenes");
		Folder("Assets", "Prefabs");
		SetupURP();
		MakeMaterials();
		var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
		SetupLight();
		SkyPhoto();
		MakePostProcessing();
		city = new GameObject("Gombe (OpenStreetMap)").transform;
		metersPerLon = 111320.0 * Math.Cos(GombeLat * Math.PI / 180.0);
		Vector3 areaSW = WorldFrame.ToWorld(-4.335, 15.255), areaNE = WorldFrame.ToWorld(-4.288, 15.340);
		areaXMin = Mathf.Min(areaSW.x, areaNE.x) + 60f;
		areaXMax = Mathf.Max(areaSW.x, areaNE.x) - 60f;
		areaZMin = Mathf.Min(areaSW.z, areaNE.z) + 60f;
		areaZMax = Mathf.Max(areaSW.z, areaNE.z) - 60f;
		tileRoots = new Dictionary<Vector2Int, Transform>();
		curTile = Vector2Int.zero;
		AssetDatabase.DeleteAsset("Assets/Gombe");
		AssetDatabase.DeleteAsset("Assets/Scenes/Gombe Tiles");
		parts = new Dictionary<string, MeshPart>();
		lampLights.Clear();
		GombeBuildings = 0;
		GombeRoads = 0;

		// Kinshasa's red earth between the buildings (the real ground of the city), a little darker in the shade of yards
		Material earth = GroundMat("Gombe Earth", "red_dirt_mud_01", 5f, new Color(0.78f, 0.68f, 0.6f), 0.06f);
		Cube(city, "Ground", earth, new Vector3((areaXMin + areaXMax) / 2f, -0.05f, (areaZMin + areaZMax) / 2f), new Vector3(areaXMax - areaXMin, 0.1f, areaZMax - areaZMin), true);   // Version 18: only the hand-built area; the streamed Kinshasa ground goes on around it
		Transform street = new GameObject("Street Furniture").transform;
		street.SetParent(city);

		ledgeMat = Mat("Ledge Concrete", new Color(0.78f, 0.76f, 0.72f), 0.1f);
		ledgeMat.SetFloat("_Cull", 0f);   // roof walls and ledges: both sides
		paintMat = Mat("Road Paint", new Color(0.92f, 0.91f, 0.86f), 0.35f);
		tankMat = Mat("Water Tank", new Color(0.12f, 0.12f, 0.13f), 0.3f);
		RiverAndSignalMaterials();
		StreetLifeMaterials();
		MakeSignAtlas();
		jobPlaceNames.Clear();
		jobPlaces.Clear();
		Ads = GasStations = 0;
		var fuelPlaces = new List<Vector3>();
		Shops = Parcels = Poles = 0;
		var root = (Dictionary<string, object>)MiniJson.Parse(File.ReadAllText("Assets/Data/OSM/kinshasa_gombe.json"));
		gombeRoads = new List<RoadInfo>();
		var buildingWays = new List<KeyValuePair<List<Vector3>, Dictionary<string, object>>>();
		foreach (object o in (List<object>)root["elements"])
		{
			var e = (Dictionary<string, object>)o;
			// Gas stations at their real places (map points with amenity = fuel)
			if ((string)e["type"] == "node" && e.ContainsKey("tags") && e.ContainsKey("lat"))
			{
				var nt = (Dictionary<string, object>)e["tags"];
				object am;
				if (nt.TryGetValue("amenity", out am) && am.ToString() == "fuel")
				{
					Vector3 fp = LatLon(e);
					if (Inside(fp, -20f)) fuelPlaces.Add(fp);
				}
				continue;
			}
			if ((string)e["type"] != "way" || !e.ContainsKey("geometry") || !e.ContainsKey("tags")) continue;
			var tags = (Dictionary<string, object>)e["tags"];
			List<Vector3> pts = new List<Vector3>();
			bool any = false;
			foreach (object g in (List<object>)e["geometry"])
			{
				Vector3 p = LatLon((Dictionary<string, object>)g);
				pts.Add(p);
				if (Inside(p, 0)) any = true;
			}
			if (!any || pts.Count < 2) continue;
			if (tags.ContainsKey("highway"))
			{
				string kind = (string)tags["highway"];
				float w = RoadWidthOf(kind);
				if (w <= 0f) { curTile = TileOf(pts[pts.Count / 2]); Ribbon(Part("Footways", sidewalk, false), pts, 2.4f, 0.08f); continue; }
				int rank = kind == "trunk" ? 4 : kind == "primary" ? 3 : kind == "secondary" ? 2 : kind == "tertiary" ? 1 : 0;
				object ow, jn;
				bool oneway = (tags.TryGetValue("oneway", out ow) && (ow.ToString() == "yes" || ow.ToString() == "1" || ow.ToString() == "true")) ||
					(tags.TryGetValue("junction", out jn) && jn.ToString() == "roundabout");
				gombeRoads.Add(new RoadInfo { pts = pts, w = w, rank = rank, kind = kind, oneway = oneway, name = tags.ContainsKey("name") ? (string)tags["name"] : "" });
			}
			else if (tags.ContainsKey("building"))
				buildingWays.Add(new KeyValuePair<List<Vector3>, Dictionary<string, object>>(pts, tags));
		}

		// 1. The roads (and the ground they take)
		OccInit();
		FindJunctions();
		HashRoads();
		foreach (RoadInfo r in gombeRoads)
		{
			RoadDetail(r);
			foreach (Vector3 p in r.pts) OccMarkCircle(p, r.w / 2f + SidewalkWidth(r.rank) + 0.5f);
			GombeRoads++;
		}
		// The Fleuve Congo (before the buildings, so nothing is built in the water)
		BuildRiverFromMap();
		// 2. The real buildings (OpenStreetMap outlines)
		foreach (var bw in buildingWays) OsmBuilding(bw.Key, bw.Value);
		// Gas stations (before the filling, so their ground stays free)
		foreach (Vector3 fp in fuelPlaces)
		{
			Vector3 best = fp, dir = Vector3.forward;
			float bestD = float.MaxValue;
			foreach (RoadInfo r in gombeRoads)
				for (int i = 1; i < r.pts.Count; i++)
				{
					float dd = (r.pts[i] - fp).sqrMagnitude;
					if (dd < bestD) { bestD = dd; best = r.pts[i]; dir = (r.pts[i] - r.pts[i - 1]).normalized; }
				}
			if (bestD > 60f * 60f || !OccFree(fp)) continue;
			GasStation(fp, dir);
			OccMarkCircle(fp, 12f);
		}
		// Markets (rows of stalls inside the real market outlines)
		MarketsFromMap();
		// 3. Buildings along every street where the map has none (shops on the avenues, walled yards on the small streets)
		FillStreets();
		foreach (RoadInfo r in gombeRoads) ElectricPoles(r);

		// 4. Palms and street lamps along the big avenues; where you start
		Vector3 spawn = Vector3.zero, spawnDir = Vector3.right;
		float bestSpawn = float.MaxValue, spawnWidth = 17f, spawnWalk = 4.5f;
		int palms = 0;
		foreach (RoadInfo r in gombeRoads)
		{
			List<Vector3> pts = r.pts;
			if (r.rank >= 2)
			{
				float sw = SidewalkWidth(r.rank);
				for (int i = 4; i < pts.Count - 4; i += 16)   // every 32 m
				{
					if (r.nearJunction[i] || !Inside(pts[i], -10f)) continue;
					Vector3 side = SideAt(pts, i);
					float s = (i / 16) % 2 == 0 ? 1f : -1f;
					Vector3 ground = Vector3.up * SidewalkY;
					Vector3 palmAt = pts[i] + side * s * (r.w / 2f + sw - 1f) + ground, lampAt = pts[i] - side * s * (r.w / 2f + 0.8f) + ground;
					if (palms < 6000 && !OnOtherRoad(r, palmAt, 0.8f)) { Palm(TileRoot(TileOf(palmAt)), palmAt); palms++; }
					if ((i / 16) % 2 == 1 && !OnOtherRoad(r, lampAt, 0.4f)) LampAt(TileRoot(TileOf(lampAt)), lampAt, side * s);
				}
			}
			if (r.name == "Boulevard du 30 Juin")
				for (int i = 1; i < pts.Count; i++)
				{
					float dist = pts[i].magnitude;
					if (dist < bestSpawn && !r.nearJunction[i]) { bestSpawn = dist; spawn = pts[i]; spawnDir = (pts[i] - pts[i - 1]).normalized; spawnWidth = r.w; spawnWalk = SidewalkWidth(r.rank); }
				}
		}
		FlushParts(city);

		// You, your car and the camera
		Vector3 side0 = new Vector3(-spawnDir.z, 0, spawnDir.x);
		PlayerController player = MakePlayer();
		// you on the sidewalk on the right, your car in the right-hand lane (Kinshasa drives on the right)
		player.transform.SetPositionAndRotation(spawn - side0 * (spawnWidth / 2f + spawnWalk * 0.5f) + Vector3.up * 0.3f, Quaternion.LookRotation(spawnDir));
		Transform cars = new GameObject("Cars").transform;
		CarController car = MakeCar(cars, "Your Car", spawn - side0 * (spawnWidth * 0.25f) + spawnDir * 6f + Vector3.up * 0.15f, Quaternion.LookRotation(spawnDir).eulerAngles.y, false,
			Mat("Luxury Black", new Color(0.04f, 0.04f, 0.05f), 0.92f));
		Camera cam = Camera.main;
		cam.farClipPlane = 2500f;
		cam.fieldOfView = 60f;
		CameraLook(cam, true);
		CameraRig rig = cam.gameObject.AddComponent<CameraRig>();
		rig.target = player.transform;

		GameObject play = new GameObject("Gombe Free Roam");
		DayNight dn = play.AddComponent<DayNight>();
		dn.sun = UnityEngine.Object.FindObjectOfType<Light>();
		dn.lampGlow = lampGlow;
		dn.streetLights = new Light[0];   // the lamps live in the tiles: they register themselves (StreetLight)
		dn.hour = 10f;
		BenchmarkPlay bp = play.AddComponent<BenchmarkPlay>();
		MakeGombeLife(play, street);
		WorldStreamer streamer = play.AddComponent<WorldStreamer>();
		BuildSignals(play.AddComponent<TrafficSignals>());
		bp.player = player;
		bp.car = car;
		bp.rig = rig;

		// The screen: controls, and the OpenStreetMap credit (required by its license)
		GameObject canvasGo = new GameObject("Canvas");
		Canvas canvas = canvasGo.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
		scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		scaler.referenceResolution = new Vector2(1920, 1080);
		scaler.matchWidthOrHeight = 0.5f;
		bp.info = Label(canvasGo.transform, "Info", "", 24, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(1600, 34), Color.white, FontStyle.Bold);
		MakeGombeGame(play, bp, canvasGo.transform);
		Label(canvasGo.transform, "Credit", "TOSAKANA  ·  Gombe, Kinshasa  ·  map data © OpenStreetMap contributors", 20, TextAnchor.MiddleRight,
			new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -20), new Vector2(1000, 30), new Color(1, 1, 1, 0.85f), FontStyle.Bold);

		var buildScenes = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene("Assets/Scenes/Main.unity", true), new EditorBuildSettingsScene("Assets/Scenes/Gombe.unity", true) };
		EditorSceneManager.SaveScene(scene, "Assets/Scenes/Gombe.unity");   // (Unity needs it saved before it makes the tile scenes)
		Folder("Assets/Scenes", "Gombe Tiles");
		List<string> tileNames = new List<string>();
		List<Vector3> tileCenters = new List<Vector3>();
		foreach (var kv in tileRoots)
		{
			string tileName = "Gombe " + kv.Value.name;
			string tilePath = "Assets/Scenes/Gombe Tiles/" + tileName + ".unity";
			var tileScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
			UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(kv.Value.gameObject, tileScene);
			EditorSceneManager.SaveScene(tileScene, tilePath);
			EditorSceneManager.CloseScene(tileScene, true);
			buildScenes.Add(new EditorBuildSettingsScene(tilePath, true));
			tileNames.Add(tileName);
			tileCenters.Add(new Vector3(areaXMin + (kv.Key.x + 0.5f) * TileSize, 0, areaZMin + (kv.Key.y + 0.5f) * TileSize));
		}
		streamer.tileScenes = tileNames.ToArray();
		streamer.tileCenters = tileCenters.ToArray();
		streamer.tileSize = TileSize;
		EditorSceneManager.SetActiveScene(scene);
		EditorSceneManager.SaveScene(scene, "Assets/Scenes/Gombe.unity");
		EditorBuildSettings.scenes = buildScenes.ToArray();
		AssetDatabase.SaveAssets();
		Debug.Log("TOSAKANA-GOMBE done: " + MarketStalls + " market stalls, " + Shops + " shops (" + Ads + " wall ads, " + GasStations + " gas stations), " + Parcels + " walled yards, " + Poles + " electric poles, river " + RiverCells + " cells, " + SignalCount + " traffic lights, " + tileRoots.Count + " tiles, area " + ((areaXMax - areaXMin) / 1000f).ToString("0.0") + " x " + ((areaZMax - areaZMin) / 1000f).ToString("0.0") + " km, " + GombeBuildings + " buildings from the map + " + GombeFilled + " along the streets, " + GombeRoads + " roads, " + palms + " palms, " + lampLights.Count + " street lights");
		// Version 18: merge each tile's script-free props into one mesh per material (43,043 -> 12,924 renderers measured)
		GombeMergeProps.Run();
	}
}
