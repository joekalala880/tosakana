using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Renders a picture of the two MetaHuman prefabs side by side (Downloads/Tosakana_Files/81_metahumans_in_unity.png)
public static class MetaHumanPreview
{
	public static void Render()
	{
		var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
		GameObject sun = new GameObject("Sun");
		Light l = sun.AddComponent<Light>();
		l.type = LightType.Directional;
		l.intensity = 1.4f;
		l.shadows = LightShadows.Soft;
		sun.transform.rotation = Quaternion.Euler(35f, 150f, 0f);
		RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
		RenderSettings.ambientSkyColor = new Color(0.6f, 0.65f, 0.75f);
		RenderSettings.ambientEquatorColor = new Color(0.45f, 0.45f, 0.45f);
		RenderSettings.ambientGroundColor = new Color(0.25f, 0.22f, 0.2f);
		float x = -0.45f;
		foreach (string p in MetaHumanSetup.People)
		{
			GameObject pre = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/MetaHumans/" + p + "/MetaHuman " + p + ".prefab");
			if (pre == null) continue;
			GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(pre);
			g.transform.position = new Vector3(x, 0, 0);
			// a pose: Joel walking, Nzola with her fists up (MetaHumanMotion)
			MetaHumanMotion mo = g.GetComponent<MetaHumanMotion>();
			if (mo != null && mo.Init())
			{
				if (p == "Joel") { mo.speed = 1.5f; mo.pose = MetaHumanMotion.Pose.Walk; mo.Apply(0.55f); }
				else { mo.pose = MetaHumanMotion.Pose.Jab; mo.poseTime = 0.5f; mo.Apply(0f); }
				Debug.Log("MHPREVIEW " + p + " posed");
			}
			Bounds b = new Bounds(g.transform.position, Vector3.zero);
			foreach (Renderer r in g.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
			Debug.Log("MHPREVIEW " + p + " bounds center " + b.center.ToString("F2") + " size " + b.size.ToString("F2"));
			x += 0.9f;
		}
		GameObject camGo = new GameObject("Camera");
		Camera cam = camGo.AddComponent<Camera>();
		cam.backgroundColor = new Color(0.35f, 0.37f, 0.4f);
		cam.clearFlags = CameraClearFlags.SolidColor;
		cam.fieldOfView = 30f;
		foreach (var shot in new[] { new { pos = new Vector3(0, 1.0f, 3.6f), look = new Vector3(0, 0.95f, 0), file = "81_metahumans_in_unity" }, new { pos = new Vector3(0, 1.62f, 1.25f), look = new Vector3(0, 1.58f, 0), file = "82_metahuman_faces" } })
		{
			camGo.transform.position = shot.pos;
			camGo.transform.LookAt(shot.look);
			RenderTexture rt = new RenderTexture(1600, 900, 24);
			cam.targetTexture = rt;
			cam.Render();
			RenderTexture.active = rt;
			Texture2D tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
			tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
			tex.Apply();
			RenderTexture.active = null;
			string dir = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "Downloads/Tosakana_Files");
			File.WriteAllBytes(Path.Combine(dir, shot.file + ".png"), tex.EncodeToPNG());
		}
		// a pose sheet: Joel in each pose, turned three-quarters so arms and legs show
		foreach (MetaHumanMotion m in Object.FindObjectsOfType<MetaHumanMotion>()) Object.DestroyImmediate(m.gameObject);
		GameObject jp = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/MetaHumans/Joel/MetaHuman Joel.prefab");
		string[] labels = { "Idle", "Walk", "Run", "Guard", "Jab", "Kick", "Hit", "Drive" };
		for (int i = 0; i < labels.Length; i++)
		{
			GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(jp);
			g.transform.position = new Vector3((3.5f - i) * 0.95f, 0, 0);
			g.transform.rotation = Quaternion.Euler(0, 55f, 0);
			MetaHumanMotion mo = g.GetComponent<MetaHumanMotion>();
			if (mo == null || !mo.Init()) continue;
			switch (labels[i])
			{
				case "Walk": mo.speed = 1.5f; mo.Apply(0.55f); break;
				case "Run": mo.speed = 6f; mo.Apply(0.13f); break;
				case "Guard": mo.pose = MetaHumanMotion.Pose.Guard; mo.Apply(0f); break;
				case "Jab": mo.pose = MetaHumanMotion.Pose.Jab; mo.poseTime = 0.5f; mo.Apply(0f); break;
				case "Kick": mo.pose = MetaHumanMotion.Pose.Kick; mo.poseTime = 0.5f; mo.Apply(0f); break;
				case "Hit": mo.pose = MetaHumanMotion.Pose.Hit; mo.Apply(0f); break;
				case "Drive": mo.pose = MetaHumanMotion.Pose.Drive; mo.Apply(0f); break;
				default: mo.Apply(0f); break;
			}
		}
		camGo.transform.position = new Vector3(0, 1.1f, 11f);
		camGo.transform.LookAt(new Vector3(0, 0.9f, 0));
		{
			RenderTexture rt = new RenderTexture(1800, 700, 24);
			cam.targetTexture = rt; cam.fieldOfView = 26f; cam.aspect = 1800f / 700f;
			cam.Render();
			RenderTexture.active = rt;
			Texture2D tex = new Texture2D(1800, 700, TextureFormat.RGB24, false);
			tex.ReadPixels(new Rect(0, 0, 1800, 700), 0, 0);
			tex.Apply();
			RenderTexture.active = null;
			string dir = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "Downloads/Tosakana_Files");
			File.WriteAllBytes(Path.Combine(dir, "83_metahuman_poses.png"), tex.EncodeToPNG());
		}
		// the face: calm, blink, talking, smile, angry, hurt
		foreach (MetaHumanMotion m in Object.FindObjectsOfType<MetaHumanMotion>()) Object.DestroyImmediate(m.gameObject);
		{
			GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(jp);
			MetaHumanMotion mo = g.GetComponent<MetaHumanMotion>();
			mo.Init(); mo.faceOn = false; mo.Apply(0f);
			foreach (SkinnedMeshRenderer smr in g.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.forceMatrixRecalculationPerRender = true;
			float[,] ex = { { 0, 0, 0, 0, 0 }, { 0, 1, 0, 0, 0 }, { 0.8f, 0, 0, 0, 0.2f }, { 0.1f, 0.1f, 0.2f, 0, 1 }, { 0, 0.25f, 0.3f, 1, 0 }, { 0.5f, 0.6f, 0.6f, 0.6f, 0 } };
			int n = ex.GetLength(0), w = 320, h = 400;
			Texture2D sheet = new Texture2D(w * n, h, TextureFormat.RGB24, false);
			RenderTexture rt = new RenderTexture(w, h, 24);
			cam.targetTexture = rt; cam.fieldOfView = 24f; cam.aspect = (float)w / h;
			camGo.transform.position = new Vector3(0.1f, 1.7f, 0.72f);
			camGo.transform.LookAt(new Vector3(0, 1.66f, 0));
			for (int i = 0; i < n; i++)
			{
				mo.FaceBones(ex[i, 0], ex[i, 1], ex[i, 2], ex[i, 3], ex[i, 4]);
				cam.Render();
				RenderTexture.active = rt;
				sheet.ReadPixels(new Rect(0, 0, w, h), i * w, 0);
			}
			sheet.Apply();
			RenderTexture.active = null;
			string dir = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "Downloads/Tosakana_Files");
			File.WriteAllBytes(Path.Combine(dir, "84_metahuman_expressions.png"), sheet.EncodeToPNG());
		}
		Debug.Log("MHPREVIEW done");
	}
}
