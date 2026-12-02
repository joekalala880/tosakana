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
	public bool Finished { get; private set; }
	public bool quitWhenDone;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	static void FromCommandLine()
	{
		if (Application.isEditor || Array.IndexOf(Environment.GetCommandLineArgs(), "-tosakanaDrive") < 0) return;
		new GameObject("World Drive").AddComponent<WorldDriveTaker>().quitWhenDone = true;
	}

	static string Arg(string name, string fallback)
	{
		string[] a = Environment.GetCommandLineArgs();
		int i = Array.IndexOf(a, name);
		return i >= 0 && i + 1 < a.Length ? a[i + 1] : fallback;
	}

	readonly StringBuilder text = new StringBuilder();
	void Log(string s) { Debug.Log("TOSAKANA-WORLD-DRIVE " + s); text.AppendLine(s); }

	IEnumerator Start()
	{
		string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads/Tosakana_Files");
		Directory.CreateDirectory(folder);
		yield return null;
		KinshasaWorld world = KinshasaWorld.Instance;
		BenchmarkPlay bp = FindObjectOfType<BenchmarkPlay>();
		if (world == null || bp == null) { Log("no Kinshasa world"); Finished = true; yield break; }
		Application.runInBackground = true;
		string routeName = Arg("-driveRoute", "province");
		float km = float.Parse(Arg("-driveKm", "100"), CultureInfo.InvariantCulture);
		DayNight dn = FindObjectOfType<DayNight>();
		if (dn != null) dn.SetHour(10f);
		List<Vector3> pts = LoadRoute(Path.Combine(Application.streamingAssetsPath, "World", KinshasaWorld.Region()), routeName);
		if (pts == null) { Log("no route " + routeName); Finished = true; yield break; }
		Log(string.Format("region {0}, route {1} ({2} points), driving {3} km with the real car; {4}", KinshasaWorld.Region(), routeName, pts.Count, km, PerfFlags.Describe()));
		WorldLabels labels = world.GetComponent<WorldLabels>();

		// get into the car at the start of the route
		Vector3 start = pts[0], dir0 = (pts[1] - pts[0]).normalized;
		bp.player.Teleport(start - FloatingOrigin.WorldOffset + Vector3.up * 2f, 0f);
		float wait = Time.realtimeSinceStartup + 90f;
		while (!world.Settled && Time.realtimeSinceStartup < wait) yield return null;
		CarController car = bp.car;
		car.Teleport(Ground(world, start) - FloatingOrigin.WorldOffset + Vector3.up * 1.0f, Quaternion.LookRotation(dir0).eulerAngles.y);
		bp.player.Teleport(car.transform.position - car.transform.right * 2.5f, car.transform.eulerAngles.y);
		yield return null;
		bp.ToggleCar();
		yield return new WaitForSeconds(1.5f);

		int target = 1, stuck = 0, falls = 0, holes = 0, frames = 0, beatFrames = 0;
		float driven = 0, stuckTime = 0, last = Time.realtimeSinceStartup, t0 = last, beat = last, worst = 0;
		Vector3 prev = car.transform.position + FloatingOrigin.WorldOffset;
		HashSet<string> communes = new HashSet<string>(), streets = new HashSet<string>();
		List<float> times = new List<float>(200000);
		long peak = 0;
		while (driven < km * 1000f)
		{
			Vector3 real = car.transform.position + FloatingOrigin.WorldOffset;
			// the next point of the route at least a little ahead (look further ahead when going fast)
			float look = 12f + Mathf.Abs(car.Speed) * 0.9f;
			while (target < pts.Count - 1 && Flat(pts[target] - real).magnitude < look) target++;
			if (target >= pts.Count - 1 && Flat(pts[pts.Count - 1] - real).magnitude < 15f) { target = 1; }   // loop the route
			Vector3 to = Flat(pts[target] - real);
			float angle = Vector3.SignedAngle(Flat(car.transform.forward), to, Vector3.up);
			// slow down for bends: how much the road turns over the next 60 m
			float bend = 0f;
			for (int k = target; k < Mathf.Min(pts.Count - 1, target + 6); k++)
				bend = Mathf.Max(bend, Vector3.Angle(Flat(pts[k] - pts[k - 1]), Flat(pts[k + 1] - pts[k])));
			float want = Mathf.Lerp(30f, 9f, Mathf.Clamp01(Mathf.Max(bend, Mathf.Abs(angle)) / 70f));
			car.testSteer = Mathf.Clamp(angle / 25f, -1f, 1f);
			car.testThrottle = car.Speed < want ? 1f : 0f;
			car.testBrake = car.Speed > want + 4f;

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
			if (Mathf.Abs(car.Speed) < 1.5f) stuckTime += dt; else stuckTime = 0f;
			if (fell || stuckTime > 6f)
			{
				if (fell) falls++; else stuck++;
				Vector3 p = pts[Mathf.Min(target, pts.Count - 1)];
				Vector3 d = (pts[Mathf.Min(target + 1, pts.Count - 1)] - pts[Mathf.Max(target - 1, 0)]).normalized;
				car.Teleport(Ground(world, p) - FloatingOrigin.WorldOffset + Vector3.up * 1.2f, Quaternion.LookRotation(d == Vector3.zero ? Vector3.forward : d).eulerAngles.y);
				prev = p; stuckTime = 0f;
				Log(string.Format("{0} at {1:0.0} km ({2}), put back on the road", fell ? "fell through the ground" : "stuck", driven / 1000f, labels != null ? labels.Commune : ""));
			}
			if (labels != null) { if (labels.Commune != "") communes.Add(labels.Commune); if (labels.Street != "") streets.Add(labels.Street); }
			if (now - beat > 30f)
			{
				Log(string.Format("heartbeat {0:0.0} km, {1:0} km/h, {2:0} fps (last 30 s), {3} / {4}", driven / 1000f, car.Speed * 3.6f, (frames - beatFrames) / (now - beat), labels != null ? labels.Street : "", labels != null ? labels.Commune : ""));
				beat = now; beatFrames = frames;
			}
		}
		car.testThrottle = 0; car.testSteer = 0; car.testBrake = true;
		float secs = Time.realtimeSinceStartup - t0;
		times.Sort();
		int k1 = Mathf.Max(1, times.Count / 100); double s1 = 0; for (int i = times.Count - k1; i < times.Count; i++) s1 += times[i];
		Log(string.Format(CultureInfo.InvariantCulture, "DRIVEN {0:0.0} km in {1:0} min ({2:0} km/h average): {3:0} fps average, 1% low {4:0}, longest frame {5:0} ms; stuck {6}, fell through {7}, holes {8}, origin moves {9}; peak memory {10} MB",
			driven / 1000f, secs / 60f, driven / secs * 3.6f, frames / secs, k1 / s1, worst * 1000f, stuck, falls, holes, FloatingOrigin.Instance != null ? FloatingOrigin.Instance.Shifts : 0, peak >> 20));
		Log("communes passed (" + communes.Count + "): " + string.Join(", ", communes));
		Log("named streets passed: " + streets.Count);
		Log("world: " + world.Report());
		File.WriteAllText(Path.Combine(folder, "drive_report.txt"), text.ToString());
		Finished = true;
		if (quitWhenDone) Application.Quit();
	}

	static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
	static float Mod(float a, float b) { return a - Mathf.Floor(a / b) * b; }

	static Vector3 Ground(KinshasaWorld w, Vector3 real)
	{
		WorldTile t = w.TileAt(real);
		real.y = InsideGombe(real) || t == null ? 0.1f : t.Height(Mod(real.x, t.size), Mod(real.z, t.size), w.YOffset);
		return real;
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
}
