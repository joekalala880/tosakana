using System.Collections.Generic;
using UnityEngine;

// Version 20 (staging): Congolese clothing for the people of the city, made in code.
// - Wax-print fabrics (pagne): original repeating patterns drawn at start-up (rings, leaves, fans, diamonds, waves, dots)
//   in the colours of the reference photos. 256 px each, so a dozen fabrics cost about 3 MB of memory and 0 bytes of download.
// - Football shirts: plain, striped or with a sash and a back number band (no real club, no badge).
// - Garments: the long wrap skirt, the head wrap (with its knot), the loose shirt, the sapeur suit, hat and cane,
//   and head-carried loads (a tray of eggs or bread, a basin, a bundle) like the vendors in the photos.
// Bodies keep the Body joints of CityBuilderPeople, so every walk and fight animation still works.
public static class PeopleKit
{
	// ---------- fabrics ----------
	static readonly Color[][] Palettes =
	{
		new[] { new Color(0.95f, 0.55f, 0.08f), new Color(0.10f, 0.28f, 0.62f), new Color(0.98f, 0.85f, 0.25f), new Color(0.05f, 0.05f, 0.08f) },
		new[] { new Color(0.12f, 0.50f, 0.28f), new Color(0.95f, 0.80f, 0.15f), new Color(0.75f, 0.15f, 0.12f), new Color(0.98f, 0.95f, 0.88f) },
		new[] { new Color(0.45f, 0.15f, 0.50f), new Color(0.98f, 0.60f, 0.15f), new Color(0.15f, 0.55f, 0.65f), new Color(0.95f, 0.92f, 0.85f) },
		new[] { new Color(0.10f, 0.35f, 0.75f), new Color(0.95f, 0.95f, 0.92f), new Color(0.90f, 0.35f, 0.10f), new Color(0.10f, 0.12f, 0.20f) },
		new[] { new Color(0.80f, 0.12f, 0.20f), new Color(0.98f, 0.82f, 0.30f), new Color(0.10f, 0.45f, 0.25f), new Color(0.15f, 0.08f, 0.05f) },
		new[] { new Color(0.98f, 0.75f, 0.10f), new Color(0.55f, 0.25f, 0.10f), new Color(0.20f, 0.60f, 0.30f), new Color(0.98f, 0.97f, 0.90f) },
	};

	static readonly Dictionary<int, Texture2D> waxCache = new Dictionary<int, Texture2D>();
	// A tileable wax print: design 0..5, palette 0..5
	public static Texture2D Wax(int design, int palette)
	{
		int key = design * 16 + palette; Texture2D t;
		if (waxCache.TryGetValue(key, out t) && t != null) return t;
		const int N = 256; var px = new Color32[N * N]; Color[] p = Palettes[palette % Palettes.Length];
		for (int y = 0; y < N; y++)
			for (int x = 0; x < N; x++)
			{
				float u = x / (float)N, v = y / (float)N; Color c = p[0];
				switch (design % 6)
				{
					case 0:   // concentric rings on a ground, offset rows
					{
						float cu = (u * 4f + (Mathf.Floor(v * 4f) % 2) * 0.5f) % 1f - 0.5f, cv = (v * 4f) % 1f - 0.5f;
						float r = Mathf.Sqrt(cu * cu + cv * cv); int ring = (int)(r * 9f);
						c = r > 0.48f ? p[3] : p[ring % 3];
						break;
					}
					case 1:   // leaves: almond shapes with a midrib, diagonal
					{
						float a = (u + v) * 3f, b = (u - v) * 3f; float fa = a - Mathf.Floor(a) - 0.5f, fb = b - Mathf.Floor(b) - 0.5f;
						float leaf = fa * fa * 3f + fb * fb * 12f;
						c = leaf < 0.18f ? (Mathf.Abs(fb) < 0.02f ? p[3] : p[1]) : leaf < 0.24f ? p[2] : p[0];
						break;
					}
					case 2:   // fans: quarter circles with rays
					{
						float cu = (u * 4f) % 1f, cv = (v * 4f) % 1f; float r = Mathf.Sqrt(cu * cu + cv * cv), ang = Mathf.Atan2(cv, cu);
						c = r < 0.9f ? ((int)(ang * 10f) % 2 == 0 ? p[1] : p[2]) : r < 1.0f ? p[3] : p[0];
						break;
					}
					case 3:   // diamonds with a dot
					{
						float cu = Mathf.Abs((u * 6f) % 1f - 0.5f), cv = Mathf.Abs((v * 6f) % 1f - 0.5f); float d = cu + cv;
						c = d < 0.12f ? p[3] : d < 0.32f ? p[1] : d < 0.38f ? p[2] : p[0];
						break;
					}
					case 4:   // waves: bold bands that ripple
					{
						float w = v * 5f + Mathf.Sin(u * Mathf.PI * 4f) * 0.35f; int band = (int)Mathf.Floor(w * 2f);
						c = p[((band % 4) + 4) % 4];
						break;
					}
					default:  // big dots and small dots
					{
						float cu = (u * 5f) % 1f - 0.5f, cv = (v * 5f) % 1f - 0.5f; float r = Mathf.Sqrt(cu * cu + cv * cv);
						float su = (u * 10f + 0.5f) % 1f - 0.5f, sv = (v * 10f + 0.5f) % 1f - 0.5f;
						c = r < 0.25f ? p[1] : r < 0.3f ? p[3] : (su * su + sv * sv < 0.01f ? p[2] : p[0]);
						break;
					}
				}
				// a little cloth grain so it does not look printed on plastic
				float g = 0.94f + 0.06f * Mathf.PerlinNoise(x * 0.9f, y * 0.9f);
				px[y * N + x] = new Color(c.r * g, c.g * g, c.b * g, 1f);
			}
		t = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "wax " + design + "/" + palette, wrapMode = TextureWrapMode.Repeat, anisoLevel = 2 };
		t.SetPixels32(px); t.Apply(true, true);   // no CPU copy kept
		t.hideFlags = HideFlags.DontUnloadUnusedAsset; waxCache[key] = t; return t;
	}

	// A football shirt: two colours, plain / stripes / hoops / sash (no club, no badge, no sponsor)
	public static Texture2D Jersey(Color a, Color b, int kind)
	{
		const int N = 64; var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
		var px = new Color32[N * N];
		for (int y = 0; y < N; y++)
			for (int x = 0; x < N; x++)
			{
				bool alt = kind == 1 ? (x / 8) % 2 == 0 : kind == 2 ? (y / 8) % 2 == 0 : kind == 3 ? Mathf.Abs(x - y) < 7 : false;
				px[y * N + x] = alt ? b : a;
			}
		t.SetPixels32(px); t.Apply(true, true); return t;
	}

	public static Material Plain(Color c, float smooth = 0.15f) { return Cloth(Texture2D.whiteTexture, 1f, c, smooth); }
	public static Material Cloth(Texture2D tex, float tile, Color tint, float smooth = 0.15f)
	{
		var m = new Material(VehicleLooks.LitShader ?? Shader.Find("Universal Render Pipeline/Lit"));
		m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", new Vector2(tile, tile)); m.SetColor("_BaseColor", tint);
		m.SetFloat("_Smoothness", smooth); m.enableInstancing = true; return m;
	}

	// ---------- garments (meshes in the body's own frame: feet at y = 0, facing +z) ----------
	// The long wrap skirt (pagne): a slightly flared tube from the waist to the ankles, with a fold where it is tied
	public static Mesh WrapSkirt(float waistY = 1.0f, float hem = 0.12f, float waistR = 0.19f, float hemR = 0.25f)
	{
		var b = new StreetKit.B(1); int seg = 14, rows = 5; int s0 = b.v.Count;
		for (int j = 0; j <= rows; j++)
		{
			float a = j / (float)rows, y = Mathf.Lerp(waistY, hem, a), r = Mathf.Lerp(waistR, hemR, Mathf.Sqrt(a));
			for (int i = 0; i <= seg; i++)
			{
				float an = i * Mathf.PI * 2f / seg; float rr = r * (1f + 0.04f * Mathf.Sin(an * 5f + j));   // soft folds
				b.v.Add(new Vector3(Mathf.Cos(an) * rr * 1.1f, y, Mathf.Sin(an) * rr * 0.85f));
			}
		}
		for (int j = 0; j < rows; j++)
			for (int i = 0; i < seg; i++)
			{
				int a = s0 + j * (seg + 1) + i, c = a + seg + 1;
				b.t[0].AddRange(new[] { a, a + 1, c, a + 1, c + 1, c });
				b.t[0].AddRange(new[] { a, c, a + 1, a + 1, c, c + 1 });   // inside too (open hem)
			}
		b.Box(0, new Vector3(0.12f, waistY - 0.03f, 0.15f), new Vector3(0.1f, 0.12f, 0.04f), Quaternion.Euler(0, 0, 20));   // the tuck
		return SkirtUV(b.Mesh("wrap skirt"));
	}
	// cylindrical UVs so the wax print wraps round
	static Mesh SkirtUV(Mesh m)
	{
		var v = m.vertices; var uv = new Vector2[v.Length];
		for (int i = 0; i < v.Length; i++) uv[i] = new Vector2(Mathf.Atan2(v[i].z, v[i].x) / (Mathf.PI * 2f) + 0.5f, v[i].y);
		m.uv = uv; return m;
	}
	// The head wrap (duku / foulard): a tall rounded wrap with a knot on top, sitting on the head (head pivot frame)
	public static Mesh HeadWrap(int seed)
	{
		var r = new System.Random(seed); var b = new StreetKit.B(1);
		float h = 0.16f + (float)r.NextDouble() * 0.08f;
		int seg = 12, rows = 4; int s0 = b.v.Count;
		for (int j = 0; j <= rows; j++)
		{
			float a = j / (float)rows; float y = 0.16f + a * h; float rad = Mathf.Lerp(0.135f, 0.09f, a * a) * (1f + 0.15f * Mathf.Sin(a * 3f));
			for (int i = 0; i <= seg; i++) { float an = i * Mathf.PI * 2f / seg; b.v.Add(new Vector3(Mathf.Cos(an) * rad, y, Mathf.Sin(an) * rad * 1.1f - 0.02f)); }
		}
		for (int j = 0; j < rows; j++)
			for (int i = 0; i < seg; i++) { int a = s0 + j * (seg + 1) + i, c = a + seg + 1; b.t[0].AddRange(new[] { a, c, a + 1, a + 1, c, c + 1 }); }
		b.Box(0, new Vector3(0.02f, 0.16f + h + 0.02f, 0.02f), new Vector3(0.14f, 0.07f, 0.09f), Quaternion.Euler(0, 30, 15));   // the knot
		b.Box(0, new Vector3(-0.03f, 0.16f + h, -0.06f), new Vector3(0.08f, 0.06f, 0.12f), Quaternion.Euler(20, -20, 0));
		return SkirtUV(b.Mesh("head wrap"));
	}
	// The sapeur's hat (a fedora: crown and brim) and cane
	public static Mesh Fedora()
	{
		var b = new StreetKit.B(2);   // 0 felt, 1 band
		b.Tube(0, new Vector3(0, 0.25f, 0), new Vector3(0, 0.37f, 0), 0.11f, 14);
		int seg = 16; int c0 = b.v.Count; b.v.Add(new Vector3(0, 0.37f, 0));
		for (int i = 0; i <= seg; i++) { float an = i * Mathf.PI * 2f / seg; b.v.Add(new Vector3(Mathf.Cos(an) * 0.11f, 0.37f, Mathf.Sin(an) * 0.11f)); }
		for (int i = 0; i < seg; i++) b.t[0].AddRange(new[] { c0, c0 + 2 + i, c0 + 1 + i });
		for (int i = 0; i < seg; i++)   // the brim, curled up a little at the sides
		{
			float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
			Vector3 i0 = new Vector3(Mathf.Cos(a0) * 0.11f, 0.25f, Mathf.Sin(a0) * 0.11f), i1 = new Vector3(Mathf.Cos(a1) * 0.11f, 0.25f, Mathf.Sin(a1) * 0.11f);
			Vector3 o0 = new Vector3(Mathf.Cos(a0) * 0.2f, 0.25f + 0.02f * Mathf.Abs(Mathf.Cos(a0)), Mathf.Sin(a0) * 0.2f), o1 = new Vector3(Mathf.Cos(a1) * 0.2f, 0.25f + 0.02f * Mathf.Abs(Mathf.Cos(a1)), Mathf.Sin(a1) * 0.2f);
			b.Quad(0, i0, i1, o1, o0); b.Quad(0, o0, o1, i1, i0);
		}
		b.Tube(1, new Vector3(0, 0.255f, 0), new Vector3(0, 0.285f, 0), 0.113f, 14);
		return b.Mesh("fedora");
	}
	public static Mesh Cane() { var b = new StreetKit.B(1); b.Tube(0, Vector3.zero, new Vector3(0, 0.9f, 0), 0.012f, 6); b.Box(0, new Vector3(0, 0.92f, 0.03f), new Vector3(0.025f, 0.03f, 0.09f)); return b.Mesh("cane"); }

	// Loads carried on the head (head pivot frame): 0 tray of eggs, 1 basin of fruit, 2 bundle, 3 tray of bread
	public static Mesh HeadLoad(int kind)
	{
		var b = new StreetKit.B(3);   // 0 tray / basin, 1 goods, 2 cloth ring (the "nkata" under the load)
		b.Tube(2, new Vector3(0, 0.31f, 0), new Vector3(0, 0.34f, 0), 0.08f, 8);
		switch (kind)
		{
			case 0: b.Box(0, new Vector3(0, 0.36f, 0), new Vector3(0.5f, 0.03f, 0.5f));
				for (int k = 0; k < 4; k++) b.Box(1, new Vector3(0, 0.4f + k * 0.07f, 0), new Vector3(0.46f, 0.06f, 0.46f));   // stacked egg trays
				break;
			case 1: { int seg = 10; for (int i = 0; i < seg; i++) { float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
					Vector3 t0 = new Vector3(Mathf.Cos(a0) * 0.32f, 0.5f, Mathf.Sin(a0) * 0.32f), t1 = new Vector3(Mathf.Cos(a1) * 0.32f, 0.5f, Mathf.Sin(a1) * 0.32f);
					Vector3 b0 = new Vector3(Mathf.Cos(a0) * 0.2f, 0.35f, Mathf.Sin(a0) * 0.2f), b1 = new Vector3(Mathf.Cos(a1) * 0.2f, 0.35f, Mathf.Sin(a1) * 0.2f);
					b.Quad(0, b0, b1, t1, t0); b.Quad(0, t0, t1, b1, b0); }
				for (int k = 0; k < 9; k++) b.Box(1, new Vector3(Mathf.Cos(k * 0.7f) * 0.15f * (k % 3), 0.5f + (k % 2) * 0.04f, Mathf.Sin(k * 0.7f) * 0.15f * (k % 3)), Vector3.one * 0.09f);
				break; }
			case 2: b.Box(1, new Vector3(0, 0.45f, 0), new Vector3(0.55f, 0.22f, 0.4f), Quaternion.Euler(0, 15, 0)); break;
			default: b.Box(0, new Vector3(0, 0.36f, 0), new Vector3(0.6f, 0.03f, 0.45f));
				for (int k = 0; k < 6; k++) b.Tube(1, new Vector3(-0.22f + (k % 3) * 0.22f, 0.41f, -0.1f + (k / 3) * 0.2f), new Vector3(-0.22f + (k % 3) * 0.22f, 0.41f, 0.1f + (k / 3) * 0.2f - 0.15f), 0.04f, 6);
				break;
		}
		return b.Mesh("head load");
	}

	// ---------- a person (static pose): for the look lab, parked scenes and passengers seated in vehicles ----------
	static readonly Color[] Skins = { new Color(0.36f, 0.22f, 0.14f), new Color(0.27f, 0.16f, 0.10f), new Color(0.45f, 0.29f, 0.18f), new Color(0.31f, 0.19f, 0.12f) };
	static GameObject Prim(Transform p, PrimitiveType t, Material m, Vector3 at, Vector3 size, Vector3 euler = default)
	{
		var g = GameObject.CreatePrimitive(t); Object.DestroyImmediate(g.GetComponent<Collider>());
		g.transform.SetParent(p, false); g.transform.localPosition = at; g.transform.localScale = size; g.transform.localRotation = Quaternion.Euler(euler);
		g.GetComponent<Renderer>().sharedMaterial = m; return g;
	}
	static GameObject MeshAt(Transform p, Mesh mesh, Vector3 at, params Material[] m)
	{
		var g = new GameObject(mesh.name); g.transform.SetParent(p, false); g.transform.localPosition = at;
		g.AddComponent<MeshFilter>().sharedMesh = mesh; g.AddComponent<MeshRenderer>().sharedMaterials = m; return g;
	}
	// ---------- one smooth skinned body (replaces the capsules) ----------
	// The body is lofted as horizontal cross-sections at rest (standing, arms down), so it is one continuous skin:
	// hips, waist, chest (bust for women), shoulders, neck, a sculpted head with jaw; tapered arms (deltoid, biceps,
	// elbow, forearm, wrist, hand) and legs (thigh, knee, calf, ankle). About 1,900 triangles, 2 bones per vertex.
	// Bones are the same joints as Body (root, spine, head, shoulders, elbows, hips, knees), so every pose still works.
	// Sub-meshes: 0 skin, 1 top, 2 bottom, 3 shoes.
	struct St { public float y, rx, rz, cx, cz; public int mat; public St(float y, float rx, float rz, int mat, float cx = 0, float cz = 0) { this.y = y; this.rx = rx; this.rz = rz; this.mat = mat; this.cx = cx; this.cz = cz; } }
	class Skin
	{
		public List<Vector3> v = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>(); public List<BoneWeight> w = new List<BoneWeight>();
		public List<int>[] t = { new List<int>(), new List<int>(), new List<int>(), new List<int>() };
		// a lofted part: stations from top to bottom or bottom to top; weight(y) gives the bone weights for a height
		public void Loft(St[] st, float x0, System.Func<float, BoneWeight> weight, bool capTop, bool capBottom, int seg = 12)
		{
			int s0 = v.Count;
			for (int j = 0; j < st.Length; j++)
				for (int i = 0; i <= seg; i++)
				{
					float a = i * Mathf.PI * 2f / seg;
					v.Add(new Vector3(x0 + st[j].cx + Mathf.Cos(a) * st[j].rx, st[j].y, st[j].cz + Mathf.Sin(a) * st[j].rz));
					uv.Add(new Vector2(i / (float)seg, st[j].y * 2f)); w.Add(weight(st[j].y));
				}
			bool up = st[st.Length - 1].y > st[0].y;
			for (int j = 0; j < st.Length - 1; j++)
				for (int i = 0; i < seg; i++)
				{
					int a = s0 + j * (seg + 1) + i, c = a + seg + 1; var tl = t[st[up ? j : j + 1].mat];
					if (up) tl.AddRange(new[] { a, c, a + 1, a + 1, c, c + 1 }); else tl.AddRange(new[] { a, a + 1, c, a + 1, c + 1, c });
				}
			if (capTop) Cap(st, up ? st.Length - 1 : 0, s0, seg, x0, weight, true);
			if (capBottom) Cap(st, up ? 0 : st.Length - 1, s0, seg, x0, weight, false);
		}
		void Cap(St[] st, int j, int s0, int seg, float x0, System.Func<float, BoneWeight> weight, bool top)
		{
			int c = v.Count; v.Add(new Vector3(x0 + st[j].cx, st[j].y, st[j].cz)); uv.Add(new Vector2(0.5f, st[j].y * 2f)); w.Add(weight(st[j].y));
			for (int i = 0; i < seg; i++) { int a = s0 + j * (seg + 1) + i; if (top) t[st[j].mat].AddRange(new[] { c, a + 1, a }); else t[st[j].mat].AddRange(new[] { c, a, a + 1 }); }
		}
	}
	static BoneWeight W(int a, int b, float t) { t = Mathf.Clamp01(t); var bw = new BoneWeight { boneIndex0 = a, boneIndex1 = b, weight0 = 1f - t, weight1 = t }; if (t > 0.5f) { bw.boneIndex0 = b; bw.boneIndex1 = a; bw.weight0 = t; bw.weight1 = 1f - t; } return bw; }
	static float Ramp(float y, float lo, float hi) { return Mathf.Clamp01((y - lo) / (hi - lo)); }

	// bones: 0 root, 1 spine, 2 head, 3 L shoulder, 4 L elbow, 5 R shoulder, 6 R elbow, 7 L hip, 8 L knee, 9 R hip, 10 R knee
	static Mesh BodyMesh(bool woman, Clothes c, bool skirt)
	{
		var k = new Skin(); int top = 1, bot = 2, shoe = 3, skin = 0;
		int legTop = skirt ? skin : bot, legLow = skirt ? skin : bot;
		float bust = woman ? 0.02f : 0f, hipW = woman ? 0.185f : 0.17f, waist = woman ? 0.135f : 0.145f, sh = woman ? 0.19f : 0.215f;
		// torso, from the crotch up to the neck (root below the waist, spine above, head at the top of the neck)
		k.Loft(new[] {
			new St(0.86f, 0.12f, 0.10f, bot), new St(0.92f, hipW, 0.125f, bot), new St(1.00f, hipW - 0.005f, 0.12f, bot),
			new St(1.08f, waist, 0.11f, c.kind == Outfit.PagneDress ? top : top), new St(1.20f, waist + 0.015f, 0.115f + bust * 0.3f, top, 0, bust * 0.3f),
			new St(1.30f, sh - 0.03f, 0.12f + bust, top, 0, bust), new St(1.40f, sh, 0.11f, top), new St(1.46f, sh - 0.03f, 0.095f, top, 0, -0.01f),
			new St(1.51f, 0.09f, 0.07f, top, 0, -0.01f), new St(1.53f, 0.055f, 0.055f, skin, 0, 0.0f), new St(1.62f, 0.05f, 0.05f, skin, 0, 0.005f) },
			0f, y => y < 1.5f ? W(0, 1, Ramp(y, 0.96f, 1.1f)) : W(1, 2, Ramp(y, 1.55f, 1.62f)), false, true, 14);
		// the head: skull, cheeks, jaw and chin (weight: head)
		k.Loft(new[] {
			new St(1.60f, 0.05f, 0.05f, skin, 0, 0.005f), new St(1.63f, 0.06f, 0.07f, skin, 0, 0.025f), new St(1.665f, 0.075f, 0.09f, skin, 0, 0.03f),
			new St(1.70f, 0.088f, 0.103f, skin, 0, 0.018f), new St(1.75f, 0.095f, 0.11f, skin, 0, 0.008f), new St(1.80f, 0.097f, 0.112f, skin, 0, 0.0f),
			new St(1.85f, 0.088f, 0.103f, skin, 0, -0.005f), new St(1.89f, 0.065f, 0.08f, skin, 0, -0.01f), new St(1.915f, 0.03f, 0.04f, skin, 0, -0.01f) },
			0f, y => W(2, 2, 0), true, false, 14);
		// arms (shoulder joint at y 1.44, elbow at 1.14, wrist at 0.88)
		foreach (int sd in new[] { -1, 1 })
		{
			int shB = sd < 0 ? 3 : 5, elB = sd < 0 ? 4 : 6; float x = sd * (sh + 0.03f);
			int fore = c.longSleeves ? top : skin;
			k.Loft(new[] {
				new St(1.47f, 0.045f, 0.05f, top, -sd * 0.02f), new St(1.42f, 0.062f, 0.062f, top), new St(1.32f, 0.052f, 0.055f, top), new St(1.22f, 0.047f, 0.05f, top),
				new St(1.15f, 0.04f, 0.043f, fore), new St(1.05f, 0.042f, 0.044f, fore), new St(0.94f, 0.031f, 0.034f, fore), new St(0.90f, 0.028f, 0.03f, skin),
				new St(0.86f, 0.022f, 0.045f, skin, 0, 0.005f), new St(0.80f, 0.02f, 0.04f, skin, 0, 0.01f), new St(0.77f, 0.012f, 0.022f, skin, 0, 0.01f) },
				x, y => y > 1.36f ? W(shB, 1, Ramp(y, 1.38f, 1.48f) * 0.6f) : W(elB, shB, Ramp(y, 1.1f, 1.2f)), false, true, 10);
		}
		// legs (hip joint 0.95, knee 0.49, ankle 0.07) and shoes
		foreach (int sd in new[] { -1, 1 })
		{
			int hipB = sd < 0 ? 7 : 9, kneeB = sd < 0 ? 8 : 10; float x = sd * 0.095f;
			k.Loft(new[] {
				new St(0.98f, 0.085f, 0.09f, legTop), new St(0.85f, 0.08f, 0.085f, legTop), new St(0.70f, 0.065f, 0.07f, legTop), new St(0.55f, 0.052f, 0.056f, legTop),
				new St(0.48f, 0.05f, 0.052f, legLow), new St(0.38f, 0.056f, 0.06f, legLow, 0, -0.01f), new St(0.24f, 0.042f, 0.045f, legLow), new St(0.12f, 0.032f, 0.034f, legLow),
				new St(0.09f, 0.04f, 0.045f, shoe), new St(0.0f, 0.048f, 0.05f, shoe) },
				x, y => y > 0.88f ? W(hipB, 0, Ramp(y, 0.9f, 1.0f) * 0.5f) : W(kneeB, hipB, Ramp(y, 0.44f, 0.54f)), false, false, 10);
			// the shoe: a foot pointing forward
			k.Loft(new[] { new St(-0.04f, 0.045f, 0.05f, shoe, 0, 0.0f), new St(0.0f, 0.046f, 0.12f, shoe, 0, 0.05f), new St(0.06f, 0.044f, 0.1f, shoe, 0, 0.035f), new St(0.11f, 0.035f, 0.05f, shoe, 0, 0.0f) },
				x, y => W(kneeB, kneeB, 0), true, true, 10);
		}
		var m = new Mesh { name = woman ? "woman body" : "man body", subMeshCount = 4 };
		for (int i = 0; i < k.v.Count; i++) { var p = k.v[i]; if (p.y < 0f) k.v[i] = new Vector3(p.x, 0.005f, p.z); }   // sole flat on the ground
		m.SetVertices(k.v); m.SetUVs(0, k.uv); m.boneWeights = k.w.ToArray();
		for (int i = 0; i < 4; i++) m.SetTriangles(k.t[i], i);
		m.RecalculateNormals(); m.RecalculateBounds(); return m;
	}

	static Transform Bone(Transform parent, string name, Vector3 at) { var t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = at; return t; }

	// seated: legs forward and bent (passengers); stride 0..1: a walking pose
	public static Transform Person(Transform parent, bool woman, int seed, bool seated = false, float stride = 0f)
	{
		var r = new System.Random(seed); Clothes c = Pick(woman, r);
		Material skin = Plain(Skins[r.Next(Skins.Length)], 0.35f), hair = Plain(new Color(0.04f, 0.03f, 0.03f), 0.1f);
		var root = new GameObject(woman ? "Woman" : "Man").transform; root.SetParent(parent, false);
		float sc = (woman ? 0.86f : 0.9f) * (0.95f + (float)r.NextDouble() * 0.1f); root.localScale = Vector3.one * sc;   // about 1.63 m women, 1.72 m men
		Transform holder = null;   // seated: the returned transform is the hip point, so callers place it on the seat
		if (seated) { holder = new GameObject("Passenger").transform; holder.SetParent(parent, false); root.SetParent(holder, false); }
		bool skirt = woman && (c.kind == Outfit.PagneDress || c.kind == Outfit.PagneWrapAndTop || c.kind == Outfit.Vendor);
		// bones at rest (standing), the same joints as Body
		Transform spine = Bone(root, "Spine", new Vector3(0, 1.0f, 0)), head = Bone(spine, "Head", new Vector3(0, 0.58f, 0));
		float shx = woman ? 0.22f : 0.245f;
		Transform shL = Bone(spine, "Left Arm", new Vector3(-shx, 0.44f, 0)), elL = Bone(shL, "Elbow", new Vector3(0, -0.3f, 0));
		Transform shR = Bone(spine, "Right Arm", new Vector3(shx, 0.44f, 0)), elR = Bone(shR, "Elbow", new Vector3(0, -0.3f, 0));
		Transform hipL = Bone(root, "Left Leg", new Vector3(-0.095f, 0.95f, 0)), knL = Bone(hipL, "Knee", new Vector3(0, -0.46f, 0));
		Transform hipR = Bone(root, "Right Leg", new Vector3(0.095f, 0.95f, 0)), knR = Bone(hipR, "Knee", new Vector3(0, -0.46f, 0));
		var bones = new[] { root, spine, head, shL, elL, shR, elR, hipL, knL, hipR, knR };
		var mesh = BodyMesh(woman, c, skirt);
		var bind = new Matrix4x4[bones.Length]; for (int i = 0; i < bones.Length; i++) bind[i] = bones[i].worldToLocalMatrix * root.localToWorldMatrix;
		mesh.bindposes = bind;
		var smr = new GameObject("Body").AddComponent<SkinnedMeshRenderer>(); smr.transform.SetParent(root, false);
		smr.sharedMesh = mesh; smr.bones = bones; smr.rootBone = root; smr.quality = SkinQuality.Bone2;
		smr.sharedMaterials = new[] { skin, c.top, c.bottom, c.shoes }; smr.localBounds = new Bounds(new Vector3(0, 1, 0), new Vector3(1.2f, 2.2f, 1.2f));
		// face details on the head bone: eyes, brows, nose, lips, ears; then hair or a wrap, hat, load
		Material dark = Plain(new Color(0.03f, 0.03f, 0.03f));
		foreach (float sd in new[] { -1f, 1f })
		{
			Prim(head, PrimitiveType.Sphere, Plain(new Color(0.92f, 0.9f, 0.86f), 0.6f), new Vector3(sd * 0.04f, 0.185f, 0.088f), new Vector3(0.032f, 0.018f, 0.012f));
			Prim(head, PrimitiveType.Sphere, dark, new Vector3(sd * 0.04f, 0.185f, 0.094f), new Vector3(0.016f, 0.016f, 0.006f));
			Prim(head, PrimitiveType.Cube, hair, new Vector3(sd * 0.042f, 0.207f, 0.093f), new Vector3(0.046f, 0.008f, 0.012f), new Vector3(0, 0, -sd * 8f));
			Prim(head, PrimitiveType.Sphere, skin, new Vector3(sd * 0.094f, 0.165f, -0.005f), new Vector3(0.022f, 0.05f, 0.035f));
		}
		Prim(head, PrimitiveType.Sphere, skin, new Vector3(0, 0.15f, 0.1f), new Vector3(0.045f, 0.045f, 0.045f));
		Prim(head, PrimitiveType.Sphere, Plain(new Color(0.22f, 0.11f, 0.09f), 0.45f), new Vector3(0, 0.103f, 0.098f), new Vector3(0.055f, 0.017f, 0.02f));
		if (c.headWrap) MeshAt(head, HeadWrap(seed), new Vector3(0, 0.03f, 0), c.extra ?? c.top);
		else if (woman) Prim(head, PrimitiveType.Sphere, hair, new Vector3(0, 0.235f, -0.02f), new Vector3(0.205f, 0.17f, 0.235f));
		else Prim(head, PrimitiveType.Sphere, hair, new Vector3(0, 0.225f, -0.012f), new Vector3(0.198f, 0.13f, 0.226f));
		if (c.hat) MeshAt(head, Fedora(), new Vector3(0, 0.02f, 0), Plain(Color.Lerp(c.top.GetColor("_BaseColor"), Color.black, 0.15f), 0.3f), Plain(new Color(0.05f, 0.05f, 0.05f)));
		if (c.kind == Outfit.Sapeur) Prim(spine, PrimitiveType.Cube, c.extra, new Vector3(0, 0.33f, 0.12f), new Vector3(0.04f, 0.28f, 0.015f));   // tie
		if (skirt && !seated) MeshAt(root, WrapSkirt(1.06f, 0.1f, 0.17f, 0.24f), Vector3.zero, c.bottom);
		bool load = c.load > 0 && !seated;
		if (load) MeshAt(head, HeadLoad(c.load - 1), new Vector3(0, 0.04f, 0), Plain(new Color(0.75f, 0.75f, 0.78f), 0.6f), Plain(new Color(0.92f, 0.85f, 0.55f), 0.3f), c.extra ?? c.top);
		if (c.cane && !seated) MeshAt(elR, Cane(), new Vector3(0, -1.2f, 0.06f), Plain(new Color(0.12f, 0.08f, 0.05f), 0.6f));
		// the pose
		if (seated)
		{
			root.localPosition = new Vector3(0, -0.95f * sc, 0.08f * sc);   // hips at the seat point
			hipL.localRotation = hipR.localRotation = Quaternion.Euler(-85f, 0, 0); knL.localRotation = knR.localRotation = Quaternion.Euler(85f, 0, 0);
			shL.localRotation = Quaternion.Euler(-35f, 0, -6f); shR.localRotation = Quaternion.Euler(-35f, 0, 6f);
			elL.localRotation = elR.localRotation = Quaternion.Euler(-55f, 0, 0);
			if (skirt) Prim(root, PrimitiveType.Cube, c.bottom, new Vector3(0, 0.98f, 0.2f), new Vector3(0.36f, 0.1f, 0.46f));
		}
		else
		{
			float sw = stride * 22f;
			hipL.localRotation = Quaternion.Euler(sw, 0, 0); hipR.localRotation = Quaternion.Euler(-sw, 0, 0);
			knL.localRotation = Quaternion.Euler(Mathf.Max(0, -sw) * 0.9f + 4f, 0, 0); knR.localRotation = Quaternion.Euler(Mathf.Max(0, sw) * 0.9f + 4f, 0, 0);
			shL.localRotation = Quaternion.Euler(-sw * 0.8f, 0, -5f); elL.localRotation = Quaternion.Euler(-12f, 0, 0);
			if (load) { shR.localRotation = Quaternion.Euler(0, 0, 165f); elR.localRotation = Quaternion.Euler(0, 0, 10f); }   // one hand steadies the load
			else { shR.localRotation = Quaternion.Euler(sw * 0.8f, 0, 5f); elR.localRotation = Quaternion.Euler(-12f, 0, 0); }
			if (stride == 0f) { spine.localRotation = Quaternion.Euler(0, (float)r.NextDouble() * 20f - 10f, 0); head.localRotation = Quaternion.Euler((float)r.NextDouble() * 10f - 3f, (float)r.NextDouble() * 40f - 20f, 0); }   // talking: turned a little
		}
		return seated ? holder : root;
	}

	// ---------- outfits ----------
	public enum Outfit { PagneDress, PagneWrapAndTop, FootballShirt, WhiteShirt, Sapeur, Vendor, Uniform }
	public struct Clothes { public Outfit kind; public Material top, bottom, extra, shoes; public bool headWrap, hat, cane, longSleeves; public int load; }

	static readonly Color[] JerseyA = { new Color(0.95f, 0.8f, 0.1f), new Color(0.1f, 0.35f, 0.8f), new Color(0.8f, 0.1f, 0.1f), new Color(0.1f, 0.5f, 0.25f), new Color(0.95f, 0.95f, 0.95f), new Color(0.05f, 0.05f, 0.05f) };
	static readonly Color[] SuitColors = { new Color(0.95f, 0.45f, 0.65f), new Color(0.2f, 0.7f, 0.3f), new Color(0.85f, 0.1f, 0.1f), new Color(0.92f, 0.85f, 0.7f), new Color(0.4f, 0.6f, 0.95f), new Color(0.95f, 0.55f, 0.1f) };

	// A random but believable outfit for a person in the street (women mostly pagne, men mostly shirts / jerseys, a few sapeurs)
	public static Clothes Pick(bool woman, System.Random r)
	{
		var c = new Clothes(); double q = r.NextDouble();
		Material wax = Cloth(Wax(r.Next(6), r.Next(6)), 3f, Color.white);
		Material denim = Plain(new Color(0.2f, 0.27f, 0.42f));   // (tiny tiling = flat denim)
		c.shoes = Plain(new Color(0.1f, 0.08f, 0.07f), 0.4f);
		if (woman)
		{
			if (q < 0.45) { c.kind = Outfit.PagneDress; c.top = wax; c.bottom = wax; c.headWrap = r.NextDouble() < 0.6; c.extra = wax; }
			else if (q < 0.75) { c.kind = Outfit.PagneWrapAndTop; c.bottom = wax; c.top = Cloth(Wax(r.Next(6), r.Next(6)), 0.01f, JerseyA[r.Next(JerseyA.Length)]); c.headWrap = r.NextDouble() < 0.4; c.extra = Cloth(Wax(r.Next(6), r.Next(6)), 3f, Color.white); }
			else if (q < 0.9) { c.kind = Outfit.Vendor; c.bottom = wax; c.top = Cloth(Wax(0, r.Next(6)), 0.01f, new Color(0.9f, 0.9f, 0.88f)); c.headWrap = true; c.extra = wax; c.load = 1 + r.Next(4); }
			else { c.kind = Outfit.WhiteShirt; c.top = Plain(new Color(0.95f, 0.95f, 0.93f)); c.bottom = denim; }
		}
		else
		{
			if (q < 0.35) { c.kind = Outfit.FootballShirt; int a = r.Next(JerseyA.Length), b = (a + 1 + r.Next(JerseyA.Length - 1)) % JerseyA.Length;
				c.top = Cloth(Jersey(JerseyA[a], JerseyA[b], r.Next(4)), 2f, Color.white, 0.35f); c.bottom = r.NextDouble() < 0.5 ? denim : Plain(new Color(0.15f, 0.15f, 0.17f)); }
			else if (q < 0.65) { c.kind = Outfit.WhiteShirt; c.top = Plain(r.NextDouble() < 0.6 ? new Color(0.95f, 0.95f, 0.93f) : new Color(0.6f, 0.75f, 0.9f)); c.bottom = r.NextDouble() < 0.5 ? denim : Plain(new Color(0.2f, 0.2f, 0.22f)); c.longSleeves = r.NextDouble() < 0.5; }
			else if (q < 0.88) { c.kind = Outfit.PagneWrapAndTop; c.top = Cloth(Wax(r.Next(6), r.Next(6)), 2.5f, Color.white); c.bottom = denim; }   // a wax shirt
			else if (q < 0.95) { c.kind = Outfit.Sapeur; Color s = SuitColors[r.Next(SuitColors.Length)]; c.top = c.bottom = Plain(s, 0.35f); c.longSleeves = true; c.hat = true; c.cane = r.NextDouble() < 0.6;
				c.extra = Plain(Color.Lerp(s, Color.black, 0.6f)); c.shoes = Plain(r.NextDouble() < 0.5 ? new Color(0.5f, 0.1f, 0.1f) : new Color(0.95f, 0.95f, 0.92f), 0.7f); }
			else { c.kind = Outfit.Vendor; c.top = Plain(JerseyA[r.Next(JerseyA.Length)]); c.bottom = denim; c.load = r.Next(4); }
		}
		return c;
	}
}
