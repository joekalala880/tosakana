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

	// people: the same material, but with the soft light of the detailed people (one more material for the whole crowd). Without it a
	// person's clothes turned much darker when they changed from the detailed body to the simple one.
	static Material people;
	public static bool SoftPeople { set { PeopleMaterial.SetFloat("_People", value ? 1f : 0f); } }   // (for the tests)
	static Material PeopleMaterial { get { if (people == null) { people = new Material(SharedMaterial) { name = "Crowd People (runtime)" }; people.SetFloat("_People", 1f); } return people; } }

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
	// Version 19c: is r the one fused mesh of this person or car, and which parts was it made from?
	// (The fused mesh has no "Shirt" or "Pants", and its bounds are deliberately bigger than the body.)
	public static bool IsFused(GameObject root, Renderer r, List<Renderer> madeFrom)
	{
		Baked b = root.GetComponent<Baked>();
		if (b == null || b.fused == null || b.fused != r) return false;
		foreach (Renderer p in b.parts) if (p != null && p.gameObject.activeInHierarchy) madeFrom.Add(p);
		return true;
	}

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
	// Step 5: a light human body (about 2,000 triangles, made from the MetaHumans by MetaHumanCrowdBody) instead of capsules and
	// spheres, on the same joints. Its five pieces take the colors of the simple person's parts. Not in the public repository:
	// without it the simple shapes are used as before.
	static readonly string[] HumanParts = { "Skin", "Shirt", "Pants", "Shoes", "Hair" };
	static readonly HashSet<string> Replaced = new HashSet<string> { "Skin", "Shirt", "Pants", "Shoes", "Hair", "Eye White", "Eye", "Brow", "Lips", "Beard" };
	static Mesh man, woman; static bool humansTried;
	public static int Humans { get; private set; }
	static Mesh Human(bool w)
	{
		if (!humansTried) { humansTried = true; if (PerfFlags.On("crowdhumans")) { man = Resources.Load<Mesh>("CrowdMan"); woman = Resources.Load<Mesh>("CrowdWoman"); } }
		return w ? woman : man;
	}
	static readonly List<BoneWeight> mw = new List<BoneWeight>();
	static void AppendHuman(Mesh m, int sub, Color col)
	{
		if (sub >= m.subMeshCount) return;
		mv.Clear(); mn.Clear(); mt.Clear(); mw.Clear();
		m.GetVertices(mv); m.GetNormals(mn); m.GetTriangles(mt, sub); m.GetBoneWeights(mw);
		map.Clear(); Color32 cc = QualitySettings.activeColorSpace == ColorSpace.Linear ? col.linear : col;
		foreach (int i in mt)
		{
			if (!map.TryGetValue(i, out int k)) { k = v.Count; map[i] = k; v.Add(mv[i]); n.Add(mn[i]); c.Add(cc); w.Add(mw[i]); }
			t.Add(k);
		}
	}

	// The simple body's pagne: only two bones can move a point here, and the cloth folded between the legs (black, ragged). So it hangs
	// from the hips, a little wider, and each side follows its own thigh only a little. What a leg shows in front has the same color.
	static void Hang(int from, Vector3 hips, float ground)
	{
		float height = Mathf.Max(hips.y - ground, 0.1f);
		for (int i = from; i < v.Count; i++)
		{
			Vector3 p = v[i]; float part = Mathf.Clamp01((hips.y - p.y) / height), side = Mathf.Clamp((p.x - hips.x) / 0.17f, -1f, 1f);
			p.x = hips.x + (p.x - hips.x) * (1.10f + 0.10f * part); p.z = hips.z + (p.z - hips.z) * (1.14f + 0.55f * part); v[i] = p;
			float leg = 0.45f * Mathf.SmoothStep(0f, 1f, part / 0.35f) * Mathf.Abs(side); w[i] = new BoneWeight { boneIndex0 = 0, weight0 = 1f - leg, boneIndex1 = side > 0f ? 8 : 7, weight1 = leg };
		}
	}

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
		// the light body is made standing straight: put the joints straight while the mesh is made, then back
		Mesh human = bones.Count == 11 ? Human(MetaHumanCast.IsWoman(body)) : null;
		Quaternion[] pose = new Quaternion[bones.Count];
		if (human != null) for (int i = 1; i < bones.Count; i++) { pose[i] = bones[i].localRotation; bones[i].localRotation = Quaternion.identity; }
		Matrix4x4 toRoot = root.transform.worldToLocalMatrix;
		float tall = 0f, floor = 0f, basinUp = 0f, scarfUp = 0f;
		if (human != null)
		{
			Humans++; bool lady = MetaHumanCast.IsWoman(body); MeshRenderer pagne = parts.Find(x => x.name == "Wrap"), skinOf = parts.Find(x => x.name == "Skin");
			for (int h = 0; h < HumanParts.Length; h++)
			{
				MeshRenderer like = parts.Find(x => x.name == HumanParts[h]);
				if (like == null && h == 4) like = parts.Find(x => x.name == "Skin");   // (no hair: a bald head)
				Color col = like != null ? MetaHumanCast.Seen(HumanParts[h], lady, ColorOf(like, 0)) : Color.gray;
				if (h == 2 && pagne != null) { col = ColorOf(pagne, 0); col = (col.linear * MetaHumanWear.PrintMean).gamma; }   // (what moves under the pagne has its color)
				if (h == 4 && !lady && skinOf != null && MetaHumanCast.HairOf(body, false) == 2) col = ColorOf(skinOf, 0);             // (shaved, like the detailed body)
				AppendHuman(human, h, col);
			}
			// the top of the head and the soles: for the height, the scarf and the basin
			tall = float.MinValue; floor = float.MaxValue; foreach (Vector3 p in v) { tall = Mathf.Max(tall, p.y); floor = Mathf.Min(floor, p.y); }
			MeshRenderer basin = parts.Find(x => x.name == "Basin"), scarf = parts.Find(x => x.name == "Scarf");
			if (basin != null) basinUp = tall + 0.06f - toRoot.MultiplyPoint3x4(basin.transform.position).y; if (scarf != null) scarfUp = tall - 0.07f - toRoot.MultiplyPoint3x4(scarf.transform.position).y;
		}
		foreach (MeshRenderer r in parts)
		{
			if (human != null && Replaced.Contains(r.name)) continue;   // (what they carry and wear on top stays: basin, wrap, scarf, bandana)
			if (human != null && r.name == "Wrap" && t.Count > 0)   // (the pagne: the same cloth as the detailed people wear, not a barrel)
			{
				Vector3 J(int k) { return toRoot.MultiplyPoint3x4(bones[k].position); }
				int from = v.Count; Vector3 hipL = J(7), hipR = J(8); float ground = toRoot.MultiplyPoint3x4(r.transform.TransformPoint(new Vector3(0f, -1f, 0f))).y - 0.26f, up = hipL.y - ground;
				MetaHumanWear.Skirt(new Vector3((hipL.x + hipR.x) * 0.5f, 0f, (hipL.z + hipR.z) * 0.5f), up, J(9).y - ground, 0.09f, 0f, v, n, null, w, t, new[] { 0, 7, 8, 9, 10 });
				Color wrap = ColorOf(r, 0); Color32 wc = (QualitySettings.activeColorSpace == ColorSpace.Linear ? wrap.linear : wrap) * MetaHumanWear.PrintMean;
				for (int i = from; i < v.Count; i++) { v[i] += Vector3.up * ground; c.Add(wc); }
				Hang(from, (hipL + hipR) * 0.5f, ground);
				continue;
			}
			// the closest joint above this part moves it
			int bone = 0;
			for (Transform p = r.transform; p != null && p != root.transform; p = p.parent) { int k = bones.IndexOf(p); if (k > 0) { bone = k; break; } }
			Mesh m = r.GetComponent<MeshFilter>().sharedMesh;
			Matrix4x4 toR = toRoot * r.transform.localToWorldMatrix; float lift = human == null ? 0f : r.name == "Basin" || r.name == "Goods" ? basinUp : r.name == "Scarf" ? scarfUp : 0f;
			if (lift != 0f) toR = Matrix4x4.Translate(Vector3.up * lift) * toR;
			for (int s = 0; s < m.subMeshCount; s++) Append(m, s, toR, ColorOf(r, s), bone);
		}
		Mesh mesh = new Mesh { name = root.name + " fused", indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
		mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetColors(c); mesh.SetTriangles(t, 0); mesh.boneWeights = w.ToArray();
		Matrix4x4[] bind = new Matrix4x4[bones.Count];
		for (int i = 0; i < bones.Count; i++) bind[i] = bones[i].worldToLocalMatrix * root.transform.localToWorldMatrix;
		mesh.bindposes = bind;
		if (human != null) for (int i = 1; i < bones.Count; i++) bones[i].localRotation = pose[i];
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
		smr.sharedMaterial = PeopleMaterial;
		smr.quality = human != null ? SkinQuality.Bone2 : SkinQuality.Bone1;
		smr.updateWhenOffscreen = false;
		smr.localBounds = new Bounds(new Vector3(0, 1f, 0), new Vector3(2.5f, 3f, 2.5f));   // (stays valid when the person bends or lies down)
		smr.shadowCastingMode = ShadowCastingMode.On;
		foreach (MeshRenderer r in parts) { r.enabled = false; if (!b.parts.Contains(r)) b.parts.Add(r); }
		if (human != null) { float want = MetaHumanCast.HeightOf(body, MetaHumanCast.IsWoman(body)); if (want > 1f && tall - floor > 1f) root.transform.localScale = Vector3.one * Mathf.Clamp(want / (tall - floor), 0.8f, 1.15f); }   // as tall as their detailed body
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
				if (keep.Contains(p) || p.GetComponent<Body>() != null || p.GetComponent<PoliceLights>() != null || p.name.Contains("Driver") || p.name.StartsWith("Ad Slot") || p.name == "Rider" || p.name == "Passenger") return true;   // (ad slots stay separate: the ad system dresses them)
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

	// V20p speed: Unity's built-in sphere (768 triangles) and capsule (832) made each crowd person about 23,000 triangles.
	// The crowd body is only seen farther than 45 m (closer, a MetaHuman takes over), so the same shapes with fewer
	// segments look the same there: 168 and 192 triangles. Same size, same smooth normals.
	static Mesh lowSphere, lowCapsule;
	public static int ShapesSimplified;
	static Mesh Simpler(Mesh m)
	{
		if (m == null) return m;
		if (m.name == "Sphere" && m.vertexCount == 515) { if (lowSphere == null) lowSphere = Round("Low Sphere", 0f); ShapesSimplified++; return lowSphere; }
		if (m.name == "Capsule" && m.vertexCount == 550) { if (lowCapsule == null) lowCapsule = Round("Low Capsule", 0.5f); ShapesSimplified++; return lowCapsule; }
		return m;
	}
	// radius 0.5; half = half the straight middle part (0 = a sphere, 0.5 = Unity's capsule: 2 m tall)
	static Mesh Round(string name, float half)
	{
		const int seg = 12, ringsPerCap = 4;
		var vs = new List<Vector3>(); var ns = new List<Vector3>(); var ts = new List<int>();
		int rings = ringsPerCap * 2;   // latitude steps from top to bottom
		for (int i = 0; i <= rings; i++)
		{
			float a = Mathf.PI * i / rings;              // 0 at the top, pi at the bottom
			float y = Mathf.Cos(a) * 0.5f, r = Mathf.Sin(a) * 0.5f;
			float off = half > 0f ? (i <= ringsPerCap ? half : -half) : 0f;
			for (int j = 0; j <= seg; j++)
			{
				float b = 2f * Mathf.PI * j / seg;
				Vector3 n = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b));
				vs.Add(new Vector3(r * Mathf.Cos(b), y + off, r * Mathf.Sin(b))); ns.Add(n);
			}
			// a capsule repeats the equator ring once more, lower down: the straight middle
			if (half > 0f && i == ringsPerCap)
				for (int j = 0; j <= seg; j++)
				{
					float b = 2f * Mathf.PI * j / seg;
					vs.Add(new Vector3(0.5f * Mathf.Cos(b), -half, 0.5f * Mathf.Sin(b))); ns.Add(new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b)));
				}
		}
		int rows = vs.Count / (seg + 1);
		for (int i = 0; i < rows - 1; i++)
			for (int j = 0; j < seg; j++)
			{
				int a0 = i * (seg + 1) + j, a1 = a0 + 1, b0 = a0 + seg + 1, b1 = b0 + 1;
				if (i > 0) { ts.Add(a0); ts.Add(a1); ts.Add(b0); }            // (no slivers at the poles)
				if (i < rows - 2) { ts.Add(a1); ts.Add(b1); ts.Add(b0); }
			}
		Mesh m = new Mesh { name = name };
		m.SetVertices(vs); m.SetNormals(ns); m.SetTriangles(ts, 0); m.RecalculateBounds();
		return m;
	}

	static void Append(Mesh m, int sub, Matrix4x4 toRoot, Color col, int bone)
	{
		m = Simpler(m);
		if (sub >= m.subMeshCount) return;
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
