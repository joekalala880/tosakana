using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Version 17: puts the MetaHumans (Joel, Nzola) into Kinshasa.
//  - You: Joel or Nzola (your "Your look" choice: man / woman, skin, hair, clothes colors)
//  - The story people (Ya Kasongo, Mama Nzola, Bozi, Mpiana, the thief...) always get a MetaHuman with their own look
//  - The crowd: the people nearest to the camera wear a MetaHuman from a small pool; farther away the simple people
//    stay (that is the crowd's level of detail). Each person keeps their own look: face shape, height, build, skin,
//    clothes colors, hair, walking style.
//  - The car: you step to the door and sit down at the wheel (and the other way when you get out); you stay visible
//    driving.
// The game's own scripts don't change: they pose the Body component, and Body hands the poses to the MetaHuman.
[DefaultExecutionOrder(-50)]
public class MetaHumanCast : MonoBehaviour
{
	public static MetaHumanCast Instance { get; private set; }
	public static bool Disabled;           // (the checks can switch it off)
	public MetaHumanLibrary lib;
	public int poolMen = 7, poolWomen = 6;
	public float range = 45f;              // closer than this: a MetaHuman; farther: the simple person
	public float faceRange = 14f;          // facial animation only this close
	public float fullRange = 6f;           // V20: farther than this the light far body (MetaHumanFar) is drawn: same shape, clothes and steps
	public static bool NoFar = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-noFarBodies") >= 0;   // (to compare)
	MetaHumanFar farLib;
	// The people you can see come first. (Counted by distance alone, the vendors behind you had all the detailed bodies near a
	// market, and a woman right in front of you had no face.) Very close people count from all sides: you turn round quickly.
	public static bool ViewFirst = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-castNearestOnly") < 0;   // (-castNearestOnly: the old rule, for speed comparisons)
	// Someone in view keeps their detailed body until another person is this much nearer (m): fewer changes while you watch.
	public static float Stay = 3f;
	public bool HasFarBody(Body b) { Info i; return b != null && infos.TryGetValue(b, out i) && i.slot != null && i.slot.isLight; }   // (for the tests)
	public int Swaps { get; private set; }   // how often a person got a detailed body (for the tests)
	public static bool InView(Transform cam, float halfAngle, Vector3 at, float more)
	{
		Vector3 to = at + Vector3.up - cam.position; to = Vector3.ProjectOnPlane(to, cam.up);
		return Vector3.Angle(Vector3.ProjectOnPlane(cam.forward, cam.up), to) < halfAngle + more;
	}
	public static float HalfWidth(Camera c) { return Mathf.Atan(Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad) * c.aspect) * Mathf.Rad2Deg; }

	class Look
	{
		public bool woman; public int hair;        // 0 = own hair, 1 = the other hair style, 2 = none
		public Color skin = Color.white, top = Color.white, legs = new Color(0.12f, 0.13f, 0.17f);
		public Vector3 scale = Vector3.one; public float nose = 1f, headSize = 1f;
		public float step = 1f, arm = 1f, lean, bounce = 1f, sway = 1f, tempo = 1f;
		public Color? pagne, scarf; public List<Renderer> load; public int print;   // the wax print skirt, the head scarf, the basin and its goods
		public bool ownClothes;   // wear the outfit as designed (you: Joel's hoodie, jeans and sneakers; Nzola's techwear)
	}
	class Info { public Renderer[] simple; public float foot; public Look look; public Slot slot; public bool cast; public float seen; public Vector3 at, vel; public float atT = -9f; }
	class Slot
	{
		public SkinnedMeshRenderer[] skins; public int shownAt; public bool redo; public MetaHumanWear.Set wear; public GameObject go; public MetaHumanMotion mo; public bool woman; public Body owner; public Info info;
		public float groundY; public bool grounded; public int groundFrame;   // V20: where the feet really stand
		public Renderer body, face, outfit; public int shirt = -1, trousers = -1;
		public List<KeyValuePair<Renderer, int>> tops = new List<KeyValuePair<Renderer, int>>(), bottoms = new List<KeyValuePair<Renderer, int>>();
		public List<GameObject> ownHair = new List<GameObject>(), otherHair = new List<GameObject>();
		public List<Renderer> hairR = new List<Renderer>();
		public SkinnedMeshRenderer light; public List<Renderer> full = new List<Renderer>(); public bool isLight;   // V20: the far body
		public Transform nose, head; public Vector3 noseS, headS; public float hips = 1f;
	}

	readonly Dictionary<Body, Info> infos = new Dictionary<Body, Info>();
	readonly List<Slot> slots = new List<Slot>();
	MaterialPropertyBlock mpb;
	Slot player; Body playerBody; Info playerInfo; LookChoice playerLook; float nextAssign, nextPlayerScan;
	public int Active { get; private set; }
	public int PoolSize { get { return slots.Count; } }

	// the car: getting in / out
	Transform seatCar; float carT = -1f; bool entering; Vector3 doorPos; Quaternion doorRot;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	static void Boot() { SceneManager.sceneLoaded += (s, m) => TryStart(); TryStart(); }

	public static void TryStart()
	{
		if (Instance != null || Disabled || !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("TOSAKANA_NO_MH"))) return;
		if (FindObjectOfType<BenchmarkPlay>() == null) return;
		MetaHumanLibrary l = Resources.Load<MetaHumanLibrary>("MetaHumanLibrary");
		if (l == null || l.man == null || l.woman == null) return;
		GameObject go = new GameObject("MetaHuman Cast");
		MetaHumanCast c = go.AddComponent<MetaHumanCast>();
		c.lib = l;
	}

	void Awake() { Instance = this; mpb = new MaterialPropertyBlock(); }
	void OnDestroy() { if (Instance == this) Instance = null; }

	void Start()
	{
		for (int i = 0; i < poolMen; i++) slots.Add(MakeSlot(false, false));
		for (int i = 0; i < poolWomen; i++) slots.Add(MakeSlot(true, false));
		BenchmarkPlay play = BenchmarkPlay.Instance != null ? BenchmarkPlay.Instance : FindObjectOfType<BenchmarkPlay>();
		if (play != null && play.player != null) playerBody = play.player.GetComponent<Body>();
		SetUpPlayer();
	}

	// ---------- the pool ----------
	Slot MakeSlot(bool woman, bool isPlayer)
	{
		GameObject go = Instantiate(woman ? lib.woman : lib.man, transform);
		go.name = (isPlayer ? "You (" : "Person (") + (woman ? "Nzola" : "Joel") + ")";
		Slot s = new Slot { go = go, woman = woman, mo = go.GetComponent<MetaHumanMotion>() }; s.mo.woman = woman;
		s.mo.Init();
		foreach (SkinnedMeshRenderer r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
		{
			r.materials = r.materials;   // this person's own copies (the textures stay shared), so skin and clothes can be tinted
			r.updateWhenOffscreen = false;
			r.quality = isPlayer ? SkinQuality.Bone4 : SkinQuality.Bone2;
			if (r.name == "Body") s.body = r;
			else if (r.name == "Face") s.face = r;
			else if (r.name.StartsWith("Outfit"))
			{
				// the clothes: tops and trousers can be recolored per person (shoes keep their color)
				s.outfit = r;
				Material[] m = r.sharedMaterials;
				for (int i = 0; i < m.Length; i++)
				{
					if (m[i] == null) continue;
					if (m[i].name.Contains("Top") || m[i].name.Contains("Shirt")) s.tops.Add(new KeyValuePair<Renderer, int>(r, i));
					else if (m[i].name.Contains("Bottom") || m[i].name.Contains("Trousers")) s.bottoms.Add(new KeyValuePair<Renderer, int>(r, i));
				}
				// (older setups saved the materials without their names: the shirt is the light piece, the trousers the dark one)
				if (s.tops.Count == 0 && s.bottoms.Count == 0 && m.Length == 2 && m[0] != null && m[1] != null)
				{
					bool firstLight = m[0].GetColor("_BaseColor").grayscale > m[1].GetColor("_BaseColor").grayscale;
					s.tops.Add(new KeyValuePair<Renderer, int>(r, firstLight ? 0 : 1));
					s.bottoms.Add(new KeyValuePair<Renderer, int>(r, firstLight ? 1 : 0));
				}
			}
		}
		foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
		{
			if (t.name == "head" && s.head == null) s.head = t;
			if (t.name == "FACIAL_C_Nose") s.nose = t;
			if (t.name == "pelvis") s.hips = t.position.y - go.transform.position.y;
		}
		if (s.head != null)
		{
			s.headS = s.head.localScale;
			foreach (Transform c in s.head) if (c.name == "Hair") s.ownHair.Add(c.gameObject);
			// the other person's hair style, fitted on this head (MetaHumans share one head shape and skeleton)
			Transform otherHead = null;
			foreach (Transform t in (woman ? lib.man : lib.woman).GetComponentsInChildren<Transform>(true)) if (t.name == "head") { otherHead = t; break; }
			if (otherHead != null)
				foreach (Transform c in otherHead)
					if (c.name == "Hair")
					{
						GameObject h = Instantiate(c.gameObject, s.head);
						h.transform.localPosition = c.localPosition; h.transform.localRotation = c.localRotation; h.transform.localScale = c.localScale;
						h.name = "Hair"; h.SetActive(false);
						s.otherHair.Add(h);
					}
			foreach (GameObject h in s.ownHair) s.hairR.AddRange(h.GetComponentsInChildren<Renderer>(true));
			foreach (GameObject h in s.otherHair) s.hairR.AddRange(h.GetComponentsInChildren<Renderer>(true));
		}
		if (s.nose != null) s.noseS = s.nose.localScale;
		PersonShader(go);
		if (!isPlayer) MakeLight(s);
		if (!isPlayer && s.bottoms.Count > 0) s.wear = MetaHumanWear.Make(go, s.bottoms[0].Key.sharedMaterials[s.bottoms[0].Value], s.head);
		s.skins = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
		go.SetActive(false);
		return s;
	}

	// V20: people's materials get the shader that takes the soft light from one place (PersonLit). -oldPeopleLight: as before, to compare
	static Shader person; static bool personAsked; static readonly Dictionary<Material, Material> personCopy = new Dictionary<Material, Material>();
	static Shader Person { get { if (!personAsked) { personAsked = true; person = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-oldPeopleLight") >= 0 ? null : Resources.Load<Shader>("PersonLit"); if (person != null && !person.isSupported) person = null; } return person; } }
	static void PersonShader(GameObject go)
	{
		if (Person == null) return;
		foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
		{
			Material[] m = r.sharedMaterials; bool own = r is SkinnedMeshRenderer;   // (skin and clothes are this person's own copies already; the hair is shared by everybody)
			for (int i = 0; i < m.Length; i++)
			{
				if (m[i] == null || m[i].shader.name != "Universal Render Pipeline/Lit") continue;
				Material c = m[i]; if (!own && !personCopy.TryGetValue(m[i], out c)) personCopy[m[i]] = c = new Material(m[i]);
				int queue = m[i].renderQueue; c.shader = Person; c.renderQueue = queue; m[i] = c;
			}
			r.sharedMaterials = m;
		}
	}

	// V20: the far body: one mesh on the same bones, with this person's own (tinted) materials
	void MakeLight(Slot s)
	{
		if (farLib == null && !NoFar) farLib = Resources.Load<MetaHumanFar>("MetaHumanFar");
		MetaHumanFar.Person p = farLib == null ? null : s.woman ? farLib.woman : farLib.man;
		if (p == null || p.mesh == null) return;
		Dictionary<string, Transform> by = new Dictionary<string, Transform>(); Dictionary<string, SkinnedMeshRenderer> parts = new Dictionary<string, SkinnedMeshRenderer>();
		foreach (Transform t in s.go.GetComponentsInChildren<Transform>(true)) if (!by.ContainsKey(t.name)) by[t.name] = t;
		foreach (SkinnedMeshRenderer r in s.go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) parts[r.name] = r;
		Transform[] bones = new Transform[p.bones.Length]; Material[] mats = new Material[p.part.Length];
		for (int i = 0; i < bones.Length; i++) if (!by.TryGetValue(p.bones[i], out bones[i])) return;
		for (int i = 0; i < mats.Length; i++) { SkinnedMeshRenderer r; if (!parts.TryGetValue(p.part[i], out r)) return; mats[i] = r.sharedMaterials[Mathf.Min(p.sub[i], r.sharedMaterials.Length - 1)]; }
		GameObject go = new GameObject("Far Body"); go.transform.SetParent(s.go.transform, false); go.layer = s.go.layer;
		s.light = go.AddComponent<SkinnedMeshRenderer>(); s.light.sharedMesh = p.mesh; s.light.bones = bones; s.light.sharedMaterials = mats;
		SkinnedMeshRenderer body = s.body as SkinnedMeshRenderer; s.light.rootBone = body.rootBone; s.light.localBounds = body.localBounds;
		s.light.quality = SkinQuality.Bone2; s.light.updateWhenOffscreen = false; s.light.enabled = false;
		s.full.AddRange(parts.Values);
	}

	void Light(Slot s, bool far)
	{
		if (s.light == null || s.isLight == far) return;
		s.isLight = far; s.light.enabled = far;
		foreach (Renderer r in s.full) r.enabled = !far;
	}

	void Wear(Slot s, Look l)
	{
		foreach (GameObject h in s.ownHair) h.SetActive(l.hair == 0);
		foreach (GameObject h in s.otherHair) h.SetActive(l.hair == 1);
		Tint(s.body, 0, l.skin);
		if (s.face != null) { Tint(s.face, 0, l.skin); Tint(s.face, 8, l.skin); }
		if (!l.ownClothes)
		{
			foreach (var kv in s.tops) Cloth(kv.Key, kv.Value, l.top);
			foreach (var kv in s.bottoms) Cloth(kv.Key, kv.Value, l.legs);
		}
		if (s.wear != null)
		{
			MetaHumanWear.Wear(s.wear, l.pagne, l.scarf, l.print, l.load); s.mo.level = s.wear.load.transform;
			foreach (var kv in s.bottoms) MetaHumanWear.Shown(kv.Key.sharedMaterials[kv.Value], !l.pagne.HasValue);   // (no trousers under the pagne)
			if (l.scarf.HasValue) { foreach (GameObject h in s.ownHair) h.SetActive(false); foreach (GameObject h in s.otherHair) h.SetActive(false); }
		}
		if (s.nose != null) s.nose.localScale = s.noseS * l.nose;
		if (s.head != null) s.head.localScale = s.headS * l.headSize;
		s.go.transform.localScale = l.scale;
		MetaHumanMotion m = s.mo;
		m.stepScale = l.step; m.armSwing = l.arm; m.lean = l.lean; m.bounce = l.bounce; m.sway = l.sway; m.tempo = l.tempo;
	}

	// clothes: a plain piece takes the color itself; a textured one (jeans) only a light tint, so the fabric still shows
	static void Cloth(Renderer r, int sub, Color c)
	{
		if (r == null) return;
		Material[] m = r.sharedMaterials;
		if (sub >= m.Length || m[sub] == null) return;
		bool textured = m[sub].HasProperty("_BaseMap") && m[sub].GetTexture("_BaseMap") != null;
		m[sub].SetColor("_BaseColor", textured ? Color.Lerp(Color.white, c, 0.35f) : c);
	}

	static void Tint(Renderer r, int sub, Color c)
	{
		if (r == null) return;
		Material[] m = r.sharedMaterials;   // (already this person's own copies)
		if (sub < m.Length && m[sub] != null) m[sub].SetColor("_BaseColor", c);
	}

	// ---------- who is who ----------
	Info Learn(Body b)
	{
		Info i;
		if (infos.TryGetValue(b, out i)) return i;
		i = new Info();
		List<Renderer> shown = new List<Renderer>(), rs = new List<Renderer>();
		foreach (Renderer r in b.GetComponentsInChildren<Renderer>(false))
		{
			if (!r.enabled) continue;
			shown.Add(r);
			// Version 19c: the fused crowd (V18) shows one mesh. Its bounds reach 0.5 m under the feet, so people stood knee-deep
			// in the sidewalk, and it has no "Shirt" or "Pants", so all wore the same white hoodie. Measure the real parts.
			if (!CrowdBaker.IsFused(b.gameObject, r, rs)) rs.Add(r);
		}
		float minY = float.MaxValue;
		foreach (Renderer r in rs) minY = Mathf.Min(minY, r.bounds.min.y);
		i.simple = shown.ToArray();
		bool upright = Vector3.Dot(b.transform.up, Vector3.up) > 0.8f;
		i.foot = upright && rs.Count > 0 ? Mathf.Clamp(b.transform.position.y - minY, -0.2f, 1.2f) : 0.25f;
		i.cast = b != playerBody && IsStory(b.name);
		i.look = LookFor(b, rs);
		infos[b] = i;
		return i;
	}

	static readonly string[] StoryNames = { "Kasongo", "Nzola", "Bozi", "Mpiana", "Thief", "Runner" };
	static bool IsStory(string n) { foreach (string s in StoryNames) if (n.Contains(s)) return true; return false; }

	// Back to the simple people everywhere (for comparing speed and memory)
	public void Shutdown()
	{
		foreach (Slot s in slots) Release(s);
		if (player != null && playerBody != null) { playerBody.mh = null; Hide(playerInfo, false); Destroy(player.go); player = null; }
		Disabled = true;
		Destroy(gameObject);
	}

	static Color ColorOf(Renderer r, MaterialPropertyBlock p)
	{
		r.GetPropertyBlock(p);
		if (!p.isEmpty && p.HasColor("_BaseColor")) return p.GetColor("_BaseColor");
		return r.sharedMaterial != null && r.sharedMaterial.HasProperty("_BaseColor") ? r.sharedMaterial.GetColor("_BaseColor") : Color.gray;
	}

	// skin color of the simple person -> a tint on the MetaHuman's skin texture (1 = the texture as it is)
	static Color SkinTint(Color simple)
	{
		float luma = simple.r * 0.3f + simple.g * 0.59f + simple.b * 0.11f;
		float f = Mathf.Clamp(Mathf.Sqrt(luma / 0.25f), 0.72f, 1.3f);
		return new Color(f, f * 0.98f, f * 0.96f);
	}

	// Man or woman? The same answer for the MetaHuman up close and for the light body far away (CrowdBaker).
	public static bool IsWoman(Body b)
	{
		string n = b.name;
		if (n.Contains("Nzola")) return true;
		foreach (string s in StoryNames) if (n.Contains(s)) return false;
		foreach (Renderer r in b.GetComponentsInChildren<Renderer>(false))
			if (r.name.Contains("Wrap") || r.name.Contains("Dress") || r.name.Contains("Basin") || r.name.Contains("Earring") || r.name.Contains("Pagne") || r.name == "Scarf") return true;
		return new System.Random(b.GetInstanceID() * 7919 + 17).NextDouble() < 0.42;
	}

	// The same person in both bodies: height, hair, trousers and shoes (the simple crowd body, CrowdBaker, asks here).
	static float Own(Body b, int what) { return (float)new System.Random(b.GetInstanceID() * 7919 + what).NextDouble(); }
	public static float Tall(Body b) { return Mathf.Lerp(0.93f, 1.07f, Own(b, 101)); }
	public static int HairOf(Body b, bool woman) { if (woman) return Own(b, 102) < 0.75f ? 0 : 1; int k = (int)(Own(b, 102) * 4f); return k == 0 ? 0 : k == 3 ? 1 : 2; }   // 2 = shaved
	static readonly float[] standing = new float[2];
	public static float HeightOf(Body b, bool woman)   // in metres, 0 = not known
	{
		int k = woman ? 1 : 0;
		if (standing[k] == 0f)
		{
			MetaHumanLibrary l = Resources.Load<MetaHumanLibrary>("MetaHumanLibrary"); GameObject g = l == null ? null : woman ? l.woman : l.man; standing[k] = -1f;
			if (g != null) foreach (Transform t in g.GetComponentsInChildren<Transform>(true)) if (t.name == "head") { standing[k] = g.transform.InverseTransformPoint(t.position).y + 0.205f; break; }
		}
		return standing[k] > 0f ? standing[k] * Tall(b) : 0f;
	}
	// the jeans have their own blue, the shoes their own color: how clothes of the color c look on the detailed body
	static readonly Color Jeans = new Color(0.184f, 0.253f, 0.246f);   // (the average of the jeans' picture)
	public static Color Seen(string part, bool woman, Color c)
	{
		if (part == "Shoes") return woman ? new Color(0.07f, 0.07f, 0.07f) : new Color(0.86f, 0.86f, 0.86f);
		if (part == "Pants" && !woman) return (Jeans.linear * Color.Lerp(Color.white, c, 0.35f).linear).gamma;
		return c;
	}

	Look LookFor(Body b, List<Renderer> rs)
	{
		System.Random rng = new System.Random(b.GetInstanceID() * 7919 + 17);
		float R(float a, float c) { return a + (float)rng.NextDouble() * (c - a); }
		Look l = new Look();
		bool womanHint = false; bool gotSkin = false;
		foreach (Renderer r in rs)
		{
			string n = r.name;
			if (n == "Skin" && !gotSkin) { l.skin = SkinTint(ColorOf(r, mpb)); gotSkin = true; }
			else if (n == "Shirt" || n == "Jacket" || n == "Top") l.top = ColorOf(r, mpb);
			else if (n == "Pants" || n == "Skirt") l.legs = ColorOf(r, mpb);
			if (n.Contains("Wrap") || n.Contains("Dress") || n.Contains("Basin") || n.Contains("Earring") || n.Contains("Pagne")) womanHint = true;
		}
		l.woman = IsWoman(b); if (!womanHint) rng.NextDouble();
		if (!gotSkin) l.skin = SkinTint(Appearance.SkinColors[rng.Next(Appearance.SkinColors.Length)]);
		l.hair = l.woman ? (rng.NextDouble() < 0.75 ? 0 : 1) : new[] { 0, 2, 2, 1 }[rng.Next(4)];
		int hair = HairOf(b, l.woman); if (hair >= 0) l.hair = hair;
		float h = R(0.93f, 1.07f); h = Tall(b); float g = R(0.92f, 1.1f);
		l.scale = new Vector3(g, h, Mathf.Lerp(1f, g, 0.7f));
		l.nose = R(0.88f, 1.15f); l.headSize = R(0.97f, 1.03f);
		l.step = R(0.9f, 1.1f); l.arm = R(0.55f, 1.35f); l.lean = R(-0.04f, 0.12f); l.bounce = R(0.6f, 1.4f);
		l.sway = l.woman ? R(1.1f, 1.8f) : R(0.5f, 1.2f); l.tempo = R(0.92f, 1.08f);
		// the story people
		string name = b.name;
		if (name.Contains("Kasongo")) { l.woman = false; l.hair = 2; l.scale = new Vector3(1.1f, 0.98f, 1.08f); l.arm = 0.5f; l.tempo = 0.85f; l.lean = 0.06f; l.bounce = 0.6f; l.nose = 1.1f; }
		else if (name.Contains("Nzola")) { l.woman = true; l.hair = 0; l.scale = new Vector3(1.12f, 1f, 1.1f); l.sway = 1.6f; l.nose = 1.05f; }
		else if (name.Contains("Bozi")) { l.woman = false; l.hair = 0; l.scale = new Vector3(1.08f, 1.05f, 1.06f); l.arm = 1.35f; l.sway = 1.3f; l.lean = -0.03f; l.nose = 0.92f; }
		else if (name.Contains("Mpiana")) { l.woman = false; l.hair = 1; l.scale = new Vector3(1f, 1.02f, 1f); }
		else if (name.Contains("Thief") || name.Contains("Runner")) { l.woman = false; l.hair = 2; l.scale = new Vector3(0.92f, 1f, 0.92f); l.tempo = 1.1f; }
		l.print = Mathf.Abs(b.GetInstanceID());
		foreach (Renderer r in rs)
		{
			if (r.name == "Wrap") { l.pagne = ColorOf(r, mpb); l.legs = ColorOf(r, mpb) * MetaHumanWear.PrintMean; }   // (what shows under the hem has its color)
			else if (r.name == "Scarf") l.scarf = ColorOf(r, mpb);
			else if (r.name == "Basin" || r.name == "Goods") (l.load ?? (l.load = new List<Renderer>())).Add(r);
		}
		return l;
	}

	// ---------- you ----------
	void SetUpPlayer()
	{
		if (playerBody == null) return;
		playerLook = Appearance.Current;
		if (player != null) Destroy(player.go);
		player = MakeSlot(playerLook.woman, true);
		player.mo.you = true; playerWalk = playerBody.GetComponent<PlayerController>();
		player.mo.forceAct = 0;   // (V20: you only do what you choose: no eating or nodding by itself)
		Info first = playerInfo;
		infos.Remove(playerBody);
		playerInfo = Learn(playerBody);
		// (V20p: a new look while you play: the simple body is hidden now, so it can't be measured again. The guess, 25 cm, put
		// Nzola knee-deep in the street)
		if (first != null) { playerInfo.foot = first.foot; playerInfo.simple = first.simple; }
		Look l = new Look { woman = playerLook.woman };
		l.skin = SkinTint(Appearance.SkinColors[Mathf.Clamp(playerLook.skin, 0, Appearance.SkinColors.Length - 1)]);
		int hs = playerLook.hair;
		l.hair = hs == Appearance.Bald ? 2 : hs == Appearance.Braids ? (playerLook.woman ? 1 : 0) : playerLook.woman ? 0 : (hs == Appearance.Short ? 0 : 1);
		switch (playerLook.outfit)
		{
			case PlayerLooks.Sapeur: l.top = new Color(0.85f, 0.2f, 0.42f); l.legs = new Color(0.9f, 0.86f, 0.75f); break;
			case PlayerLooks.Street: l.top = new Color(0.12f, 0.38f, 0.85f); l.legs = new Color(0.1f, 0.1f, 0.12f); break;
			default: l.top = new Color(0.95f, 0.55f, 0.1f); l.legs = new Color(0.55f, 0.18f, 0.1f); break;
		}
		l.sway = playerLook.woman ? 1.3f : 0.8f; l.arm = 1f;
		l.ownClothes = true;
		Wear(player, l);
		player.owner = playerBody; player.info = playerInfo;
		player.go.SetActive(true);
		player.mo.Snap();
		playerBody.mh = player.mo;
		player.mo.speaker = playerBody.transform;
		Hide(playerInfo, true);
	}

	void Hide(Info i, bool hide)
	{
		if (i == null) return;
		foreach (Renderer r in i.simple) if (r != null) r.enabled = !hide;
	}

	// V20: soft light on people. Dark skin and dark clothes got so little sky light that anybody with the sun behind them was a
	// black shape (measured: faces 0-2 of 255). People get the sky's light a few times stronger than the walls do, by day and
	// by night; the sun and the shadows stay as they are.
	public static float PeopleFill = 3.5f;
	MaterialPropertyBlock fill;
	readonly SphericalHarmonicsL2[] fillSH = new SphericalHarmonicsL2[1];
	Color fillFrom = Color.clear; GameObject fillPlayer;
	void SoftLight()
	{
		Color sky = RenderSettings.ambientSkyColor.linear, side = RenderSettings.ambientEquatorColor.linear, ground = RenderSettings.ambientGroundColor.linear;
		GameObject you = player != null ? player.go : null;
		if (you == fillPlayer && Mathf.Abs(side.r - fillFrom.r) + Mathf.Abs(side.b - fillFrom.b) < 0.004f) return;
		fillFrom = side; fillPlayer = you;
		SphericalHarmonicsL2 sh = new SphericalHarmonicsL2();
		sh.AddAmbientLight((side * 0.5f + sky * 0.25f + ground * 0.25f) * PeopleFill);
		sh.AddDirectionalLight(Vector3.up, (sky - ground) * PeopleFill, 0.4f);
		fillSH[0] = sh;
		fillSH[0] = sh;
		if (Person != null)
		{
			for (int c = 0; c < 3; c++)   // (packed the way Unity packs its own)
			{
				Shader.SetGlobalVector("_PeopleSHA" + "rgb"[c], new Vector4(sh[c, 3], sh[c, 1], sh[c, 2], sh[c, 0] - sh[c, 6]));
				Shader.SetGlobalVector("_PeopleSHB" + "rgb"[c], new Vector4(sh[c, 4], sh[c, 5], sh[c, 6] * 3f, sh[c, 7]));
			}
			Shader.SetGlobalVector("_PeopleSHC", new Vector4(sh[0, 8], sh[1, 8], sh[2, 8], 1f)); return;
		}
		if (fill == null) fill = new MaterialPropertyBlock();
		fill.CopySHCoefficientArraysFrom(fillSH);
		foreach (Slot s in slots) Fill(s.go);
		Fill(you);
	}
	public void OldLight(bool old)   // (for the tests: you, drawn the way it was before PersonLit, and back)
	{
		if (Person == null || player == null) return; if (fill == null) fill = new MaterialPropertyBlock(); fill.CopySHCoefficientArraysFrom(fillSH); Shader lit = Shader.Find("Universal Render Pipeline/Lit");
		foreach (Renderer r in player.go.GetComponentsInChildren<Renderer>(true))
		{
			foreach (Material m in r.sharedMaterials) if (m != null) { int q = m.renderQueue; m.shader = old ? lit : Person; m.renderQueue = q; }
			r.lightProbeUsage = old ? LightProbeUsage.CustomProvided : LightProbeUsage.BlendProbes; r.SetPropertyBlock(old ? fill : null);
		}
	}
	public void LightAgain() { fillFrom = Color.clear; }   // (for the tests)
	void Fill(GameObject g)
	{
		if (g == null) return;
		foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true)) { r.lightProbeUsage = LightProbeUsage.CustomProvided; r.SetPropertyBlock(fill); }
	}

	// ---------- every frame: who wears a MetaHuman, and follow them ----------
	void LateUpdate()
	{
		Camera cam = Camera.main;
		if (cam == null) return;
		Vector3 eye = cam.transform.position;

		if (playerBody != null && (playerLook.woman != Appearance.Current.woman || playerLook.hair != Appearance.Current.hair ||
			playerLook.skin != Appearance.Current.skin || playerLook.outfit != Appearance.Current.outfit)) SetUpPlayer();
		// your simple body can change (outfits): keep it hidden
		if (playerBody != null && Time.time >= nextPlayerScan)
		{
			nextPlayerScan = Time.time + 0.5f;
			List<Renderer> rs = new List<Renderer>();
			foreach (Renderer r in playerBody.GetComponentsInChildren<Renderer>(false)) rs.Add(r);
			playerInfo.simple = rs.ToArray();
			Hide(playerInfo, true);
		}
		FollowPlayer(eye);
		SoftLight();

		if (Time.time >= nextAssign) { nextAssign = Time.time + 0.2f; Assign(eye, cam); }
		int active = 0;
		foreach (Slot s in slots)
		{
			if (s.redo && Time.frameCount > s.shownAt + 1) Redo(s, false);
			if (s.owner == null) continue;
			if (!s.owner.isActiveAndEnabled) { Release(s); continue; }
			Follow(s, s.owner.transform, s.info.foot);
			float d = Vector3.Distance(eye, s.go.transform.position);
			float full = s.mo.talking ? faceRange : fullRange; Light(s, d > (s.isLight ? full - 0.7f : full));   // (a mouth that speaks needs the real face)
			s.mo.faceOn = d < faceRange && !s.isLight; s.mo.camDist = d;
			bool near = d < 12f;
			foreach (Renderer r in s.hairR) r.shadowCastingMode = near ? ShadowCastingMode.On : ShadowCastingMode.Off;
			active++;
		}
		Active = active;
	}

	// V20: the feet stand on the real ground. Before, a MetaHuman copied the height of the simple person it plays, and those
	// are put at one fixed height (0.06 m), so on sidewalks, curbs and the hills of the big map the feet hung 22-38 cm in the air
	// (V19c crowd checks). Now each person looks straight down for the street, sidewalk or ground (anything that is not a
	// moving body: cars and people have a Rigidbody) and steps up a curb or down a slope smoothly instead of jumping.
	static readonly RaycastHit[] groundHits = new RaycastHit[8];
	public static bool GroundOf(Vector3 at, out float y) { Vector3 n; return GroundOf(at, out y, out n); }
	public static bool GroundOf(Vector3 at, out float y, out Vector3 normal)
	{
		y = 0f; bool found = false; normal = Vector3.up;
		int n = Physics.RaycastNonAlloc(at + Vector3.up * 1.0f, Vector3.down, groundHits, 2.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
		for (int i = 0; i < n; i++)
		{
			Collider c = groundHits[i].collider;
			if (c.attachedRigidbody != null || groundHits[i].normal.y < 0.6f) continue;   // a car, a person, a wall
			if (!found || groundHits[i].point.y > y) { y = groundHits[i].point.y; normal = groundHits[i].normal; found = true; }
		}
		return found;
	}

	// the walking lines are straight between two points, so on a steep hill they can pass more than a metre under or over the
	// ground. Then look further, but only for the street itself (never a roof).
	static readonly RaycastHit[] farHits = new RaycastHit[24];
	static bool StreetNear(Vector3 at, out float y)
	{
		y = 0f; bool found = false;
		int n = Physics.RaycastNonAlloc(at + Vector3.up * 8f, Vector3.down, farHits, 16f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
		for (int i = 0; i < n; i++)
		{
			string c = farHits[i].collider.name; if (!c.StartsWith("Sidewalks") && !c.StartsWith("Ground") && !c.StartsWith("Road")) continue;
			if (!found || Mathf.Abs(farHits[i].point.y - at.y) < Mathf.Abs(y - at.y)) { y = farHits[i].point.y; found = true; }
		}
		return found;
	}

	void Follow(Slot s, Transform t, float foot)
	{
		// knocked down: the game lays the simple person flat at once; the MetaHuman stays upright here and its fall clip lays it down
		if (s.mo != null && s.mo.Falling)
		{
			Vector3 f = -t.up; f.y = 0f;   // (lying on the back: the person's "up" points to where the head is)
			Vector3 p = t.position; float gy;
			if (t.up.y > 0.7f || f.sqrMagnitude < 0.1f) { f = t.forward; f.y = 0f; }
			p.y = GroundOf(p, out gy) ? gy : p.y - 0.25f;
			s.grounded = false;
			s.go.transform.SetPositionAndRotation(p, Quaternion.LookRotation(f.sqrMagnitude > 0.01f ? f : Vector3.forward));
			return;
		}
		Vector3 at = t.TransformPoint(new Vector3(0, -foot, 0));
		bool standing = s.mo != null && (s.mo.pose == MetaHumanMotion.Pose.Walk || s.mo.pose == MetaHumanMotion.Pose.Idle || s.mo.pose == MetaHumanMotion.Pose.Cheer
			|| s.mo.pose == MetaHumanMotion.Pose.Guard || s.mo.pose == MetaHumanMotion.Pose.Block);
		if (s != player && standing)
		{
			float g;
			if (GroundOf(at, out g) || StreetNear(at, out g))
			{
				if (!s.grounded || Time.frameCount - s.groundFrame > 10 || Mathf.Abs(g - s.groundY) > 0.6f) s.groundY = g;                 // just arrived: stand there at once
				else s.groundY = Mathf.MoveTowards(s.groundY, g, Time.deltaTime * (g > s.groundY ? 1.6f : 2.5f));   // a curb: one step up
				s.grounded = true; s.groundFrame = Time.frameCount;
				at.y = s.groundY;
			}
		}
		else s.grounded = false;
		if (s.mo != null) { s.mo.aside = s.mo.Lunge > 0f ? t.forward * (0.3f * Mathf.SmoothStep(0f, 1f, s.mo.Lunge)) : Vector3.zero; at += s.mo.aside; }   // a step into the punch (the picture only)
		s.go.transform.SetPositionAndRotation(at, t.rotation);
	}

	void Assign(Vector3 eye, Camera cam)
	{
		// the people who should wear a MetaHuman: the story people first, then the nearest in view, then the nearest behind you
		float half = HalfWidth(cam);
		List<KeyValuePair<float, Body>> want = new List<KeyValuePair<float, Body>>();
		foreach (Body b in Body.All)
		{
			if (b == null || b == playerBody) continue;
			Info i = Learn(b);
			float d = Vector3.Distance(eye, b.transform.position);
			{ float gone = Time.time - i.atT; if (gone > 0.02f) { Vector3 v = (b.transform.position - i.at) / gone; v.y = 0f; i.vel = gone < 1f && v.magnitude < 9f ? v : Vector3.zero; i.at = b.transform.position; i.atT = Time.time; } }
			float keep = i.slot != null ? range * 1.1f : range;   // a little stickiness, so nobody flickers at the edge
			if (d > (i.cast ? 150f : keep)) continue;
			float rank = d; if (ViewFirst && !i.cast && d > 5f && !InView(cam.transform, half, b.transform.position, i.slot != null ? 20f : 10f)) rank = d + range * 2f;   // (10 degrees early, 20 late: ready before you see them)
			if (i.slot != null) rank -= Stay;
			want.Add(new KeyValuePair<float, Body>(i.cast ? d - 1000f : rank, b));
		}
		want.Sort((a, c) => a.Key.CompareTo(c.Key));
		int men = 0, women = 0;
		HashSet<Body> chosen = new HashSet<Body>();
		foreach (var kv in want)
		{
			Info i = infos[kv.Value];
			if (i.look.woman) { if (women >= poolWomen) continue; women++; }
			else { if (men >= poolMen) continue; men++; }
			chosen.Add(kv.Value);
		}
		foreach (Slot s in slots) if (s.owner != null && !chosen.Contains(s.owner)) Release(s);
		bool one = false;
		foreach (Body b in chosen)
		{
			Info i = infos[b];
			if (i.slot != null) continue;
			if (one && !i.cast) { nextAssign = 0f; break; }   // (one new body in a frame: the next one in the next frame, no hitch)
			foreach (Slot s in slots)
			{
				if (s.owner != null || s.woman != i.look.woman) continue;
				Attach(s, b, i); one = true;
				break;
			}
		}
	}

	public static float BeginMs;   // the slowest change of body so far (for the tests)
	void Attach(Slot s, Body b, Info i)
	{
		float began = Time.realtimeSinceStartup;
		Swaps++; s.owner = b; s.info = i; i.slot = s; s.grounded = false;   // (a new person: forget the height of the last one, or on a hill the body slid there from metres away)
		Wear(s, i.look);
		s.go.SetActive(true);
		Follow(s, b.transform, i.foot);
		s.mo.pose = MetaHumanMotion.Pose.Walk;
		s.mo.Snap();
		b.mh = s.mo;
		s.mo.SetPerson(b.GetInstanceID(), b.name.Contains("Vendor") ? MetaHumanMotion.Role.Vendor : MetaHumanMotion.Role.Walker);
		s.mo.speaker = b.transform;   // their Lingala recordings move this MetaHuman's mouth
		bool lies = b.transform.up.y < 0.5f; if (lies) s.mo.LieAlready();   // (already knocked down when you came close)
		float step = b.StepPhase; s.mo.camDist = Vector3.Distance(Camera.main != null ? Camera.main.transform.position : b.transform.position, b.transform.position);
		s.shownAt = Time.frameCount; Redo(s, true);
		s.mo.Begin(!lies && step >= 0f ? i.vel : Vector3.zero, Mathf.Max(step, 0f));
		if (i.look.pagne.HasValue && s.wear != null) s.wear.cloth.Follow();   // (the first picture too)
		Hide(i, true); BeginMs = Mathf.Max(BeginMs, (Time.realtimeSinceStartup - began) * 1000f);
	}

	// a body that was hidden is drawn with its last pose for one picture; asked for its pose at drawing time, the first picture is right
	static void Redo(Slot s, bool on) { foreach (SkinnedMeshRenderer r in s.skins) if (r != null) r.forceMatrixRecalculationPerRender = on; s.redo = on; }

	void Release(Slot s)
	{
		if (s.owner != null) { s.owner.mh = null; if (s.owner.isActiveAndEnabled) s.owner.WalkOn(s.mo.StepPhase); }
		if (s.info != null) { Hide(s.info, false); s.info.slot = null; }
		s.owner = null; s.info = null;
		s.mo.talking = false; s.mo.mood = MetaHumanMotion.Mood.Auto; s.mo.speaker = null;
		s.go.SetActive(false);
	}

	// ---------- you, walking or in the car ----------
	PlayerController playerWalk;
	void FollowPlayer(Vector3 eye)
	{
		if (player == null || playerBody == null) return;
		player.mo.faceOn = Vector3.Distance(eye, player.go.transform.position) < faceRange * 1.5f;
		if (seatCar == null && carT < 0f)
		{
			if (!playerBody.gameObject.activeInHierarchy) return;
			player.mo.airborne = playerWalk != null && playerWalk.Airborne;
			Follow(player, playerBody.transform, playerInfo.foot);
			return;
		}
		// getting in or out: from the door to the driver's seat (or back) while sitting down / standing up
		Vector3 seat; Quaternion seatRot;
		Seat(seatCar, out seat, out seatRot);
		if (carT >= 0f)
		{
			carT += Time.deltaTime / MetaHumanMotion.DoorSeconds;
			float k = Mathf.Clamp01(carT);
			float u = entering ? k : 1f - k;          // 0 = at the door, 1 = in the seat
			if (!entering && playerBody.gameObject.activeInHierarchy) { doorPos = playerBody.transform.TransformPoint(new Vector3(0, -playerInfo.foot, 0)); doorRot = playerBody.transform.rotation; }   // (you may already walk away)
			// first the steps to the door (walking), then the slide in onto the seat (sitting down)
			Vector3 door = seatCar != null ? seat - seatCar.right * 0.85f : doorPos;
			door.y = doorPos.y;
			Vector3 at; Quaternion rot;
			if (u < MetaHumanMotion.DoorShare)
			{
				MetaHumanMotion.DoorPath(u / MetaHumanMotion.DoorShare, entering, doorPos, doorRot, door, seatRot, out at, out rot);
				player.mo.speed = -1f;
			}
			else
			{
				float w = Mathf.SmoothStep(0f, 1f, (u - MetaHumanMotion.DoorShare) / (1f - MetaHumanMotion.DoorShare));
				at = Vector3.Lerp(door, seat, w);
				rot = seatRot;
				player.mo.speed = 0f;
			}
			player.go.transform.SetPositionAndRotation(at, rot);
			player.mo.SetPose(u > MetaHumanMotion.DoorShare + 0.07f ? MetaHumanMotion.Pose.Drive : MetaHumanMotion.Pose.Walk);
			if (carT >= 1f)
			{
				carT = -1f;
				if (!entering) { seatCar = null; player.mo.speed = -1f; }   // (no reset: the walk goes on from here)
			}
			return;
		}
		player.go.transform.SetPositionAndRotation(seat, seatRot);
		player.mo.speed = 0f;
		player.mo.SetPose(MetaHumanMotion.Pose.Drive);
	}

	void Seat(Transform car, out Vector3 pos, out Quaternion rot)
	{
		if (car == null) { pos = doorPos; rot = doorRot; return; }
		// the driver sits on the left, a bit forward of the middle; the hips about 0.6 m above the road
		Bounds bb = new Bounds(car.position, Vector3.zero);
		foreach (Renderer r in car.GetComponentsInChildren<Renderer>()) if (!(r is ParticleSystemRenderer)) bb.Encapsulate(r.bounds);
		pos = car.position - car.right * 0.38f + car.forward * 0.1f;
		pos.y = bb.min.y + 0.62f - player.hips * player.go.transform.localScale.y;
		rot = car.rotation;
	}

	public void EnterCar(Transform car)
	{
		if (player == null) return;
		doorPos = player.go.transform.position; doorRot = player.go.transform.rotation;
		seatCar = car; entering = true; carT = 0f;
		player.go.SetActive(true);
	}

	public void ExitCar(Transform car)
	{
		if (player == null) return;
		seatCar = car; entering = false; carT = 0f;
		doorPos = playerBody.transform.TransformPoint(new Vector3(0, -playerInfo.foot, 0));
		doorRot = playerBody.transform.rotation;
	}

	// The MetaHuman that a person (or you) wears right now, or null
	public static MetaHumanMotion Of(Transform t)
	{
		if (Instance == null || t == null) return null;
		Body b = t.GetComponent<Body>();
		return b != null ? b.mh : null;
	}

	// Version 19c, for the tests: how far the feet of the walking crowd are from the ground, and how many clothes colors there are
	public string CheckCrowd(out bool ok)
	{
		int n = 0, bad = 0; float worst = 0f, line = 0f; string on = "";
		HashSet<Color> tops = new HashSet<Color>();
		foreach (Slot s in slots)
		{
			if (s.owner == null || s.info == null || s.mo.pose != MetaHumanMotion.Pose.Walk) continue;
			Vector3 at = s.go.transform.position;
			float ground = float.MinValue;
			float own = s.owner.transform.position.y - s.info.foot;   // (the simple person it plays: how far its walking line is from the ground)
			foreach (RaycastHit h in Physics.RaycastAll(new Vector3(at.x, own + 9f, at.z), Vector3.down, 18f, ~0, QueryTriggerInteraction.Ignore))
				if (h.collider.name.StartsWith("Sidewalks") || h.collider.name.StartsWith("Ground") || h.collider.name.StartsWith("Road")) { if (ground == float.MinValue || Mathf.Abs(h.point.y - own) < Mathf.Abs(ground - own) - 0.3f || (Mathf.Abs(h.point.y - ground) <= 0.3f && h.point.y > ground)) ground = h.point.y; }
			// inside the hand-built Gombe the big map's own ground lies hidden under Gombe's streets: the one you see is the highest
			if (KinshasaWorld.InHandBuiltGombe(at + FloatingOrigin.WorldOffset))
				foreach (RaycastHit h in Physics.RaycastAll(new Vector3(at.x, own + 3f, at.z), Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore))
					if ((h.collider.name.StartsWith("Sidewalks") || h.collider.name.StartsWith("Ground") || h.collider.name.StartsWith("Road")) && h.point.y > ground) ground = h.point.y;
			if (ground == float.MinValue) continue;
			n++; if (Mathf.Abs(at.y - ground) > 0.2f) { bad++; RaycastHit u; if (on == "" && Physics.Raycast(at + Vector3.up * 1f, Vector3.down, out u, 1.3f, ~0, QueryTriggerInteraction.Ignore)) on = "; stands on " + u.collider.name + (u.collider.transform.parent != null ? " in " + u.collider.transform.parent.name : "") + " at " + (u.point + FloatingOrigin.WorldOffset).ToString("F1") + (u.rigidbody != null ? " (moving)" : ""); }
			if (Mathf.Abs(at.y - ground) > Mathf.Abs(worst)) worst = at.y - ground;
			if (Mathf.Abs(own - ground) > Mathf.Abs(line)) line = own - ground;
			tops.Add(s.info.look.top);
		}
		int back, seen; Facing(out seen, out back);
		ok = back == 0 && (n == 0 || (Mathf.Abs(worst) < 0.2f && (n < 4 || tops.Count > 1)));
		return n + " people near you, feet at most " + Mathf.RoundToInt(worst * 100f) + " cm from the ground (" + bad + " over 20 cm; their walking line at most " + Mathf.RoundToInt(line * 100f) + " cm" + on + "), " + tops.Count + " clothes colors, " + back + " of " + seen + " facing backwards";
	}

	// How many of the MetaHumans (you too) have their feet pointing backwards
	public void Facing(out int seen, out int back)
	{
		seen = back = 0;
		foreach (Slot s in slots) if (s.owner != null && s.mo.pose == MetaHumanMotion.Pose.Walk) { seen++; if (s.mo.FeetForward() < 0f) back++; }
		if (player != null && player.go.activeInHierarchy && player.mo.pose == MetaHumanMotion.Pose.Walk) { seen++; if (player.mo.FeetForward() < 0f) back++; }
	}

	public string Report()
	{
		return "MetaHumans: you " + (player != null ? (player.woman ? "Nzola" : "Joel") : "none") + ", " + Active + " of " + slots.Count + " crowd MetaHumans in use";
	}
}
