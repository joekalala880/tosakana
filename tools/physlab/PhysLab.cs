using System;
using System.Globalization;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// The physics lab: drives every vehicle on a plain road, a dirt road and hills with the real game code and Unity's physics, without the
// city, in a few seconds. First it repeats the V19b bug (default friction) as a control. tools/physlab/run.sh starts it.
public static class PhysLab
{
	const float DT = 0.02f;
	static int failed;
	static readonly MethodInfo step = typeof(CarController).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic), awake = typeof(CarController).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);
	static CarController car; static VehicleBody body; static Rigidbody rb; static float maxPitch, maxRoll, maxSlide, maxG, minPitch;

	static void Check(string what, float v, float lo, float hi, string unit)
	{
		bool ok = v >= lo && v <= hi; if (!ok) failed++;
		Debug.Log(string.Format(CultureInfo.InvariantCulture, "PHYSLAB {0} {1}: {2:0.00} {3} (normal {4:0.0#} to {5:0.0#})", ok ? "OK    " : "FAILED", what, v, unit, lo, hi));
	}

	static void Step()
	{
		step.Invoke(car, null); Physics.Simulate(DT);
		if (body == null) return;
		body.Springs(car.Speed, car.moto, DT);
		maxPitch = Mathf.Max(maxPitch, body.SwayPitch); minPitch = Mathf.Min(minPitch, body.SwayPitch); maxRoll = Mathf.Max(maxRoll, Mathf.Abs(body.SwayRoll)); maxSlide = Mathf.Max(maxSlide, Mathf.Abs(body.Slide)); maxG = Mathf.Max(maxG, Mathf.Abs(body.SideG));
	}
	static void Drive(float gas, float steer, bool brake, float seconds) { for (float t = 0; t < seconds; t += DT) { car.testThrottle = gas; car.testSteer = steer; car.testBrake = brake; Step(); } }
	static float Until(float gas, float steer, bool brake, Func<bool> done, float most) { float t = 0; while (t < most && !done()) { car.testThrottle = gas; car.testSteer = steer; car.testBrake = brake; Step(); t += DT; } return t; }
	static void Reset() { maxPitch = maxRoll = maxSlide = maxG = minPitch = 0f; }

	static GameObject ground;
	static void New(VehicleFactory.Kind k, float slopePercent, WorldTile.Surface s, bool old = false, float oldAccel = 0f)
	{
		if (car != null) UnityEngine.Object.DestroyImmediate(car.gameObject);
		if (ground != null) UnityEngine.Object.DestroyImmediate(ground);
		ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
		ground.transform.localScale = new Vector3(4000, 1, 4000);
		ground.transform.rotation = Quaternion.Euler(-Mathf.Atan(slopePercent / 100f) * Mathf.Rad2Deg, 0, 0);   // climbs toward +z
		ground.transform.position = ground.transform.rotation * new Vector3(0, -0.5f, 0);
		VehicleBody.testSurface = s;
		car = VehicleFactory.Build(k, new Vector3(0, 0.15f, 0), 0, 240);
		awake.Invoke(car, null);
		rb = car.GetComponent<Rigidbody>(); rb.interpolation = RigidbodyInterpolation.None; body = car.body;
		if (old)   // V19b: default friction and the old arcade engine
		{
			car.body = null; body = null; car.acceleration = oldAccel;
			foreach (Collider c in car.GetComponents<Collider>()) c.sharedMaterial = null;
		}
		Physics.SyncTransforms(); Reset(); Drive(0, 0, false, 1.5f);
	}

	public static void Run()
	{
		try { All(); } catch (Exception e) { failed++; Debug.Log("PHYSLAB FAILED exception " + e); }
		Debug.Log("PHYSLAB RESULT " + (failed == 0 ? "ALL OK" : failed + " FAILED"));
		EditorApplication.Exit(failed == 0 ? 0 : 1);
	}

	static void All()
	{
		EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
		Physics.simulationMode = SimulationMode.Script; Time.fixedDeltaTime = DT;
		var P = WorldTile.Surface.Paved; var E = WorldTile.Surface.Dirt;
		float[] oldAccel = { 12f, 7f, 6f, 4.5f, 9f };
		for (int i = 0; i < 5; i++) { New(VehicleFactory.All[i], 0, P, true, oldAccel[i]); Drive(1, 0, false, 5f); Debug.Log(string.Format(CultureInfo.InvariantCulture, "PHYSLAB control (V19b, default friction) {0}: {1:0.0} m driven after 5 s of full gas", VehicleFactory.All[i], car.transform.position.z)); }
		if (Environment.GetEnvironmentVariable("PHYSLAB_TRACE") != null)
			foreach (var k in new[] { VehicleFactory.Kind.EspritDeMort, VehicleFactory.Kind.CityBus })
			{
				New(k, 20f, P);
				for (int i = 0; i < 40; i++) { Vector3 q = car.transform.position; Debug.Log(string.Format(CultureInfo.InvariantCulture, "PHYSLAB trace {0} t {1:0.00} z {2:0.00} above road {3:0.00} pitch {4:0.0} speed {5:0.00} v ({6}) grounded {7}", k, i * 0.25f, q.z, q.y - q.z * 0.2f, -Mathf.DeltaAngle(0, car.transform.eulerAngles.x), car.Speed, rb.velocity, body.Grounded)); Drive(1, 0, false, 0.25f); }
			}
		foreach (VehicleFactory.Kind k in VehicleFactory.All)
		{
			bool moto = k == VehicleFactory.Kind.Wewa; string n = k + " ";
			float[] r = k == VehicleFactory.Kind.TaxiJaune ? new[] { 3.5f, 8f, 11f, 19f, 9f, 11.5f, 0.45f, 0.8f, 28f, 1f, 5.5f } : k == VehicleFactory.Kind.EspritDeMort ? new[] { 6f, 14f, 15f, 25f, 11f, 14f, 0.35f, 0.6f, 22f, 1.5f, 7f }
				: k == VehicleFactory.Kind.MidibusVie ? new[] { 8f, 17f, 15f, 25f, 14f, 18f, 0.3f, 0.52f, 20f, 1.5f, 7f } : moto ? new[] { 3f, 8f, 12f, 22f, 3.5f, 6.5f, 0.45f, 0.85f, 21f, 0f, 1f } : new[] { 10f, 22f, 16f, 28f, 20f, 25f, 0.25f, 0.46f, 17f, 1.2f, 7f };
			New(k, 0, P);
			Check(n + "stands still by itself", new Vector2(car.transform.position.x, car.transform.position.z).magnitude, 0f, 0.05f, "m moved");
			Check(n + "0-50 km/h", Until(1, 0, false, () => car.Speed >= 13.9f, 60), r[0], r[1], "s");
			Vector3 a = car.transform.position; Reset(); Until(0, 0, true, () => car.Speed < 0.05f, 20);
			float dry50 = Vector3.Distance(a, car.transform.position);
			Check(n + "50-0 braking", dry50, r[2], r[3], "m"); Check(n + "nose dips", maxPitch, 0.8f, 6f, "degrees");
			// Version 19c rain: wet asphalt stops a little longer, never like ice
			VehicleBody.testWet = 1f; New(k, 0, P); Until(1, 0, false, () => car.Speed >= 13.9f, 60); a = car.transform.position; Until(0, 0, true, () => car.Speed < 0.05f, 20);
			Check(n + "50-0 braking on wet asphalt", Vector3.Distance(a, car.transform.position), dry50 * 1.05f, dry50 * 1.45f, "m"); VehicleBody.testWet = 0f;
			New(k, 0, P);
			Until(1, 0, false, () => false, 60); Check(n + "speed after 60 s of full gas", car.Speed, r[8], car.maxSpeed + 0.1f, "m/s");
			New(k, 0, P); Drive(0.6f, 1, false, 1f); for (float t = 0; t < 4; t += DT) { car.testThrottle = car.Speed < 1.8f ? 0.6f : 0f; car.testSteer = 1; Step(); }
			a = car.transform.position; float turned = 0, y = car.transform.eulerAngles.y;
			for (float t = 0; t < 90 && turned < 180; t += DT) { car.testThrottle = car.Speed < 1.8f ? 0.6f : 0f; car.testSteer = 1; Step(); turned += Mathf.Abs(Mathf.DeltaAngle(y, car.transform.eulerAngles.y)); y = car.transform.eulerAngles.y; }
			Check(n + "turning circle", Vector3.Distance(a, car.transform.position), r[4], r[5], "m");
			foreach (var s in new[] { P, E })
			{
				string on = s == P ? "asphalt" : "dirt"; float f = s == P ? 1f : 0.65f;
				New(k, 0, s); Until(1, 0, false, () => car.Speed >= 11.1f, 60); Reset();
				for (float t = 0; t < 3; t += DT) { car.testThrottle = car.Speed < 11.1f ? 1 : 0; car.testSteer = 1; Step(); }
				Check(n + "grip in a 40 km/h bend, " + on, maxG, r[6] * f, r[7] * f, "g"); Check(n + "slide in that bend, " + on, maxSlide, 0f, 1f, "m/s");
				if (s == P) Check(n + "body lean in that bend", maxRoll, r[9], r[10], "degrees");
				Drive(0, 0, false, 1.5f); rb.AddForce(car.transform.right * 4f, ForceMode.VelocityChange); Step(); Step();
				Check(n + "a 4 m/s side push stops after, " + on, Until(0, 0, false, () => Mathf.Abs(body.Slide) < 0.1f, 8), s == P ? 0.3f : 0.45f, s == P ? 1.6f : 2.4f, "s");
				Until(0, 0, true, () => car.Speed < 0.05f, 20); Until(1, 0, false, () => car.Speed >= 11.1f, 60); a = car.transform.position; Until(0, 0, true, () => car.Speed < 0.05f, 20);
				if (s == E) Check(n + "40-0 braking on dirt", Vector3.Distance(a, car.transform.position), 9f, 20f, "m");
			}
			// mud (dirt in the rain): slippery but drivable. Braking from 40 km/h, a bend at 25 km/h, the potholes
			{
				New(k, 0, E); Until(1, 0, false, () => car.Speed >= 11.1f, 60); a = car.transform.position; Until(0, 0, true, () => car.Speed < 0.05f, 20);
				float dryDirt = Vector3.Distance(a, car.transform.position);
				VehicleBody.testWet = 1f; New(k, 0, E); Until(1, 0, false, () => car.Speed >= 11.1f, 60); a = car.transform.position; Until(0, 0, true, () => car.Speed < 0.05f, 20);
				Check(n + "40-0 braking in mud", Vector3.Distance(a, car.transform.position), dryDirt * 1.1f, dryDirt * 2.2f, "m");
				New(k, 0, E); Until(1, 0, false, () => car.Speed >= 6.9f, 60); Reset();
				for (float t = 0; t < 3; t += DT) { car.testThrottle = car.Speed < 6.9f ? 1 : 0; car.testSteer = 1; Step(); }
				Check(n + "slide in a 25 km/h bend in mud", maxSlide, 0f, 1f, "m/s");
				VehicleBody.testWet = 0f;
				// potholes: 12 s straight on dirt at 30 km/h; the wheels find holes, the body bounces but stays sane, the car keeps straight
				New(k, 0, E); car.Teleport(new Vector3(0.7f, 0.3f, 0), 0f); Drive(0, 0, false, 1f); Reset(); float hole = 0f, hits = 0f, lastHole = 0f, x0 = car.transform.position.x;
				for (float t = 0; t < 12; t += DT) { car.testThrottle = car.Speed < 8.3f ? 1 : 0; car.testSteer = 0; car.testBrake = false; Step(); hole = Mathf.Max(hole, body.PotholeNow); if (body.PotholeNow > 0.01f && lastHole <= 0.01f) hits++; lastHole = body.PotholeNow; }
				Check(n + "potholes met in 100 m of dirt", hits, 2f, 40f, "holes"); Check(n + "deepest wheel drop", hole, 0.01f, RoadFeatures.MaxDepth + 0.001f, "m");
				Check(n + "body pitch in the potholes", Mathf.Max(maxPitch, -minPitch), 0.2f, 6f, "degrees"); Check(n + "keeps straight over potholes", Mathf.Abs(car.transform.position.x - x0), 0f, 0.4f, "m sideways");
			}
			// parked and driving across a slope: it must not slip down sideways
			New(k, 10f, P); car.Teleport(new Vector3(0, 0.3f, 0), 90f); Drive(0, 0, false, 1f); a = car.transform.position; Drive(1, 0, false, 5f);
			Check(n + "slips down when driving across a 10 % slope", Mathf.Abs(car.transform.position.z - a.z), 0f, 0.5f, "m");
			foreach (float hill in new[] { 10f, 20f })
			{
				New(k, hill, P); a = car.transform.position; Drive(0, 0, false, 5f);
				Check(n + "rolls back on a " + hill + " % hill", Vector3.Distance(a, car.transform.position), 0f, 0.3f, "m");
				a = car.transform.position; Drive(1, 0, false, 10f); float up = car.transform.position.z - a.z;
				Check(n + "climbs a " + hill + " % hill", up, 15f, 400f, "m in 10 s"); Check(n + "keeps straight on a " + hill + " % hill", Mathf.Abs(car.transform.position.x), 0f, 0.3f, "m sideways"); Check(n + "body follows the " + hill + " % hill", -Mathf.DeltaAngle(0, car.transform.eulerAngles.x), Mathf.Atan(hill / 100f) * Mathf.Rad2Deg - 0.7f, Mathf.Atan(hill / 100f) * Mathf.Rad2Deg + 0.7f, "degrees");
			}
			// V19c world drive: every vehicle failed the hill start (stopped on a hill with the brake, let go 4 s, full gas 10 s: 0 km/h).
			// The same steps as WorldDriveTaker, in the lab: drive up, brake to a stop, let go, pull away.
			foreach (float hill in new[] { 7f, 12f })
			{
				New(k, hill, P); Until(1, 0, false, () => car.Speed > 8f, 20f);
				float stopT = Until(0, 0, true, () => car.Speed < 0.05f, 6f);
				a = car.transform.position; Drive(0, 0, false, 4f); float rolled = Vector3.Distance(a, car.transform.position);
				float pullT = Until(1, 0, false, () => car.Speed >= 3f, 10f);
				Debug.Log(string.Format(CultureInfo.InvariantCulture, "PHYSLAB hillstart {0} {1} %: stopped in {2:0.0} s, rolled {3:0.00} m, then {4:0.0} km/h after {5:0.0} s; grounded {6}, gas pedal {7}", k, hill, stopT, rolled, car.Speed * 3.6f, pullT, body.Grounded, car.testThrottle));
				Check(n + "hill start on a " + hill + " % hill: rolls back", rolled, 0f, 0.3f, "m");
				Check(n + "hill start on a " + hill + " % hill: pulls away (s to 11 km/h)", pullT, 0f, 9.9f, "s");
			}
		}
	}
}
