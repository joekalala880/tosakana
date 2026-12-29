using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

// V20p: the asphalt of the hand-built Gombe is drawn 10 cm above the ground, but only the ground was solid: shoes and tires
// sank 10 cm into the street. Its roads and footways get a collider when the scenes are built (the saved scenes do not change).
// The streamed communes always had solid roads.
class SolidRoads : IProcessSceneWithReport
{
	public int callbackOrder { get { return 20; } }
	public void OnProcessScene(Scene scene, BuildReport report)
	{
		if (!scene.path.Contains("Gombe")) return;
		int n = 0;
		foreach (GameObject root in scene.GetRootGameObjects())
			foreach (MeshFilter f in root.GetComponentsInChildren<MeshFilter>(true))
			{
				if (f.sharedMesh == null || !(f.name.StartsWith("Roads") || f.name.StartsWith("Footways")) || f.GetComponent<Collider>() != null) continue;
				f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh; n++;
			}
		if (n > 0 && report != null) Debug.Log("TOSAKANA-SOLIDROADS " + scene.name + ": " + n);
	}
}
