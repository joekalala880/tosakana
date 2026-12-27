using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// The motion lab (V20): before / after film of the people's walking, with the game's own MetaHuman and MetaHumanMotion code.
// Left: the V19c movement (muscles written by script, root at the ground). Right: motion capture (Quaternius UAL, CC0) + foot IK.
// Both walk over flat ground, up a 15 cm curb, along the sidewalk, down a 15 % slope, then jog. Frames -> out/<shot>/f_0000.png.
public static class MotionLab
{
	const float FPS = 30f;
	static string Out { get { return Path.Combine(Directory.GetCurrentDirectory(), "out"); } }

	public static void Run()
	{
		try { LocomotionSetup.Ensure(); Film(); }
		catch (System.Exception e) { Debug.Log("MOTIONLAB FAILED " + e); EditorApplication.Exit(1); }
		EditorApplication.Exit(0);
	}

	static GameObject Box(string n, Vector3 c, Vector3 size, Quaternion r, Color col)
	{
		GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = n;
		g.transform.SetPositionAndRotation(c, r); g.transform.localScale = size;
		Material m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.color = col; m.SetFloat("_Smoothness", 0.15f);
		g.GetComponent<Renderer>().sharedMaterial = m;
		return g;
	}

	// the ground height under a point, like the game (the street / sidewalk / ground colliders)
	static float Ground(Vector3 p)
	{
		float best = -99f;   // the highest world surface under the point (never a person)
		foreach (RaycastHit h in Physics.RaycastAll(new Vector3(p.x, 20f, p.z), Vector3.down, 40f))
			if (h.collider.GetComponentInParent<Animator>() == null && h.point.y > best) best = h.point.y;
		return best < -98f ? 0f : best;
	}

	static void Film()
	{
		EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
		Color asphalt = new Color(0.20f, 0.20f, 0.21f), concrete = new Color(0.55f, 0.53f, 0.50f), earth = new Color(0.45f, 0.33f, 0.24f);
		Box("Road", new Vector3(0, -0.05f, -7), new Vector3(12, 0.1f, 26), Quaternion.identity, asphalt);
		Box("Sidewalks curb", new Vector3(0, 0.075f, 9.5f), new Vector3(12, 0.15f, 7f), Quaternion.identity, concrete);       // z 6..13: 15 cm up
		float slope = Mathf.Atan(0.15f) * Mathf.Rad2Deg, len = 10f;
		Vector3 top = new Vector3(0, 0.15f, 13f), dir = new Vector3(0, -Mathf.Sin(slope * Mathf.Deg2Rad), Mathf.Cos(slope * Mathf.Deg2Rad));
		Box("Ground slope", top + dir * len * 0.5f + new Vector3(0, -0.05f, 0), new Vector3(12, 0.1f, len), Quaternion.Euler(slope, 0, 0), earth);   // 15 % down
		Vector3 bottom = top + dir * len;
		Box("Ground flat", new Vector3(0, bottom.y - 0.05f, bottom.z + 15f), new Vector3(12, 0.1f, 30f), Quaternion.identity, earth);
		Physics.SyncTransforms();

		GameObject sun = new GameObject("Sun"); Light l = sun.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.6f; l.shadows = LightShadows.Soft;
		sun.transform.rotation = Quaternion.Euler(42, -35, 0); l.color = new Color(1f, 0.95f, 0.86f);
		RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = new Color(0.55f, 0.62f, 0.75f);
		RenderSettings.ambientEquatorColor = new Color(0.45f, 0.43f, 0.40f); RenderSettings.ambientGroundColor = new Color(0.25f, 0.22f, 0.2f);

		MetaHumanLibrary lib = AssetDatabase.LoadAssetAtPath<MetaHumanLibrary>("Assets/ThirdParty/MetaHumans/Resources/MetaHumanLibrary.asset");
		MetaHumanMotion Make(float x, bool mocap)
		{
			GameObject go = (GameObject)Object.Instantiate(lib.man);
			go.name = mocap ? "After" : "Before";
			go.transform.position = new Vector3(x, 0, 0);
			MetaHumanMotion mo = go.GetComponent<MetaHumanMotion>();
			mo.noMocap = !mocap; mo.idleKind = 0f; mo.speed = -1f;
			mo.Init();
			Animator a = go.GetComponent<Animator>(); if (a.enabled) { a.cullingMode = AnimatorCullingMode.AlwaysAnimate; a.Rebind(); a.Update(0f); }
			// (a lab run has no player loop: make each camera render skin the mesh from the bones, as the game does every frame)
			foreach (SkinnedMeshRenderer sm in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { sm.forceMatrixRecalculationPerRender = true; sm.updateWhenOffscreen = true; }
			Debug.Log("MOTIONLAB " + go.name + ": mocap " + mo.Mocap);
			return mo;
		}
		MetaHumanMotion before = Make(-0.65f, false), after = Make(0.65f, true);
		MetaHumanMotion[] both = { before, after };

		GameObject camGo = new GameObject("Camera"); Camera cam = camGo.AddComponent<Camera>(); cam.fieldOfView = 38f; cam.nearClipPlane = 0.05f;
		cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.62f, 0.72f, 0.84f);
		RenderTexture rt = new RenderTexture(1280, 720, 24) { antiAliasing = 4 }; cam.targetTexture = rt;
		Texture2D tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);

		// the walk: stand 1.5 s, walk 1.35 m/s over the curb and down the slope, stand 1 s, jog 3.2 m/s
		float[] at = { 0f, 0f }; int frame = 0;
		string dirSide = Path.Combine(Out, "side"), dirFeet = Path.Combine(Out, "feet");
		Directory.CreateDirectory(dirSide); Directory.CreateDirectory(dirFeet);
		float t = 0f, dt = 1f / FPS, maxFloat = 0f, maxSink = 0f; int ikFrames = 0;
		float[] worstFloat = new float[2], worstSink = new float[2];
		while (t < 26f)
		{
			float v = t < 1.5f ? 0f : t < 18f ? 1.35f : t < 19f ? 0f : 3.2f;
			for (int i = 0; i < 2; i++)
			{
				at[i] += v * dt;
				Transform tr = both[i].transform;
				Vector3 p = new Vector3(tr.position.x, 0, at[i]);
				p.y = Ground(p + Vector3.up * 2f);   // the root stands on the ground under it (the game's V20 MetaHumanCast.Follow)
				tr.SetPositionAndRotation(p, Quaternion.identity);
				both[i].SetPose(MetaHumanMotion.Pose.Walk);
				Animator a = tr.GetComponent<Animator>(); if (a.enabled) a.Update(dt);
				both[i].Apply(dt);
				// how far each foot is from the ground under it while it should stand on it (the lower foot of the two)
				Animator an = tr.GetComponent<Animator>();
				float low = float.MaxValue, gr = 0f;
				foreach (HumanBodyBones fb in new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot })
				{
					Transform f = an.GetBoneTransform(fb); float g = Ground(f.position + Vector3.up * 1.5f);
					if (f.position.y - g < low) { low = f.position.y - g; gr = g; }
				}
				float ankle = 0.085f;   // the ankle joint stands about 8.5 cm above the sole
				float gap = low - ankle;
				if (t > 2f) { worstFloat[i] = Mathf.Max(worstFloat[i], gap); worstSink[i] = Mathf.Min(worstSink[i], gap); }
			}
			// side camera follows; the second film looks at the feet
			float zc = (at[0] + at[1]) * 0.5f;
			Vector3 look = new Vector3(0, Ground(new Vector3(0, 3, zc)) + 0.95f, zc);
			cam.transform.position = look + new Vector3(5.2f, 0.45f, -1.2f); cam.transform.LookAt(look);
			Save(cam, rt, tex, Path.Combine(dirSide, "f_" + frame.ToString("0000") + ".jpg"));
			Vector3 feet = new Vector3(0.65f, Ground(new Vector3(0.65f, 3, at[1])) + 0.25f, at[1]);
			cam.transform.position = feet + new Vector3(2.0f, 0.25f, -0.9f); cam.transform.LookAt(feet);
			Save(cam, rt, tex, Path.Combine(dirFeet, "f_" + frame.ToString("0000") + ".jpg"));
			frame++; t += dt;
		}
		Debug.Log(string.Format(CultureInfo.InvariantCulture, "MOTIONLAB done: {0} frames; lowest foot vs ground: before {1:0} to {2:0} cm, after {3:0} to {4:0} cm (+ = in the air, - = in the ground)",
			frame, worstSink[0] * 100f, worstFloat[0] * 100f, worstSink[1] * 100f, worstFloat[1] * 100f));
	}

	static void Save(Camera cam, RenderTexture rt, Texture2D tex, string path)
	{
		cam.Render(); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); RenderTexture.active = null;
		File.WriteAllBytes(path, tex.EncodeToJPG(90));
	}
}
