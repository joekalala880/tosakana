using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Profiling;
using Unity.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Version 18: the benchmark harness for the streamed Kinshasa world.
//  - frame check: C# world frame vs the Python pipeline (control points)
//  - drives along REAL roads (routes.json, shortest path on OpenStreetMap) at 120 km/h, the camera behind like a car
//  - each run: average FPS, 1 % and 0.1 % lows, frame-time percentiles, CPU main / render thread / GPU time,
//    memory, loading time, FPS per minute (heat throttling), holes (no ground under you), slow-frame causes
//  - several identical runs; results appended to Downloads/Tosakana_Files/benchmarks.jsonl and benchmarks.txt
// Built game:  -tosakanaWorld  [-benchRoute benchmark|loop] [-benchKm 15] [-benchRuns 3] [-benchMode uncapped|normal]
//              [-benchHour 10] [-benchLabel text] [-benchPictures 0|1]      (quits at the end)
public class WorldBenchmarkTaker : MonoBehaviour
{
	public bool Finished { get; private set; }
	public double FrameError { get; private set; } = -1;
	public int Holes { get; private set; }
	public bool quitWhenDone;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	static void FromCommandLine()
	{
		if (Application.isEditor || Array.IndexOf(Environment.GetCommandLineArgs(), "-tosakanaWorld") < 0) return;
		new GameObject("World Benchmark").AddComponent<WorldBenchmarkTaker>().quitWhenDone = true;
	}

	static string Arg(string name, string fallback)
	{
		string[] a = Environment.GetCommandLineArgs();
		int i = Array.IndexOf(a, name);
		return i >= 0 && i + 1 < a.Length ? a[i + 1] : fallback;
	}

	string folder;
	readonly StringBuilder text = new StringBuilder();
	void Log(string s) { Debug.Log("TOSAKANA-WORLD-BENCH " + s); text.AppendLine(s); }

	IEnumerator Start()
	{
		folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads/Tosakana_Files");
		Directory.CreateDirectory(folder);
		float launched = Time.realtimeSinceStartup;
		yield return null;
		KinshasaWorld world = KinshasaWorld.Instance;
		BenchmarkPlay bp = FindObjectOfType<BenchmarkPlay>();
		if (world == null || bp == null) { Log("no Kinshasa world in this scene"); Finished = true; yield break; }
		bool editor = Application.isEditor;
		string mode = Arg("-benchMode", "uncapped"), routeName = Arg("-benchRoute", "benchmark"), label = Arg("-benchLabel", "");
		int runs = int.Parse(Arg("-benchRuns", editor ? "1" : "3"));
		float km = float.Parse(Arg("-benchKm", editor ? "30" : "15"), CultureInfo.InvariantCulture);
		float hour = float.Parse(Arg("-benchHour", "10"), CultureInfo.InvariantCulture);
		bool pictures = Arg("-benchPictures", "1") == "1";
		DayNight dn = FindObjectOfType<DayNight>();
		DayNight.Hold = true; if (dn != null) dn.SetHour(hour);
		if (mode == "uncapped") { Application.runInBackground = true; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; }
		string settings = ApplyRenderSwitches();
		Log(string.Format("{0}, {1}x{2}, {3}, mode {4}, route {5} ({6} km x {7} runs), hour {8}, quality {9}, vsync {10}, {11}",
			editor ? "editor (checks loading only, not speed)" : "built game", Screen.width, Screen.height, SystemInfo.graphicsDeviceName, mode, routeName, km, runs, hour,
			QualitySettings.names[QualitySettings.GetQualityLevel()], QualitySettings.vSyncCount, label + " [" + PerfFlags.Describe() + "]" + settings));

		// 1. the frame: C# vs the pipeline
		string worldDir = Path.Combine(Application.streamingAssetsPath, "World", KinshasaWorld.Region());
		string m = File.ReadAllText(Path.Combine(worldDir, "manifest.json"));
		Match cp = Regex.Match(m, "\"controlPoints\":\\s*\\[(.*?)\\]\\]");
		double worst = 0; int n = 0;
		foreach (Match p in Regex.Matches(cp.Groups[1].Value + "]", "\\[([^\\[\\]]+)\\]"))
		{
			string[] v = p.Groups[1].Value.Split(',');
			double lat = double.Parse(v[0], CultureInfo.InvariantCulture), lon = double.Parse(v[1], CultureInfo.InvariantCulture);
			double x = double.Parse(v[2], CultureInfo.InvariantCulture), z = double.Parse(v[3], CultureInfo.InvariantCulture);
			WorldFrame.ToWorld(lat, lon, out double cx, out double cz);
			worst = Math.Max(worst, Math.Sqrt((cx - x) * (cx - x) + (cz - z) * (cz - z)));
			n++;
		}
		FrameError = worst;
		Log(string.Format("frame check: {0} control points, worst difference C# vs Python {1:0.000000} m", n, worst));

		// the route along real roads
		List<Vector3> pts = LoadRoute(worldDir, routeName);
		if (pts == null) { Log("no route " + routeName + " in routes.json"); Finished = true; yield break; }
		float total = 0; for (int i = 1; i < pts.Count; i++) total += Vector3.Distance(pts[i - 1], pts[i]);
		float drive = Mathf.Min(km * 1000f, total * 4f);
		float startAt = float.Parse(Arg("-benchStartKm", "0"), CultureInfo.InvariantCulture) * 1000f;
		bp.cameraOverride = true;
		Camera cam = Camera.main;

		for (int run = 1; run <= runs; run++)
		{
			// back to the start, and wait until the world around it is loaded (= loading time)
			Vector3 s0 = Along(pts, startAt, total, out Vector3 d0);
			bp.player.Teleport(s0 - FloatingOrigin.WorldOffset + Vector3.up * 2f, Quaternion.LookRotation(d0).eulerAngles.y);
			yield return null;
			float t0 = Time.realtimeSinceStartup, wait = t0 + 90f;
			while (!world.Settled && Time.realtimeSinceStartup < wait) yield return null;
			float loadSec = Time.realtimeSinceStartup - t0;
			if (run == 1) Log(string.Format("time from launch to a loaded world: {0:0.0} s", Time.realtimeSinceStartup - launched));

			List<float> times = new List<float>(60000), main = new List<float>(60000), render = new List<float>(60000), gpu = new List<float>(60000);
			List<float> perMinute = new List<float>();
			FrameTiming[] ft = new FrameTiming[1];
			long peakAlloc = 0, peakReserved = 0; int holes = 0, slowUpload = 0, slowCollider = 0, slowGc = 0, slow = 0;
			FreezeWatch.Begin();
			float dist = 0, y = 2f, start = Time.realtimeSinceStartup, last = start, minuteStart = start; int minuteFrames = 0;
			int gc0 = GC.CollectionCount(0), lastGc = gc0;
			float lastBeat = start;
			Vector3 camPos = Vector3.zero; bool camInit = false;
			float nextWait = 256f;
			List<KeyValuePair<float, string>> spikes = new List<KeyValuePair<float, string>>();
			// development builds: how long each part of Unity's frame takes (the main-thread breakdown)
			string[] counterNames = { "Visible Lights Count", "Draw Calls Count", "Batches Count", "SetPass Calls Count", "Shadow Casters Count", "Triangles Count", "Visible Skinned Meshes Count" };
			List<ProfilerRecorder> ctr = new List<ProfilerRecorder>(); List<double> ctrSum = new List<double>();
			foreach (string cn in counterNames) { ctr.Add(ProfilerRecorder.StartNew(ProfilerCategory.Render, cn)); ctrSum.Add(0); }
			string[] markerNames = { "PlayerLoop", "Update.ScriptRunBehaviourUpdate", "PreLateUpdate.ScriptRunBehaviourLateUpdate", "FixedUpdate.PhysicsFixedUpdate",
				"Physics.Simulate", "Physics.SyncTransforms", "PreLateUpdate.DirectorUpdateAnimationBegin", "PostLateUpdate.UpdateAllRenderers", "PostLateUpdate.UpdateAllSkinnedMeshes",
				"PostLateUpdate.FinishFrameRendering", "Inl_UniversalRenderPipeline.RenderSingleCameraInternal", "Inl_RenderCameraStack", "CullScriptable", "Inl_MainLightShadow", "Inl_DrawOpaqueObjects",
				"Gfx.WaitForPresentOnGfxThread", "Gfx.WaitForGfxCommandsFromMainThread", "Update.DirectorUpdate", "PreUpdate.AIUpdatePostScript", "GC.Collect", "Loading.UpdatePreloading", "Shader.CreateGPUProgram" };
			List<ProfilerRecorder> recs = new List<ProfilerRecorder>(); List<double> recSum = new List<double>(); List<string> recNames = new List<string>();
			if (Debug.isDebugBuild)
				foreach (string mk in markerNames)
				{
					ProfilerRecorder r = ProfilerRecorder.StartNew(ProfilerCategory.Internal, mk, 1);
					if (!r.Valid) { r.Dispose(); r = ProfilerRecorder.StartNew(ProfilerCategory.Render, mk, 1); }
					if (!r.Valid) { r.Dispose(); r = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, mk, 1); }
					recs.Add(r); recSum.Add(0); recNames.Add(mk);
				}
			while (dist < drive)
			{
				dist += editor ? 8f : 33.3f * Mathf.Min(Time.unscaledDeltaTime, 0.05f);
				if (editor && dist > nextWait) { nextWait += 256f; float w8 = Time.realtimeSinceStartup + 20f; while (!world.Settled && Time.realtimeSinceStartup < w8) yield return null; }
				Vector3 real = Along(pts, startAt + dist, total, out Vector3 dir);
				WorldTile t = world.TileAt(real);
				if (InsideGombe(real)) y = 0.1f;   // hand-built Gombe: flat ground at 0
				else if (t != null) y = t.Height(Mod(real.x, t.size), Mod(real.z, t.size), world.YOffset);
				else holes++;
				Vector3 scene = real - FloatingOrigin.WorldOffset;
				bp.player.Teleport(scene + Vector3.up * (y + 0.2f), Quaternion.LookRotation(dir).eulerAngles.y);
				// a chase camera that follows the road smoothly
				Vector3 want = scene + Vector3.up * (y + 2.6f) - dir * 7f;
				if (!camInit || (want - camPos).sqrMagnitude > 400f) { camPos = want; camInit = true; }
				camPos = Vector3.Lerp(camPos, want, 1f - Mathf.Exp(-6f * Mathf.Max(Time.unscaledDeltaTime, 0.001f)));
				cam.transform.SetPositionAndRotation(camPos, Quaternion.LookRotation(scene + Vector3.up * (y + 1.4f) + dir * 6f - camPos));
				yield return null;
				float now = Time.realtimeSinceStartup, dt = now - last; last = now;
				times.Add(dt);
				for (int ri = 0; ri < recs.Count; ri++) if (recs[ri].Valid) recSum[ri] += recs[ri].LastValue / 1e6;
				for (int ci = 0; ci < ctr.Count; ci++) if (ctr[ci].Valid) ctrSum[ci] += ctr[ci].LastValue;
				FrameTimingManager.CaptureFrameTimings();
				if (FrameTimingManager.GetLatestTimings(1, ft) > 0) { main.Add((float)ft[0].cpuMainThreadFrameTime); render.Add((float)ft[0].cpuRenderThreadFrameTime); gpu.Add((float)ft[0].gpuFrameTime); }
				int gc = GC.CollectionCount(0);
				int sceneOps = WorldStreamer.SceneOpsThisFrame; WorldStreamer.SceneOpsThisFrame = 0;
				if (dt > 0.0334f) { slow++; if (world.UploadsThisFrame > 0) slowUpload++; if (world.CollidersThisFrame > 0) slowCollider++; if (gc != lastGc) slowGc++; }
				if (dt > 0.1f)
					spikes.Add(new KeyValuePair<float, string>(dt, string.Format(CultureInfo.InvariantCulture,
						"{0:0} ms at {1:0.00} km: main {2:0.0} render {3:0.0} gpu {4:0.0} ms; plan {5:0.0} ms (unloads {6}, colliders dropped {7}); uploads {8}, colliders added {9}; Gombe scene ops {10}; GC {11}; origin shifts {12}",
						dt * 1000f, dist / 1000f, main.Count > 0 ? main[main.Count - 1] : 0, render.Count > 0 ? render[render.Count - 1] : 0, gpu.Count > 0 ? gpu[gpu.Count - 1] : 0,
						world.PlanMs, world.UnloadsThisFrame, world.DropsThisFrame, world.UploadsThisFrame, world.CollidersThisFrame, sceneOps, gc - lastGc, FloatingOrigin.Instance != null ? FloatingOrigin.Instance.Shifts : 0)));
				lastGc = gc;
				minuteFrames++;
				if (now - lastBeat >= 30f) { lastBeat = now; Debug.Log(string.Format("TOSAKANA-WORLD-BENCH heartbeat run {0}: {1:0.0} km, {2} frames", run, dist / 1000f, times.Count)); }
				if (now - minuteStart >= 60f) { perMinute.Add(minuteFrames / (now - minuteStart)); minuteStart = now; minuteFrames = 0; }
				if ((times.Count & 31) == 0) { peakAlloc = Math.Max(peakAlloc, Profiler.GetTotalAllocatedMemoryLong()); peakReserved = Math.Max(peakReserved, Profiler.GetTotalReservedMemoryLong()); }
			}
			float secs = Time.realtimeSinceStartup - start;
			Holes += holes;
			Report(run, runs, mode, routeName, label, hour, drive, secs, loadSec, times, main, render, gpu, perMinute, peakAlloc, peakReserved, holes, slow, slowUpload, slowCollider, slowGc, GC.CollectionCount(0) - gc0, world);
			if (recs.Count > 0)
			{
				List<string> parts = new List<string>();
				for (int ri = 0; ri < recs.Count; ri++)
				{
					if (recs[ri].Valid) parts.Add(string.Format(CultureInfo.InvariantCulture, "{0} {1:0.00}", recNames[ri], recSum[ri] / Mathf.Max(1, times.Count)));
					else parts.Add(recNames[ri] + " n/a");
					recs[ri].Dispose();
				}
				Log("  main-thread breakdown (ms per frame, development build): " + string.Join("; ", parts));
			}
			{
				List<string> cparts = new List<string>();
				for (int ci = 0; ci < ctr.Count; ci++) { cparts.Add(counterNames[ci] + " " + (ctr[ci].Valid ? (ctrSum[ci] / Mathf.Max(1, times.Count)).ToString("0") : "n/a")); ctr[ci].Dispose(); }
				Log("  render counters (average per frame): " + string.Join("; ", cparts));
			}
			spikes.Sort((a, b) => b.Key.CompareTo(a.Key));
			for (int i = 0; i < Mathf.Min(8, spikes.Count); i++) Log("  spike " + spikes[i].Value);
			if (run == 1 && pictures) StreetShot(world, cam, Along(pts, dist, total, out _), "100_world_street");
		}

		if (pictures)
		{
			yield return Picture(world, bp, cam, -4.3858, 15.4446, new Vector3(-250f, 60f, -250f), new Vector3(1f, -0.25f, 1f), false, "101_world_ndjili_airport");
			yield return Picture(world, bp, cam, -4.36, 15.36, new Vector3(-900f, 650f, -900f), new Vector3(1f, -0.62f, 1f), true, "102_world_city_from_sky");
			yield return Picture(world, bp, cam, -4.300, 15.345, new Vector3(-600f, 220f, -700f), new Vector3(0.7f, -0.3f, 1f), true, "103_world_congo_river");
		}

		File.AppendAllText(Path.Combine(folder, "benchmarks.txt"), text.ToString() + "\n");
		File.WriteAllText(Path.Combine(folder, "world_benchmark.txt"), text.ToString());
		bp.cameraOverride = false;
		Finished = true;
		if (quitWhenDone) Application.Quit();
	}

	// Render switches for controlled tests (one setting changed at a time):
	//   -benchShadow <meters> (0 = no shadows)  -benchCascades <1-4>  -benchMSAA <1|2|4>  -benchHDR 0|1  -benchSSAO 0|1  -benchPost 0|1  -benchFar <m>
	string ApplyRenderSwitches()
	{
		List<string> said = new List<string>();
		UniversalRenderPipelineAsset urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
		string v;
		if (urp != null)
		{
			if ((v = Arg("-benchShadow", null)) != null) { urp.shadowDistance = float.Parse(v, CultureInfo.InvariantCulture); said.Add("shadow distance " + v); }
			if ((v = Arg("-benchCascades", null)) != null) { urp.shadowCascadeCount = int.Parse(v); said.Add("cascades " + v); }
			if ((v = Arg("-benchMSAA", null)) != null) { urp.msaaSampleCount = int.Parse(v); said.Add("MSAA " + v); }
			if ((v = Arg("-benchHDR", null)) != null) { urp.supportsHDR = v == "1"; said.Add("HDR " + v); }
			if ((v = Arg("-benchSSAO", null)) != null)
			{
				var list = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(urp) as ScriptableRendererData[];
				if (list != null) foreach (ScriptableRendererData rd in list) if (rd != null) foreach (ScriptableRendererFeature f in rd.rendererFeatures) if (f != null && f.name.Contains("Ambient")) f.SetActive(v == "1");
				said.Add("SSAO " + v);
			}
			said.Add(string.Format("[now: shadows {0} m x{1} cascades, MSAA {2}, HDR {3}]", urp.shadowDistance, urp.shadowCascadeCount, urp.msaaSampleCount, urp.supportsHDR));
		}
		if ((v = Arg("-benchPost", null)) != null && Camera.main != null) { Camera.main.GetUniversalAdditionalCameraData().renderPostProcessing = v == "1"; said.Add("post-processing " + v); }
		if ((v = Arg("-benchLife", null)) == "0")
		{
			// Gombe's simple traffic and people (and the MetaHuman crowd if any): switched off and hidden
			int hidden = 0;
			foreach (GombeLife gl in FindObjectsOfType<GombeLife>())
			{
				gl.enabled = false;
				foreach (Transform c in gl.transform)
					if (c.GetComponentInChildren<Body>() != null || c.GetComponentInChildren<CarController>() != null) { c.gameObject.SetActive(false); hidden++; }
			}
			said.Add("Gombe life off, hidden " + hidden);
		}
		// how many renderers the Gombe crowd and traffic bring (for the record)
		{
			int crowdR = 0;
			foreach (GombeLife gl in FindObjectsOfType<GombeLife>())
				foreach (Transform c in gl.transform) if (c.gameObject.activeInHierarchy && (c.GetComponentInChildren<Body>() != null || c.GetComponentInChildren<CarController>() != null)) crowdR += c.GetComponentsInChildren<Renderer>().Length;
			said.Add("renderers in Gombe crowd+traffic: " + crowdR);
		}
		if ((v = Arg("-benchLights", null)) == "0")
		{
			int off = 0;
			foreach (Light l in FindObjectsOfType<Light>()) if (l.type != LightType.Directional) { l.enabled = false; off++; }
			said.Add("lights off: " + off);
		}
		else said.Add("point/spot lights in scene: " + System.Array.FindAll(FindObjectsOfType<Light>(), l => l.type != LightType.Directional && l.enabled).Length);
		if ((v = Arg("-benchFar", null)) != null && KinshasaWorld.Instance != null) { KinshasaWorld.Instance.farRadius = float.Parse(v, CultureInfo.InvariantCulture); said.Add("far ring " + v + " m"); }
		return said.Count > 0 ? " {" + string.Join(", ", said) + "}" : "";
	}

	IEnumerator Picture(KinshasaWorld world, BenchmarkPlay bp, Camera cam, double lat, double lon, Vector3 offset, Vector3 look, bool sky, string name)
	{
		bp.aerial = sky;
		Vector3 at = WorldFrame.ToWorld(lat, lon) - FloatingOrigin.WorldOffset;
		bp.player.Teleport(at + Vector3.up * 2f, 0f);
		for (int i = 0; i < 3; i++) yield return null;
		at = WorldFrame.ToWorld(lat, lon) - FloatingOrigin.WorldOffset;   // (the origin may have moved)
		float settle = Time.realtimeSinceStartup + 60f;
		while (!world.Settled && Time.realtimeSinceStartup < settle) yield return null;
		WorldTile t = world.TileAt(at + FloatingOrigin.WorldOffset);
		float y = t != null ? t.Height(Mod(at.x + FloatingOrigin.WorldOffset.x, t.size), Mod(at.z + FloatingOrigin.WorldOffset.z, t.size), world.YOffset) : 0f;
		cam.transform.SetPositionAndRotation(at + offset + Vector3.up * y, Quaternion.LookRotation(look));
		yield return new WaitForSecondsRealtime(1f);
		Shot(cam, name);
		bp.aerial = false;
	}

	void Report(int run, int runs, string mode, string route, string label, float hour, float meters, float secs, float loadSec, List<float> times, List<float> main, List<float> render, List<float> gpu,
		List<float> perMinute, long peakAlloc, long peakReserved, int holes, int slow, int slowUpload, int slowCollider, int slowGc, int gcs, KinshasaWorld world)
	{
		List<float> s = new List<float>(times); s.Sort();
		float P(List<float> l, float q) { return l.Count == 0 ? 0 : l[Mathf.Clamp((int)(l.Count * q), 0, l.Count - 1)]; }
		float LowFps(float frac)
		{
			int k = Mathf.Max(1, (int)(s.Count * frac)); double sum = 0;
			for (int i = s.Count - k; i < s.Count; i++) sum += s[i];
			return (float)(k / sum);
		}
		float Avg(List<float> l) { if (l.Count == 0) return 0; double a = 0; foreach (float v in l) a += v; return (float)(a / l.Count); }
		List<float> ms = new List<float>(main); ms.Sort(); List<float> rs = new List<float>(render); rs.Sort(); List<float> gs = new List<float>(gpu); gs.Sort();
		float avgFps = times.Count / secs;
		string line = string.Format(CultureInfo.InvariantCulture,
			"run {0}/{1}: {2:0.0} km in {3:0} s: {4:0.0} fps average, 1% low {5:0.0}, 0.1% low {6:0.0}; frame ms p50 {7:0.0} p90 {8:0.0} p99 {9:0.0} p99.9 {10:0.0} max {11:0.0}; " +
			"main thread avg {12:0.0} p99 {13:0.0}, render thread avg {14:0.0} p99 {15:0.0}, GPU avg {16:0.0} p99 {17:0.0} ms; slow frames {18} (upload {19}, colliders {20}, GC {21}); GCs {22}; holes {23}; " +
			"load {24:0.0} s; memory peak {25} MB used / {26} MB reserved; fps per minute [{27}]",
			run, runs, meters / 1000f, secs, avgFps, LowFps(0.01f), LowFps(0.001f), P(s, 0.5f) * 1000, P(s, 0.9f) * 1000, P(s, 0.99f) * 1000, P(s, 0.999f) * 1000, s[s.Count - 1] * 1000,
			Avg(main), P(ms, 0.99f), Avg(render), P(rs, 0.99f), Avg(gpu), P(gs, 0.99f), slow, slowUpload, slowCollider, slowGc, gcs, holes, loadSec, peakAlloc >> 20, peakReserved >> 20,
			string.Join(", ", perMinute.ConvertAll(f => f.ToString("0", CultureInfo.InvariantCulture))));
		Log(line);
		Log("  world: " + world.Report());
		string json = string.Format(CultureInfo.InvariantCulture,
			"{{\"time\":\"{0}\",\"label\":\"{1}\",\"build\":{2},\"mode\":\"{3}\",\"route\":\"{4}\",\"hour\":{5},\"run\":{6},\"km\":{7:0.00},\"seconds\":{8:0.0},\"fps\":{9:0.00},\"low1\":{10:0.00},\"low01\":{11:0.00}," +
			"\"p50\":{12:0.00},\"p90\":{13:0.00},\"p99\":{14:0.00},\"p999\":{15:0.00},\"max\":{16:0.00},\"main\":{17:0.00},\"main99\":{18:0.00},\"render\":{19:0.00},\"render99\":{20:0.00},\"gpu\":{21:0.00},\"gpu99\":{22:0.00}," +
			"\"slow\":{23},\"gcs\":{24},\"holes\":{25},\"load\":{26:0.0},\"memUsedMB\":{27},\"memReservedMB\":{28},\"perMinute\":[{29}],\"w\":{30},\"h\":{31},\"vsync\":{32}}}",
			DateTime.Now.ToString("s"), label + " [" + PerfFlags.Describe() + "]", Application.isEditor ? "false" : "true", mode, route, hour, run, meters / 1000f, secs, avgFps, LowFps(0.01f), LowFps(0.001f),
			P(s, 0.5f) * 1000, P(s, 0.9f) * 1000, P(s, 0.99f) * 1000, P(s, 0.999f) * 1000, s[s.Count - 1] * 1000, Avg(main), P(ms, 0.99f), Avg(render), P(rs, 0.99f), Avg(gpu), P(gs, 0.99f),
			slow, gcs, holes, loadSec, peakAlloc >> 20, peakReserved >> 20, string.Join(",", perMinute.ConvertAll(f => f.ToString("0.0", CultureInfo.InvariantCulture))), Screen.width, Screen.height, QualitySettings.vSyncCount);
		File.AppendAllText(Path.Combine(folder, "benchmarks.jsonl"), json + "\n");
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

	static float Mod(float a, float b) { return a - Mathf.Floor(a / b) * b; }

	static bool InsideGombe(Vector3 real)
	{
		Vector3 sw = WorldFrame.ToWorld(-4.335, 15.255), ne = WorldFrame.ToWorld(-4.288, 15.340);
		return real.x > sw.x && real.x < ne.x && real.z > sw.z && real.z < ne.z;
	}

	// a point at distance d along the route (it loops back to the start when the route is shorter)
	static Vector3 Along(List<Vector3> pts, float d, float total, out Vector3 dir)
	{
		d = Mod(d, total);
		for (int i = 1; i < pts.Count; i++)
		{
			float l = Vector3.Distance(pts[i - 1], pts[i]);
			if (d <= l || i == pts.Count - 1) { dir = (pts[i] - pts[i - 1]).normalized; if (dir == Vector3.zero) dir = Vector3.forward; return Vector3.Lerp(pts[i - 1], pts[i], l > 0 ? Mathf.Clamp01(d / l) : 0); }
			d -= l;
		}
		dir = Vector3.forward; return pts[pts.Count - 1];
	}

	void StreetShot(KinshasaWorld world, Camera cam, Vector3 real, string name)
	{
		WorldLabels labels = world.GetComponent<WorldLabels>();
		Log("street picture on: " + (labels != null ? labels.StreetAt(real) + " / " + labels.CommuneAt(new Vector2(real.x, real.z)) : "?"));
		Shot(cam, name);
	}

	void Shot(Camera cam, string name)
	{
		RenderTexture rt = new RenderTexture(1600, 900, 24);
		cam.targetTexture = rt;
		cam.Render();
		RenderTexture.active = rt;
		Texture2D tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
		tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
		tex.Apply();
		RenderTexture.active = null;
		cam.targetTexture = null;
		File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
		Destroy(rt); Destroy(tex);
	}
}
