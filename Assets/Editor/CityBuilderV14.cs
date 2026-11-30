using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Version 14: the toy-city look. Emoji pins over every place, digital billboards, FLEUVE CONGO on the water,
// the city view from the sky (C), and the "Your look" screen (man or woman, skin, hair, clothes).
// The emoji pictures are Twemoji (CC-BY 4.0, by Twitter/X and contributors), in Assets/Textures/Pins.
public static partial class CityBuilder
{
	const int PinLayer = 30;
	static Material waxMat, wrapMat, lipstickMat, sandalMat;

	// ---------- Wax print (pagne) ----------
	static void LookMaterials()
	{
		waxMat = Mat("Wax Pagne", Color.white, 0.15f);
		waxMat.mainTexture = SaveTexture(WaxTexture(new Color(0.95f, 0.45f, 0.1f), new Color(0.1f, 0.3f, 0.75f), new Color(1f, 0.85f, 0.2f)), "Assets/Textures/WaxPagne.asset");
		waxMat.mainTextureScale = new Vector2(2f, 2f);
		wrapMat = Mat("Wax Head Wrap", Color.white, 0.15f);
		wrapMat.mainTexture = SaveTexture(WaxTexture(new Color(0.1f, 0.55f, 0.35f), new Color(1f, 0.8f, 0.15f), new Color(0.85f, 0.15f, 0.2f)), "Assets/Textures/WaxWrap.asset");
		lipstickMat = Mat("Lipstick", new Color(0.55f, 0.1f, 0.16f), 0.6f);
		sandalMat = Mat("Sandals", new Color(0.45f, 0.28f, 0.14f), 0.3f);
	}

	// Circles and dots, like the wax cloth sold at the Grand Marché
	static Texture2D WaxTexture(Color bg, Color ring, Color dot)
	{
		const int s = 64;
		Texture2D t = new Texture2D(s, s, TextureFormat.RGBA32, true);
		t.wrapMode = TextureWrapMode.Repeat;
		for (int y = 0; y < s; y++)
			for (int x = 0; x < s; x++)
			{
				float best = 99f, bestDot = 99f;
				foreach (Vector2 c in new[] { new Vector2(16, 16), new Vector2(48, 48), new Vector2(48, 16) - new Vector2(64, 0), new Vector2(16, 48) + new Vector2(64, 0), new Vector2(80, 16), new Vector2(-16, 48), new Vector2(16, 80), new Vector2(48, -16) })
					best = Mathf.Min(best, Vector2.Distance(new Vector2(x, y), c));
				foreach (Vector2 c in new[] { new Vector2(48, 16), new Vector2(16, 48), new Vector2(-16, 16), new Vector2(80, 48) })
					bestDot = Mathf.Min(bestDot, Vector2.Distance(new Vector2(x, y), c));
				Color col = bg;
				if (best < 11f && best > 7f) col = ring;
				else if (best < 4f) col = dot;
				else if (bestDot < 5f) col = ring;
				t.SetPixel(x, y, col);
			}
		t.Apply();
		return t;
	}

	// ---------- Your look: extra parts on you (hair styles, earrings, the pagne dress) ----------
	static void LookParts(GameObject p, Human h, PlayerLooks looks)
	{
		Body b = h.body;
		GameObject head = b.head.gameObject;
		Appearance a = p.AddComponent<Appearance>();

		GameObject afro = Named(Part(head, PrimitiveType.Sphere, hair, new Vector3(0, 0.225f, -0.025f), new Vector3(0.36f, 0.31f, 0.36f)), "Hair Afro");
		GameObject braids = new GameObject("Hair Braids");
		braids.transform.SetParent(head.transform, false);
		braids.layer = p.layer;
		Part(braids, PrimitiveType.Sphere, hair, new Vector3(0, 0.205f, -0.015f), new Vector3(0.25f, 0.175f, 0.27f)).name = "Braid Cap";
		for (int k = 0; k < 7; k++)
		{
			float x = -0.09f + k * 0.03f;
			GameObject braid = Part(braids, PrimitiveType.Cylinder, hair, new Vector3(x, 0.07f, -0.115f + Mathf.Abs(x) * 0.25f), new Vector3(0.03f, 0.12f, 0.03f));
			braid.name = "Braid";
		}
		GameObject wrap = new GameObject("Hair Head Wrap");
		wrap.transform.SetParent(head.transform, false);
		wrap.layer = p.layer;
		Part(wrap, PrimitiveType.Sphere, wrapMat, new Vector3(0, 0.25f, -0.02f), new Vector3(0.28f, 0.22f, 0.3f)).name = "Wrap";
		Part(wrap, PrimitiveType.Sphere, wrapMat, new Vector3(0.02f, 0.355f, 0.03f), new Vector3(0.14f, 0.09f, 0.11f)).name = "Wrap Knot";
		a.hairStyles = new[] { h.hair, afro, braids, wrap, null };

		Material gold = Mat("Gold", new Color(1f, 0.78f, 0.2f), 0.9f);
		List<GameObject> earrings = new List<GameObject>();
		foreach (float side in new[] { -1f, 1f })
			earrings.Add(Named(Part(head, PrimitiveType.Sphere, gold, new Vector3(side * 0.123f, 0.085f, 0.005f), Vector3.one * 0.035f), "Earring"));
		a.womanOnly = earrings.ToArray();
		a.manOnly = h.beard.ToArray();

		List<GameObject> hats = new List<GameObject>();
		foreach (GameObject g in looks.sapeurParts) if (g.name.StartsWith("Hat")) hats.Add(g);
		foreach (GameObject g in looks.streetParts) if (g.name.StartsWith("Cap")) hats.Add(g);
		a.hats = hats.ToArray();

		List<Renderer> skinParts = new List<Renderer>(), lips = new List<Renderer>(), shins = new List<Renderer>();
		foreach (Renderer r in p.GetComponentsInChildren<Renderer>(true))
		{
			if (r.name == "Skin") skinParts.Add(r);
			if (r.name == "Lips") lips.Add(r);
			if (r.transform.parent != null && r.transform.parent.name == "Knee" && h.legs.Contains(r)) shins.Add(r);
		}
		a.skinParts = skinParts.ToArray();
		a.lips = lips.ToArray();
		a.lipstick = lipstickMat;
		a.shins = shins.ToArray();

		// The long pagne dress (from the waist to below the knees)
		GameObject dress = Named(Part(p, PrimitiveType.Cylinder, waxMat, new Vector3(0, 0.66f, 0), new Vector3(0.44f, 0.34f, 0.36f)), "Pagne Dress");
		a.dress = dress;

		// The pagne outfit: a wax shirt with long sleeves, dark trousers, sandals
		List<Material> pag = new List<Material>();
		Material dark = Mat("Pagne Trousers", new Color(0.12f, 0.1f, 0.09f), 0.2f);
		foreach (Renderer r in looks.swap)
		{
			if (h.top.Contains(r) || h.forearms.Contains(r)) pag.Add(waxMat);
			else if (h.legs.Contains(r)) pag.Add(dark);
			else pag.Add(sandalMat);
		}
		looks.pagneMats = pag.ToArray();
		looks.pagneParts = new GameObject[0];
	}

	// The hat and the cap of the you in the car (so your hair can take their place)
	static void NameSeatedHats(List<GameObject> sap, List<GameObject> str)
	{
		sap[3].name = "Hat Brim";
		sap[4].name = "Hat";
		sap[5].name = "Hat Band";
		str[3].name = "Cap";
		str[4].name = "Cap Peak";
	}

	// The same look on the you sitting in the car
	static void SeatedLookParts(GameObject you, PlayerLooks looks, Renderer head, List<Renderer> bareArms, float x)
	{
		Appearance a = you.AddComponent<Appearance>();
		List<Renderer> skinParts = new List<Renderer> { head };
		skinParts.AddRange(bareArms);
		a.skinParts = skinParts.ToArray();
		GameObject shortHair = Part(you, PrimitiveType.Sphere, hair, new Vector3(x, 1.7f, -0.345f), new Vector3(0.25f, 0.15f, 0.27f));
		GameObject afro = Part(you, PrimitiveType.Sphere, hair, new Vector3(x, 1.72f, -0.35f), new Vector3(0.36f, 0.31f, 0.36f));
		GameObject braids = Part(you, PrimitiveType.Sphere, hair, new Vector3(x, 1.69f, -0.36f), new Vector3(0.27f, 0.22f, 0.32f));
		GameObject wrap = Part(you, PrimitiveType.Sphere, wrapMat, new Vector3(x, 1.75f, -0.34f), new Vector3(0.28f, 0.22f, 0.3f));
		a.hairStyles = new[] { shortHair, afro, braids, wrap, null };
		Material gold = Mat("Gold", new Color(1f, 0.78f, 0.2f), 0.9f);
		a.womanOnly = new[] { Part(you, PrimitiveType.Sphere, gold, new Vector3(x - 0.13f, 1.6f, -0.33f), Vector3.one * 0.035f), Part(you, PrimitiveType.Sphere, gold, new Vector3(x + 0.13f, 1.6f, -0.33f), Vector3.one * 0.035f) };
		List<GameObject> hats = new List<GameObject>();
		foreach (GameObject g in looks.sapeurParts) if (g.name.StartsWith("Hat")) hats.Add(g);
		foreach (GameObject g in looks.streetParts) if (g.name.StartsWith("Cap")) hats.Add(g);
		a.hats = hats.ToArray();
		List<GameObject> pag = new List<GameObject>();
		pag.Add(Part(you, PrimitiveType.Capsule, waxMat, new Vector3(x, 1.42f, -0.35f), new Vector3(0.45f, 0.3f, 0.31f)));
		foreach (float ax in new[] { -0.62f, -0.28f })
			pag.Add(Part(you, PrimitiveType.Cube, waxMat, new Vector3(ax, 1.42f, -0.05f), new Vector3(0.1f, 0.1f, 0.45f)));
		looks.pagneParts = pag.ToArray();
	}

	// ---------- Emoji pins over the places ----------
	static Texture2D PinIcon(string name)
	{
		string path = "Assets/Textures/Pins/" + name + ".png";
		TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
		if (imp != null && (!imp.alphaIsTransparency || imp.wrapMode != TextureWrapMode.Clamp))
		{
			imp.alphaIsTransparency = true;
			imp.wrapMode = TextureWrapMode.Clamp;
			imp.mipmapEnabled = true;
			imp.SaveAndReimport();
		}
		return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
	}

	// The white pin: a round head with a point at the bottom, and a soft gray edge
	static Texture2D PinDiscTexture()
	{
		const int w = 128, hgt = 160;
		Texture2D t = new Texture2D(w, hgt, TextureFormat.RGBA32, true);
		t.wrapMode = TextureWrapMode.Clamp;
		Vector2 c = new Vector2(64, 96);
		for (int y = 0; y < hgt; y++)
			for (int x = 0; x < w; x++)
			{
				float d = Vector2.Distance(new Vector2(x, y), c);
				// the point: a triangle from the circle down to (64, 4)
				float half = Mathf.Lerp(0f, 34f, Mathf.InverseLerp(4f, 60f, y));
				bool point = y >= 4 && y <= 70 && Mathf.Abs(x - 64) <= half;
				float edge = Mathf.Min(d - 58f, point ? -3f : 99f);
				float alpha = Mathf.Clamp01(1f - (edge + 2f) / 3f);
				Color col = Color.white;
				if (d > 53f && d <= 61f && !(point && y < 50)) col = new Color(0.82f, 0.85f, 0.9f);
				col.a = alpha;
				t.SetPixel(x, y, col);
			}
		t.Apply();
		return t;
	}

	static Material PinMaterial(string name, Texture2D tex, int queue)
	{
		Material m = new Material(Shader.Find("Unlit/Transparent"));
		m.mainTexture = tex;
		m.renderQueue = queue;   // the emoji is drawn after (on top of) the white pin
		return SaveMat(m, name);
	}

	static void MakePins(GameObject gameGo, List<Place> places)
	{
		PlacePins pins = gameGo.AddComponent<PlacePins>();
		Transform parent = new GameObject("Place Pins").transform;
		parent.gameObject.layer = PinLayer;
		Material disc = PinMaterial("Pin Disc", SaveTexture(PinDiscTexture(), "Assets/Textures/PinDisc.asset"), 3100);
		List<PlacePins.Pin> list = new List<PlacePins.Pin>();

		System.Func<string, Place> place = n => places.Find(pl => pl.placeName == n);
		System.Action<string, string, string, Vector3, float, Vector3> add = (name, icon, info, at, height, goTo) =>
		{
			Texture2D tex = PinIcon(icon);
			GameObject root = new GameObject("Pin - " + name);
			root.layer = PinLayer;
			root.transform.SetParent(parent, false);
			root.transform.position = new Vector3(at.x, height, at.z);
			GameObject d = Named(Part(root, PrimitiveType.Quad, disc, new Vector3(0, 0.625f, 0), new Vector3(1f, 1.25f, 1f)), "Pin");
			d.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			GameObject ic = Named(Part(root, PrimitiveType.Quad, PinMaterial("Pin " + icon, tex, 3101), new Vector3(0, 0.75f, -0.02f), Vector3.one * 0.6f), "Emoji");
			ic.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			list.Add(new PlacePins.Pin { name = name, info = info, root = root.transform, icon = tex, goTo = new Vector3(goTo.x, 0, goTo.z) });
		};
		System.Action<string, string, string, float> addPlace = (name, icon, info, height) =>
		{
			Place pl = place(name);
			if (pl == null) { Debug.LogWarning("TOSAKANA-BUILD no place " + name); return; }
			add(name, icon, info, pl.transform.position, height, pl.markerPosition);
		};

		// Famous places
		Place plaza = place("Place du 30 Juin");
		add("Place du 30 Juin", "flag_drc", "The big plaza with the giant DRC flag", plaza.transform.position + new Vector3(-10f, 0, -8f), 24f, plaza.markerPosition);
		FightClub ring = gameGo.GetComponent<FightClub>();
		if (ring != null)
			add("Ring ya Kin", "boxing", "Fight for money: $400 up to $1,500", ring.ringCenter, 13f, ring.ringCenter + new Vector3(0, 0, -11f));
		addPlace("Grand Marché", "market", "Fruits, cassava, fish and wax cloth", 15f);
		addPlace("Stade des Martyrs", "stadium", "The home of the Leopards", 33f);
		addPlace("Port de Ngobila", "ferry", "Boats and pirogues on the Fleuve Congo", 13f);
		Place airport = place("Aéroport de N'djili");
		if (airport != null)
			add("Aéroport de N'djili", "plane", "Planes you can fly  ·  press E next to one", new Vector3(850f, 0, 126f), 30f, airport.markerPosition);
		Kuluna k = gameGo.GetComponent<Kuluna>();
		if (k != null && k.spots != null)
			for (int i = 0; i < k.spots.Length; i++)
				add("Kuluna corner " + (i + 1), "warning", "A gang hangs out here  ·  beat them all for $300", k.spots[i], 10f, k.spots[i] + new Vector3(0, 0, 9f));

		// The communes
		string[][] communes =
		{
			new[] { "Gombe", "office", "Towers, banks and the big boulevard" },
			new[] { "Matonge", "sax", "Rumba and ndombolo all night" },
			new[] { "Lemba", "graduate", "Students on their way to the university" },
			new[] { "Ngiri-Ngiri", "stew", "Pondu, fufu and grilled fish" },
			new[] { "Bandal", "barber", "Barbers, salons and street style" },
			new[] { "Bumbu", "houses", "Busy streets and big families" },
			new[] { "Selembao", "church", "Churches and Sunday choirs" },
			new[] { "Mont-Ngafula", "mountain", "The green hills of Kinshasa" },
			new[] { "Kintambo", "tree", "Big mango trees in the west" },
			new[] { "Limete", "factory", "Factories along the boulevard" },
			new[] { "Kalamu", "hospital", "Clinics, schools and quiet streets" },
			new[] { "Lingwala", "radio", "Radio and TV of the country" },
			new[] { "Matete", "microphone", "Music, football and street life" },
			new[] { "Masina", "bus", "Buses on the road to the airport" },
			new[] { "N'djili", "mosque", "Markets, mosques and churches" },
			new[] { "Kimbanseke", "house", "One of the biggest communes of Kin" },
			new[] { "Kingasani", "palm", "Palm trees and quiet roads" },
		};
		foreach (string[] c in communes)
			addPlace(c[0], c[1], c[2], 21f);

		pins.pins = list.ToArray();
		SetLayer(parent.gameObject, PinLayer);
	}

	// ---------- Billboards ----------
	static Texture2D GradientTexture(Color a, Color b, Color c)
	{
		const int w = 64, hgt = 32;
		Texture2D t = new Texture2D(w, hgt, TextureFormat.RGBA32, true);
		t.wrapMode = TextureWrapMode.Clamp;
		for (int y = 0; y < hgt; y++)
			for (int x = 0; x < w; x++)
			{
				float u = x / (w - 1f), v = y / (hgt - 1f);
				Color col = Color.Lerp(Color.Lerp(a, b, u), c, v * 0.35f);
				t.SetPixel(x, y, col);
			}
		t.Apply();
		return t;
	}

	static void Billboards(GameObject gameGo)
	{
		Transform parent = new GameObject("Billboards").transform;
		parent.SetParent(city);
		Color[][] grads =
		{
			new[] { new Color(0.95f, 0.2f, 0.55f), new Color(0.35f, 0.25f, 0.95f), new Color(0.2f, 0.1f, 0.4f) },
			new[] { new Color(0.85f, 0.1f, 0.15f), new Color(1f, 0.6f, 0.1f), new Color(0.3f, 0.05f, 0.05f) },
			new[] { new Color(0.1f, 0.65f, 0.45f), new Color(0.15f, 0.45f, 0.95f), new Color(0.05f, 0.2f, 0.3f) },
			new[] { new Color(0.0f, 0.5f, 1f), new Color(1f, 0.82f, 0.1f), new Color(0.0f, 0.2f, 0.5f) },
		};
		Material[] looks = new Material[grads.Length];
		for (int i = 0; i < grads.Length; i++)
		{
			Material m = new Material(Shader.Find("Unlit/Texture"));
			m.mainTexture = SaveTexture(GradientTexture(grads[i][0], grads[i][1], grads[i][2]), "Assets/Textures/Billboard" + i + ".asset");
			looks[i] = SaveMat(m, "Billboard Screen " + i);
		}
		Material frame = Mat("Billboard Frame", new Color(0.12f, 0.13f, 0.16f), 0.4f);
		Material tag = Unlit("Billboard Tag", Color.white);

		// Where they stand and which way they look (yaw 0 = read from the south)
		Vector4[] spots =
		{
			new Vector4(600, 0, 46, 0), new Vector4(690, 0, 12, 180),           // the airport road
			new Vector4(-110, 0, -224, 180), new Vector4(120, 0, -224, 180), new Vector4(340, 0, -224, 180),   // south, facing the city
			new Vector4(-224, 0, -60, -90), new Vector4(-224, 0, 90, -90),       // west, facing the city
			new Vector4(170, 0, 156.5f, 0), new Vector4(420, 0, 156.5f, 0),      // on the river bank
		};
		BillboardAds ads = gameGo.AddComponent<BillboardAds>();
		List<Text> titles = new List<Text>(), lines = new List<Text>();
		List<Renderer> screens = new List<Renderer>();
		foreach (Vector4 s in spots)
		{
			Transform b = new GameObject("Billboard").transform;
			b.SetParent(parent);
			b.position = new Vector3(s.x, 0, s.z);
			b.rotation = Quaternion.Euler(0, s.w, 0);
			foreach (float px in new[] { -5f, 5f })
			{
				GameObject post = Shape(b, PrimitiveType.Cylinder, "Post", darkMetal, Vector3.zero, new Vector3(0.6f, 3f, 0.6f), Vector3.zero, true);
				post.transform.localPosition = new Vector3(px, 3f, 0.3f);
			}
			GameObject f = Shape(b, PrimitiveType.Cube, "Frame", frame, Vector3.zero, new Vector3(16.8f, 8.8f, 0.6f), Vector3.zero, false);
			f.transform.localPosition = new Vector3(0, 9.9f, 0);
			f.transform.localRotation = Quaternion.identity;
			GameObject screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
			screen.name = "Screen";
			Object.DestroyImmediate(screen.GetComponent<Collider>());
			screen.transform.SetParent(b, false);
			screen.transform.localPosition = new Vector3(0, 9.9f, -0.31f);
			screen.transform.localScale = new Vector3(16f, 8f, 1f);
			Renderer sr = screen.GetComponent<Renderer>();
			sr.sharedMaterial = looks[0];
			sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			screens.Add(sr);
			titles.Add(WorldText(b, "TOSAKANA", new Vector3(0, 11.2f, -0.34f), Quaternion.identity, 15f, 3.2f, 210, Color.white));
			lines.Add(WorldText(b, "", new Vector3(0, 8.6f, -0.34f), Quaternion.identity, 15f, 1.6f, 78, new Color(1f, 1f, 1f, 0.95f)));
			GameObject t = Shape(b, PrimitiveType.Cube, "Ad Tag", tag, Vector3.zero, new Vector3(1.2f, 0.6f, 0.05f), Vector3.zero, false);
			t.transform.localPosition = new Vector3(7.2f, 13.6f, -0.36f);
			t.transform.localRotation = Quaternion.identity;
			WorldText(b, "AD", new Vector3(7.2f, 13.6f, -0.4f), Quaternion.identity, 1.2f, 0.6f, 44, new Color(0.15f, 0.15f, 0.2f));
			WorldText(b, "TOSAKANA BOARD", new Vector3(0, 6.15f, -0.34f), Quaternion.identity, 8f, 0.6f, 40, new Color(1f, 1f, 1f, 0.75f));
		}
		ads.titles = titles.ToArray();
		ads.lines = lines.ToArray();
		ads.screens = screens.ToArray();
		ads.looks = looks;

		// The name of the river, written big on the water (you see it from the city view)
		Transform river = new GameObject("River Name").transform;
		river.SetParent(city);
		WorldText(river, "F L E U V E   C O N G O", new Vector3(190f, 0.2f, 232f), Quaternion.Euler(90f, 0, 0), 420f, 40f, 300, new Color(1f, 1f, 1f, 0.75f), 0.1f).name = "Fleuve Congo Text";
	}

	// ---------- The "Your look" screen ----------
	static Button MakeButton(Transform parent, string name, string text, Vector2 anchor, Vector2 pos, Vector2 size, Color color, int fontSize, Sprite sprite)
	{
		RectTransform rt = Rect(parent, name, anchor, new Vector2(0.5f, 0.5f), pos, size, color, sprite);
		Image img = rt.GetComponent<Image>();
		img.raycastTarget = true;
		if (sprite != null && sprite.name == "UISprite") img.type = Image.Type.Sliced;
		Button b = rt.gameObject.AddComponent<Button>();
		b.targetGraphic = img;
		if (!string.IsNullOrEmpty(text))
		{
			Text t = Label(rt, "Text", text, fontSize, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size, Color.white, FontStyle.Bold);
			Object.DestroyImmediate(t.GetComponent<Outline>());
		}
		return b;
	}

	static void MakeLookScreen(TosakanaGame game, Transform canvas, Sprite knob, Color gold)
	{
		Sprite round = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
		RectTransform title = Stretch(new GameObject("Title Panel", typeof(RectTransform)), canvas);
		game.titlePanel = title.gameObject;
		LookScreen screen = game.gameObject.AddComponent<LookScreen>();

		// Left: the name of the game
		RectTransform left = Rect(title, "Left Side", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(640, 1080), new Color(0.05f, 0.03f, 0.06f, 0.55f), null);
		Text logo = Label(left, "Logo", "TOSAKANA", 112, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(56, -150), new Vector2(620, 130), gold, FontStyle.Bold);
		Outline o = logo.GetComponent<Outline>();
		o.effectColor = new Color(0.8f, 0.05f, 0.05f, 1f);
		o.effectDistance = new Vector2(4, -4);
		Color[] stripes = { new Color(0f, 0.5f, 1f), gold, new Color(0.85f, 0.1f, 0.1f), new Color(0f, 0.5f, 1f) };
		for (int i = 0; i < 4; i++)
			Rect(left, "Stripe", new Vector2(0, 1), new Vector2(0, 1), new Vector2(60 + i * 128, -282), new Vector2(124, 10), stripes[i], null);
		Label(left, "Subtitle", "Kinshasa Streets", 46, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(58, -300), new Vector2(600, 60), Color.white, FontStyle.Bold);
		Label(left, "Kin Line", "KIN EZALI MBOKA NA YO", 24, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(60, -380), new Vector2(600, 32), gold, FontStyle.Bold);
		Label(left, "Tagline", "Kinshasa is waiting.\nMake your name\nin the streets.", 52, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(58, -420), new Vector2(600, 200), Color.white, FontStyle.Bold);
		Label(left, "Lingala", "\"Tosakana\" means \"let's play\" in Lingala", 22, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(60, -620), new Vector2(600, 30), new Color(1f, 0.95f, 0.8f), FontStyle.Italic);
		Label(left, "Controls", "W A S D walk / drive  ·  Shift run  ·  E car  ·  C city view\n" +
			"Click / R punch  ·  G kick  ·  B block  ·  X dodge  ·  Q pistol\n" +
			"T talk  ·  O clothes  ·  N radio  ·  Tab map  ·  M mission\n" +
			"Drag your character to turn them around", 19, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(0, 0), new Vector2(60, 70), new Vector2(580, 120), new Color(1f, 1f, 1f, 0.85f), FontStyle.Normal);
		Label(title, "Drag Hint", "↔  drag to turn", 22, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-120, 60), new Vector2(400, 30), new Color(1f, 1f, 1f, 0.8f), FontStyle.Bold);

		// Right: your look
		RectTransform panel = Rect(title, "Look Panel", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-40, 0), new Vector2(520, 960), new Color(0.07f, 0.05f, 0.08f, 0.88f), round);
		panel.GetComponent<Image>().type = Image.Type.Sliced;
		panel.GetComponent<Image>().raycastTarget = true;
		Label(panel, "Start", "START WITH YOU", 18, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(34, -30), new Vector2(300, 26), gold, FontStyle.Bold);
		Label(panel, "Your Look", "Your look", 44, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(32, -58), new Vector2(300, 56), Color.white, FontStyle.Bold);
		Color normal = new Color(1f, 1f, 1f, 0.12f);
		screen.surpriseButton = MakeButton(panel, "Surprise Me", "Surprise me ↗", new Vector2(1, 1), new Vector2(-110, -86), new Vector2(180, 46), normal, 20, round);

		float y = -170;
		Label(panel, "Body Label", "Body", 22, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(34, y), new Vector2(300, 30), new Color(1f, 1f, 1f, 0.7f), FontStyle.Bold);
		screen.manButton = MakeButton(panel, "Man", "Man", new Vector2(0, 1), new Vector2(110, y - 50), new Vector2(150, 50), normal, 22, round);
		screen.womanButton = MakeButton(panel, "Woman", "Woman", new Vector2(0, 1), new Vector2(275, y - 50), new Vector2(150, 50), normal, 22, round);

		y -= 120;
		Label(panel, "Skin Label", "Skin", 22, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(34, y), new Vector2(300, 30), new Color(1f, 1f, 1f, 0.7f), FontStyle.Bold);
		List<Button> skins = new List<Button>();
		for (int i = 0; i < Appearance.SkinColors.Length; i++)
		{
			Button b = MakeButton(panel, "Skin " + (i + 1), "", new Vector2(0, 1), new Vector2(64 + i * 72, y - 52), new Vector2(54, 54), Appearance.SkinColors[i], 20, knob);
			Rect(b.transform, "Ring", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -38), new Vector2(40, 7), gold, null);
			skins.Add(b);
		}
		screen.skinButtons = skins.ToArray();

		y -= 130;
		Label(panel, "Hair Label", "Hair", 22, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(34, y), new Vector2(300, 30), new Color(1f, 1f, 1f, 0.7f), FontStyle.Bold);
		List<Button> hairs = new List<Button>();
		for (int i = 0; i < Appearance.HairNames.Length; i++)
		{
			int row = i / 3, col = i % 3;
			hairs.Add(MakeButton(panel, "Hair " + Appearance.HairNames[i], Appearance.HairNames[i], new Vector2(0, 1), new Vector2(105 + col * 155, y - 50 - row * 60), new Vector2(145, 50), normal, 20, round));
		}
		screen.hairButtons = hairs.ToArray();

		y -= 190;
		Label(panel, "Clothes Label", "Clothes", 22, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(34, y), new Vector2(300, 30), new Color(1f, 1f, 1f, 0.7f), FontStyle.Bold);
		string[] outfitNames = { "Sapeur suit", "Street", "Pagne" };
		List<Button> outfits = new List<Button>();
		for (int i = 0; i < outfitNames.Length; i++)
			outfits.Add(MakeButton(panel, "Outfit " + PlayerLooks.OutfitNames[i], outfitNames[i], new Vector2(0, 1), new Vector2(105 + i * 155, y - 50), new Vector2(145, 50), normal, 20, round));
		screen.outfitButtons = outfits.ToArray();

		screen.summary = Label(panel, "Summary", "", 20, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 175), new Vector2(480, 30), new Color(1f, 1f, 1f, 0.75f), FontStyle.Italic);
		screen.enterButton = MakeButton(panel, "Enter Kinshasa", "ENTER KINSHASA", new Vector2(0.5f, 0), new Vector2(0, 110), new Vector2(450, 74), gold, 32, round);
		screen.enterButton.GetComponentInChildren<Text>().color = new Color(0.12f, 0.08f, 0.02f);
		game.pressEnterText = Label(panel, "Press Enter", "or press ENTER", 20, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 52), new Vector2(400, 28), Color.white, FontStyle.Bold);
		Label(panel, "Made By", "Made by " + game.author, 18, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 20), new Vector2(400, 26), new Color(1f, 0.95f, 0.75f), FontStyle.Italic);

		// The round stage under your feet
		GameObject stage = new GameObject("Look Stage");
		stage.transform.position = PlayerStart;
		Shape(stage.transform, PrimitiveType.Cylinder, "Stage Ring", Mat("Stage Gold", new Color(0.85f, 0.65f, 0.2f), 0.6f), PlayerStart + Vector3.up * 0.02f, new Vector3(1.9f, 0.02f, 1.9f), Vector3.zero, false);
		Shape(stage.transform, PrimitiveType.Cylinder, "Stage", Mat("Stage Top", new Color(0.2f, 0.12f, 0.08f), 0.5f), PlayerStart + Vector3.up * 0.035f, new Vector3(1.7f, 0.02f, 1.7f), Vector3.zero, false);
		screen.stage = stage;
	}

	// ---------- The city view (C) ----------
	static void MakeCityViewUI(TosakanaGame game, Transform canvas, Sprite knob)
	{
		Sprite round = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
		CityView view = game.gameObject.AddComponent<CityView>();
		RectTransform panel = Stretch(new GameObject("City View", typeof(RectTransform)), canvas);
		view.panel = panel.gameObject;
		view.font = font;
		RectTransform labels = Stretch(new GameObject("Pin Labels", typeof(RectTransform)), panel);
		view.labelLayer = labels;
		Color gold = new Color(1f, 0.84f, 0.1f);

		RectTransform top = Rect(panel, "Top Bar", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(760, 64), new Color(1f, 1f, 1f, 0.95f), round);
		top.GetComponent<Image>().type = Image.Type.Sliced;
		Text name = Label(top, "City Name", "KINSHASA", 36, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(28, 0), new Vector2(300, 50), new Color(0.1f, 0.12f, 0.2f), FontStyle.Bold);
		Object.DestroyImmediate(name.GetComponent<Outline>());
		Text sub = Label(top, "City Sub", "● Kin la belle  ·  click a pin to go there", 21, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(250, 0), new Vector2(500, 40), new Color(0.1f, 0.5f, 0.3f), FontStyle.Bold);
		Object.DestroyImmediate(sub.GetComponent<Outline>());
		Label(panel, "City Help", "Drag or W A S D = move   ·   Mouse wheel = zoom   ·   Click a pin   ·   C or Esc = back to the street", 22,
			TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(1600, 32), Color.white, FontStyle.Bold);

		// The card (bottom middle) when you click a pin
		RectTransform card = Rect(panel, "Place Card", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 60), new Vector2(620, 210), new Color(1f, 1f, 1f, 0.97f), round);
		card.GetComponent<Image>().type = Image.Type.Sliced;
		card.GetComponent<Image>().raycastTarget = true;
		view.card = card.gameObject;
		GameObject iconGo = new GameObject("Card Icon", typeof(RectTransform), typeof(RawImage));
		RectTransform irt = (RectTransform)iconGo.transform;
		irt.SetParent(card, false);
		irt.anchorMin = irt.anchorMax = new Vector2(0, 1);
		irt.pivot = new Vector2(0, 1);
		irt.anchoredPosition = new Vector2(28, -26);
		irt.sizeDelta = new Vector2(84, 84);
		view.cardIcon = iconGo.GetComponent<RawImage>();
		view.cardIcon.raycastTarget = false;
		view.cardTitle = Label(card, "Card Title", "", 34, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(130, -28), new Vector2(460, 44), new Color(0.1f, 0.12f, 0.2f), FontStyle.Bold);
		Object.DestroyImmediate(view.cardTitle.GetComponent<Outline>());
		view.cardInfo = Label(card, "Card Info", "", 22, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(130, -76), new Vector2(460, 34), new Color(0.3f, 0.32f, 0.4f), FontStyle.Normal);
		Object.DestroyImmediate(view.cardInfo.GetComponent<Outline>());
		view.goButton = MakeButton(card, "Go There", "Go there", new Vector2(0, 0), new Vector2(170, 52), new Vector2(280, 64), new Color(0.1f, 0.55f, 0.32f), 26, round);
		view.waypointButton = MakeButton(card, "Waypoint", "Waypoint", new Vector2(0, 0), new Vector2(395, 52), new Vector2(150, 64), new Color(0.55f, 0.3f, 0.85f), 22, round);
		view.closeButton = MakeButton(card, "Close", "✕", new Vector2(1, 1), new Vector2(-34, -34), new Vector2(44, 44), new Color(0.85f, 0.86f, 0.9f), 22, round);
		view.closeButton.GetComponentInChildren<Text>().color = new Color(0.2f, 0.2f, 0.3f);
		card.gameObject.SetActive(false);
		panel.gameObject.SetActive(false);
	}
}
