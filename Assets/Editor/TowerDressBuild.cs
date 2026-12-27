using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

// V20 step 4: the Gombe tower meshes stay out of static batching in builds, so TowerDress can still read their roofs at
// runtime (a statically batched mesh is merged into one unreadable "Combined Mesh"). The towers are a few renderers per
// tile; the SRP batcher draws them cheaply anyway. Runs on every scene the build processes; changes nothing in the editor.
class TowerDressBuild : IProcessSceneWithReport
{
	public int callbackOrder { get { return 0; } }
	public void OnProcessScene(Scene scene, BuildReport report)
	{
		if (report == null) return;   // (entering play mode in the editor: nothing to do)
		int n = 0;
		foreach (GameObject root in scene.GetRootGameObjects())
			foreach (MeshRenderer mr in root.GetComponentsInChildren<MeshRenderer>(true))
			{
				if (!mr.name.StartsWith("Buildings Tower")) continue;
				StaticEditorFlags f = GameObjectUtility.GetStaticEditorFlags(mr.gameObject);
				if ((f & StaticEditorFlags.BatchingStatic) == 0) continue;
				GameObjectUtility.SetStaticEditorFlags(mr.gameObject, f & ~StaticEditorFlags.BatchingStatic);
				n++;
			}
		if (n > 0) Debug.Log("TOSAKANA-TOWERDRESS-BUILD " + scene.name + ": " + n + " tower meshes kept out of static batching");
	}
}
