using System.Collections.Generic;
using UnityEngine;

// Version 14: your look. Man or woman, the color of your skin, your hair and your clothes.
// You choose it on the "Your look" screen before you enter Kinshasa. The game remembers it.
// The same look goes on you walking and on the you sitting in the car.
[System.Serializable]
public struct LookChoice
{
	public bool woman;
	public int skin;     // 0 (light) ... 5 (dark)
	public int hair;     // see Appearance.HairNames
	public int outfit;   // see PlayerLooks.OutfitNames
}

public class Appearance : MonoBehaviour
{
	public static readonly Color[] SkinColors =
	{
		new Color(0.70f, 0.50f, 0.36f), new Color(0.58f, 0.40f, 0.27f), new Color(0.47f, 0.31f, 0.20f),
		new Color(0.36f, 0.22f, 0.14f), new Color(0.27f, 0.16f, 0.10f), new Color(0.18f, 0.11f, 0.07f),
	};
	public const int Short = 0, Afro = 1, Braids = 2, HeadWrap = 3, Bald = 4;
	public static readonly string[] HairNames = { "Short", "Afro", "Braids", "Head wrap", "Bald" };
	public static readonly LookChoice Default = new LookChoice { woman = false, skin = 3, hair = Short, outfit = PlayerLooks.Sapeur };

	public static LookChoice Current = Default;
	static bool loaded;
	const string SaveKey = "Tosakana.Look";
	static readonly List<Appearance> all = new List<Appearance>();
	static Material[] skinMats;

	[Header("This body")]
	public Renderer[] skinParts;      // face, neck, hands... (bare arms too)
	public GameObject[] hairStyles;   // one per HairNames (Bald = nothing)
	public GameObject[] hats;         // the sapeur hat and the street cap: only with short hair or bald
	public GameObject[] manOnly;      // the beard
	public GameObject[] womanOnly;    // earrings
	public Renderer[] lips;
	public Material lipstick;
	public GameObject dress;          // the long pagne dress (woman in the pagne)
	public Renderer[] shins;          // under the dress: bare legs

	Material plainLips;
	PlayerLooks looks;

	public static void Load()
	{
		if (loaded) return;
		loaded = true;
		Current = Default;
		if (Application.isBatchMode || !PlayerPrefs.HasKey(SaveKey))
			return;
		string[] p = PlayerPrefs.GetString(SaveKey).Split(',');
		int w, s, h, o;
		if (p.Length == 4 && int.TryParse(p[0], out w) && int.TryParse(p[1], out s) && int.TryParse(p[2], out h) && int.TryParse(p[3], out o))
			Current = Clean(new LookChoice { woman = w == 1, skin = s, hair = h, outfit = o });
	}

	static LookChoice Clean(LookChoice c)
	{
		c.skin = Mathf.Clamp(c.skin, 0, SkinColors.Length - 1);
		c.hair = Mathf.Clamp(c.hair, 0, HairNames.Length - 1);
		c.outfit = Mathf.Clamp(c.outfit, 0, PlayerLooks.OutfitCount - 1);
		return c;
	}

	// Change your look (everything that wears it changes at once)
	public static void Set(LookChoice c)
	{
		Load();
		Current = Clean(c);
		if (!Application.isBatchMode)   // the automatic checks never change your saved look
		{
			PlayerPrefs.SetString(SaveKey, (Current.woman ? 1 : 0) + "," + Current.skin + "," + Current.hair + "," + Current.outfit);
			PlayerPrefs.Save();
		}
		foreach (Appearance a in all.ToArray())
			if (a != null)
			{
				if (a.looks != null) a.looks.SetOutfit(Current.outfit);   // clothes first, then skin, hair...
				else a.AfterClothes();
			}
	}

	public static void ResetToDefault() { Set(Default); }

	// "Surprise me": a random look
	public static LookChoice Random()
	{
		bool woman = UnityEngine.Random.value < 0.5f;
		int hair = woman ? new[] { Afro, Braids, HeadWrap, Short }[UnityEngine.Random.Range(0, 4)] : new[] { Short, Afro, Bald, Braids }[UnityEngine.Random.Range(0, 4)];
		return new LookChoice { woman = woman, skin = UnityEngine.Random.Range(0, SkinColors.Length), hair = hair, outfit = UnityEngine.Random.Range(0, PlayerLooks.OutfitCount) };
	}

	public static string Describe(LookChoice c)
	{
		return (c.woman ? "Woman" : "Man") + " · skin " + (c.skin + 1) + " · " + HairNames[c.hair] + " · " + PlayerLooks.OutfitNames[c.outfit];
	}

	Material SkinMat(int i)
	{
		if (skinMats == null)
		{
			Material baseSkin = skinParts != null && skinParts.Length > 0 && skinParts[0] != null ? skinParts[0].sharedMaterial : null;
			skinMats = new Material[SkinColors.Length];
			for (int k = 0; k < skinMats.Length; k++)
			{
				skinMats[k] = baseSkin != null ? new Material(baseSkin) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
				skinMats[k].color = SkinColors[k];
				skinMats[k].name = "Skin";
			}
		}
		return skinMats[Mathf.Clamp(i, 0, skinMats.Length - 1)];
	}

	void Awake()
	{
		Load();
		looks = GetComponent<PlayerLooks>();
		if (lips != null && lips.Length > 0 && lips[0] != null)
			plainLips = lips[0].sharedMaterial;
		SkinMat(0);
		if (!all.Contains(this)) all.Add(this);
		if (looks != null && looks.outfit != Current.outfit)
			looks.outfit = Current.outfit;
	}

	void OnDestroy() { all.Remove(this); }

	void Start() { AfterClothes(); }

	// Called after the clothes are put on: skin, hair, man or woman
	public void AfterClothes()
	{
		if (skinMats == null) return;   // not awake yet (Start does it)
		LookChoice c = Current;
		Material s = SkinMat(c.skin);
		if (skinParts != null)
			foreach (Renderer r in skinParts) if (r != null) r.sharedMaterial = s;
		if (looks != null && looks.swap != null)
			foreach (Renderer r in looks.swap)
				if (r != null && r.sharedMaterial != null && r.sharedMaterial.name == "Skin") r.sharedMaterial = s;   // bare arms

		for (int i = 0; hairStyles != null && i < hairStyles.Length; i++)
			if (hairStyles[i] != null) hairStyles[i].SetActive(i == c.hair);
		bool hatOk = c.hair == Short || c.hair == Bald;
		if (hats != null && !hatOk)
			foreach (GameObject g in hats) if (g != null) g.SetActive(false);

		Show(manOnly, !c.woman);
		Show(womanOnly, c.woman);
		if (lips != null)
			foreach (Renderer r in lips) if (r != null) r.sharedMaterial = c.woman && lipstick != null ? lipstick : plainLips;

		bool inDress = c.woman && (looks == null ? c.outfit : looks.outfit) == PlayerLooks.Pagne;
		if (dress != null) dress.SetActive(inDress);
		if (inDress && shins != null)
			foreach (Renderer r in shins) if (r != null) r.sharedMaterial = s;
	}

	static void Show(GameObject[] parts, bool on)
	{
		if (parts != null)
			foreach (GameObject g in parts) if (g != null) g.SetActive(on);
	}

	// For the checks
	public bool HairShowing(int style) { return hairStyles != null && style < hairStyles.Length && hairStyles[style] != null && hairStyles[style].activeSelf; }
	public Color SkinColor { get { return skinParts != null && skinParts.Length > 0 && skinParts[0] != null ? skinParts[0].sharedMaterial.color : Color.clear; } }
}
