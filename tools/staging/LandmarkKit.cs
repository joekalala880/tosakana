using UnityEngine;

// Version 20 (staging): Kinshasa's landmarks as our own simplified models, built in code (no photos, no logos).
// Sizes come from the OpenStreetMap footprints (tools/world/landmarks.py -> Docs/V20_LANDMARKS.md); shapes from the
// reference photos (research only). Each model is centred on its footprint centre; the game rotates it to the footprint's
// main direction. Every Mesh uses the StreetKit builder, so sub-meshes are flat materials (cheap, no texture download).
public static class LandmarkKit
{
	static StreetKit.B NewB(int n) { return new StreetKit.B(n); }

	// a strip between two ellipses (a1,b1 at y1) -> (a2,b2 at y2), from angle t0 to t1; both faces when twoSided
	static void EllRing(StreetKit.B b, int s, float a1, float b1, float y1, float a2, float b2, float y2, int seg, float t0, float t1, bool twoSided)
	{
		for (int i = 0; i < seg; i++)
		{
			float u0 = Mathf.Lerp(t0, t1, i / (float)seg), u1 = Mathf.Lerp(t0, t1, (i + 1) / (float)seg);
			Vector3 p0 = new Vector3(Mathf.Cos(u0) * a1, y1, Mathf.Sin(u0) * b1), p1 = new Vector3(Mathf.Cos(u1) * a1, y1, Mathf.Sin(u1) * b1);
			Vector3 q0 = new Vector3(Mathf.Cos(u0) * a2, y2, Mathf.Sin(u0) * b2), q1 = new Vector3(Mathf.Cos(u1) * a2, y2, Mathf.Sin(u1) * b2);
			b.Quad(s, p0, q0, q1, p1); if (twoSided) b.Quad(s, p1, q1, q0, p0);
		}
	}
	static void EllDisc(StreetKit.B b, int s, float a, float bb, float y, int seg)
	{
		for (int i = 0; i < seg; i++)
		{
			float u0 = i * Mathf.PI * 2f / seg, u1 = (i + 1) * Mathf.PI * 2f / seg;
			Vector3 c = new Vector3(0, y, 0), p0 = new Vector3(Mathf.Cos(u0) * a, y, Mathf.Sin(u0) * bb), p1 = new Vector3(Mathf.Cos(u1) * a, y, Mathf.Sin(u1) * bb);
			b.Quad(s, c, p1, p0, c);
		}
	}

	// Stade des Martyrs: an oval bowl (OSM about 227 x 296 m) under a cream ring roof carried by a colonnade; stands in
	// coloured sectors; a red running track and the pitch. Sub-meshes: 0 cream concrete, 1 red seats, 2 blue seats,
	// 3 yellow/orange seats, 4 pitch green, 5 track red, 6 dark (under the stands), 7 facade band (the game puts its own posters here)
	public static Mesh Stadium(float sizeX = 227f, float sizeZ = 296f, float height = 30f)
	{
		var b = NewB(8); float A = sizeX * 0.5f, Bz = sizeZ * 0.5f; int seg = 96;
		// colonnade: leaning columns around the outside, a dark inner wall behind them
		for (int i = 0; i < 64; i++)
		{
			float u = i * Mathf.PI * 2f / 64; Vector3 bot = new Vector3(Mathf.Cos(u) * A * 0.97f, 0, Mathf.Sin(u) * Bz * 0.97f), top = new Vector3(Mathf.Cos(u) * A, height - 7f, Mathf.Sin(u) * Bz);
			b.Tube(0, bot, top, 1.1f, 6);
		}
		EllRing(b, 6, A * 0.93f, Bz * 0.93f, 0, A * 0.93f, Bz * 0.93f, height - 7f, seg, 0, Mathf.PI * 2f, true);
		// the facade band and the roof ring (top, edge, underside)
		EllRing(b, 7, A, Bz, height - 7f, A, Bz, height - 2.5f, seg, 0, Mathf.PI * 2f, false);
		EllRing(b, 0, A, Bz, height - 2.5f, A * 1.01f, Bz * 1.01f, height, seg, 0, Mathf.PI * 2f, false);
		EllRing(b, 0, A * 1.01f, Bz * 1.01f, height, A * 0.8f, Bz * 0.84f, height + 1.2f, seg, 0, Mathf.PI * 2f, true);
		EllRing(b, 0, A * 0.8f, Bz * 0.84f, height + 1.2f, A * 0.8f, Bz * 0.84f, height - 1f, seg, 0, Mathf.PI * 2f, true);
		// the stands: two tiers, sectors in national colours
		int sectors = 24;
		for (int k = 0; k < sectors; k++)
		{
			float t0 = k * Mathf.PI * 2f / sectors, t1 = (k + 1) * Mathf.PI * 2f / sectors; int col = 1 + (k % 3);
			EllRing(b, col, 0.52f * A / 0.72f * 0.72f, 0.52f * Bz, 1.5f, 0.7f * A, 0.7f * Bz, 13f, 4, t0, t1, true);              // lower tier
			EllRing(b, 0, 0.7f * A, 0.7f * Bz, 13f, 0.72f * A, 0.72f * Bz, 13.4f, 4, t0, t1, true);                             // the balcony edge
			EllRing(b, (col % 3) + 1, 0.72f * A, 0.72f * Bz, 13.4f, 0.9f * A, 0.9f * Bz, height - 3f, 4, t0, t1, true);          // upper tier
		}
		// track and pitch
		EllDisc(b, 5, 0.52f * A, 0.52f * Bz, 0.3f, seg);
		b.Quad(4, new Vector3(-34, 0.35f, -52.5f), new Vector3(-34, 0.35f, 52.5f), new Vector3(34, 0.35f, 52.5f), new Vector3(34, 0.35f, -52.5f));
		// goals
		foreach (float sd in new[] { -1f, 1f })
		{
			b.Tube(0, new Vector3(-3.66f, 0.35f, sd * 52.5f), new Vector3(-3.66f, 2.79f, sd * 52.5f), 0.08f, 6);
			b.Tube(0, new Vector3(3.66f, 0.35f, sd * 52.5f), new Vector3(3.66f, 2.79f, sd * 52.5f), 0.08f, 6);
			b.Tube(0, new Vector3(-3.66f, 2.79f, sd * 52.5f), new Vector3(3.66f, 2.79f, sd * 52.5f), 0.08f, 6);
		}
		// four floodlight masts outside the bowl
		foreach (float u in new[] { 0.6f, 2.55f, 3.75f, 5.7f })
		{
			Vector3 at = new Vector3(Mathf.Cos(u) * A * 1.08f, 0, Mathf.Sin(u) * Bz * 1.08f);
			b.Tube(0, at, at + Vector3.up * (height + 22f), 1.0f, 6);
			b.Box(6, at + Vector3.up * (height + 23.5f) - at.normalized * 1.5f, new Vector3(10, 4, 1.2f), Quaternion.LookRotation(-at.normalized));
		}
		return b.Mesh("stade des martyrs");
	}

	// Palais du Peuple: a long four-storey block (about 200 m) of cream panels between white pilasters, a taller glass
	// centre flanked by two lattice screens, a podium with broad steps in front. Faces +z.
	// Sub-meshes: 0 cream wall, 1 white pilasters / slabs, 2 glass, 3 lattice, 4 steps / podium stone
	public static Mesh PalaisDuPeuple(float width = 200f, float depth = 40f, float height = 24f)
	{
		var b = NewB(5); float h = height, front = depth * 0.5f;
		b.Box(0, new Vector3(0, h * 0.5f + 1.5f, 0), new Vector3(width, h, depth));
		b.Box(1, new Vector3(0, h + 2.2f, 0), new Vector3(width + 1.5f, 1.4f, depth + 1.5f));                  // cornice
		b.Box(0, new Vector3(0, h + 4f, 0), new Vector3(width * 0.3f, 3f, depth * 0.6f));                       // the low roof hall in the middle
		// floors: glass bands set back between slabs and pilasters
		for (int f = 0; f < 5; f++)
		{
			float y = 1.5f + 1.2f + f * (h - 2f) / 5f;
			b.Box(2, new Vector3(0, y + 1.6f, front + 0.05f), new Vector3(width - 4f, 2.6f, 0.1f));
			b.Box(1, new Vector3(0, y, front + 0.4f), new Vector3(width, 0.5f, 0.8f));
		}
		for (float x = -width * 0.5f + 2f; x <= width * 0.5f - 2f; x += 4.2f)
			if (Mathf.Abs(x) > width * 0.17f || Mathf.Abs(x) < 0.2f)
				b.Box(1, new Vector3(x, h * 0.5f + 1.5f, front + 0.6f), new Vector3(0.7f, h, 1.2f));
		// the centre: tall glass between thin mullions, two lattice screens either side
		b.Box(2, new Vector3(0, h * 0.5f + 1.5f, front + 0.1f), new Vector3(width * 0.3f, h, 0.1f));
		for (float x = -width * 0.15f; x <= width * 0.15f; x += 2.5f) b.Box(1, new Vector3(x, h * 0.5f + 1.5f, front + 0.35f), new Vector3(0.25f, h, 0.5f));
		foreach (float sd in new[] { -1f, 1f })
		{
			float lx = sd * (width * 0.15f + 4f);
			b.Box(3, new Vector3(lx, h * 0.5f + 1.5f, front + 0.4f), new Vector3(7f, h - 2f, 0.4f));
			for (int k = 0; k < 10; k++) b.Box(1, new Vector3(lx, 3f + k * (h - 3f) / 10f, front + 0.65f), new Vector3(7f, 0.25f, 0.15f), Quaternion.Euler(0, 0, 45));
		}
		// podium and steps
		b.Box(4, new Vector3(0, 0.75f, 0), new Vector3(width + 10f, 1.5f, depth + 14f));
		for (int k = 0; k < 6; k++) b.Box(4, new Vector3(0, 0.125f + k * 0.25f, front + 7f + 6f - k * 1.0f), new Vector3(width * 0.32f, 0.25f, 2f + k * 0.0f));
		return b.Mesh("palais du peuple");
	}

	// Centre Financier: two slender towers of vertical fins (LED lines at night) on a wide podium, a round fountain plaza
	// in front. Faces +z. Sub-meshes: 0 dark glass, 1 light fins, 2 podium stone, 3 gold band, 4 water, 5 red LED stripe (emissive)
	public static Mesh FinanceTowers(float hA = 110f, float hB = 96f)
	{
		var b = NewB(6);
		b.Box(2, new Vector3(0, 7f, 0), new Vector3(120f, 14f, 64f));
		b.Box(3, new Vector3(0, 14.6f, 0), new Vector3(121f, 1.2f, 65f));
		b.Box(0, new Vector3(0, 5f, 32.2f), new Vector3(30f, 8f, 0.4f));                           // the entrance glass
		float[] xs = { -24f, 22f }; float[] hs = { hA, hB };
		for (int t = 0; t < 2; t++)
		{
			float x = xs[t], h = hs[t]; Vector3 c = new Vector3(x, 15f + h * 0.5f, 0);
			b.Box(0, c, new Vector3(34f, h, 26f));
			for (float fx = -16.5f; fx <= 16.5f; fx += 1.5f)
				foreach (float sd in new[] { -1f, 1f }) b.Box(1, new Vector3(x + fx, c.y, sd * 13.2f), new Vector3(0.25f, h, 0.5f));
			for (float fz = -12f; fz <= 12f; fz += 1.5f)
				foreach (float sd in new[] { -1f, 1f }) b.Box(1, new Vector3(x + sd * 17.2f, c.y, fz), new Vector3(0.5f, h, 0.25f));
			// the diagonal red stripe (the flag's diagonal) on the front
			b.Box(5, new Vector3(x, c.y, 13.6f), new Vector3(3f, h * 0.75f, 0.2f), Quaternion.Euler(0, 0, -20));
			b.Box(3, new Vector3(x, 15f + h + 1f, 0), new Vector3(34.5f, 2f, 26.5f));
		}
		// the round fountain plaza
		int seg = 48;
		for (int i = 0; i < seg; i++)
		{
			float u0 = i * Mathf.PI * 2f / seg, u1 = (i + 1) * Mathf.PI * 2f / seg; Vector3 o = new Vector3(0, 0.3f, 75f);
			b.Quad(4, o, o + new Vector3(Mathf.Cos(u1) * 30f, 0, Mathf.Sin(u1) * 22f), o + new Vector3(Mathf.Cos(u0) * 30f, 0, Mathf.Sin(u0) * 22f), o);
			b.Quad(2, o + new Vector3(Mathf.Cos(u0) * 30f, 0, Mathf.Sin(u0) * 22f), o + new Vector3(Mathf.Cos(u1) * 30f, 0, Mathf.Sin(u1) * 22f),
				o + new Vector3(Mathf.Cos(u1) * 31.5f, 0.3f, Mathf.Sin(u1) * 23.5f), o + new Vector3(Mathf.Cos(u0) * 31.5f, 0.3f, Mathf.Sin(u0) * 23.5f));
		}
		return b.Mesh("centre financier");
	}

	// Tour de l'Echangeur (Limete): a tall, slender concrete tower on the roundabout, four ribs that flare at the base,
	// a viewing head near the top and a mast. Height to confirm from OSM / a Kinois (about 210 m is often quoted).
	// Sub-meshes: 0 concrete, 1 dark openings, 2 roundabout grass, 3 road ring
	public static Mesh EchangeurTower(float height = 210f)
	{
		var b = NewB(4); float shaft = height * 0.82f;
		b.Box(0, new Vector3(0, shaft * 0.5f, 0), new Vector3(7f, shaft, 7f));
		for (int k = 0; k < 4; k++)
		{
			Quaternion q = Quaternion.Euler(0, 45 + k * 90, 0); Vector3 dir = q * Vector3.forward;
			// a rib: wide at the bottom, thin and close to the shaft at the top
			for (int s = 0; s < 6; s++)
			{
				float y0 = s * shaft / 6f, y1 = (s + 1) * shaft / 6f; float out0 = Mathf.Lerp(16f, 5f, Mathf.Sqrt(s / 6f)), out1 = Mathf.Lerp(16f, 5f, Mathf.Sqrt((s + 1) / 6f));
				Vector3 a = dir * 3f + Vector3.up * y0, bb = dir * out0 + Vector3.up * y0, c = dir * out1 + Vector3.up * y1, d = dir * 3f + Vector3.up * y1;
				Vector3 side = q * Vector3.right * 0.6f;
				b.Quad(0, a + side, bb + side, c + side, d + side); b.Quad(0, d - side, c - side, bb - side, a - side);
				b.Quad(0, bb + side, bb - side, c - side, c + side);
			}
		}
		for (int k = 0; k < 12; k++) b.Box(1, new Vector3(0, 12f + k * shaft / 13f, 3.52f), new Vector3(1.2f, 3f, 0.05f));   // slit windows
		b.Box(0, new Vector3(0, shaft + 5f, 0), new Vector3(14f, 10f, 14f));
		b.Box(1, new Vector3(0, shaft + 5f, 0), new Vector3(14.2f, 3f, 14.2f));
		b.Tube(0, new Vector3(0, shaft + 10f, 0), new Vector3(0, height, 0), 0.8f, 6);
		// the roundabout around it
		int seg = 40;
		for (int i = 0; i < seg; i++)
		{
			float u0 = i * Mathf.PI * 2f / seg, u1 = (i + 1) * Mathf.PI * 2f / seg;
			Vector3 p0 = new Vector3(Mathf.Cos(u0), 0, Mathf.Sin(u0)), p1 = new Vector3(Mathf.Cos(u1), 0, Mathf.Sin(u1));
			b.Quad(2, p0 * 20f + Vector3.up * 0.25f, p1 * 20f + Vector3.up * 0.25f, p1 * 60f + Vector3.up * 0.25f, p0 * 60f + Vector3.up * 0.25f);
			b.Quad(3, p0 * 60f + Vector3.up * 0.05f, p1 * 60f + Vector3.up * 0.05f, p1 * 76f + Vector3.up * 0.05f, p0 * 76f + Vector3.up * 0.05f);
		}
		return b.Mesh("tour de l'echangeur");
	}

	// N'djili airport: a long low terminal with a glass front and a deep canopy, and the control tower.
	// Sub-meshes: 0 white wall, 1 glass, 2 canopy / roof grey, 3 tower cab glass (lit at night)
	public static Mesh AirportTerminal(float length = 260f)
	{
		var b = NewB(4);
		b.Box(0, new Vector3(0, 7f, 0), new Vector3(length, 14f, 50f));
		b.Box(1, new Vector3(0, 6.5f, 25.1f), new Vector3(length - 10f, 9f, 0.2f));
		for (float x = -length * 0.5f + 5f; x < length * 0.5f - 4f; x += 6f) b.Box(0, new Vector3(x, 6.5f, 25.3f), new Vector3(0.4f, 9f, 0.4f));
		b.Box(2, new Vector3(0, 14.6f, 2f), new Vector3(length + 6f, 1.2f, 58f));
		b.Box(2, new Vector3(0, 6f, 32f), new Vector3(length * 0.6f, 0.5f, 14f));
		for (float x = -length * 0.3f; x <= length * 0.3f; x += 12f) b.Tube(0, new Vector3(x, 0, 38f), new Vector3(x, 6f, 38f), 0.3f, 6);
		// the control tower beside the terminal
		Vector3 t = new Vector3(length * 0.5f + 40f, 0, -10f);
		b.Tube(0, t, t + Vector3.up * 34f, 3.2f, 10);
		b.Box(0, t + Vector3.up * 34.5f, new Vector3(9f, 1f, 9f));
		b.Box(3, t + Vector3.up * 37f, new Vector3(8f, 4f, 8f), Quaternion.Euler(0, 22.5f, 0));
		b.Box(2, t + Vector3.up * 39.5f, new Vector3(10f, 1f, 10f));
		return b.Mesh("ndjili terminal");
	}
}
