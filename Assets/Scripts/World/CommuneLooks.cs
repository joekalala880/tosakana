using System.Collections.Generic;
using UnityEngine;

// V20 step 4: each commune of the streamed Kinshasa gets its own look, so you can tell where you are without the map:
// which wall paints its buildings use and how often, how many small houses have a sloped tin roof, and which colours the
// detailed houses are painted. The groups are an artistic reading of the city (not a survey): the colonial centre with
// pale plaster, the lively cité of Matonge and Bandal with bright painted walls, the leafy hills of Ngaliema and
// Mont-Ngafula with white villas and tile roofs, Limete's warehouses, the older southern communes with ochre and bare
// block, and the eastern sprawl of Masina and Kimbanseke with grey block and rusty tin.
// The commune outlines come from communes.json (OpenStreetMap, loaded by WorldLabels); the mesher calls Pick on its
// worker threads, so everything here is read-only once Setup has run.
public static class CommuneLooks
{
	public static bool Off = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-noCommuneLooks") >= 0;   // (A/B pictures)

	// the wall materials of WorldLook, by name (WorldSetup puts them in this order; any missing one is skipped)
	static readonly string[] WallNames = { "House Cream", "House Sand", "House White", "House Pale Blue", "House Terracotta", "House Gray",
		"Bright Yellow", "Bright Orange", "Bright Mint", "Bright Blue", "Bright Pink", "Bright Purple" };

	// the looks of the detailed houses: a tint over the house's plaster and the colour of its roof sheets
	// (V20 step 4, toned after reference photos of Kinshasa streets: faded paint and dirty plaster, not new paint)
	public static readonly Color[] HouseWall = {
		new Color(0.97f, 0.96f, 0.93f),  // 0 dirty white
		new Color(0.98f, 0.92f, 0.8f),   // 1 cream
		new Color(0.96f, 0.84f, 0.66f),  // 2 ochre
		new Color(0.84f, 0.9f, 0.95f),   // 3 faded blue
		new Color(0.86f, 0.94f, 0.86f),  // 4 faded green
		new Color(0.97f, 0.87f, 0.82f),  // 5 faded pink
		new Color(0.98f, 0.92f, 0.7f),   // 6 faded yellow
		new Color(0.78f, 0.77f, 0.75f) };// 7 bare concrete block
	public static readonly Color[] HouseRoof = {   // mostly rusty and old zinc sheets; a few painted ones
		new Color(0.55f, 0.56f, 0.56f), new Color(0.47f, 0.3f, 0.21f), new Color(0.42f, 0.27f, 0.19f), new Color(0.52f, 0.53f, 0.54f),
		new Color(0.25f, 0.36f, 0.5f), new Color(0.5f, 0.33f, 0.24f), new Color(0.45f, 0.29f, 0.2f), new Color(0.4f, 0.27f, 0.21f) };
	// painted shop fronts: the colours of the painted ad bands and kiosks (no brands), faded
	static readonly Color32[] ShopPaint = {   // (sun-faded: about a third of the way to grey)
		new Color32(78, 110, 150, 102), new Color32(196, 166, 92, 102), new Color32(150, 72, 64, 102), new Color32(78, 122, 92, 102),
		new Color32(184, 124, 80, 102), new Color32(102, 140, 168, 102), new Color32(120, 78, 100, 102), new Color32(206, 200, 186, 102) };
	public static int HouseLooks { get { return HouseWall.Length; } }

	class Style
	{
		public string name; public float[] walls; public float gable; public float[] houses; public float shops;
		public float[] wallCum, houseCum;   // (filled by Setup)
	}

	// (toned after the reference photos: whole buildings in bright paint are rare; the colour is on the shop fronts)
	//                                         Cream Sand White PBlue Terra Gray  Yel  Orng Mint Blue Pink Purp      gable  shops   plain crm ochr pblu mint pink yel  grey
	static readonly Style Centre      = S("centre",      new[] { 3f, 2f, 3f, 1f, 1f, 2f,  .3f, 0f, 0f, 0f, 0f, 0f }, 0.35f, 0.25f, new[] { 3f, 2f, 1f, 2f, 0f, 0f, 0f, 1f });
	static readonly Style Cite        = S("cite",        new[] { 3f, 2f, 1.5f, 1.5f, 1f, 1.5f, .6f, .3f, .4f, .4f, .2f, 0f }, 0.5f, 0.4f, new[] { 1.5f, 2f, 1.5f, 1.5f, 1f, 1f, 1f, 1f });
	static readonly Style Hills       = S("hills",       new[] { 3f, 1f, 3f, 2f, 1f, .5f, 0f, 0f, 0f, 0f, 0f, 0f }, 0.8f, 0.08f, new[] { 3f, 2f, 1f, 2f, .5f, 0f, 0f, 0f });
	static readonly Style Industrial  = S("industrial",  new[] { 2f, 1f, 2f, 1f, .5f, 3.5f, 0f, 0f, 0f, 0f, 0f, 0f }, 0.5f, 0.12f, new[] { 2f, 1f, 1f, 1f, 0f, 0f, 0f, 2.5f });
	static readonly Style South       = S("south",       new[] { 1.5f, 3f, .5f, 1f, 2f, 3f, .2f, 0f, .2f, .2f, 0f, 0f }, 0.95f, 0.2f, new[] { .5f, 1f, 3f, 1f, .5f, .3f, .5f, 3f });
	static readonly Style East        = S("east",        new[] { 1f, 3f, 0f, 1f, 2f, 4f,  0f, 0f, .2f, .2f, 0f, 0f }, 1f, 0.15f, new[] { .5f, 1f, 3f, 1f, .3f, 0f, .3f, 4f });
	static readonly Style[] Styles = { Centre, Cite, Hills, Industrial, South, East };

	static Style S(string n, float[] w, float g, float shops, float[] h) { return new Style { name = n, walls = w, gable = g, shops = shops, houses = h }; }

	static readonly Dictionary<string, Style> ByCommune = new Dictionary<string, Style> {
		{ "Gombe", Centre }, { "Lingwala", Centre }, { "Kinshasa", Centre }, { "Barumbu", Centre },
		{ "Kalamu", Cite }, { "Kasa-Vubu", Cite }, { "Ngiri-Ngiri", Cite }, { "Bandalungwa", Cite }, { "Kintambo", Cite },
		{ "Ngaliema", Hills }, { "Mont Ngafula", Hills },
		{ "Limete", Industrial },
		{ "Lemba", South }, { "Matete", South }, { "Ngaba", South }, { "Makala", South }, { "Bumbu", South }, { "Selembao", South }, { "Kisenso", South },
		{ "Masina", East }, { "N'djili", East }, { "Kimbanseke", East }, { "Nsele", East }, { "Maluku", East } };

	// the commune outlines (real coordinates), set by WorldLabels.Load
	struct Shape { public string name; public Vector2[][] rings; public Rect box; public Style style; }
	static Shape[] shapes = new Shape[0];
	static int[] wallIndex;   // style column -> WorldLook wall slot (-1: missing)
	public static bool Ready { get; private set; }

	public static void SetShapes(List<(string name, Vector2[][] rings, Rect box)> list)
	{
		var a = new Shape[list.Count];
		for (int i = 0; i < a.Length; i++)
		{
			Style st; if (!ByCommune.TryGetValue(list[i].name, out st)) st = East;   // (the islands and any new name: the outskirts)
			a[i] = new Shape { name = list[i].name, rings = list[i].rings, box = list[i].box, style = st };
		}
		shapes = a;
	}

	// called once on the main thread, before any tile is built: find the wall materials and add up the weights
	public static void Setup(Material[] walls)
	{
		wallIndex = new int[WallNames.Length];
		for (int c = 0; c < WallNames.Length; c++)
		{
			wallIndex[c] = -1;
			for (int i = 0; i < walls.Length; i++) if (walls[i] != null && walls[i].name == WallNames[c]) { wallIndex[c] = i; break; }
		}
		foreach (Style s in Styles)
		{
			s.wallCum = new float[WallNames.Length]; float sum = 0f;
			for (int c = 0; c < WallNames.Length; c++) { if (wallIndex[c] >= 0) sum += s.walls[c]; s.wallCum[c] = sum; }
			s.houseCum = new float[s.houses.Length]; float hs = 0f;
			for (int c = 0; c < s.houses.Length; c++) { hs += s.houses[c]; s.houseCum[c] = hs; }
		}
		int found = 0; foreach (int w in wallIndex) if (w >= 0) found++;
		Ready = !Off && shapes.Length > 0 && found >= 3;
		Debug.Log("TOSAKANA-COMMUNES looks " + (Ready ? "on" : "off") + ": " + shapes.Length + " commune outlines, " + found + " of " + WallNames.Length + " wall paints found");
	}

	// The look of one building. real: a point of it in real coordinates; hash: the building's own random number.
	// The commune is looked up a little off the building (up to 90 m, by its hash) so the looks blend along the borders.
	public static void Pick(Vector2 real, uint hash, int wallCount, out int wall, out float gable, out byte houseLook, out Color32 shopPaint)
	{
		wall = (int)(hash % (uint)Mathf.Min(6, wallCount)); gable = 1f; houseLook = 0; shopPaint = default;   // (off: the six plain paints of before)
		if (!Ready) return;
		float jx = ((hash >> 8) & 255) / 255f - 0.5f, jz = ((hash >> 16) & 255) / 255f - 0.5f;
		Style s = StyleAt(real + new Vector2(jx, jz) * 180f);
		if (s == null) s = StyleAt(real);
		if (s == null) s = East;
		uint h1 = (hash ^ 0x9E3779B9u) * 2654435761u, h2 = (h1 ^ (h1 >> 15)) * 2246822519u;
		float u = (h1 >> 8) / 16777216f, v = (h2 >> 8) / 16777216f;
		float total = s.wallCum[s.wallCum.Length - 1];
		if (total > 0f)
		{
			float x = u * total;
			for (int c = 0; c < s.wallCum.Length; c++) if (x < s.wallCum[c] && wallIndex[c] >= 0) { wall = wallIndex[c]; break; }
		}
		gable = s.gable;
		uint h3 = (h2 ^ (h2 >> 13)) * 3266489917u;
		if ((h3 >> 8) / 16777216f < s.shops) shopPaint = ShopPaint[(h3 & 0xFF) % (uint)ShopPaint.Length];
		float ht = s.houseCum[s.houseCum.Length - 1], y = v * ht;
		for (int c = 0; c < s.houseCum.Length; c++) if (y < s.houseCum[c]) { houseLook = (byte)c; break; }
	}

	public static string StyleNameAt(Vector2 real) { Style s = StyleAt(real); return s != null ? s.name : "-"; }

	static Style StyleAt(Vector2 p)
	{
		for (int i = 0; i < shapes.Length; i++)
		{
			if (!shapes[i].box.Contains(p)) continue;
			bool inside = false;
			foreach (Vector2[] r in shapes[i].rings) if (Inside(r, p)) inside = !inside;
			if (inside) return shapes[i].style;
		}
		return null;
	}

	static bool Inside(Vector2[] r, Vector2 p)
	{
		bool c = false;
		for (int i = 0, j = r.Length - 1; i < r.Length; j = i++)
			if ((r[i].y > p.y) != (r[j].y > p.y) && p.x < (r[j].x - r[i].x) * (p.y - r[i].y) / (r[j].y - r[i].y) + r[i].x) c = !c;
		return c;
	}
}
