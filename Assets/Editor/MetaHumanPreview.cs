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
		Debug.Log("MHPREVIEW done");
	}
}
