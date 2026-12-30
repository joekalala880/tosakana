using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Profiling;

// Version 18: proves the streamed world can really be PLAYED, not just loaded: the real car (its physics, wheels on
// the streamed road and ground colliders) is driven by an autopilot along real roads across the 4,250 km2 region.
// It counts: kilometers driven, times the car got stuck (and was put back on the road), falls through the ground,
// holes (no ground loaded), origin moves, communes and streets passed, and FPS / memory along the way.
// Built game:  -tosakanaDrive [-driveRoute province] [-driveKm 100]     (writes Downloads/Tosakana_Files/drive_report.txt)
public class WorldDriveTaker : MonoBehaviour
{
	static readonly string[] costNames = { "Batches Count", "SetPass Calls Count", "Triangles Count", "Shadow Casters Count", "Visible Skinned Meshes Count" };
	// V20 step 9: the feedback panel opens, saves a report with the game's context, and closes again
	IEnumerator FeedbackProbe()
	{
		FeedbackPanel fp = FeedbackPanel.Instance;
		if (fp == null) { Log("feedback check FAILED: no feedback panel in the game"); yield break; }
		fp.OpenFromMenu();
		float until = Time.realtimeSinceStartup + 3f;
		while (!fp.IsOpen && Time.realtimeSinceStartup < until) yield return null;
		bool opened = fp.IsOpen;
		string path = fp.Save("Bug", 0, "Automatic test report: the taxi got stuck on a kerb.", true);
		fp.Close();
		yield return null;
		string text = path != null && File.Exists(path) ? File.ReadAllText(path) : "";
		bool hasContext = text.Contains("game_version:") && text.Contains("commune:") && text.Contains("fps:") && text.Contains("stuck on a kerb");
		bool shot = path != null && File.Exists(Path.ChangeExtension(path, ".jpg"));
		bool personal = text.Contains(System.Environment.UserName) || text.Contains("@");
		bool good = opened && hasContext && shot && !personal && !fp.IsOpen;
		Log(string.Format("feedback check {0}: opened {1}, report saved with context {2}, screenshot {3}, personal data {4}, closed {5} ({6})",
			good ? "OK" : "FAILED", opened, hasContext, shot, personal, !fp.IsOpen, path));
	}

	// V20 step 9: Low / Medium / High really change the game: shadows, textures, anti-aliasing, distances, crowd, traffic, trees
	IEnumerator GraphicsProbe()
	{
		int before = GameSettings.Quality;
		string[] got = new string[3];
		for (int q = 0; q < 3; q++)
		{
			GameSettings.Quality = q; GameSettings.ApplyQuality();
			float fpsAt = 0f; int n = 0; float until = Time.realtimeSinceStartup + 8f;
			while (Time.realtimeSinceStartup < until) { n++; yield return null; }
			fpsAt = n / 8f;
			var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
			GombeLife life = GombeLife.Instance; KinshasaWorld w = KinshasaWorld.Instance;
			got[q] = string.Format("{0}: shadows {1:0} m x{2}, textures 1/{3}, AA {4}x, world {5:0}/{6:0} m, houses {7:0} m, MetaHumans {8:0} m, cars {9}, people {10}, {11:0} fps",
				GameSettings.QualityNames[q], QualitySettings.shadowDistance, urp != null ? urp.shadowCascadeCount : 0, 1 << QualitySettings.globalTextureMipmapLimit,
				urp != null ? urp.msaaSampleCount : 0, w != null ? w.nearRadius : 0f, w != null ? w.farRadius : 0f, HouseKit.Instance != null ? HouseKit.Instance.detailRadius : 0f,
				MetaHumanCast.Instance != null ? MetaHumanCast.Instance.range : 0f, life != null ? life.carCount : 0, life != null ? life.peopleCount : 0, fpsAt);
			Log("graphics level " + got[q]);
		}
		bool differ = got[0] != got[2] && got[1] != got[2];
		GameSettings.Quality = before < 0 ? 2 : before; GameSettings.ApplyQuality();
		Log("graphics levels check " + (differ ? "OK" : "FAILED") + ": back to " + GameSettings.QualityNames[GameSettings.Level]);
	}

	int narrowFrames;
	int costBeats;
	// V20p: what the visible triangles are, by kind of object (camera view only, shadows counted separately)
	static string TriangleBreakdown()
	{
		var tri = new Dictionary<string, long>(); var shadow = new Dictionary<string, long>(); var cnt = new Dictionary<string, int>();
		foreach (Renderer r in UnityEngine.Object.FindObjectsOfType<Renderer>())
		{
			if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
			Mesh m = null;
			SkinnedMeshRenderer sk = r as SkinnedMeshRenderer;
			if (sk != null) m = sk.sharedMesh; else { MeshFilter mf = r.GetComponent<MeshFilter>(); if (mf != null) m = mf.sharedMesh; }
			if (m == null) continue;
			long n = 0; for (int i = 0; i < m.subMeshCount; i++) n += (long)m.GetIndexCount(i) / 3;
			Transform t = r.transform; while (t.parent != null && t.parent.parent != null) t = t.parent;
			string top = r.transform.root.name;
			string k = sk != null ? "skinned (people, riders)" : System.Text.RegularExpressions.Regex.Replace(top, "[-0-9_ ,()]+", " ").Trim();
			if (k.Length > 28) k = k.Substring(0, 28);
			LODGroup lg = r.GetComponentInParent<LODGroup>();
			if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off) { long sv; shadow.TryGetValue(k, out sv); shadow[k] = sv + n; }
			if (!r.isVisible) continue;
			long v; tri.TryGetValue(k, out v); tri[k] = v + n;
			int c; cnt.TryGetValue(k, out c); cnt[k] = c + 1;
		}
		if (HouseKit.Instance != null) { long hs; long ht = HouseKit.Instance.DrawnTriangles(out hs); tri["detailed houses (instanced)"] = ht; shadow["detailed houses (instanced)"] = hs; cnt["detailed houses (instanced)"] = HouseKit.Instance.Shown; }
		var keys = new List<string>(tri.Keys); keys.Sort((a, b) => tri[b].CompareTo(tri[a]));
		var sb = new StringBuilder();
		for (int i = 0; i < keys.Count && i < 9; i++)
		{
			long sv; shadow.TryGetValue(keys[i], out sv);
			sb.AppendFormat(CultureInfo.InvariantCulture, "{0}{1}: {2:0.00} M in {3} renderers (shadow casters {4:0.00} M)", i > 0 ? "; " : "", keys[i], tri[keys[i]] / 1e6, cnt[keys[i]], sv / 1e6);
		}
		return sb.ToString();
	}
	List<Unity.Profiling.ProfilerRecorder> costRec; double[] costSum; int costFrames, costSlow; double costMs; float costWorst;
	public bool Finished { get; private set; }
	public bool quitWhenDone;
	// Version 19, sponsor showcase (-sponsorDemo [-adCampaign <name>]): the car drives the "showcase" route past the
	// premium LED screens at a calm speed, then the ad impression report is shown on screen (and written to a file).
	public bool showcase;
	string shownReport = "";

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	static void FromCommandLine()
	{
		string[] args = Environment.GetCommandLineArgs();
		if (Application.isEditor) return;
		bool drive = Array.IndexOf(args, "-tosakanaDrive") >= 0, show = Array.IndexOf(args, "-sponsorDemo") >= 0;
		if (!drive && !show) return;
		WorldDriveTaker d = new GameObject(show ? "Sponsor Showcase" : "World Drive").AddComponent<WorldDriveTaker>();
		d.showcase = show;
		d.quitWhenDone = drive || Array.IndexOf(args, "-quitAfter") >= 0;
	}

	static bool HasArg(string name) { return Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0; }
	static string Arg(string name, string fallback)
	{
		string[] a = Environment.GetCommandLineArgs();
		int i = Array.IndexOf(a, name);
		return i >= 0 && i + 1 < a.Length ? a[i + 1] : fallback;
	}

	readonly StringBuilder text = new StringBuilder();
	int lifeBeats, lifeAsleep, lifeOutside;
	void Log(string s) { Debug.Log("TOSAKANA-WORLD-DRIVE " + s); text.AppendLine(s); }

	IEnumerator Start()
	{
		string folder = Environment.GetEnvironmentVariable("TOSAKANA_OUT");   // (V20: a new build may not write to Downloads)
		if (string.IsNullOrEmpty(folder)) folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads/Tosakana_Files");
		Directory.CreateDirectory(folder);
		Directory.CreateDirectory(folder);
		yield return null;
		KinshasaWorld world = KinshasaWorld.Instance;
		BenchmarkPlay bp = FindObjectOfType<BenchmarkPlay>();
		if (world == null || bp == null) { Log("no Kinshasa world"); Finished = true; yield break; }
		Application.runInBackground = true;
		string routeName = Arg("-driveRoute", showcase ? "showcase" : "province");
		float km = float.Parse(Arg("-driveKm", showcase ? "0" : "100"), CultureInfo.InvariantCulture);
		DayNight dn = FindObjectOfType<DayNight>();
		DayNight.Hold = true; if (dn != null) dn.SetHour(10f);
		List<Vector3> pts = LoadRoute(Path.Combine(Application.streamingAssetsPath, "World", KinshasaWorld.Region()), routeName);
		if (pts == null) { Log("no route " + routeName); Finished = true; yield break; }
		if (km <= 0f) { float len = 0; for (int i = 1; i < pts.Count; i++) len += Flat(pts[i] - pts[i - 1]).magnitude; km = len / 1000f; }   // one lap
		Log(string.Format("region {0}, route {1} ({2} points), driving {3} km with the real car; {4}", KinshasaWorld.Region(), routeName, pts.Count, km, PerfFlags.Describe()));
		WorldLabels labels = world.GetComponent<WorldLabels>();

		// get into the car at the start of the route
		Vector3 start = pts[0], dir0 = (pts[1] - pts[0]).normalized;
		bp.player.Teleport(start - FloatingOrigin.WorldOffset + Vector3.up * 2f, 0f);
		float wait = Time.realtimeSinceStartup + 90f;
		while (!world.Settled && Time.realtimeSinceStartup < wait) yield return null;
		// Version 19: -driveVehicle TaxiJaune|EspritDeMort|MidibusVie|CityBus drives one of Kinshasa's own vehicles instead
		string vk = Arg("-driveVehicle", "");
		VehicleFactory.Kind kind = VehicleFactory.Kind.TaxiJaune;
		if (vk != "" && Enum.TryParse(vk, out kind))
		{
			bp.car = VehicleFactory.Build(kind, Ground(world, start) - FloatingOrigin.WorldOffset + Vector3.up * 0.5f, Quaternion.LookRotation(dir0).eulerAngles.y, 240);   // (240: a taxi with a roof sign, a wewa with a delivery box; 243 had neither)
			Log("driving a " + kind + " (" + VehicleFactory.SpecOf(kind).len + " m, " + VehicleFactory.SpecOf(kind).mass + " kg)");
			yield return null;
		}
		if (HasArg("-handlingTest")) { yield return HandlingTest(world, bp, pts, folder); Finished = true; Application.Quit(); yield break; }
		if (HasArg("-communeShots")) { yield return CommuneShots(world, bp, folder); Finished = true; Application.Quit(); yield break; }
		if (HasArg("-archShots")) { yield return ArchShots(world, bp, pts, folder); Finished = true; Application.Quit(); yield break; }
		if (HasArg("-vehicleShots")) { yield return VehicleShots(world, pts, folder); Finished = true; Application.Quit(); yield break; }
		yield return SubtitleProbe();
		if (HasArg("-feedbackTest")) yield return FeedbackProbe();
		if (HasArg("-graphicsTest")) yield return GraphicsProbe();
		if (HasArg("-feedbackTest"))
		{
			// V20 step 9: the graphics level picked on the first start, for four typical computers
			int a = GameSettings.ChooseFor("Apple M5", 18186, 24576, 10), b = GameSettings.ChooseFor("Intel(R) Iris(R) Xe Graphics", 4096, 8192, 8),
				c = GameSettings.ChooseFor("NVIDIA GeForce GTX 1650", 4096, 16384, 8), d = GameSettings.ChooseFor("NVIDIA GeForce RTX 3060", 12288, 16384, 12);
			bool ok = a == 2 && b == 0 && c == 1 && d == 2;
			Log(string.Format("graphics first-start check {0}: MacBook Air M5 -> {1}, Iris Xe laptop 8 GB -> {2}, GTX 1650 -> {3}, RTX 3060 -> {4}; this computer: {5}",
				ok ? "OK" : "FAILED", GameSettings.QualityNames[a], GameSettings.QualityNames[b], GameSettings.QualityNames[c], GameSettings.QualityNames[d],
				GameSettings.Quality < 0 ? "default" : GameSettings.QualityNames[GameSettings.Quality]));
		}
		CarController car = bp.car;
		MotoLean lean = car.GetComponent<MotoLean>(); float maxLean = 0, leanSum = 0; int leanN = 0;
		car.Teleport(Ground(world, start) - FloatingOrigin.WorldOffset + Vector3.up * 1.0f, Quaternion.LookRotation(dir0).eulerAngles.y);
		bp.player.Teleport(car.transform.position - car.transform.right * 2.5f, car.transform.eulerAngles.y);
		yield return null;
		bp.ToggleCar();
		yield return new WaitForSeconds(1.5f);

		if (!HasArg("-filmSeconds")) FreezeWatch.Begin();
		float filmSecs = float.Parse(Arg("-filmSeconds", "0"), CultureInfo.InvariantCulture);
		if (filmSecs > 0) StartCoroutine(Film(Path.Combine(folder, "film_" + Arg("-filmLabel", "drive")), filmSecs));
		GombeLife life = FindObjectOfType<GombeLife>();
		int trafficN = 0; double carsSum = 0, movingSum = 0, peopleSum = 0, walkingSum = 0, speedSum = 0;
		int outOfCar = 0, paused = 0;
		int lastFailTarget = -1, failsHere = 0;
		int shots = 0; float lastShot = Time.realtimeSinceStartup;
		int target = 1, stuck = 0, falls = 0, holes = 0, frames = 0, beatFrames = 0;
		float driven = 0, stuckTime = 0, last = Time.realtimeSinceStartup, t0 = last, beat = last, worst = 0;
		Vector3 prev = car.transform.position + FloatingOrigin.WorldOffset;
		HashSet<string> communes = new HashSet<string>(), streets = new HashSet<string>();
		List<float> times = new List<float>(200000);
		long peak = 0;
		// Version 19c: the test driver keeps its distance and stops at red lights like a real driver (before, it drove into the
		// queue and every wait of 6 s was counted as "stuck"). Waiting is reported on its own, and a wait of more than 45 s
		// is still a stuck event (a real deadlock). -oldAutopilot: the driver of the V19 / V19b runs, to compare.
		bool follow = !HasArg("-oldAutopilot");
		GombeLife traffic = FindObjectOfType<GombeLife>();
		float maxHole = 0f, maxSlide = 0f, maxGrade = 0f, onPaved = 0f, onDirt = 0f, offRoad = 0f, slideTime = 0f, airTime = 0f; bool hillDone = false;
		int crowdChecks = 0, crowdBad = 0; string crowdLast = "";
		float waitTime = 0f, waitTotal = 0f, waitLongest = 0f; int waits = 0, deadlocks = 0;
		// a vehicle that cannot drive must fail its test, not run for hours: 5 min + 6 min a km (10 km/h) is the most a drive may take
		float maxSecs = 300f + km * 360f;
		while (driven < km * 1000f)
		{
			if (Time.realtimeSinceStartup - t0 > maxSecs) { Log(string.Format(CultureInfo.InvariantCulture, "TOO SLOW: FAILED, only {0:0.0} of {1:0.0} km in {2:0} min", driven / 1000f, km, maxSecs / 60f)); break; }
			Vector3 real = car.transform.position + FloatingOrigin.WorldOffset;
			// the next point of the route at least a little ahead (look further ahead when going fast)
			// (Version 19: 12 + 0.9 x speed aimed ~40 m ahead at 100 km/h and cut corners onto sidewalks and into houses)
			float look = 7f + Mathf.Abs(car.Speed) * 0.45f;
			while (target < pts.Count - 1 && Flat(pts[target] - real).magnitude < look) target++;
			// V20p: following the lanes the car may pass a route point a little to one side: move on when the next point is closer
			// (the goal stayed behind and the car turned back to it, wandering between Kintambo and Ngaliema)
			while (target < pts.Count - 1 && Flat(pts[target + 1] - real).magnitude < Flat(pts[target] - real).magnitude) target++;
			if (target >= pts.Count - 1 && Flat(pts[pts.Count - 1] - real).magnitude < 15f) { target = 1; }   // loop the route
			// V20p: keep to the right lane. The route is the OpenStreetMap centre line: on a dual carriageway (Boulevard du
			// 30 Juin, Saut-de-Mouton) that line runs along the planted central island, and the car drove onto its kerb and palms.
			Vector3 segDir = Flat(pts[target] - pts[Mathf.Max(0, target - 1)]).normalized;
			Vector3 aim = pts[target] + Vector3.Cross(Vector3.up, segDir) * laneOffset;
			// V20p: drive along the lanes the traffic uses (a lane each way, round central islands, turning at the
			// crossroads towards the route); the route only says where to go. Where no lane is near: the route as before.
			if (traffic != null)
			{
				Vector3 la;
				Vector3 goal = pts[Mathf.Min(target + 2, pts.Count - 1)] - FloatingOrigin.WorldOffset;
				if (traffic.LaneFollow(car.transform.position, car.transform.forward, goal, 6f + Mathf.Abs(car.Speed) * 0.5f, ref myLane, ref myLaneDist, out la))
				{ aim = la + FloatingOrigin.WorldOffset; laneAims++; }
			}
			Vector3 to = Flat(aim - real);
			float angle = Vector3.SignedAngle(Flat(car.transform.forward), to, Vector3.up);
			// V20p: look ahead for a kerb, a tree or a wall (not cars: they are handled by the gap below) and steer round it
			{
				// (V20p: the feeler is 1 m up with a 0.45 m radius, so a 22 cm kerb is not an obstacle: it kept the car trapped on
				//  Avenue Colonel Mondjiba's central island, steering away from the kerbs on both sides)
				Vector3 cp0 = car.transform.position + Vector3.up * 1.0f, cf0 = Flat(car.transform.forward).normalized;
				float reach = 4f + Mathf.Abs(car.Speed) * 0.8f;
				float hitF = Feel(car, cp0, cf0, reach);
				if (hitF < reach)
				{
					float hitL = Feel(car, cp0, Quaternion.Euler(0, -28f, 0) * cf0, reach), hitR = Feel(car, cp0, Quaternion.Euler(0, 28f, 0) * cf0, reach);
					angle += (hitR >= hitL ? 1f : -1f) * Mathf.Lerp(35f, 8f, hitF / reach);
					obstacleSteers++;
				}
			}
			// V20: a narrow street between real houses (Ngaliema, Lemba: 3.5-4.5 m wide): keep to the middle and go slowly,
			// as a driver does there (the autopilot drove them like a boulevard and scraped the walls: 26 of 78 stops)
			float narrowWant = 99f;
			{
				Vector3 cp1 = car.transform.position + Vector3.up * 1.0f, cf1 = Flat(car.transform.forward).normalized;
				float sideL = Feel(car, cp1, Quaternion.Euler(0, -70f, 0) * cf1, 3.2f), sideR = Feel(car, cp1, Quaternion.Euler(0, 70f, 0) * cf1, 3.2f);
				if (sideL < 3.2f && sideR < 3.2f) { angle += Mathf.Clamp((sideL - sideR) * -9f, -12f, 12f); narrowWant = 5f; narrowFrames++; }
				else if (sideL < 1.6f) angle += 10f;    // a wall close on one side: ease away
				else if (sideR < 1.6f) angle -= 10f;
			}
			// slow down for bends: how much the road turns over the next 60 m
			float bend = 0f;
			for (int k = target; k < Mathf.Min(pts.Count - 1, target + 10); k++)
				bend = Mathf.Max(bend, Vector3.Angle(Flat(pts[k] - pts[k - 1]), Flat(pts[k + 1] - pts[k])));
			float want = Mathf.Lerp(showcase ? 13f : 30f, 9f, Mathf.Clamp01(Mathf.Max(bend, Mathf.Abs(angle)) / 70f));
			want = Mathf.Min(want, narrowWant);
			car.testSteer = Mathf.Clamp(angle / 25f, -1f, 1f);
			car.testThrottle = car.Speed < want ? 1f : 0f;
			car.testBrake = car.Speed > want + 4f;
			VehicleBody vb = car.body;
			if (vb != null)
			{
				// a real driver slows down before a bend, as much as this vehicle's tyres and brakes need
				float d = to.magnitude;
				for (int k = target; k < pts.Count - 1 && d < 90f; k++)
				{
					Vector3 sa = Flat(pts[k] - pts[k - 1]), sb = Flat(pts[k + 1] - pts[k]);
					float turn = Vector3.Angle(sa, sb) * Mathf.Deg2Rad;
					if (turn > 0.05f) { float vc = vb.CornerSpeed(Mathf.Min(10f, (sa.magnitude + sb.magnitude) * 0.5f) / turn); want = Mathf.Min(want, Mathf.Sqrt(vc * vc + 2f * 0.5f * vb.spec.brake * Mathf.Max(0f, d - 4f))); }
					d += sb.magnitude;
				}
				if (Mathf.Abs(angle) > 35f) want = Mathf.Min(want, 3f);
				want = Mathf.Min(want, narrowWant);
				if (vb.Surface == WorldTile.Surface.Dirt) want = Mathf.Min(want, 11f);   // about 40 km/h on dirt
				car.testThrottle = car.Speed < want ? 1f : 0f;
				car.testBrake = car.Speed > want + 1.5f;
				// numbers for the report
				maxSlide = Mathf.Max(maxSlide, Mathf.Abs(vb.Slide)); maxGrade = Mathf.Max(maxGrade, Mathf.Abs(vb.Grade)); maxHole = Mathf.Max(maxHole, vb.PotholeNow);
				float ds = Mathf.Abs(car.Speed) * Time.deltaTime;
				if (vb.Surface == WorldTile.Surface.Paved) onPaved += ds; else if (vb.Surface == WorldTile.Surface.Dirt) onDirt += ds; else offRoad += ds;
				if (Mathf.Abs(vb.Slide) > 1f) slideTime += Time.deltaTime;
				if (!vb.Grounded) airTime += Time.deltaTime;
				// once, on a real hill: stop, let go of everything, and see whether it stays; then pull away uphill
				// V19d: only while it really drives up a free road. In V19c the check also started when the car was already stuck against a
				// wall on a slope (speed 0), so full gas could never move it: every vehicle "failed", but the physics lab pulls away in 1-3 s.
				if (!hillDone && vb.Grade > 0.07f && car.Speed > 4f && car.Speed < 12f && driven > 100f && stuckTime == 0f && Mathf.Abs(angle) < 10f
					&& !Physics.Raycast(car.transform.position + Vector3.up * 1f, Flat(car.transform.forward).normalized, 15f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
				{
					hillDone = true; float g0 = vb.Grade;
					car.testThrottle = 0f; car.testBrake = true;
					float end = Time.time + 6f; while (car.Speed > 0.05f && Time.time < end) yield return null;
					car.testBrake = false; car.testSteer = 0f; Vector3 stop = car.transform.position + FloatingOrigin.WorldOffset;
					yield return new WaitForSeconds(4f);
					float rolled = (car.transform.position + FloatingOrigin.WorldOffset - stop).magnitude;
					car.testThrottle = 1f; float t1 = Time.time; while (car.Speed < 3f && Time.time < t1 + 10f) yield return null;
					bool good = rolled < 0.3f && car.Speed >= 3f;
					if (!good) { string touch = ""; foreach (Collider c in Physics.OverlapBox(car.transform.position + Vector3.up, new Vector3(1.3f, 0.8f, 4f), car.transform.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) if (!c.transform.IsChildOf(car.transform)) touch += c.name + "; "; Log("   hill start: grounded " + vb.Grounded + ", touching: " + (touch == "" ? "nothing" : touch)); }
					Log(string.Format(CultureInfo.InvariantCulture, "hill start {0}: on a {1:0} % slope it rolled {2:0.00} m in 4 s, then reached {3:0} km/h uphill in {4:0.0} s", good ? "OK" : "FAILED", g0 * 100f, rolled, car.Speed * 3.6f, Time.time - t1));
					last = Time.realtimeSinceStartup;
				}
			}
			// V20p: stuck against something for 2 s: back up 1.6 s, wheels turned the other way, like a driver would
			// (only after that fails twice is the car put back on the road)
			if (Time.time < backUntil) { car.testThrottle = -1f; car.testBrake = false; car.testSteer = backSteer; }
			bool waiting = false;
			if (follow && Time.time >= backUntil)
			{
				Vector3 cp = car.transform.position, cf = Flat(car.transform.forward).normalized;
				float gap = traffic != null ? traffic.GapAhead(cp, cf) : 999f;   // (V20p: the communes have traffic too)
				float room = gap - 7f;   // two half cars + 2.5 m
				if (TrafficSignals.Instance != null) { float line = TrafficSignals.Instance.StopDistance(cp, cf); if (line >= 0f) room = Mathf.Min(room, line - 3f); }
				float limit = Mathf.Max(0f, room * 0.9f);
				if (limit < want) { car.testThrottle = car.Speed < limit ? 1f : 0f; car.testBrake = car.Speed > limit + 0.5f; }
				waiting = room < 2f;
			}

			yield return null;
			float now = Time.realtimeSinceStartup, dt = now - last; last = now;
			frames++; times.Add(dt); worst = Mathf.Max(worst, dt);
			if ((frames & 63) == 0) peak = Math.Max(peak, Profiler.GetTotalAllocatedMemoryLong());
			Vector3 cur = car.transform.position + FloatingOrigin.WorldOffset;
			float step = Flat(cur - prev).magnitude;
			if (step < 50f) driven += step;   // (not counting resets)
			prev = cur;

			// fell through the ground / no ground loaded / stuck: count it and put the car back on the road ahead
			WorldTile t = world.TileAt(cur);
			if (t == null && !InsideGombe(cur)) holes++;
			float ground = t != null ? t.Height(Mod(cur.x, t.size), Mod(cur.z, t.size), world.YOffset) : cur.y;
			if (InsideGombe(cur)) ground = 0f;
			bool fell = (t != null || InsideGombe(cur)) && cur.y < ground - 4f;
			bool still = Mathf.Abs(car.Speed) < 1.5f;
			if (still && waiting) { if (waitTime == 0f) waits++; waitTime += dt; waitTotal += dt; waitLongest = Mathf.Max(waitLongest, waitTime); }
			else if (!still) waitTime = 0f;
			if (still && !waiting && Time.time >= backUntil) stuckTime += dt;
			else if (!still && Time.time >= backUntil) { stuckTime = 0f; if (car.Speed > 3f) { forwardTime += dt; if (forwardTime > 4f) backups = 0; } }
			if (car.Speed <= 3f) forwardTime = 0f;   // (V20p: reversing counted as moving and reset the tries: backed up 39 times, never put back)
			if (stuckTime > 2f && backups < 2 && !fell)
			{
				backups++; backupsTotal++; backUntil = Time.time + 1.6f; backSteer = angle > 0f ? -1f : 1f; stuckTime = 0f;
				Log(string.Format(CultureInfo.InvariantCulture, "   (backing up at {0:0.0} km, try {1})", driven / 1000f, backups));
			}
			bool deadlock = waitTime > 45f;
			if (fell || stuckTime > 6f || deadlock)
			{
				if (deadlock) { deadlocks++; Log(string.Format(CultureInfo.InvariantCulture, "   (traffic deadlock: waited {0:0} s behind a car or a light)", waitTime)); }
				waitTime = 0f;
				if (fell) falls++; else stuck++;
				string why = Why(car, cur, ground, t);
				// the same route point failing again and again: move on ~50 m past it (every event is still logged with its cause)
				if (target == lastFailTarget) failsHere++; else { failsHere = 1; lastFailTarget = target; }
				if (failsHere >= 3)
				{
					float skip = 0; int from = target;
					while (target < pts.Count - 2 && skip < 50f) { skip += Flat(pts[target + 1] - pts[target]).magnitude; target++; }
					Log(string.Format("   (failed {0} times at route point {1}: moved on to point {2})", failsHere, from, target));
					failsHere = 0;
				}
				Vector3 p = pts[Mathf.Min(target, pts.Count - 1)];
				Vector3 d = (pts[Mathf.Min(target + 1, pts.Count - 1)] - pts[Mathf.Max(target - 1, 0)]).normalized;
				car.Teleport(Ground(world, p) - FloatingOrigin.WorldOffset + Vector3.up * 1.2f, Quaternion.LookRotation(d == Vector3.zero ? Vector3.forward : d).eulerAngles.y);
				prev = p; stuckTime = 0f; backups = 0; myLane = -1;
				Log(string.Format("{0} at {1:0.0} km ({2}), put back on the road", fell ? "fell through the ground" : "stuck", driven / 1000f, labels != null ? labels.Commune : ""));
				Log("   why: " + why);
			}
			// nothing may stop the game during a test drive (before, Cmd+Tab opened the map and froze a 17-minute drive)
			if (Time.timeScale == 0f)
			{
				paused++;
				Log(string.Format("the game was stopped at {0:0.0} km (map {1}, sky view {2}, pause menu {3}, settings {4}): resumed", driven / 1000f,
					BigMap.Instance != null && BigMap.Instance.IsOpen, CityView.IsOpenNow, PauseMenu.IsOpenNow, GombeMenu.IsOpenNow));
				if (BigMap.Instance != null && BigMap.Instance.IsOpen) BigMap.Instance.Close();
				if (CityView.IsOpenNow) CityView.Instance.Close();
				if (PauseMenu.IsOpenNow) PauseMenu.Instance.Close();
				if (GombeMenu.IsOpenNow) GombeMenu.Instance.Close();
				Time.timeScale = 1f; AudioListener.pause = false;
			}
			// the player must stay in the car (streaming and labels follow the player when on foot)
			if (!bp.InCar)
			{
				outOfCar++;
				Log(string.Format("player was out of the car at {0:0.0} km: put back in", driven / 1000f));
				bp.player.Teleport(car.transform.position - car.transform.right * 2.5f, car.transform.eulerAngles.y);
				bp.ToggleCar();
			}
			if (MetaHumanCast.Instance != null && frames % 1800 == 900)   // about every 30 s
			{
				bool good; string c = MetaHumanCast.Instance.CheckCrowd(out good);
				crowdChecks++; if (!good) { crowdBad++; Log("crowd check FAILED: " + c); } else crowdLast = c;
			}
			if (life != null && frames % 30 == 0)
			{
				trafficN++; carsSum += life.CarCount; movingSum += life.MovingCars; peopleSum += life.PeopleCount; walkingSum += life.WalkingPeople; speedSum += life.AverageCarSpeed;
			}
			if (lean != null) { float a = Mathf.Abs(lean.Angle); maxLean = Mathf.Max(maxLean, a); if (car.Speed > 3f) { leanSum += a; leanN++; } }
			if (labels != null) { if (labels.Commune != "") communes.Add(labels.Commune); if (labels.Street != "") streets.Add(labels.Street); }
			if ((showcase || vk != "") && now - lastShot > (showcase ? 45f : 20f) && shots < (showcase ? 80 : 12))   // pictures of the boards along the way
			{
				lastShot = now; shots++;
				ScreenCapture.CaptureScreenshot(Path.Combine(folder, string.Format(showcase ? "showcase_{0:00}.png" : "vehicle_" + vk + "_{0:00}.png", shots)));
			}
			// V20p: frame cost counters (render counters work in normal builds)
			if (costRec == null)
			{
				costRec = new List<Unity.Profiling.ProfilerRecorder>();
				foreach (string cn in costNames) costRec.Add(Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, cn));
				costSum = new double[costNames.Length];
			}
			for (int ci = 0; ci < costRec.Count; ci++) if (costRec[ci].Valid) costSum[ci] += costRec[ci].LastValue;
			float fms = Time.unscaledDeltaTime * 1000f;
			costFrames++; costMs += fms; if (fms > 33.4f) costSlow++; if (fms > costWorst) costWorst = fms;
			if (now - beat > 30f)
			{
				var cb = new System.Text.StringBuilder();
				cb.AppendFormat(CultureInfo.InvariantCulture, "cost: frame {0:0.0} ms average, {1} of {2} frames over 33 ms, worst {3:0} ms; ", costMs / Mathf.Max(1, costFrames), costSlow, costFrames, costWorst);
				cb.Append(PerfClock.Report(costFrames));
				for (int ci = 0; ci < costRec.Count; ci++) if (costRec[ci].Valid) cb.AppendFormat(CultureInfo.InvariantCulture, "; {0} {1:0}", costNames[ci], costSum[ci] / Mathf.Max(1, costFrames));
				Log(cb.ToString());
				if (++costBeats % 3 == 1) Log("triangles in view: " + TriangleBreakdown());
				costFrames = 0; costMs = 0; costSlow = 0; costWorst = 0; for (int ci = 0; ci < costSum.Length; ci++) costSum[ci] = 0;
				Vector3 pr = bp.player.transform.position + FloatingOrigin.WorldOffset;
				Log(string.Format(CultureInfo.InvariantCulture, "heartbeat {0:0.0} km, {1:0} km/h, {2:0} fps (last 30 s), {3} / {4}; car at ({5:0}, {6:0.0}, {7:0}) ground {8:0.0} tile {9}; in car {10}, player {11:0} m from the car; route point {12}/{13}",
					driven / 1000f, car.Speed * 3.6f, (frames - beatFrames) / (now - beat), labels != null ? labels.Street : "", labels != null ? labels.Commune : "",
					cur.x, cur.y, cur.z, ground, t != null ? "yes" : InsideGombe(cur) ? "Gombe" : "NONE", bp.InCar, Flat(pr - cur).magnitude, target, pts.Count)
					+ (HouseKit.Instance != null ? "; houses: " + HouseKit.Instance.Report() + "; streets " + (GombeLife.Instance != null ? GombeLife.Instance.StreetTiles + " tiles, " + GombeLife.Instance.Lanes + " lanes, " + GombeLife.Instance.MovingCars + " cars moving, " + GombeLife.Instance.WalkingPeople + " walking, " + GombeLife.Instance.Unjammed + " cars taken away out of sight, " + GombeLife.Instance.PulledAside + " pulled aside, " + GombeLife.Instance.GaveWay + " gave way, " + GombeLife.Instance.Rerouted + " took another street, " + GombeLife.Instance.BackedUp + " backed up, " + GombeLife.Instance.Horns + " horns, " + GombeLife.Instance.Pickups + " got in a taxi or minibus, " + GombeLife.Instance.DropOffs + " got off a minibus, " + GombeLife.Instance.StopsMissed + " stops given up, " + GombeLife.Instance.Overlapping() + " overlapping now, " + GombeLife.Instance.Refused + " moves refused" : "-") + "; streamed buildings skipped in Gombe " + WorldMesher.SkippedInGombe + "; lane aims " + laneAims + "; backed up " + backupsTotal + ", steered round " + obstacleSteers : ""));
				// V20p: the street life must live wherever there are lanes (the 2-hour run found it asleep outside Gombe)
				if (GombeLife.Instance != null)
				{
					lifeBeats++;
					bool on = GombeLife.Instance.enabled, lanes = GombeLife.Instance.LanesNear(cur - FloatingOrigin.WorldOffset, 150f);
					if (!on && lanes) { lifeAsleep++; Log("street life check FAILED here: asleep with lanes near"); }
					if (on && !InsideGombe(cur) && GombeLife.Instance.MovingCars > 0) lifeOutside++;
					GombeLife g2 = GombeLife.Instance; Log("long vehicles so far: " + g2.LongSamples + " samples, " + g2.LongLifted + " off the lane by over 30 cm, worst " + g2.LongLiftMax.ToString("0.00", CultureInfo.InvariantCulture) + " m, back axle off at most " + g2.LongSwingMax.ToString("0.00", CultureInfo.InvariantCulture) + " m");
				}
				beat = now; beatFrames = frames;
			}
		}
		car.testThrottle = 0; car.testSteer = 0; car.testBrake = true;
		float secs = Time.realtimeSinceStartup - t0;
		times.Sort();
		int k1 = Mathf.Max(1, times.Count / 100); double s1 = 0; for (int i = times.Count - k1; i < times.Count; i++) s1 += times[i];
		Log(string.Format(CultureInfo.InvariantCulture, "traffic waits: {0} ({1:0} s in all, longest {2:0} s), deadlocks {3}; autopilot {4}", waits, waitTotal, waitLongest, deadlocks, follow ? "keeps its distance" : "old"));
		Log(string.Format(CultureInfo.InvariantCulture, "DRIVEN {0:0.0} km in {1:0} min ({2:0} km/h average): {3:0} fps average, 1% low {4:0}, longest frame {5:0} ms; stuck {6}, fell through {7}, holes {8}, origin moves {9}; peak memory {10} MB",
			driven / 1000f, secs / 60f, driven / secs * 3.6f, frames / secs, k1 / s1, worst * 1000f, stuck, falls, holes, FloatingOrigin.Instance != null ? FloatingOrigin.Instance.Shifts : 0, peak >> 20));
		Log("narrow streets driven slowly in the middle: " + narrowFrames + " frames");
		Log("player found out of the car (and put back): " + outOfCar);
		Log("game stopped by a menu during the drive (and resumed): " + paused);
		if (lifeBeats > 0) Log("street life check " + (lifeAsleep == 0 ? "OK" : "FAILED") + ": asleep with lanes near in " + lifeAsleep + " of " + lifeBeats + " heartbeats; cars moving outside Gombe in " + lifeOutside);
		{ GombeLife gl = GombeLife.Instance; if (gl != null) Log("long vehicles " + (GombeLife.OneAxle ? "one axle (old)" : "two axles") + ": " + gl.LongSamples + " samples, body end off the lane by over 30 cm in " + gl.LongLifted + " (" + (gl.LongSamples > 0 ? (100f * gl.LongLifted / gl.LongSamples).ToString("0.0") : "0") + "%), worst " + gl.LongLiftMax.ToString("0.00") + " m; back axle off the lane at most " + gl.LongSwingMax.ToString("0.00") + " m"); }
		Log("crowd check " + (crowdBad == 0 ? "OK" : "FAILED") + " (" + crowdChecks + " checks, " + crowdBad + " bad): " + crowdLast);
		if (trafficN > 0) Log(string.Format(CultureInfo.InvariantCulture, "traffic (Gombe, averaged over the drive): {0:0} cars, {1:0}% moving, average car speed {2:0.0} km/h; {3:0} people, {4:0}% walking; police {5}",
			carsSum / trafficN, 100 * movingSum / Math.Max(1, carsSum), speedSum / trafficN * 3.6, peopleSum / trafficN, 100 * walkingSum / Math.Max(1, peopleSum), life != null ? life.PoliceCount : 0));
		if (lean != null) Log(string.Format(CultureInfo.InvariantCulture, "moto lean: max {0:0.0} deg, average while moving {1:0.0} deg, rider shown {2}", maxLean, leanN > 0 ? leanSum / leanN : 0, lean.rider != null && lean.rider.activeSelf));
		if (car.body != null) Log(string.Format(CultureInfo.InvariantCulture, "road: {0:0.0} km paved, {1:0.0} km dirt, {2:0.0} km off the road; steepest {3:0} %; most sideways slide {4:0.0} m/s, sliding faster than 1 m/s for {5:0.0} s; wheels in the air {6:0.0} s", onPaved / 1000f, onDirt / 1000f, offRoad / 1000f, maxGrade * 100f, maxSlide, slideTime, airTime));
		Log(string.Format(CultureInfo.InvariantCulture, "dirt look: {0} dust or mud puffs, wet {1:0.00} ({2}), deepest pothole under a wheel {3:0.00} m", RoadDust.Emitted, Weather.Wet, Weather.Instance != null && Weather.Instance.raining ? "raining" : "dry", maxHole));
		if (AdSystem.Instance != null) { bool tOk; string tr = AdSystem.Instance.CheckTraffic(out tOk); Log("traffic ads " + (tOk ? "OK: " : "FAILED: ") + tr); }
		if (vk != "")
		{
			if (AdSystem.Instance != null) { bool aOk; string ar = AdSystem.Instance.CheckVehicle(car.gameObject, VehicleFactory.AdFaces(kind, 240), out aOk); Log("vehicle ads " + (aOk ? "OK: " : "FAILED: ") + ar); }
			// the vehicle's ad faces (bus sides, taxi roof sign, delivery box): how many, and how many show a picture
			int faces = 0, dressed = 0;
			foreach (Renderer r in car.GetComponentsInChildren<Renderer>(true)) if (r.name == "Ad Slot Face") { faces++; if (r.enabled) dressed++; }
			Log("vehicle ads: " + faces + " faces on this vehicle, " + dressed + " showing a picture; panels in the city " + AdSystem.PanelCount + (AdSystem.Instance != null ? ", vehicle campaign " + (AdSystem.Instance.VehicleCampaign ?? AdSystem.Instance.Campaign + " (same as boards)") : ", ad system off"));
			// get out, then back in (the player's own enter/exit)
			car.testBrake = true;
			float until = Time.realtimeSinceStartup + 6f;
			while (Mathf.Abs(car.Speed) > 0.3f && Time.realtimeSinceStartup < until) yield return null;
			bp.ToggleCar();
			yield return new WaitForSeconds(1.5f);
			bool outOk = !bp.InCar && bp.player.gameObject.activeSelf;
			float gap = Flat(bp.player.transform.position - car.transform.position).magnitude;
			bp.ToggleCar();
			yield return new WaitForSeconds(1.0f);
			bool inOk = bp.InCar && bp.car == car;
			Log(string.Format(CultureInfo.InvariantCulture, "enter/exit {0}: got out {1} (player {2:0.0} m from the vehicle), got back in {3}", kind, outOk ? "OK" : "FAILED", gap, inOk ? "OK" : "FAILED"));
		}
		Log("communes passed (" + communes.Count + "): " + string.Join(", ", communes));
		Log("named streets passed: " + streets.Count);
		Log("world: " + world.Report());
		File.WriteAllText(Path.Combine(folder, showcase ? "showcase_drive.txt" : "drive_report.txt"), text.ToString());
		if (AdSystem.Instance != null) { AdSystem.Instance.WriteReport(); shownReport = AdSystem.Instance.Report(); }
		if (showcase && !quitWhenDone) yield break;   // the report stays on screen
		Finished = true;
		if (quitWhenDone) Application.Quit();
	}

	// Version 19c: each vehicle on the empty airport runway: pulling away, stopping, turning, and no sliding like on ice.
	// The limits are what is normal for the class of vehicle (dry asphalt), wide enough for old Kinshasa vehicles.
	// V20 step 4: pictures of the buildings along the route (Gombe first), the same cameras every run, so the old wall
	// shader and the facade shader can be compared: a street view ahead, a view up at the buildings beside, and one from above.
	// V20 step 4: one place in several communes (near the middle of each), from above and from a roof, to compare their looks
	IEnumerator CommuneShots(KinshasaWorld world, BenchmarkPlay bp, string folder)
	{
		string tag = Arg("-shotTag", "now");
		var cam = new GameObject("Shot Camera").AddComponent<Camera>(); cam.fieldOfView = 60f; cam.nearClipPlane = 0.2f; cam.farClipPlane = 1500f;
		cam.enabled = false;
		var data = cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); data.renderPostProcessing = true;
		Camera main = Camera.main;
		if (main != null) { cam.clearFlags = main.clearFlags; cam.backgroundColor = main.backgroundColor; }
		var places = new (string name, float x, float z)[] {
			("Kalamu", 1792, -5888), ("Bandalungwa", -2816, -5888), ("Ngaliema", -3328, -6400), ("Mont Ngafula", -4864, -16640),
			("Limete", 5888, -5376), ("Matete", 3840, -9984), ("Masina", 7424, -7936), ("Kimbanseke", 10496, -12544) };
		HouseKit.ViewOverride = cam;
		for (int k = 0; k < places.Length; k++)
		{
			Vector3 p = new Vector3(places[k].x, 0, places[k].z);
			bp.player.Teleport(Ground(world, p) - FloatingOrigin.WorldOffset + Vector3.up * 2f, 0f);
			float wait = Time.realtimeSinceStartup + 50f;
			yield return new WaitForSeconds(2f);
			while (!world.Settled && Time.realtimeSinceStartup < wait) yield return null;
			yield return new WaitForSeconds(4f);
			Vector3 g = Ground(world, p) - FloatingOrigin.WorldOffset;
			Log("commune picture " + k + ": " + places[k].name + ", look '" + CommuneLooks.StyleNameAt(new Vector2(p.x, p.z)) + "', ground " + g.y.ToString("0") + " m");
			// street level: stand on the nearest real road (not a highway) and look along it
			Vector3 sEye = g + Vector3.up * 1.7f, sDir = Vector3.forward;
			WorldTile wt = world.TileAt(p);
			if (wt != null)
			{
				float best = float.MaxValue; Vector3 org = new Vector3(wt.ix * wt.size, 0, wt.iz * wt.size);
				foreach (WorldTile.Road rd in wt.roads)
				{
					if (rd.cls <= 1 || rd.cls >= 9 || rd.pts.Length < 2) continue;
					for (int q = 0; q + 1 < rd.pts.Length; q++)
					{
						Vector3 a = org + new Vector3(rd.pts[q].x, 0, rd.pts[q].y), b2 = org + new Vector3(rd.pts[q + 1].x, 0, rd.pts[q + 1].y);
						if ((b2 - a).magnitude < 12f) continue;
						Vector3 mid = (a + b2) * 0.5f; float dd = Flat(mid - p).sqrMagnitude;
						if (dd < best) { best = dd; sEye = Ground(world, mid) - FloatingOrigin.WorldOffset + Vector3.up * 1.7f - (b2 - a).normalized * 6f; sDir = (b2 - a).normalized; }
					}
				}
			}
			var views = new (string name, Vector3 eye, Vector3 look)[] {
				("above", g + new Vector3(-60f, 70f, -60f), g + new Vector3(40f, 0f, 40f)),
				("low", g + new Vector3(-25f, 14f, 0f), g + new Vector3(60f, 4f, 20f)),
				("street", sEye, sEye + sDir * 60f + Vector3.up * 2.5f) };
			foreach (var v in views)
			{
				cam.transform.SetPositionAndRotation(v.eye, Quaternion.LookRotation(v.look - v.eye));
				yield return null; yield return null; yield return new WaitForEndOfFrame();   // (the house kit picks and queues its houses for this camera)
				var rt = new RenderTexture(1920, 1080, 24); cam.targetTexture = rt; cam.Render();
				RenderTexture.active = rt; var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
				RenderTexture.active = null; cam.targetTexture = null;
				File.WriteAllBytes(Path.Combine(folder, "commune_" + k + "_" + v.name + "_" + tag + ".png"), tex.EncodeToPNG()); Destroy(tex); rt.Release();
				if (v.name == "street")
				{
					// what the walls in view are painted with (sampled across the picture), to check the commune's mix
					var seen = new Dictionary<string, int>();
					for (int sx = 1; sx < 12; sx++) for (int sy = 2; sy < 8; sy++)
					{
						RaycastHit hit;
						if (!Physics.Raycast(cam.ViewportPointToRay(new Vector3(sx / 12f, sy / 10f, 0)), out hit, 400f)) continue;
						var mc = hit.collider as MeshCollider; var mr = hit.collider.GetComponent<MeshRenderer>();
						string nm = hit.collider.name;
						if (mc != null && mc.sharedMesh != null && mr != null && hit.triangleIndex >= 0)
							for (int sm = 0; sm < mc.sharedMesh.subMeshCount; sm++)
							{
								var d = mc.sharedMesh.GetSubMesh(sm);
								if (hit.triangleIndex * 3 >= d.indexStart && hit.triangleIndex * 3 < d.indexStart + d.indexCount) { nm += "/" + (sm < mr.sharedMaterials.Length ? mr.sharedMaterials[sm].name : "?"); break; }
							}
						int nn; seen.TryGetValue(nm, out nn); seen[nm] = nn + 1;
					}
					var parts = new List<string>(); foreach (var kv in seen) parts.Add(kv.Key + " " + kv.Value);
					Log("  walls seen: " + string.Join(", ", parts));
				}
			}
		}
	}

	IEnumerator ArchShots(KinshasaWorld world, BenchmarkPlay bp, List<Vector3> pts, string folder)
	{
		string tag = Arg("-shotTag", "now");
		var cam = new GameObject("Shot Camera").AddComponent<Camera>(); cam.fieldOfView = 60f; cam.nearClipPlane = 0.2f; cam.farClipPlane = 1500f;
		cam.enabled = false;
		var data = cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); data.renderPostProcessing = true;
		Camera main = Camera.main;
		if (main != null) { cam.clearFlags = main.clearFlags; cam.backgroundColor = main.backgroundColor; }
		int[] at = { 2, 12, 24, 40 };
		for (int k = 0; k < at.Length; k++)
		{
			int i = Mathf.Min(at[k], pts.Count - 2);
			Vector3 p = pts[i], dir = Flat(pts[i + 1] - pts[i]).normalized, right = new Vector3(dir.z, 0, -dir.x);
			bp.player.Teleport(Ground(world, p) - FloatingOrigin.WorldOffset + Vector3.up * 2f, 0f);
			float wait = Time.realtimeSinceStartup + 40f;
			yield return new WaitForSeconds(2f);
			while (!world.Settled && Time.realtimeSinceStartup < wait) yield return null;
			yield return new WaitForSeconds(3f);
			Vector3 g = Ground(world, p) - FloatingOrigin.WorldOffset;
			var views = new (string name, Vector3 eye, Vector3 look)[] {
				("street", g + Vector3.up * 1.7f - dir * 4f, g + Vector3.up * 4f + dir * 60f),
				("side", g + Vector3.up * 1.6f - right * 3f, g + Vector3.up * 14f + right * 30f + dir * 10f),
				("above", g + Vector3.up * 45f - dir * 70f - right * 30f, g + dir * 40f) };
			foreach (var v in views)
			{
				cam.transform.SetPositionAndRotation(v.eye, Quaternion.LookRotation(v.look - v.eye));
				var rt = new RenderTexture(1920, 1080, 24); cam.targetTexture = rt; cam.Render();
				RenderTexture.active = rt; var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
				RenderTexture.active = null; cam.targetTexture = null;
				string file = Path.Combine(folder, "arch_" + k + "_" + v.name + "_" + tag + ".png");
				File.WriteAllBytes(file, tex.EncodeToPNG()); Destroy(tex); rt.Release();
				yield return null;
			}
			if (k == at.Length - 1)
			{
				// the four Gombe towers nearest to you: from the street (canopy, balconies) and from above (the roof)
				Vector3 me = bp.player.transform.position;
				var near = new List<(Vector3 c, float h)>();
				foreach (var pl in TowerDress.Placed) if (pl.tr != null) near.Add((pl.tr.TransformPoint(pl.local), pl.height));
				near.Sort((x, y) => (x.c - me).sqrMagnitude.CompareTo((y.c - me).sqrMagnitude));
				Log("Gombe towers placed: " + TowerDress.Placed.Count + ", loaded now: " + near.Count);
				for (int j = 0; j < Mathf.Min(4, near.Count); j++)
				{
					Vector3 c = near[j].c; float h = near[j].h;
					Vector3 away = Flat(me - c).sqrMagnitude > 1f ? Flat(me - c).normalized : Vector3.forward;
					Vector3 side = new Vector3(away.z, 0, -away.x);
					var tv = new (string n, Vector3 eye, Vector3 look)[] {
						("street", c + away * 38f + side * 12f + Vector3.up * 1.7f, c + Vector3.up * (h * 0.45f)),
						("roof", c + away * 30f + side * 18f + Vector3.up * (h + 22f), c + Vector3.up * h) };
					foreach (var q in tv)
					{
						cam.transform.SetPositionAndRotation(q.eye, Quaternion.LookRotation(q.look - q.eye));
						yield return null;
						var rt = new RenderTexture(1920, 1080, 24); cam.targetTexture = rt; cam.Render();
						RenderTexture.active = rt; var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
						RenderTexture.active = null; cam.targetTexture = null;
						File.WriteAllBytes(Path.Combine(folder, "tower_" + j + "_" + q.n + "_" + tag + ".png"), tex.EncodeToPNG()); Destroy(tex); rt.Release();
					}
					Log("tower close-up " + j + ": " + h.ToString("0") + " m tall, " + (c - me).magnitude.ToString("0") + " m from you");
				}
			}
			Log("architecture pictures at route point " + i + " (" + (labelsNear(world, p)) + "); towers dressed so far: " + TowerDress.Towers + " in Gombe (" + TowerDress.Meshes + " meshes), " + TowerDress.WorldTowers + " in the streamed city, " + TowerDress.MidRise + " smaller blocks; sides open " + TowerDress.SidesOpen + ", blocked " + TowerDress.SidesBlocked + " (last tile " + TowerDress.LastMs.ToString("0.0") + " ms)");
		}
	}
	static string labelsNear(KinshasaWorld w, Vector3 p) { return KinshasaWorld.Region() + " " + p.x.ToString("0") + "," + p.z.ToString("0"); }

	// V20 step 3: pictures of Kinshasa's own vehicles in the real game (lighting, streets): minibus, midibus, city bus, wewa,
	// parked along the start of the route, from two cameras. Run once with -oldVehicles for the "before" pictures.
	IEnumerator VehicleShots(KinshasaWorld world, List<Vector3> pts, string folder)
	{
		int i0 = Mathf.Min(6, pts.Count - 2);
		Vector3 at = pts[i0], dir = Flat(pts[i0 + 1] - pts[i0]).normalized, right = new Vector3(dir.z, 0, -dir.x);
		VehicleFactory.Kind[] kinds = { VehicleFactory.Kind.EspritDeMort, VehicleFactory.Kind.MidibusVie, VehicleFactory.Kind.CityBus, VehicleFactory.Kind.Wewa, VehicleFactory.Kind.EspritDeMort };
		float along = 0f; var made = new List<GameObject>();
		for (int i = 0; i < kinds.Length; i++)
		{
			float len = VehicleFactory.SpecOf(kinds[i]).len;
			Vector3 p = at + dir * (along + len * 0.5f) + right * 1.8f;
			CarController cc = VehicleFactory.Build(kinds[i], Ground(world, p) - FloatingOrigin.WorldOffset, Quaternion.LookRotation(dir).eulerAngles.y, 300 + i * 7);
			Rigidbody rb = cc.GetComponent<Rigidbody>(); if (rb != null) rb.isKinematic = true;
			cc.enabled = false; made.Add(cc.gameObject);
			along += len + 2.5f;
		}
		yield return new WaitForSeconds(1.5f);
		string tag = VehicleFactory.UseKit ? "after" : "before";
		var cam = new GameObject("Shot Camera").AddComponent<Camera>(); cam.fieldOfView = 50f; cam.nearClipPlane = 0.2f; cam.farClipPlane = 900f;
		var shots = new (string name, Vector3 eye, Vector3 look)[] {
			("vehicles_3q", at + dir * (along + 6f) + right * 9f + Vector3.up * 2.2f, at + dir * (along * 0.45f) + right * 1.8f + Vector3.up * 1.2f),
			("vehicles_side", at + dir * (along * 0.5f) + right * 13f + Vector3.up * 1.7f, at + dir * (along * 0.5f) + right * 1.8f + Vector3.up * 1.3f) };
		foreach (var sh in shots)
		{
			Vector3 eye = Ground(world, sh.eye) - FloatingOrigin.WorldOffset + Vector3.up * (sh.eye.y - at.y);
			Vector3 look = Ground(world, sh.look) - FloatingOrigin.WorldOffset + Vector3.up * 1.2f;
			cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
			var rt = new RenderTexture(1920, 1080, 24); cam.targetTexture = rt; cam.Render();
			RenderTexture.active = rt; var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
			RenderTexture.active = null; cam.targetTexture = null;
			string file = Path.Combine(folder, sh.name + "_" + tag + ".png");
			File.WriteAllBytes(file, tex.EncodeToPNG()); Destroy(tex); rt.Release();
			Log("vehicle picture " + file);
			yield return null;
		}
		foreach (GameObject g in made) Destroy(g);
	}

	IEnumerator HandlingTest(KinshasaWorld world, BenchmarkPlay bp, List<Vector3> pts, string folder)
	{
		int failed = 0;
		void Check(string what, float v, float lo, float hi, string unit)
		{
			bool ok = v >= lo && v <= hi; if (!ok) failed++;
			Log(string.Format(CultureInfo.InvariantCulture, "handling {0} {1}: {2:0.00} {3} (normal {4:0.0#} to {5:0.0#})", ok ? "OK" : "FAILED", what, v, unit, lo, hi));
		}
		Vector3 dir = Flat(pts[1] - pts[0]).normalized; float yaw0 = Quaternion.LookRotation(dir).eulerAngles.y;
		foreach (VehicleFactory.Kind k in VehicleFactory.All)
		{
			//                        0-50 km/h s   50-0 m      turning circle m  grip g          body lean deg
			float[] n = k == VehicleFactory.Kind.TaxiJaune ? new[] { 3.5f, 8f, 11f, 19f, 9f, 11.5f, 0.45f, 0.8f, 1f, 5.5f } : k == VehicleFactory.Kind.EspritDeMort ? new[] { 6f, 14f, 15f, 25f, 11f, 14f, 0.35f, 0.6f, 1.5f, 7f }
				: k == VehicleFactory.Kind.MidibusVie ? new[] { 8f, 17f, 15f, 25f, 14f, 18f, 0.3f, 0.52f, 1.5f, 7f } : k == VehicleFactory.Kind.Wewa ? new[] { 3f, 8f, 12f, 22f, 3.5f, 6.5f, 0.45f, 0.85f, 20f, 42f } : new[] { 10f, 22f, 16f, 28f, 20f, 25f, 0.25f, 0.46f, 1.2f, 7f };
			Vector3 at = Ground(world, pts[0] + dir * 60f) - FloatingOrigin.WorldOffset;
			CarController car = VehicleFactory.Build(k, at + Vector3.up * 0.6f, yaw0, 240);
			bp.car = car; bp.player.Teleport(at - car.transform.right * 3f + Vector3.up, yaw0);
			yield return new WaitForFixedUpdate();
			if (bp.InCar) { Log("handling: still in a vehicle before " + k + " (getting out first)"); bp.ToggleCar(); yield return new WaitForSeconds(1f); bp.car = car; }
			for (int attempt = 0; attempt < 3 && !bp.InCar; attempt++)
			{
				bp.player.Teleport(car.transform.position - car.transform.right * 3f + Vector3.up * 0.5f, yaw0); yield return new WaitForFixedUpdate();
				float gap = Vector3.Distance(bp.player.transform.position, car.transform.position);
				bp.ToggleCar(); yield return new WaitForSeconds(2f);
				if (!bp.InCar) Log(string.Format(CultureInfo.InvariantCulture, "handling: try {0} to get into the {1} failed (player {2:0.0} m from it, car at height {3:0.0} m, ground loaded {4})", attempt + 1, k, gap, car.transform.position.y, world.TileAt(car.transform.position + FloatingOrigin.WorldOffset) != null));
			}
			VehicleBody b = car.body; MotoLean ml = car.GetComponent<MotoLean>(); string name = k.ToString();
			if (!bp.InCar) { failed++; Log("handling FAILED " + name + ": could not get in"); UnityEngine.Object.Destroy(car.gameObject); yield return null; continue; }   // (no point timing a car nobody drives)
			// 0 to 50 km/h
			car.testThrottle = 1f; float t0 = Time.time; while (car.Speed < 13.9f && Time.time < t0 + 40f) yield return new WaitForFixedUpdate();
			Check(name + " 0-50 km/h", Time.time - t0, n[0], n[1], "s");
			// 50 to 0, with the nose dipping
			car.testThrottle = 0f; car.testBrake = true; Vector3 p0 = car.transform.position; float dip = 0f; t0 = Time.time;
			while (car.Speed > 0.05f && Time.time < t0 + 20f) { dip = Mathf.Max(dip, b.SwayPitch); yield return new WaitForFixedUpdate(); }
			Check(name + " 50-0 braking", Flat(car.transform.position - p0).magnitude, n[2], n[3], "m");
			Check(name + " nose dip when braking", dip, 0.8f, 6f, "degrees");
			// the smallest circle, at walking speed: the distance across after half a turn
			car.testBrake = false; car.testSteer = 1f; yield return new WaitForSeconds(1.5f);
			float turned = 0f, lastYaw = car.transform.eulerAngles.y; bool going = false; t0 = Time.time;
			while (turned < 180f && Time.time < t0 + 60f)
			{
				car.testThrottle = car.Speed < 1.8f ? 0.6f : 0f;
				yield return new WaitForFixedUpdate();
				if (!going && car.Speed > 1f) { going = true; p0 = car.transform.position; lastYaw = car.transform.eulerAngles.y; }
				if (going) { turned += Mathf.Abs(Mathf.DeltaAngle(lastYaw, car.transform.eulerAngles.y)); lastYaw = car.transform.eulerAngles.y; }
			}
			Check(name + " turning circle", Flat(car.transform.position - p0).magnitude, n[4], n[5], "m");
			// a hard bend at 40 km/h: the grip, the lean, and how long a slide lasts after a hit from the side
			car.testBrake = true; car.testSteer = 0f; car.testThrottle = 0f; yield return new WaitForSeconds(2f);
			car.testBrake = false; car.Teleport(Ground(world, pts[0] + dir * 200f) - FloatingOrigin.WorldOffset + Vector3.up * 0.5f, yaw0); yield return new WaitForSeconds(1f);
			car.testThrottle = 1f; t0 = Time.time; while (car.Speed < 11.1f && Time.time < t0 + 40f) yield return new WaitForFixedUpdate();
			float g = 0f, lean = 0f, slide = 0f; t0 = Time.time;
			while (Time.time < t0 + 2.5f) { car.testSteer = 1f; car.testThrottle = car.Speed < 11.1f ? 1f : 0f; g = Mathf.Max(g, Mathf.Abs(b.SideG)); lean = Mathf.Max(lean, ml != null ? Mathf.Abs(ml.Angle) : Mathf.Abs(b.SwayRoll)); slide = Mathf.Max(slide, Mathf.Abs(b.Slide)); yield return new WaitForFixedUpdate(); }
			Check(name + " grip in a 40 km/h bend", g, n[6], n[7], "g");
			Check(name + (ml != null ? " rider leans into the bend" : " body leans in the bend"), lean, n[8], n[9], "degrees");
			Check(name + " sideways slide in that bend", slide, 0f, 1f, "m/s");
			car.testSteer = 0f; car.testThrottle = 0f; yield return new WaitForSeconds(1.5f);
			car.GetComponent<Rigidbody>().AddForce(car.transform.right * 4f, ForceMode.VelocityChange); t0 = Time.time; yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
			while (Mathf.Abs(b.Slide) > 0.1f && Time.time < t0 + 6f) yield return new WaitForFixedUpdate();
			Check(name + " a 4 m/s sideways push stops after", Time.time - t0, 0.3f, 1.6f, "s");
			car.testBrake = true; yield return new WaitForSeconds(2f);
			ScreenCapture.CaptureScreenshot(Path.Combine(folder, "vehicle_" + name + "_handling.png")); yield return new WaitForSeconds(0.5f);
			bp.ToggleCar(); yield return new WaitForSeconds(1.5f);
			UnityEngine.Object.Destroy(car.gameObject); yield return null;
		}
		// the ads: every kind with ten different numbers, in two campaigns
		if (AdSystem.Instance == null) { failed++; Log("ad check FAILED: no ad system"); }
		else for (int round = 0; round < 2; round++)
		{
			List<GameObject> all = new List<GameObject>(); List<int> want = new List<int>(); List<string> names = new List<string>();
			Vector3 right = new Vector3(dir.z, 0, -dir.x); Vector3 eye = Flat(Camera.main.transform.position) + FloatingOrigin.WorldOffset;
			for (int i = 0; i < VehicleFactory.All.Length; i++)
				for (int s = 0; s < 10; s++)
				{
					Vector3 q = Ground(world, eye + dir * (12f + s * 14f) + right * ((i - 2) * 6f)) - FloatingOrigin.WorldOffset;
					CarController c = VehicleFactory.Build(VehicleFactory.All[i], q + Vector3.up * 0.1f, yaw0 + 90f, s); c.enabled = false; c.GetComponent<Rigidbody>().isKinematic = true;
					all.Add(c.gameObject); want.Add(VehicleFactory.AdFaces(VehicleFactory.All[i], s)); names.Add(VehicleFactory.All[i] + " " + s);
				}
			yield return new WaitForSeconds(12f);
			int good = 0;
			for (int i = 0; i < all.Count; i++) { bool ok; string r = AdSystem.Instance.CheckVehicle(all[i], want[i], out ok); if (ok) good++; if (!ok || want[i] > 0) Log("ad check " + (ok ? "OK " : "FAILED ") + names[i] + ": " + r); }
			if (good < all.Count) failed++;
			Log("ad check " + (good == all.Count ? "OK" : "FAILED") + ": " + good + " of " + all.Count + " vehicles right, campaign " + (AdSystem.Instance.VehicleCampaign ?? AdSystem.Instance.Campaign));
			ScreenCapture.CaptureScreenshot(Path.Combine(folder, "vehicle_ads_" + (round + 1) + ".png")); yield return new WaitForSeconds(0.5f);
			foreach (GameObject o in all) UnityEngine.Object.Destroy(o);
			yield return null; AdSystem.Instance.NextVehicleCampaign();
		}
		Log("HANDLING " + (failed == 0 ? "ALL OK" : failed + " FAILED"));
	}

	// Version 19: the Subtitles setting: the 7th settings row exists and each choice shows the right languages
	IEnumerator SubtitleProbe()
	{
		// (Version 19b: the menu the player really gets here, GombeMenu; the older PauseMenu exists only in the Main scene)
		GombeMenu menu = GombeMenu.Instance;
		if (menu == null) { Log("subtitles setting FAILED: no menu in this scene"); yield break; }
		string sdir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads/Tosakana_Files");
		bool shots = HasArg("-subtitleShots");
		float before = Time.timeScale;
		int keep = GameSettings.Subtitles;
		menu.Open();
		yield return null;
		bool ok = menu.IsOpen && Time.timeScale == 0f;
		UnityEngine.UI.Button next = null;
		foreach (UnityEngine.UI.Button b in menu.GetComponentsInChildren<UnityEngine.UI.Button>())
			if (b.name == "Button >" && b.transform.parent.name == "Row Subtitles") next = b;
		if (next == null) ok = false;
		StringBuilder r = new StringBuilder();
		HashSet<string> seen = new HashSet<string>();
		for (int i = 0; i < GameSettings.SubtitleNames.Length && next != null; i++)
		{
			next.onClick.Invoke();   // the same button the player clicks
			string shown = menu.ValueText(GombeMenu.SubtitleRow);
			seen.Add(shown);
			if (shown != GameSettings.SubtitleNames[GameSettings.Subtitles]) ok = false;
			GombeStory st = GombeStory.Instance;
			if (st != null && (st.lingalaText.gameObject.activeSelf != GameSettings.ShowLingala || st.frenchText.gameObject.activeSelf != GameSettings.ShowFrench || st.englishText.gameObject.activeSelf != GameSettings.ShowEnglish)) ok = false;
			r.Append(shown + " = " + ((GameSettings.ShowLingala ? "LN " : "") + (GameSettings.ShowFrench ? "FR " : "") + (GameSettings.ShowEnglish ? "EN" : "")).Trim() + "; ");
			if (shots) { yield return null; ScreenCapture.CaptureScreenshot(Path.Combine(sdir, "subtitles_" + i + ".png")); yield return null; yield return null; }
		}
		if (seen.Count != GameSettings.SubtitleNames.Length || GameSettings.Subtitles != keep) ok = false;
		GameSettings.Subtitles = keep;
		menu.Close();
		yield return null;
		if (menu.IsOpen || Time.timeScale != before) ok = false;
		Log("subtitles setting " + (ok ? "OK" : "FAILED") + " (" + seen.Count + " choices, story texts checked: " + (GombeStory.Instance != null) + "): " + r);
	}

	// Version 19: a film of the drive for videos (frames at a fixed 30 per second of game time, then tools/ops/frames2mp4)
	IEnumerator Film(string dir, float secs)
	{
		Directory.CreateDirectory(dir);
		Time.captureFramerate = 30;
		int n = 0, total = Mathf.RoundToInt(secs * 30f);
		while (n < total && !Finished)
		{
			yield return new WaitForEndOfFrame();
			Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
			File.WriteAllBytes(Path.Combine(dir, string.Format("f_{0:00000}.jpg", n)), tex.EncodeToJPG(88));
			Destroy(tex); n++;
		}
		Time.captureFramerate = 0;
		Log("film: " + n + " frames -> " + dir);
	}

	static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
	static float Mod(float a, float b) { return a - Mathf.Floor(a / b) * b; }

	static Vector3 Ground(KinshasaWorld w, Vector3 real)
	{
		WorldTile t = w.TileAt(real);
		real.y = InsideGombe(real) || t == null ? 0.1f : t.Height(Mod(real.x, t.size), Mod(real.z, t.size), w.YOffset);
		return real;
	}

	// What the car is touching or facing when it gets stuck or falls: where it is, the ground under it, and the
	// colliders around it (name / the object they belong to), so each case can be traced to its cause.
	static readonly Collider[] near = new Collider[24];
	static string Why(CarController car, Vector3 real, float ground, WorldTile t)
	{
		Transform ct = car.transform;
		StringBuilder w = new StringBuilder();
		w.AppendFormat(CultureInfo.InvariantCulture, "car at ({0:0.0}, {1:0.00}, {2:0.0}) heading {3:0}, speed {4:0.0} m/s, ground {5:0.00} ({6}), tilt {7:0} deg; touching: ",
			real.x, real.y, real.z, ct.eulerAngles.y, car.Speed, ground, t != null ? "streamed tile" : InsideGombe(real) ? "hand-built Gombe" : "NO TILE", Vector3.Angle(ct.up, Vector3.up));
		int n = Physics.OverlapBoxNonAlloc(ct.position + ct.forward * 1.5f + Vector3.up * 0.8f, new Vector3(1.4f, 1.2f, 3.2f), near, ct.rotation, ~0, QueryTriggerInteraction.Ignore);
		int shown = 0;
		for (int i = 0; i < n && shown < 8; i++)
		{
			Collider c = near[i];
			if (c.transform.IsChildOf(ct)) continue;
			Transform r = c.transform.root;
			w.AppendFormat("{0} [{1}{2}]; ", c.name, c.GetType().Name, r != c.transform ? " of " + r.name : "");
			shown++;
		}
		if (shown == 0) w.Append("nothing");
		// the ground right under the car, by ray
		bool any = false;
		foreach (RaycastHit h in Physics.RaycastAll(ct.position + Vector3.up * 3f, Vector3.down, 50f, ~0, QueryTriggerInteraction.Ignore))
		{
			if (h.collider.transform.IsChildOf(ct)) continue;   // (not the car itself)
			w.AppendFormat(CultureInfo.InvariantCulture, " | under the car: {0} at y {1:0.00}", h.collider.name, h.point.y + FloatingOrigin.WorldOffset.y);
			any = true;
		}
		if (!any) w.Append(" | under the car: NOTHING");
		return w.ToString();
	}

	float laneOffset = 2.2f, backUntil = -1f, backSteer; int backups, backupsTotal, obstacleSteers;
	int myLane = -1, laneAims; float myLaneDist, forwardTime;

	// distance to the first fixed thing (kerb, trunk, wall, pole) ahead; other vehicles and people are left to the traffic gap
	static float Feel(CarController car, Vector3 from, Vector3 dir, float reach)
	{
		foreach (RaycastHit h in Physics.SphereCastAll(from, 0.45f, dir, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
		{
			if (h.collider.transform.IsChildOf(car.transform) || h.rigidbody != null) continue;
			if (h.point.y < car.transform.position.y + 0.4f) continue;   // kerbs and steps: drive over them, never steer round them
			if (h.distance <= 0f) continue;
			if (Vector3.Dot(h.normal, Vector3.up) > 0.6f) continue;   // ground and gentle slopes
			reach = Mathf.Min(reach, h.distance);
		}
		return reach;
	}

	static bool InsideGombe(Vector3 real)
	{
		Vector3 sw = WorldFrame.ToWorld(-4.335, 15.255), ne = WorldFrame.ToWorld(-4.288, 15.340);
		return real.x > sw.x && real.x < ne.x && real.z > sw.z && real.z < ne.z;
	}

	static List<Vector3> LoadRoute(string dir, string name)
	{
		string f = Path.Combine(dir, "routes.json");
		if (!File.Exists(f)) return null;
		Match mm = Regex.Match(File.ReadAllText(f), "\"" + name + "\":\\s*\\[(\\[.*?\\])\\]");
		if (!mm.Success) return null;
		List<Vector3> pts = new List<Vector3>();
		foreach (Match p in Regex.Matches(mm.Groups[1].Value, "\\[(-?[0-9.]+),\\s*(-?[0-9.]+)\\]"))
			pts.Add(new Vector3(float.Parse(p.Groups[1].Value, CultureInfo.InvariantCulture), 0, float.Parse(p.Groups[2].Value, CultureInfo.InvariantCulture)));
		return pts;
	}

	GUIStyle title, body;
	void OnGUI()
	{
		if (!showcase) return;
		if (title == null)
		{
			title = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
			body = new GUIStyle(GUI.skin.box) { fontSize = 18, alignment = TextAnchor.UpperLeft, wordWrap = true, normal = { textColor = Color.white } };
		}
		string camp = AdSystem.Instance != null ? AdSystem.Instance.Campaign : "-";
		GUI.Label(new Rect(30, Screen.height - 120, Screen.width - 60, 40), "SPONSOR SHOWCASE  ·  campaign: " + camp, title);
		GUI.Label(new Rect(30, Screen.height - 78, Screen.width - 60, 30), "Publicité fictive · placeholder brands only  ·  F7 next campaign  ·  F8 impression report", body);
		if (shownReport != "") GUI.Box(new Rect(60, 60, Screen.width - 120, Screen.height - 220), shownReport, body);
	}
}
