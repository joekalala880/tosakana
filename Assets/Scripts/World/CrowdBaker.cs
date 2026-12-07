using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Version 18: the Gombe crowd and traffic were 669 objects made of 22,882 separate parts (measured), each part one
// draw call per frame (plus its shadow and ambient-occlusion passes): with them off Gombe ran 33 -> 93 FPS.
// This fuses the parts, keeping the look and the movement:
//   a person -> one skinned mesh whose bones are the joints the Body script already moves (hips, knees, shoulders...)
//   a car    -> one mesh for the body; the wheels stay separate so they still spin and steer; glass stays as it is
// Each part's color (its material color or its MaterialPropertyBlock color) becomes the vertex color.
public static class CrowdBaker
{
	static Material shared;
	public static Material SharedMaterial
	{
		get
		{
			if (shared == null)
			{
				shared = Resources.Load<Material>("World/CrowdVertexColor");
				if (shared == null)
				{
					Shader sh = Shader.Find("Tosakana/VertexColorLit");
					if (sh != null) shared = new Material(sh) { name = "Crowd Vertex Color (runtime)" };
				}
			}
			return shared;
		}
	}

	public static int Fused { get; private set; }
	static readonly MaterialPropertyBlock mpb = new MaterialPropertyBlock();
	static readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
	static readonly List<Color32> c = new List<Color32>();
	static readonly List<int> t = new List<int>();
	static readonly List<BoneWeight> w = new List<BoneWeight>();
	static readonly List<Vector3> mv = new List<Vector3>(), mn = new List<Vector3>();
	static readonly List<int> mt = new List<int>();
	static readonly Dictionary<int, int> map = new Dictionary<int, int>();   // (reused: no garbage per part)

	class Baked : MonoBehaviour
	{
		public List<Renderer> parts = new List<Renderer>(); public Renderer fused;
		void OnDestroy()   // free the fused mesh with its person or car (vendors come and go as you move)
		{
			Mesh m = fused is SkinnedMeshRenderer smr ? smr.sharedMesh : fused != null && fused.GetComponent<MeshFilter>() != null ? fused.GetComponent<MeshFilter>().sharedMesh : null;
			if (m != null) Destroy(m);
		}
	}

	static Color ColorOf(Renderer r, int sub)
	{
		r.GetPropertyBlock(mpb);
		if (!mpb.isEmpty && mpb.HasColor("_BaseColor")) return mpb.GetColor("_BaseColor");
		Material m = sub < r.sharedMaterials.Length ? r.sharedMaterials[sub] : r.sharedMaterial;
		if (m == null) return Color.gray;
		if (m.HasProperty("_BaseColor")) return m.GetColor("_BaseColor");
		if (m.HasProperty("_Color")) return m.GetColor("_Color");
		return Color.gray;
	}

	static bool Opaque(Renderer r)
	{
		foreach (Material m in r.sharedMaterials) if (m != null && m.renderQueue >= (int)RenderQueue.AlphaTest) return false;
		return true;
	}

	// The parts that should be fused now: visible, plain mesh renderers (already fused parts count again: re-bake)
	static List<MeshRenderer> Parts(GameObject root, Baked b, System.Func<Transform, bool> skip)
	{
		List<MeshRenderer> list = new List<MeshRenderer>();
		foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
		{
			if (b != null && r == b.fused) continue;
			if (!r.gameObject.activeInHierarchy) continue;
			if (!r.enabled && (b == null || !b.parts.Contains(r))) continue;   // hidden on purpose, not by us
			MeshFilter mf = r.GetComponent<MeshFilter>();
			if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable || !Opaque(r)) continue;
			if (skip != null && skip(r.transform)) continue;
			list.Add(r);
		}
		return list;
	}

	// ---------- a person ----------
	public static void BakePerson(GameObject root)
	{
		if (!PerfFlags.On("crowdbake") || SharedMaterial == null) return;
		Body body = root.GetComponent<Body>();
		if (body == null) return;
		Baked b = root.GetComponent<Baked>();
		if (b == null) b = root.AddComponent<Baked>();
		List<MeshRenderer> parts = Parts(root, b, null);
		if (parts.Count == 0) return;
		// the bones: the Body joints (and the root for everything else)
		List<Transform> bones = new List<Transform> { root.transform };
		foreach (Transform j in new[] { body.spine, body.head, body.leftShoulder, body.rightShoulder, body.leftElbow, body.rightElbow, body.leftHip, body.rightHip, body.leftKnee, body.rightKnee })
			if (j != null && !bones.Contains(j)) bones.Add(j);
		v.Clear(); n.Clear(); c.Clear(); t.Clear(); w.Clear();
		Matrix4x4 toRoot = root.transform.worldToLocalMatrix;
		foreach (MeshRenderer r in parts)
		{
			// the closest joint above this part moves it
			int bone = 0;
			for (Transform p = r.transform; p != null && p != root.transform; p = p.parent) { int k = bones.IndexOf(p); if (k > 0) { bone = k; break; } }
			Mesh m = r.GetComponent<MeshFilter>().sharedMesh;
			Matrix4x4 toR = toRoot * r.transform.localToWorldMatrix;
			for (int s = 0; s < m.subMeshCount; s++) Append(m, s, toR, ColorOf(r, s), bone);
		}
		Mesh mesh = new Mesh { name = root.name + " fused", indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
		mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetColors(c); mesh.SetTriangles(t, 0); mesh.boneWeights = w.ToArray();
		Matrix4x4[] bind = new Matrix4x4[bones.Count];
		for (int i = 0; i < bones.Count; i++) bind[i] = bones[i].worldToLocalMatrix * root.transform.localToWorldMatrix;
		mesh.bindposes = bind;
		mesh.RecalculateBounds();
		SkinnedMeshRenderer smr = b.fused as SkinnedMeshRenderer;
		if (smr == null)
		{
			GameObject g = new GameObject("Fused Body");
			g.transform.SetParent(root.transform, false);
			smr = g.AddComponent<SkinnedMeshRenderer>();
			b.fused = smr;
		}
		else if (smr.sharedMesh != null) Object.Destroy(smr.sharedMesh);
		smr.sharedMesh = mesh;
		smr.bones = bones.ToArray();
		smr.rootBone = root.transform;
		smr.sharedMaterial = SharedMaterial;
		smr.quality = SkinQuality.Bone1;
		smr.updateWhenOffscreen = false;
		smr.localBounds = new Bounds(new Vector3(0, 1f, 0), new Vector3(2.5f, 3f, 2.5f));   // (stays valid when the person bends or lies down)
		smr.shadowCastingMode = ShadowCastingMode.On;
		foreach (MeshRenderer r in parts) { r.enabled = false; if (!b.parts.Contains(r)) b.parts.Add(r); }
		Fused++;
	}

	// ---------- a car ----------
	public static void BakeCar(GameObject root)
	{
		if (!PerfFlags.On("crowdbake") || SharedMaterial == null) return;
		CarController car = root.GetComponent<CarController>();
		HashSet<Transform> keep = new HashSet<Transform>();
		if (car != null)
		{
			if (car.wheelSpins != null) foreach (Transform x in car.wheelSpins) if (x != null) keep.Add(x);
			if (car.frontWheels != null) foreach (Transform x in car.frontWheels) if (x != null) keep.Add(x);
		}
		bool Moving(Transform x)
		{
			for (Transform p = x; p != null && p != root.transform; p = p.parent)
				if (keep.Contains(p) || p.GetComponent<Body>() != null || p.GetComponent<PoliceLights>() != null || p.name.Contains("Driver")) return true;
			return false;
		}
		Baked b = root.GetComponent<Baked>();
		if (b == null) b = root.AddComponent<Baked>();
		List<MeshRenderer> parts = Parts(root, b, Moving);
		if (parts.Count < 2) return;
		v.Clear(); n.Clear(); c.Clear(); t.Clear(); w.Clear();
		Matrix4x4 toRoot = root.transform.worldToLocalMatrix;
		foreach (MeshRenderer r in parts)
		{
			Mesh m = r.GetComponent<MeshFilter>().sharedMesh;
			Matrix4x4 toR = toRoot * r.transform.localToWorldMatrix;
			for (int s = 0; s < m.subMeshCount; s++) Append(m, s, toR, ColorOf(r, s), -1);
		}
		Mesh mesh = new Mesh { name = root.name + " fused", indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
		mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetColors(c); mesh.SetTriangles(t, 0);
		mesh.RecalculateBounds();
		MeshRenderer fr = b.fused as MeshRenderer;
		if (fr == null)
		{
			GameObject g = new GameObject("Fused Body");
			g.transform.SetParent(root.transform, false);
			g.AddComponent<MeshFilter>();
			fr = g.AddComponent<MeshRenderer>();
			b.fused = fr;
		}
		MeshFilter fmf = fr.GetComponent<MeshFilter>();
		if (fmf.sharedMesh != null) Object.Destroy(fmf.sharedMesh);
		fmf.sharedMesh = mesh;
		fr.sharedMaterial = SharedMaterial;
		fr.shadowCastingMode = ShadowCastingMode.On;
		foreach (MeshRenderer r in parts) { r.enabled = false; if (!b.parts.Contains(r)) b.parts.Add(r); }
		Fused++;
	}

	static void Append(Mesh m, int sub, Matrix4x4 toRoot, Color col, int bone)
	{
		mv.Clear(); mn.Clear(); mt.Clear();
		m.GetVertices(mv); m.GetNormals(mn); m.GetTriangles(mt, sub);
		int triStart = t.Count;
		map.Clear();
		// the project renders in linear color: material colors are converted for the shader, vertex colors are not
		Color32 cc = QualitySettings.activeColorSpace == ColorSpace.Linear ? col.linear : col;
		foreach (int i in mt)
		{
			if (!map.TryGetValue(i, out int k))
			{
				k = v.Count; map[i] = k;
				v.Add(toRoot.MultiplyPoint3x4(mv[i]));
				n.Add(i < mn.Count ? toRoot.MultiplyVector(mn[i]).normalized : Vector3.up);
				c.Add(cc);
				if (bone >= 0) w.Add(new BoneWeight { boneIndex0 = bone, weight0 = 1f });
			}
			t.Add(k);
		}
		// mirrored parts (negative scale) are wound the other way: flip them so they face outwards
		if (toRoot.determinant < 0) for (int i = triStart; i + 2 < t.Count; i += 3) { int x = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = x; }
	}
}
