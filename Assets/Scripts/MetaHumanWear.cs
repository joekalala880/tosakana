using System.Collections.Generic;
using UnityEngine;

// What women in Kinshasa wear and carry, on the detailed people too: the pagne (a wax print wrapped round the hips, down to the
// ankles), the head scarf, and the basin of goods on the head. Made in code (no files): the skirt is one tube of cloth that hangs
// from the hips and follows both legs. The simple crowd body gets the same skirt (CrowdBaker), so nobody changes clothes when they
// come closer.
public static class MetaHumanWear
{
	public const int Prints = 3;
	public const float PrintMean = 0.8f;   // the print makes its color this much darker on average; the simple body has no print, it takes this instead
	public const int Around = 24;
	static readonly float[] At = { 0f, 0.07f, 0.16f, 0.28f, 0.42f, 0.56f, 0.70f, 0.85f, 1f };              // waist .. hem
	static readonly float[] Wide = { 0.168f, 0.188f, 0.200f, 0.202f, 0.196f, 0.196f, 0.198f, 0.196f, 0.190f };
	static readonly float[] Deep = { 0.112f, 0.136f, 0.156f, 0.162f, 0.162f, 0.162f, 0.168f, 0.176f, 0.180f };

	// The skirt around the point "mid" (y = 0 is the ground there), hips at hipY, knees at kneeY. bone: 0 pelvis, 1 and 2 the thighs
	// (left, right), 3 and 4 the lower legs. spread: how much further apart the ankles are than the hips while the cloth is made (the
	// MetaHuman stands with its legs apart then; walking, they come together and take the cloth along). Adds to the lists; first = the vertices that were there already.
	public static void Skirt(Vector3 mid, float hipY, float kneeY, float ankleY, float spread, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<BoneWeight> w, List<int> t, int[] bone)
	{
		int first = v.Count; float size = hipY / 0.93f, top = hipY + 0.035f * size, hem = ankleY + 0.02f * size;
		for (int r = 0; r < At.Length; r++)
		{
			float y = Mathf.Lerp(top, hem, At[r]), rx = Wide[r] * size + spread * Mathf.Clamp01((hipY - y) / (hipY - ankleY)), rz = Deep[r] * size;
			for (int a = 0; a <= Around; a++)
			{
				float g = a * Mathf.PI * 2f / Around, s = Mathf.Sin(g), c = Mathf.Cos(g);
				float fold = r > 2 ? 1f + 0.018f * Mathf.Sin(g * 7f + r * 0.4f) : 1f;   // (soft folds)
				v.Add(new Vector3(mid.x + s * rx * fold, y, mid.z - 0.05f * size * Mathf.SmoothStep(0f, 1f, At[r] * 1.3f) + c * rz * fold)); n.Add(new Vector3(s / rx, 0f, c / rz).normalized);
				if (uv != null) uv.Add(new Vector2(a * 5f / Around, At[r] * 4f));
				// the hips hold the waist; lower down each side goes with its own leg, the middle with both
				float right = Mathf.SmoothStep(0f, 1f, (s + 0.75f) / 1.5f), legs = 0.94f * Mathf.SmoothStep(0f, 1f, (hipY + 0.02f * size - y) / (0.30f * size));
				float low = 0.88f * Mathf.SmoothStep(0f, 1f, (kneeY + 0.04f * size - y) / (0.30f * size));
				w.Add(Weights(bone, 1f - legs, legs * (1f - right) * (1f - low), legs * right * (1f - low), legs * (1f - right) * low, legs * right * low));
			}
		}
		for (int r = 0; r + 1 < At.Length; r++)
			for (int a = 0; a < Around; a++)
			{
				int p = first + r * (Around + 1) + a, q = p + Around + 1;
				t.Add(p); t.Add(q); t.Add(p + 1); t.Add(p + 1); t.Add(q); t.Add(q + 1);
			}
	}
	static BoneWeight Weights(int[] bone, params float[] f)
	{
		int[] i = { 0, 1, 2, 3, 4 }; System.Array.Sort(i, (a, b) => f[b].CompareTo(f[a])); float sum = f[i[0]] + f[i[1]] + f[i[2]] + f[i[3]];
		return new BoneWeight { boneIndex0 = bone[i[0]], boneIndex1 = bone[i[1]], boneIndex2 = bone[i[2]], boneIndex3 = bone[i[3]], weight0 = f[i[0]] / sum, weight1 = f[i[1]] / sum, weight2 = f[i[2]] / sum, weight3 = f[i[3]] / sum };
	}

	// ---------- on one detailed person (made once per person of the pool, standing at rest) ----------
	public class Set { public Renderer skirt; public PagneCloth cloth; public GameObject scarf, load; public Renderer[] scarfR; }
	public static readonly List<Set> All = new List<Set>();   // (for the tests)
	public static Set Make(GameObject go, Material cloth, Transform head)
	{
		Dictionary<string, Transform> by = new Dictionary<string, Transform>(); foreach (Transform x in go.GetComponentsInChildren<Transform>(true)) if (!by.ContainsKey(x.name)) by[x.name] = x;
		Transform[] b = new Transform[5]; string[] names = { "pelvis", "thigh_l", "thigh_r", "calf_l", "calf_r" }; Transform foot;
		for (int i = 0; i < 5; i++) if (!by.TryGetValue(names[i], out b[i])) return null;
		if (!by.TryGetValue("foot_l", out foot) || cloth == null || head == null) return null;
		Set s = new Set();
		GameObject k = new GameObject("Pagne"); k.transform.SetParent(go.transform, false); k.layer = go.layer;
		s.cloth = k.AddComponent<PagneCloth>(); s.cloth.Make(go.transform, b, foot, by.TryGetValue("foot_r", out foot) ? foot : null, Around, At.Length); s.skirt = k.AddComponent<MeshRenderer>(); s.skirt.sharedMaterial = Plain(cloth, true);
		k.SetActive(false);
		// the scarf: wound round the head, with a knot
		s.scarf = new GameObject("Head Scarf"); s.scarf.transform.SetPositionAndRotation(head.position, go.transform.rotation); s.scarf.transform.localScale = go.transform.lossyScale; s.scarf.transform.SetParent(head, true); Material m = Plain(cloth, true);
		s.scarfR = new[] { Ball(s.scarf, m, new Vector3(0f, 0.122f, 0.008f), new Vector3(0.190f, 0.166f, 0.228f), new Vector3(-22f, 0f, 0f)), Ball(s.scarf, m, new Vector3(0f, 0.190f, -0.045f), new Vector3(0.120f, 0.085f, 0.110f), Vector3.zero) }; s.scarf.SetActive(false);
		s.load = new GameObject("Load"); s.load.transform.SetPositionAndRotation(head.position, go.transform.rotation); s.load.transform.localScale = go.transform.lossyScale; s.load.transform.SetParent(head, true); s.load.SetActive(false); All.Add(s);
		return s;
	}
	static Mesh ball;
	static Renderer Ball(GameObject on, Material m, Vector3 at, Vector3 size, Vector3 turn)
	{
		if (ball == null) { GameObject p = GameObject.CreatePrimitive(PrimitiveType.Sphere); ball = p.GetComponent<MeshFilter>().sharedMesh; if (Application.isPlaying) Object.Destroy(p); else Object.DestroyImmediate(p); }
		GameObject g = new GameObject("Cloth"); g.layer = on.layer; g.transform.SetParent(on.transform, false); g.transform.localPosition = at; g.transform.localScale = size; g.transform.localRotation = Quaternion.Euler(turn);
		g.AddComponent<MeshFilter>().sharedMesh = ball; MeshRenderer r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; return r;
	}
	// the same kind of material as the clothes (so the game has it already), without their picture
	static Material Plain(Material cloth, bool print)
	{
		Material m = new Material(cloth) { name = "Pagne" };
		foreach (string p in new[] { "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" }) if (m.HasProperty(p)) m.SetTexture(p, null);
		m.SetTexture("_BaseMap", null); m.SetTextureScale("_BaseMap", Vector2.one); m.SetTextureOffset("_BaseMap", Vector2.zero); if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f); if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f); if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
		return m;
	}

	// a piece of clothing that is not worn now: not drawn at all
	public static void Shown(Material m, bool on) { foreach (string pass in new[] { "UniversalForward", "UniversalForwardOnly", "ShadowCaster", "DepthOnly", "DepthNormals", "DepthNormalsOnly" }) m.SetShaderPassEnabled(pass, on); }

	// skirt / scarf: null = does not wear it. load: the simple person's basin and goods, copied as they are
	public static void Wear(Set s, Color? skirt, Color? scarf, int person, List<Renderer> load)
	{
		if (s == null) return;
		s.skirt.gameObject.SetActive(skirt.HasValue); s.scarf.SetActive(scarf.HasValue);
		if (skirt.HasValue) Dye(s.skirt.sharedMaterial, skirt.Value, person);
		if (scarf.HasValue) Dye(s.scarfR[0].sharedMaterial, scarf.Value, person + 1);
		for (int i = s.load.transform.childCount - 1; i >= 0; i--) { GameObject old = s.load.transform.GetChild(i).gameObject; if (Application.isPlaying) Object.Destroy(old); else Object.DestroyImmediate(old); }
		Renderer basin = load == null ? null : load.Find(r => r != null && r.name == "Basin"); s.load.SetActive(basin != null); if (basin == null) return;
		MaterialPropertyBlock b = new MaterialPropertyBlock(); Transform o = basin.transform.root == basin.transform ? basin.transform : basin.GetComponentInParent<Body>() != null ? basin.GetComponentInParent<Body>().transform : basin.transform.parent;
		foreach (Renderer r in load)
		{
			if (r == null || (r.name != "Basin" && r.name != "Goods")) continue; MeshFilter f = r.GetComponent<MeshFilter>(); if (f == null) continue;
			GameObject g = new GameObject(r.name); g.layer = s.load.layer; g.transform.SetParent(s.load.transform, false); g.transform.localPosition = new Vector3(0f, scarf.HasValue ? 0.268f : 0.256f, 0f) + Quaternion.Inverse(o.rotation) * (r.transform.position - basin.transform.position); g.transform.localScale = r.transform.lossyScale;
			g.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh; MeshRenderer c = g.AddComponent<MeshRenderer>(); c.sharedMaterials = r.sharedMaterials; r.GetPropertyBlock(b); if (!b.isEmpty) c.SetPropertyBlock(b);
		}
	}
	static void Dye(Material m, Color c, int person) { m.SetTexture("_BaseMap", Print(((person % Prints) + Prints) % Prints)); m.SetColor("_BaseColor", c); }

	// ---------- the wax prints: dots in rings, waves, diamonds (our own simple patterns) ----------
	static readonly Texture2D[] prints = new Texture2D[Prints];
	static Texture2D Print(int k)
	{
		if (prints[k] != null) return prints[k];
		const int N = 128; Color32[] p = new Color32[N * N]; double sum = 0;
		float[] f = new float[N * N];
		for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
		{
			float u = (x + 0.5f) / N, v = (y + 0.5f) / N, a = 1f;
			if (k == 0) { float d = Mathf.Min(Ring(u, v, 0.25f, 0.25f), Ring(u, v, 0.75f, 0.75f)); a = d < 0.055f ? 0.28f : d < 0.11f ? 1f : d < 0.15f ? 0.42f : d > 0.27f ? 0.72f : 1f; }
			else if (k == 1) { float s = Mathf.Repeat(v * 4f + 0.35f * Mathf.Sin(u * Mathf.PI * 4f), 1f); a = s < 0.16f ? 0.3f : s < 0.30f ? 0.75f : 1f; }
			else { float d = Mathf.Abs(Mathf.Repeat(u * 2f, 1f) - 0.5f) + Mathf.Abs(Mathf.Repeat(v * 2f, 1f) - 0.5f); a = d < 0.14f ? 0.35f : d < 0.36f ? 1f : d < 0.46f ? 0.4f : 0.85f; }
			f[y * N + x] = a; sum += a;
		}
		float mul = PrintMean / (float)(sum / (N * N));
		for (int i = 0; i < p.Length; i++) { byte g = (byte)(255f * Mathf.LinearToGammaSpace(Mathf.Clamp01(f[i] * mul))); p[i] = new Color32(g, g, g, 255); }
		Texture2D t = new Texture2D(N, N, TextureFormat.RGB24, true) { name = "Wax print " + k, wrapMode = TextureWrapMode.Repeat, anisoLevel = 2 }; t.SetPixels32(p); t.Apply(true, true); return prints[k] = t;
	}
	static float Ring(float u, float v, float x, float y) { u = Mathf.Abs(u - x); v = Mathf.Abs(v - y); u = Mathf.Min(u, 1f - u); v = Mathf.Min(v, 1f - v); return Mathf.Sqrt(u * u + v * v); }
}

// The cloth of one pagne, worked out every frame after the legs have moved. The waist follows the hips. Below it every ring of cloth
// is wrapped round both legs at that height, like a real wrap: a leg can't come through, and the light is right (moved by the bones
// alone, the cloth between the legs kept the light of its old side: black). Sitting or lying people keep the cloth of the bones.
[DefaultExecutionOrder(5000)]
public class PagneCloth : MonoBehaviour
{
	Transform root; Transform[] bone; Transform footL, footR; Matrix4x4[] bind; Vector3[] rest, now, nor; BoneWeight[] w; Mesh mesh; int around, rings; float size; readonly Matrix4x4[] m = new Matrix4x4[5];
	const int Dirs = 48; static readonly Vector2[] outline = new Vector2[Dirs + 1], around1 = new Vector2[Dirs], points = new Vector2[10]; static readonly float[] far = new float[Dirs + 1];
	public void Make(Transform r, Transform[] b, Transform fl, Transform fr, int a, int n)
	{
		root = r; bone = b; footL = fl; footR = fr != null ? fr : fl; around = a; rings = n; Matrix4x4 to = root.worldToLocalMatrix; Vector3 P(Transform x) { return to.MultiplyPoint3x4(x.position); }
		List<Vector3> v = new List<Vector3>(), nn = new List<Vector3>(); List<Vector2> uv = new List<Vector2>(); List<BoneWeight> ww = new List<BoneWeight>(); List<int> t = new List<int>(); size = P(b[1]).y / 0.93f;
		Vector3 mid = (P(b[1]) + P(b[2])) * 0.5f; MetaHumanWear.Skirt(new Vector3(mid.x, 0f, mid.z), P(b[1]).y, P(b[3]).y, P(fl).y, Mathf.Abs(P(fl).x - mid.x) - Mathf.Abs(P(b[1]).x - mid.x), v, nn, uv, ww, t, new[] { 0, 1, 2, 3, 4 });
		rest = v.ToArray(); now = v.ToArray(); nor = nn.ToArray(); w = ww.ToArray(); bind = new Matrix4x4[5]; for (int i = 0; i < 5; i++) bind[i] = b[i].worldToLocalMatrix * root.localToWorldMatrix;
		mesh = new Mesh { name = "Pagne" }; mesh.MarkDynamic(); mesh.vertices = rest; mesh.normals = nor; mesh.SetUVs(0, uv); mesh.triangles = t.ToArray(); mesh.RecalculateTangents(); mesh.bounds = new Bounds(new Vector3(0f, 0.6f, 0f), new Vector3(2.4f, 2.4f, 2.4f)); gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
		for (int i = 0; i < Dirs; i++) around1[i] = new Vector2(Mathf.Sin(i * Mathf.PI * 2f / Dirs), Mathf.Cos(i * Mathf.PI * 2f / Dirs));
	}
	void OnDestroy() { if (mesh != null) { if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh); } }
	public static long Ticks; public static int Runs;   // (for the tests: the time all pagnes took)
	void LateUpdate() { long t = System.Diagnostics.Stopwatch.GetTimestamp(); Follow(); Ticks += System.Diagnostics.Stopwatch.GetTimestamp() - t; Runs++; }
	public void Follow()
	{
		if (mesh == null) return;
		Matrix4x4 to = root.worldToLocalMatrix; for (int i = 0; i < 5; i++) m[i] = to * bone[i].localToWorldMatrix * bind[i];
		Vector3 hl = to.MultiplyPoint3x4(bone[1].position), hr = to.MultiplyPoint3x4(bone[2].position), kl = to.MultiplyPoint3x4(bone[3].position), kr = to.MultiplyPoint3x4(bone[4].position), fl = to.MultiplyPoint3x4(footL.position), fr = to.MultiplyPoint3x4(footR.position);
		int row = around + 1;
		for (int i = 0; i < rest.Length; i++)
		{
			BoneWeight b = w[i]; Vector3 r = rest[i], p = m[b.boneIndex0].MultiplyPoint3x4(r) * b.weight0;
			if (b.weight1 > 0.001f) p += m[b.boneIndex1].MultiplyPoint3x4(r) * b.weight1; if (b.weight2 > 0.001f) p += m[b.boneIndex2].MultiplyPoint3x4(r) * b.weight2; if (b.weight3 > 0.001f) p += m[b.boneIndex3].MultiplyPoint3x4(r) * b.weight3;
			now[i] = p;
		}
		// standing, walking, running: at least one thigh points down (sitting or lying: none)
		float wrap = Mathf.InverseLerp(0.3f, 0.5f, Mathf.Max((hl - kl).normalized.y, (hr - kr).normalized.y)), waist = (hl.y + hr.y) * 0.5f + 0.035f * size, hem = rest[(rings - 1) * row].y;
		if (wrap > 0f && waist > hem + 0.3f * size)
			for (int r = 1; r < rings; r++)
			{
				float part = Mathf.InverseLerp(rest[0].y, hem, rest[r * row].y), much = wrap * (r == 1 ? 0.35f : r == 2 ? 0.75f : 1f), y = Mathf.Lerp(waist, hem, part); Ring(hl, kl, fl, hr, kr, fr, y, part);
				for (int a = 0, k = 0; a <= around; a++)
				{
					float want = far[Dirs] * a / around; while (k < Dirs - 1 && far[k + 1] < want) k++;
					Vector2 q = Vector2.Lerp(outline[k], outline[k + 1], (want - far[k]) / Mathf.Max(far[k + 1] - far[k], 1e-6f)), side = outline[k + 1] - outline[k]; side = new Vector2(-side.y, side.x).normalized;   // (outwards)
					q += side * (r > 2 ? 0.004f * size * (1f + Mathf.Sin(a * 7f * Mathf.PI * 2f / around + r * 0.4f)) : 0f);   // (soft folds)
					now[r * row + a] = Vector3.Lerp(now[r * row + a], new Vector3(q.x, y, q.y), much);
				}
			}
		for (int r = 0; r < rings; r++)
			for (int a = 0; a <= around; a++)
			{
				int i = r * row + a; Vector3 along = now[r * row + (a + 1 > around ? 1 : a + 1)] - now[r * row + (a - 1 < 0 ? around - 1 : a - 1)], down = now[Mathf.Min(r + 1, rings - 1) * row + a] - now[Mathf.Max(r - 1, 0) * row + a];
				nor[i] = Vector3.Cross(down, along).normalized;
			}
		mesh.vertices = now; mesh.normals = nor;
	}
	// the tightest line round both legs at the height y (x and z), starting in front; far = how far along it each point is
	void Ring(Vector3 hl, Vector3 kl, Vector3 fl, Vector3 hr, Vector3 kr, Vector3 fr, float y, float part)
	{
		// each leg a little above and below too, and its knee: the cloth between two rings is straight
		float half = 0.06f * size; int n = 0; for (int k = -1; k < 2; k++) { float h = y + half * k; Vector2 l = Leg(hl, kl, fl, h), g = Leg(hr, kr, fr, h); points[n++] = Vector2.MoveTowards(l, g, Mathf.Max(0f, fl.y - h) * 2f); points[n++] = Vector2.MoveTowards(g, l, Mathf.Max(0f, fr.y - h) * 2f); }
		Vector2 mid = (points[2] + points[3]) * 0.5f;
		if (Mathf.Abs(kl.y - y) < half * 2f) points[n++] = new Vector2(kl.x, kl.z); if (Mathf.Abs(kr.y - y) < half * 2f) points[n++] = new Vector2(kr.x, kr.z);
		float thick = Mathf.Lerp(0.108f, 0.086f, part * 1.4f) * size, wide = Mathf.Lerp(0.198f, 0.170f, part) * size, deep = Mathf.Lerp(0.155f, 0.125f, part) * size; Vector2 back = new Vector2(0f, -0.02f * size * (1f - part));
		int first = 0; Vector2 before = Vector2.zero;
		for (int i = 0; i < Dirs; i++)
		{
			Vector2 d = around1[i], e = new Vector2(d.x * wide * wide, d.y * deep * deep), best = mid + back + e / Mathf.Sqrt(d.x * e.x + d.y * e.y); float most = Vector2.Dot(best, d);
			for (int k = 0; k < n; k++) { float x = Vector2.Dot(points[k], d) + thick; if (x > most) { most = x; best = points[k] + d * thick; } }
			hull[i] = best;
		}
		// start where the line straight forward from the middle crosses it (so the print does not jump from leg to leg)
		Vector2 start = hull[0];
		for (int i = 0; i < Dirs; i++) { before = hull[i]; Vector2 next = hull[(i + 1) % Dirs]; if (before.x <= mid.x && next.x > mid.x && (before.y + next.y) * 0.5f > mid.y) { first = i + 1; start = Vector2.Lerp(before, next, (mid.x - before.x) / (next.x - before.x)); break; } }
		outline[0] = start; far[0] = 0f; for (int i = 1; i < Dirs; i++) outline[i] = hull[(first + i - 1) % Dirs]; outline[Dirs] = start;
		// (one corner fewer than the line has: the last one lies next to the start)
		for (int i = 1; i <= Dirs; i++) far[i] = far[i - 1] + (outline[i] - outline[i - 1]).magnitude;
	}
	static readonly Vector2[] hull = new Vector2[Dirs];
	// where the leg is at the height y (under a lifted foot, Ring lets the cloth hang back towards the other leg)
	static Vector2 Leg(Vector3 hip, Vector3 knee, Vector3 foot, float y)
	{
		Vector3 p = y > knee.y ? Vector3.Lerp(knee, hip, Mathf.InverseLerp(knee.y, hip.y, y)) : Vector3.Lerp(foot, knee, Mathf.InverseLerp(foot.y, knee.y, y)); return new Vector2(p.x, p.z);
	}
}
