using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

// V20p: walking, tested and filmed in the real game (Gombe). Start the built game with  -tosakanaWalk  (add -oldMotion for the
// movement as it was before V20p): Joel, then Nzola, get exactly the same "keys": straight on, turns, stairs and a slope, a fight,
// getting in and out of the car, and normal play with the game's own camera. Films front, side and rear at once, and measures:
// how quickly the controls answer, whether planted feet slide, joints that snap, the feet and the ground.
// TOSAKANA_FRAMES = where the pictures go, TOSAKANA_OUT = the report. -walkOnly "straight,turns": only these parts.
[DefaultExecutionOrder(10000)]
public class WalkFilmTaker : MonoBehaviour
{
	static bool Has(string a) { return Array.IndexOf(Environment.GetCommandLineArgs(), a) >= 0; }
	static string Arg(string a, string d) { string[] s = Environment.GetCommandLineArgs(); int i = Array.IndexOf(s, a); return i >= 0 && i + 1 < s.Length ? s[i + 1] : d; }
	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	static void FromCommandLine()
	{
		if (Application.isEditor || !Has("-tosakanaWalk")) return;
		if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Gombe")
		{
			UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => { if (s.name == "Gombe" && FindObjectOfType<WalkFilmTaker>() == null) new GameObject("Walk Film").AddComponent<WalkFilmTaker>(); };
			UnityEngine.SceneManagement.SceneManager.LoadScene("Gombe"); return;
		}
		new GameObject("Walk Film").AddComponent<WalkFilmTaker>();
	}

	const int W = 480, H = 540;
	Camera cam; RenderTexture rt, wide; Texture2D row, wideTex; BenchmarkPlay bp; PlayerController pc; Transform you; string frames, report = ""; int frame, bad;
	string dir = ""; bool three, on; Vector3 mid; float viewYaw; Transform watch;
	static string N(float x, string f = "0.00") { return x.ToString(f, CultureInfo.InvariantCulture); }
	void Line(string s) { report += s + "\n"; Debug.Log("TOSAKANA-WALK " + s); }
	void Check(string what, bool ok) { if (!ok) bad++; Line((ok ? "PASS " : "FAIL ") + what); }

	IEnumerator Start()
	{
		cam = Camera.main; bp = FindObjectOfType<BenchmarkPlay>(); pc = bp.player; you = pc.transform; Application.runInBackground = true;
		string old = MetaHumanMotion.OldMotion ? "old" : "new";
		frames = Environment.GetEnvironmentVariable("TOSAKANA_FRAMES"); if (string.IsNullOrEmpty(frames)) frames = Path.Combine(Application.temporaryCachePath, "walk");
		string folder = Environment.GetEnvironmentVariable("TOSAKANA_OUT"); if (string.IsNullOrEmpty(folder)) folder = frames; Directory.CreateDirectory(folder);
		rt = new RenderTexture(W, H, 24) { antiAliasing = 4 }; row = new Texture2D(W * 3, H, TextureFormat.RGB24, false); wide = new RenderTexture(1280, 720, 24) { antiAliasing = 4 }; wideTex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
		DayNight.Hold = true; FindObjectOfType<DayNight>().SetHour(10.5f);
		WorldStreamer st = FindObjectOfType<WorldStreamer>(); float till = Time.realtimeSinceStartup + 60f;
		while (st != null && (!st.Settled || st.LoadedCount == 0) && Time.realtimeSinceStartup < till) yield return null;
		yield return new WaitForSeconds(2f);
		Time.captureFramerate = 60; StartCoroutine(Awake2()); StartCoroutine(Camera2());
		Vector3 spawn = you.position; float spawnYaw = you.eulerAngles.y;
		{ Vector3 at; float y1; if (FindObjectOfType<GombeLife>().LongWalk(you.position, 48f, out at, out y1)) { spawn = at + Vector3.up * 0.15f; spawnYaw = y1; Line("a clear sidewalk at " + at.ToString("0")); } else Line("no long clear sidewalk: from the start"); } string only = Arg("-walkOnly", "straight,turns,ground,fight,car,play,people"), whoArg = Arg("-walkWho", "joel,nzola");
		clearAt = spawn; clearYaw = spawnYaw;
		foreach (string who in whoArg.Split(','))
		{
			LookChoice l = Appearance.Current; l.woman = who == "nzola"; Appearance.Current = l;
			for (int i = 0; i < 40; i++) yield return null;
			foreach (string part in only.Split(','))
			{
				if (bp.InCar) bp.ToggleCar();
				pc.testMove = Vector2.zero; pc.testRun = pc.testSprint = false; bp.cameraOverride = true;
				bp.player.Teleport(spawn, spawnYaw); for (int i = 0; i < 30; i++) yield return null;
				round++; dir = Path.Combine(frames, who + "_" + part + "_" + old + (part == "turns" ? "_" + round : "")); Directory.CreateDirectory(dir); frame = 0; mid = you.position; viewYaw = spawnYaw; watch = you; three = true;
				ResetStats(); Line("---- " + who + " " + part + " (" + old + " movement)");
				switch (part)
				{
					case "straight": yield return Straight(); break;
					case "turns": yield return Turns(); break;
					case "ground": yield return GroundPart(); break;
					case "fight": yield return Fight(); break;
					case "car": yield return CarPart(); break;
					case "wheel": yield return Wheels(); break;
					case "play": yield return Play(); break;
					case "talk": yield return Talk(); break;
					case "near": if (who == "joel") yield return Near(); break;
					case "swap": if (who == "joel") yield return SwapFilm(); break;
					case "cost": if (who == "joel") yield return Cost(); break;
					case "pagne": if (who == "joel") yield return Pagnes(); break;
					case "people": if (who == "joel") yield return People(); break;
				}
				on = false; int badWas = bad; Stats(part);
				if (part == "turns" && snaps == 0 && bad == badWas && lifted.Count == 0) Directory.Delete(dir, true);   // (only the rounds with trouble keep their pictures)
			}
		}
		Line(bad == 0 ? "ALL CHECKS PASS" : bad + " CHECKS FAILED"); File.WriteAllText(Path.Combine(folder, "walk_report_" + old + ".txt"), report);
		Time.captureFramerate = 0; Application.Quit();
	}
	IEnumerator Awake2() { while (true) { if (Time.timeScale == 0f) { if (GombeMenu.IsOpenNow) GombeMenu.Instance.Close(); if (BigMap.Instance != null && BigMap.Instance.IsOpen) BigMap.Instance.Close(); Time.timeScale = 1f; } yield return null; } }
	IEnumerator For(float s) { for (float t = 0; t < s; t += Time.deltaTime) yield return null; }
	void Keys(float x, float y, bool run = false, bool sprint = false) { pc.testMove = new Vector2(x, y); pc.testRun = run || sprint; pc.testSprint = sprint; }
	float Flat() { return flatSpeed; }

	IEnumerator Straight()
	{
		on = true; yield return For(1f);
		Keys(0, 1); float t0 = Time.time, at = -1f; for (float t = 0; t < 4f; t += Time.deltaTime) { if (at < 0f && Flat() > 1.4f) at = Time.time - t0; yield return null; }
		float walk = Flat(); Check("from the key to walking speed in " + N(at) + " s (walk " + N(walk) + " m/s)", at > 0f && at < 0.5f && (MetaHumanMotion.OldMotion || (walk > 1.5f && walk < 2f)));
		Keys(0, 1, true); t0 = Time.time; at = -1f; for (float t = 0; t < 3f; t += Time.deltaTime) { if (at < 0f && Flat() > 3.6f) at = Time.time - t0; yield return null; }
		Check("Shift: to jogging speed in " + N(at) + " s (jog " + N(Flat()) + " m/s)", at >= 0f && at < 0.8f);
		Keys(0, 1, true, true); yield return For(2.5f); Line("sprint " + N(Flat()) + " m/s");
		Keys(0, 0); t0 = Time.time; at = -1f; Vector3 p0 = you.position; for (float t = 0; t < 2.2f; t += Time.deltaTime) { if (at < 0f && Flat() < 0.1f) at = Time.time - t0; yield return null; }
		Check("key up: from a sprint to standing in " + N(at) + " s and " + N((you.position - p0).magnitude) + " m", at >= 0f && at < 1.4f);
	}

	IEnumerator Turns()
	{
		on = true; yield return For(0.6f); Keys(0, 1); yield return For(2f);
		foreach (float side in new[] { 1f, -1f, 1f }) { Keys(side, 0); float y0 = you.eulerAngles.y; yield return For(1.6f); float turned = Mathf.Abs(Mathf.DeltaAngle(y0, you.eulerAngles.y)); Check("90 degrees " + (side > 0 ? "right" : "left") + ": turned " + N(turned, "0"), Mathf.Abs(turned - 90f) < 8f); }
		{ Keys(0, -1); float y0 = you.eulerAngles.y, t0 = Time.time, at = -1f; for (float t = 0; t < 2.2f; t += Time.deltaTime) { if (at < 0f && Mathf.Abs(Mathf.DeltaAngle(y0 + 180f, you.eulerAngles.y)) < 15f && Flat() > 1.2f) at = Time.time - t0; yield return null; } Check("turn right round and walk back in " + N(at) + " s", at > 0f && at < 1.4f); }
		Keys(0, 1, true); yield return For(1.2f); Keys(1, 1, true); yield return For(1f); Keys(-1, 1, true); yield return For(1f); Keys(0, 0); yield return For(1.2f);
		// a controller: the stick a little, half, all the way
		pc.testStick = true; string got = ""; float lastV = 0f; bool up = true;
		foreach (float push in new[] { 0.3f, 0.55f, 0.95f }) { Keys(0, push); yield return For(1.3f); got += N(push, "0.0") + " -> " + N(Flat()) + " m/s  "; if (Flat() < lastV + 0.25f) up = false; lastV = Flat(); }
		Keys(0, 0); yield return For(0.8f); pc.testStick = false; Check("controller stick (simulated): " + got, up);
	}

	readonly List<GameObject> built = new List<GameObject>();
	void Block(Vector3 c, Vector3 size, Quaternion r, Color col) { GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = "Walk test"; g.transform.SetPositionAndRotation(c, r); g.transform.localScale = size; foreach (Renderer x in FindObjectsOfType<MeshRenderer>()) if (x.sharedMaterial != null && x.sharedMaterial.shader.name == "Universal Render Pipeline/Lit") { Material m = new Material(x.sharedMaterial); if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null); m.SetColor("_BaseColor", col); g.GetComponent<Renderer>().sharedMaterial = m; break; } built.Add(g); }
	IEnumerator GroundPart()
	{
		// built for the test on the street in front of you: 6 stairs of 16 cm, a landing, an uneven earth slope down
		Vector3 f = you.forward, o = you.position + f * 3.5f; f.y = 0; f.Normalize(); float y; if (!MetaHumanCast.GroundOf(o, out y)) y = you.position.y - 1f; o.y = y; Quaternion R = Quaternion.LookRotation(f); Color stone = new Color(0.6f, 0.58f, 0.54f), earth = new Color(0.45f, 0.3f, 0.2f);
		for (int i = 0; i < 6; i++) Block(o + f * (0.32f * i + 0.16f) + Vector3.up * 0.08f * (i + 1), new Vector3(4f, 0.16f * (i + 1), 0.32f), R, (i & 1) == 0 ? stone : stone * 0.8f);
		Block(o + f * 2.92f + Vector3.up * 0.48f, new Vector3(4f, 0.96f, 2f), R, stone);
		float a = 11.3f; Quaternion S = R * Quaternion.Euler(a, 0, 0); float len = 0.96f / Mathf.Sin(a * Mathf.Deg2Rad); Vector3 top = o + f * 3.92f + Vector3.up * 0.96f, down = S * Vector3.forward; Block(top + down * len * 0.5f - S * Vector3.up * 0.15f, new Vector3(4f, 0.3f, len), S, earth);
		System.Random rr = new System.Random(4); for (int i = 0; i < 26; i++) { Vector3 p = top + down * (float)(0.3 + rr.NextDouble() * (len - 0.6)) + R * Vector3.right * (float)(rr.NextDouble() * 2.4 - 1.2); Block(p - S * Vector3.up * 0.02f, new Vector3(0.7f, 0.10f, 0.6f), S * Quaternion.Euler((float)rr.NextDouble() * 10f - 5f, (float)rr.NextDouble() * 90f, (float)rr.NextDouble() * 10f - 5f), earth * (0.85f + (float)rr.NextDouble() * 0.25f)); }
		Physics.SyncTransforms(); on = true; yield return For(0.4f); float y0 = you.position.y, high = y0; Keys(0, 1);
		float dur = MetaHumanMotion.OldMotion ? 3.2f : 8f; for (float t = 0; t < dur; t += Time.deltaTime) { high = Mathf.Max(high, you.position.y); yield return null; }
		Keys(0, 0); yield return For(0.8f); Check("up the stairs (" + N(high - y0) + " m) and down the slope", high - y0 > 0.85f);
		// and back: up the slope, down the stairs, jogging
		Keys(0, -1, true); yield return For(MetaHumanMotion.OldMotion ? 2.2f : 4.2f); Keys(0, 0); yield return For(1f); on = false; foreach (GameObject g in built) Destroy(g); built.Clear();
	}

	IEnumerator Fight()
	{
		three = false; GombeFight gf = FindObjectOfType<GombeFight>(); GombeLife lf = FindObjectOfType<GombeLife>();
		// (on the clear sidewalk: on the street the test stood on the roof of a passing car)
		bp.player.Teleport(clearAt, clearYaw); mid = you.position; viewYaw = you.eulerAngles.y; yield return null; on = true;
		Keys(0, 1); yield return For(1f); List<Transform> foes = lf.SpawnEnemies(you.position + you.forward * 4f, 1); int h0 = gf.Hits; yield return For(0.6f); Keys(0, 0); float next = 0f;
		for (float t = 0; t < 7f; t += Time.deltaTime)
		{
			Transform foe = foes.Count > 0 && foes[0] != null && lf.IsUp(foes[0]) ? foes[0] : null; if (foe == null) break; Vector3 ax = foe.position - you.position; ax.y = 0;
			you.rotation = Quaternion.Slerp(you.rotation, Quaternion.LookRotation(ax), Time.deltaTime * 10f); if (t > next && ax.magnitude < 2f) { gf.testPunch = true; next = t + 0.4f; } yield return null;
		}
		Keys(0, 1, true); yield return For(1.6f); Keys(0, 1); yield return For(1.2f); Keys(0, 0); yield return For(1f); Check("walk, fight (" + (gf.Hits - h0) + " hits), jog away", gf.Hits > h0 && Flat() < 0.3f);
		GombePolice gp = FindObjectOfType<GombePolice>(); if (gp != null) gp.ResetWanted(); lf.CalmEveryone();
	}

	// straight into the wheels of a long, a middle and a short vehicle, walking and jogging: does the player climb them, or stay stuck up there?
	// (copies of the street's vehicles on an empty floor high over the city: down there they drive away and other cars come by)
	IEnumerator Wheels()
	{
		List<CarController> cars = new List<CarController>(); foreach (CarController c in FindObjectsOfType<CarController>()) if (c.GetComponent<SphereCollider>() != null && c != bp.car) cars.Add(c);
		cars.Sort((a, b) => b.GetComponent<BoxCollider>().size.z.CompareTo(a.GetComponent<BoxCollider>().size.z)); if (cars.Count > 3) cars = new List<CarController> { cars[0], cars[cars.Count / 2], cars[cars.Count - 1] };
		Vector3 mid0 = clearAt + Vector3.up * 150f; GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.transform.position = mid0 - Vector3.up * 0.5f; floor.transform.localScale = new Vector3(50f, 1f, 50f);
		int tries = 0, through = 0; float worstUp = 0f; bool left = false; float top = mid0.y;
		foreach (CarController real in cars)
		{
			GameObject go = Instantiate(real.gameObject); CarController c = go.GetComponent<CarController>(); c.enabled = false; foreach (AudioSource s in go.GetComponentsInChildren<AudioSource>()) s.enabled = false;
			Rigidbody rb = go.GetComponent<Rigidbody>(); rb.interpolation = RigidbodyInterpolation.None; rb.isKinematic = true; go.transform.SetPositionAndRotation(mid0, Quaternion.identity); rb.position = mid0; rb.rotation = Quaternion.identity; Physics.SyncTransforms(); yield return new WaitForFixedUpdate();
			float length = go.GetComponent<BoxCollider>().size.z; Vector3 stood = go.transform.position;
			foreach (SphereCollider w in go.GetComponents<SphereCollider>()) foreach (float beside in new[] { 0f, -0.35f, 0.35f }) foreach (bool jog in new[] { false, true })
			{
				if (w.center.x > 0.01f) continue;   // (one side is enough; a motorbike has its wheels in the middle)
				Vector3 hub = go.transform.TransformPoint(w.center), from = new Vector3(hub.x - 3f, top + 0.05f, hub.z + beside);
				on = false; Keys(0, 0); yield return null; bp.player.Teleport(from, 90f); mid = from; viewYaw = 0f; for (int i = 0; i < 20; i++) yield return null; mo = null; on = true;
				float up = 0f; int first = frame; Keys(0, 1, jog); for (float t = 0; t < 2.2f; t += Time.deltaTime) { yield return null; up = Mathf.Max(up, you.position.y - top); }
				Keys(0, 0); yield return For(0.4f); float end = you.position.y - top, past = you.position.x - hub.x; tries++; worstUp = Mathf.Max(worstUp, up); if (end > 0.15f) left = true; if (past > 0.3f) through++;
				Line("  wheel of a vehicle of " + N(length, "0.0") + " m (ball " + N(w.radius) + ", " + N(beside) + " beside it) " + (jog ? "jogging" : "walking") + ": highest " + N(up) + " m, after it " + N(end) + " m, stopped " + N(-past) + " m before the hub, vehicle moved " + N((go.transform.position - stood).magnitude) + " m, slides " + pc.WheelSlides + ", pictures " + first + "-" + frame);
			}
			Destroy(go); yield return null;
		}
		on = false; Keys(0, 0); bp.player.Teleport(clearAt, clearYaw); Destroy(floor); yield return null;
		Check("walked into wheels " + tries + " times, at most " + N(worstUp) + " m up, past the wheel " + through + " times" + (left ? ", and stayed up there" : ""), tries >= 12 && worstUp < 0.3f && !left);
	}

	IEnumerator CarPart()
	{
		three = false; Transform car = bp.car.transform; bp.car.testBrake = true; Vector3 door = car.position - car.right * 2.2f; float face = Quaternion.LookRotation(car.right).eulerAngles.y;
		bp.player.Teleport(door - car.right * 4f + Vector3.up * 0.1f, face); mid = you.position; viewYaw = car.eulerAngles.y - 35f; watch = null; yield return null;
		foreach (float o in new[] { -35f, -20f, -50f, -5f, -65f, 10f, -80f, 25f })   // (a view without a pole or a tree in front)
		{
			Vector3 look = door + Vector3.up * 0.95f, side = Quaternion.Euler(0, car.eulerAngles.y + o - 90f, 0) * Vector3.forward; RaycastHit h; bool free = true;
			for (float q = -2f; q <= 2f; q += 1f) if (Physics.SphereCast(look + side * 0.6f, 0.35f, (side * 5.2f + Vector3.Cross(Vector3.up, side) * q * 0.6f).normalized, out h, 5.4f) && h.transform.root != you.root) free = false;
			if (free) { viewYaw = car.eulerAngles.y + o; break; }
		}
		mid = door; on = true; yield return For(0.5f);
		Keys(0, 1); for (float t = 0; t < 4f && Vector3.Dot(car.position - you.position, car.right) > 2.1f; t += Time.deltaTime) yield return null; Keys(0, 0); yield return For(0.25f);
		bp.ToggleCar(); bool got = bp.InCar; yield return For(2.0f); bp.ToggleCar(); yield return For(1.8f); Keys(0, 1); yield return For(1.6f); Keys(0, 0); yield return For(0.8f); Check("into the car and out again, then walking", got && !bp.InCar && you.gameObject.activeInHierarchy);
	}

	IEnumerator Play()
	{
		// normal play: the game's own camera, and the way the keys steer with it
		three = false; bp.cameraOverride = false; watch = null; bp.rig.enabled = true; bp.rig.SetTarget(you, false); bp.rig.SetYaw(you.eulerAngles.y); bp.rig.SetPitch(11f); yield return null; on = true; yield return For(1f);
		Keys(0, 1); yield return For(4f); Keys(0.7f, 0.7f); yield return For(1.6f); Keys(-0.7f, 0.7f); yield return For(1.6f); Keys(0, 1, true); yield return For(3f); Keys(0, 1, true, true); yield return For(2.5f); Keys(0, 0); yield return For(1.6f); bp.cameraOverride = true;
	}

	// the mouth while speaking the lines in the built game: closed for m/b/p, narrow for o/u, wide for i/e, still when silent; close pictures of the face
	bool close;
	IEnumerator Talk()
	{
		three = false; bp.cameraOverride = true; yield return For(1.5f); Body b = you.GetComponent<Body>(); if (b == null || b.mh == null) { Check("a face to look at", false); yield break; }
		MetaHumanMotion mh = b.mh; Transform who = mh.speaker != null ? mh.speaker : you; VoiceSpeaker v = who.GetComponent<VoiceSpeaker>(); if (v == null) v = who.gameObject.AddComponent<VoiceSpeaker>();
		string[] want = { "matondo_nzambe_azala_na_yo", "mokolo_ya_lelo_ezali_molunge", "bokomi_malamu_na_gombe", "somba_mbuma_na_ngai", "polisi_telema" }; float[] sum = new float[8]; int[] n = new int[8]; int said = 0; float g, w;
		float away = who.GetComponent<Body>() == b && b.mh.woman ? 9f : 4f; cam.transform.position = you.position - you.forward * away + Vector3.up * 1.7f; cam.transform.rotation = you.rotation; Line("  the player's camera is " + N(away, "0") + " m away");   // (the picture camera goes back here every time: faces are off when it is far)
		Time.captureFramerate = 0; close = true; watch = you; on = true;   // (sound runs in real time, so must the picture)
		for (float t = 0; t < 1f; t += Time.deltaTime) { yield return new WaitForEndOfFrame(); if (mh.Mouth(out g, out w)) { sum[0] += g; n[0]++; sum[4] += w; n[4]++; } }
		foreach (KeyValuePair<string, Lingala.Line> q in Lingala.AllSpoken())
		{
			if (Array.IndexOf(want, q.Value.Key) < 0) continue; List<Vector4> sh = new List<Vector4>(); MetaHumanMotion.Shapes(q.Value.lingala, sh); AudioSource src = null; int first = frame;
			for (float wait = 0; wait < 12f && Voice.Busy; wait += Time.deltaTime) yield return null; v.Speak(q.Value, true);
			for (float wait = 0; wait < 8f && !v.Speaking; wait += Time.deltaTime) yield return null; if (!v.Speaking) { Line("  not said: " + q.Value.lingala); continue; } said++;
			foreach (AudioSource a in who.GetComponents<AudioSource>()) if (a.clip == v.CurrentClip) src = a;
			while (v.Speaking && src != null)
			{
				yield return new WaitForEndOfFrame(); if (!mh.Mouth(out g, out w)) break; float p = Mathf.InverseLerp(0.06f, Mathf.Max(0.2f, src.clip.length - 0.12f), src.time - 0.04f), best = 9f; Vector4 s = Vector4.zero;
				foreach (Vector4 e in sh) if (Mathf.Abs(e.x - p) < best) { best = Mathf.Abs(e.x - p); s = e; }
				int k = s.w > 0.5f ? 1 : s.y > 0.7f ? 2 : s.z > 0.5f ? 3 : -1; if (k > 0) { sum[k] += g; n[k]++; sum[4 + k] += w; n[4 + k]++; }
			}
			Line("  said: " + q.Value.lingala + " (pictures " + first + " to " + frame + ")"); yield return For(0.4f);
		}
		on = false; close = false; Time.captureFramerate = 60; float[] m = new float[8]; for (int i = 0; i < 8; i++) m[i] = n[i] > 0 ? sum[i] / n[i] : 0f;
		Line("  lips apart, mm: silent " + N(m[0], "0.0") + ", m/b/p " + N(m[1], "0.0") + ", o/u " + N(m[2], "0.0") + ", i/e " + N(m[3], "0.0") + "; mouth width, mm: silent " + N(m[4], "0.0") + ", o/u " + N(m[6], "0.0") + ", i/e " + N(m[7], "0.0") + "; frames " + n[1] + "/" + n[2] + "/" + n[3]);
		Check("the mouth opens (vowels " + N(Mathf.Max(m[2], m[3]) - m[0], "0.0") + " mm more than silent)", Mathf.Max(m[2], m[3]) - m[0] > 2f); Check("speaks " + said + " of " + want.Length + " lines", said == want.Length); Check("lips closer for m/b/p than for vowels", n[1] > 5 && m[1] < Mathf.Min(m[2], m[3])); Check("mouth narrower for o/u than for i/e", n[2] > 5 && n[3] > 5 && m[6] < m[7] - 0.5f);
	}
	// who near you, in your own view, still has the simple body without a face: the nearest first, against those in view first (in turns, on the same walk)
	IEnumerator Near()
	{
		three = false; on = false; bp.cameraOverride = false; MetaHumanCast mc = MetaHumanCast.Instance; float[] plain = new float[2], all = new float[2], n = new float[2]; int[] swaps = new int[2]; int shot = 0;
		List<float>[] ms = { new List<float>(), new List<float>() }; int sync = QualitySettings.vSyncCount, cap = Application.targetFrameRate; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;   // (the real time of each frame, not held back by the screen)
		for (int k = 0; k < 12; k++)
		{
			int r = k % 2; MetaHumanCast.ViewFirst = r == 1; Keys(0, k % 6 == 5 ? -1 : 1); yield return For(0.8f); int s0 = mc.Swaps; float last = -1f;
			for (float t = 0; t < 2.6f; t += Time.deltaTime)
			{
				float now = Time.realtimeSinceStartup; if (last >= 0f) ms[r].Add((now - last) * 1000f); last = now;
				Camera c = Camera.main; float half = MetaHumanCast.HalfWidth(c); int p = 0, a = 0;
				foreach (Body b in Body.All) { if (b == null || b.transform == you || !b.isActiveAndEnabled) continue; if (Vector3.Distance(c.transform.position, b.transform.position) > 15f || !MetaHumanCast.InView(c.transform, half, b.transform.position, 0f)) continue; a++; if (b.mh == null) p++; }
				plain[r] += p; all[r] += a; n[r]++; yield return null;
			}
			swaps[r] += mc.Swaps - s0; ScreenCapture.CaptureScreenshot(Path.Combine(dir, "near_" + (shot++).ToString("00") + (r == 1 ? "_view" : "_dist") + ".png")); yield return null;
		}
		Keys(0, 0); MetaHumanCast.ViewFirst = true; bp.cameraOverride = true; QualitySettings.vSyncCount = sync; Application.targetFrameRate = cap; foreach (List<float> l in ms) l.Sort();
		for (int r = 0; r < 2; r++) Line((r == 0 ? "nearest first" : "in view first") + ": of " + N(all[r] / n[r]) + " people in view closer than 15 m, " + N(plain[r] / n[r]) + " without a detailed body; " + swaps[r] + " swaps in 15.6 s; frame time: middle " + N(ms[r][ms[r].Count / 2]) + " ms, slowest 1% from " + N(ms[r][ms[r].Count * 99 / 100]) + " ms");
		Check("in view first is not worse", plain[1] / n[1] <= plain[0] / n[0] + 0.05f);
	}
	// can you see somebody change to a detailed body (or back) while you look at them? Walks with the game's own camera, on the sidewalk and past the
	// vendors, with three values of Stay; each change in view becomes a strip of 4 pictures (two before, two after), with its distance and size on the screen
	class Change { public Body b; public string what; public float d, tall; public Vector2 at; public int frame, n; }
	readonly Dictionary<Body, int> had = new Dictionary<Body, int>(); readonly List<Change> changes = new List<Change>(); RenderTexture[] ring; RenderTexture upright; bool swapOn; int strip;
	static readonly float[] stays = { 0f, 3f, 6f }; int rule; readonly int[,] kinds = new int[3, 4]; readonly List<float>[] jump = { new List<float>(), new List<float>(), new List<float>() }; readonly int[] biggest = new int[3];
	IEnumerator SwapFilm()
	{
		three = false; on = false; watch = null; MetaHumanCast mc = MetaHumanCast.Instance; float stay0 = MetaHumanCast.Stay; float[] plain = new float[3], all = new float[3], n = new float[3];
		Vector3 best = you.position; int most = 0; foreach (Body a in Body.All) { if (a == null || !a.name.Contains("Vendor")) continue; int c = 0; foreach (Body b in Body.All) if (b != null && b.name.Contains("Vendor") && Vector3.Distance(a.transform.position, b.transform.position) < 25f) c++; if (c > most) { most = c; best = a.transform.position; } }
		Vector3 market = clearAt; float marketYaw = clearYaw; { Vector3 at; float y1; if (most > 0 && FindObjectOfType<GombeLife>().LongWalk(best, 30f, out at, out y1)) { market = at + Vector3.up * 0.15f; marketYaw = y1; } } Line("most vendors together: " + most + ", walking there from " + market.ToString("0"));
		ring = new RenderTexture[4]; for (int i = 0; i < 4; i++) ring[i] = new RenderTexture(Screen.width, Screen.height, 0); upright = new RenderTexture(Screen.width, Screen.height, 0); Coroutine film = StartCoroutine(SwapPictures());
		for (int k = 0; k < 12; k++)
		{
			rule = k % 3; MetaHumanCast.Stay = stays[rule]; bool m = k / 3 % 2 == 1; float yaw = m ? marketYaw : clearYaw; swapOn = false; bp.cameraOverride = false; bp.player.Teleport(m ? market : clearAt, yaw); bp.rig.enabled = true; bp.rig.SetTarget(you, false); bp.rig.SetYaw(yaw); bp.rig.SetPitch(11f);
			yield return For(1.5f); had.Clear(); swapOn = true;
			for (float t = 0; t < 11f; t += Time.deltaTime)
			{
				Keys(t > 7f && t < 8.6f ? 0.7f : 0f, 1f, t > 3.5f && t < 6f); Camera c = Camera.main; float half = MetaHumanCast.HalfWidth(c);
				foreach (Body b in Body.All) { if (b == null || b.transform == you || !b.isActiveAndEnabled || Vector3.Distance(c.transform.position, b.transform.position) > 15f || !MetaHumanCast.InView(c.transform, half, b.transform.position, 0f)) continue; all[rule]++; if (b.mh == null) plain[rule]++; }
				n[rule]++; yield return null;
			}
			Keys(0, 0); swapOn = false; for (int i = 0; i < 4; i++) yield return null;
		}
		StopCoroutine(film); MetaHumanCast.Stay = stay0; bp.cameraOverride = true;
		for (int r = 0; r < 3; r++) { jump[r].Sort(); Line("stay " + N(stays[r], "0") + " m: in 44 s and in plain view " + kinds[r, 0] + " got a detailed body, " + kinds[r, 1] + " lost it, " + kinds[r, 2] + " far to full, " + kinds[r, 3] + " full to far; tallest " + biggest[r] + " px; picture change against the frame before: middle " + (jump[r].Count > 0 ? N(jump[r][jump[r].Count / 2]) + "x, most " + N(jump[r][jump[r].Count - 1]) + "x" : "-") + "; closer than 15 m without a detailed body " + N(plain[r] / n[r]) + " of " + N(all[r] / n[r])); }
		Check("the walks saw people", all[0] > 0 && all[1] > 0 && all[2] > 0);
	}
	void SwapWatch()
	{
		if (!swapOn) return; Camera c = Camera.main; float half = MetaHumanCast.HalfWidth(c);
		foreach (Body b in Body.All)
		{
			if (b == null || b.transform == you || !b.isActiveAndEnabled) continue; int now = b.mh == null ? 0 : MetaHumanCast.Instance.HasFarBody(b) ? 1 : 2, was; bool known = had.TryGetValue(b, out was); had[b] = now; if (!known || was == now) continue;
			Vector3 mid0 = b.transform.position + Vector3.up * 0.9f;   // (people stand on their own zero point)
		 float d = Vector3.Distance(c.transform.position, mid0); if (!MetaHumanCast.InView(c.transform, half, mid0, 0f)) continue;
			bool hidden = false; foreach (RaycastHit h in Physics.RaycastAll(c.transform.position, mid0 + Vector3.up * 0.4f - c.transform.position, Mathf.Max(0f, d - 0.4f), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) if (h.collider.GetComponentInParent<Body>() == null) { hidden = true; break; } if (hidden) continue;
			float tall = c.WorldToScreenPoint(mid0 + Vector3.up * 0.9f).y - c.WorldToScreenPoint(mid0 - Vector3.up * 0.9f).y; int kind = was == 0 ? 0 : now == 0 ? 1 : now == 2 ? 2 : 3; kinds[rule, kind]++; biggest[rule] = Mathf.Max(biggest[rule], (int)tall);
			changes.Add(new Change { b = b, what = new[] { "gets", "loses", "full", "far" }[kind], d = d, tall = tall, at = c.WorldToScreenPoint(mid0), frame = Time.frameCount, n = rule });
		}
	}
	IEnumerator SwapPictures()
	{
		WaitForEndOfFrame end = new WaitForEndOfFrame(); Texture2D whole = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
		while (true)
		{
			yield return end; ScreenCapture.CaptureScreenshotIntoRenderTexture(ring[Time.frameCount % 4]);
			for (int i = changes.Count - 1; i >= 0; i--)
			{
				Change g = changes[i]; if (Time.frameCount < g.frame + 1) continue; changes.RemoveAt(i); if (Time.frameCount > g.frame + 1) continue;
				int side = Mathf.Clamp((int)(g.tall * 1.3f), 64, Screen.height), x = Mathf.Clamp((int)g.at.x - side / 2, 0, Screen.width - side), y = Mathf.Clamp((int)g.at.y - side / 2, 0, Screen.height - side); Texture2D tex = new Texture2D(side * 4, side, TextureFormat.RGB24, false);
				for (int k = 0; k < 4; k++) { RenderTexture from = ring[(g.frame - 2 + k) % 4]; if (SystemInfo.graphicsUVStartsAtTop) Graphics.Blit(from, upright, new Vector2(1, -1), new Vector2(0, 1)); else Graphics.Blit(from, upright); RenderTexture.active = upright; whole.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0); RenderTexture.active = null; tex.SetPixels(side * k, 0, side, side, whole.GetPixels(x, y, side, side)); }
				tex.Apply(); Color32[] p = tex.GetPixels32(); float a = 0f, b = 0f; for (int v = 0; v < side; v++) for (int u = 0; u < side; u++) { Color32 q0 = p[v * side * 4 + u], q1 = p[v * side * 4 + side + u], q2 = p[v * side * 4 + side * 2 + u]; a += Mathf.Abs(q1.r - q0.r) + Mathf.Abs(q1.g - q0.g) + Mathf.Abs(q1.b - q0.b); b += Mathf.Abs(q2.r - q1.r) + Mathf.Abs(q2.g - q1.g) + Mathf.Abs(q2.b - q1.b); }
				float j = b / Mathf.Max(a, side * side * 0.3f); jump[g.n].Add(j); File.WriteAllBytes(Path.Combine(dir, "stay" + (int)stays[g.n] + "_" + g.what + "_" + g.d.ToString("00") + "m_" + (int)g.tall + "px_" + N(j, "0.0") + "x_" + (strip++).ToString("000") + ".png"), tex.EncodeToPNG()); Destroy(tex);
			}
		}
	}
	// women in a pagne, close by: walking, hurrying in the rain, knocked down and getting up again (nobody in a pagne sits in this game)
	IEnumerator Pagnes()
	{
		three = false; bp.cameraOverride = true; GombeLife life = FindObjectOfType<GombeLife>(); int seen = 0; frameAll = frameHad = 0; yield return For(1f);
		for (int k = 0; k < 2; k++)
		{
			Body best = null;
			for (float wait = 0f; wait < 20f && best == null; wait += 0.5f)
			{
				yield return For(0.5f); float bd = 1e9f;
				foreach (MetaHumanWear.Set s in MetaHumanWear.All)
				{
					if (s.skirt == null || !s.skirt.gameObject.activeInHierarchy) continue;
					foreach (Body b in Body.All) { if (b == null || b.mh == null || b == lastSeen || b.name.Contains("Vendor") || b.mh.MeasuredSpeed < 0.5f || !s.skirt.transform.IsChildOf(b.mh.transform)) continue; float d = (b.transform.position - you.position).sqrMagnitude; if (d < bd) { bd = d; best = b; } }
				}
			}
			if (best == null) { Line("no walking woman in a pagne near you now"); continue; }
			if (k == 1)   // the same woman first in her simple body (the one seen from far away)
			{
				MetaHumanCast mc = MetaHumanCast.Instance; float range = mc.range; mc.range = 0f; watch = best.transform; mid = watch.position; viewYaw = watch.eulerAngles.y; Clear(); for (float t = 0; t < 1f && best.mh != null; t += Time.deltaTime) yield return null;
				Line("simple body from picture " + frame + (best.mh == null ? "" : " (NOT simple)")); on = true; int a0 = frameAll, h0 = frameHad; for (int part = 0; part < 6; part++) { Clear(); yield return Beside(best, 0.5f); } on = false; frameAll = a0; frameHad = h0; mc.range = range; for (float t = 0; t < 3f && best != null && best.mh == null; t += Time.deltaTime) yield return Beside(best, 0.05f); frameAll = a0; frameHad = h0; if (best == null) continue;
			}
			seen++; lastSeen = best; watch = best.transform; mid = watch.position; viewYaw = watch.eulerAngles.y; Clear(); on = true; yield return Beside(best, 1.5f);
			bool rain = Weather.Instance != null && Weather.Instance.raining; if (Weather.Instance != null) Weather.Instance.raining = true; yield return Beside(best, 1.5f); Clear(); if (Weather.Instance != null) Weather.Instance.raining = rain;
			if (best != null) life.KnockDownTransform(best.transform); Line("knocked down at picture " + frame); yield return Beside(best, 9.5f); on = false; Line("of " + (frameAll) + " frames, she had the detailed body in " + frameHad);
		}
		Check("women in a pagne were filmed in the detailed body", seen > 0 && frameHad > frameAll * 0.95f);
	}
	int frameAll, frameHad;
	// the game's own camera goes along with her, so she stays the nearest person in view and keeps the detailed body
	IEnumerator Beside(Body b, float s)
	{
		for (float t = 0; t < s && b != null; t += Time.deltaTime)
		{
			Vector3 look = b.transform.position; cam.transform.position = look + Quaternion.Euler(0, viewYaw + 90f, 0) * Vector3.forward * 4.6f + Vector3.up * 0.6f; cam.transform.LookAt(look); frameAll++; if (b.mh != null) frameHad++; yield return null;
		}
	}
	// a wall or a pole between her and the camera: film from the other side
	void Clear()
	{
		if (watch == null) return; Vector3 p = watch.position + Vector3.up * 0.4f; float Free(float yaw) { float d = 5f; foreach (RaycastHit h in Physics.RaycastAll(p, Quaternion.Euler(0, yaw + 90f, 0) * Vector3.forward, 5f)) if (!h.collider.isTrigger && h.collider.GetComponentInParent<Body>() == null) d = Mathf.Min(d, h.distance); return d; }
		if (Free(viewYaw + 180f) > Free(viewYaw) + 0.1f) viewYaw += 180f;
	}
	// what the pagnes (with the work on their cloth), scarves, basins and the crowd's soft light cost, and what it costs to move the
	// detailed people out of view too: in turns, in the same walk (so a busy computer slows all three)
	IEnumerator Cost()
	{
		three = false; on = false; bp.cameraOverride = false; string[] name = { "without the new clothes and light", "with them", "with them, people out of view not moved" }; List<float>[] ms = { new List<float>(), new List<float>(), new List<float>() }; int sync = QualitySettings.vSyncCount, cap = Application.targetFrameRate; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; int worn = 0, turns = 0, drawn = 0; PagneCloth.Ticks = 0; PagneCloth.Runs = 0;
		for (int k = 0; k < 36; k++)
		{
			int r = (k + k / 3) % 3; CrowdBaker.SoftPeople = r > 0; Culled(r == 2);
			Keys(0, k % 12 == 11 ? -1 : 1); float last = -1f; bool seen = false;
			for (float t = 0; t < 1.6f; t += Time.unscaledDeltaTime)
			{
				if (Clothes(r > 0)) seen = true; if (r > 0) drawn++;
				yield return null; float now = Time.realtimeSinceStartup; if (last >= 0f && t > 0.3f) ms[r].Add((now - last) * 1000f); last = now;
			}
			turns++; if (seen) worn++;
		}
		Keys(0, 0); CrowdBaker.SoftPeople = true; Culled(false); Clothes(true);
		QualitySettings.vSyncCount = sync; Application.targetFrameRate = cap; bp.cameraOverride = true; foreach (List<float> l in ms) l.Sort(); float Mid(int r) { return ms[r][ms[r].Count / 2]; }
		for (int r = 0; r < 3; r++) Line(name[r] + ": frame time middle " + N(Mid(r)) + " ms, slowest 1% from " + N(ms[r][ms[r].Count * 99 / 100]) + " ms (" + ms[r].Count + " frames)"); Line("one pagne takes " + N(PagneCloth.Runs == 0 ? 0f : (float)(PagneCloth.Ticks * 1000.0 / System.Diagnostics.Stopwatch.Frequency / PagneCloth.Runs), "0.000") + " ms a frame; " + N(PagneCloth.Runs / Mathf.Max(drawn, 1f), "0.0") + " worn on detailed people at a time"); Line("pagnes worn near you in " + worn + " of " + turns + " turns; a new body takes at most " + N(MetaHumanCast.BeginMs) + " ms");
		Check("the new clothes and light cost less than 0.5 ms", Mid(1) - Mid(0) < 0.5f); Check("moving people out of view costs less than 0.5 ms", Mid(1) - Mid(2) < 0.5f);
	}
	static bool Clothes(bool show)   // true = somebody wears a pagne
	{
		bool any = false;
		foreach (MetaHumanWear.Set s in MetaHumanWear.All) if (s.skirt != null) { any |= s.skirt.gameObject.activeInHierarchy; s.skirt.enabled = show; s.cloth.enabled = show; foreach (Renderer x in s.scarfR) x.enabled = show; foreach (Renderer x in s.load.GetComponentsInChildren<Renderer>(true)) x.enabled = show; }
		return any;
	}
	static void Culled(bool yes) { foreach (MetaHumanMotion m in Resources.FindObjectsOfTypeAll<MetaHumanMotion>()) if (m.gameObject.scene.IsValid() && !m.you) { Animator a = m.GetComponent<Animator>(); if (a != null) a.cullingMode = yes ? AnimatorCullingMode.CullUpdateTransforms : AnimatorCullingMode.AlwaysAnimate; } }
	IEnumerator People()
	{
		three = false; bp.cameraOverride = true; yield return For(1f);
		foreach (bool woman in new[] { false, true, false, true })
		{
			Body best = null; float bd = 1e9f; for (float wait = 0f; wait < 15f && best == null; wait += 0.5f) { yield return For(0.5f); foreach (Body b in Body.All) { if (b == null || b.mh == null || b.transform == you || b.mh.woman != woman || b.mh.MeasuredSpeed < 0.5f || b == lastSeen) continue; float d = (b.transform.position - you.position).sqrMagnitude; if (d < bd) { bd = d; best = b; } } }
			if (best == null) { Line("no walking " + (woman ? "woman" : "man") + " near you now"); continue; }
			lastSeen = best; watch = best.transform; mid = watch.position; viewYaw = watch.eulerAngles.y; on = true; for (float t = 0; t < 4f && best != null && best.mh != null; t += Time.deltaTime) yield return null; on = false;
		}
	}
	Body lastSeen;

	// ---- every frame, after everything has moved: measure, then film ----
	float flatSpeed; Vector3 lastYou; readonly List<Transform> bones = new List<Transform>(); readonly List<Quaternion> lq = new List<Quaternion>(); readonly List<Vector3> lw = new List<Vector3>(); MetaHumanMotion mo; int snaps, measured, slideN, plantN; float plant; int plantFast; readonly List<string> plantWhen = new List<string>(); readonly List<string> snapWhen = new List<string>(); Vector3 clearAt; float clearYaw; readonly bool[] wasPl = new bool[2]; readonly Vector3[] lastAnk = new Vector3[2]; float worst, slide, slideMax, sink, high; string worstAt = ""; readonly Vector3[] lastFoot = new Vector3[2]; readonly bool[] wasOn = new bool[2];
	int round; readonly List<string> lifted = new List<string>(); static readonly Collider[] near = new Collider[32];
	// the player far above the street, or pushing without getting on: what is there?
	void Lifted()
	{
		float g; Vector3 p = you.position; if (!MetaHumanCast.GroundOf(p, out g)) return; bool up = p.y - g > 0.25f, stuck = pc.testMove.magnitude > 0.2f && flatSpeed < 0.1f;
		if ((!up && !stuck) || frame % 5 != 0 || lifted.Count >= 24) return;
		string what = ""; int n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * 0.3f, p + Vector3.up * 1.5f, 0.5f, near, Physics.AllLayers, QueryTriggerInteraction.Ignore);
		for (int i = 0; i < n; i++) { Collider c = near[i]; if (c.transform.IsChildOf(you)) continue; Bounds b = c.bounds; what += " [" + c.transform.root.name + "/" + c.name + " " + c.GetType().Name + (c.attachedRigidbody != null ? " body" : "") + " " + N(b.min.y - p.y) + ".." + N(b.max.y - p.y) + "]"; }
		lifted.Add("f" + frame + (up ? " up " + N(p.y - g) : "") + (stuck ? " stuck" : "") + (pc.Grounded ? " stands" : " in the air") + " going " + N(flatSpeed, "0.0") + what);
	}
	void ResetStats() { lifted.Clear(); snaps = measured = slideN = plantN = 0; plant = 0f; plantFast = 0; plantWhen.Clear(); snapWhen.Clear(); worst = slide = slideMax = sink = high = 0f; worstAt = ""; }
	void Stats(string part)
	{
		if (measured == 0) { if (part != "people" && part != "near" && part != "swap" && part != "cost" && part != "pagne") Check("something was measured in this part", false); return; } bool strict = !MetaHumanMotion.OldMotion;
		string s = "joints that snap: " + snaps + " in " + measured + " frames" + (worstAt != "" ? " (worst " + worstAt + ")" : "") + "; standing foot slides " + N(slideN > 0 ? slide / slideN : 0f, "0.000") + " m/s on average (all moments near the ground), planted foot " + (plantN > 0 ? N(plant / plantN, "0.000") + " m/s" : "-");
		if (strict) Check(s, snaps <= 6 && (plantN == 0 || plant / plantN < 0.1f)); else Line(s);
		if (lifted.Count > 0) Line("  off the street: " + string.Join("; ", lifted.ToArray()));
		if (snaps > 0) Line("  snaps: " + string.Join("; ", snapWhen.ToArray()));
		if (plantFast > 0) Line("  planted foot faster than 0.35 m/s: " + plantFast + " of " + plantN + ": " + string.Join("; ", plantWhen.ToArray()));
	}
	string stateWas = ""; Vector3 Along(int i) { return bones[i].childCount > 0 ? bones[i].InverseTransformDirection(bones[i].GetChild(0).position - bones[i].position).normalized : Vector3.up; }   // (along the bone)
	void Measure()
	{
		float dt = Time.deltaTime; if (dt <= 0f) return; Vector3 d = you.position - lastYou; d.y = 0; lastYou = you.position; float sp = d.magnitude / dt; flatSpeed = sp < 20f ? Mathf.Lerp(flatSpeed, sp, 0.5f) : 0f;
		Body b = you.GetComponent<Body>(); if (b == null || b.mh == null || !on) return; Lifted();
		if (mo != b.mh) { mo = b.mh; bones.Clear(); lq.Clear(); lw.Clear(); Animator an = mo.GetComponent<Animator>(); for (HumanBodyBones hb = 0; hb < HumanBodyBones.LeftThumbProximal; hb++) { Transform t = an.GetBoneTransform(hb); if (t == null || hb == HumanBodyBones.LeftEye || hb == HumanBodyBones.RightEye || hb == HumanBodyBones.Jaw) continue; bones.Add(t); lq.Add(t.rotation); lw.Add(Vector3.zero); } measured = 0; return; }
		measured++;
		for (int i = 0; i < bones.Count; i++)
		{
			float a; Vector3 ax; (bones[i].rotation * Quaternion.Inverse(lq[i])).ToAngleAxis(out a, out ax); if (a > 180f) a -= 360f; Vector3 w = ax * (a / dt); if (float.IsNaN(w.x) || float.IsInfinity(w.x)) w = Vector3.zero;
			float ch = (w - lw[i]).magnitude; if (measured > 4 && ch > 2200f) { snaps++; if (snapWhen.Count < 16) snapWhen.Add("f" + frame + " " + bones[i].name + " " + N(ch, "0") + " turned " + N(a, "0") + " (its direction " + N(Vector3.Angle(lq[i] * Along(i), bones[i].rotation * Along(i)), "0") + ") BEFORE " + stateWas + " NOW L " + mo.Gait.State(0) + " R " + mo.Gait.State(1)); if (ch > worst) { worst = ch; worstAt = bones[i].name + " " + N(ch, "0") + " deg/s = " + N(ch * dt, "0.0") + " degrees in a frame of " + N(dt * 1000f, "0.0") + " ms, at frame " + frame + ", going " + N(flatSpeed, "0.0") + " m/s, " + mo.FightMove; } } lw[i] = w; lq[i] = bones[i].rotation;
		}
		stateWas = "L " + mo.Gait.State(0) + " R " + mo.Gait.State(1);
		Animator ani = mo.GetComponent<Animator>(); float root = mo.transform.position.y;
		for (int k = 0; k < 2; k++)
		{
			Transform t = ani.GetBoneTransform(k == 0 ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes); if (t == null) continue; float g; bool onG = MetaHumanCast.GroundOf(t.position, out g) && t.position.y - g < 0.045f;
			if (onG && wasOn[k]) { Vector3 m = t.position - lastFoot[k]; m.y = 0; float v = m.magnitude / dt; if (v < 12f) { slide += v; slideN++; slideMax = Mathf.Max(slideMax, v); } } wasOn[k] = onG;
			if (mo.Walks && mo.GaitShown > 0.98f) { bool pl = mo.Gait.Planted(k); if (pl && wasPl[k]) { Vector3 m = t.position - lastFoot[k]; m.y = 0; if (m.magnitude / dt < 12f) { float pv = m.magnitude / dt; plant += pv; plantN++; if (pv > 0.35f) { plantFast++; if (plantWhen.Count < 14) plantWhen.Add("f" + frame + (k == 0 ? "L " : "R ") + N(pv, "0.0") + " (" + mo.FightMove + ", going " + N(flatSpeed, "0.0") + ", step " + N(mo.Lunge, "0.0") + ")"); } } } wasPl[k] = pl; }
			lastFoot[k] = t.position;
		}
	}
	void LateUpdate()
	{
		Measure(); SwapWatch();
	}
	// the picture is taken when the frame is finished: earlier, the skin still has the pose of the frame before (the hair sank into the head)
	IEnumerator Camera2() { WaitForEndOfFrame end = new WaitForEndOfFrame(); while (true) { yield return end; if (on && Time.frameCount % 2 == 0) Picture(); } }
	void Picture()
	{
		if (watch != null) { Vector3 p = watch.position; mid = new Vector3(p.x, Mathf.Lerp(mid.y, p.y, 0.25f), p.z); }
		float feet = mid.y; float gy; if (watch != null && watch == you && MetaHumanCast.GroundOf(watch.position, out gy)) feet = Mathf.Min(feet, gy + 0.3f);
		Vector3 pos0 = cam.transform.position; Quaternion rot0 = cam.transform.rotation; float fov = cam.fieldOfView; string file = Path.Combine(dir, "f" + (frame++).ToString("00000") + ".jpg");
		if (close && mo != null && mo.Head != null)
		{
			cam.fieldOfView = 24f; Vector3 look = mo.Head.position + Vector3.up * 0.05f, e = look + Quaternion.Euler(0, you.eulerAngles.y + 20f, 0) * Vector3.forward * 0.85f; float near = cam.nearClipPlane; cam.nearClipPlane = 0.05f; Shot(e, look, wide, wideTex, 0, 1280, 720); cam.nearClipPlane = near;
			wideTex.Apply(); File.WriteAllBytes(file, wideTex.EncodeToJPG(88));
		}
		else if (three)
		{
			cam.fieldOfView = 34f; Vector3 look = new Vector3(mid.x, mid.y - lookDown, mid.z); float[] at = { 0f, 90f, 180f };
			for (int c = 0; c < 3; c++) { Vector3 e = look + Quaternion.Euler(0, viewYaw + at[c], 0) * Vector3.forward * 4.1f + Vector3.up * 0.25f; Shot(e, look, rt, row, W * c, W, H); }
			row.Apply(); File.WriteAllBytes(file, row.EncodeToJPG(88));
		}
		else
		{
			if (bp.cameraOverride) { cam.fieldOfView = 40f; Vector3 look = new Vector3(mid.x, mid.y - lookDown, mid.z); Vector3 e = look + Quaternion.Euler(0, viewYaw + (watch == null ? -90f : 90f), 0) * Vector3.forward * (watch == null ? 5.4f : 4.6f) + Vector3.up * 0.6f; Shot(e, look, wide, wideTex, 0, 1280, 720); }
			else { Texture2D real = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(file, real.EncodeToJPG(88)); Destroy(real); cam.transform.SetPositionAndRotation(pos0, rot0); return; }   // (what the player sees, with the map and the texts)
			wideTex.Apply(); File.WriteAllBytes(file, wideTex.EncodeToJPG(88));
		}
		cam.transform.SetPositionAndRotation(pos0, rot0); cam.fieldOfView = fov;
	}
	const float lookDown = -0.95f;   // (the person's position is at the feet)
	void Shot(Vector3 e, Vector3 look, RenderTexture target, Texture2D into, int x, int w, int h)
	{
		cam.transform.SetPositionAndRotation(e, Quaternion.LookRotation(look - e)); RenderTexture o = cam.targetTexture; cam.targetTexture = target; cam.Render(); RenderTexture.active = target; into.ReadPixels(new Rect(0, 0, w, h), x, 0); RenderTexture.active = null; cam.targetTexture = o;
	}
}
