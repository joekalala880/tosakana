using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// V20: makes the light far bodies (MetaHumanFar) from the MetaHuman prefabs. -executeMethod MetaHumanLod.Make
//  - skin under the clothes, teeth, lashes and the clear eye shells are left out
//  - a bone that nothing moves (the 800 of the face, twists, correctives) is replaced by its parent: exactly the same place
//  - triangles are taken away where they change the shape least; a corner always goes to a corner that was there, so skin
//    weights and texture places stay right
public static class MetaHumanLod
{
	const string Root = "Assets/ThirdParty/MetaHumans", Out = Root + "/Resources/MetaHumanFar.asset";

	static bool Moves(string n)
	{
		n = n.ToLowerInvariant();
		if (n == "pelvis" || n == "neck_01" || n == "neck_02" || n == "head") return true;
		if (n.StartsWith("spine_0") && n.Length == 8) return true;
		string b = n.EndsWith("_l") || n.EndsWith("_r") ? n.Substring(0, n.Length - 2) : "";
		if (b == "clavicle" || b == "upperarm" || b == "lowerarm" || b == "hand" || b == "thigh" || b == "calf" || b == "foot" || b == "ball") return true;
		foreach (string f in new[] { "thumb", "index", "middle", "ring", "pinky" }) if (b == f + "_01" || b == f + "_02" || b == f + "_03") return true;
		return false;
	}

	[MenuItem("Tools/Tosakana/Make Light Far MetaHumans")]
	public static void Make()
	{
		MetaHumanFar far = ScriptableObject.CreateInstance<MetaHumanFar>();
		AssetDatabase.DeleteAsset(Out); AssetDatabase.CreateAsset(far, Out);
		far.man = One("Joel"); far.woman = One("Nzola");
		AssetDatabase.AddObjectToAsset(far.man.mesh, far); AssetDatabase.AddObjectToAsset(far.woman.mesh, far);
		EditorUtility.SetDirty(far); AssetDatabase.SaveAssets();
	}

	// full and light side by side (a picture, to judge by eye): TOSAKANA_OUT/far_bodies.png
	public static void Preview()
	{
		UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
		MetaHumanFar far = AssetDatabase.LoadAssetAtPath<MetaHumanFar>(Out);
		Light sun = new GameObject("sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.3f; sun.transform.rotation = Quaternion.Euler(35f, 160f, 0f);
		RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.6f, 0.6f, 0.65f); int n = 0;
		foreach (string who in new[] { "Joel", "Nzola" }) for (int light = 0; light < 2; light++)
		{
			GameObject go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/" + who + "/MetaHuman " + who + ".prefab"));
			go.transform.SetPositionAndRotation(new Vector3(n++ * 1.1f, 0f, 0f), Quaternion.Euler(0f, 180f, 0f)); if (light == 0) continue;
			MetaHumanFar.Person p = who == "Joel" ? far.man : far.woman; Transform[] all = go.GetComponentsInChildren<Transform>(true); SkinnedMeshRenderer[] rs = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
			SkinnedMeshRenderer l = new GameObject("Far Body").AddComponent<SkinnedMeshRenderer>(); l.transform.SetParent(go.transform, false); l.sharedMesh = p.mesh; l.bones = p.bones.Select(b => all.First(x => x.name == b)).ToArray();
			l.sharedMaterials = p.part.Select((x, i) => rs.First(r => r.name == x).sharedMaterials[p.sub[i]]).ToArray(); l.rootBone = l.bones[0]; l.updateWhenOffscreen = true; foreach (SkinnedMeshRenderer r in rs) r.enabled = false;
			foreach (Transform t in all) if (t.name == "calf_l" || t.name == "lowerarm_r") t.localRotation *= Quaternion.Euler(0f, 0f, -50f);
		}
		Camera cam = new GameObject("cam").AddComponent<Camera>(); cam.backgroundColor = new Color(0.55f, 0.6f, 0.65f); cam.clearFlags = CameraClearFlags.SolidColor; cam.orthographic = true; cam.orthographicSize = 1.05f; cam.transform.position = new Vector3(1.65f, 0.95f, -5f);
		RenderTexture rt = new RenderTexture(2000, 1000, 24); rt.antiAliasing = 4; cam.targetTexture = rt; cam.aspect = 2f; cam.Render(); cam.Render(); RenderTexture.active = rt; Texture2D pic = new Texture2D(2000, 1000, TextureFormat.RGB24, false); pic.ReadPixels(new Rect(0, 0, 2000, 1000), 0, 0); pic.Apply();
		System.IO.File.WriteAllBytes(System.Environment.GetEnvironmentVariable("TOSAKANA_OUT") + "/far_bodies.png", pic.EncodeToPNG());
	}
	public static void MakeAndPreview() { Make(); Preview(); }

	static MetaHumanFar.Person One(string who)
	{
		GameObject go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/" + who + "/MetaHuman " + who + ".prefab"));
		go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
		SkinnedMeshRenderer[] all = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);

		// the clothes as something to hit, to know which skin is under them
		bool back = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = true; HashSet<Collider> cloth = new HashSet<Collider>();
		foreach (SkinnedMeshRenderer r in all) if (r.name.StartsWith("Outfit"))
		{
			Mesh b = new Mesh { indexFormat = IndexFormat.UInt32 }; r.BakeMesh(b, true);
			GameObject c = new GameObject("cloth"); c.transform.SetParent(go.transform, false); c.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation); c.transform.localScale = r.transform.lossyScale;
			MeshCollider mc = c.AddComponent<MeshCollider>(); mc.sharedMesh = b; cloth.Add(mc);
		}
		Physics.SyncTransforms();

		List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(); List<Vector4> T = new List<Vector4>(); List<Vector2> U = new List<Vector2>(); List<BoneWeight> W = new List<BoneWeight>();
		List<List<int>> subs = new List<List<int>>(); List<string> part = new List<string>(); List<int> num = new List<int>(); List<Material> mats = new List<Material>();
		List<Transform> bones = new List<Transform>(); List<Matrix4x4> binds = new List<Matrix4x4>(); string say = "";
		foreach (SkinnedMeshRenderer r in all)
		{
			Mesh m = r.sharedMesh; bool face = r.name == "Face", body = r.name == "Body";
			Vector3[] v = m.vertices, n = m.normals; Vector4[] t = m.tangents; Vector2[] u = m.uv; BoneWeight[] w = m.boneWeights; Matrix4x4[] bp = m.bindposes;
			// each old bone -> the nearest bone above it that really moves
			int[] map = new int[r.bones.Length];
			for (int i = 0; i < map.Length; i++)
			{
				Transform a = r.bones[i]; while (a != null && !Moves(a.name)) a = a.parent;
				if (a == null) a = go.GetComponentsInChildren<Transform>(true).First(x => x.name == "pelvis");
				Matrix4x4 b = r.bones[i] != null ? a.worldToLocalMatrix * r.bones[i].localToWorldMatrix * bp[i] : bp[i];
				map[i] = -1;
				for (int k = 0; k < bones.Count && map[i] < 0; k++) if (bones[k] == a && Same(binds[k], b)) map[i] = k;
				if (map[i] < 0) { map[i] = bones.Count; bones.Add(a); binds.Add(b); }
			}
			bool[] under = new bool[v.Length];
			if (body)
			{
				Mesh b = new Mesh { indexFormat = IndexFormat.UInt32 }; r.BakeMesh(b, true); Vector3[] bv = b.vertices, bn = b.normals; int hid = 0;
				for (int i = 0; i < bv.Length; i++)
				{
					Vector3 p = r.transform.TransformPoint(bv[i]), d = r.transform.TransformDirection(bn[i]).normalized;
					foreach (RaycastHit h in Physics.RaycastAll(p - d * 0.004f, d, 0.09f)) if (cloth.Contains(h.collider)) { under[i] = true; hid++; break; }
				}
				say += " (skin under clothes " + (100 * hid / bv.Length) + "%)";
			}
			List<int> tri = new List<int>(), of = new List<int>();
			for (int s = 0; s < m.subMeshCount; s++)
			{
				if (face && (s == 1 || s == 2 || s == 5 || s == 6 || s == 7)) continue;
				int[] x = m.GetTriangles(s);
				for (int i = 0; i < x.Length; i += 3) { if (under[x[i]] && under[x[i + 1]] && under[x[i + 2]]) continue; tri.Add(x[i]); tri.Add(x[i + 1]); tri.Add(x[i + 2]); of.Add(s); }
			}
			int had = of.Count, want = face ? 5000 : body ? Mathf.Min(3000, had) : Mathf.Max(1500, (int)(m.triangles.Length / 3 * 0.17f));
			float unit = m.bounds.size.magnitude;
			Reduce(v, tri, of, want, unit);
			say += "\n   " + r.name + ": " + m.triangles.Length / 3 + " -> " + had + " -> " + of.Count;
			Dictionary<int, int> made = new Dictionary<int, int>();
			for (int s = 0; s < m.subMeshCount; s++)
			{
				List<int> list = new List<int>();
				for (int q = 0; q < of.Count; q++) if (of[q] == s) for (int k = 0; k < 3; k++)
				{
					int o = tri[q * 3 + k], id;
					if (!made.TryGetValue(o, out id))
					{
						made[o] = id = V.Count; V.Add(v[o]); N.Add(n[o]); T.Add(t.Length > 0 ? t[o] : new Vector4(1, 0, 0, 1)); U.Add(u.Length > 0 ? u[o] : Vector2.zero); W.Add(Merge(w[o], map));
					}
					list.Add(id);
				}
				if (list.Count == 0) continue;
				// (pieces with the same material are drawn together)
				Material mat = r.sharedMaterials[Mathf.Min(s, r.sharedMaterials.Length - 1)]; int at = -1;
				for (int k = 0; k < mats.Count; k++) if (mats[k] == mat && part[k] == r.name) at = k;
				if (at < 0) { subs.Add(list); part.Add(r.name); num.Add(s); mats.Add(mat); } else subs[at].AddRange(list);
			}
		}
		Physics.queriesHitBackfaces = back;
		Mesh f = new Mesh { name = who + " Far", indexFormat = V.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
		f.SetVertices(V); f.SetNormals(N); f.SetTangents(T); f.SetUVs(0, U); f.boneWeights = W.ToArray(); f.bindposes = binds.ToArray(); f.subMeshCount = subs.Count;
		for (int i = 0; i < subs.Count; i++) f.SetTriangles(subs[i], i);
		f.RecalculateBounds();
		MetaHumanFar.Person p1 = new MetaHumanFar.Person { mesh = f, bones = bones.Select(b => b.name).ToArray(), part = part.ToArray(), sub = num.ToArray() };
		Debug.Log("TOSAKANA-FAR " + who + ": " + subs.Sum(x => x.Count / 3) + " triangles, " + V.Count + " points, " + bones.Count + " bones, " + subs.Count + " materials" + say);
		Object.DestroyImmediate(go); return p1;
	}

	static bool Same(Matrix4x4 a, Matrix4x4 b)
	{
		float size = 0f, off = 0f;
		for (int i = 0; i < 16; i++) { size = Mathf.Max(size, Mathf.Abs(a[i])); off = Mathf.Max(off, Mathf.Abs(a[i] - b[i])); }
		return off < size * 0.0005f;
	}

	static BoneWeight Merge(BoneWeight w, int[] map)
	{
		Dictionary<int, float> d = new Dictionary<int, float>();
		void Add(int b, float x) { if (x <= 0f) return; float y; d.TryGetValue(map[b], out y); d[map[b]] = y + x; }
		Add(w.boneIndex0, w.weight0); Add(w.boneIndex1, w.weight1); Add(w.boneIndex2, w.weight2); Add(w.boneIndex3, w.weight3);
		var o = d.OrderByDescending(k => k.Value).ToList(); float sum = Mathf.Max(1e-6f, o.Sum(k => k.Value)); BoneWeight r = new BoneWeight();
		if (o.Count > 0) { r.boneIndex0 = o[0].Key; r.weight0 = o[0].Value / sum; } if (o.Count > 1) { r.boneIndex1 = o[1].Key; r.weight1 = o[1].Value / sum; }
		if (o.Count > 2) { r.boneIndex2 = o[2].Key; r.weight2 = o[2].Value / sum; } if (o.Count > 3) { r.boneIndex3 = o[3].Key; r.weight3 = o[3].Value / sum; }
		return r;
	}

	// ---------- fewer triangles (quadric error; a point is only ever moved onto its neighbour) ----------
	struct Q
	{
		public double a, b, c, d, e, f, g, h, i, j;
		public static Q Plane(Vector3 n, float w, double k) { double x = n.x, y = n.y, z = n.z; return new Q { a = k * x * x, b = k * x * y, c = k * x * z, d = k * x * w, e = k * y * y, f = k * y * z, g = k * y * w, h = k * z * z, i = k * z * w, j = k * w * w }; }
		public void Add(Q o) { a += o.a; b += o.b; c += o.c; d += o.d; e += o.e; f += o.f; g += o.g; h += o.h; i += o.i; j += o.j; }
		public double At(Vector3 p) { double x = p.x, y = p.y, z = p.z; return a * x * x + 2 * b * x * y + 2 * c * x * z + 2 * d * x + e * y * y + 2 * f * y * z + 2 * g * y + h * z * z + 2 * i * z + j; }
	}

	static void Reduce(Vector3[] v, List<int> tri, List<int> of, int want, float unit)
	{
		int count = of.Count; if (count <= want) return;
		// points at the same place are one point with several corners (texture seams)
		Dictionary<Vector3Int, int> at = new Dictionary<Vector3Int, int>(); int[] pt = new int[v.Length]; List<Vector3> pos = new List<Vector3>(); float g = unit * 2e-6f;
		for (int i = 0; i < v.Length; i++) { Vector3 p = v[i] / unit; Vector3Int k = Vector3Int.RoundToInt(v[i] / g); int id; if (!at.TryGetValue(k, out id)) { at[k] = id = pos.Count; pos.Add(p); } pt[i] = id; }
		int[] t = tri.ToArray(); bool[] dead = new bool[count]; List<int>[] near = new List<int>[pos.Count]; Q[] q = new Q[pos.Count]; int[] stamp = new int[pos.Count]; bool[] rim = new bool[pos.Count], gone = new bool[pos.Count];
		for (int i = 0; i < near.Length; i++) near[i] = new List<int>();
		int P(int f, int k) { return pt[t[f * 3 + k]]; }
		Dictionary<long, int> edges = new Dictionary<long, int>(); long E(int a, int b) { return a < b ? (long)a << 32 | (uint)b : (long)b << 32 | (uint)a; }
		for (int f = 0; f < count; f++)
		{
			int a = P(f, 0), b = P(f, 1), c = P(f, 2); if (a == b || b == c || a == c) { dead[f] = true; continue; }
			near[a].Add(f); near[b].Add(f); near[c].Add(f);
			Vector3 n = Vector3.Cross(pos[b] - pos[a], pos[c] - pos[a]) * 1000f; float area = n.magnitude; if (area > 0f) n /= area; Q x = Q.Plane(n, -Vector3.Dot(n, pos[a]), area); q[a].Add(x); q[b].Add(x); q[c].Add(x);
			foreach (long e in new[] { E(a, b), E(b, c), E(a, c) }) { int z; edges.TryGetValue(e, out z); edges[e] = z + 1; }
		}
		int live = dead.Count(x => !x);
		// open edges (sleeves, collar, where the hidden skin was cut) hold their line
		for (int f = 0; f < count; f++) if (!dead[f]) for (int k = 0; k < 3; k++)
		{
			int a = P(f, k), b = P(f, (k + 1) % 3), c = P(f, (k + 2) % 3); if (edges[E(a, b)] != 1) continue;
			rim[a] = rim[b] = true; Vector3 e = pos[b] - pos[a], n = Vector3.Cross(e, Vector3.Cross(e, pos[c] - pos[a])).normalized; Q x = Q.Plane(n, -Vector3.Dot(n, pos[a]), e.sqrMagnitude * 1000f * 5f); q[a].Add(x); q[b].Add(x);
		}
		SortedSet<(double, int, int, int, int)> todo = new SortedSet<(double, int, int, int, int)>();
		void Offer(int a, int b) { Q s = q[a]; s.Add(q[b]); todo.Add((s.At(pos[b]) + (pos[a] - pos[b]).sqrMagnitude * 1e-5, a, b, stamp[a], stamp[b])); }
		foreach (long e in edges.Keys) { int a = (int)(e >> 32), b = (int)(e & 0xffffffff); Offer(a, b); Offer(b, a); }
		Dictionary<int, int> move = new Dictionary<int, int>(); HashSet<int> ring = new HashSet<int>();
		while (live > want && todo.Count > 0)
		{
			var best = todo.Min; todo.Remove(best); int a = best.Item2, b = best.Item3;
			if (gone[a] || gone[b] || stamp[a] != best.Item4 || stamp[b] != best.Item5) continue;
			// the corners of a that touch b tell where each corner of a goes
			move.Clear(); bool ok = true; int shared = 0;
			foreach (int f in near[a]) if (!dead[f])
			{
				int ka = -1, kb = -1; for (int k = 0; k < 3; k++) { if (P(f, k) == a) ka = k; if (P(f, k) == b) kb = k; }
				if (kb < 0) continue; shared++; int ca = t[f * 3 + ka], cb = t[f * 3 + kb], had; if (move.TryGetValue(ca, out had) && had != cb) ok = false; move[ca] = cb;
			}
			if (shared == 0 || rim[a] && shared != 1) continue;
			// no triangle may turn over
			foreach (int f in near[a]) if (ok && !dead[f])
			{
				int ka = -1; bool hasB = false; for (int k = 0; k < 3; k++) { if (P(f, k) == a) ka = k; if (P(f, k) == b) hasB = true; }
				if (hasB) continue; if (!move.ContainsKey(t[f * 3 + ka])) { ok = false; break; }
				Vector3 x = pos[P(f, (ka + 1) % 3)], y = pos[P(f, (ka + 2) % 3)], n0 = Vector3.Cross(x - pos[a], y - pos[a]) * 1000f, n1 = Vector3.Cross(x - pos[b], y - pos[b]) * 1000f;
				if (Vector3.Dot(n0, n1) < 0.3f * n0.magnitude * n1.magnitude) ok = false;
			}
			if (!ok) continue;
			foreach (int f in near[a]) if (!dead[f])
			{
				bool hasB = false; int ka = -1; for (int k = 0; k < 3; k++) { if (P(f, k) == a) ka = k; if (P(f, k) == b) hasB = true; }
				if (hasB) { dead[f] = true; live--; } else { t[f * 3 + ka] = move[t[f * 3 + ka]]; near[b].Add(f); }
			}
			gone[a] = true; q[b].Add(q[a]); near[b].RemoveAll(f => dead[f]); stamp[b]++; ring.Clear();
			foreach (int f in near[b]) for (int k = 0; k < 3; k++) if (P(f, k) != b) ring.Add(P(f, k));
			foreach (int o in ring) { Offer(b, o); Offer(o, b); }
		}
		List<int> t2 = new List<int>(), of2 = new List<int>();
		for (int f = 0; f < count; f++) if (!dead[f]) { t2.Add(t[f * 3]); t2.Add(t[f * 3 + 1]); t2.Add(t[f * 3 + 2]); of2.Add(of[f]); }
		tri.Clear(); tri.AddRange(t2); of.Clear(); of.AddRange(of2);
	}
}
