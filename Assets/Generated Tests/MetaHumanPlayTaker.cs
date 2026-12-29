using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Profiling;
using Unity.Profiling;
using System.Collections.Generic;

// Version 17: the MetaHumans in real Gombe gameplay. Records a gameplay film (frames at 30 per second) and pictures:
// walking, running, stopping, a street fight, getting into a car, driving, getting out, a story cutscene, the crowd.
// Then measures speed (frames per second) and memory with the MetaHumans, and again with the simple people.
// In a built game: start it with  -tosakanaFilm  (it films, measures, writes metahuman_perf.txt, then quits).
[DefaultExecutionOrder(10000)]
public class MetaHumanPlayTaker : MonoBehaviour
{
	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	static void FromCommandLine()
	{
		if (Application.isEditor || Array.IndexOf(Environment.GetCommandLineArgs(), "-tosakanaFilm") < 0) return;
		if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Gombe") { UnityEngine.SceneManagement.SceneManager.LoadScene("Gombe"); UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => { if (s.name == "Gombe" && FindObjectOfType<MetaHumanPlayTaker>() == null) new GameObject("MetaHuman Film").AddComponent<MetaHumanPlayTaker>().quitWhenDone = true; }; return; }
		new GameObject("MetaHuman Film").AddComponent<MetaHumanPlayTaker>().quitWhenDone = true;
	}
	public bool quitWhenDone;

	public bool Finished { get; private set; }
	const int FW = 1280, FH = 720;
	Camera cam; RenderTexture rt, still; Texture2D tex, stillTex;
	string framesDir, folder; int frame; bool recording;
	BenchmarkPlay bp; Transform you;

	IEnumerator Start()
	{
		cam = Camera.main;
		bp = FindObjectOfType<BenchmarkPlay>();
		you = bp.player.transform;
		spawnPos = you.position; spawnYaw = you.eulerAngles.y;
		InsideCheck("where the game starts you");
		folder = Environment.GetEnvironmentVariable("TOSAKANA_OUT");   // (a new build may not write to Downloads: macOS privacy)
		if (string.IsNullOrEmpty(folder)) folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads/Tosakana_Files");
		Directory.CreateDirectory(folder);
		framesDir = Environment.GetEnvironmentVariable("TOSAKANA_FRAMES");
		if (string.IsNullOrEmpty(framesDir)) framesDir = Path.Combine(Application.temporaryCachePath, "frames");
		Directory.CreateDirectory(framesDir);
		foreach (string f in Directory.GetFiles(framesDir, "*.jpg")) File.Delete(f);
		rt = new RenderTexture(FW, FH, 24); tex = new Texture2D(FW, FH, TextureFormat.RGB24, false);
		still = new RenderTexture(1600, 900, 24); stillTex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
		DayNight.Hold = true; FindObjectOfType<DayNight>().SetHour(10.5f);
		WorldStreamer streamer = FindObjectOfType<WorldStreamer>();
		float wait = Time.realtimeSinceStartup + 60f;
		while (streamer != null && (!streamer.Settled || streamer.LoadedCount == 0) && Time.realtimeSinceStartup < wait) yield return null;
		yield return new WaitForSeconds(2f);

		MetaHumanCast cast = MetaHumanCast.Instance;
		Body yourBody = you.GetComponent<Body>();
		Debug.Log("TOSAKANA-MH-PLAY cast " + (cast != null) + ", you wear a MetaHuman " + (yourBody != null && yourBody.mh != null) + (cast != null ? ", " + cast.Report() : ""));
		if (cast == null) { Finished = true; yield break; }

		string before = null;
		yield return Measure(r => before = r);
		Debug.Log("TOSAKANA-MH-PERF at the start (before the film): " + before);
		File.WriteAllText(Path.Combine(folder, "metahuman_perf_start.txt"), before + "\n");

		// ---- the film ----
		Time.captureFramerate = 30;
		Application.runInBackground = true;
		StartCoroutine(KeepRunning());
		recording = true;
		bp.cameraOverride = true;

		// 1. standing: the camera comes around to the front
		for (float t = 0; t < 2.5f; t += Time.deltaTime)
		{
			float a = Mathf.Lerp(150f, 200f, t / 2.5f);
			Orbit(a, 2.6f, 1.55f, 1.45f);
			yield return null;
		}
		Still("85_mh_you_standing");

		// 2. walking (camera beside you, then behind)
		float yaw = you.eulerAngles.y;
		bp.rig.SetYaw(yaw);
		you.GetComponent<PlayerController>().testMove = new Vector2(0, 1);
		for (float t = 0; t < 4f; t += Time.deltaTime)
		{
			if (t < 2.5f) Side(3.0f, 1.25f, 0.95f); else Behind(3.4f, 1.7f);
			if (t > 1.6f && t - Time.deltaTime <= 1.6f) Still("86_mh_walking");
			yield return null;
		}
		// 3. running
		you.GetComponent<PlayerController>().testRun = true;
		for (float t = 0; t < 4f; t += Time.deltaTime)
		{
			Side(3.6f, 1.2f, 0.95f);
			if (t > 2f && t - Time.deltaTime <= 2f) Still("87_mh_running");
			if (Mathf.Floor(t * 2f) != Mathf.Floor((t - Time.deltaTime) * 2f))   // (V20p wall bug: each half second)
			{
				CharacterController cr = you.GetComponent<CharacterController>();
				Debug.Log("TOSAKANA-MH-PLAY run " + t.ToString("0.0") + " s: at " + you.position.ToString("0.0") + ", controller " + (cr != null ? cr.enabled + " flags " + cr.collisionFlags + " radius " + cr.radius.ToString("0.00") + " skin " + cr.skinWidth.ToString("0.00") : "none")
					+ ", parent " + (you.parent != null ? you.parent.name : "-"));
			}
			yield return null;
		}
		InsideCheck("after the running shot");
		// 4. slow down, turn, stop
		you.GetComponent<PlayerController>().testRun = false;
		you.GetComponent<PlayerController>().testMove = new Vector2(0.7f, 0.7f);
		for (float t = 0; t < 1.2f; t += Time.deltaTime) { Side(3.2f, 1.3f, 0.95f); yield return null; }
		you.GetComponent<PlayerController>().testMove = Vector2.zero;
		for (float t = 0; t < 1.8f; t += Time.deltaTime) { Side(3.2f, 1.3f, 0.95f); yield return null; }

		// 5. a street fight
		GombeFight gf = FindObjectOfType<GombeFight>();
		GombeLife lf = FindObjectOfType<GombeLife>();
		if (gf != null && lf != null)
		{
			// two attackers on the open road next to the car: jab, cross, hook, a kick, until both are down
			Transform road = bp.car.transform;
			bp.player.Teleport(road.position - road.right * 5f + road.forward * 4f + Vector3.up * 0.1f, road.eulerAngles.y);
			yield return null;
			List<Transform> foes = lf.SpawnEnemies(you.position + you.forward * 4f, 2);
			int hits = gf.Hits, shots = 0, downAt = 0; float next = 0.9f; int k = 0;
			for (float t = 0; t < 11f; t += Time.deltaTime)
			{
				Transform foe = null; float fd = 99f;
				foreach (Transform f in foes) if (f != null && lf.IsUp(f) && (f.position - you.position).sqrMagnitude < fd * fd) { foe = f; fd = (f.position - you.position).magnitude; }
				if (foe != null)
				{
					Vector3 ax = foe.position - you.position; ax.y = 0;
					if (ax.sqrMagnitude > 0.01f) you.rotation = Quaternion.Slerp(you.rotation, Quaternion.LookRotation(ax), Time.deltaTime * 10f);
					if (t > next && fd < 2f) { k++; next = t + (k % 4 == 3 ? 0.9f : k % 4 == 0 ? 0.6f : 0.34f); if (k % 4 == 0) gf.testKick = true; else gf.testPunch = true; }
				}
				Look(you.position + you.right * 3.4f + you.forward * 0.4f + Vector3.up * 1.45f, you.position + you.forward * 0.75f + Vector3.up * 0.95f);
				if (shots < 6 && gf.Hits - hits > shots) { shots++; if (shots <= 4) Still("88_mh_street_fight" + (shots == 1 ? "" : "_" + shots)); }
				if (foe == null && downAt == 0) downAt = Mathf.RoundToInt(t * 10f);
				if (downAt > 0 && t * 10f - downAt > 16f) { Still("88_mh_street_fight_down"); break; }
				yield return null;
			}
			Debug.Log("TOSAKANA-MH-PLAY fight hits " + (gf.Hits - hits) + ", both down after " + (downAt / 10f).ToString("0.0") + " s, your health " + gf.Health);
			GombePolice gp = FindObjectOfType<GombePolice>(); if (gp != null) gp.ResetWanted();
			lf.CalmEveryone();
		}

		// 6. into the car, drive, out again
		Transform car = bp.car.transform;
		bp.player.Teleport(car.position - car.right * 3.2f - car.forward * 0.8f + Vector3.up * 0.1f, car.eulerAngles.y + 60f);
		yield return null;
		for (float t = 0; t < 0.6f; t += Time.deltaTime) { Door(car); yield return null; }
		bp.ToggleCar();
		for (float t = 0; t < 1.6f; t += Time.deltaTime) { Door(car); if (t > 0.55f && t - Time.deltaTime <= 0.55f) Still("89_mh_getting_in"); yield return null; }
		bp.cameraOverride = false;
		bp.car.testBrake = false; bp.car.testThrottle = 0.8f;
		for (float t = 0; t < 4f; t += Time.deltaTime) { if (t > 2.5f && t - Time.deltaTime <= 2.5f) Still("90_mh_driving"); yield return null; }
		bp.car.testThrottle = 0f; bp.car.testBrake = true;
		for (float t = 0; t < 1.5f; t += Time.deltaTime) yield return null;
		bp.cameraOverride = true;
		bp.ToggleCar();
		for (float t = 0; t < 1.8f; t += Time.deltaTime) { Door(car); if (t > 0.4f && t - Time.deltaTime <= 0.4f) Still("91_mh_getting_out"); yield return null; }

		// 7. the crowd on the street
		bp.cameraOverride = false;
		bp.rig.SetYaw(you.eulerAngles.y + 160f); bp.rig.SetPitch(8f);
		you.GetComponent<PlayerController>().testMove = new Vector2(0, 1);
		for (float t = 0; t < 4f; t += Time.deltaTime) { if (t > 2.5f && t - Time.deltaTime <= 2.5f) Still("92_mh_crowd"); yield return null; }
		you.GetComponent<PlayerController>().testMove = Vector2.zero;
		// people up close, to see faces, builds and clothes
		bp.cameraOverride = true;
		GameObject near = Nearest("Gombe Person");
		if (near != null)
		{
			for (float t = 0; t < 2.5f; t += Time.deltaTime)
			{
				Transform n = near != null ? near.transform : you;
				Look(n.position + n.forward * 3.2f + n.right * 1.2f + Vector3.up * 1.5f, n.position + Vector3.up * 1.0f);
				if (t > 1.2f && t - Time.deltaTime <= 1.2f) Still("93_mh_person_close");
				yield return null;
			}
		}

		// 8. a story cutscene (mission 1: Ya Kasongo)
		bp.cameraOverride = false;
		GombeStory story = FindObjectOfType<GombeStory>();
		if (story != null)
		{
			story.Begin(0);
			float mouthMax = 0f; int lipFrames = 0, frames = 0;
			for (int guard = 0; guard < 10 && story.Running && story.CurrentKind != GombeStory.Kind.Talk; guard++) { story.TestSkipStep(); yield return null; }
			if (story.CurrentKind == GombeStory.Kind.Talk)
			{
				for (float t = 0; t < 9f; t += Time.deltaTime)
				{
					foreach (Body b in Body.All)
						if (b != null && b.mh != null && (b.mh.talking || b.mh.LipSyncing))
						{ mouthMax = Mathf.Max(mouthMax, b.mh.MouthOpen); if (b.mh.LipSyncing) lipFrames++; }
					frames++;
					if (t > 2.6f && t - Time.deltaTime <= 2.6f) Still("94_mh_cutscene");
					if (t > 6.5f && t - Time.deltaTime <= 6.5f) Still("95_mh_cutscene_reply");
					yield return null;
				}
			}
			Debug.Log("TOSAKANA-MH-PLAY cutscene: mouth opened up to " + mouthMax.ToString("0.00") + ", recorded-voice lip sync on " + lipFrames + " of " + frames + " frames");
			for (int guard = 0; guard < 60 && story.Running; guard++) { story.TestSkipStep(); yield return null; }
		}
		// 9. lip sync: a person near you says one of your Lingala recordings; the mouth follows the sound
		{
			Lingala.Line rec = default(Lingala.Line); bool hasRec = false;
			foreach (var kv in Lingala.AllSpoken()) if (Voice.HasRecording(kv.Value)) { rec = kv.Value; hasRec = true; break; }
			Body talker = null; float bd = float.MaxValue;
			foreach (Body b in Body.All)
			{
				if (b == null || b.mh == null || b.transform == you) continue;
				float d = (b.transform.position - you.position).sqrMagnitude;
				if (d < bd) { bd = d; talker = b; }
			}
			if (hasRec && talker != null)
			{
				bp.cameraOverride = true;
				// (V20p: one voice at a time: the street's own cries, e.g. after the fight shot, made this line wait past the test)
				for (float w = 0; w < 8f && Voice.Busy; w += Time.deltaTime) yield return null;
				if (talker == null) { Debug.Log("TOSAKANA-MH-PLAY lip sync: the person was moved away while the street was talking"); bp.cameraOverride = false; goto lipDone; }
				VoiceSpeaker vs = Voice.Say(talker.gameObject, rec);
				float lipMax = 0f, lipMin = 1f; int lip = 0, n = 0;
				for (float t = 0; t < 3f; t += Time.deltaTime)
				{
					if (talker == null) { Debug.Log("TOSAKANA-MH-PLAY lip sync: the person was moved away by the traffic pool (shot cut short)"); break; }   // (V20p: crashed the film)
					Transform tt = talker.transform;
					Look(tt.position + tt.forward * 1.4f + Vector3.up * 1.6f, tt.position + Vector3.up * 1.55f);
					if (talker.mh != null && talker.mh.LipSyncing) { lip++; lipMax = Mathf.Max(lipMax, talker.mh.MouthOpen); lipMin = Mathf.Min(lipMin, talker.mh.MouthOpen); }
					if (t > 1f && t - Time.deltaTime <= 1f) Still("99_mh_lip_sync");
					n++;
					yield return null;
				}
				Debug.Log("TOSAKANA-MH-PLAY lip sync: \"" + rec.lingala + "\" playing " + (vs != null && vs.CurrentClip != null ? vs.CurrentClip.name : "none") + ", mouth followed the voice on " + lip + " of " + n + " frames, open " + lipMin.ToString("0.00") + "-" + lipMax.ToString("0.00"));
				bp.cameraOverride = false;
			}
			else Debug.Log("TOSAKANA-MH-PLAY lip sync: no recording or no MetaHuman nearby");
			lipDone:;
		}
		// ---- V20 teaser shots: the new taxis in traffic, the street at night, the rain ----
		{
			bp.cameraOverride = true;
			// 10. traffic: a low camera by the kerb, the nearest yellow taxi going past (the Fab model in V20)
			CarController taxi = null; float td = float.MaxValue;
			foreach (CarController d in FindObjectsOfType<CarController>())
			{
				if (d.GetComponentInChildren<LODGroup>() == null) continue;   // (V20: the professional models; traffic cars are named "Gombe Car")
				float dd = (d.transform.position - you.position).sqrMagnitude;
				if (d == bp.car) continue;
				if (dd < td) { td = dd; taxi = d; }
			}
			if (taxi != null)
			{
				Transform tt = taxi.transform;
				Vector3 side = tt.position + tt.right * 3.5f + tt.forward * 9f + Vector3.up * 0.7f;
				for (float t = 0; t < 4.5f; t += Time.deltaTime)
				{
					if (taxi == null) break;
					Look(side, tt.position + Vector3.up * 0.8f);
					if (t > 1.6f && t - Time.deltaTime <= 1.6f) Still("A0_v20_taxi_passing");
					yield return null;
				}
				for (float t = 0; t < 3.5f; t += Time.deltaTime)   // then a close follow, three-quarter rear
				{
					if (taxi == null) break;
					Look(tt.position - tt.forward * 5.5f + tt.right * 2.2f + Vector3.up * 1.7f, tt.position + tt.forward * 2f + Vector3.up * 0.7f);
					if (t > 1.5f && t - Time.deltaTime <= 1.5f) Still("A1_v20_taxi_follow");
					yield return null;
				}
				Debug.Log("TOSAKANA-MH-PLAY teaser taxi: " + taxi.name + (taxi.GetComponentInChildren<LODGroup>() != null ? " (V20 model with LODs)" : " (V19 shapes)"));
			}
			else Debug.Log("TOSAKANA-MH-PLAY teaser taxi: none in traffic nearby");
			bp.cameraOverride = false;
			// 11. night: walking past the lit street
			DayNight dn = FindObjectOfType<DayNight>();
			dn.SetHour(20.3f);
			// (V20p: walking on from the taxi shot took Joel into a building: repeat that walk without filming, report the building,
			//  then film from where the game starts you, on the open street)
			recording = false;
			bp.rig.SetYaw(you.eulerAngles.y + 150f);
			you.GetComponent<PlayerController>().testMove = new Vector2(0, 1);
			for (float t = 0; t < 5f; t += Time.deltaTime) yield return null;
			you.GetComponent<PlayerController>().testMove = Vector2.zero;
			InsideCheck("walking on from the taxi shot");
			recording = true;
			bp.player.Teleport(spawnPos + Vector3.up * 0.1f, spawnYaw);
			yield return null;
			// (V20p: walking straight ahead went into the corner of a house and the camera was squeezed against its walls:
			//  walk the way with the most open street, 16 directions tried)
			float bestYaw = spawnYaw, bestFree = -1f;
			for (int i = 0; i < 16; i++)
			{
				float yw = i * 22.5f; RaycastHit fh;
				Vector3 d = Quaternion.Euler(0, yw, 0) * Vector3.forward;
				float free = Physics.SphereCast(you.position + Vector3.up * 1f, 0.6f, d, out fh, 60f, ~(1 << 2), QueryTriggerInteraction.Ignore) ? fh.distance : 60f;
				if (free > bestFree) { bestFree = free; bestYaw = yw; }
			}
			bp.player.Teleport(you.position, bestYaw);
			yield return null;
			Debug.Log("TOSAKANA-MH-PLAY night walk heads " + bestYaw.ToString("0") + " degrees: " + bestFree.ToString("0") + " m of open street");
			bp.rig.SetYaw(bestYaw); bp.rig.SetPitch(6f);
			you.GetComponent<PlayerController>().testMove = new Vector2(0, 1);
			CharacterController ccx = you.GetComponent<CharacterController>();
			for (float t = 0; t < 5f; t += Time.deltaTime)
			{
				if (t > 3f && t - Time.deltaTime <= 3f) Still("A2_v20_night");
				if (Mathf.Floor(t) != Mathf.Floor(t - Time.deltaTime))   // (V20p wall bug: where Joel is and what he touches, each second)
					Debug.Log("TOSAKANA-MH-PLAY night walk " + t.ToString("0") + " s: at " + you.position.ToString("0.0") + ", controller " + (ccx != null ? ccx.enabled + " flags " + ccx.collisionFlags + " detect " + ccx.detectCollisions : "none"));
				yield return null;
			}
			// 12. rain at dusk, then running
			Weather.Ensure(); Weather.Instance.raining = true; dn.SetHour(17.6f);
			for (float t = 0; t < 6f; t += Time.deltaTime) { if (t > 4.5f && t - Time.deltaTime <= 4.5f) Still("A3_v20_rain"); yield return null; }
			Weather.Instance.raining = false; you.GetComponent<PlayerController>().testMove = Vector2.zero; dn.SetHour(10.5f);
			// 13. V20: the detailed houses on real outlines (the nearest one; a slow pan from the street)
			Vector3 hp; float hy;
			if (HouseKit.Instance != null && HouseKit.Instance.Nearest(you.position, out hp, out hy))
			{
				bp.cameraOverride = true;
				Vector3 side = Quaternion.Euler(0, hy, 0) * Vector3.forward;
				for (float t = 0; t < 5f; t += Time.deltaTime)
				{
					Vector3 from = hp + Quaternion.Euler(0, -25f + t * 10f, 0) * side * 22f + Vector3.up * 1.7f;
					Look(from, hp + Vector3.up * 3f);
					if (t > 2.5f && t - Time.deltaTime <= 2.5f) Still("A4_v20_houses");
					yield return null;
				}
				Debug.Log("TOSAKANA-MH-PLAY houses shot: nearest house " + (hp - you.position).magnitude.ToString("0") + " m away; " + HouseKit.Instance.Report());
				bp.cameraOverride = false;
			}
			else Debug.Log("TOSAKANA-MH-PLAY houses shot: no detailed house loaded");
			InsideCheck("after the night and rain walk");
		}
		recording = false;
		Time.captureFramerate = 0;
		bp.cameraOverride = false;
		yield return null;
		Debug.Log("TOSAKANA-MH-PLAY facing: " + faceBack + " of " + faceSeen + " looks at people had them facing backwards -> " + (faceSeen > 50 && faceBack * 50 < faceSeen ? "PASS" : "FAIL"));
		Debug.Log("TOSAKANA-MH-PLAY film frames " + frame + " in " + framesDir);

		// ---- speed and memory: with MetaHumans, then with the simple people ----
		string with = null, without = null;
		yield return Measure(r => with = r);
		Debug.Log("TOSAKANA-MH-PERF with MetaHumans: " + with + " | " + (MetaHumanCast.Instance != null ? MetaHumanCast.Instance.Report() : ""));
		MetaHumanCast.Instance.Shutdown();
		yield return null;
		yield return Measure(r => without = r);
		Debug.Log("TOSAKANA-MH-PERF simple people only: " + without);
		File.WriteAllText(Path.Combine(folder, "metahuman_perf.txt"), (Application.isEditor ? "editor" : "built game") + " " + Screen.width + "x" + Screen.height + " on " + SystemInfo.graphicsDeviceName +
			"\nwith MetaHumans: " + with + "\nsimple people only: " + without + "\nfilm frames: " + frame + " in " + framesDir + "\n");
		Finished = true;
		if (quitWhenDone) Application.Quit();
	}

	static readonly string[] Markers =
	{
		"PlayerLoop", "BehaviourUpdate", "LateBehaviourUpdate", "FixedBehaviourUpdate", "FixedUpdate.PhysicsFixedUpdate", "Physics.Simulate",
		"Update.ScriptRunBehaviourUpdate", "PreLateUpdate.ScriptRunBehaviourLateUpdate", "Camera.Render", "Gfx.WaitForPresentOnGfxThread",
		"Gfx.WaitForGfxCommandsFromMainThread", "Loading.ReadObject", "Application.Integrate Assets in Background", "GC.Collect",
		"MeshSkinning.Update", "Animators.Update", "Director.ProcessFrame", "UIEvents.CanvasUpdate", "Shadows.RenderShadowMap",
		"PostLateUpdate.FinishFrameRendering", "RenderPipelineManager.DoRenderLoop_Internal()", "Inl_UniversalRenderPipeline.RenderSingleCameraInternal",
		"CullScriptable", "Culling", "PostLateUpdate.UpdateAllRenderers", "PostLateUpdate.UpdateAllSkinnedMeshes", "TransformChangedDispatch",
		"PreLateUpdate.DirectorUpdateAnimationEnd", "PostLateUpdate.PlayerSendFrameComplete", "Update.DirectorUpdate", "WaitForTargetFPS", "Gfx.PresentFrame",
		"PreUpdate.PhysicsUpdate", "PostLateUpdate.UpdateCustomRenderTextures", "Inl_ScriptableRenderer.Execute", "Inl_RenderLoop.DrawOpaques",
		"UnityEngine.CoreModule.dll!UnityEngine.Rendering::RenderPipelineManager.DoRenderLoop_Internal()",
	};

	IEnumerator Measure(Action<string> done)
	{
		PlayerController pc = you.GetComponent<PlayerController>();
		pc.testMove = new Vector2(0.2f, 1f);
		yield return new WaitForSeconds(1f);
		List<ProfilerRecorder> recs = new List<ProfilerRecorder>();
		foreach (string m in Markers) recs.Add(ProfilerRecorder.StartNew(ProfilerCategory.Internal, m, 600));
		double[] sum = new double[Markers.Length];
		int frames = 0; float start = Time.realtimeSinceStartup, worst = 0f, last = start;
		while (Time.realtimeSinceStartup - start < 8f)
		{
			yield return null;
			float now = Time.realtimeSinceStartup;
			worst = Mathf.Max(worst, now - last); last = now; frames++;
			for (int i = 0; i < recs.Count; i++) if (recs[i].Valid) sum[i] += recs[i].LastValue;
		}
		pc.testMove = Vector2.zero;
		string where = "";
		for (int i = 0; i < recs.Count; i++) { if (recs[i].Valid && sum[i] > 0) where += Markers[i] + " " + (sum[i] / frames / 1e6).ToString("0.0") + " ms; "; recs[i].Dispose(); }
		float secs = Time.realtimeSinceStartup - start;
		long mb = 1024 * 1024;
		int renderers = FindObjectsOfType<Renderer>().Length;
		done(string.Format("{0:0.0} fps average ({1:0.0} ms), slowest frame {2:0.0} ms, memory {3} MB used / {4} MB reserved, {5} renderers, {6} people bodies\n   per frame: {7}",
			frames / secs, secs * 1000f / frames, worst * 1000f, Profiler.GetTotalAllocatedMemoryLong() / mb, Profiler.GetTotalReservedMemoryLong() / mb,
			renderers, Body.All.Count, where));
	}

	// ---- cameras ----
	// (if a wall stands between the camera and the person, the camera moves in front of it)
	void Look(Vector3 pos, Vector3 at)
	{
		Vector3 d = pos - at;
		float nearest = d.magnitude;
		foreach (RaycastHit h in Physics.RaycastAll(at, d.normalized, d.magnitude, ~0, QueryTriggerInteraction.Ignore))
			if (h.collider.GetComponentInParent<Body>() == null && h.collider.GetComponentInParent<CarController>() == null && h.distance < nearest) nearest = h.distance;
		if (nearest < d.magnitude) pos = at + d.normalized * Mathf.Max(0.8f, nearest - 0.3f);
		cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(at - pos));
	}
	void Orbit(float angle, float dist, float height, float lookH)
	{
		Vector3 d = Quaternion.Euler(0, you.eulerAngles.y + angle, 0) * Vector3.back;
		Look(you.position + d * dist + Vector3.up * height, you.position + Vector3.up * lookH);
	}
	void Side(float dist, float height, float lookH) { Look(you.position + you.right * dist + you.forward * 0.8f + Vector3.up * height, you.position + you.forward * 0.4f + Vector3.up * lookH); }
	void Behind(float dist, float height) { Look(you.position - you.forward * dist + you.right * 0.6f + Vector3.up * height, you.position + you.forward * 2f + Vector3.up * 1.2f); }
	void Door(Transform car) { Look(car.position - car.right * 4.2f - car.forward * 3.2f + Vector3.up * 1.7f, car.position - car.right * 0.6f + Vector3.up * 0.9f); }

	GameObject Nearest(string name)
	{
		GameObject best = null; float bd = float.MaxValue;
		foreach (Body b in Body.All)
		{
			if (b == null || b.name != name || b.transform.up.y < 0.9f) continue;
			float d = (b.transform.position - you.position).sqrMagnitude;
			if (d < bd && d > 4f) { bd = d; best = b.gameObject; }
		}
		return best;
	}

	// ---- capture ----
	// after everything has moved this frame (this script runs last)
	int faceSeen, faceBack;
	void LateUpdate()
	{
		if (!recording) return;
		if (Time.frameCount % 15 == 0 && MetaHumanCast.Instance != null) { int n, b; MetaHumanCast.Instance.Facing(out n, out b); faceSeen += n; faceBack += b; }
		Grab(rt, tex, FW, FH);
		File.WriteAllBytes(Path.Combine(framesDir, string.Format("f{0:00000}.jpg", frame++)), tex.EncodeToJPG(88));
	}

	// nothing may stop the film (V20p: a key pressed while the film window was in front opened a menu,
	// time stopped, and the film saved the same frame for 40 minutes)
	int stops;
	IEnumerator KeepRunning()
	{
		while (true)
		{
			if (Time.timeScale == 0f)
			{
				stops++;
				Debug.Log(string.Format("TOSAKANA-MH-PLAY the game was stopped (map {0}, sky view {1}, pause menu {2}, settings {3}, story {4}): resumed",
					BigMap.Instance != null && BigMap.Instance.IsOpen, CityView.IsOpenNow, PauseMenu.IsOpenNow, GombeMenu.IsOpenNow, FindObjectOfType<GombeStory>() != null && FindObjectOfType<GombeStory>().Running));
				if (BigMap.Instance != null && BigMap.Instance.IsOpen) BigMap.Instance.Close();
				if (CityView.IsOpenNow) CityView.Instance.Close();
				if (PauseMenu.IsOpenNow) PauseMenu.Instance.Close();
				if (GombeMenu.IsOpenNow) GombeMenu.Instance.Close();
				Time.timeScale = 1f; AudioListener.pause = false;
			}
			yield return null;
		}
	}

	Vector3 spawnPos; float spawnYaw;
	// V20: is Joel inside a building that has no collider (walked through its wall)?
	void InsideCheck(string when)
	{
		Vector3 p = you.position + Vector3.up * 1f;
		foreach (MeshRenderer r in FindObjectsOfType<MeshRenderer>())
		{
			if (!r.enabled || r.transform.IsChildOf(you) || r.bounds.size.y < 4f || !r.bounds.Contains(p)) continue;
			if (r.bounds.size.x > 600f || r.bounds.size.z > 600f) continue;   // (only the ground tiles; big blocks count: V20p)
			if (r.name.Contains("Ground") || r.name.Contains("Road") || r.name.Contains("Sidewalk")) continue;
			Collider c = r.GetComponent<Collider>();
			Debug.Log("TOSAKANA-MH-PLAY inside check " + when + ": Joel is inside " + r.name + " (parent " + (r.transform.parent != null ? r.transform.parent.name : "-") + ", size " + r.bounds.size.ToString("0") + "), collider " + (c != null ? c.GetType().Name + (c.enabled ? "" : " OFF") : "NONE"));
		}
		RaycastHit up;
		bool roof = Physics.Raycast(p, Vector3.up, out up, 60f, ~(1 << 2), QueryTriggerInteraction.Ignore);
		// walls all around? (rays to 8 sides, 40 m)
		int walls = 0; string wallNames = "";
		for (int i = 0; i < 8; i++)
		{
			RaycastHit h;
			Vector3 d = Quaternion.Euler(0, i * 45f, 0) * Vector3.forward;
			if (Physics.Raycast(p, d, out h, 40f, ~(1 << 2), QueryTriggerInteraction.Ignore)) { walls++; if (wallNames.Length < 120) wallNames += h.collider.name + " " + h.distance.ToString("0") + "m; "; }
		}
		Debug.Log("TOSAKANA-MH-PLAY inside check " + when + " done at " + you.position.ToString("0") + ": roof above " + (roof ? up.collider.name + " " + up.distance.ToString("0") + " m" : "none") +
			", walls hit on " + walls + " of 8 sides within 40 m (" + wallNames + ")");
	}

	void Still(string name)
	{
		Grab(still, stillTex, 1600, 900);
		File.WriteAllBytes(Path.Combine(folder, name + ".png"), stillTex.EncodeToPNG());
		Debug.Log("TOSAKANA-SNAPSHOT " + name);
	}

	void Grab(RenderTexture target, Texture2D into, int w, int h)
	{
		RenderTexture old = cam.targetTexture;
		cam.targetTexture = target;
		cam.Render();
		RenderTexture.active = target;
		into.ReadPixels(new Rect(0, 0, w, h), 0, 0);
		into.Apply();
		RenderTexture.active = null;
		cam.targetTexture = old;
	}
}
