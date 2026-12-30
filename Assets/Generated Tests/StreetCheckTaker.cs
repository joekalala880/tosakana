using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

// V20p: are the streets alive in all 24 communes? Built game:  -tosakanaStreets   TOSAKANA_SPOTS = the list of busy streets
// (tools/world/commune_spots.py), TOSAKANA_OUT = report and pictures. Goes to each commune in the morning rush, waits for the map,
// counts the cars and people that are there and moving, measures the frame time, takes a picture; then the same at 2 at night.
// -streetsOnly "Masina,Gombe": only these.
public class StreetCheckTaker : MonoBehaviour
{
	static string Arg(string a, string d) { string[] s = Environment.GetCommandLineArgs(); int i = Array.IndexOf(s, a); return i >= 0 && i + 1 < s.Length ? s[i + 1] : d; }
	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	static void FromCommandLine()
	{
		if (Application.isEditor || Array.IndexOf(Environment.GetCommandLineArgs(), "-tosakanaStreets") < 0) return;
		if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Gombe")
		{
			UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => { if (s.name == "Gombe" && FindObjectOfType<StreetCheckTaker>() == null) new GameObject("Street Check").AddComponent<StreetCheckTaker>(); };
			UnityEngine.SceneManagement.SceneManager.LoadScene("Gombe"); return;
		}
		new GameObject("Street Check").AddComponent<StreetCheckTaker>();
	}

	string report = ""; int bad;
	void Line(string s) { report += s + "\n"; Debug.Log("TOSAKANA-STREETCHECK " + s); }

	IEnumerator Start()
	{
		Application.runInBackground = true; string folder = Environment.GetEnvironmentVariable("TOSAKANA_OUT"); if (string.IsNullOrEmpty(folder)) folder = Application.temporaryCachePath; Directory.CreateDirectory(folder);
		string list = Environment.GetEnvironmentVariable("TOSAKANA_SPOTS"); BenchmarkPlay bp = FindObjectOfType<BenchmarkPlay>(); DayNight dn = FindObjectOfType<DayNight>(); yield return null;
		KinshasaWorld world = KinshasaWorld.Instance; GombeLife life = FindObjectOfType<GombeLife>(); Camera cam = Camera.main;
		if (world == null || bp == null || life == null || list == null || !File.Exists(list)) { Line("FAIL no world, no life or no list of spots"); End(folder); yield break; }
		if (Array.IndexOf(Environment.GetCommandLineArgs(), "-menuCheck") >= 0) { yield return MenuCheck(folder, world); End(folder); yield break; }
		string only = Arg("-streetsOnly", ""); int done = 0; float tour = float.Parse(Arg("-streetTour", "0"), CultureInfo.InvariantCulture); if (tour > 0f) { yield return Tour(tour, list, only, bp, dn, world, life, cam); End(folder); yield break; } dn.dayMinutes = 100000f;
		foreach (string l in File.ReadAllLines(list))
		{
			string[] p = l.Split('|'); if (p.Length < 4 || (only != "" && Array.IndexOf(only.Split(','), p[0]) < 0)) continue;
			Vector3 real = new Vector3(float.Parse(p[1], CultureInfo.InvariantCulture), 0, float.Parse(p[2], CultureInfo.InvariantCulture)); float yaw = float.Parse(p[3], CultureInfo.InvariantCulture);
			dn.SetHour(float.Parse(Arg("-streetHour", "8"), CultureInfo.InvariantCulture)); bp.cameraOverride = true; bp.player.enabled = false;
			bp.player.Teleport(real - FloatingOrigin.WorldOffset + Vector3.up * 3f, yaw); cam.transform.position = bp.player.transform.position + Vector3.up * 3f;
			yield return new WaitForSeconds(1.5f);   // (the map must first notice the jump: "Settled" is still true from the last place)
			float t0 = Time.realtimeSinceStartup; while (!world.Settled && Time.realtimeSinceStartup - t0 < 45f) yield return null; float loaded = Time.realtimeSinceStartup - t0;
			// onto the nearest sidewalk or street
			Vector3 at; Vector3 along; for (float w0 = Time.realtimeSinceStartup; Time.realtimeSinceStartup - w0 < 10f && !life.StreetNear(real - FloatingOrigin.WorldOffset, out at, out along);) yield return null;
			if (!life.StreetNear(real - FloatingOrigin.WorldOffset, out at, out along)) { bad++; Line("FAIL " + p[0] + ": no street near the spot"); continue; }
			bp.player.Teleport(at + Vector3.up * 0.2f, Quaternion.LookRotation(along).eulerAngles.y);
			Line("OVER " + p[0] + ": you " + Over(at) + "\n      the map's spot " + Over(real - FloatingOrigin.WorldOffset) + "\n      " + life.Roofs(at));
			if (Array.IndexOf(Environment.GetCommandLineArgs(), "-layers") >= 0) { yield return new WaitForSeconds(4f); Layers(at, p[0]); Vector3 cp = cam.transform.position; cam.transform.SetPositionAndRotation(new Vector3(at.x, at.y + 5f, -3298f - FloatingOrigin.WorldOffset.z), Quaternion.Euler(20f, 180f, 0)); yield return new WaitForEndOfFrame(); Shot(cam, Path.Combine(folder, "layers_" + p[0].Replace(" ", "_") + ".jpg")); cam.transform.position = cp; continue; }
			Vector3 eye = at - along * 9f + Vector3.up * 4.2f; { Vector3 from = at + Vector3.up * 2f; RaycastHit wall; if (Physics.SphereCast(from, 0.5f, eye - from, out wall, (eye - from).magnitude) && wall.rigidbody == null) eye = from + (eye - from).normalized * Mathf.Max(0.5f, wall.distance - 0.3f); } cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at + along * 25f + Vector3.up * 1f - eye));
			yield return new WaitForSeconds(9f);
			string day = life.DensityReport() + "; " + life.Where(at, along); int cars, movingCars, people, movingPeople; life.CountLife(out cars, out movingCars, out people, out movingPeople); int wantC = life.CarsWanted, wantP = life.PeopleWanted; bool alive = life.enabled; int seenP, seenC, nearP; life.CountSeen(out seenP, out seenC, out nearP);
			float ms = 0f; int n = 0; for (float t = 0; t < 2.5f; t += Time.unscaledDeltaTime) { ms += Time.unscaledDeltaTime; n++; yield return null; }
			yield return new WaitForEndOfFrame(); Shot(cam, Path.Combine(folder, "street_" + p[0].Replace(" ", "_").Replace("'", "") + "_day.jpg"));
			if (p.Length >= 5 && p[4].Trim() == "look")   // V20 step 6: a fixed view from the spot itself (markets and bus stops), 6 m up, looking along its yaw
			{
				Vector3 sp = real - FloatingOrigin.WorldOffset; RaycastHit g; float gy = Physics.Raycast(sp + Vector3.up * 600f, Vector3.down, out g, 1200f) ? g.point.y : at.y;
				Vector3 keepP = cam.transform.position; Quaternion keepR = cam.transform.rotation;
				cam.transform.SetPositionAndRotation(new Vector3(sp.x, gy + 6f, sp.z), Quaternion.Euler(16f, yaw, 0f));
				yield return new WaitForSeconds(2f); yield return new WaitForEndOfFrame();
				Shot(cam, Path.Combine(folder, "street_" + p[0].Replace(" ", "_").Replace("'", "") + "_look.jpg"));
				cam.transform.SetPositionAndRotation(keepP, keepR);
			}
			if (Array.IndexOf(Environment.GetCommandLineArgs(), "-streetEye") >= 0)
			{
				// like the tour and like playing: at head height in the middle of the street, eight directions, with the frame limit on, then off
				Vector3 cp = cam.transform.position; Quaternion cq = cam.transform.rotation; int sync = QualitySettings.vSyncCount, rate = Application.targetFrameRate; string say = ""; MetaHumanCast cast = MetaHumanCast.Instance; FrameTiming[] ft = new FrameTiming[1];
				foreach (string mode in Arg("-streetEye", "") == "all" ? new[] { "limit on", "limit off", "limit off, no detailed people", "limit off, no people", "limit off, no people or cars" } : new[] { "limit on", "limit off" })
				{
					bool on = mode == "limit on"; QualitySettings.vSyncCount = on ? sync : 0; Application.targetFrameRate = on ? rate : -1; float range = cast != null ? cast.range : 0f; if (mode.Contains("no detailed") && cast != null) cast.range = 0f; if (mode.Contains("no people")) life.PerfHide("people", true); if (mode.Contains("cars")) life.PerfHide("cars", true);
					yield return new WaitForSeconds(1f); say += "\n      " + mode + ":";
					for (int d = 0; d < 8; d++)
					{
						cam.transform.SetPositionAndRotation(at + Vector3.up * 2.2f, Quaternion.Euler(4f, Quaternion.LookRotation(along).eulerAngles.y + d * 45f, 0f)); yield return new WaitForSeconds(0.4f);
						double fm = 0, fd = 0, fg = 0; int fn = 0, late = 0, fr = 0; PerfClock.Report(1); float t1 = Time.realtimeSinceStartup;
						while (Time.realtimeSinceStartup - t1 < 1.5f) { FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, ft) > 0) { fm += ft[0].cpuMainThreadFrameTime; fd += ft[0].cpuRenderThreadFrameTime; fg += ft[0].gpuFrameTime; fn++; } fr++; if (Time.unscaledDeltaTime > 0.025f) late++; yield return null; }
						fn = Mathf.Max(1, fn); say += "\n        " + (d * 45) + ": " + ((Time.realtimeSinceStartup - t1) / fr * 1000f).ToString("0.0", CultureInfo.InvariantCulture) + " ms (main " + (fm / fn).ToString("0.0", CultureInfo.InvariantCulture) + ", drawing " + (fd / fn).ToString("0.0", CultureInfo.InvariantCulture) + ", graphics chip " + (fg / fn).ToString("0.0", CultureInfo.InvariantCulture) + "), late " + late + " of " + fr + (d == 0 ? " [" + PerfClock.Report(fr) + "] " + (cast != null ? cast.Active : 0) + " detailed" : "");
					}
					if (cast != null) cast.range = range;
				}
				life.PerfHide("people", false); life.PerfHide("cars", false); QualitySettings.vSyncCount = sync; Application.targetFrameRate = rate; cam.transform.SetPositionAndRotation(cp, cq); Line("EYE " + p[0] + say);
			}
			if (Array.IndexOf(Environment.GetCommandLineArgs(), "-peopleLight") >= 0)
			{
				Vector3 cp = cam.transform.position; Quaternion cq = cam.transform.rotation;
				foreach (float hour in new[] { 8f, 2f })
				{
					dn.SetHour(hour); yield return new WaitForSeconds(2f); Time.timeScale = 0f; Vector3 me = bp.player.transform.position + Vector3.up * 1.45f;
					for (int d = 0; d < 4; d++) foreach (bool old in new[] { true, false })
					{
						cam.transform.position = me + Quaternion.Euler(0f, d * 90f, 0f) * new Vector3(0f, 0.05f, 1.0f); cam.transform.LookAt(me); MetaHumanCast.Instance.OldLight(old);
						for (int q = 0; q < 4; q++) yield return new WaitForEndOfFrame(); Shot(cam, Path.Combine(folder, "light_" + hour.ToString("0", CultureInfo.InvariantCulture) + "h_" + d + (old ? "_old" : "_new") + ".jpg"));
					}
					Time.timeScale = 1f;
				}
				dn.SetHour(8f); cam.transform.SetPositionAndRotation(cp, cq); yield return new WaitForSeconds(2f);
			}
			if (Array.IndexOf(Environment.GetCommandLineArgs(), "-streetTry") >= 0)
			{
				// what one change would bring, each next to a normal measurement (heat and passers-by change all the time)
				int sync = QualitySettings.vSyncCount, rate = Application.targetFrameRate; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; MetaHumanCast cast = MetaHumanCast.Instance; string say = ""; float full0 = cast.fullRange, range0 = cast.range; Quaternion cq = cam.transform.rotation; Vector3 cp = cam.transform.position;
				UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset; int casc = urp.shadowCascadeCount, msaa = urp.msaaSampleCount; float sdist = urp.shadowDistance;
				say += "\n      cascades " + casc + ", msaa " + msaa + ", shadows to " + sdist + " m, scale " + urp.renderScale + ", " + Screen.width + "x" + Screen.height;
				foreach (SkinnedMeshRenderer x in FindObjectsOfType<SkinnedMeshRenderer>()) if (x.name == "Far Body") { say += "\n      a far body: " + x.bones.Length + " bones, " + x.sharedMesh.subMeshCount + " materials, " + x.sharedMesh.vertexCount + " points"; break; }
				float[] was = new float[2], now = new float[2];
				foreach (string v in new[] { "no own light", "far bodies hidden", "all hidden", "steps off", "full bodies to 3 m", "no own light + full to 3 m", "simple people only" })
				{
					for (int k = 0; k < 2; k++)
					{
						if (k == 1)
						{
							if (v.Contains("to 3 m")) cast.fullRange = 3f; if (v.StartsWith("no full")) cast.fullRange = 0.5f; if (v.StartsWith("2 bones")) QualitySettings.skinWeights = SkinWeights.TwoBones; if (v.StartsWith("2 cas")) urp.shadowCascadeCount = 2; if (v.StartsWith("shadows to")) urp.shadowDistance = 100f; if (v == "no msaa") urp.msaaSampleCount = 1; if (v.StartsWith("simple")) cast.range = 0f;
						}
						if (k == 1) foreach (MetaHumanMotion m in FindObjectsOfType<MetaHumanMotion>())
						{
							if (v == "steps off") m.enabled = false;
							foreach (Renderer x in m.GetComponentsInChildren<Renderer>(true)) { if (v.StartsWith("no own light")) { x.SetPropertyBlock(null); x.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes; } if (v == "all hidden" || v == "far bodies hidden" && x.name == "Far Body") x.forceRenderingOff = true; }
						}
						yield return new WaitForSeconds(0.5f);
						for (int d = 0; d < 2; d++)
						{
							cam.transform.SetPositionAndRotation(at + Vector3.up * 2.2f, Quaternion.Euler(4f, Quaternion.LookRotation(along).eulerAngles.y + d * 180f, 0f)); yield return new WaitForSeconds(0.2f); int fr = 0; float t1 = Time.realtimeSinceStartup;
							while (Time.realtimeSinceStartup - t1 < 1.8f)
							{
								if (k == 1 && (v == "no hair" || v.StartsWith("people no"))) foreach (MetaHumanMotion m in FindObjectsOfType<MetaHumanMotion>()) foreach (Renderer x in m.GetComponentsInChildren<Renderer>()) { if (v == "no hair" && x is MeshRenderer) x.forceRenderingOff = true; if (v.StartsWith("people no")) x.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
								for (int q = 0; q < 12; q++) { fr++; yield return null; }
							}
							(k == 0 ? was : now)[d] = (Time.realtimeSinceStartup - t1) / fr * 1000f;
						}
					}
					say += "\n      " + v + ": " + was[0].ToString("0.0", CultureInfo.InvariantCulture) + " -> " + now[0].ToString("0.0", CultureInfo.InvariantCulture) + ", behind " + was[1].ToString("0.0", CultureInfo.InvariantCulture) + " -> " + now[1].ToString("0.0", CultureInfo.InvariantCulture) + " ms";
					cast.fullRange = full0; cast.range = range0; QualitySettings.skinWeights = SkinWeights.FourBones; urp.shadowCascadeCount = casc; urp.shadowDistance = sdist; urp.msaaSampleCount = msaa;
					foreach (MetaHumanMotion m in FindObjectsOfType<MetaHumanMotion>()) { m.enabled = true; foreach (Renderer x in m.GetComponentsInChildren<Renderer>(true)) x.forceRenderingOff = false; } if (v.StartsWith("no own light")) cast.LightAgain();
				}
				QualitySettings.vSyncCount = sync; Application.targetFrameRate = rate; cam.transform.SetPositionAndRotation(cp, cq); Line("TRY " + p[0] + say);
			}
			if (Array.IndexOf(Environment.GetCommandLineArgs(), "-streetPerf") >= 0)
			{
				// what costs the time: the frame limit off, one thing switched off after the other
				int sync = QualitySettings.vSyncCount, rate = Application.targetFrameRate; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; MetaHumanCast cast = FindObjectOfType<MetaHumanCast>(); float range = cast != null ? cast.range : 0f; string say = "";
				foreach (string off in new[] { "all on", "detailed people off", "+ people shadows off", "+ people hidden", "+ cars hidden", "+ street logic off", "all on, small picture" })
				{
					if (off.StartsWith("detailed") && cast != null) cast.range = 0f; if (off.Contains("shadows")) life.PerfHide("shadows", true); if (off.Contains("people hidden")) life.PerfHide("people", true); if (off.Contains("cars")) life.PerfHide("cars", true); if (off.Contains("logic")) life.enabled = false;
					if (off.Contains("small")) { life.enabled = true; life.PerfHide("shadows", false); life.PerfHide("people", false); life.PerfHide("cars", false); if (cast != null) cast.range = range; Screen.SetResolution(480, 270, false); yield return new WaitForSeconds(1f); }   // (much faster: the graphics chip is the limit; the same: the processor)
					yield return new WaitForSeconds(0.8f); PerfClock.Report(1); int c0 = Time.frameCount; float t1 = Time.realtimeSinceStartup; FrameTiming[] ft = new FrameTiming[1]; double fm = 0, fd = 0, fg = 0; int fn = 0;
					for (float e1 = 0f; e1 < 1.5f; e1 += Time.unscaledDeltaTime) { FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, ft) > 0) { fm += ft[0].cpuMainThreadFrameTime; fd += ft[0].cpuRenderThreadFrameTime; fg += ft[0].gpuFrameTime; fn++; } yield return null; }
					int fr = Mathf.Max(1, Time.frameCount - c0); fn = Mathf.Max(1, fn);
					say += "\n      " + off + ": " + ((Time.realtimeSinceStartup - t1) / fr * 1000f).ToString("0.0", CultureInfo.InvariantCulture) + " ms (main " + (fm / fn).ToString("0.0", CultureInfo.InvariantCulture) + ", drawing " + (fd / fn).ToString("0.0", CultureInfo.InvariantCulture) + ", graphics chip " + (fg / fn).ToString("0.0", CultureInfo.InvariantCulture) + ")" + (off == "all on" ? "  [" + PerfClock.Report(fr) + "] " + (cast != null ? cast.Active + " detailed people" : "") : "");
				}
				Screen.SetResolution(1920, 1080, false); yield return new WaitForSeconds(0.5f); QualitySettings.vSyncCount = sync; Application.targetFrameRate = rate; Line("PERF " + p[0] + say);
			}
			if (Array.IndexOf(Environment.GetCommandLineArgs(), "-streetPerfPeople") >= 0)
			{
				// one detailed person: which part costs what
				int sync = QualitySettings.vSyncCount, rate = Application.targetFrameRate; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; MetaHumanMotion[] all = FindObjectsOfType<MetaHumanMotion>(); string say = " " + all.Length + " detailed people (you too)";
				if (all.Length > 0) foreach (Renderer x in all[0].GetComponentsInChildren<Renderer>()) { SkinnedMeshRenderer k = x as SkinnedMeshRenderer; MeshFilter mf = x.GetComponent<MeshFilter>(); Mesh me = k != null ? k.sharedMesh : mf != null ? mf.sharedMesh : null; if (me != null) { long tri = 0; for (int q = 0; q < me.subMeshCount; q++) tri += me.GetIndexCount(q) / 3; say += "\n        " + x.name + ": " + tri + " triangles, " + me.vertexCount + " points, " + (k != null ? k.bones.Length : 0) + " bones, " + me.blendShapeCount + " shapes, " + me.subMeshCount + " materials"; } }
				if (all.Length > 0) say += "\n        " + all[0].GetComponentsInChildren<Transform>(true).Length + " transforms";
				Func<Renderer, bool> hair = x => x.transform.parent != null && (x.name == "Hair" || x.transform.parent.name == "Hair" || x is MeshRenderer), face = x => x.name == "Face";
				foreach (string off in new[] { "all on", "no shadows", "+ no hair", "+ no face", "+ nothing drawn", "+ steps and poses off", "+ animators off", "+ objects off" })
				{
					foreach (MetaHumanMotion m in all)
					{
						if (m == null) continue;
						foreach (Renderer x in m.GetComponentsInChildren<Renderer>()) { if (off == "no shadows") x.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; if (off == "+ no hair" && hair(x) || off == "+ no face" && face(x) || off == "+ nothing drawn") x.forceRenderingOff = true; }
						if (off.Contains("steps")) m.enabled = false; if (off.Contains("animators")) { Animator an = m.GetComponent<Animator>(); if (an != null) an.enabled = false; } if (off.Contains("objects") && cam != null) m.gameObject.SetActive(false);
					}
					yield return new WaitForSeconds(0.6f); int c0 = Time.frameCount; float t1 = Time.realtimeSinceStartup; yield return new WaitForSeconds(1.5f); int fr = Mathf.Max(1, Time.frameCount - c0); say += "\n      " + off + ": " + ((Time.realtimeSinceStartup - t1) / fr * 1000f).ToString("0.0", CultureInfo.InvariantCulture) + " ms";
				}
				QualitySettings.vSyncCount = sync; Application.targetFrameRate = rate; Line("PEOPLE " + p[0] + say); break;   // (the bodies are left switched off: one place per run)
			}
			dn.SetHour(2f); yield return new WaitForSeconds(7f); int nc, np, a, b; life.CountLife(out nc, out a, out np, out b); int nightC = life.CarsWanted, nightP = life.PeopleWanted;
			if (p[0] == "Kalamu" || p[0] == "Masina" || p[0] == "Gombe") { yield return new WaitForEndOfFrame(); Shot(cam, Path.Combine(folder, "street_" + p[0] + "_night.jpg")); }
			bool ok = alive && seenP >= wantP / 20 && nearP >= wantP / 12 && cars >= wantC * 0.8f - 2 && people >= wantP * 0.75f - 2 && wantC >= 5 && wantP >= 15 && nc < cars && np < people;
			if (!ok) bad++; done++;
			Line((ok ? "PASS " : "FAIL ") + p[0] + ": 8 h cars " + cars + "/" + wantC + " (" + movingCars + " driving), people " + people + "/" + wantP + " (" + movingPeople + " walking), IN SIGHT " + seenP + " people " + seenC + " cars, within 60 m " + nearP + " people; 2 h cars " + nc + "/" + nightC + ", people " + np + "/" + nightP
				+ "; frame " + (ms / Mathf.Max(1, n) * 1000f).ToString("0.0", CultureInfo.InvariantCulture) + " ms; map ready in " + loaded.ToString("0.0", CultureInfo.InvariantCulture) + " s | " + day);
		}
		Line(done + " communes checked, " + bad + " failed"); End(folder);
	}
	// -menuCheck: the Esc menu changes you from Joel to Nzola and back, with pictures; your saved choice is put back
	IEnumerator MenuCheck(string folder, KinshasaWorld world)
	{
		for (float t = 0f; t < 8f || (!world.Settled && t < 40f); t += Time.unscaledDeltaTime) yield return null;
		GombeMenu menu = GombeMenu.Instance; if (menu == null) { Line("FAIL no menu"); yield break; }
		Appearance.Load(); LookChoice before = Appearance.Current;
		for (int k = 0; k < 2; k++)
		{
			menu.Open(); yield return null; string was = menu.ValueText(GombeMenu.PersonRow); menu.Change(GombeMenu.PersonRow, 1); string now = menu.ValueText(GombeMenu.PersonRow); yield return new WaitForSecondsRealtime(0.5f);
			ScreenCapture.CaptureScreenshot(Path.Combine(folder, "menu_" + now + ".png")); yield return new WaitForSecondsRealtime(1f); menu.Close(); yield return new WaitForSecondsRealtime(3f);
			string who = MetaHumanCast.Instance != null ? MetaHumanCast.Instance.Report() : ""; ScreenCapture.CaptureScreenshot(Path.Combine(folder, "you_" + now + ".png")); yield return new WaitForSecondsRealtime(1f);
			Line((was != now && who.Contains("you " + now) ? "PASS " : "FAIL ") + "menu: " + was + " -> " + now + "; " + who);
		}
		Appearance.Set(before);
	}

	// a key pressed in the game's window (Esc, F1) opens a menu and stops the game's time: the tour stood still for good at minute 44 (29 Dec 2026). Close it, say so, go on
	int stopped;
	IEnumerator KeepGoing()
	{
		while (true)
		{
			yield return new WaitForSecondsRealtime(3f); if (Time.timeScale != 0f) continue; stopped++;
			bool menu = GombeMenu.IsOpenNow; if (menu) GombeMenu.Instance.Close(); if (Time.timeScale == 0f) { Time.timeScale = 1f; AudioListener.pause = false; }
			Debug.Log("TOSAKANA-STREETCHECK a key stopped the game (" + (menu ? "Esc menu" : "another panel") + "): it goes on");
		}
	}

	// -streetTour 120: two hours through all the communes, two rounds, with the clock of the normal game (days, evenings and nights come by themselves).
	// Every 30 s: cars and people against what this hour asks for, the feet of the people near you, the frame time.
	IEnumerator Tour(float minutes, string list, string only, BenchmarkPlay bp, DayNight dn, KinshasaWorld world, GombeLife life, Camera cam)
	{
		List<string[]> stops = new List<string[]>(); foreach (string l in File.ReadAllLines(list)) { string[] p = l.Split('|'); if (p.Length >= 4 && (only == "" || Array.IndexOf(only.Split(','), p[0]) >= 0)) stops.Add(p); }
		if (stops.Count == 0) { bad++; Line("FAIL no stops"); yield break; }
		StartCoroutine(KeepGoing()); FreezeWatch.Begin(); bool census = Array.IndexOf(Environment.GetCommandLineArgs(), "-tourCount") >= 0; float start = Time.realtimeSinceStartup, end = start + minutes * 60f, stay = minutes * 60f / (stops.Count * 2); int checks = 0, thin = 0, crowded = 0, feet = 0, visits = 0; HashSet<string> been = new HashSet<string>(); bp.cameraOverride = true; bp.player.enabled = false;
		for (int k = 0; Time.realtimeSinceStartup < end - 5f; k++)
		{
			string[] p = stops[k % stops.Count]; Vector3 real = new Vector3(float.Parse(p[1], CultureInfo.InvariantCulture), 0, float.Parse(p[2], CultureInfo.InvariantCulture)); float leave = Mathf.Min(end, start + (k + 1) * stay);
			bp.player.Teleport(real - FloatingOrigin.WorldOffset + Vector3.up * 3f, float.Parse(p[3], CultureInfo.InvariantCulture)); cam.transform.position = bp.player.transform.position + Vector3.up * 3f; yield return new WaitForSeconds(1.5f);
			float t0 = Time.realtimeSinceStartup; while (!world.Settled && Time.realtimeSinceStartup - t0 < 45f) yield return null; Vector3 at, along; bool found;
			while (!(found = life.StreetNear(real - FloatingOrigin.WorldOffset, out at, out along)) && Time.realtimeSinceStartup - t0 < 55f) yield return null;
			if (!found) { bad++; Line("FAIL " + p[0] + ": no street near the spot"); while (Time.realtimeSinceStartup < leave) yield return null; continue; }
			bp.player.Teleport(at + Vector3.up * 0.2f, Quaternion.LookRotation(along).eulerAngles.y); visits++; been.Add(p[0]);
			if (census) Census(k, p[0]);
			float next = Time.realtimeSinceStartup + 15f, ms = 0f, worst = 0f; int n = 0; float turn = 0f; Vector3 eye = at + Vector3.up * 2.2f; int late = 0, fn = 0; double fm = 0, fd = 0, fg = 0; FrameTiming[] ft = new FrameTiming[1]; PerfClock.Report(1);
			while (Time.realtimeSinceStartup < leave)
			{
				yield return null; float u = Time.unscaledDeltaTime; ms += u; if (u > 0.025f) late++; if (FrameTimingManager.GetLatestTimings(1, ft) > 0) { fm += ft[0].cpuMainThreadFrameTime - ft[0].cpuMainThreadPresentWaitTime; fd += ft[0].cpuRenderThreadFrameTime; fg += ft[0].gpuFrameTime; fn++; } worst = Mathf.Max(worst, u); n++; turn += u * 6f; eye = bp.player.transform.position + Vector3.up * 2f; cam.transform.SetPositionAndRotation(eye, Quaternion.Euler(4f, Quaternion.LookRotation(along).eulerAngles.y + turn, 0f));   // (looks slowly around)
				if (Time.realtimeSinceStartup < next) continue; next += 30f;
				int cars, mc, people, mp, sp, sc, near; life.CountLife(out cars, out mc, out people, out mp); life.CountSeen(out sp, out sc, out near); bool good = true; string c = MetaHumanCast.Instance != null ? MetaHumanCast.Instance.CheckCrowd(out good) : "no detailed people"; int wc = life.CarsWanted, wp = life.PeopleWanted;
				bool few = cars < wc * 0.8f - 3 || people < wp * 0.75f - 3, many = cars > wc * 1.3f + 8 || people > wp * 1.3f + 8; checks++; if (few) thin++; if (many) crowded++; if (!good) feet++;
				Line("TOUR " + ((Time.realtimeSinceStartup - start) / 60f).ToString("0.0", CultureInfo.InvariantCulture) + " min " + p[0] + " at " + dn.hour.ToString("0.0", CultureInfo.InvariantCulture) + " h: cars " + cars + "/" + wc + ", people " + people + "/" + wp + ", in sight " + sp + ", within 60 m " + near + (few ? " TOO FEW" : "") + (many ? " TOO MANY" : "") + "; frame " + (ms / n * 1000f).ToString("0.0", CultureInfo.InvariantCulture) + " ms, worst " + (worst * 1000f).ToString("0", CultureInfo.InvariantCulture) + "; memory MB C# used " + (UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() >> 20) + " of " + (UnityEngine.Profiling.Profiler.GetMonoHeapSizeLong() >> 20) + ", Unity " + (UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() >> 20) + ", graphics " + (UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver() >> 20) + "; " + (good ? "" : "FEET ") + c);
				fn = Mathf.Max(1, fn); Debug.Log(string.Format(CultureInfo.InvariantCulture, "TOSAKANA-STREETCHECK TIMES {0}: late {1} of {2}; work {3:0.0}, drawing {4:0.0}, graphics chip {5:0.0} ms; looking {6:0}; street tiles {7}, lanes {8}; [{9}]", p[0], late, n, fm / fn, fd / fn, fg / fn, turn % 360f, life.StreetTiles, life.Lanes, PerfClock.Report(n)));
				late = fn = 0; fm = fd = fg = 0;
				ms = worst = 0f; n = 0;
			}
		}
		Line("TOUR END: " + been.Count + " of " + stops.Count + " communes, " + visits + " visits, " + checks + " checks: too few " + thin + ", too many " + crowded + ", feet or clothes wrong " + feet + ", stopped by a key " + stopped + ", freezes over 250 ms " + FreezeWatch.Count);
	}
	// -tourCount: what the game holds in memory at each stop, by kind and name (census_<stop>.txt): what grows from the first round to the second is never let go
	static void Census(int k, string place)
	{
		Dictionary<string, long[]> d = new Dictionary<string, long[]>();
		foreach (UnityEngine.Object o in Resources.FindObjectsOfTypeAll(typeof(UnityEngine.Object)))
		{
			Mesh m = o as Mesh; Texture2D x = o as Texture2D; AudioClip a = o as AudioClip; long size = m != null ? m.vertexCount * 48L : x != null ? (long)x.width * x.height : a != null ? a.samples * 2L * a.channels : 0L;
			string n = o.name; int cut = n.IndexOfAny("0123456789(".ToCharArray()); if (cut > 0) n = n.Substring(0, cut); string key = o.GetType().Name + "|" + n.Trim(); MeshFilter f = o as MeshFilter; if (f != null && f.gameObject.scene.IsValid() && (f.sharedMesh == null || f.sharedMesh.vertexCount == 0)) key = "MeshFilter|EMPTY " + n.Trim(); long[] v; if (!d.TryGetValue(key, out v)) d[key] = v = new long[2]; v[0]++; v[1] += size;
		}
		StringBuilder b = new StringBuilder(place + "|" + (UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() >> 20) + "|" + (UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() >> 20) + "\n"); foreach (KeyValuePair<string, long[]> e in d) b.Append(e.Key).Append('|').Append(e.Value[0]).Append('|').Append(e.Value[1]).Append('\n');
		File.WriteAllText(Path.Combine(Environment.GetEnvironmentVariable("TOSAKANA_OUT"), "census_" + k + ".txt"), b.ToString());
	}
	void End(string folder) { File.WriteAllText(Path.Combine(folder, "street_report.txt"), report); Application.Quit(); }
	// -layers: the height of the visible street along lines that cross the south edge of the hand-built Gombe (z -3313): a dip there is a hole in the street
	void Layers(Vector3 at, string name)
	{
		Vector3 off = FloatingOrigin.WorldOffset; float lowest = 0f, step = 0f; string say = "";
		for (float x = -30f; x <= 30f; x += 5f)
		{
			say += "\n      x " + (at.x + off.x + x).ToString("0", CultureInfo.InvariantCulture) + ":"; float last = float.NaN;
			for (float z = -3300f; z >= -3345f; z -= 1f)
			{
				float top = float.MinValue; string on = "-"; foreach (RaycastHit k in Physics.RaycastAll(new Vector3(at.x + x, at.y + 9f, z - off.z), Vector3.down, 18f, ~0, QueryTriggerInteraction.Ignore)) if ((k.collider.name.StartsWith("Sidewalks") || k.collider.name.StartsWith("Ground") || k.collider.name.StartsWith("Road")) && k.point.y + off.y > top) { top = k.point.y + off.y; on = k.collider.name.Substring(0, 1) + (k.collider.name.Contains(" T") || k.collider.transform.parent.name.StartsWith("Gombe") ? "g" : "w"); }
				if (top == float.MinValue) continue; lowest = Mathf.Min(lowest, top); if (!float.IsNaN(last)) step = Mathf.Max(step, Mathf.Abs(top - last)); last = top; say += " " + top.ToString("0.0", CultureInfo.InvariantCulture) + on;
			}
		}
		Line("LAYERS " + name + ": lowest street " + lowest.ToString("0.00", CultureInfo.InvariantCulture) + " m, biggest step in one metre " + step.ToString("0.00", CultureInfo.InvariantCulture) + " m" + say);
	}
	// what is above a place (real map metres): solid things from below and from above (a one-sided roof is only hit from above), and drawn ones without a collider
	static string Over(Vector3 at)
	{
		string N(Transform t) { return t.name + (t.parent != null ? " in " + t.parent.name : ""); }
		Vector3 off = FloatingOrigin.WorldOffset; string say = (at + off).ToString("F1") + " up:";
		foreach (RaycastHit h in Physics.RaycastAll(at + Vector3.up * 1.8f, Vector3.up, 60f)) say += " [" + N(h.collider.transform) + " at " + (h.point + off).ToString("F1") + "]";
		say += " down:"; foreach (RaycastHit h in Physics.RaycastAll(at + Vector3.up * 70f, Vector3.down, 68f)) say += " [" + N(h.collider.transform) + " at " + (h.point + off).ToString("F1") + "]";
		say += " drawn without collider:"; int n = 0;
		foreach (MeshRenderer m in FindObjectsOfType<MeshRenderer>()) { Bounds b = m.bounds; if (b.max.y < at.y + 3f || at.x < b.min.x || at.x > b.max.x || at.z < b.min.z || at.z > b.max.z || m.GetComponent<Collider>() != null) continue; if (++n <= 12) say += " [" + N(m.transform) + " up to " + (b.max.y + off.y).ToString("F0") + "]"; }
		return say + (n > 12 ? " and " + (n - 12) + " more" : "");
	}

	void Shot(Camera cam, string file)
	{
		RenderTexture rt = RenderTexture.GetTemporary(1280, 720, 24), old = cam.targetTexture; cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
		Texture2D t = new Texture2D(1280, 720, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); t.Apply(); File.WriteAllBytes(file, t.EncodeToJPG(85)); Destroy(t); RenderTexture.active = null; cam.targetTexture = old; RenderTexture.ReleaseTemporary(rt);
	}
}
