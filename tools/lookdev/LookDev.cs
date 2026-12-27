using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// The look lab: a test street with Kinshasa-like buildings, rendered with the old and the new building shader from the same
// camera positions, so the pictures can be compared side by side. Output: ~/Tosakana_Data/lookdev/out/<name>_<before|after>.png
public static class LookDev
{
	static string Out => Path.Combine(Path.GetDirectoryName(Application.dataPath), "out");

	struct B { public float x, z, w, d, h; public int style; public Color c; }
	// one street, 14 m wide, running along +z; buildings on both sides (real-ish Gombe mix)
	static readonly B[] Blocks =
	{
		new B { x = -14, z = 10, w = 12, d = 14, h = 6.6f, style = 0, c = new Color(0.86f, 0.80f, 0.67f) },
		new B { x = -14, z = 26, w = 12, d = 16, h = 13.2f, style = 1, c = new Color(0.88f, 0.74f, 0.40f) },
		new B { x = -16, z = 46, w = 16, d = 20, h = 42.9f, style = 2, c = new Color(0.86f, 0.62f, 0.52f) },
		new B { x = -14, z = 66, w = 12, d = 16, h = 9.9f, style = 0, c = new Color(0.80f, 0.58f, 0.56f) },
		new B { x = 14, z = 12, w = 12, d = 18, h = 9.9f, style = 1, c = new Color(0.93f, 0.90f, 0.82f) },
		new B { x = 16, z = 34, w = 16, d = 22, h = 59.4f, style = 3, c = new Color(0.50f, 0.58f, 0.66f) },
		new B { x = 14, z = 56, w = 12, d = 16, h = 6.6f, style = 0, c = new Color(0.20f, 0.36f, 0.70f) },
		new B { x = 14, z = 72, w = 12, d = 14, h = 16.5f, style = 2, c = new Color(0.82f, 0.66f, 0.42f) },
	};

	public static void Street() { Render("street", false); Render("street", true); EditorApplication.Exit(0); }

	static void Render(string name, bool after)
	{
		EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
		var sunGo = new GameObject("Sun"); var sun = sunGo.AddComponent<Light>();
		sun.type = LightType.Directional; sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
		sun.color = new Color(1f, 0.95f, 0.84f); sun.intensity = 1.35f; sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.85f;
		RenderSettings.ambientMode = AmbientMode.Trilight;
		RenderSettings.ambientSkyColor = new Color(0.62f, 0.7f, 0.82f); RenderSettings.ambientEquatorColor = new Color(0.58f, 0.56f, 0.52f);
		RenderSettings.ambientGroundColor = new Color(0.36f, 0.28f, 0.22f);
		RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogStartDistance = 120; RenderSettings.fogEndDistance = 900;
		RenderSettings.fogColor = new Color(0.78f, 0.80f, 0.82f);

		if (after) Haze();
		Shader old = Shader.Find("Tosakana/Building"), neu = Shader.Find("Tosakana/Facade");
		Debug.Log("LOOKDEV shaders: Building " + (old != null) + ", Facade " + (neu != null && neu.isSupported));
		Texture win = AssetDatabase.LoadAssetAtPath<Texture>("Assets/Textures/Windows.asset");
		string[] wallPhotos = { "plastered_wall_02", "painted_plaster_wall", "concrete_wall_008", "white_plaster_rough_02" };

		// ground and road
		Plane("Ground", new Vector3(0, -0.01f, 40), new Vector3(80, 1, 120), Photo("concrete_pavement_albedo"), 0.4f, new Color(0.85f, 0.8f, 0.72f));
		Plane("Road", new Vector3(0, 0, 40), new Vector3(14, 1, 120), Photo("asphalt_02_albedo"), 0.25f, Color.white);

		for (int k = 0; k < Blocks.Length; k++)
		{
			B b = Blocks[k];
			var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = "Building " + k;
			go.transform.position = new Vector3(b.x, b.h / 2, b.z); go.transform.localScale = new Vector3(b.w, b.h, b.d);
			var m = new Material(after ? neu : old);
			m.color = b.c; m.mainTexture = win;
			m.SetVector("_Tile", new Vector4(1f / 3.5f, 1f / 3.3f, 0, 0));
			m.SetTexture("_WallTex", Photo((b.style >= 2 ? wallPhotos[2] : wallPhotos[k % 2 == 0 ? 0 : 1]) + "_albedo"));
			m.SetFloat("_WallScale", 1f / 3f);
			m.SetTexture("_RoofTex", Photo("dirty_concrete_albedo")); m.SetFloat("_RoofScale", 0.25f);
			if (after) { m.SetFloat("_Style", b.style); m.SetFloat("_Grime", 0.65f); }
			go.GetComponent<Renderer>().sharedMaterial = m;
		}

		var camGo = new GameObject("Camera"); var cam = camGo.AddComponent<Camera>();
		cam.transform.position = new Vector3(3.5f, 1.7f, -6f); cam.transform.rotation = Quaternion.Euler(-4f, 0f, 0f);
		cam.fieldOfView = 60; cam.farClipPlane = 2000;
		var data = camGo.AddComponent<UniversalAdditionalCameraData>(); data.renderPostProcessing = true; data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
		var vol = new GameObject("Post").AddComponent<Volume>(); vol.isGlobal = true;
		var prof = ScriptableObject.CreateInstance<VolumeProfile>();
		prof.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
		var bloom = prof.Add<Bloom>(true); bloom.intensity.Override(0.3f); bloom.threshold.Override(1.1f);
		vol.sharedProfile = prof;

		Shot(cam, name + "_" + (after ? "after" : "before"));
		cam.transform.position = new Vector3(-4f, 1.7f, 18f); cam.transform.rotation = Quaternion.Euler(-12f, 58f, 0f);
		Shot(cam, name + "_close_" + (after ? "after" : "before"));
	}

	// Pale, milky Kinshasa sky and warm haze (V20): a procedural sky with a thick atmosphere, fog the colour of the horizon
	static void Haze()
	{
		var sky = new Material(Shader.Find("Skybox/Procedural"));
		// Kinshasa's dry-season sky: pale, hazy blue-white (not a sunset); the sun must drive the sky or it defaults low and orange
		var sunL = Object.FindObjectOfType<Light>(); if (sunL != null) RenderSettings.sun = sunL;
		sky.SetFloat("_AtmosphereThickness", 1.15f); sky.SetColor("_SkyTint", new Color(0.62f, 0.66f, 0.72f));
		sky.SetColor("_GroundColor", new Color(0.55f, 0.5f, 0.45f)); sky.SetFloat("_Exposure", 1.3f); sky.SetFloat("_SunSize", 0.05f);
		RenderSettings.skybox = sky;
		RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = 0.0028f;
		RenderSettings.fogColor = new Color(0.80f, 0.79f, 0.76f);
		RenderSettings.ambientSkyColor = new Color(0.70f, 0.72f, 0.76f);
	}

	static Camera Cam(Vector3 at, Vector3 euler, float fov = 50)
	{
		var camGo = new GameObject("Camera"); var cam = camGo.AddComponent<Camera>();
		cam.transform.position = at; cam.transform.rotation = Quaternion.Euler(euler); cam.fieldOfView = fov; cam.farClipPlane = 2000;
		var data = camGo.AddComponent<UniversalAdditionalCameraData>(); data.renderPostProcessing = true; data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
		var vol = new GameObject("Post").AddComponent<Volume>(); vol.isGlobal = true;
		var prof = ScriptableObject.CreateInstance<VolumeProfile>();
		prof.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
		var bloom = prof.Add<Bloom>(true); bloom.intensity.Override(0.3f); bloom.threshold.Override(1.1f);
		vol.sharedProfile = prof;
		return cam;
	}

	static void SunLight()
	{
		var sunGo = new GameObject("Sun"); var sun = sunGo.AddComponent<Light>();
		sun.type = LightType.Directional; sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
		sun.color = new Color(1f, 0.94f, 0.84f); sun.intensity = 1.25f; sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.8f;
		RenderSettings.ambientMode = AmbientMode.Trilight;
		RenderSettings.ambientEquatorColor = new Color(0.58f, 0.56f, 0.52f); RenderSettings.ambientGroundColor = new Color(0.36f, 0.28f, 0.22f);
		RenderSettings.fog = true;
	}

	// The new vehicles side by side: taxi, esprit de mort (two-tone and yellow), midibus, city bus, SUV, pick-up, saloon, wewa, cargo tricycle
	public static void Vehicles()
	{
		EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
		SunLight(); Haze();
		VehicleLooks.LitShader = Shader.Find("Universal Render Pipeline/Lit");
		Plane("Road", new Vector3(0, 0, 0), new Vector3(80, 1, 60), Photo("asphalt_02_albedo"), 0.25f, Color.white);
		var line = new (VehicleLooks.Look k, int seed)[] { (VehicleLooks.Look.TaxiHatch, 1), (VehicleLooks.Look.EspritDeMort, 2), (VehicleLooks.Look.EspritDeMort, 5),
			(VehicleLooks.Look.Midibus, 3), (VehicleLooks.Look.CityBus, 4), (VehicleLooks.Look.Suv, 6), (VehicleLooks.Look.Pickup, 7), (VehicleLooks.Look.Saloon, 8),
			(VehicleLooks.Look.Wewa, 9), (VehicleLooks.Look.CargoTricycle, 10), (VehicleLooks.Look.TaxiHatch, 11) };
		float x = -22f;
		foreach (var e in line)
		{
			var d = VehicleLooks.DimsOf(e.k);
			var root = new GameObject(e.k.ToString()).transform;
			root.position = new Vector3(x + d.w * 0.5f, 0, 0); root.rotation = Quaternion.Euler(0, 30, 0);
			VehicleLooks.Dress(root, e.k, e.seed, true);
			x += d.w + 2.2f;
		}
		Shot(Cam(new Vector3(-2f, 2.4f, 14f), new Vector3(8, 180, 0), 62), "vehicles_lineup");
		Shot(Cam(new Vector3(-18f, 1.6f, 6.5f), new Vector3(6, 160, 0), 45), "vehicles_taxi_van");
		Shot(Cam(new Vector3(9f, 1.4f, 5f), new Vector3(6, 200, 0), 45), "vehicles_wewa_tricycle");
		EditorApplication.Exit(0);
	}

	// Boulevard du 30 Juin, a 300 m test stretch: 2 x 4 lanes, a median, wide sidewalks, towers both sides.
	// before = the V19 look (old wall shader, clean blue sky, nothing on the street); after = V20 (facades, haze, kerbs,
	// guard rail, double lamps, royal palms, billboards, banner, kiosks, a market corner, new vehicles). Same cameras.
	public static void FacadeCheck()
	{
		foreach (string n in new[] { "Tosakana/Facade", "Tosakana/Building" })
		{
			Shader sh = Shader.Find(n);
			Debug.Log("LOOKDEV shader " + n + " found " + (sh != null) + (sh == null ? "" : " supported " + sh.isSupported + " hasError " + ShaderUtil.ShaderHasError(sh) + " passes " + sh.passCount));
			if (sh != null) foreach (var m in ShaderUtil.GetShaderMessages(sh)) Debug.Log("LOOKDEV msg " + m.severity + " line " + m.line + ": " + m.message + " (" + m.platform + ")");
		}
		// one cube per style and the old shader, side by side, then the middle pixel of each
		Scene();
		Shader old = Shader.Find("Tosakana/Building"), neu = Shader.Find("Tosakana/Facade");
		Texture win = AssetDatabase.LoadAssetAtPath<Texture>("Assets/Textures/Windows.asset");
		for (int k = 0; k < 5; k++)
		{
			var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.transform.position = new Vector3(-16 + k * 8, 5, 30); go.transform.localScale = new Vector3(6, 10, 6);
			var m = new Material(k == 4 ? old : neu); m.color = new Color(0.86f, 0.62f, 0.52f); m.mainTexture = win; m.SetVector("_Tile", new Vector4(1f / 3.5f, 1f / 3.3f, 0, 0));
			m.SetTexture("_WallTex", Photo("concrete_wall_008_albedo")); m.SetFloat("_WallScale", 1f / 3f); m.SetTexture("_RoofTex", Photo("dirty_concrete_albedo")); m.SetFloat("_RoofScale", 0.25f);
			if (k < 4) { m.SetFloat("_Style", k); m.SetFloat("_Grime", 0.6f); }
			go.GetComponent<Renderer>().sharedMaterial = m;
		}
		Camera cam = Cam(new Vector3(0, 5, 0), Vector3.zero, 70);
		Shot(cam, "facade_probe");
		var tex = new Texture2D(2, 2); tex.LoadImage(File.ReadAllBytes(Path.Combine(Out, "facade_probe.png")));
		for (int k = 0; k < 5; k++)
		{
			Vector3 sp = cam.WorldToScreenPoint(new Vector3(-16 + k * 8, 5, 27));
			Debug.Log("LOOKDEV probe " + (k == 4 ? "old" : "style " + k) + " pixel " + tex.GetPixel((int)sp.x, (int)sp.y));
		}
		EditorApplication.Exit(0);
	}

	public static void Boulevard() { foreach (string mode in new[] { "day", "night", "rain" }) { Blvd(false, mode); Blvd(true, mode); } EditorApplication.Exit(0); }

	static void Blvd(bool after, string mode)
	{
		EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
		SunLight(); if (after) Haze(); else { RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogStartDistance = 120; RenderSettings.fogEndDistance = 900; RenderSettings.fogColor = new Color(0.78f, 0.8f, 0.82f); RenderSettings.ambientSkyColor = new Color(0.62f, 0.7f, 0.82f); }
		VehicleLooks.LitShader = Shader.Find("Universal Render Pipeline/Lit");
		Shader old = Shader.Find("Tosakana/Building"), neu = Shader.Find("Tosakana/Facade");
		Texture win = AssetDatabase.LoadAssetAtPath<Texture>("Assets/Textures/Windows.asset");
		Transform root = new GameObject("Boulevard").transform;
		const float lane = 3.3f, median = 3f, walk = 7f; float half = median * 0.5f + 4 * lane;   // 14.7 m from the centre to the kerb
		Plane("Road", new Vector3(0, 0, 150), new Vector3(half * 2, 1, 320), Photo("asphalt_02_albedo"), 0.25f, after ? new Color(0.92f, 0.9f, 0.88f) : Color.white);
		foreach (float sd in new[] { -1f, 1f })
			Plane("Sidewalk", new Vector3(sd * (half + walk * 0.5f), 0.12f, 150), new Vector3(walk, 1, 320), Photo("concrete_pavement_albedo"), 0.5f, after ? new Color(0.86f, 0.62f, 0.56f) : new Color(0.85f, 0.8f, 0.72f));
		Plane("Median", new Vector3(0, 0.1f, 150), new Vector3(median, 1, 320), Photo(after ? "sparse_grass_albedo" : "concrete_pavement_albedo"), 0.4f, Color.white);
		// lane paint
		var paint = VehicleLooks.Mat(new Color(0.92f, 0.92f, 0.9f), 0.2f);
		foreach (float sd in new[] { -1f, 1f })
			for (int l = 1; l < 4; l++)
				for (float z = -10; z < 310; z += 9f)
				{
					var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.transform.position = new Vector3(sd * (median * 0.5f + l * lane), 0.012f, z);
					g.transform.localScale = new Vector3(0.15f, 0.01f, 3f); g.GetComponent<Renderer>().sharedMaterial = paint; Object.DestroyImmediate(g.GetComponent<Collider>());
				}
		// buildings: a Gombe mix from the references (salmon / ochre / cream towers, a glass tower, lower blocks)
		var rnd = new System.Random(30);
		Color[] towerC = { new Color(0.86f, 0.62f, 0.52f), new Color(0.82f, 0.66f, 0.42f), new Color(0.92f, 0.88f, 0.80f), new Color(0.85f, 0.80f, 0.70f) };
		Color[] lowC = { new Color(0.93f, 0.9f, 0.82f), new Color(0.88f, 0.74f, 0.4f), new Color(0.2f, 0.36f, 0.7f), new Color(0.80f, 0.58f, 0.56f) };
		foreach (float sd in new[] { -1f, 1f })
			for (float z = -5; z < 300;)
			{
				float w = 18 + rnd.Next(16), d = 18 + rnd.Next(10); int style; float h;
				double q = rnd.NextDouble();
				if (q < 0.35) { style = 2; h = 3.3f * (8 + rnd.Next(14)); } else if (q < 0.45) { style = 3; h = 3.3f * (12 + rnd.Next(10)); } else { style = rnd.NextDouble() < 0.5 ? 1 : 0; h = 3.3f * (2 + rnd.Next(3)); }
				var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.transform.SetParent(root, false);
				go.transform.position = new Vector3(sd * (half + walk + d * 0.5f), h / 2, z + w * 0.5f); go.transform.localScale = new Vector3(d, h, w);
				var m = new Material(after ? neu : old);
				m.color = style >= 2 ? (style == 3 ? new Color(0.5f, 0.58f, 0.66f) : towerC[rnd.Next(towerC.Length)]) : lowC[rnd.Next(lowC.Length)];
				if (!after && style >= 2) m.color = new Color(0.62f, 0.64f, 0.68f);   // V19: grey/blue towers
				m.mainTexture = win; m.SetVector("_Tile", new Vector4(1f / 3.5f, 1f / 3.3f, 0, 0));
				m.SetTexture("_WallTex", Photo((style >= 2 ? "concrete_wall_008" : "plastered_wall_02") + "_albedo")); m.SetFloat("_WallScale", 1f / 3f);
				m.SetTexture("_RoofTex", Photo("dirty_concrete_albedo")); m.SetFloat("_RoofScale", 0.25f);
				if (after) { m.SetFloat("_Style", style); m.SetFloat("_Grime", 0.6f); }
				go.GetComponent<Renderer>().sharedMaterial = m;
				if (after && style == 2 && rnd.NextDouble() < 0.5)   // rooftop billboard
					StreetKit.Place(root, "Roof Billboard", StreetKit.Billboard(12, 5, 2.5f), new Vector3(sd * (half + walk + 4), h, z + w * 0.5f), sd > 0 ? -90 : 90,
						StreetKit.M(new Color(0.15f, 0.15f, 0.16f), 0.3f, 0.5f), StreetKit.M(Poster(rnd.Next(4)), 0.2f));
				z += w + 2 + rnd.Next(6);
			}
		if (after)
		{
			var steel = StreetKit.M(new Color(0.55f, 0.57f, 0.6f), 0.5f, 0.7f); var lampGlass = StreetKit.M(new Color(1f, 0.95f, 0.85f), 0.9f, 0, true);
			var red = StreetKit.M(new Color(0.75f, 0.12f, 0.1f), 0.3f); var white = StreetKit.M(new Color(0.92f, 0.92f, 0.9f), 0.3f);
			Mesh kerb = StreetKit.Kerb(20), rail = StreetKit.GuardRail(20), lamp = StreetKit.DoubleLamp();
			for (float z = 0; z < 300; z += 20)
			{
				foreach (float sd in new[] { -1f, 1f })
				{
					StreetKit.Place(root, "Kerb", kerb, new Vector3(sd * median * 0.5f, 0, z + 10), 0, red, white);
					StreetKit.Place(root, "Kerb", kerb, new Vector3(sd * half, 0, z + 10), 0, red, white);
				}
				StreetKit.Place(root, "Guard Rail", rail, new Vector3(0, 0.1f, z + 10), 0, steel);
			}
			for (float z = 8; z < 300; z += 34) StreetKit.Place(root, "Lamp", lamp, new Vector3(0, 0.1f, z), 90, steel, lampGlass);
			var trunk = StreetKit.M(new Color(0.62f, 0.6f, 0.56f), 0.2f); var shaft = StreetKit.M(new Color(0.35f, 0.5f, 0.25f), 0.3f); var leaf = StreetKit.M(new Color(0.22f, 0.36f, 0.14f), 0.25f);
			for (float z = 25; z < 300; z += 34) StreetKit.Place(root, "Royal Palm", StreetKit.Palm((int)z, true), new Vector3(0.6f, 0.1f, z), (z * 37) % 360, trunk, shaft, leaf);
			foreach (float sd in new[] { -1f, 1f })   // sidewalk lamps and trees
				for (float z = 15; z < 300; z += 40)
				{
					StreetKit.Place(root, "Mango", StreetKit.Mango((int)(z + sd * 7)), new Vector3(sd * (half + walk - 1.5f), 0.12f, z), z * 11, StreetKit.M(new Color(0.3f, 0.24f, 0.18f), 0.2f), StreetKit.M(new Color(0.13f, 0.25f, 0.1f), 0.2f));
				}
			// billboards on poles, a banner across the street, kiosks, a market corner
			StreetKit.Place(root, "Billboard", StreetKit.Billboard(), new Vector3(-(half + 3f), 0.12f, 62), 90, StreetKit.M(new Color(0.2f, 0.2f, 0.22f), 0.3f, 0.6f), StreetKit.M(Poster(0), 0.2f));
			StreetKit.Place(root, "Billboard", StreetKit.Billboard(6, 3, 5, false), new Vector3(half + 3f, 0.12f, 95), -90, StreetKit.M(new Color(0.2f, 0.2f, 0.22f), 0.3f, 0.6f), StreetKit.M(Poster(2), 0.2f));
			StreetKit.Place(root, "Banner", StreetKit.StreetBanner(half * 2 + 2), new Vector3(0, 0.1f, 120), 0, StreetKit.M(new Color(0.3f, 0.3f, 0.3f), 0.3f, 0.5f), StreetKit.M(Poster(1), 0.15f));
			Color[] para = { new Color(0.8f, 0.12f, 0.1f), new Color(0.1f, 0.45f, 0.2f), new Color(0.1f, 0.3f, 0.7f), new Color(0.95f, 0.8f, 0.1f), new Color(0.95f, 0.95f, 0.92f) };
			for (int i = 0; i < 3; i++)
				StreetKit.Place(root, "Kiosk", StreetKit.Kiosk(), new Vector3(half + 2.5f, 0.12f, 30 + i * 3.2f), -90, StreetKit.M(para[i % 3], 0.4f), StreetKit.M(para[(i + 3) % 5], 0.2f), StreetKit.M(para[(i + 1) % 5], 0.2f), steel);
			Color[] goods = { new Color(0.8f, 0.2f, 0.1f), new Color(0.85f, 0.85f, 0.7f), new Color(0.95f, 0.55f, 0.1f) };
			for (int i = 0; i < 8; i++)
			{
				var at = new Vector3(-(half + 1.8f + (i % 2) * 2.4f), 0.12f, 12 + (i / 2) * 3.0f);
				StreetKit.Place(root, "Stall", StreetKit.Stall(i), at, 90 + (i % 3) * 8, StreetKit.M(new Color(0.45f, 0.32f, 0.2f), 0.2f), StreetKit.M(i % 2 == 0 ? new Color(0.85f, 0.25f, 0.25f) : new Color(0.25f, 0.45f, 0.8f), 0.2f),
					StreetKit.M(para[i % 5], 0.2f), StreetKit.M(para[(i + 2) % 5], 0.2f), StreetKit.M(goods[i % 3], 0.4f), StreetKit.M(new Color(0.2f, 0.4f, 0.8f), 0.5f));
			}
			Mesh chair = StreetKit.PlasticChair();
			for (int i = 0; i < 10; i++) StreetKit.Place(root, "Chair", chair, new Vector3(-(half + 1.2f + (i % 3) * 0.9f), 0.12f, 26 + i * 0.8f), i * 41, StreetKit.M(i % 3 == 0 ? new Color(0.15f, 0.35f, 0.8f) : new Color(0.93f, 0.93f, 0.9f), 0.4f));
			StreetKit.Place(root, "Bananas", StreetKit.BananaPile(1), new Vector3(-(half + 1.0f), 0.12f, 22), 10, StreetKit.M(new Color(0.6f, 0.48f, 0.32f), 0.1f), StreetKit.M(new Color(0.9f, 0.82f, 0.2f), 0.3f));
			StreetKit.Place(root, "Fabric", StreetKit.FabricStall(3), new Vector3(-(half + 4.5f), 0.12f, 40), 90, StreetKit.M(new Color(0.5f, 0.45f, 0.4f), 0.3f, 0.4f),
				StreetKit.M(new Color(0.9f, 0.45f, 0.1f), 0.2f), StreetKit.M(new Color(0.15f, 0.35f, 0.75f), 0.2f), StreetKit.M(new Color(0.2f, 0.6f, 0.3f), 0.2f), StreetKit.M(new Color(0.6f, 0.15f, 0.5f), 0.2f));
		}
		// traffic: 18 vehicles in the lanes, the reference mix (many yellow taxis, SUVs, vans, a midibus, wewas)
		var mix = new[] { VehicleLooks.Look.TaxiHatch, VehicleLooks.Look.TaxiHatch, VehicleLooks.Look.Suv, VehicleLooks.Look.TaxiHatch, VehicleLooks.Look.EspritDeMort, VehicleLooks.Look.Pickup,
			VehicleLooks.Look.Wewa, VehicleLooks.Look.TaxiHatch, VehicleLooks.Look.Saloon, VehicleLooks.Look.Midibus, VehicleLooks.Look.Suv, VehicleLooks.Look.Wewa, VehicleLooks.Look.TaxiHatch,
			VehicleLooks.Look.EspritDeMort, VehicleLooks.Look.CargoTricycle, VehicleLooks.Look.TaxiHatch, VehicleLooks.Look.Suv, VehicleLooks.Look.Wewa };
		var tr = new System.Random(5); var oldCar = new[] { new Color(0.95f, 0.8f, 0.1f), new Color(0.1f, 0.1f, 0.1f), new Color(0.12f, 0.55f, 0.85f), new Color(0.93f, 0.94f, 0.95f) };
		for (int i = 0; i < mix.Length; i++)
		{
			float sd = i % 3 == 0 ? -1f : 1f; int ln = tr.Next(4);
			Vector3 at = new Vector3(sd * (median * 0.5f + (ln + 0.5f) * lane), 0, 6 + i * 11 + tr.Next(5));
			var t = new GameObject("Car").transform; t.SetParent(root, false); t.position = at; t.rotation = Quaternion.Euler(0, sd > 0 ? 0 : 180, 0);
			if (after) VehicleLooks.Dress(t, mix[i], i * 7 + 1, true);
			else
			{   // the V19 look: stacked boxes
				var d = VehicleLooks.DimsOf(mix[i]); Color c = mix[i] == VehicleLooks.Look.TaxiHatch ? oldCar[0] : oldCar[1 + i % 3];
				foreach (var bx in new[] { (new Vector3(0, d.wheelR + 0.4f, 0), new Vector3(d.w, 0.8f, d.len), c), (new Vector3(0, d.wheelR + 1.0f, -0.2f), new Vector3(d.w - 0.1f, 0.45f, d.len * 0.55f), new Color(0.08f, 0.1f, 0.12f)) })
				{
					var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.transform.SetParent(t, false); g.transform.localPosition = bx.Item1; g.transform.localScale = bx.Item2;
					g.GetComponent<Renderer>().sharedMaterial = VehicleLooks.Mat(bx.Item3, 0.35f);
				}
			}
		}
		if (after)
		{
			var pr = new System.Random(77);
			foreach (float sd in new[] { -1f, 1f })
				for (int g = 0; g < 26; g++)
				{
					// groups of 1-4 standing and talking, or walking along; denser near the market corner
					float z = (float)pr.NextDouble() * 140f * (sd < 0 ? 0.6f : 1f);
					Vector3 c = new Vector3(sd * (half + 0.8f + (float)pr.NextDouble() * (walk - 2f)), 0.12f, z);
					int n = 1 + pr.Next(4); bool walking = pr.NextDouble() < 0.5;
					for (int i = 0; i < n; i++)
					{
						var person = PeopleKit.Person(root, pr.NextDouble() < 0.5, pr.Next(), false, walking ? (float)pr.NextDouble() : 0f);
						float a = i * 2.1f;
						person.position = c + (walking ? new Vector3((i % 2) * 0.6f, 0, i * 0.5f) : new Vector3(Mathf.Cos(a) * 0.7f, 0, Mathf.Sin(a) * 0.7f));
						person.rotation = walking ? Quaternion.Euler(0, pr.NextDouble() < 0.5 ? 0 : 180, 0) : Quaternion.LookRotation(c - person.position + new Vector3(0.001f, 0, 0));
					}
				}
		}
		// time of day and weather
		if (mode == "night")
		{
			var sun = Object.FindObjectOfType<Light>(); sun.intensity = 0.04f; sun.color = new Color(0.5f, 0.6f, 0.9f);
			RenderSettings.ambientSkyColor = new Color(0.05f, 0.06f, 0.1f); RenderSettings.ambientEquatorColor = new Color(0.05f, 0.05f, 0.07f); RenderSettings.ambientGroundColor = new Color(0.03f, 0.03f, 0.03f);
			RenderSettings.fogColor = new Color(0.06f, 0.06f, 0.09f); RenderSettings.skybox = null;
			Shader.SetGlobalFloat("_TosakanaNight", 1f);
			// lamps: sodium on the sidewalks, white LED on the median (references: mixed light); lit shops and the bar terrace
			for (float z = 8; z < 300; z += 34)
				foreach (float sd in new[] { -1f, 1f })
				{
					var l = new GameObject("Lamp Light").AddComponent<Light>(); l.type = LightType.Point; l.range = 22; l.intensity = 2.2f;
					l.color = after ? new Color(0.85f, 0.9f, 1f) : new Color(1f, 0.85f, 0.6f); l.transform.position = new Vector3(sd * 2.4f, 10.5f, z);
				}
			if (after)
			{
				for (float z = 25; z < 300; z += 45) { var l = new GameObject("Sodium").AddComponent<Light>(); l.type = LightType.Point; l.range = 18; l.intensity = 2.5f; l.color = new Color(1f, 0.62f, 0.25f); l.transform.position = new Vector3(-(half + 4), 7f, z); }
				Color[] led = { new Color(1f, 0.1f, 0.2f), new Color(0.1f, 1f, 0.3f), new Color(0.2f, 0.3f, 1f), new Color(0.8f, 0.2f, 1f) };
				for (int i = 0; i < 8; i++) { var l = new GameObject("Bar LED").AddComponent<Light>(); l.type = LightType.Point; l.range = 9; l.intensity = 3f; l.color = led[i % 4]; l.transform.position = new Vector3(half + 3f + (i % 2) * 2f, 2.6f, 20 + i * 3f); }
			}
			foreach (var mr in Object.FindObjectsOfType<MeshRenderer>())   // car lights on
				if (mr.name == "Light" || mr.name == "Tail" || mr.name == "Headlight") { var l = new GameObject("Car Light").AddComponent<Light>(); l.type = LightType.Spot; l.range = 25; l.spotAngle = 60; l.intensity = mr.name == "Tail" ? 0.6f : 3f;
					l.color = mr.name == "Tail" ? new Color(1, 0.1f, 0.05f) : new Color(1, 0.95f, 0.85f); l.transform.position = mr.transform.position; l.transform.rotation = mr.transform.parent.rotation * Quaternion.Euler(10, mr.name == "Tail" ? 180 : 0, 0); }
		}
		else Shader.SetGlobalFloat("_TosakanaNight", 0f);
		if (mode == "rain")
		{
			var sun = Object.FindObjectOfType<Light>(); sun.intensity = 0.55f; sun.shadowStrength = 0.3f;
			RenderSettings.ambientSkyColor = new Color(0.45f, 0.48f, 0.52f); RenderSettings.fogColor = new Color(0.55f, 0.57f, 0.6f);
			if (RenderSettings.fogMode == FogMode.ExponentialSquared) RenderSettings.fogDensity = 0.006f; else RenderSettings.fogEndDistance = 500;
			Shader.SetGlobalFloat("_TosakanaWet", after ? 1f : 0f);
			if (after)
				foreach (var mr in Object.FindObjectsOfType<MeshRenderer>())   // wet asphalt and sidewalks: dark and glossy, with puddles of reflection
					if (mr.name == "Road" || mr.name == "Sidewalk") { var m = mr.sharedMaterial; m.SetFloat("_Smoothness", 0.82f); m.SetColor("_BaseColor", m.GetColor("_BaseColor") * 0.55f); }
			if (after) { var probe = new GameObject("Reflections").AddComponent<ReflectionProbe>(); probe.transform.position = new Vector3(0, 3, 40); probe.size = new Vector3(80, 40, 320); probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime; probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting; probe.RenderProbe(); }
		}
		else Shader.SetGlobalFloat("_TosakanaWet", 0f);
		string tag = (mode == "day" ? "" : mode + "_") + (after ? "after" : "before");
		Shot(Cam(new Vector3(7.5f, 1.6f, -14f), new Vector3(-2, 0, 0), 62), "boulevard_drive_" + tag);
		Shot(Cam(new Vector3(half + 5f, 1.7f, 8f), new Vector3(0, -20, 0), 60), "boulevard_sidewalk_" + tag);
		Shot(Cam(new Vector3(-half - 2f, 28f, -30f), new Vector3(24, 18, 0), 55), "boulevard_above_" + tag);
	}

	// fictional posters: flat colour fields standing in for our own sponsor artwork (the game's ad system dresses the real slots)
	static Color Poster(int i)
	{
		Color[] p = { new Color(0.85f, 0.15f, 0.12f), new Color(0.98f, 0.8f, 0.1f), new Color(0.1f, 0.4f, 0.85f), new Color(0.15f, 0.6f, 0.3f) };
		return p[i % p.Length];
	}

	// The new landmark models, one shot each (V20 models only; the in-game before/after comes after integration)
	public static void Landmarks()
	{
		VehicleLooks.LitShader = Shader.Find("Universal Render Pipeline/Lit");
		System.Func<Color, float, Material> M = (c, sm) => StreetKit.M(c, sm);
		Material cream = null, white = null, glass = null, dark = null;
		System.Action Scene = () => { LookDev.Scene(); cream = M(new Color(0.9f, 0.86f, 0.76f), 0.25f); white = M(new Color(0.95f, 0.95f, 0.93f), 0.3f); glass = StreetKit.M(new Color(0.18f, 0.25f, 0.32f), 0.92f, 0.4f); dark = M(new Color(0.12f, 0.12f, 0.13f), 0.2f); };   // (materials made after the new scene, or it unloads them)
		// Stade des Martyrs
		Scene(); Plane("Ground", new Vector3(0, 0, 0), new Vector3(600, 1, 600), Photo("concrete_pavement_albedo"), 0.03f, new Color(0.78f, 0.62f, 0.5f));
		StreetKit.Place(null, "Stade", LandmarkKit.Stadium(), Vector3.zero, 0, cream, M(new Color(0.75f, 0.12f, 0.12f), 0.3f), M(new Color(0.1f, 0.4f, 0.8f), 0.3f), M(new Color(0.95f, 0.65f, 0.1f), 0.3f),
			M(new Color(0.2f, 0.5f, 0.2f), 0.1f), M(new Color(0.7f, 0.3f, 0.22f), 0.1f), dark, M(new Color(0.8f, 0.12f, 0.12f), 0.3f));
		Shot(Cam(new Vector3(-150, 120, -260), new Vector3(22, 30, 0), 50), "landmark_stade_martyrs_air");
		Shot(Cam(new Vector3(-30, 1.7f, -215), new Vector3(-12, 8, 0), 60), "landmark_stade_martyrs_street");
		// Palais du Peuple
		Scene(); Plane("Ground", Vector3.zero, new Vector3(600, 1, 600), Photo("sparse_grass_albedo"), 0.03f, Color.white);
		StreetKit.Place(null, "Palais", LandmarkKit.PalaisDuPeuple(), Vector3.zero, 0, cream, white, glass, M(new Color(0.75f, 0.72f, 0.65f), 0.2f), M(new Color(0.82f, 0.8f, 0.74f), 0.2f));
		var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder); pole.transform.position = new Vector3(35, 15, 70); pole.transform.localScale = new Vector3(0.4f, 15, 0.4f); pole.GetComponent<Renderer>().sharedMaterial = white;
		Shot(Cam(new Vector3(10, 1.7f, 150), new Vector3(-6, 180, 0), 55), "landmark_palais_du_peuple");
		// Centre Financier (dusk: the fins lit)
		Scene(); Plane("Ground", Vector3.zero, new Vector3(600, 1, 600), Photo("concrete_pavement_albedo"), 0.05f, new Color(0.8f, 0.78f, 0.74f));
		StreetKit.Place(null, "Centre Financier", LandmarkKit.FinanceTowers(), Vector3.zero, 0, glass, M(new Color(0.85f, 0.88f, 0.95f), 0.6f), M(new Color(0.55f, 0.5f, 0.45f), 0.3f), StreetKit.M(new Color(0.8f, 0.62f, 0.3f), 0.6f, 0.8f),
			StreetKit.M(new Color(0.2f, 0.35f, 0.5f), 0.95f), StreetKit.M(new Color(0.9f, 0.1f, 0.1f), 0.4f, 0, true));
		Shot(Cam(new Vector3(60, 25, 220), new Vector3(-8, 196, 0), 55), "landmark_centre_financier");
		// Tour de l'Echangeur
		Scene(); Plane("Ground", Vector3.zero, new Vector3(800, 1, 800), Photo("asphalt_02_albedo"), 0.03f, Color.white);
		StreetKit.Place(null, "Echangeur", LandmarkKit.EchangeurTower(), Vector3.zero, 0, M(new Color(0.72f, 0.7f, 0.66f), 0.15f), dark, M(new Color(0.3f, 0.5f, 0.2f), 0.1f), M(new Color(0.35f, 0.35f, 0.36f), 0.2f));
		Shot(Cam(new Vector3(40, 1.7f, -160), new Vector3(-28, -12, 0), 60), "landmark_echangeur");
		// N'djili
		Scene(); Plane("Ground", Vector3.zero, new Vector3(800, 1, 800), Photo("asphalt_02_albedo"), 0.03f, Color.white);
		StreetKit.Place(null, "Ndjili", LandmarkKit.AirportTerminal(), Vector3.zero, 0, white, glass, M(new Color(0.55f, 0.56f, 0.58f), 0.3f), StreetKit.M(new Color(0.3f, 0.45f, 0.5f), 0.9f));
		Shot(Cam(new Vector3(60, 4f, 140), new Vector3(-2, 200, 0), 60), "landmark_ndjili");
		EditorApplication.Exit(0);
	}
	static void Scene() { EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); SunLight(); Haze(); }

	// The street sounds (made in code) written as WAV files so they can be checked and heard
	public static void Sounds()
	{
		string dir = System.IO.Path.Combine(Out, "sounds"); System.IO.Directory.CreateDirectory(dir);
		var list = new (string, AudioClip)[] {
			("traffic", StreetAmbience.Traffic()), ("crowd_murmur", StreetAmbience.Murmur()), ("market_murmur_dense", StreetAmbience.Murmur(30, 9)),
			("night_crickets_frogs", StreetAmbience.Night(true)), ("rain_tin_roofs", StreetAmbience.Rain()), ("generator", StreetAmbience.Generator()),
			("wewa_engine", StreetAmbience.Wewa()), ("bar_music_1", StreetAmbience.BarMusic(1)), ("bar_music_2", StreetAmbience.BarMusic(2)), ("bar_music_3", StreetAmbience.BarMusic(3)) };
		foreach (var (name, clip) in list)
		{
			var d = new float[clip.samples * clip.channels]; clip.GetData(d, 0);
			float peak = 0; double sum = 0; int bad = 0; foreach (float x in d) { if (float.IsNaN(x) || float.IsInfinity(x)) bad++; else { peak = Mathf.Max(peak, Mathf.Abs(x)); sum += x * x; } }
			using (var f = new System.IO.BinaryWriter(System.IO.File.Create(System.IO.Path.Combine(dir, name + ".wav"))))
			{
				int bytes = d.Length * 2; f.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); f.Write(36 + bytes); f.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
				f.Write(16); f.Write((short)1); f.Write((short)1); f.Write(clip.frequency); f.Write(clip.frequency * 2); f.Write((short)2); f.Write((short)16);
				f.Write(System.Text.Encoding.ASCII.GetBytes("data")); f.Write(bytes); foreach (float x in d) f.Write((short)(Mathf.Clamp(float.IsNaN(x) ? 0 : x, -1f, 1f) * 32000));
			}
			Debug.Log($"LOOKDEV sound {name}: {clip.length:F1} s, peak {peak:F2}, rms {System.Math.Sqrt(sum / d.Length):F3}, bad samples {bad}");
		}
		EditorApplication.Exit(0);
	}

	// People close up: 12 people in the street (the new smooth bodies and clothing), and passengers seen through a taxi window
	public static void People()
	{
		EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
		SunLight(); Haze(); VehicleLooks.LitShader = Shader.Find("Universal Render Pipeline/Lit");
		Plane("Sidewalk", new Vector3(0, 0, 0), new Vector3(40, 1, 40), Photo("concrete_pavement_albedo"), 0.5f, new Color(0.86f, 0.62f, 0.56f));
		Transform root = new GameObject("People").transform;
		for (int i = 0; i < 12; i++)
		{
			var p = PeopleKit.Person(root, i % 2 == 0, 500 + i * 7, false, i % 3 == 0 ? 0.6f : 0f);
			p.position = new Vector3(-6.6f + i * 1.2f, 0, (i % 2) * 0.8f); p.rotation = Quaternion.Euler(0, 180 + (i % 3 - 1) * 20, 0);
		}
		Shot(Cam(new Vector3(0, 1.5f, -6.5f), new Vector3(4, 0, 0), 55), "people_lineup");
		Shot(Cam(new Vector3(-3.2f, 1.6f, -2.2f), new Vector3(8, 0, 0), 35), "people_close");
		foreach (Transform t in root) Object.DestroyImmediate(t.gameObject);
		var taxi = new GameObject("Taxi").transform; taxi.position = new Vector3(0, 0, 3); taxi.rotation = Quaternion.Euler(0, 90, 0); VehicleLooks.Dress(taxi, VehicleLooks.Look.TaxiHatch, 7, true, 3);
		var bus = new GameObject("Esprit").transform; bus.position = new Vector3(0, 0, 9); bus.rotation = Quaternion.Euler(0, 90, 0); VehicleLooks.Dress(bus, VehicleLooks.Look.EspritDeMort, 8, true, 10);
		var moto = new GameObject("Wewa").transform; moto.position = new Vector3(-4, 0, 0.5f); moto.rotation = Quaternion.Euler(0, 70, 0); VehicleLooks.Dress(moto, VehicleLooks.Look.Wewa, 21, true);
		Shot(Cam(new Vector3(-1, 1.5f, -2.5f), new Vector3(6, 10, 0), 50), "passengers");
		EditorApplication.Exit(0);
	}

	// Gare Centrale on Place de la Gare: before = the plain OSM box, after = the landmark front (day and dusk)
	public static void Gare() { foreach (bool dusk in new[] { false, true }) { GareScene(false, dusk); GareScene(true, dusk); } EditorApplication.Exit(0); }
	static void GareScene(bool after, bool dusk)
	{
		EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
		SunLight(); if (after) Haze();
		VehicleLooks.LitShader = Shader.Find("Universal Render Pipeline/Lit");
		Plane("Square", new Vector3(0, 0, 20), new Vector3(140, 1, 80), Photo("asphalt_02_albedo"), 0.25f, Color.white);
		Plane("Forecourt", new Vector3(0, 0.05f, 6), new Vector3(70, 1, 12), Photo("concrete_pavement_albedo"), 0.5f, after ? new Color(0.86f, 0.7f, 0.62f) : new Color(0.85f, 0.8f, 0.72f));
		Transform root = new GameObject("Gare").transform;
		if (!after)
		{
			var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.transform.position = new Vector3(0, 6, -7); go.transform.localScale = new Vector3(60, 12, 14);
			var m = new Material(Shader.Find("Tosakana/Building")); m.color = new Color(0.86f, 0.8f, 0.67f); m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture>("Assets/Textures/Windows.asset");
			m.SetVector("_Tile", new Vector4(1f / 3.5f, 1f / 3.3f, 0, 0)); m.SetTexture("_WallTex", Photo("plastered_wall_02_albedo")); m.SetFloat("_WallScale", 1f / 3f);
			go.GetComponent<Renderer>().sharedMaterial = m; Debug.Log("LOOKDEV gare box " + go.GetComponent<Renderer>().bounds + " shader ok " + (m.shader != null && m.shader.isSupported));
		}
		else
		{
			var glass = StreetKit.M(new Color(0.25f, 0.35f, 0.42f), 0.95f, 0.3f, dusk);
			StreetKit.Place(root, "Gare Centrale", StreetKit.StationFront(), Vector3.zero, 0, StreetKit.M(new Color(0.93f, 0.92f, 0.89f), 0.2f), StreetKit.M(new Color(0.85f, 0.32f, 0.14f), 0.3f),
				glass, StreetKit.M(new Color(0.82f, 0.82f, 0.8f), 0.25f), StreetKit.M(new Color(0.2f, 0.2f, 0.22f), 0.4f, 0.6f));
			var sign = new GameObject("Sign").AddComponent<TextMesh>(); sign.text = "GARE CENTRALE"; sign.fontSize = 80; sign.characterSize = 0.08f; sign.anchor = TextAnchor.MiddleCenter;
			sign.color = new Color(0.95f, 0.95f, 0.92f); sign.transform.position = new Vector3(0, 13.3f, 0.72f); sign.transform.rotation = Quaternion.Euler(0, 180, 0);
			var mats = new Material[] { StreetKit.M(new Color(0.45f, 0.32f, 0.2f), 0.2f), StreetKit.M(new Color(0.85f, 0.25f, 0.25f), 0.2f), StreetKit.M(new Color(0.1f, 0.45f, 0.2f), 0.2f), StreetKit.M(new Color(0.95f, 0.8f, 0.1f), 0.2f), StreetKit.M(new Color(0.8f, 0.2f, 0.1f), 0.4f), StreetKit.M(new Color(0.2f, 0.4f, 0.8f), 0.5f) };
			for (int i = 0; i < 6; i++) StreetKit.Place(root, "Stall", StreetKit.Stall(i + 20), new Vector3(-26 + i * 3.2f, 0.05f, 9 + (i % 2) * 2.5f), (i * 23) % 40, mats);
			var pr = new System.Random(9);
			for (int i = 0; i < 40; i++) { var p = PeopleKit.Person(root, pr.NextDouble() < 0.5, pr.Next(), false, (float)pr.NextDouble() * (i % 2)); p.position = new Vector3(-28 + (float)pr.NextDouble() * 56, 0.05f, 3 + (float)pr.NextDouble() * 12); p.rotation = Quaternion.Euler(0, pr.Next(360), 0); }
			var mix = new[] { VehicleLooks.Look.TaxiHatch, VehicleLooks.Look.EspritDeMort, VehicleLooks.Look.TaxiHatch, VehicleLooks.Look.Midibus, VehicleLooks.Look.Wewa, VehicleLooks.Look.TaxiHatch, VehicleLooks.Look.EspritDeMort, VehicleLooks.Look.Wewa };
			for (int i = 0; i < mix.Length; i++) { var t = new GameObject("Car").transform; t.position = new Vector3(-24 + i * 6.5f, 0, 21 + (i % 2) * 4); t.rotation = Quaternion.Euler(0, 90 + (i % 2) * 180, 0); VehicleLooks.Dress(t, mix[i], 100 + i, true); }
		}
		if (dusk)
		{
			var sun = Object.FindObjectOfType<Light>(); sun.transform.rotation = Quaternion.Euler(6f, -60f, 0f); sun.color = new Color(1f, 0.6f, 0.35f); sun.intensity = 0.9f;
			RenderSettings.ambientSkyColor = new Color(0.45f, 0.38f, 0.42f); RenderSettings.fogColor = new Color(0.85f, 0.6f, 0.45f);
			Shader.SetGlobalFloat("_TosakanaNight", 0.6f);
		}
		else Shader.SetGlobalFloat("_TosakanaNight", 0f);
		Shot(Cam(new Vector3(8f, 1.7f, 34f), new Vector3(-6, 192, 0), 60), "gare_" + (dusk ? "dusk_" : "") + (after ? "after" : "before"));
	}

	static void Shot(Camera cam, string file)
	{
		var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32); rt.antiAliasing = 4;
		cam.targetTexture = rt; cam.Render();
		RenderTexture.active = rt;
		var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
		Directory.CreateDirectory(Out);
		File.WriteAllBytes(Path.Combine(Out, file + ".png"), tex.EncodeToPNG());
		RenderTexture.active = null; cam.targetTexture = null; rt.Release();
		Debug.Log("LOOKDEV wrote " + file + ".png");
	}

	static Texture2D Photo(string n) { return AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/PolyHaven/" + n + ".jpg"); }

	static void Plane(string name, Vector3 at, Vector3 size, Texture2D tex, float scale, Color tint)
	{
		var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name;
		go.transform.position = at; go.transform.localScale = new Vector3(size.x, 0.02f, size.z);
		var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
		m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", new Vector2(size.x * scale, size.z * scale)); m.SetColor("_BaseColor", tint);
		m.SetFloat("_Smoothness", 0.1f);
		go.GetComponent<Renderer>().sharedMaterial = m;
	}
}
