using System.Collections.Generic;
using UnityEngine;

// Version 20 (staging): street furniture, market stalls and trees for Boulevard du 30 Juin and Gombe, made in code.
// Original designs from the reference study (Docs/V20_VISUAL_RESEARCH.md): the median guard rail, red-and-white kerbs,
// double-arm lamps, billboards on steel poles, banners across the street, kiosk parasols, market tables, plastic chairs,
// basins, banana piles, wax-fabric stalls, royal palms, coconut palms and mango trees. Each piece is one small mesh with
// a few materials; the game instances them, so a whole boulevard costs almost nothing on disk.
public static class StreetKit
{
	// ---------- a tiny mesh builder with sub-meshes ----------
	public class B
	{
		public readonly List<Vector3> v = new List<Vector3>();
		public readonly List<int>[] t;
		public B(int subs) { t = new List<int>[subs]; for (int i = 0; i < subs; i++) t[i] = new List<int>(); }
		public void Quad(int s, Vector3 a, Vector3 b, Vector3 c, Vector3 d) { int k = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d); t[s].AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 }); }
		public void Box(int s, Vector3 c, Vector3 size, Quaternion? rot = null)
		{
			Quaternion q = rot ?? Quaternion.identity; Vector3 h = size * 0.5f;
			Vector3 P(float x, float y, float z) => c + q * new Vector3(x * h.x, y * h.y, z * h.z);
			Quad(s, P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1)); Quad(s, P(1, -1, -1), P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1));
			Quad(s, P(1, -1, 1), P(1, -1, -1), P(1, 1, -1), P(1, 1, 1)); Quad(s, P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1));
			Quad(s, P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), P(-1, 1, -1)); Quad(s, P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1));
		}
		public void Tube(int s, Vector3 a, Vector3 b, float r, int sides = 8) { var tt = new List<int>(); VehicleMeshes.Tube(v, tt, a, b, r, sides); t[s].AddRange(tt); }
		public Mesh Mesh(string name)
		{
			var m = new Mesh { name = name }; m.indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
			m.SetVertices(v); m.subMeshCount = t.Length; for (int i = 0; i < t.Length; i++) m.SetTriangles(t[i], i);
			m.RecalculateNormals(); m.RecalculateBounds(); return m;
		}
	}

	public static GameObject Place(Transform parent, string name, Mesh mesh, Vector3 at, float yaw, params Material[] mats)
	{
		var g = new GameObject(name); g.transform.SetParent(parent, false);
		g.transform.localPosition = at; g.transform.localRotation = Quaternion.Euler(0, yaw, 0);
		g.AddComponent<MeshFilter>().sharedMesh = mesh; g.AddComponent<MeshRenderer>().sharedMaterials = mats;
		return g;
	}
	public static Material M(Color c, float smooth = 0.3f, float metal = 0f, bool emissive = false) { return VehicleLooks.Mat(c, smooth, metal, emissive); }

	// ---------- boulevard ----------
	// Kerb blocks painted red and white, 1 m each, along a straight line from a to b (sub-mesh 0 red, 1 white)
	public static Mesh Kerb(float length, float h = 0.18f, float w = 0.25f)
	{
		var b = new B(2); int n = Mathf.Max(1, Mathf.RoundToInt(length));
		for (int i = 0; i < n; i++) b.Box(i & 1, new Vector3(0, h * 0.5f, -length * 0.5f + (i + 0.5f) * length / n), new Vector3(w, h, length / n - 0.01f));
		return b.Mesh("kerb red white");
	}
	// The low median guard rail: round posts every 2 m and two horizontal tubes (sub-mesh 0 steel), as seen on the boulevard
	public static Mesh GuardRail(float length)
	{
		var b = new B(1); int n = Mathf.Max(1, Mathf.RoundToInt(length / 2f));
		for (int i = 0; i <= n; i++) { float z = -length * 0.5f + i * length / n; b.Tube(0, new Vector3(0, 0, z), new Vector3(0, 0.95f, z), 0.035f); }
		b.Tube(0, new Vector3(0, 0.9f, -length * 0.5f), new Vector3(0, 0.9f, length * 0.5f), 0.03f);
		b.Tube(0, new Vector3(0, 0.5f, -length * 0.5f), new Vector3(0, 0.5f, length * 0.5f), 0.025f);
		return b.Mesh("guard rail");
	}
	// The tall double-arm street lamp of the median: a tapered pole, two curved arms, two lamp heads (0 pole, 1 lamp glass)
	public static Mesh DoubleLamp(float height = 11f)
	{
		var b = new B(2);
		b.Tube(0, new Vector3(0, 0, 0), new Vector3(0, height * 0.5f, 0), 0.11f, 10);
		b.Tube(0, new Vector3(0, height * 0.5f, 0), new Vector3(0, height, 0), 0.075f, 10);
		foreach (float s in new[] { -1f, 1f })
		{
			Vector3 p = new Vector3(0, height - 0.3f, 0);
			for (int k = 0; k < 5; k++)   // the arm curves out and down
			{
				float a = (k + 1) / 5f; Vector3 q = new Vector3(s * 2.2f * a, height - 0.3f + Mathf.Sin(a * Mathf.PI) * 0.5f - a * 0.2f, 0);
				b.Tube(0, p, q, 0.05f, 6); p = q;
			}
			b.Box(0, p + new Vector3(s * 0.3f, -0.05f, 0), new Vector3(0.75f, 0.14f, 0.32f));
			b.Box(1, p + new Vector3(s * 0.3f, -0.13f, 0), new Vector3(0.6f, 0.03f, 0.24f));
		}
		return b.Mesh("double lamp");
	}
	// A billboard on one or two steel poles with a walkway; the poster face is sub-mesh 1 (the ad system dresses it)
	public static Mesh Billboard(float w = 8f, float h = 4f, float poleH = 7f, bool twoPoles = true)
	{
		var b = new B(2);
		foreach (float x in twoPoles ? new[] { -w * 0.3f, w * 0.3f } : new[] { 0f }) b.Tube(0, new Vector3(x, 0, 0), new Vector3(x, poleH, 0), twoPoles ? 0.18f : 0.32f, 10);
		b.Box(0, new Vector3(0, poleH + h * 0.5f, -0.12f), new Vector3(w + 0.3f, h + 0.3f, 0.2f));       // frame
		b.Quad(1, new Vector3(-w * 0.5f, poleH + 0.15f, 0.0f), new Vector3(w * 0.5f, poleH + 0.15f, 0.0f), new Vector3(w * 0.5f, poleH + h + 0.15f - 0.3f, 0.0f), new Vector3(-w * 0.5f, poleH + h + 0.15f - 0.3f, 0.0f));
		b.Box(0, new Vector3(0, poleH - 0.05f, 0.45f), new Vector3(w, 0.06f, 0.8f));                     // walkway
		for (int i = 0; i < 4; i++) b.Box(0, new Vector3(-w * 0.375f + i * w * 0.25f, poleH + h + 0.25f, 0.55f), new Vector3(0.08f, 0.08f, 1.0f), Quaternion.Euler(-35, 0, 0));   // lamp arms
		return b.Mesh("billboard");
	}
	// A cloth banner strung across the street between two poles (0 poles and rope, 1 cloth: dressed by the ad system)
	public static Mesh StreetBanner(float span, float h = 1.2f, float height = 5.5f)
	{
		var b = new B(2);
		foreach (float x in new[] { -span * 0.5f, span * 0.5f }) b.Tube(0, new Vector3(x, 0, 0), new Vector3(x, height + 1.2f, 0), 0.08f);
		b.Tube(0, new Vector3(-span * 0.5f, height + h + 0.1f, 0), new Vector3(span * 0.5f, height + h + 0.1f, 0), 0.012f, 4);
		float cw = span * 0.55f; int seg = 12;
		for (int i = 0; i < seg; i++)   // the cloth sags a little and ripples
		{
			float x0 = -cw * 0.5f + i * cw / seg, x1 = x0 + cw / seg;
			float z0 = Mathf.Sin(i * 1.3f) * 0.05f, z1 = Mathf.Sin((i + 1) * 1.3f) * 0.05f;
			float s0 = -0.15f * (1 - Mathf.Pow(2f * i / seg - 1, 2)), s1 = -0.15f * (1 - Mathf.Pow(2f * (i + 1) / seg - 1, 2));
			b.Quad(1, new Vector3(x0, height + s0, z0), new Vector3(x1, height + s1, z1), new Vector3(x1, height + h + s1, z1), new Vector3(x0, height + h + s0, z0));
			b.Quad(1, new Vector3(x1, height + s1, z1 + 0.01f), new Vector3(x0, height + s0, z0 + 0.01f), new Vector3(x0, height + h + s0, z0 + 0.01f), new Vector3(x1, height + h + s1, z1 + 0.01f));
		}
		return b.Mesh("street banner");
	}
	// A phone-credit / money-transfer kiosk: a small booth with a parasol (0 booth paint, 1 parasol A, 2 parasol B, 3 steel)
	public static Mesh Kiosk()
	{
		var b = new B(4);
		b.Box(0, new Vector3(0, 0.55f, 0), new Vector3(1.2f, 1.1f, 0.7f));
		b.Box(3, new Vector3(0, 1.12f, 0), new Vector3(1.3f, 0.04f, 0.8f));
		Parasol(b, new Vector3(0.2f, 0, 0.5f), 1.3f, 2.4f, 1, 2);
		return b.Mesh("kiosk");
	}

	// ---------- landmarks ----------
	// Gare Centrale (Kinshasa-Est), the front block: white side wings, a tall central hall with an orange-red frame around a
	// big glass front, a square clock tower at the left end, a sign band on the roof. Built from the reference photos; the
	// footprint comes from OSM ("Gare de l'Est", way with wikidata Q3098110, about 113 x 90 m). Our own simplified geometry,
	// no emblem. Facing +z (the square, Place de la Gare). Sub-meshes: 0 white wall, 1 orange-red frame, 2 glass, 3 tower, 4 sign frame.
	public static Mesh StationFront(float width = 60f)
	{
		var b = new B(5);
		float hallW = width * 0.42f, hallH = 12f, wingH = 7f, depth = 14f;
		// the wings, either side of the hall
		foreach (float sd in new[] { -1f, 1f })
		{
			float wx = sd * (hallW * 0.5f + (width - hallW) * 0.25f);
			b.Box(0, new Vector3(wx, wingH * 0.5f, -depth * 0.5f), new Vector3((width - hallW) * 0.5f, wingH, depth));
			b.Box(2, new Vector3(wx, 3.6f, 0.02f), new Vector3((width - hallW) * 0.5f - 2f, 2.2f, 0.05f));          // the window band
			b.Box(1, new Vector3(wx, wingH + 0.25f, 0.1f), new Vector3((width - hallW) * 0.5f, 0.5f, 0.4f));       // orange cornice
		}
		// the hall: the frame (top, sides, a deep sill) and the glass wall set back inside it
		b.Box(0, new Vector3(0, hallH * 0.5f, -depth * 0.5f - 1f), new Vector3(hallW, hallH, depth));
		b.Box(1, new Vector3(0, hallH - 1.0f, 0.6f), new Vector3(hallW + 1.2f, 2.0f, 1.4f));
		foreach (float sd in new[] { -1f, 1f }) b.Box(1, new Vector3(sd * (hallW * 0.5f + 0.3f), hallH * 0.5f, 0.6f), new Vector3(1.2f, hallH, 1.4f));
		b.Box(1, new Vector3(0, 0.6f, 0.6f), new Vector3(hallW + 1.2f, 1.2f, 1.4f));
		b.Box(2, new Vector3(0, hallH * 0.5f - 0.4f, -0.2f), new Vector3(hallW - 0.2f, hallH - 3.2f, 0.08f));
		for (int i = 1; i < 8; i++) b.Box(4, new Vector3(-hallW * 0.5f + i * hallW / 8f, hallH * 0.5f - 0.4f, -0.12f), new Vector3(0.12f, hallH - 3.2f, 0.1f));   // mullions
		for (int j = 1; j < 3; j++) b.Box(4, new Vector3(0, 1.2f + j * (hallH - 3.2f) / 3f, -0.12f), new Vector3(hallW - 0.2f, 0.1f, 0.1f));
		// the canopy over the doors
		b.Box(4, new Vector3(0, 3.4f, 2.2f), new Vector3(hallW * 0.8f, 0.2f, 3.0f));
		// the clock tower at the left end, a little forward
		float tx = -(width * 0.5f - 3f);
		b.Box(3, new Vector3(tx, 11f, -2f), new Vector3(5f, 22f, 5f));
		b.Box(4, new Vector3(tx, 22.4f, -2f), new Vector3(5.8f, 0.8f, 5.8f));
		for (int k = 0; k < 4; k++) b.Box(2, new Vector3(tx, 4f + k * 4.5f, 0.52f), new Vector3(1.0f, 2.8f, 0.05f));   // slit windows
		b.Box(0, new Vector3(tx, 19.5f, 0.55f), new Vector3(2.4f, 2.4f, 0.1f));                                         // clock face
		// the sign frame on the roof (the game writes the station name on it)
		b.Box(4, new Vector3(0, hallH + 1.3f, 0.6f), new Vector3(hallW * 0.6f, 1.6f, 0.15f));
		foreach (float sd in new[] { -1f, 1f }) b.Tube(4, new Vector3(sd * hallW * 0.25f, hallH, 0.6f), new Vector3(sd * hallW * 0.25f, hallH + 0.5f, 0.6f), 0.06f);
		return b.Mesh("gare centrale front");
	}

	// ---------- market ----------
	// A big round parasol with alternating panels (sub-meshes a and b), pole sub-mesh 3 (if present) else a
	public static void Parasol(B b, Vector3 at, float r, float h, int a, int c, int panels = 8)
	{
		int pole = b.t.Length > 3 ? 3 : a;
		b.Tube(pole, at, at + Vector3.up * (h + 0.25f), 0.025f, 6);
		Vector3 top = at + Vector3.up * (h + 0.25f);
		for (int i = 0; i < panels; i++)
		{
			float a0 = i * Mathf.PI * 2f / panels, a1 = (i + 1) * Mathf.PI * 2f / panels;
			Vector3 p0 = at + new Vector3(Mathf.Cos(a0) * r, h - 0.25f, Mathf.Sin(a0) * r), p1 = at + new Vector3(Mathf.Cos(a1) * r, h - 0.25f, Mathf.Sin(a1) * r);
			int s = (i & 1) == 0 ? a : c, k = b.v.Count;
			b.v.Add(top); b.v.Add(p1); b.v.Add(p0); b.t[s].AddRange(new[] { k, k + 1, k + 2 });
			k = b.v.Count; b.v.Add(top); b.v.Add(p0); b.v.Add(p1); b.t[s].AddRange(new[] { k, k + 1, k + 2 });   // underside
			b.Quad(s, p0, p1, p1 + Vector3.down * 0.12f, p0 + Vector3.down * 0.12f);                              // the hanging edge
		}
	}
	// A market stall: wooden table with a checked cloth, a parasol, goods (0 wood, 1 cloth, 2 parasol A, 3 parasol B, 4 goods, 5 basins)
	public static Mesh Stall(int seed)
	{
		var r = new System.Random(seed); var b = new B(6);
		b.Box(0, new Vector3(0, 0.8f, 0), new Vector3(1.6f, 0.05f, 0.9f));
		foreach (float x in new[] { -0.72f, 0.72f }) foreach (float z in new[] { -0.38f, 0.38f }) b.Box(0, new Vector3(x, 0.4f, z), new Vector3(0.06f, 0.8f, 0.06f));
		b.Box(1, new Vector3(0, 0.83f, 0), new Vector3(1.66f, 0.01f, 0.96f));
		b.Box(1, new Vector3(0, 0.7f, 0.48f), new Vector3(1.66f, 0.26f, 0.01f));
		Parasol(b, new Vector3(0.9f, 0, -0.5f), 1.5f, 2.3f, 2, 3, 10);
		// goods: piles of round things (tomatoes, oranges, onions) or stacked bundles (chikwangue), and basins
		int kind = r.Next(3);
		for (int i = 0; i < 9; i++)
		{
			float x = -0.6f + (i % 3) * 0.6f, z = -0.25f + (i / 3) * 0.25f;
			if (kind == 0) b.Box(4, new Vector3(x, 0.9f, z), new Vector3(0.22f, 0.12f, 0.2f), Quaternion.Euler(0, r.Next(90), 0));
			else if (kind == 1) b.Tube(4, new Vector3(x - 0.12f, 0.88f, z), new Vector3(x + 0.12f, 0.88f, z), 0.05f, 6);   // chikwangue bundles
			else b.Box(4, new Vector3(x, 0.88f, z), new Vector3(0.18f, 0.08f, 0.18f));
		}
		for (int i = 0; i < 2; i++) Basin(b, 5, new Vector3(-0.9f + i * 0.55f, 0, 0.75f), 0.28f, 0.16f);
		return b.Mesh("stall");
	}
	static void Basin(B b, int s, Vector3 at, float r, float h)
	{
		int seg = 10;
		for (int i = 0; i < seg; i++)
		{
			float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
			Vector3 t0 = at + new Vector3(Mathf.Cos(a0) * r, h, Mathf.Sin(a0) * r), t1 = at + new Vector3(Mathf.Cos(a1) * r, h, Mathf.Sin(a1) * r);
			Vector3 b0 = at + new Vector3(Mathf.Cos(a0) * r * 0.7f, 0, Mathf.Sin(a0) * r * 0.7f), b1 = at + new Vector3(Mathf.Cos(a1) * r * 0.7f, 0, Mathf.Sin(a1) * r * 0.7f);
			b.Quad(s, b0, b1, t1, t0); b.Quad(s, t0, t1, b1, b0);
		}
	}
	// A plastic garden chair (white, blue or red: the choice is the material)
	public static Mesh PlasticChair()
	{
		var b = new B(1);
		b.Box(0, new Vector3(0, 0.44f, 0), new Vector3(0.46f, 0.04f, 0.44f));
		b.Box(0, new Vector3(0, 0.72f, -0.22f), new Vector3(0.46f, 0.5f, 0.04f), Quaternion.Euler(-8, 0, 0));
		foreach (float x in new[] { -0.2f, 0.2f }) foreach (float z in new[] { -0.19f, 0.19f })
			b.Box(0, new Vector3(x, 0.22f, z), new Vector3(0.05f, 0.44f, 0.05f), Quaternion.Euler(z > 0 ? 6 : -6, 0, x > 0 ? -6 : 6));
		foreach (float x in new[] { -0.23f, 0.23f }) b.Box(0, new Vector3(x, 0.6f, 0), new Vector3(0.04f, 0.04f, 0.4f));
		return b.Mesh("plastic chair");
	}
	// Bananas on cardboard on the ground, with a hand-written price card (0 cardboard, 1 bananas)
	public static Mesh BananaPile(int seed)
	{
		var r = new System.Random(seed); var b = new B(2);
		b.Box(0, new Vector3(0, 0.005f, 0), new Vector3(1.0f, 0.01f, 0.8f), Quaternion.Euler(0, r.Next(20) - 10, 0));
		for (int i = 0; i < 7; i++)
		{
			Vector3 c = new Vector3((float)r.NextDouble() * 0.7f - 0.35f, 0.06f, (float)r.NextDouble() * 0.5f - 0.25f);
			for (int k = 0; k < 5; k++)   // a hand of bananas: curved fingers
			{
				Vector3 a = c + new Vector3(-0.1f, 0, k * 0.035f - 0.07f), m = a + new Vector3(0.1f, 0.04f, 0), e = m + new Vector3(0.09f, -0.02f, 0);
				b.Tube(1, a, m, 0.018f, 5); b.Tube(1, m, e, 0.016f, 5);
			}
		}
		b.Box(0, new Vector3(0.45f, 0.12f, 0.35f), new Vector3(0.3f, 0.22f, 0.01f), Quaternion.Euler(-60, 20, 0));   // the "500" card
		return b.Mesh("banana pile");
	}
	// A wax-fabric stall: a tin roof on poles and tall hanging strips of cloth (0 wood/tin, 1..4 fabric colours)
	public static Mesh FabricStall(int seed)
	{
		var r = new System.Random(seed); var b = new B(5);
		foreach (float x in new[] { -1.2f, 1.2f }) foreach (float z in new[] { -0.8f, 0.8f }) b.Box(0, new Vector3(x, 1.25f, z), new Vector3(0.07f, 2.5f, 0.07f));
		b.Box(0, new Vector3(0, 2.55f, 0), new Vector3(2.8f, 0.04f, 2.0f), Quaternion.Euler(6, 0, 0));
		b.Box(0, new Vector3(0, 2.3f, 0.82f), new Vector3(2.5f, 0.05f, 0.05f));
		for (int i = 0; i < 9; i++)
		{
			float x = -1.1f + i * 0.275f, len = 1.4f + (float)r.NextDouble() * 0.5f;
			b.Box(1 + r.Next(4), new Vector3(x, 2.3f - len * 0.5f, 0.85f), new Vector3(0.24f, len, 0.01f), Quaternion.Euler(0, 0, (float)r.NextDouble() * 4 - 2));
		}
		return b.Mesh("fabric stall");
	}

	// ---------- trees ----------
	// Royal palm (the boulevard palms): a straight smooth grey trunk swelling a little, a green crownshaft, 14 arching fronds
	// Coconut palm: a curved ringed trunk, 16 drooping fronds. Fronds are real geometry (a rib with two rows of leaflets).
	// Sub-meshes: 0 trunk, 1 crownshaft / nuts, 2 fronds.
	public static Mesh Palm(int seed, bool royal)
	{
		var r = new System.Random(seed); var b = new B(3);
		float height = royal ? 13f + (float)r.NextDouble() * 4f : 8f + (float)r.NextDouble() * 5f;
		Vector3 lean = royal ? Vector3.zero : new Vector3((float)r.NextDouble() - 0.5f, 0, (float)r.NextDouble() - 0.5f).normalized * (0.08f + (float)r.NextDouble() * 0.12f);
		Vector3 p = Vector3.zero; int segs = 10;
		for (int i = 0; i < segs; i++)
		{
			float a = (i + 1f) / segs;
			Vector3 q = new Vector3(0, height * a, 0) + lean * height * a * a;
			float rad = royal ? Mathf.Lerp(0.32f, 0.22f, a) + 0.06f * Mathf.Sin(a * 3f) : Mathf.Lerp(0.2f, 0.14f, a);
			b.Tube(0, p, q, rad, 10); p = q;
		}
		Vector3 crown = p;
		if (royal) { b.Tube(1, crown, crown + Vector3.up * 2.2f, 0.2f, 10); crown += Vector3.up * 2.2f; }
		else for (int i = 0; i < 6; i++) b.Box(1, crown + new Vector3(Mathf.Cos(i) * 0.25f, -0.35f, Mathf.Sin(i) * 0.25f), Vector3.one * 0.22f);   // coconuts
		int fronds = royal ? 14 : 16;
		for (int f = 0; f < fronds; f++)
		{
			float yaw = f * Mathf.PI * 2f / fronds + (float)r.NextDouble() * 0.3f;
			float up = royal ? 0.55f - (f % 3) * 0.35f : 0.3f - (f % 3) * 0.4f;   // some rise, some droop
			float len = (royal ? 3.6f : 4.2f) * (0.85f + (float)r.NextDouble() * 0.3f);
			Frond(b, 2, crown, new Vector3(Mathf.Cos(yaw), up, Mathf.Sin(yaw)).normalized, len, r);
		}
		return b.Mesh(royal ? "royal palm" : "coconut palm");
	}
	static void Frond(B b, int s, Vector3 start, Vector3 dir, float len, System.Random r)
	{
		int n = 9; Vector3 side = Vector3.Cross(dir, Vector3.up).normalized; if (side.sqrMagnitude < 0.01f) side = Vector3.right;
		Vector3 p = start;
		for (int i = 0; i < n; i++)
		{
			float a = (i + 1f) / n;
			Vector3 q = start + dir * len * a + Vector3.down * len * 0.45f * a * a;   // the rib arches and droops
			b.Tube(s, p, q, 0.025f * (1 - a) + 0.008f, 4);
			float leaf = 0.75f * Mathf.Sin(a * Mathf.PI) + 0.15f;                    // leaflets longest in the middle
			Vector3 mid = (p + q) * 0.5f; Vector3 down = Vector3.down * leaf * 0.45f;
			foreach (float sd in new[] { -1f, 1f })
			{
				Vector3 tip = mid + side * sd * leaf + down;
				b.Quad(s, p, q, tip + (q - p) * 0.2f, tip - (q - p) * 0.2f);
				b.Quad(s, q, p, tip - (q - p) * 0.2f, tip + (q - p) * 0.2f);
			}
			p = q;
		}
	}
	// A mango tree: a short thick trunk, three limbs, and a dense dark crown of lumpy clusters (0 bark, 1 leaves)
	public static Mesh Mango(int seed)
	{
		var r = new System.Random(seed); var b = new B(2);
		float h = 3f + (float)r.NextDouble();
		b.Tube(0, Vector3.zero, new Vector3(0, h, 0), 0.32f, 10);
		for (int i = 0; i < 3; i++)
		{
			float a = i * 2.1f + (float)r.NextDouble();
			Vector3 end = new Vector3(Mathf.Cos(a) * 2.2f, h + 2.2f, Mathf.Sin(a) * 2.2f);
			b.Tube(0, new Vector3(0, h - 0.2f, 0), end, 0.16f, 8);
		}
		for (int i = 0; i < 26; i++)   // leaf clusters: squashed icosahedra around the crown
		{
			float a = (float)r.NextDouble() * Mathf.PI * 2f, d = (float)r.NextDouble() * 3.2f;
			Vector3 c = new Vector3(Mathf.Cos(a) * d, h + 2.6f + (float)r.NextDouble() * 2.2f - d * 0.25f, Mathf.Sin(a) * d);
			Blob(b, 1, c, 1.3f + (float)r.NextDouble() * 0.6f, r);
		}
		return b.Mesh("mango tree");
	}
	static void Blob(B b, int s, Vector3 c, float rad, System.Random r)
	{
		float t = (1f + Mathf.Sqrt(5f)) / 2f;
		Vector3[] ico = { new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0), new Vector3(0, -1, t), new Vector3(0, 1, t),
			new Vector3(0, -1, -t), new Vector3(0, 1, -t), new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1) };
		int[] f = { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8, 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
		int k = b.v.Count;
		foreach (Vector3 p in ico)
		{
			Vector3 q = p.normalized * rad * (0.8f + (float)r.NextDouble() * 0.4f); q.y *= 0.7f;
			b.v.Add(c + q);
		}
		for (int i = 0; i < f.Length; i += 3) b.t[s].AddRange(new[] { k + f[i], k + f[i + 2], k + f[i + 1] });
	}
}
