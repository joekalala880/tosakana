using System.Collections.Generic;
using UnityEngine;

// Version 19 (milestone M4, Docs/LIVING_CITY.md §1): Kinshasa's own vehicles, made in code from simple shapes, shaped
// and colored after the reference photos (taxis jaunes, esprit de mort, esprit-de-vie-type midibus, Transco-type bus).
// Original models: no badges, logos, or official names; a bus side carries an ad slot for the sponsor system.
// Every vehicle is fully drivable: the same CarController, Rigidbody and box collider as the player's car, with its own
// size, weight, speed and turning. Its body parts are fused into one mesh (CrowdBaker.BakeCar), so a long jam stays cheap.
public static class VehicleFactory
{
	public enum Kind { TaxiJaune, EspritDeMort, MidibusVie, CityBus, Wewa, Pickup, SUV, BoxTruck }   // (V20: the last three only exist as models)
	public static readonly Kind[] All = { Kind.TaxiJaune, Kind.EspritDeMort, Kind.MidibusVie, Kind.CityBus, Kind.Wewa };

	static readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();
	static Shader lit;
	static Material M(Color c, float smooth = 0.35f)
	{
		Material m;
		if (mats.TryGetValue(c, out m) && m != null) return m;
		if (lit == null) lit = Shader.Find("Universal Render Pipeline/Lit");
		m = new Material(lit) { name = "Vehicle " + ColorUtility.ToHtmlStringRGB(c) };
		m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth);
		mats[c] = m;
		return m;
	}

	// the colors from the photos
	static readonly Color TaxiYellow = new Color(0.95f, 0.80f, 0.10f), TaxiGrey = new Color(0.62f, 0.63f, 0.66f);
	static readonly Color VanYellow = new Color(0.93f, 0.76f, 0.12f), VanBlue = new Color(0.12f, 0.55f, 0.85f), VanGreen = new Color(0.25f, 0.62f, 0.35f);
	static readonly Color BusWhite = new Color(0.93f, 0.94f, 0.95f), FlagBlue = new Color(0.0f, 0.45f, 0.85f), FlagYellow = new Color(0.98f, 0.82f, 0.05f), FlagRed = new Color(0.85f, 0.12f, 0.12f);
	static readonly Color Glass = new Color(0.08f, 0.11f, 0.14f), Tyre = new Color(0.06f, 0.06f, 0.06f), Rust = new Color(0.45f, 0.25f, 0.12f), Plate = new Color(0.95f, 0.95f, 0.92f);

	static GameObject Box(Transform parent, string name, Color c, Vector3 center, Vector3 size, float yawDeg = 0f, float pitchDeg = 0f, float smooth = 0.35f)
	{
		GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
		Object.DestroyImmediate(g.GetComponent<Collider>());
		g.name = name;
		g.transform.SetParent(parent, false);
		g.transform.localPosition = center;
		g.transform.localRotation = Quaternion.Euler(pitchDeg, yawDeg, 0);
		g.transform.localScale = size;
		g.GetComponent<MeshRenderer>().sharedMaterial = M(c, smooth);
		return g;
	}

	// How many ad faces a vehicle carries: every second taxi a roof sign (2 sides), every city bus both sides, every fifth wewa a delivery box
	public static int AdFaces(Kind k, int seed) { return k == Kind.CityBus ? 2 : k == Kind.TaxiJaune ? ((seed & 1) == 0 ? 2 : 0) : k == Kind.Wewa ? (seed % 5 == 0 ? 2 : 0) : 0; }

	public struct Spec { public float w, h, len, wheelR, axleFront, axleBack, mass, maxSpeed, accel, turn; }
	public static Spec SpecOf(Kind k)
	{
		Spec ms; if (ModelSpec(k, out ms)) return ms;
		switch (k)
		{
			case Kind.TaxiJaune:   return new Spec { w = 1.7f, h = 1.5f, len = 3.9f, wheelR = 0.31f, axleFront = 1.25f, axleBack = -1.25f, mass = 1050f, maxSpeed = 36f, accel = 3.0f, turn = 100f };
			case Kind.EspritDeMort: return new Spec { w = 2.0f, h = 2.45f, len = 5.4f, wheelR = 0.36f, axleFront = 1.75f, axleBack = -1.45f, mass = 2600f, maxSpeed = 27f, accel = 1.8f, turn = 70f };
			case Kind.MidibusVie:   return new Spec { w = 2.1f, h = 2.75f, len = 7.1f, wheelR = 0.40f, axleFront = 2.35f, axleBack = -1.7f, mass = 4500f, maxSpeed = 26f, accel = 1.5f, turn = 58f };
			case Kind.Pickup:       return new Spec { w = 1.8f, h = 1.7f, len = 4.3f, wheelR = 0.31f, axleFront = 1.4f, axleBack = -1.16f, mass = 1600f, maxSpeed = 33f, accel = 2.6f, turn = 85f };
			case Kind.SUV:          return new Spec { w = 1.9f, h = 1.8f, len = 4.2f, wheelR = 0.35f, axleFront = 1.44f, axleBack = -1.2f, mass = 1900f, maxSpeed = 35f, accel = 2.8f, turn = 85f };
			case Kind.BoxTruck:     return new Spec { w = 2.1f, h = 3.0f, len = 7.3f, wheelR = 0.45f, axleFront = 2.34f, axleBack = -1.62f, mass = 6500f, maxSpeed = 25f, accel = 1.4f, turn = 50f };
			case Kind.Wewa:         return new Spec { w = 0.8f, h = 1.25f, len = 2.0f, wheelR = 0.32f, axleFront = 0.66f, axleBack = -0.66f, mass = 230f, maxSpeed = 25f, accel = 3.2f, turn = 115f };
			default:                return new Spec { w = 2.5f, h = 3.1f, len = 12.0f, wheelR = 0.50f, axleFront = 4.3f, axleBack = -3.0f, mass = 11000f, maxSpeed = 22f, accel = 1.2f, turn = 42f };
		}
	}

	public static DriveSpec DriveOf(Kind k)
	{
		Spec s = SpecOf(k);
		DriveSpec d;
		switch (k)
		{
			//                                       W/kg         m/s2         m/s2         g             m                  s
			case Kind.TaxiJaune:    d = new DriveSpec { power = 50f, pull = 3.0f, brake = 7.0f, grip = 0.70f, turnRadius = 4.9f, steerTime = 0.45f, springHz = 1.5f, damping = 0.35f, pitchSoft = 0.40f, rollSoft = 0.55f }; break;
			case Kind.EspritDeMort: d = new DriveSpec { power = 20f, pull = 1.8f, brake = 5.5f, grip = 0.52f, turnRadius = 5.9f, steerTime = 0.75f, springHz = 1.25f, damping = 0.22f, pitchSoft = 0.50f, rollSoft = 0.90f }; break;   // (worn dampers: it keeps swinging)
			case Kind.MidibusVie:   d = new DriveSpec { power = 18f, pull = 1.5f, brake = 5.5f, grip = 0.45f, turnRadius = 7.6f, steerTime = 0.9f, springHz = 1.15f, damping = 0.28f, pitchSoft = 0.42f, rollSoft = 0.95f }; break;
			case Kind.Pickup:       d = new DriveSpec { power = 35f, pull = 2.6f, brake = 6.5f, grip = 0.65f, turnRadius = 6.0f, steerTime = 0.55f, springHz = 1.4f, damping = 0.32f, pitchSoft = 0.45f, rollSoft = 0.70f }; break;
			case Kind.SUV:          d = new DriveSpec { power = 40f, pull = 2.8f, brake = 7.0f, grip = 0.68f, turnRadius = 5.8f, steerTime = 0.5f, springHz = 1.35f, damping = 0.35f, pitchSoft = 0.40f, rollSoft = 0.65f }; break;
			case Kind.BoxTruck:     d = new DriveSpec { power = 16f, pull = 1.4f, brake = 5.2f, grip = 0.45f, turnRadius = 8.5f, steerTime = 1.0f, springHz = 1.1f, damping = 0.30f, pitchSoft = 0.35f, rollSoft = 0.85f }; break;
			case Kind.Wewa:         d = new DriveSpec { power = 35f, pull = 3.2f, brake = 6.5f, grip = 0.72f, turnRadius = 2.2f, steerTime = 0.3f, springHz = 1.9f, damping = 0.4f, pitchSoft = 0.45f, rollSoft = 0f, moto = true }; break;
			default:                d = new DriveSpec { power = 15f, pull = 1.2f, brake = 5.0f, grip = 0.40f, turnRadius = 10.8f, steerTime = 1.1f, springHz = 1.0f, damping = 0.3f, pitchSoft = 0.30f, rollSoft = 0.90f }; break;
		}
		d.axleFront = s.axleFront; d.axleBack = s.axleBack; d.track = s.w - 0.24f; d.wheelR = s.wheelR;
		return d;
	}

	// The body on its springs: everything except the wheels moves onto one part that dips and leans (VehicleBody)
	static void PutOnSprings(CarController cc, Kind k, Transform sway)
	{
		VehicleBody b = cc.gameObject.AddComponent<VehicleBody>();
		if (sway == null)
		{
			sway = new GameObject("On Springs").transform;
			sway.SetParent(cc.transform, false);
			for (int i = cc.transform.childCount - 1; i >= 0; i--)
			{
				Transform c = cc.transform.GetChild(i);
				if (c != sway && c.name != "Wheel") c.SetParent(sway, false);
			}
		}
		b.spec = DriveOf(k); b.sway = sway;
		cc.body = b; cc.wheelRadius = SpecOf(k).wheelR;
		cc.moto = cc.GetComponent<MotoLean>();
	}

	// A new drivable vehicle of this kind, standing at pos (its wheels on the ground), facing yaw.
	public static CarController Build(Kind k, Vector3 pos, float yaw, int seed = 0)
	{
		if (k == Kind.Wewa) return BuildWewa(pos, yaw, seed);
		Spec s = SpecOf(k);
		System.Random rnd = new System.Random(seed);
		GameObject root = new GameObject(k.ToString());
		root.layer = 2;   // like the other cars (cameras and the exit check ignore cars where needed)
		Transform t = root.transform;
		if (Model(k) != null) return BuildModel(k, root, pos, yaw, seed);
		float bottom = s.wheelR * 0.9f;   // floor height
		// V20: our own shaped bodies for the minibus, midibus and city bus (VehicleLooks: wheel arches, windows and pillars,
		// two-tone paint, rust, roof racks with luggage, a livery, people seated inside). The size, wheels, physics and
		// ad panels stay the same, so the driving does not change. -oldVehicles: the box bodies, to compare.
		bool kit = UseKit && (k == Kind.EspritDeMort || k == Kind.MidibusVie || k == Kind.CityBus);
		if (kit)
		{
			VehicleLooks.SimplePeople = true;
			VehicleLooks.Look look = k == Kind.EspritDeMort ? VehicleLooks.Look.EspritDeMort : k == Kind.MidibusVie ? VehicleLooks.Look.Midibus : VehicleLooks.Look.CityBus;
			VehicleLooks.Dress(t, look, seed, false);
			if (k == Kind.CityBus)
				foreach (float x in new[] { -1f, 1f })
				{
					GameObject ad = Box(t, "Ad Slot", BusWhite, new Vector3(x * (s.w * 0.5f + 0.015f), bottom + 0.85f, -0.6f), new Vector3(0.01f, 0.6f, 5.4f));
					ad.name = x < 0 ? "Ad Slot Left" : "Ad Slot Right";
				}
		}
		else switch (k)
		{
			case Kind.TaxiJaune:
				// small hatchback: yellow body over a silver-grey lower body and bumpers (photo: taxis jaunes)
				Box(t, "Body", TaxiGrey, new Vector3(0, bottom + 0.22f, 0), new Vector3(s.w, 0.44f, s.len));
				Box(t, "Body", TaxiYellow, new Vector3(0, bottom + 0.62f, -0.05f), new Vector3(s.w, 0.40f, s.len - 0.3f));
				Box(t, "Cabin", TaxiYellow, new Vector3(0, bottom + 1.12f, -0.35f), new Vector3(s.w - 0.12f, 0.08f, 1.9f));
				Box(t, "Glass", Glass, new Vector3(0, bottom + 0.97f, -0.3f), new Vector3(s.w - 0.1f, 0.38f, 2.0f), 0, 0, 0.9f);
				Box(t, "Glass", Glass, new Vector3(0, bottom + 0.97f, 0.82f), new Vector3(s.w - 0.16f, 0.05f, 0.62f), 0, -38f, 0.9f);   // sloped windscreen
				Box(t, "Bumper", TaxiGrey, new Vector3(0, bottom + 0.15f, s.len * 0.5f), new Vector3(s.w + 0.04f, 0.26f, 0.14f));
				Box(t, "Bumper", TaxiGrey, new Vector3(0, bottom + 0.15f, -s.len * 0.5f), new Vector3(s.w + 0.04f, 0.26f, 0.14f));
				{
					// a passenger on the back seat, shown during a fare (GombeGame); kept apart from the fused body
					GameObject pas = new GameObject("Passenger"); pas.transform.SetParent(t, false);
					Color ps = Skin[(seed / 3) % Skin.Length];
					Box(pas.transform, "Torso", new[] { new Color(0.75f, 0.2f, 0.15f), new Color(0.15f, 0.35f, 0.7f), new Color(0.9f, 0.7f, 0.1f) }[seed % 3], new Vector3(0.35f, bottom + 0.78f, -0.75f), new Vector3(0.42f, 0.5f, 0.28f));
					Box(pas.transform, "Head", ps, new Vector3(0.35f, bottom + 1.12f, -0.75f), new Vector3(0.19f, 0.22f, 0.2f));
					pas.SetActive(false);
				}
				if ((seed & 1) == 0)
				{
					// every other taxi carries a sponsor roof sign (AdSystem dresses both sides)
					Box(t, "Roof Rack", new Color(0.1f, 0.1f, 0.1f), new Vector3(0, bottom + 1.18f, -0.35f), new Vector3(0.5f, 0.04f, 0.8f));
					Box(t, "Ad Slot Roof", Color.white, new Vector3(0, bottom + 1.36f, -0.35f), new Vector3(0.06f, 0.3f, 0.87f));
				}
				break;
			case Kind.EspritDeMort:
			{
				// old boxy van (207 type): yellow lower body, blue (or green) roof and window band, dents (photo: esprit de mort)
				Color top = rnd.NextDouble() < 0.3 ? VanGreen : VanBlue;
				Box(t, "Body", VanYellow, new Vector3(0, bottom + 0.55f, 0), new Vector3(s.w, 1.1f, s.len));
				Box(t, "Body", top, new Vector3(0, bottom + 1.42f, -0.25f), new Vector3(s.w, 0.64f, s.len - 0.5f));
				Box(t, "Cabin", top, new Vector3(0, bottom + 1.82f, -0.25f), new Vector3(s.w - 0.05f, 0.16f, s.len - 0.55f));
				for (int i = 0; i < 4; i++)   // side windows (dark) on both sides
					foreach (float x in new[] { -1f, 1f })
						Box(t, "Glass", Glass, new Vector3(x * (s.w * 0.5f + 0.005f), bottom + 1.42f, -1.9f + i * 1.0f), new Vector3(0.02f, 0.46f, 0.78f), 0, 0, 0.9f);
				Box(t, "Glass", Glass, new Vector3(0, bottom + 1.42f, s.len * 0.5f - 0.33f), new Vector3(s.w - 0.2f, 0.55f, 0.05f), 0, -10f, 0.9f);   // windscreen
				Box(t, "Bumper", new Color(0.15f, 0.15f, 0.15f), new Vector3(0, bottom + 0.12f, s.len * 0.5f + 0.05f), new Vector3(s.w, 0.22f, 0.12f));
				Box(t, "Grille", new Color(0.12f, 0.12f, 0.12f), new Vector3(0, bottom + 0.5f, s.len * 0.5f + 0.01f), new Vector3(1.0f, 0.4f, 0.04f));
				// wear: rust patches and a dent line (each van different)
				for (int i = 0; i < 4; i++)
				{
					float x = (rnd.NextDouble() < 0.5 ? -1f : 1f) * (s.w * 0.5f + 0.006f);
					Box(t, "Rust", Rust, new Vector3(x, bottom + 0.2f + (float)rnd.NextDouble() * 0.6f, -2.4f + (float)rnd.NextDouble() * 4.6f), new Vector3(0.02f, 0.12f + (float)rnd.NextDouble() * 0.2f, 0.2f + (float)rnd.NextDouble() * 0.5f), 0, 0, 0.05f);
				}
				Box(t, "Antenna", new Color(0.2f, 0.2f, 0.2f), new Vector3(0.6f, bottom + 2.35f, 1.6f), new Vector3(0.03f, 0.9f, 0.03f), 0, 20f);
				break;
			}
			case Kind.MidibusVie:
				// white midibus (County type) with a flag-color swoosh along both sides (photo: esprit de vie)
				Box(t, "Body", BusWhite, new Vector3(0, bottom + 0.95f, 0), new Vector3(s.w, 1.9f, s.len));
				Box(t, "Cabin", BusWhite, new Vector3(0, bottom + 2.0f, -0.1f), new Vector3(s.w - 0.06f, 0.2f, s.len - 0.4f));
				foreach (float x in new[] { -1f, 1f })
				{
					Box(t, "Glass", Glass, new Vector3(x * (s.w * 0.5f + 0.005f), bottom + 1.45f, -0.3f), new Vector3(0.02f, 0.62f, s.len - 1.8f), 0, 0, 0.9f);
					// the swoosh: three thin stripes rising toward the front
					Box(t, "Stripe", FlagBlue, new Vector3(x * (s.w * 0.5f + 0.012f), bottom + 0.62f, -0.4f), new Vector3(0.02f, 0.16f, s.len - 1.2f), 0, 3f);
					Box(t, "Stripe", FlagYellow, new Vector3(x * (s.w * 0.5f + 0.012f), bottom + 0.80f, -0.4f), new Vector3(0.02f, 0.08f, s.len - 1.2f), 0, 3f);
					Box(t, "Stripe", FlagRed, new Vector3(x * (s.w * 0.5f + 0.012f), bottom + 0.90f, -0.4f), new Vector3(0.02f, 0.08f, s.len - 1.2f), 0, 3f);
				}
				Box(t, "Glass", Glass, new Vector3(0, bottom + 1.45f, s.len * 0.5f - 0.05f), new Vector3(s.w - 0.15f, 0.95f, 0.05f), 0, -8f, 0.9f);
				Box(t, "Bumper", new Color(0.2f, 0.2f, 0.22f), new Vector3(0, bottom + 0.15f, s.len * 0.5f + 0.04f), new Vector3(s.w, 0.28f, 0.12f));
				break;
			default:
				// 12 m city bus: white, LED destination sign, a thin flag stripe, and a full-side ad slot (photos: Transco type)
				Box(t, "Body", BusWhite, new Vector3(0, bottom + 1.1f, 0), new Vector3(s.w, 2.2f, s.len));
				Box(t, "Cabin", BusWhite, new Vector3(0, bottom + 2.32f, 0), new Vector3(s.w - 0.06f, 0.24f, s.len - 0.3f));
				foreach (float x in new[] { -1f, 1f })
				{
					Box(t, "Glass", Glass, new Vector3(x * (s.w * 0.5f + 0.005f), bottom + 1.7f, 0.3f), new Vector3(0.02f, 0.85f, s.len - 1.6f), 0, 0, 0.9f);
					Box(t, "Stripe", FlagBlue, new Vector3(x * (s.w * 0.5f + 0.012f), bottom + 0.30f, 0), new Vector3(0.02f, 0.06f, s.len - 0.4f));
					Box(t, "Stripe", FlagYellow, new Vector3(x * (s.w * 0.5f + 0.012f), bottom + 0.37f, 0), new Vector3(0.02f, 0.05f, s.len - 0.4f));
					Box(t, "Stripe", FlagRed, new Vector3(x * (s.w * 0.5f + 0.012f), bottom + 0.43f, 0), new Vector3(0.02f, 0.05f, s.len - 0.4f));
					// sponsor slot: the lower side panel between the axles (AdSystem can dress it; white until then)
					GameObject ad = Box(t, "Ad Slot", BusWhite, new Vector3(x * (s.w * 0.5f + 0.015f), bottom + 0.85f, -0.6f), new Vector3(0.01f, 0.6f, 5.4f));
					ad.name = x < 0 ? "Ad Slot Left" : "Ad Slot Right";
				}
				Box(t, "Glass", Glass, new Vector3(0, bottom + 1.55f, s.len * 0.5f + 0.01f), new Vector3(s.w - 0.1f, 1.45f, 0.05f), 0, 0, 0.9f);
				Box(t, "Sign", new Color(0.05f, 0.05f, 0.05f), new Vector3(0, bottom + 2.45f, s.len * 0.5f + 0.01f), new Vector3(s.w - 0.5f, 0.32f, 0.05f));
				Box(t, "Sign Text", new Color(1f, 0.55f, 0.05f), new Vector3(0, bottom + 2.45f, s.len * 0.5f + 0.04f), new Vector3(s.w - 0.9f, 0.12f, 0.01f));
				Box(t, "Bumper", new Color(0.15f, 0.15f, 0.15f), new Vector3(0, bottom + 0.2f, s.len * 0.5f + 0.05f), new Vector3(s.w, 0.34f, 0.12f));
				break;
		}
		// lights and Congolese plates (front and back; white with a small blue flag block on the left); the kit bodies have their own
		if (!kit)
		foreach (float x in new[] { -1f, 1f })
		{
			Box(t, "Light", new Color(1f, 0.95f, 0.8f), new Vector3(x * (s.w * 0.5f - 0.28f), bottom + 0.45f, s.len * 0.5f + 0.06f), new Vector3(0.3f, 0.16f, 0.03f), 0, 0, 0.9f);
			Box(t, "Tail", new Color(0.7f, 0.05f, 0.05f), new Vector3(x * (s.w * 0.5f - 0.22f), bottom + 0.5f, -s.len * 0.5f - 0.04f), new Vector3(0.22f, 0.2f, 0.03f), 0, 0, 0.8f);
		}
		if (!kit)
		foreach (float z in new[] { 1f, -1f })
		{
			Box(t, "Plate", Plate, new Vector3(0, bottom + 0.28f, z * (s.len * 0.5f + 0.1f)), new Vector3(0.52f, 0.12f, 0.01f));
			Box(t, "Plate Flag", FlagBlue, new Vector3(-0.21f, bottom + 0.28f, z * (s.len * 0.5f + 0.105f)), new Vector3(0.08f, 0.1f, 0.01f));
		}
		// wheels (spin and steer like the player's car)
		List<Transform> spins = new List<Transform>(), fronts = new List<Transform>();
		foreach (float x in new[] { -1f, 1f })
			foreach (float z in new[] { s.axleFront, s.axleBack })
			{
				Transform pivot = new GameObject("Wheel").transform;
				pivot.SetParent(t, false);
				pivot.localPosition = new Vector3(x * (s.w * 0.5f - 0.12f), s.wheelR, z);
				Transform spin = new GameObject("Spin").transform;
				spin.SetParent(pivot, false);
				GameObject w = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
				Object.DestroyImmediate(w.GetComponent<Collider>());
				w.name = "Tyre"; w.transform.SetParent(spin, false);
				w.transform.localRotation = Quaternion.Euler(0, 0, 90);
				w.transform.localScale = new Vector3(s.wheelR * 2f, 0.12f, s.wheelR * 2f);
				w.GetComponent<MeshRenderer>().sharedMaterial = M(Tyre, 0.1f);
				if (kit) KitWheel(w, s.wheelR, k == Kind.CityBus ? 0.3f : 0.2f, k == Kind.EspritDeMort);
				spins.Add(spin);
				if (z > 0) fronts.Add(pivot);
			}
		// physics: the same model as every car in the game
		BoxCollider box = root.AddComponent<BoxCollider>();
		box.center = new Vector3(0, s.h * 0.5f + 0.05f, 0);
		box.size = new Vector3(s.w, s.h - 0.1f, s.len);
		Rigidbody rb = root.AddComponent<Rigidbody>();
		rb.mass = s.mass; rb.drag = 0f; rb.angularDrag = 0f;
		rb.interpolation = RigidbodyInterpolation.Interpolate;
		rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
		rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
		CarController cc = root.AddComponent<CarController>();
		cc.wheelSpins = spins.ToArray(); cc.frontWheels = fronts.ToArray();
		cc.maxSpeed = s.maxSpeed; cc.acceleration = s.accel; cc.turnRate = s.turn;
		cc.AddWheelColliders();   // (its wheels were set after Awake)
		root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
		CrowdBaker.BakeCar(root);   // one draw call for the body (wheels stay separate to spin)
		AdSystem.RegisterVehicle(root, seed + (int)k * 1000);   // bus panels and taxi roof signs (Version 19)
		PutOnSprings(cc, k, null);
		return cc;
	}

	public static bool UseKit = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-oldVehicles") < 0;

	// V20: the kit's tyre with a rim and hub in place of the plain cylinder (same size, same spin)
	static void KitWheel(GameObject w, float r, float width, bool steelRim)
	{
		w.transform.localRotation = Quaternion.identity; w.transform.localScale = Vector3.one;
		w.GetComponent<MeshFilter>().sharedMesh = VehicleLooks.WheelMesh(r, width);
		w.GetComponent<MeshRenderer>().sharedMaterials = new[] { M(Tyre, 0.1f), M(steelRim ? new Color(0.55f, 0.55f, 0.55f) : new Color(0.75f, 0.76f, 0.78f), 0.6f) };
	}

	// ---------- the wewa (moto-taxi) ----------
	static readonly Color[] TankColors = { new Color(0.78f, 0.08f, 0.08f), new Color(0.78f, 0.08f, 0.08f), new Color(0.1f, 0.3f, 0.75f), new Color(0.08f, 0.08f, 0.09f), new Color(0.95f, 0.78f, 0.1f) };
	static readonly Color[] Skin = { new Color(0.36f, 0.22f, 0.14f), new Color(0.27f, 0.16f, 0.1f), new Color(0.45f, 0.29f, 0.18f) };

	static CarController BuildWewa(Vector3 pos, float yaw, int seed)
	{
		Spec s = SpecOf(Kind.Wewa);
		System.Random rnd = new System.Random(seed);
		GameObject root = new GameObject("Wewa");
		root.layer = 2;
		Transform lean = new GameObject("Lean").transform;   // everything visible leans (MotoLean)
		lean.SetParent(root.transform, false);
		Color tank = TankColors[rnd.Next(TankColors.Length)], chrome = new Color(0.7f, 0.7f, 0.72f), black = new Color(0.07f, 0.07f, 0.07f);
		float r = s.wheelR;
		// frame, engine, tank, long seat, rack, fork, handlebar, headlight, mudguards, plate (photos: wewa)
		if (UseKit) VehicleLooks.WewaBike(lean, seed);   // V20: tubes for the frame, fork and swing arm, a shaped tank, exhaust, shocks
		else {
		Box(lean, "Frame", black, new Vector3(0, r + 0.25f, -0.05f), new Vector3(0.12f, 0.12f, 1.2f), 0, -8f);
		Box(lean, "Engine", new Color(0.3f, 0.3f, 0.32f), new Vector3(0, r + 0.08f, 0.05f), new Vector3(0.3f, 0.3f, 0.42f), 0, 0, 0.6f);
		Box(lean, "Tank", tank, new Vector3(0, r + 0.47f, 0.25f), new Vector3(0.34f, 0.22f, 0.5f), 0, 6f, 0.7f);
		Box(lean, "Seat", black, new Vector3(0, r + 0.48f, -0.32f), new Vector3(0.3f, 0.1f, 0.85f), 0, 0, 0.2f);
		Box(lean, "Side Cover", tank, new Vector3(0, r + 0.32f, -0.3f), new Vector3(0.28f, 0.16f, 0.5f), 0, 0, 0.7f);
		Box(lean, "Rack", chrome, new Vector3(0, r + 0.5f, -0.86f), new Vector3(0.3f, 0.03f, 0.32f), 0, 0, 0.8f);
		Box(lean, "Fork", chrome, new Vector3(0, r + 0.35f, 0.6f), new Vector3(0.06f, 0.75f, 0.06f), 0, -25f, 0.8f);
		Box(lean, "Handlebar", chrome, new Vector3(0, r + 0.72f, 0.48f), new Vector3(0.72f, 0.03f, 0.03f), 0, 0, 0.8f);
		Box(lean, "Headlight", new Color(1f, 0.95f, 0.8f), new Vector3(0, r + 0.6f, 0.62f), new Vector3(0.16f, 0.14f, 0.08f), 0, 0, 0.9f);
		Box(lean, "Mudguard", tank, new Vector3(0, r * 2f + 0.03f, s.axleFront), new Vector3(0.14f, 0.03f, 0.45f), 0, 0, 0.6f);
		Box(lean, "Mudguard", black, new Vector3(0, r * 2f + 0.06f, s.axleBack - 0.1f), new Vector3(0.16f, 0.03f, 0.5f));
		Box(lean, "Plate", Plate, new Vector3(0, r + 0.42f, -1.02f), new Vector3(0.22f, 0.12f, 0.01f));
		Box(lean, "Plate Flag", FlagBlue, new Vector3(-0.08f, r + 0.42f, -1.025f), new Vector3(0.05f, 0.1f, 0.01f));
		Box(lean, "Tail", new Color(0.7f, 0.05f, 0.05f), new Vector3(0, r + 0.55f, -1.0f), new Vector3(0.12f, 0.06f, 0.03f), 0, 0, 0.8f);
		}
		// the two wheels, on the center line
		List<Transform> spins = new List<Transform>(), fronts = new List<Transform>();
		foreach (float z in new[] { s.axleFront, s.axleBack })
		{
			Transform pivot = new GameObject("Wheel").transform;
			pivot.SetParent(lean, false);
			pivot.localPosition = new Vector3(0, r, z);
			Transform spin = new GameObject("Spin").transform;
			spin.SetParent(pivot, false);
			GameObject w = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
			Object.DestroyImmediate(w.GetComponent<Collider>());
			w.name = "Tyre"; w.transform.SetParent(spin, false);
			w.transform.localRotation = Quaternion.Euler(0, 0, 90);
			w.transform.localScale = new Vector3(r * 2f, 0.06f, r * 2f);
			w.GetComponent<MeshRenderer>().sharedMaterial = M(Tyre, 0.1f);
			if (UseKit) KitWheel(w, r, 0.09f, false);
			spins.Add(spin);
			if (z > 0) fronts.Add(pivot);
		}
		// the rider: red wewa vest (made-up phone number on the back is part of the later texture), helmet
		GameObject rider = new GameObject("Rider");
		rider.transform.SetParent(lean, false);
		Color skin = Skin[rnd.Next(Skin.Length)];
		Box(rider.transform, "Legs", new Color(0.15f, 0.17f, 0.25f), new Vector3(0, r + 0.62f, -0.12f), new Vector3(0.36f, 0.16f, 0.5f));
		Box(rider.transform, "Shins", new Color(0.15f, 0.17f, 0.25f), new Vector3(0, r + 0.35f, 0.1f), new Vector3(0.38f, 0.45f, 0.12f));
		Box(rider.transform, "Vest", new Color(0.85f, 0.1f, 0.1f), new Vector3(0, r + 0.98f, -0.18f), new Vector3(0.42f, 0.55f, 0.24f), 0, -10f);
		Box(rider.transform, "Arms", skin, new Vector3(0, r + 0.92f, 0.18f), new Vector3(0.6f, 0.08f, 0.5f), 0, 18f);
		Box(rider.transform, "Head", skin, new Vector3(0, r + 1.36f, -0.12f), new Vector3(0.2f, 0.22f, 0.2f));
		Box(rider.transform, "Helmet", new[] { black, tank, Color.white }[rnd.Next(3)], new Vector3(0, r + 1.42f, -0.12f), new Vector3(0.27f, 0.2f, 0.3f), 0, 0, 0.8f);
		// the passenger (moto-taxi fare): sits on the long seat behind the rider, holding on; shown during a fare
		GameObject pass = new GameObject("Passenger");
		pass.transform.SetParent(lean, false);
		Color pskin = Skin[(seed / 3) % Skin.Length];
		Color dress = new[] { new Color(0.85f, 0.45f, 0.1f), new Color(0.2f, 0.5f, 0.3f), new Color(0.55f, 0.15f, 0.45f) }[seed % 3];   // wax prints later
		Box(pass.transform, "Legs", dress, new Vector3(0, r + 0.66f, -0.55f), new Vector3(0.36f, 0.16f, 0.4f));
		Box(pass.transform, "Shins", dress, new Vector3(0, r + 0.38f, -0.38f), new Vector3(0.38f, 0.42f, 0.12f));
		Box(pass.transform, "Torso", dress, new Vector3(0, r + 1.0f, -0.6f), new Vector3(0.4f, 0.52f, 0.24f), 0, -6f);
		Box(pass.transform, "Head", pskin, new Vector3(0, r + 1.36f, -0.62f), new Vector3(0.2f, 0.22f, 0.2f));
		pass.SetActive(false);
		// physics: a narrow body, two round wheel colliders
		BoxCollider box = root.AddComponent<BoxCollider>();
		box.center = new Vector3(0, 0.75f, 0); box.size = new Vector3(0.7f, 1.0f, 1.9f);
		Rigidbody rb = root.AddComponent<Rigidbody>();
		rb.mass = s.mass; rb.drag = 0f; rb.angularDrag = 0f;
		rb.interpolation = RigidbodyInterpolation.Interpolate;
		rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
		rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
		CarController cc = root.AddComponent<CarController>();
		cc.wheelSpins = spins.ToArray(); cc.frontWheels = fronts.ToArray();
		cc.maxSpeed = s.maxSpeed; cc.acceleration = s.accel; cc.turnRate = s.turn; cc.brakePower = 24f;
		cc.AddWheelColliders();
		MotoLean ml = root.AddComponent<MotoLean>();
		ml.lean = lean; ml.rider = rider;
		root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
		if (seed % 5 == 0)
			Box(lean, "Ad Slot Box", Color.white, new Vector3(0, r + 0.78f, -0.86f), new Vector3(0.42f, 0.4f, 0.4f));   // a delivery box: branded delivery moto
		CrowdBaker.BakeCar(lean.gameObject);   // the frame and body in one mesh (the rider stays apart: shown/hidden)
		AdSystem.RegisterVehicle(lean.gameObject, seed + 5000);
		PutOnSprings(cc, Kind.Wewa, lean);
		return cc;
	}

	// ---- V20: professional models (Resources/V20Vehicles/<Kind>: Body_LOD0..3 + Wheel_FL/FR/RL/RR.., made by
	// tools/blender/vehicles/make_lods.py from the Fab Vehicle Variety Pack, Fab Standard License). When a kind has a model it
	// replaces the shapes above; its size, wheel radius and axles come from the model, the driving feel stays the kind's.
	static readonly Dictionary<Kind, GameObject> models = new Dictionary<Kind, GameObject>();
	static readonly Dictionary<Kind, Spec> modelSpecs = new Dictionary<Kind, Spec>();
	public static bool UseModels = true;
	public static bool HasModel(Kind k) { return Model(k) != null; }
	static GameObject Model(Kind k)
	{
		if (!UseModels) return null;
		GameObject m;
		if (!models.TryGetValue(k, out m)) { m = Resources.Load<GameObject>("V20Vehicles/" + k); models[k] = m; }
		return m;
	}
	static Spec BaseSpec(Kind k) { bool u = UseModels; UseModels = false; Spec s = SpecOf(k); UseModels = u; return s; }
	static bool ModelSpec(Kind k, out Spec s)
	{
		s = default(Spec);
		if (modelSpecs.TryGetValue(k, out s)) return true;
		GameObject m = Model(k);
		if (m == null) return false;
		s = BaseSpec(k);
		Bounds b = new Bounds(); bool any = false; float front = -99f, back = 99f, r = 0f, track = 0f;
		foreach (MeshRenderer mr in m.GetComponentsInChildren<MeshRenderer>(true))
		{
			Mesh mesh = mr.GetComponent<MeshFilter>().sharedMesh; if (mesh == null) continue;
			// (V20p: the model is turned -90 degrees on import; mesh.bounds are in the mesh's own axes, so measure in the car's space)
			Bounds lb = InCarSpace(m.transform, mr.transform, mesh.bounds);
			if (ModelFacesBack(k)) lb.center = new Vector3(-lb.center.x, lb.center.y, -lb.center.z);
			Vector3 c = lb.center;
			if (mr.name.StartsWith("Wheel") && lb.size.sqrMagnitude < 0.01f) continue;
			if (mr.name.StartsWith("Wheel"))
			{
				r = Mathf.Max(r, lb.extents.y); track = Mathf.Max(track, Mathf.Abs(c.x) * 2f);
				front = Mathf.Max(front, c.z); back = Mathf.Min(back, c.z);
			}
			else if (mr.name == "Body_LOD0") { if (!any) { b = lb; any = true; } else b.Encapsulate(lb); }
		}
		if (!any || r <= 0f) return false;
		s.w = b.size.x; s.h = b.max.y; s.len = b.size.z; s.wheelR = r; s.axleFront = front; s.axleBack = back;
		modelSpecs[k] = s;
		return true;
	}

	// the model's front: where its front wheels are (Wheel_F*). True when that is -Z (all four Fab vehicles so far)
	static readonly Dictionary<Kind, bool> facesBack = new Dictionary<Kind, bool>();
	static bool ModelFacesBack(Kind k)
	{
		bool b;
		if (facesBack.TryGetValue(k, out b)) return b;
		GameObject m = Model(k); float f = 0f, r = 0f; int nf = 0, nr = 0;
		if (m != null)
			foreach (MeshRenderer mr in m.GetComponentsInChildren<MeshRenderer>(true))
			{
				if (!mr.name.StartsWith("Wheel")) continue;
				Mesh mesh = mr.GetComponent<MeshFilter>().sharedMesh; if (mesh == null || mesh.bounds.size.sqrMagnitude < 0.01f) continue;
				float z = InCarSpace(m.transform, mr.transform, mesh.bounds).center.z;
				if (mr.name.StartsWith("Wheel_F")) { f += z; nf++; } else { r += z; nr++; }
			}
		b = nf > 0 && nr > 0 && f / nf < r / nr;
		facesBack[k] = b;
		Debug.Log("TOSAKANA-V20CAR " + k + ": model front is " + (b ? "-Z (turned around)" : "+Z"));
		return b;
	}

	static Bounds InCarSpace(Transform root, Transform part, Bounds mb)
	{
		Matrix4x4 to = root.worldToLocalMatrix * part.localToWorldMatrix;
		Bounds b = new Bounds(to.MultiplyPoint3x4(mb.min), Vector3.zero);
		for (int i = 0; i < 8; i++)
			b.Encapsulate(to.MultiplyPoint3x4(new Vector3((i & 1) == 0 ? mb.min.x : mb.max.x, (i & 2) == 0 ? mb.min.y : mb.max.y, (i & 4) == 0 ? mb.min.z : mb.max.z)));
		return b;
	}

	static readonly HashSet<string> wheelLogged = new HashSet<string>();
	static CarController BuildModel(Kind k, GameObject root, Vector3 pos, float yaw, int seed)
	{
		Spec s = SpecOf(k);
		Transform t = root.transform;
		GameObject body = (GameObject)Object.Instantiate(Model(k), t, false);
		body.name = "Body";
		// (V20p: the Fab models face -Z in Unity; the car drives to +Z, so the taxi drove backwards: turn the model around)
		if (ModelFacesBack(k)) body.transform.localRotation = Quaternion.Euler(0, 180f, 0);
		List<Transform> spins = new List<Transform>(), fronts = new List<Transform>();
		foreach (MeshRenderer mr in body.GetComponentsInChildren<MeshRenderer>(true))
		{
			mr.gameObject.layer = 2;
			if (!mr.name.StartsWith("Wheel")) continue;
			if (mr.bounds.size.sqrMagnitude < 0.01f) { mr.enabled = false; continue; }   // (an empty tyre: the truck's missed twin)
			// (V20p: these moves kept local values, which lost the model's import rotation and scale: the taxi drove without wheels.
			//  Now everything moves in world space, so each wheel stays exactly where the model has it)
			Transform pivot = new GameObject("Wheel").transform;
			pivot.SetParent(t, false);
			pivot.position = mr.bounds.center;
			Transform spin = new GameObject("Spin").transform;
			spin.SetParent(pivot, false);
			mr.transform.SetParent(spin, true);
			spins.Add(spin);
			if (!wheelLogged.Contains(k + mr.name))
			{
				wheelLogged.Add(k + mr.name);
				Debug.Log("TOSAKANA-V20CAR " + k + " " + mr.name + ": hub at " + t.InverseTransformPoint(pivot.position).ToString("0.00") + ", tyre size " + mr.bounds.size.ToString("0.00") + ", shown " + mr.enabled + "/" + mr.gameObject.activeInHierarchy);
			}
			if (mr.name.StartsWith("Wheel_F")) fronts.Add(pivot);
		}
		// an empty seat for the fare logic (GombeGame shows "Passenger" during a fare; a person is seated there later)
		GameObject pas = new GameObject("Passenger"); pas.transform.SetParent(body.transform, false);
		pas.transform.localPosition = new Vector3(0.35f, s.wheelR + 0.5f, -0.6f);
		BoxCollider box = root.AddComponent<BoxCollider>();
		box.center = new Vector3(0, s.h * 0.5f + 0.05f, (s.axleFront + s.axleBack) * 0.5f * 0f);
		box.size = new Vector3(s.w, s.h - 0.1f, s.len);
		Rigidbody rb = root.AddComponent<Rigidbody>();
		rb.mass = s.mass; rb.drag = 0f; rb.angularDrag = 0f;
		rb.interpolation = RigidbodyInterpolation.Interpolate;
		rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
		rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
		CarController cc = root.AddComponent<CarController>();
		cc.wheelSpins = spins.ToArray(); cc.frontWheels = fronts.ToArray();
		cc.maxSpeed = s.maxSpeed; cc.acceleration = s.accel; cc.turnRate = s.turn;
		cc.AddWheelColliders();
		root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
		// (not baked into one mesh: the model keeps its LODGroup, 4 materials, so few draw calls anyway)
		AdSystem.RegisterVehicle(root, seed + (int)k * 1000);
		PutOnSprings(cc, k, null);
		return cc;
	}
}
