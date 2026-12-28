using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

// Step 5: the people far away (CrowdBaker) get a real body instead of capsules: Joel's and Nzola's own shape, clothes and shoes,
// reduced to about 2,000 triangles, on the same 11 joints the Body script already moves.
//   1. Export : poses each MetaHuman straight (arms down), writes the visible pieces with their joint weights (JSON)
//   2. tools/blender/crowd_body.py reduces them
//   3. Import : makes CrowdMan / CrowdWoman in Assets/ThirdParty/MetaHumans/Resources (MetaHuman shapes: never in the public repo)
public static class MetaHumanCrowdBody
{
	const string Root = "Assets/ThirdParty/MetaHumans";
	// CrowdBaker's order: root, spine, head, left/right shoulder, left/right elbow, left/right hip, left/right knee
	static readonly string[] Regions = { "Skin", "Shirt", "Pants", "Shoes", "Hair" };
	static string Work { get { string d = System.Environment.GetEnvironmentVariable("TOSAKANA_CROWD"); return string.IsNullOrEmpty(d) ? "CrowdWork" : d; } }

	static int Joint(string n)
	{
		n = n.ToLowerInvariant();
		int side = n.EndsWith("_r") ? 1 : 0;
		if (n == "pelvis" || n == "root") return 0;
		if (n == "head" || n == "neck_02") return 2;
		if (n.StartsWith("spine_") || n.StartsWith("clavicle_") || n == "neck_01") return 1;
		if (n == "upperarm_l" || n == "upperarm_r") return 3 + side;
		if (n == "lowerarm_l" || n == "lowerarm_r") return 5 + side;
		if (n == "thigh_l" || n == "thigh_r") return 7 + side;
		if (n == "calf_l" || n == "calf_r") return 9 + side;
		return -1;
	}
	static int JointOf(Transform t) { for (; t != null; t = t.parent) { int j = Joint(t.name); if (j >= 0) return j; } return 0; }
	static bool Under(Transform t, string start) { for (; t != null; t = t.parent) if (t.name.ToLowerInvariant().StartsWith(start)) return true; return false; }

	public static void Export()
	{
		Directory.CreateDirectory(Work);
		foreach (string who in new[] { "Joel", "Nzola" })
		{
			GameObject go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/" + who + "/MetaHuman " + who + ".prefab"));
			go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
			// the same height as the simple person (1.80 m to the top of the head), so that baskets, scarves and hats fit
			float tall = 0f;
			foreach (SkinnedMeshRenderer r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (r.name == "Face") { Mesh fm = new Mesh(); r.BakeMesh(fm, true); foreach (Vector3 p in fm.vertices) tall = Mathf.Max(tall, r.transform.TransformPoint(p).y); Object.DestroyImmediate(fm); }
			go.transform.localScale = Vector3.one * (1.80f / tall);
			Dictionary<string, Transform> all = new Dictionary<string, Transform>();
			foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) if (!all.ContainsKey(t.name)) all[t.name] = t;
			void Aim(string b, string c, Vector3 d) { all[b].rotation = Quaternion.FromToRotation(all[c].position - all[b].position, d) * all[b].rotation; }
			foreach (string s in new[] { "l", "r" })
			{
				float x = s == "l" ? -1f : 1f;
				Aim("thigh_" + s, "calf_" + s, Vector3.down); Aim("calf_" + s, "foot_" + s, Vector3.down);
				Aim("upperarm_" + s, "lowerarm_" + s, new Vector3(x * 0.10f, -1f, 0)); Aim("lowerarm_" + s, "hand_" + s, new Vector3(x * 0.02f, -1f, 0.10f));
			}
			// where the simple person's joints are, minus where this body's are: each limb is moved onto them
			Vector3[] want = { Vector3.zero, Vector3.zero, new Vector3(0, 1.58f, 0), new Vector3(-0.25f, 1.44f, 0), new Vector3(0.25f, 1.44f, 0), new Vector3(-0.25f, 1.14f, 0), new Vector3(0.25f, 1.14f, 0), new Vector3(-0.1f, 0.95f, 0), new Vector3(0.1f, 0.95f, 0), new Vector3(-0.1f, 0.49f, 0), new Vector3(0.1f, 0.49f, 0) };
			string[] bone = { "pelvis", "spine_03", "head", "upperarm_l", "upperarm_r", "lowerarm_l", "lowerarm_r", "thigh_l", "thigh_r", "calf_l", "calf_r" };
			StringBuilder info = new StringBuilder();
			for (int j = 2; j < 11; j++) info.Append(bone[j] + " " + (all[bone[j]].position - want[j]).ToString("F2") + "; ");
			List<Vector3>[] v = new List<Vector3>[Regions.Length]; List<Vector3>[] nn = new List<Vector3>[Regions.Length]; List<int>[] tr = new List<int>[Regions.Length]; List<float[]>[] w = new List<float[]>[Regions.Length];
			for (int i = 0; i < Regions.Length; i++) { v[i] = new List<Vector3>(); nn[i] = new List<Vector3>(); tr[i] = new List<int>(); w[i] = new List<float[]>(); }
			float top = 0f; Vector3 headAt = all["head"].position;
			foreach (SkinnedMeshRenderer r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
			{
				Mesh baked = new Mesh(); r.BakeMesh(baked, true);
				Vector3[] bv = baked.vertices, bn = baked.normals; BoneWeight[] bw = r.sharedMesh.boneWeights;
				int[] jo = new int[r.bones.Length]; bool[] hand = new bool[r.bones.Length];
				for (int i = 0; i < jo.Length; i++) { jo[i] = JointOf(r.bones[i]); hand[i] = Under(r.bones[i], "hand_"); }
				if (r.name == "Face") foreach (Vector3 p in bv) top = Mathf.Max(top, r.transform.TransformPoint(p).y);
				for (int sub = 0; sub < r.sharedMesh.subMeshCount; sub++)
				{
					int region = 0; string mat = r.sharedMaterials[sub] != null ? r.sharedMaterials[sub].name : "";
					if (r.name == "Face") { if (sub != 0) continue; }
					else if (r.name != "Body") region = mat.Contains("Top") || mat.Contains("Shirt") ? 1 : mat.Contains("Shoes") ? 3 : 2;
					int[] ts = baked.GetTriangles(sub); Dictionary<long, int> map = new Dictionary<long, int>();
					for (int k = 0; k < ts.Length; k += 3)
					{
						if (r.name == "Body" && !(hand[bw[ts[k]].boneIndex0] && hand[bw[ts[k + 1]].boneIndex0] && hand[bw[ts[k + 2]].boneIndex0])) continue;   // under the clothes
						int reg = region;
						if (r.name == "Face")
						{
							// the hair: a close cap on the skull (above the forehead, and down to the neck at the back)
							Vector3 c = (r.transform.TransformPoint(bv[ts[k]]) + r.transform.TransformPoint(bv[ts[k + 1]]) + r.transform.TransformPoint(bv[ts[k + 2]])) / 3f;
							float back = headAt.z + 0.035f - c.z;    // behind the ears
							if (c.y > top - 0.075f || (back > 0f && c.y > top - 0.075f - Mathf.Min(0.11f, back * 1.6f))) reg = 4;
						}
						for (int q = 0; q < 3; q++)
						{
							int i = ts[k + q]; long key = ((long)reg << 32) | (uint)i; int at;
							if (!map.TryGetValue(key, out at))
							{
								at = v[reg].Count; map[key] = at;
								Vector3 p = r.transform.TransformPoint(bv[i]), n = r.transform.TransformDirection(bn[i]).normalized;
								float[] ww = new float[11]; BoneWeight b = bw[i];
								ww[jo[b.boneIndex0]] += b.weight0; ww[jo[b.boneIndex1]] += b.weight1; ww[jo[b.boneIndex2]] += b.weight2; ww[jo[b.boneIndex3]] += b.weight3;
								float sum = 0f; for (int j = 0; j < 11; j++) sum += ww[j]; if (sum < 1e-4f) { ww[0] = sum = 1f; }
								Vector3 move = Vector3.zero;
								for (int j = 0; j < 11; j++) { ww[j] /= sum; if (j > 2) move += ww[j] * (want[j] - all[bone[j]].position); }
								if (reg == 4) p += n * 0.012f;
								v[reg].Add(p + move); nn[reg].Add(n); w[reg].Add(ww);
							}
							tr[reg].Add(at);
						}
					}
				}
				Object.DestroyImmediate(baked);
			}
			CultureInfo ic = CultureInfo.InvariantCulture; StringBuilder sb = new StringBuilder("{");
			for (int i = 0; i < Regions.Length; i++)
			{
				sb.Append(i > 0 ? "," : "").Append("\"" + Regions[i] + "\":{\"v\":[");
				for (int k = 0; k < v[i].Count; k++) sb.Append(k > 0 ? "," : "").Append(string.Format(ic, "[{0:0.0000},{1:0.0000},{2:0.0000}]", v[i][k].x, v[i][k].y, v[i][k].z));
				sb.Append("],\"w\":[");
				for (int k = 0; k < w[i].Count; k++) { sb.Append(k > 0 ? ",[" : "["); for (int j = 0; j < 11; j++) sb.Append(j > 0 ? "," : "").Append(w[i][k][j].ToString("0.###", ic)); sb.Append("]"); }
				sb.Append("],\"t\":[").Append(string.Join(",", tr[i])).Append("]}");
			}
			File.WriteAllText(Path.Combine(Work, who + ".json"), sb.Append("}").ToString());
			string counts = ""; for (int i = 0; i < Regions.Length; i++) counts += Regions[i] + " " + tr[i].Count / 3 + "  ";
			Debug.Log("TOSAKANA-CROWDBODY " + who + " exported, triangles: " + counts + "| joints off by " + info);
			Object.DestroyImmediate(go);
		}
	}

	[System.Serializable] class Piece { public string name; public float[] v, n, w; public int[] j, t; }
	[System.Serializable] class Small { public Piece[] pieces; }

	public static void Import()
	{
		foreach (string who in new[] { "Joel", "Nzola" })
		{
			Small s = JsonUtility.FromJson<Small>(File.ReadAllText(Path.Combine(Work, who + "_small.json")));
			List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); List<BoneWeight> w = new List<BoneWeight>(); List<int>[] t = new List<int>[Regions.Length];
			foreach (Piece p in s.pieces)
			{
				int at = v.Count, reg = System.Array.IndexOf(Regions, p.name); if (t[reg] == null) t[reg] = new List<int>();
				for (int i = 0; i < p.v.Length / 3; i++)
				{
					v.Add(new Vector3(p.v[i * 3], p.v[i * 3 + 1], p.v[i * 3 + 2])); n.Add(new Vector3(p.n[i * 3], p.n[i * 3 + 1], p.n[i * 3 + 2]));
					w.Add(new BoneWeight { boneIndex0 = p.j[i * 2], boneIndex1 = p.j[i * 2 + 1], weight0 = p.w[i], weight1 = 1f - p.w[i] });
				}
				foreach (int i in p.t) t[reg].Add(at + i);
			}
			Mesh m = new Mesh { name = who == "Joel" ? "CrowdMan" : "CrowdWoman" };
			m.SetVertices(v); m.SetNormals(n); m.boneWeights = w.ToArray(); m.subMeshCount = Regions.Length; int tris = 0;
			for (int i = 0; i < Regions.Length; i++) { m.SetTriangles(t[i], i); tris += t[i].Count / 3; }
			m.RecalculateBounds();
			string path = Root + "/Resources/" + m.name + ".asset"; AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(m, path);
			Debug.Log("TOSAKANA-CROWDBODY " + m.name + ": " + tris + " triangles, " + v.Count + " vertices, " + m.bounds.size.ToString("F2") + " m, file " + new FileInfo(path).Length / 1024 + " KB");
		}
		AssetDatabase.SaveAssets();
	}
}
