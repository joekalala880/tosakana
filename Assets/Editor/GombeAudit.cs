using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Version 18: counts what the hand-built Gombe asks the renderer to draw (per tile and by kind of object),
// to find why Gombe is slow (the renderer count, not the triangles, was the measured cost).
public static class GombeAudit
{
	[MenuItem("Tools/Tosakana/Audit Gombe Renderers")]
	public static void Run()
	{
		EditorSceneManager.OpenScene("Assets/Scenes/Gombe.unity", OpenSceneMode.Single);
		Dictionary<string, int> kinds = new Dictionary<string, int>(), movable = new Dictionary<string, int>();
		int total = 0, tiles = 0, tris = 0, worstTile = 0; string worstName = "";
		void Count(GameObject root, ref int tileCount)
		{
			foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
			{
				total++; tileCount++;
				// the kind: the first part of the object's name (or its parent's for "Part" objects)
				Transform t = r.transform;
				string k = t.name;
				while (t.parent != null && t.parent.parent != null && (k.StartsWith("Part") || k == "Cube" || k == "Sphere" || k == "Cylinder" || k == "Capsule" || k.Length < 3)) { t = t.parent; k = t.name; }
				k = new string(k.TakeWhile(ch => !char.IsDigit(ch) && ch != '(').ToArray()).Trim();
				kinds[k] = (kinds.TryGetValue(k, out int v) ? v : 0) + 1;
				// can it be merged? (no script on it or above it that moves it or changes its material)
				bool scripted = r.GetComponentsInParent<MonoBehaviour>(true).Length > 0;
				if (scripted) movable[k] = (movable.TryGetValue(k, out int w) ? w : 0) + 1;
				MeshFilter mf = r.GetComponent<MeshFilter>();
				if (mf != null && mf.sharedMesh != null) tris += mf.sharedMesh.triangles.Length / 3;
			}
		}
		int main = 0;
		foreach (GameObject g in EditorSceneManager.GetActiveScene().GetRootGameObjects()) Count(g, ref main);
		Debug.Log("GOMBE-AUDIT main scene: " + main + " renderers");
		foreach (string path in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scenes/Gombe Tiles" }).Select(AssetDatabase.GUIDToAssetPath))
		{
			var s = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
			int n = 0;
			foreach (GameObject g in s.GetRootGameObjects()) Count(g, ref n);
			tiles++;
			if (n > worstTile) { worstTile = n; worstName = s.name; }
			EditorSceneManager.CloseScene(s, true);
		}
		Debug.Log(string.Format("GOMBE-AUDIT {0} tiles, {1} renderers in all ({2:0} per tile, worst {3}: {4}), {5:N0} triangles", tiles, total, (total - main) / (float)tiles, worstName, worstTile, tris));
		foreach (var kv in kinds.OrderByDescending(k => k.Value).Take(25))
			Debug.Log(string.Format("GOMBE-AUDIT   {0,-28} {1,7} renderers ({2} under a script)", kv.Key, kv.Value, movable.TryGetValue(kv.Key, out int m) ? m : 0));
	}
}
