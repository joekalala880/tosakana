using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// The skin under shoes and trousers is never seen. The skin of the feet is inside the shoes and is never seen, but when the toes bend it came through them. It is left out of the
// body mesh: every triangle that belongs to the foot bones and lies well below the edge of the shoe.
public static class MetaHumanClothes
{
	const float Below = 0.015f;   // (m) under the shoe's edge: the ankle skin still goes into the shoe

	public static Mesh Cut(SkinnedMeshRenderer body, SkinnedMeshRenderer shoes, int shoeSub)
	{
		Mesh src = body.sharedMesh, sh = shoes.sharedMesh; float top = -9f;
		// both meshes in the same space: their resting pose around the root of the person
		Vector3[] bv = Rest(body), sv = Rest(shoes); foreach (int i in sh.GetTriangles(shoeSub)) top = Mathf.Max(top, sv[i].y);
		HashSet<int> footBones = new HashSet<int>();
		for (int i = 0; i < body.bones.Length; i++) for (Transform t = body.bones[i]; t != null; t = t.parent) if (t.name == "foot_l" || t.name == "foot_r") { footBones.Add(i); break; }
		// the legs under the trousers too: a raised knee pushed the thigh through the cloth. The lower calf stays (a trouser leg can ride up), the waist stays
		HashSet<int> legBones = new HashSet<int>();
		for (int i = 0; i < body.bones.Length; i++) { if (body.bones[i].name == "pelvis") legBones.Add(i); for (Transform t = body.bones[i]; t != null; t = t.parent) if (t.name == "thigh_l" || t.name == "thigh_r") { legBones.Add(i); break; } }
		BoneWeight[] w = src.boneWeights; bool[] foot = new bool[bv.Length]; int cut = 0, all = 0;
		for (int i = 0; i < foot.Length; i++)
		{
			float s = 0f; if (footBones.Contains(w[i].boneIndex0)) s += w[i].weight0; if (footBones.Contains(w[i].boneIndex1)) s += w[i].weight1; if (footBones.Contains(w[i].boneIndex2)) s += w[i].weight2; if (footBones.Contains(w[i].boneIndex3)) s += w[i].weight3;
			float g = 0f; if (legBones.Contains(w[i].boneIndex0)) g += w[i].weight0; if (legBones.Contains(w[i].boneIndex1)) g += w[i].weight1; if (legBones.Contains(w[i].boneIndex2)) g += w[i].weight2; if (legBones.Contains(w[i].boneIndex3)) g += w[i].weight3;
			foot[i] = (s > 0.3f && bv[i].y < top - Below) || (g > 0.6f && bv[i].y > 0.34f && bv[i].y < 0.90f);
		}
		Mesh m = Object.Instantiate(src); m.name = src.name + " without feet";
		for (int sub = 0; sub < src.subMeshCount; sub++)
		{
			int[] tr = src.GetTriangles(sub); List<int> keep = new List<int>(tr.Length);
			for (int i = 0; i < tr.Length; i += 3) { all++; if (foot[tr[i]] && foot[tr[i + 1]] && foot[tr[i + 2]]) { cut++; continue; } keep.Add(tr[i]); keep.Add(tr[i + 1]); keep.Add(tr[i + 2]); }
			m.SetTriangles(keep, sub, false);
		}
		m.bounds = src.bounds;
		Debug.Log("FIGHTLAB feet: shoe edge at " + top.ToString("0.000") + " m, foot bones " + footBones.Count + ", left out " + cut + " of " + all + " triangles");
		return m;
	}
	// The clothes sit 6 mm further out than they were made. Along a seam the two edges have the same place but not the same normal:
	// pushed out each their own way they opened a thin crack with skin behind it. Now both edges go the same way.
	public static Vector3[] Wider(Mesh src, float amount)
	{
		Vector3[] v = src.vertices, n = src.normals, o = (Vector3[])v.Clone(); if (n.Length != v.Length) return v;
		Dictionary<Vector3Int, List<int>> at = new Dictionary<Vector3Int, List<int>>(); float g = Mathf.Max(1e-6f, src.bounds.size.magnitude * 2e-6f);
		System.Func<Vector3, Vector3Int> key = p => new Vector3Int(Mathf.RoundToInt(p.x / g), Mathf.RoundToInt(p.y / g), Mathf.RoundToInt(p.z / g));
		for (int i = 0; i < v.Length; i++) { List<int> l; Vector3Int k = key(v[i]); if (!at.TryGetValue(k, out l)) at[k] = l = new List<int>(); l.Add(i); }
		for (int i = 0; i < v.Length; i++)
		{
			Vector3 d = Vector3.zero; foreach (int j in at[key(v[i])]) if (Vector3.Dot(n[i], n[j]) > -0.3f) d += n[j];   // (not the lining, which looks the other way)
			o[i] = v[i] + (d.sqrMagnitude > 1e-6f ? d.normalized : n[i]) * amount;
		}
		return o;
	}

	// Tools > Tosakana > Close Seams And Feet: both people, the saved meshes and prefabs (the files keep their identity)
	[MenuItem("Tools/Tosakana/Close Seams And Feet")]
	public static void Fix()
	{
		foreach (string person in new[] { "Joel", "Nzola" })
		{
			string dir = "Assets/ThirdParty/MetaHumans/" + person, prefab = dir + "/MetaHuman " + person + ".prefab"; GameObject root = PrefabUtility.LoadPrefabContents(prefab);
			SkinnedMeshRenderer body = null, shoes = null; int sub = -1;
			foreach (SkinnedMeshRenderer r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
			{
				if (r.name == "Body") body = r;
				if (!r.name.StartsWith("Outfit")) continue;
				r.sharedMesh.vertices = Widened(person, r); r.sharedMesh.RecalculateBounds(); EditorUtility.SetDirty(r.sharedMesh);
				for (int i = 0; i < r.sharedMaterials.Length; i++) if (r.sharedMaterials[i] != null && r.sharedMaterials[i].name.Contains("Shoes")) { shoes = r; sub = i; }
			}
			// (always from the original body, so running this twice changes nothing)
			foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(dir + "/SKM_MH_" + person + "_BodyMesh.fbx")) { Mesh m = o as Mesh; if (m != null && m.vertexCount == body.sharedMesh.vertexCount) { body.sharedMesh = m; break; } }
			Mesh cut = Cut(body, shoes, sub); string path = dir + "/" + person + " Body Mesh.asset"; Mesh have = AssetDatabase.LoadAssetAtPath<Mesh>(path);
			if (have != null) { EditorUtility.CopySerialized(cut, have); have.name = Path.GetFileNameWithoutExtension(path); cut = have; EditorUtility.SetDirty(have); } else AssetDatabase.CreateAsset(cut, path);
			body.sharedMesh = cut; PrefabUtility.SaveAsPrefabAsset(root, prefab); PrefabUtility.UnloadPrefabContents(root);
			Debug.Log("TOSAKANA-MH " + person + ": seams closed, feet left out of the body");
		}
		AssetDatabase.SaveAssets();
	}
	public static Vector3[] Widened(string person, SkinnedMeshRenderer r)
	{
		string f = "Assets/ThirdParty/MetaHumans/" + person + "/MH_" + person + "_Outfits" + (r.name == "Outfit" ? "" : "_" + r.name.Substring(7)) + ".fbx";
		foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(f)) { Mesh m = o as Mesh; if (m != null && m.vertexCount == r.sharedMesh.vertexCount) return Wider(m, 0.006f); }
		throw new System.Exception("no original for " + person + " " + r.name);
	}

	static Vector3[] Rest(SkinnedMeshRenderer r)
	{
		Mesh b = new Mesh(); r.BakeMesh(b, true); Vector3[] v = b.vertices; Transform root = r.GetComponentInParent<Animator>().transform; Matrix4x4 m = root.worldToLocalMatrix * r.transform.localToWorldMatrix;
		for (int i = 0; i < v.Length; i++) v[i] = m.MultiplyPoint3x4(v[i]); Object.DestroyImmediate(b); return v;
	}
}
