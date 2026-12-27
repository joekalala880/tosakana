using System.Collections.Generic;
using UnityEngine;

// Version 20 (staging): real vehicle bodies instead of stacked boxes, made in code (no model files, a few KB each).
// A body is lofted along its length through cross-sections ("stations"): each station gives the floor, the belt line
// (bottom of the windows), the roof and the widths, so it gets rounded flanks, a sloped windscreen, a hatch, and wheel
// arches (the flank lifts over each wheel). Each piece of the surface gets one of four materials:
//   0 lower paint, 1 upper paint (two-tone vans), 2 glass, 3 black trim (bumpers, sills, arches).
// Shapes follow the reference photos (Docs/V20_VISUAL_RESEARCH.md): small 2000s hatchback taxis, boxy 207-type vans,
// coaster-type midibuses, 12 m city buses, pick-ups and SUVs. Generic shapes, no real make.
public static class VehicleMeshes
{
	public enum Shape { Hatchback, Van, Midibus, CityBus, Pickup, Suv, Saloon }

	struct St { public float z, floor, belt, roof, wBelt, wRoof; public bool glassTop, pillar, solidSide; }

	// stations from the front (z = +len/2) to the back; heights above the ground, widths are half-widths
	static List<St> Stations(Shape s, float len, float w)
	{
		float h = w * 0.5f, f = len * 0.5f;
		var L = new List<St>();
		void A(float z, float floor, float belt, float roof, float wb, float wr, bool glassTop = false, bool pillar = false, bool solid = false)
		{ L.Add(new St { z = z, floor = floor, belt = belt, roof = roof, wBelt = wb * h, wRoof = wr * h, glassTop = glassTop, pillar = pillar, solidSide = solid }); }
		switch (s)
		{
			case Shape.Hatchback:   // 3.9 m: short round nose, steep windscreen, long roof, near-vertical hatch
				A(f,         0.32f, 0.62f, 0.66f, 0.80f, 0.70f, false, false, true);
				A(f - 0.15f, 0.26f, 0.74f, 0.80f, 0.94f, 0.86f, false, false, true);
				A(f - 0.55f, 0.24f, 0.86f, 0.90f, 1.00f, 0.92f, false, false, true);
				A(f - 0.95f, 0.24f, 0.92f, 0.98f, 1.00f, 0.86f, true, false, true);    // base of the windscreen
				A(f - 1.55f, 0.24f, 0.94f, 1.48f, 1.00f, 0.76f, false, true);          // top of the windscreen, A pillar
				A(-0.2f,     0.24f, 0.95f, 1.50f, 1.00f, 0.76f, false, true);          // B pillar
				A(-f + 0.45f,0.24f, 0.96f, 1.46f, 1.00f, 0.76f, true, true);           // C pillar, then the hatch glass
				A(-f + 0.12f,0.26f, 0.94f, 1.10f, 0.98f, 0.82f, false, false, true);
				A(-f,        0.30f, 0.80f, 0.86f, 0.88f, 0.80f, false, false, true);
				break;
			case Shape.Saloon:      // old 1980s saloon: long bonnet, three boxes
				A(f,         0.30f, 0.62f, 0.68f, 0.92f, 0.86f, false, false, true);
				A(f - 0.25f, 0.26f, 0.74f, 0.80f, 1.00f, 0.95f, false, false, true);
				A(f - 1.25f, 0.24f, 0.82f, 0.86f, 1.00f, 0.95f, true, false, true);
				A(f - 1.95f, 0.24f, 0.86f, 1.40f, 1.00f, 0.80f, false, true);
				A(-0.6f,     0.24f, 0.88f, 1.42f, 1.00f, 0.80f, true, true);
				A(-f + 1.0f, 0.26f, 0.88f, 0.96f, 1.00f, 0.92f, false, false, true);
				A(-f,        0.32f, 0.80f, 0.86f, 0.94f, 0.88f, false, false, true);
				break;
			case Shape.Van:         // 207-type: flat front, near-vertical windscreen, tall box with soft corners
				A(f,         0.34f, 1.00f, 1.04f, 0.90f, 0.86f, false, false, true);
				A(f - 0.06f, 0.30f, 1.08f, 1.60f, 0.98f, 0.92f, true, false, true);   // base of the windscreen
				A(f - 0.30f, 0.30f, 1.10f, 2.28f, 1.00f, 0.94f, false, true);
				A(f - 0.55f, 0.30f, 1.12f, 2.34f, 1.00f, 0.95f, false, true);
				A(-f + 0.35f,0.30f, 1.12f, 2.34f, 1.00f, 0.95f, false, true);
				A(-f + 0.05f,0.32f, 1.10f, 2.28f, 0.98f, 0.93f, false, false, true);
				A(-f,        0.36f, 1.06f, 2.20f, 0.94f, 0.90f, false, false, true);
				break;
			case Shape.Midibus:     // coaster type: rounded nose, big raked windscreen, long window band
				A(f,         0.40f, 0.95f, 1.00f, 0.90f, 0.84f, false, false, true);
				A(f - 0.18f, 0.34f, 1.05f, 1.30f, 0.98f, 0.92f, true, false, true);
				A(f - 0.75f, 0.34f, 1.15f, 2.55f, 1.00f, 0.94f, false, true);
				A(f - 1.05f, 0.34f, 1.18f, 2.62f, 1.00f, 0.95f, false, true);
				A(-f + 0.3f, 0.36f, 1.18f, 2.62f, 1.00f, 0.95f, false, true);
				A(-f,        0.40f, 1.14f, 2.50f, 0.96f, 0.92f, false, false, true);
				break;
			case Shape.CityBus:
				A(f,         0.32f, 0.95f, 2.70f, 0.96f, 0.92f, false, false, true);
				A(f - 0.12f, 0.30f, 1.00f, 2.95f, 1.00f, 0.96f, false, true);
				A(-f + 0.12f,0.30f, 1.02f, 2.95f, 1.00f, 0.96f, false, true);
				A(-f,        0.32f, 1.00f, 2.80f, 0.96f, 0.92f, false, false, true);
				break;
			case Shape.Pickup:      // double-cab pick-up: bonnet, cab, open bed (the bed is a low box)
				A(f,         0.42f, 0.90f, 0.95f, 0.92f, 0.86f, false, false, true);
				A(f - 0.25f, 0.40f, 1.02f, 1.08f, 1.00f, 0.95f, false, false, true);
				A(f - 1.20f, 0.40f, 1.08f, 1.14f, 1.00f, 0.95f, true, false, true);
				A(f - 1.85f, 0.40f, 1.10f, 1.78f, 1.00f, 0.80f, false, true);
				A(f - 3.25f, 0.40f, 1.10f, 1.78f, 1.00f, 0.80f, false, false, true);
				A(f - 3.35f, 0.40f, 1.06f, 1.12f, 1.00f, 0.98f, false, false, true);
				A(-f,        0.44f, 1.02f, 1.08f, 0.98f, 0.96f, false, false, true);
				break;
			default:                // SUV: tall, square, short overhangs (the black SUVs of Gombe)
				A(f,         0.44f, 0.90f, 0.96f, 0.92f, 0.86f, false, false, true);
				A(f - 0.25f, 0.40f, 1.04f, 1.10f, 1.00f, 0.96f, false, false, true);
				A(f - 1.05f, 0.40f, 1.10f, 1.18f, 1.00f, 0.95f, true, false, true);
				A(f - 1.70f, 0.40f, 1.12f, 1.85f, 1.00f, 0.84f, false, true);
				A(-f + 0.35f,0.40f, 1.14f, 1.86f, 1.00f, 0.84f, true, true);
				A(-f + 0.08f,0.42f, 1.12f, 1.60f, 0.99f, 0.88f, false, false, true);
				A(-f,        0.46f, 1.06f, 1.40f, 0.96f, 0.90f, false, false, true);
				break;
		}
		return L;
	}

	// Lift the flank over each wheel: stations are added around each axle so the lower edge follows the arch
	static List<St> WithArches(List<St> L, float axleF, float axleB, float wheelR)
	{
		var res = new List<St>(L);
		foreach (float ax in new[] { axleF, axleB })
		{
			for (int k = -3; k <= 3; k++)
			{
				float a = k / 3f * 1.15f;                      // about 66 degrees either side of the top of the wheel
				float z = ax + Mathf.Sin(a) * (wheelR + 0.07f);
				float lift = wheelR + Mathf.Cos(a) * (wheelR + 0.07f);
				St s = Sample(L, z); s.z = z; s.floor = Mathf.Max(s.floor, lift);
				res.Add(s);
			}
		}
		res.Sort((p, q) => q.z.CompareTo(p.z));
		// keep the flags of the interval each new station falls in
		return res;
	}

	static St Sample(List<St> L, float z)
	{
		for (int i = 0; i + 1 < L.Count; i++)
			if (z <= L[i].z && z >= L[i + 1].z)
			{
				float t = Mathf.InverseLerp(L[i].z, L[i + 1].z, z);
				St a = L[i], b = L[i + 1];
				return new St
				{
					floor = Mathf.Lerp(a.floor, b.floor, t), belt = Mathf.Lerp(a.belt, b.belt, t), roof = Mathf.Lerp(a.roof, b.roof, t),
					wBelt = Mathf.Lerp(a.wBelt, b.wBelt, t), wRoof = Mathf.Lerp(a.wRoof, b.wRoof, t),
					glassTop = a.glassTop, pillar = a.pillar, solidSide = a.solidSide
				};
			}
		return L[z > L[0].z ? 0 : L.Count - 1];
	}

	// The cross-section of one side, from the bottom centre round to the roof centre (x >= 0), 9 points
	static Vector2[] Ring(St s)
	{
		float r = Mathf.Min(0.12f, (s.belt - s.floor) * 0.3f);
		float rr = Mathf.Min(0.14f, (s.roof - s.belt) * 0.25f);
		return new[]
		{
			new Vector2(0, s.floor), new Vector2(s.wBelt - r, s.floor), new Vector2(s.wBelt, s.floor + r),            // under, sill corner
			new Vector2(s.wBelt, Mathf.Lerp(s.floor + r, s.belt, 0.6f)), new Vector2(s.wBelt * 0.995f, s.belt),       // flank
			new Vector2(Mathf.Lerp(s.wBelt, s.wRoof, 0.85f), Mathf.Lerp(s.belt, s.roof - rr, 0.85f)),                 // window
			new Vector2(s.wRoof, s.roof - rr), new Vector2(s.wRoof - rr * 1.2f, s.roof), new Vector2(0, s.roof)       // roof edge, roof
		};
	}
	// which material each band between ring points i and i+1 gets (0 lower paint, 1 upper paint, 2 glass, 3 trim)
	static int Band(int i, St a, bool upperSplit)
	{
		if (i == 0) return 3;                       // underside
		if (i == 1) return 3;                       // sill / arch edge
		if (i <= 3) return 0;                       // flank
		if (i == 4 || i == 5) return a.solidSide ? (upperSplit ? 1 : 0) : 2;   // side windows
		return a.glassTop ? 2 : (upperSplit ? 1 : 0);   // roof (or the windscreen / rear window)
	}

	public static Mesh Body(Shape shape, float len, float width, float axleF, float axleB, float wheelR, bool twoTone, float pillarEvery = 0f)
	{
		List<St> L = WithArches(Stations(shape, len, width), axleF, axleB, wheelR);
		// window pillars: for long vehicles, short solid stations every pillarEvery metres
		if (pillarEvery > 0f)
		{
			var add = new List<St>();
			for (int i = 0; i + 1 < L.Count; i++)
			{
				St a = L[i]; if (!a.pillar) continue;
				for (float z = a.z - pillarEvery; z > L[i + 1].z + 0.1f; z -= pillarEvery)
				{
					St p = Sample(L, z + 0.06f); p.z = z + 0.06f; p.solidSide = true; p.pillar = true; add.Add(p);    // the 12 cm pillar: solid from p to q
					St q = Sample(L, z - 0.06f); q.z = z - 0.06f; q.solidSide = false; q.pillar = true; add.Add(q);   // glass again after it
				}
			}
			L.AddRange(add); L.Sort((p, q) => q.z.CompareTo(p.z));
		}
		var v = new List<Vector3>(); var tris = new List<int>[4];
		for (int k = 0; k < 4; k++) tris[k] = new List<int>();
		int n = 9;
		foreach (St s in L)
		{
			Vector2[] r = Ring(s);
			for (int i = 0; i < n; i++) v.Add(new Vector3(r[i].x, r[i].y, s.z));   // right side
			for (int i = 0; i < n; i++) v.Add(new Vector3(-r[i].x, r[i].y, s.z));  // left side
		}
		int stride = 2 * n;
		for (int j = 0; j + 1 < L.Count; j++)
		{
			St a = L[j];
			for (int side = 0; side < 2; side++)
				for (int i = 0; i + 1 < n; i++)
				{
					int p0 = j * stride + side * n + i, p1 = p0 + 1, q0 = p0 + stride, q1 = q0 + 1;
					int mat = Band(i, a, twoTone);
					// quads wind so their normals face out (right side vs mirrored left side)
					if (side == 0) tris[mat].AddRange(new[] { p0, q0, p1, p1, q0, q1 });
					else tris[mat].AddRange(new[] { p0, p1, q0, p1, q1, q0 });
				}
		}
		// caps: front and back (paint; the grille and lights are added as small parts by the factory). V20: built as horizontal
		// strips from the right side to the left side (a fan from the centre gave a dark wedge and a bowtie of colours), and
		// wound outward (before they faced in, so the game culled the whole front and back).
		foreach (bool front in new[] { true, false })
		{
			int j = front ? 0 : L.Count - 1; St s = L[j];
			for (int i = 0; i + 1 < n; i++)
			{
				int r0 = j * stride + i, r1 = r0 + 1, l0 = j * stride + n + i, l1 = l0 + 1;
				int mat = (i >= 4 && s.glassTop) ? 2 : (twoTone && i >= 5 ? 1 : 0);
				if (front) tris[mat].AddRange(new[] { r0, r1, l1, r0, l1, l0 });
				else tris[mat].AddRange(new[] { r0, l1, r1, r0, l0, l1 });
			}
		}
		Mesh m = new Mesh { name = shape + " body" };
		m.SetVertices(v);
		m.subMeshCount = 4;
		for (int k = 0; k < 4; k++) m.SetTriangles(tris[k], k);
		m.RecalculateNormals(); m.RecalculateBounds();
		return m;
	}

	// A wheel: tyre with a rounded shoulder and a steel or alloy rim, along the x axis, radius r, width w
	public static Mesh Wheel(float r, float w, int seg = 20)
	{
		var v = new List<Vector3>(); var tyre = new List<int>(); var rim = new List<int>();
		// profile (radius, x) of half a tyre from the rim edge out to the tread, mirrored
		Vector2[] prof = { new Vector2(r * 0.62f, w * 0.5f), new Vector2(r * 0.86f, w * 0.52f), new Vector2(r * 0.97f, w * 0.42f), new Vector2(r, w * 0.2f),
		                   new Vector2(r, -w * 0.2f), new Vector2(r * 0.97f, -w * 0.42f), new Vector2(r * 0.86f, -w * 0.52f), new Vector2(r * 0.62f, -w * 0.5f) };
		for (int s = 0; s <= seg; s++)
		{
			float a = s * Mathf.PI * 2f / seg; float cy = Mathf.Cos(a), sz = Mathf.Sin(a);
			foreach (Vector2 p in prof) v.Add(new Vector3(p.y, cy * p.x, sz * p.x));
		}
		int pn = prof.Length;
		for (int s = 0; s < seg; s++)
			for (int i = 0; i + 1 < pn; i++)
			{
				int a = s * pn + i, b = a + 1, c = a + pn, d = c + 1;
				tyre.AddRange(new[] { a, b, c, b, d, c });
			}
		// rims: a dished disc on both faces with a hub
		foreach (float side in new[] { 1f, -1f })
		{
			int c0 = v.Count; v.Add(new Vector3(side * w * 0.36f, 0, 0));
			for (int s = 0; s <= seg; s++)
			{
				float a = s * Mathf.PI * 2f / seg;
				v.Add(new Vector3(side * w * 0.44f, Mathf.Cos(a) * r * 0.62f, Mathf.Sin(a) * r * 0.62f));
			}
			for (int s = 0; s < seg; s++)
				if (side > 0) rim.AddRange(new[] { c0, c0 + 1 + s, c0 + 2 + s }); else rim.AddRange(new[] { c0, c0 + 2 + s, c0 + 1 + s });
		}
		Mesh m = new Mesh { name = "wheel" };
		m.SetVertices(v); m.subMeshCount = 2; m.SetTriangles(tyre, 0); m.SetTriangles(rim, 1);
		m.RecalculateNormals(); m.RecalculateBounds();
		return m;
	}

	// A tube between two points (motorcycle frames, guard rails, lamp posts), 8 sides
	public static void Tube(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, float r, int sides = 8)
	{
		Vector3 d = (b - a).normalized;
		Vector3 u = Vector3.Cross(d, Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.right).normalized, w = Vector3.Cross(d, u);
		int s0 = v.Count;
		for (int i = 0; i <= sides; i++)
		{
			float an = i * Mathf.PI * 2f / sides; Vector3 o = (u * Mathf.Cos(an) + w * Mathf.Sin(an)) * r;
			v.Add(a + o); v.Add(b + o);
		}
		for (int i = 0; i < sides; i++) { int p = s0 + i * 2; t.AddRange(new[] { p, p + 1, p + 2, p + 1, p + 3, p + 2 }); }
	}

	// A rounded box (bevelled edges), centred, for small parts: tanks, seats, cargo boxes, kiosks
	public static void RoundBox(List<Vector3> v, List<int> t, Vector3 c, Vector3 size, float bevel)
	{
		Vector3 h = size * 0.5f; float b = Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.9f);
		// 6 faces, each inset by the bevel, plus the bevel strips (as a 26-point hull: simple and cheap)
		Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
		foreach (Vector3 n in dirs)
		{
			Vector3 a1 = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up, a2 = Vector3.Cross(n, a1);
			float e1 = Vector3.Scale(h, a1).magnitude - b, e2 = Vector3.Scale(h, a2).magnitude - b;
			Vector3 fc = c + Vector3.Scale(n, h);
			int s = v.Count;
			v.Add(fc - a1 * e1 - a2 * e2); v.Add(fc + a1 * e1 - a2 * e2); v.Add(fc + a1 * e1 + a2 * e2); v.Add(fc - a1 * e1 + a2 * e2);
			t.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
			// the bevel strip toward each neighbour face
			for (int k = 0; k < 4; k++)
			{
				Vector3 p = v[s + k], q = v[s + (k + 1) % 4];
				Vector3 mid = (p + q) * 0.5f - fc; Vector3 outDir = mid.normalized;
				int s2 = v.Count;
				v.Add(p); v.Add(q); v.Add(q + outDir * b - n * b); v.Add(p + outDir * b - n * b);
				t.AddRange(new[] { s2, s2 + 1, s2 + 2, s2, s2 + 2, s2 + 3 });
			}
		}
	}
}
