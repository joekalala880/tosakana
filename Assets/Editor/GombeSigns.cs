using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Version 17 step 7: names on the shops and painted ads on the walls (all made up for the game: no real brands),
// drawn once into one picture (an atlas) by Unity itself; and gas stations at the real places in the map data.
public static partial class CityBuilder
{
	// The shop names (French and Lingala, as you see them in Kinshasa)
	static readonly string[][] ShopNames =
	{
		new[] { "ALIMENTATION", "MAMA NZOLA" }, new[] { "ALIMENTATION", "LA GRÂCE DIVINE" }, new[] { "PHARMACIE", "DE LA PAIX" }, new[] { "PHARMACIE", "MOKILI" },
		new[] { "COIFFURE", "BEAUTÉ DIVINE" }, new[] { "SALON", "YA KIN" }, new[] { "NGANDA", "CHEZ TONTON" }, new[] { "BAR", "LA DOUCEUR" },
		new[] { "DÉPÔT", "BOISSONS" }, new[] { "QUINCAILLERIE", "LUMIÈRE" }, new[] { "ÉLECTRONIQUE", "KIN TECH" }, new[] { "TRANSFERT", "D'ARGENT EXPRESS" },
		new[] { "MOBILE MONEY", "CABINE" }, new[] { "BOUTIQUE", "SAPE ÉLÉGANCE" }, new[] { "PAGNES WAX", "MAMA ROSE" }, new[] { "BOULANGERIE", "DU MATIN" },
		new[] { "PÂTISSERIE", "LE DÉLICE" }, new[] { "RESTAURANT", "MALEWA" }, new[] { "MALEWA", "CHEZ MAMAN" }, new[] { "IMPRIMERIE", "PHOTOCOPIE" },
		new[] { "CORDONNERIE", "PAPA JO" }, new[] { "COUTURE", "TAILLEUR MODERNE" }, new[] { "CYBER CAFÉ", "INTERNET" }, new[] { "CHAMBRE FROIDE", "POISSONS" },
		new[] { "VULCANISATEUR", "PNEUS" }, new[] { "GARAGE", "AUTO KIN" }, new[] { "AUTO-ÉCOLE", "LA ROUTE" }, new[] { "PHARMACIE", "NOUVELLE" },
		new[] { "HÔTEL", "LA ROSE" }, new[] { "CLINIQUE", "BONNE SANTÉ" }, new[] { "LIBRAIRIE", "SAVOIR" }, new[] { "MEUBLES", "CONFORT" },
		new[] { "TÉLÉPHONES", "& ACCESSOIRES" }, new[] { "ALIMENTATION", "BOLINGO" }, new[] { "BOUCHERIE", "MODERNE" }, new[] { "SUPERMARCHÉ", "KIN PRIX" },
		new[] { "BAR", "MATONGE STYLE" }, new[] { "NGANDA", "MBOKA" }, new[] { "COIFFURE", "HOMMES" }, new[] { "ONGLERIE", "BEAUTÉ" },
		new[] { "PHARMACIE", "DU PEUPLE" }, new[] { "ÉLECTRICITÉ", "GÉNÉRALE" }, new[] { "MATÉRIAUX", "CONSTRUCTION" }, new[] { "TISSUS", "SUPER WAX" },
		new[] { "LAVAGE", "AUTO" }, new[] { "FRIPERIE", "TOP MODE" }, new[] { "RESTAURANT", "LA TERRASSE" }, new[] { "BOULANGERIE", "PAIN CHAUD" },
	};
	// Painted wall ads
	static readonly string[][] AdNames =
	{
		new[] { "KIN MOBILE", "Allo? Bolingo!" }, new[] { "TOSAKANA FM 243", "Rumba 24/24" }, new[] { "BOKOMI MALAMU", "Kin la belle" }, new[] { "SAVON LIMPA", "Propre, propre!" },
		new[] { "MATELAS CONFORT", "Lala malamu" }, new[] { "ALLEZ LES LEOPARDS!", "Stade des Martyrs" }, new[] { "PEINTURE KIN COULEUR", "Toutes les couleurs" }, new[] { "LAIT DOUX", "Pour les enfants" },
		new[] { "RIZ MAMA AFRICA", "Sac de 25 kg" }, new[] { "CIMENT SOLIDE", "Construire Kin" }, new[] { "HUILE PALM D'OR", "Cuisine ya mama" }, new[] { "SARDINES MBISI", "Bon goût" },
		new[] { "CRÉDIT ÉCLAIR", "Recharge partout" }, new[] { "ÉCOLE AVENIR", "Inscriptions ouvertes" }, new[] { "SOS PALUDISME", "Dormez sous moustiquaire" }, new[] { "VOTEZ PROPRE", "Kin ezali ya biso" },
	};
	const int SignCols = 4, SignRows = 16, SignW = 512, SignH = 128;
	static Material signAtlasMat;
	public static int Ads, GasStations;

	// Unity draws every sign once into a 2048 x 2048 picture (a camera looks at a canvas of 64 signs)
	static void MakeSignAtlas()
	{
		string path = "Assets/Textures/ShopSigns.png";
		Color[] bg =
		{
			new Color(0.82f, 0.08f, 0.1f), new Color(0.98f, 0.78f, 0.1f), new Color(0.05f, 0.35f, 0.8f), new Color(0.08f, 0.55f, 0.28f),
			new Color(0.95f, 0.95f, 0.92f), new Color(0.98f, 0.45f, 0.05f), new Color(0.45f, 0.1f, 0.45f), new Color(0.1f, 0.1f, 0.12f),
		};
		RenderTexture rt = new RenderTexture(SignCols * SignW, SignRows * SignH, 24);
		GameObject camGo = new GameObject("Sign Camera");
		Camera cam = camGo.AddComponent<Camera>();
		cam.targetTexture = rt;
		cam.orthographic = true;
		cam.clearFlags = CameraClearFlags.SolidColor;
		cam.backgroundColor = Color.white;
		cam.cullingMask = 1 << 5;   // only the UI layer
		GameObject canvasGo = new GameObject("Sign Canvas", typeof(RectTransform), typeof(Canvas));
		canvasGo.layer = 5;
		Canvas canvas = canvasGo.GetComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceCamera;
		canvas.worldCamera = cam;
		canvas.planeDistance = 5;
		for (int i = 0; i < SignCols * SignRows; i++)
		{
			bool ad = i >= ShopNames.Length;
			string[] text = ad ? AdNames[(i - ShopNames.Length) % AdNames.Length] : ShopNames[i % ShopNames.Length];
			int col = i % SignCols, row = i / SignCols;
			Color b = bg[(i * 3 + row) % bg.Length];
			bool light = b.r + b.g + b.b > 2.2f || (b.r > 0.9f && b.g > 0.7f);
			Color ink = light ? new Color(0.08f, 0.08f, 0.1f) : Color.white;
			RectTransform cell = Rect(canvasGo.transform, "Sign", new Vector2(0, 1), new Vector2(0, 1), new Vector2(col * SignW, -row * SignH), new Vector2(SignW, SignH), b, null);
			cell.gameObject.layer = 5;
			Rect(cell, "Stripe", new Vector2(0.5f, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(SignW, 10), ad ? new Color(1, 1, 1, 0.5f) : new Color(0, 0, 0, 0.25f), null).gameObject.layer = 5;
			Text t1 = Label(cell, "Name", text[0], 46, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(SignW - 24, 60), ink, FontStyle.Bold);
			Text t2 = Label(cell, "Name 2", text[1], 32, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(SignW - 24, 46), ink, ad ? FontStyle.Italic : FontStyle.Bold);
			foreach (Text t in new[] { t1, t2 })
			{
				t.horizontalOverflow = HorizontalWrapMode.Wrap;
				t.resizeTextForBestFit = true;
				t.resizeTextMinSize = 14;
				t.resizeTextMaxSize = t == t1 ? 50 : 34;
				Object.DestroyImmediate(t.GetComponent<Outline>());
				t.gameObject.layer = 5;
			}
		}
		cam.Render();
		RenderTexture.active = rt;
		Texture2D tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, true);
		tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
		tex.Apply();
		RenderTexture.active = null;
		File.WriteAllBytes(path, tex.EncodeToPNG());
		Object.DestroyImmediate(canvasGo);
		Object.DestroyImmediate(camGo);
		rt.Release();
		AssetDatabase.ImportAsset(path);
		TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
		if (imp != null) { imp.anisoLevel = 8; imp.wrapMode = TextureWrapMode.Clamp; imp.SaveAndReimport(); }
		Material m = new Material(LitShader);
		m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
		m.SetFloat("_Smoothness", 0.35f);
		m.SetFloat("_Cull", 0f);
		signAtlasMat = SaveMat(m, "Shop Signs Atlas");
	}

	// A flat sign with one cell of the atlas on it
	static void SignQuad(MeshPart p, Vector3 bottomLeft, Vector3 right, Vector3 up, int cell)
	{
		int col = cell % SignCols, row = cell / SignCols;
		float u0 = col / (float)SignCols, u1 = (col + 1) / (float)SignCols;
		float v1 = 1f - row / (float)SignRows, v0 = 1f - (row + 1) / (float)SignRows;
		while (p.uv.Count < p.v.Count) p.uv.Add(Vector2.zero);
		int s = p.v.Count;
		p.v.Add(bottomLeft); p.v.Add(bottomLeft + up); p.v.Add(bottomLeft + up + right); p.v.Add(bottomLeft + right);
		p.uv.Add(new Vector2(u0, v0)); p.uv.Add(new Vector2(u0, v1)); p.uv.Add(new Vector2(u1, v1)); p.uv.Add(new Vector2(u1, v0));
		p.t.AddRange(new[] { s, s + 3, s + 2, s, s + 2, s + 1 });
	}

	// A gas station at a real fuel place of the map: a roof on pillars, pumps, a tall price sign
	static void GasStation(Vector3 at, Vector3 along)
	{
		curTile = TileOf(at);
		Transform parent = TileRoot(curTile);
		float yaw = Quaternion.LookRotation(along).eulerAngles.y;
		Material red = signMats[0], white = signMats[5];
		Shape(parent, PrimitiveType.Cube, "Station Roof", white, at + Vector3.up * 5.4f, new Vector3(16f, 0.6f, 10f), new Vector3(0, yaw, 0), false);
		Shape(parent, PrimitiveType.Cube, "Station Roof Band", red, at + Vector3.up * 5.0f, new Vector3(16.1f, 0.3f, 10.1f), new Vector3(0, yaw, 0), false);
		Quaternion r = Quaternion.Euler(0, yaw, 0);
		foreach (Vector3 o in new[] { new Vector3(-6, 0, -3.5f), new Vector3(6, 0, -3.5f), new Vector3(-6, 0, 3.5f), new Vector3(6, 0, 3.5f) })
			Shape(parent, PrimitiveType.Cylinder, "Station Pillar", white, at + r * o + Vector3.up * 2.5f, new Vector3(0.45f, 2.5f, 0.45f), Vector3.zero, true);
		foreach (float x in new[] { -3f, 3f })
		{
			Shape(parent, PrimitiveType.Cube, "Fuel Pump", red, at + r * new Vector3(x, 0, 0) + Vector3.up * 0.9f, new Vector3(0.9f, 1.8f, 0.6f), new Vector3(0, yaw, 0), true);
			Shape(parent, PrimitiveType.Cube, "Pump Screen", tankMat, at + r * new Vector3(x, 0, 0.31f) + Vector3.up * 1.3f, new Vector3(0.6f, 0.4f, 0.02f), new Vector3(0, yaw, 0), false);
		}
		Shape(parent, PrimitiveType.Cube, "Station Sign Pole", darkMetal, at + r * new Vector3(10f, 0, -6f) + Vector3.up * 3f, new Vector3(0.3f, 6f, 0.3f), new Vector3(0, yaw, 0), true);
		Shape(parent, PrimitiveType.Cube, "Station Sign", red, at + r * new Vector3(10f, 0, -6f) + Vector3.up * 6.6f, new Vector3(2.2f, 2.4f, 0.4f), new Vector3(0, yaw, 0), false);
		GasStations++;
	}

	// ---------- Markets (OpenStreetMap: amenity = marketplace): rows of stalls with umbrellas, and vendors ----------
	static readonly List<Vector3> marketVendors = new List<Vector3>();
	static readonly List<float> marketVendorYaw = new List<float>();
	public static int MarketStalls;

	static void MarketsFromMap()
	{
		marketVendors.Clear();
		marketVendorYaw.Clear();
		MarketStalls = 0;
		string path = "Assets/Data/OSM/kinshasa_markets.json";
		if (!File.Exists(path)) return;
		var root = (Dictionary<string, object>)MiniJson.Parse(File.ReadAllText(path));
		foreach (object o in (List<object>)root["elements"])
		{
			var e = (Dictionary<string, object>)o;
			List<List<Vector3>> outlines = new List<List<Vector3>>();
			if ((string)e["type"] == "way" && e.ContainsKey("geometry"))
			{
				List<Vector3> pts = new List<Vector3>();
				foreach (object g in (List<object>)e["geometry"]) pts.Add(LatLon((Dictionary<string, object>)g));
				outlines.Add(pts);
			}
			else if ((string)e["type"] == "relation" && e.ContainsKey("members"))
				foreach (object mo in (List<object>)e["members"])
				{
					var m = (Dictionary<string, object>)mo;
					if (!m.ContainsKey("geometry") || (m.ContainsKey("role") && (string)m["role"] == "inner")) continue;
					List<Vector3> pts = new List<Vector3>();
					foreach (object g in (List<object>)m["geometry"]) pts.Add(LatLon((Dictionary<string, object>)g));
					outlines.Add(pts);
				}
			foreach (List<Vector3> poly in outlines)
			{
				if (poly.Count < 4) continue;
				Vector3 min = poly[0], max = poly[0];
				foreach (Vector3 v in poly) { min = Vector3.Min(min, v); max = Vector3.Max(max, v); }
				if (!Inside((min + max) / 2f, 0f)) continue;
				int row = 0;
				for (float z = min.z + 2f; z < max.z - 2f; z += 4.5f, row++)
					for (float x = min.x + 2f + (row % 2) * 1.5f; x < max.x - 2f; x += 3.6f)
					{
						Vector3 at = new Vector3(x, 0.02f, z);
						if (!InPoly(at, poly) || !OccFree(at) || MarketStalls > 5000) continue;
						Vector3 side = row % 2 == 0 ? Vector3.forward : Vector3.back;   // stalls face the alleys between the rows
						Stall(TileRoot(TileOf(at)), at, side);
						if (rng.NextDouble() < 0.35)
						{
							marketVendors.Add(at - side * 1.1f);
							marketVendorYaw.Add(Quaternion.LookRotation(side).eulerAngles.y);
						}
						MarketStalls++;
					}
				OccMarkPoly(poly);
			}
		}
	}
}
