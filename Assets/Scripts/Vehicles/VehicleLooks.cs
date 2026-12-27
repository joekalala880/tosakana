using System.Collections.Generic;
using UnityEngine;

// Version 20 (staging): the look of each Kinshasa vehicle, built from VehicleMeshes. Visual only: VehicleFactory keeps the
// physics, wheels pivots and ad slots, and calls Dress(...) instead of stacking boxes. Liveries are our own (no real
// operator or maker marks). References: Docs/V20_VISUAL_RESEARCH.md section 3.
public static class VehicleLooks
{
	public enum Look { TaxiHatch, EspritDeMort, Midibus, CityBus, Suv, Pickup, Saloon, Wewa, CargoTricycle }

	public struct Dims { public float len, w, axleF, axleB, wheelR; }
	public static Dims DimsOf(Look k)
	{
		switch (k)
		{
			case Look.TaxiHatch:    return new Dims { len = 3.9f, w = 1.7f, axleF = 1.25f, axleB = -1.25f, wheelR = 0.31f };
			case Look.EspritDeMort: return new Dims { len = 5.4f, w = 2.0f, axleF = 1.75f, axleB = -1.45f, wheelR = 0.36f };
			case Look.Midibus:      return new Dims { len = 7.1f, w = 2.1f, axleF = 2.35f, axleB = -1.7f, wheelR = 0.40f };
			case Look.CityBus:      return new Dims { len = 12f, w = 2.5f, axleF = 4.3f, axleB = -3.0f, wheelR = 0.50f };
			case Look.Suv:          return new Dims { len = 4.8f, w = 1.9f, axleF = 1.45f, axleB = -1.4f, wheelR = 0.38f };
			case Look.Pickup:       return new Dims { len = 5.3f, w = 1.85f, axleF = 1.75f, axleB = -1.35f, wheelR = 0.38f };
			case Look.Saloon:       return new Dims { len = 4.75f, w = 1.75f, axleF = 1.4f, axleB = -1.4f, wheelR = 0.32f };
			case Look.Wewa:         return new Dims { len = 2.0f, w = 0.8f, axleF = 0.66f, axleB = -0.66f, wheelR = 0.32f };
			default:                return new Dims { len = 3.3f, w = 1.3f, axleF = 1.15f, axleB = -0.9f, wheelR = 0.28f };
		}
	}

	static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
	// V20: in the game's traffic the people inside are simple seated shapes, fused into the vehicle's one mesh
	// (a full PeopleKit person per seat would add dozens of skinned meshes per bus). The look lab keeps the full people.
	public static bool SimplePeople = false;
	static readonly Dictionary<string, Mesh> smallMeshes = new Dictionary<string, Mesh>();
	public static Shader LitShader;   // URP Lit (set by the caller; Shader.Find in builds needs it referenced)
	public static Material Mat(Color c, float smooth, float metal = 0f, bool emissive = false)
	{
		string key = c.ToString() + smooth + metal + emissive;
		Material m;
		if (cache.TryGetValue(key, out m) && m != null) return m;   // (a scene change can unload it: then make it again)
		m = new Material(LitShader ?? Shader.Find("Universal Render Pipeline/Lit"));
		m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
		if (emissive) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * 1.5f); }
		if (c.a < 0.99f)   // see-through (glass): URP Lit, transparent
		{
			m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_ZWrite", 0f); m.SetFloat("_SrcBlend", 5f); m.SetFloat("_DstBlend", 10f);
			m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000;
		}
		m.enableInstancing = true; m.hideFlags = HideFlags.DontUnloadUnusedAsset;
		cache[key] = m; return m;
	}

	static readonly Color Yellow = new Color(0.96f, 0.78f, 0.06f), VanBlue = new Color(0.16f, 0.52f, 0.80f), VanYellow = new Color(0.93f, 0.74f, 0.14f);
	static readonly Color White = new Color(0.93f, 0.94f, 0.95f), Black = new Color(0.05f, 0.05f, 0.06f), Glass = new Color(0.05f, 0.07f, 0.09f, 0.7f);
	static readonly Color TintedGlass = new Color(0.06f, 0.08f, 0.1f, 1f);
	static readonly Color Trim = new Color(0.07f, 0.07f, 0.075f), Chrome = new Color(0.75f, 0.76f, 0.78f), Rust = new Color(0.42f, 0.22f, 0.10f);
	static readonly Color[] SuvColors = { new Color(0.04f, 0.04f, 0.05f), new Color(0.04f, 0.04f, 0.05f), new Color(0.85f, 0.86f, 0.87f), new Color(0.45f, 0.46f, 0.48f) };
	static readonly Color[] SaloonColors = { new Color(0.55f, 0.08f, 0.08f), new Color(0.75f, 0.74f, 0.70f), new Color(0.12f, 0.18f, 0.30f), new Color(0.28f, 0.30f, 0.26f) };

	static GameObject Part(Transform parent, string name, Mesh mesh, params Material[] mats)
	{
		var g = new GameObject(name); g.transform.SetParent(parent, false);
		g.AddComponent<MeshFilter>().sharedMesh = mesh;
		g.AddComponent<MeshRenderer>().sharedMaterials = mats;
		return g;
	}
	static GameObject Small(Transform parent, string name, Color c, Vector3 at, Vector3 size, float smooth = 0.4f, bool emissive = false, float bevel = 0.02f)
	{
		string mk = size.x.ToString("0.000") + "," + size.y.ToString("0.000") + "," + size.z.ToString("0.000") + "," + bevel.ToString("0.000");
		Mesh m;
		if (!smallMeshes.TryGetValue(mk, out m) || m == null)
		{
			var v = new List<Vector3>(); var t = new List<int>();
			VehicleMeshes.RoundBox(v, t, Vector3.zero, size, bevel);
			m = new Mesh { name = name }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals();
			m.hideFlags = HideFlags.DontUnloadUnusedAsset; smallMeshes[mk] = m;   // (shared by every vehicle: same size, same mesh)
		}
		var g = Part(parent, name, m, Mat(c, smooth, 0, emissive)); g.transform.localPosition = at; return g;
	}

	static VehicleMeshes.Shape ShapeOf(Look k)
	{
		switch (k)
		{
			case Look.TaxiHatch: return VehicleMeshes.Shape.Hatchback;
			case Look.EspritDeMort: return VehicleMeshes.Shape.Van;
			case Look.Midibus: return VehicleMeshes.Shape.Midibus;
			case Look.CityBus: return VehicleMeshes.Shape.CityBus;
			case Look.Pickup: return VehicleMeshes.Shape.Pickup;
			case Look.Saloon: return VehicleMeshes.Shape.Saloon;
			default: return VehicleMeshes.Shape.Suv;
		}
	}

	static readonly Dictionary<string, Mesh> bodies = new Dictionary<string, Mesh>();
	static Mesh BodyMesh(Look k, Dims d, bool twoTone)
	{
		string key = k + "" + twoTone; Mesh m;
		if (bodies.TryGetValue(key, out m) && m != null) return m;
		float pillars = k == Look.CityBus ? 1.45f : k == Look.Midibus ? 1.05f : k == Look.EspritDeMort ? 0.95f : 0f;
		m = VehicleMeshes.Body(ShapeOf(k), d.len, d.w, d.axleF, d.axleB, d.wheelR, twoTone, pillars);
		m.hideFlags = HideFlags.DontUnloadUnusedAsset; bodies[key] = m; return m;
	}

	// The whole visual vehicle under parent (no physics). wheels: if true, adds static wheels too (for the look lab and parked cars).
	// V20: the wewa's bike alone (frame, fork, tank, engine, exhaust, lights), for the game's own wewa with its rider
	public static void WewaBike(Transform parent, int seed) { Wewa(parent, DimsOf(Look.Wewa), new System.Random(seed), false, true); }

	public static void Dress(Transform parent, Look k, int seed, bool wheels, int passengers = -1)
	{
		var rnd = new System.Random(seed);
		Dims d = DimsOf(k);
		if (k == Look.Wewa) { Wewa(parent, d, rnd, wheels); return; }
		if (k == Look.CargoTricycle) { Tricycle(parent, d, rnd, wheels); return; }

		Color lower, upper; bool two = false;
		switch (k)
		{
			case Look.TaxiHatch: lower = upper = Yellow; break;
			case Look.EspritDeMort:
				if (rnd.NextDouble() < 0.55) { lower = VanYellow; upper = VanBlue; two = true; } else lower = upper = VanYellow; break;
			case Look.Midibus: case Look.CityBus: lower = upper = White; break;
			case Look.Suv: lower = upper = SuvColors[rnd.Next(SuvColors.Length)]; break;
			case Look.Pickup: lower = upper = rnd.NextDouble() < 0.7 ? White : SuvColors[rnd.Next(SuvColors.Length)]; break;
			default: lower = upper = SaloonColors[rnd.Next(SaloonColors.Length)]; break;
		}
		bool old = k == Look.EspritDeMort || k == Look.Saloon || (k == Look.TaxiHatch && rnd.NextDouble() < 0.4);
		float paintGloss = old ? 0.32f : 0.62f;
		// (in the game the windows are tinted and solid, like the old buses: the fused traffic mesh would show a see-through
		// interior as loose boxes; the look lab keeps clear glass and the full interior)
		Part(parent, "Body", BodyMesh(k, d, two), Mat(lower, paintGloss, 0.1f), Mat(upper, paintGloss, 0.1f), Mat(SimplePeople ? TintedGlass : Glass, 0.92f), Mat(Trim, 0.25f));

		float f = d.len * 0.5f;
		Vector3 front = new Vector3(0, 0, f), back = new Vector3(0, 0, -f);
		// lights, grille, bumpers, mirrors, plates (fictional white plate with a small blue block)
		float lightY = k == Look.EspritDeMort || k == Look.Midibus ? 0.75f : k == Look.CityBus ? 0.6f : 0.62f;
		foreach (float x in new[] { -1f, 1f })
		{
			Small(parent, "Light", new Color(1f, 0.97f, 0.88f), front + new Vector3(x * d.w * 0.33f, lightY, 0.01f), new Vector3(d.w * 0.2f, 0.13f, 0.06f), 0.95f, false, 0.03f);
			Small(parent, "Tail", new Color(0.65f, 0.04f, 0.04f), back + new Vector3(x * d.w * 0.4f, lightY + 0.15f, -0.01f), new Vector3(0.14f, 0.22f, 0.05f), 0.9f);
			Small(parent, "Mirror", Trim, new Vector3(x * (d.w * 0.5f + 0.08f), k == Look.CityBus || k == Look.Midibus ? 1.9f : 0.98f, f - (k == Look.EspritDeMort ? 0.3f : 1.2f)), new Vector3(0.05f, 0.12f, 0.16f));
		}
		Small(parent, "Bumper", old ? Trim : Color.Lerp(lower, Trim, 0.35f), front + new Vector3(0, 0.33f, 0.04f), new Vector3(d.w * 0.98f, 0.2f, 0.12f), 0.3f, false, 0.05f);
		Small(parent, "Bumper", old ? Trim : Color.Lerp(lower, Trim, 0.35f), back + new Vector3(0, 0.33f, -0.04f), new Vector3(d.w * 0.98f, 0.2f, 0.12f), 0.3f, false, 0.05f);
		Small(parent, "Grille", Trim, front + new Vector3(0, lightY - 0.03f, 0.005f), new Vector3(d.w * 0.4f, 0.12f, 0.03f), 0.2f);
		foreach (float z in new[] { 1f, -1f })
		{
			Small(parent, "Plate", new Color(0.95f, 0.95f, 0.92f), new Vector3(0, 0.45f, z * (f + 0.1f)), new Vector3(0.5f, 0.11f, 0.01f), 0.3f, false, 0.005f);
			Small(parent, "Plate Flag", new Color(0.1f, 0.4f, 0.8f), new Vector3(-0.2f, 0.45f, z * (f + 0.105f)), new Vector3(0.07f, 0.09f, 0.01f), 0.3f, false, 0.005f);
		}

		switch (k)
		{
			case Look.TaxiHatch:
				// the white licence sticker on the front doors (references: regulated yellow taxis)
				foreach (float x in new[] { -1f, 1f })
					Small(parent, "Licence", new Color(0.97f, 0.97f, 0.95f), new Vector3(x * (d.w * 0.5f + 0.005f), 0.72f, 0.35f), new Vector3(0.01f, 0.16f, 0.28f), 0.3f, false, 0.004f);
				break;
			case Look.EspritDeMort:
				// worn: rust on the sills and arches, a slogan board at the back, luggage on a roof rack (most of them)
				for (int i = 0; i < 6; i++)
				{
					float x = (rnd.NextDouble() < 0.5 ? -1f : 1f) * (d.w * 0.5f + 0.004f);
					Small(parent, "Rust", Rust, new Vector3(x, 0.45f + (float)rnd.NextDouble() * 0.5f, -2.3f + (float)rnd.NextDouble() * 4.4f),
						new Vector3(0.01f, 0.08f + (float)rnd.NextDouble() * 0.18f, 0.15f + (float)rnd.NextDouble() * 0.45f), 0.05f, false, 0.004f);
				}
				Small(parent, "Slogan", new Color(0.95f, 0.95f, 0.9f), back + new Vector3(0, 1.75f, -0.01f), new Vector3(1.1f, 0.3f, 0.01f), 0.2f, false, 0.004f);
				if (rnd.NextDouble() < 0.7)
				{
					for (int i = 0; i < 2; i++) VehicleTube(parent, "Rack", new Vector3(-0.85f, 2.42f, 1.6f - i * 3.4f), new Vector3(0.85f, 2.42f, 1.6f - i * 3.4f), 0.025f);
					VehicleTube(parent, "Rack", new Vector3(-0.85f, 2.42f, 1.6f), new Vector3(-0.85f, 2.42f, -1.8f), 0.025f);
					VehicleTube(parent, "Rack", new Vector3(0.85f, 2.42f, 1.6f), new Vector3(0.85f, 2.42f, -1.8f), 0.025f);
					Color[] bags = { new Color(0.2f, 0.35f, 0.6f), new Color(0.6f, 0.2f, 0.15f), new Color(0.85f, 0.8f, 0.7f), new Color(0.3f, 0.45f, 0.2f) };
					for (int i = 0; i < 2 + rnd.Next(4); i++)
						Small(parent, "Luggage", bags[rnd.Next(bags.Length)], new Vector3(-0.5f + (float)rnd.NextDouble(), 2.6f, 1.2f - (float)rnd.NextDouble() * 2.8f),
							new Vector3(0.4f + (float)rnd.NextDouble() * 0.4f, 0.25f + (float)rnd.NextDouble() * 0.2f, 0.5f + (float)rnd.NextDouble() * 0.4f), 0.15f, false, 0.08f);
				}
				break;
			case Look.Midibus:
				// our own livery: a wave in green, yellow and blue rising to the back (not the operator's)
				foreach (float x in new[] { -1f, 1f })
					for (int i = 0; i < 3; i++)
					{
						Color c = i == 0 ? new Color(0.1f, 0.55f, 0.3f) : i == 1 ? new Color(0.98f, 0.8f, 0.1f) : new Color(0.1f, 0.35f, 0.75f);
						var g = Small(parent, "Livery", c, new Vector3(x * (d.w * 0.5f + 0.006f), 0.75f + i * 0.13f, -0.6f), new Vector3(0.01f, 0.09f, d.len - 2.2f), 0.5f, false, 0.004f);
						g.transform.localRotation = Quaternion.Euler(-4f, 0, 0);
					}
				Small(parent, "Door", SimplePeople ? TintedGlass : Glass, new Vector3(d.w * 0.5f + 0.004f, 1.35f, f - 1.25f), new Vector3(0.01f, 1.7f, 0.8f), 0.9f, false, 0.004f);
				break;
			case Look.CityBus:
				Small(parent, "Sign", Black, front + new Vector3(0, 2.75f, 0.02f), new Vector3(d.w - 0.5f, 0.3f, 0.04f), 0.5f);
				Small(parent, "Sign Text", new Color(1f, 0.6f, 0.1f), front + new Vector3(0, 2.75f, 0.045f), new Vector3(d.w - 1.0f, 0.1f, 0.01f), 0.5f, true);
				foreach (float x in new[] { -1f, 1f })
					Small(parent, "Stripe", new Color(0.1f, 0.4f, 0.8f), new Vector3(x * (d.w * 0.5f + 0.006f), 0.62f, 0), new Vector3(0.01f, 0.1f, d.len - 0.5f), 0.5f, false, 0.004f);
				break;
			case Look.Pickup:
				// the open bed: walls and a tailgate, sometimes a load
				foreach (float x in new[] { -1f, 1f }) Small(parent, "Bed", lower, new Vector3(x * (d.w * 0.5f - 0.04f), 1.25f, -f + 0.95f), new Vector3(0.06f, 0.35f, 1.85f), paintGloss);
				Small(parent, "Bed", lower, new Vector3(0, 1.25f, -f + 0.03f), new Vector3(d.w - 0.05f, 0.35f, 0.06f), paintGloss);
				if (rnd.NextDouble() < 0.5) Small(parent, "Load", new Color(0.8f, 0.75f, 0.62f), new Vector3(0, 1.35f, -f + 0.95f), new Vector3(1.3f, 0.45f, 1.4f), 0.1f, false, 0.06f);
				break;
		}
		if (!SimplePeople) Interior(parent, k, d, rnd, passengers);
		if (wheels)
			foreach (float x in new[] { -1f, 1f })
				foreach (float z in new[] { d.axleF, d.axleB })
				{
					var wg = Part(parent, "Wheel", WheelMesh(d.wheelR, k == Look.CityBus ? 0.3f : 0.2f), Mat(new Color(0.05f, 0.05f, 0.05f), 0.15f), Mat(k == Look.EspritDeMort ? new Color(0.55f, 0.55f, 0.55f) : Chrome, 0.6f, 0.6f));
					wg.transform.localPosition = new Vector3(x * (d.w * 0.5f - 0.14f), d.wheelR, z);
				}
	}

	// Low-detail cabin seen through the glass: dashboard, steering wheel, seats with headrests, and people.
	// passengers: -1 = a typical number for the kind (taxis 1-3, vans and midibuses mostly full, as in the photos), 0 = driver only
	static void Interior(Transform p, Look k, Dims d, System.Random rnd, int passengers)
	{
		float f = d.len * 0.5f; bool big = k == Look.Midibus || k == Look.CityBus || k == Look.EspritDeMort;
		float floorY = big ? 0.75f : 0.22f, seatY = floorY + 0.0f, dashZ = big ? f - 0.55f : f - 1.45f;
		Color seatC = big ? new Color(0.25f, 0.18f, 0.14f) : new Color(0.12f, 0.12f, 0.13f);
		Small(p, "Dashboard", new Color(0.08f, 0.08f, 0.09f), new Vector3(0, floorY + 0.5f, dashZ), new Vector3(d.w - 0.3f, 0.2f, 0.35f), 0.3f);
		var sw = new List<Vector3>(); var st = new List<int>();
		for (int i = 0; i < 10; i++)   // steering wheel ring (left-hand drive)
		{
			float a0 = i * Mathf.PI * 0.2f, a1 = (i + 1) * Mathf.PI * 0.2f;
			VehicleMeshes.Tube(sw, st, new Vector3(Mathf.Cos(a0) * 0.18f, Mathf.Sin(a0) * 0.18f, 0), new Vector3(Mathf.Cos(a1) * 0.18f, Mathf.Sin(a1) * 0.18f, 0), 0.018f, 5);
		}
		var wm = new Mesh { name = "steering wheel" }; wm.SetVertices(sw); wm.SetTriangles(st, 0); wm.RecalculateNormals();
		var wg = Part(p, "Steering Wheel", wm, Mat(new Color(0.05f, 0.05f, 0.05f), 0.4f));
		wg.transform.localPosition = new Vector3(-d.w * 0.22f, floorY + 0.62f, dashZ - 0.3f); wg.transform.localRotation = Quaternion.Euler(-25, 0, 0);
		// seat rows: cars 2 rows of 2; vans 4 rows of 3 (a bench); midibus 6 rows of 4; city bus 9 rows of 4
		int rows = k == Look.CityBus ? 9 : k == Look.Midibus ? 6 : k == Look.EspritDeMort ? 4 : (k == Look.Pickup ? 1 : 2);
		int across = k == Look.EspritDeMort ? 3 : big ? 4 : 2;
		float rowGap = big ? (d.len - 2.2f) / rows : 0.85f;
		var seats = new List<Vector3>();
		for (int row = 0; row < rows; row++)
			for (int c = 0; c < across; c++)
			{
				float x = (c - (across - 1) * 0.5f) * (d.w - 0.45f) / Mathf.Max(1, across - 1) * (across > 1 ? 1 : 0);
				float z = dashZ - 0.75f - row * rowGap;
				Small(p, "Seat", seatC, new Vector3(x, seatY + 0.22f, z), new Vector3(across > 2 ? 0.42f : 0.48f, 0.1f, 0.45f), 0.25f, false, 0.03f);
				Small(p, "Seat Back", seatC, new Vector3(x, seatY + 0.55f, z - 0.24f), new Vector3(across > 2 ? 0.42f : 0.48f, 0.6f, 0.08f), 0.25f, false, 0.03f);
				seats.Add(new Vector3(x, seatY + 0.27f, z + 0.05f));   // the seat point: a seated person's hips
			}
		if (k == Look.Wewa || k == Look.CargoTricycle) return;
		int want = passengers >= 0 ? passengers : k == Look.TaxiHatch || k == Look.Saloon ? 1 + rnd.Next(3) : k == Look.EspritDeMort ? 6 + rnd.Next(6) : k == Look.Midibus ? 8 + rnd.Next(14) : k == Look.CityBus ? 10 + rnd.Next(20) : rnd.Next(2);
		// the driver (front left), then passengers in random seats
		Seated(p, rnd, seats[0], rnd.NextDouble() < 0.1);
		var free = new List<int>(); for (int i = 1; i < seats.Count; i++) free.Add(i);
		for (int n = 0; n < want && free.Count > 0; n++)
		{
			int pick = rnd.Next(free.Count); int si = free[pick]; free.RemoveAt(pick);
			Seated(p, rnd, seats[si], rnd.NextDouble() < 0.5);
		}
	}

	static readonly Color[] SeatedSkin = { new Color(0.36f, 0.22f, 0.14f), new Color(0.27f, 0.16f, 0.1f), new Color(0.45f, 0.29f, 0.18f) };
	static readonly Color[] SeatedClothes = { new Color(0.85f, 0.45f, 0.1f), new Color(0.2f, 0.5f, 0.3f), new Color(0.55f, 0.15f, 0.45f), new Color(0.9f, 0.9f, 0.88f),
		new Color(0.15f, 0.25f, 0.55f), new Color(0.75f, 0.12f, 0.12f), new Color(0.95f, 0.75f, 0.15f), new Color(0.1f, 0.1f, 0.12f) };
	static void Seated(Transform p, System.Random rnd, Vector3 hip, bool woman)
	{
#if TOSAKANA_LOOKLAB
		if (!SimplePeople) { PeopleKit.Person(p, woman, rnd.Next(), true).localPosition = hip; return; }
#endif
		// torso, head, and a head wrap for some women: what you see of someone seated through a window
		Color shirt = SeatedClothes[rnd.Next(SeatedClothes.Length)], skin = SeatedSkin[rnd.Next(SeatedSkin.Length)];
		Small(p, "Seated Torso", shirt, hip + new Vector3(0, 0.33f, -0.05f), new Vector3(woman ? 0.36f : 0.4f, 0.5f, 0.24f), 0.2f, false, 0.06f);
		Small(p, "Seated Head", skin, hip + new Vector3(0, 0.7f, -0.04f), new Vector3(0.17f, 0.21f, 0.19f), 0.3f, false, 0.07f);
		if (woman && rnd.NextDouble() < 0.5) Small(p, "Head Wrap", SeatedClothes[rnd.Next(SeatedClothes.Length)], hip + new Vector3(0, 0.8f, -0.05f), new Vector3(0.2f, 0.1f, 0.21f), 0.2f, false, 0.04f);
	}

	static readonly Dictionary<float, Mesh> wheelMeshes = new Dictionary<float, Mesh>();
	public static Mesh WheelMesh(float r, float w)
	{
		float key = r * 1000f + w; Mesh m;
		if (!wheelMeshes.TryGetValue(key, out m) || m == null) { m = VehicleMeshes.Wheel(r, w); m.hideFlags = HideFlags.DontUnloadUnusedAsset; wheelMeshes[key] = m; }
		return m;
	}

	static void VehicleTube(Transform parent, string name, Vector3 a, Vector3 b, float r, Color? c = null)
	{
		var v = new List<Vector3>(); var t = new List<int>();
		VehicleMeshes.Tube(v, t, a, b, r);
		var m = new Mesh { name = name }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals();
		Part(parent, name, m, Mat(c ?? Trim, 0.4f, 0.5f));
	}

	// ---------- the wewa: a 125 cc commuter bike (round headlight, tank, long seat, rack), rider in a coloured vest ----------
	static readonly Color[] Tanks = { new Color(0.75f, 0.06f, 0.06f), new Color(0.75f, 0.06f, 0.06f), new Color(0.1f, 0.25f, 0.7f), new Color(0.06f, 0.06f, 0.07f) };
	static void Wewa(Transform p, Dims d, System.Random rnd, bool wheels, bool bikeOnly = false)
	{
		Color tank = Tanks[rnd.Next(Tanks.Length)];
		float r = d.wheelR;
		// frame: steering head to swing-arm pivot, down tube, swing arm, fork
		Vector3 head = new Vector3(0, 0.98f, 0.5f), pivot = new Vector3(0, 0.45f, -0.15f);
		VehicleTube(p, "Frame", head, pivot, 0.03f, new Color(0.1f, 0.1f, 0.1f));
		VehicleTube(p, "Frame", head, new Vector3(0, 0.42f, 0.3f), 0.025f, new Color(0.1f, 0.1f, 0.1f));
		foreach (float x in new[] { -0.09f, 0.09f })
		{
			VehicleTube(p, "Fork", new Vector3(x, 1.02f, 0.52f), new Vector3(x, r, d.axleF), 0.022f, Chrome);
			VehicleTube(p, "Swing Arm", new Vector3(x, 0.45f, -0.15f), new Vector3(x, r, d.axleB), 0.025f, new Color(0.1f, 0.1f, 0.1f));
			VehicleTube(p, "Shock", new Vector3(x, 0.8f, -0.45f), new Vector3(x, r + 0.05f, d.axleB + 0.08f), 0.02f, new Color(0.7f, 0.1f, 0.1f));
		}
		Small(p, "Tank", tank, new Vector3(0, 0.9f, 0.22f), new Vector3(0.3f, 0.2f, 0.42f), 0.7f, false, 0.08f);
		Small(p, "Engine", new Color(0.25f, 0.25f, 0.26f), new Vector3(0, 0.45f, 0.1f), new Vector3(0.26f, 0.26f, 0.36f), 0.4f, false, 0.05f);
		Small(p, "Exhaust", Chrome, new Vector3(0.16f, 0.38f, -0.35f), new Vector3(0.08f, 0.08f, 0.6f), 0.7f, false, 0.035f);
		Small(p, "Seat", new Color(0.05f, 0.05f, 0.05f), new Vector3(0, 0.88f, -0.32f), new Vector3(0.28f, 0.1f, 0.68f), 0.2f, false, 0.045f);
		Small(p, "Rack", new Color(0.12f, 0.12f, 0.12f), new Vector3(0, 0.86f, -0.78f), new Vector3(0.26f, 0.03f, 0.28f), 0.4f, false, 0.01f);
		Small(p, "Side Cover", tank, new Vector3(0, 0.72f, -0.15f), new Vector3(0.24f, 0.16f, 0.26f), 0.6f, false, 0.05f);
		Small(p, "Mudguard", tank, new Vector3(0, r * 2f + 0.05f, d.axleF), new Vector3(0.12f, 0.03f, 0.4f), 0.6f, false, 0.01f);
		Small(p, "Headlight", new Color(1f, 0.97f, 0.88f), new Vector3(0, 1.05f, 0.62f), new Vector3(0.17f, 0.17f, 0.08f), 0.95f, false, 0.07f);
		Small(p, "Tail", new Color(0.65f, 0.04f, 0.04f), new Vector3(0, 0.83f, -0.95f), new Vector3(0.12f, 0.06f, 0.04f), 0.9f);
		VehicleTube(p, "Handlebar", new Vector3(-0.36f, 1.12f, 0.45f), new Vector3(0.36f, 1.12f, 0.45f), 0.016f, Chrome);
		foreach (float x in new[] { -1f, 1f }) Small(p, "Mirror", Trim, new Vector3(x * 0.3f, 1.32f, 0.47f), new Vector3(0.08f, 0.06f, 0.02f), 0.7f);
		Small(p, "Plate", new Color(0.95f, 0.95f, 0.92f), new Vector3(0, 0.72f, -0.97f), new Vector3(0.2f, 0.12f, 0.01f), 0.3f, false, 0.004f);
		if (bikeOnly) return;
#if TOSAKANA_LOOKLAB
		// the rider, and often a passenger (women sit side-saddle in pagne; references: moto-taxi photos)
		var rider = PeopleKit.Person(p, false, rnd.Next(), true); rider.localPosition = new Vector3(0, 0.9f, -0.15f); rider.localRotation = Quaternion.Euler(12, 0, 0);
		if (rnd.NextDouble() < 0.6)
		{
			bool woman = rnd.NextDouble() < 0.6;
			var pas = PeopleKit.Person(p, woman, rnd.Next(), true);
			pas.localPosition = new Vector3(woman ? 0.12f : 0, 0.93f, -0.6f); pas.localRotation = Quaternion.Euler(0, woman ? 90 : 0, 0);
		}
#else
		Seated(p, rnd, new Vector3(0, 0.9f, -0.15f), false);
		if (rnd.NextDouble() < 0.6) Seated(p, rnd, new Vector3(0, 0.93f, -0.6f), rnd.NextDouble() < 0.6);
#endif
		if (wheels)
			foreach (float z in new[] { d.axleF, d.axleB })
			{
				var wg = Part(p, "Wheel", WheelMesh(r, 0.09f), Mat(new Color(0.05f, 0.05f, 0.05f), 0.15f), Mat(Chrome, 0.6f, 0.6f));
				wg.transform.localPosition = new Vector3(0, r, z);
			}
	}

	// ---------- the cargo motor-tricycle: front of a motorcycle, a red steel loading box on two rear wheels ----------
	static void Tricycle(Transform p, Dims d, System.Random rnd, bool wheels)
	{
		Color box = rnd.NextDouble() < 0.7 ? new Color(0.72f, 0.12f, 0.1f) : new Color(0.15f, 0.35f, 0.65f);
		float r = d.wheelR;
		VehicleTube(p, "Fork", new Vector3(0, 1.0f, 1.0f), new Vector3(0, r, d.axleF), 0.025f, Chrome);
		Small(p, "Cowl", box, new Vector3(0, 0.95f, 0.85f), new Vector3(0.32f, 0.3f, 0.22f), 0.6f, false, 0.06f);
		Small(p, "Headlight", new Color(1f, 0.97f, 0.88f), new Vector3(0, 1.02f, 0.97f), new Vector3(0.15f, 0.15f, 0.06f), 0.95f, false, 0.06f);
		VehicleTube(p, "Handlebar", new Vector3(-0.34f, 1.15f, 0.82f), new Vector3(0.34f, 1.15f, 0.82f), 0.016f, Chrome);
		Small(p, "Seat", new Color(0.05f, 0.05f, 0.05f), new Vector3(0, 0.85f, 0.3f), new Vector3(0.3f, 0.1f, 0.55f), 0.2f, false, 0.04f);
		Small(p, "Engine", new Color(0.25f, 0.25f, 0.26f), new Vector3(0, 0.45f, 0.3f), new Vector3(0.3f, 0.3f, 0.5f), 0.4f, false, 0.05f);
		Small(p, "Chassis", new Color(0.1f, 0.1f, 0.1f), new Vector3(0, 0.5f, -0.75f), new Vector3(0.18f, 0.12f, 1.5f), 0.3f);
		// the box: floor and four low walls
		float bz = -0.9f, bl = 1.6f, bw = d.w;
		Small(p, "Box", box, new Vector3(0, 0.72f, bz), new Vector3(bw, 0.06f, bl), 0.35f);
		foreach (float x in new[] { -1f, 1f }) Small(p, "Box", box, new Vector3(x * bw * 0.5f, 0.95f, bz), new Vector3(0.04f, 0.42f, bl), 0.35f);
		Small(p, "Box", box, new Vector3(0, 0.95f, bz - bl * 0.5f), new Vector3(bw, 0.42f, 0.04f), 0.35f);
		Small(p, "Box", box, new Vector3(0, 0.95f, bz + bl * 0.5f), new Vector3(bw, 0.42f, 0.04f), 0.35f);
		if (rnd.NextDouble() < 0.6)   // a load: sacks or crates
			for (int i = 0; i < 3 + rnd.Next(4); i++)
				Small(p, "Load", rnd.NextDouble() < 0.5 ? new Color(0.85f, 0.82f, 0.72f) : new Color(0.3f, 0.5f, 0.3f), new Vector3(-0.4f + (float)rnd.NextDouble() * 0.8f, 0.95f, bz - 0.6f + (float)rnd.NextDouble() * 1.2f), new Vector3(0.45f, 0.3f, 0.5f), 0.1f, false, 0.1f);
		if (wheels)
		{
			var wf = Part(p, "Wheel", WheelMesh(r, 0.1f), Mat(new Color(0.05f, 0.05f, 0.05f), 0.15f), Mat(Chrome, 0.6f, 0.6f)); wf.transform.localPosition = new Vector3(0, r, d.axleF);
			foreach (float x in new[] { -1f, 1f })
			{
				var wb = Part(p, "Wheel", WheelMesh(r, 0.14f), Mat(new Color(0.05f, 0.05f, 0.05f), 0.15f), Mat(new Color(0.55f, 0.55f, 0.55f), 0.5f, 0.5f));
				wb.transform.localPosition = new Vector3(x * (bw * 0.5f - 0.12f), r, d.axleB);
			}
		}
	}
}
