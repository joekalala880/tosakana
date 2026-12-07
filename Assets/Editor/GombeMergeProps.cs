using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Version 18: hand-built Gombe drew ~43,000 separate objects (measured: Tools > Tosakana > Audit Gombe Renderers):
// palms (leaf + trunk), market stalls (table, goods, umbrella, pole), lamp posts and bulbs, signal poles... each
// a renderer of its own, and the renderer count (not the triangles) made Gombe slow (~5 fps in the built game).
// This merges, in every Gombe tile scene, all props that no script moves or recolors into one mesh per material.
// Colliders stay on the original objects (physics is unchanged); traffic lights and anything under a script stay as they are.
public static class GombeMergeProps
{
	[MenuItem("Tools/Tosakana/Merge Gombe Props")]
	public static void Run()
	{
		const string dir = "Assets/Gombe/Merged";
		if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/Gombe", "Merged");
		int before = 0, after = 0, tiles = 0;
		foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scenes/Gombe Tiles" }))
		{
			string path = AssetDatabase.GUIDToAssetPath(guid);
			var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
			int b = 0, a = 0;
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				Merge(root, dir, scene.name, ref b, ref a);
			}
			before += b; after += a; tiles++;
			EditorSceneManager.SaveScene(scene);
		}
		AssetDatabase.SaveAssets();
		EditorSceneManager.OpenScene("Assets/Scenes/Gombe.unity", OpenSceneMode.Single);   // back to the game scene
		Debug.Log(string.Format("TOSAKANA-GOMBE-MERGE {0} tiles: {1} renderers before, {2} after ({3:0.0}x fewer)", tiles, before, after, before / (float)Mathf.Max(1, after)));
	}

	// mergeable = a plain mesh renderer, nothing scripted on it or above it, and not already one of the tile's merged meshes
	static bool Mergeable(MeshRenderer r)
	{
		if (!r.enabled || r.GetComponentsInParent<MonoBehaviour>(true).Length > 0) return false;
		MeshFilter mf = r.GetComponent<MeshFilter>();
		if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) return false;
		string meshPath = AssetDatabase.GetAssetPath(mf.sharedMesh);
		if (meshPath.StartsWith("Assets/Gombe/")) return false;   // the tile's own merged roads, buildings, roofs...
		return true;
	}

	static void Merge(GameObject root, string dir, string tileName, ref int before, ref int after)
	{
		MeshRenderer[] all = root.GetComponentsInChildren<MeshRenderer>(true);
		before += all.Length;
		Dictionary<Material, List<CombineInstance>> byMat = new Dictionary<Material, List<CombineInstance>>();
		Dictionary<Material, ShadowCastingMode> shadows = new Dictionary<Material, ShadowCastingMode>();
		List<MeshRenderer> merged = new List<MeshRenderer>();
		Matrix4x4 toRoot = root.transform.worldToLocalMatrix;
		foreach (MeshRenderer r in all)
		{
			if (!Mergeable(r)) continue;
			Mesh m = r.GetComponent<MeshFilter>().sharedMesh;
			Material[] mats = r.sharedMaterials;
			for (int s = 0; s < m.subMeshCount && s < mats.Length; s++)
			{
				if (mats[s] == null) continue;
				if (!byMat.TryGetValue(mats[s], out List<CombineInstance> list)) { list = new List<CombineInstance>(); byMat[mats[s]] = list; shadows[mats[s]] = r.shadowCastingMode; }
				list.Add(new CombineInstance { mesh = m, subMeshIndex = s, transform = toRoot * r.transform.localToWorldMatrix });
			}
			merged.Add(r);
		}
		int made = 0;
		foreach (var kv in byMat)
		{
			// chunks of at most ~60,000 vertices each would also work; UInt32 indices keep it to one mesh per material
			Mesh combined = new Mesh { indexFormat = IndexFormat.UInt32, name = tileName + " props " + kv.Key.name };
			combined.CombineMeshes(kv.Value.ToArray(), true, true);
			combined.RecalculateBounds();
			string safe = (tileName + "_" + kv.Key.name).Replace(" ", "_").Replace("/", "_");
			string assetPath = dir + "/" + safe + ".asset";
			AssetDatabase.DeleteAsset(assetPath);
			AssetDatabase.CreateAsset(combined, assetPath);
			GameObject g = new GameObject("Merged Props " + kv.Key.name);
			g.transform.SetParent(root.transform, false);
			g.isStatic = true;
			g.AddComponent<MeshFilter>().sharedMesh = combined;
			MeshRenderer mr = g.AddComponent<MeshRenderer>();
			mr.sharedMaterial = kv.Key;
			mr.shadowCastingMode = shadows[kv.Key];
			made++;
		}
		// the originals keep their colliders; they just stop drawing (and empty leftovers are removed)
		foreach (MeshRenderer r in merged)
		{
			GameObject go = r.gameObject;
			MeshFilter mf = go.GetComponent<MeshFilter>();
			Object.DestroyImmediate(r);
			if (mf != null) Object.DestroyImmediate(mf);
			if (go.transform.childCount == 0 && go.GetComponents<Component>().Length == 1) Object.DestroyImmediate(go);
		}
		after += all.Length - merged.Count + made;
	}
}
