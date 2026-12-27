using UnityEditor;
using UnityEngine;

// Version 20 (staging): switch every building material to the new facade shader, keeping each material file (same GUID),
// so the hand-built Gombe scenes and the streamed 4,250 km2 world change without being rebuilt. Colours follow the
// reference study (salmon, ochre and cream towers; one glass tower type). Undo: V20Look.Revert() puts Tosakana/Building back.
// Run: Unity -batchmode -executeMethod V20Look.Apply
public static class V20Look
{
	struct S { public string name; public int style; public Color color; public float grime; }
	static readonly S[] Table =
	{
		new S { name = "House Cream",      style = 1, color = new Color(0.90f, 0.84f, 0.70f), grime = 0.65f },   // colonial Gombe
		new S { name = "House Sand",       style = 0, color = new Color(0.82f, 0.68f, 0.50f), grime = 0.7f },
		new S { name = "House White",      style = 1, color = new Color(0.92f, 0.90f, 0.84f), grime = 0.7f },
		new S { name = "House Terracotta", style = 0, color = new Color(0.74f, 0.46f, 0.34f), grime = 0.6f },
		new S { name = "House Pale Blue",  style = 0, color = new Color(0.58f, 0.70f, 0.78f), grime = 0.6f },
		new S { name = "House Gray",       style = 0, color = new Color(0.66f, 0.64f, 0.60f), grime = 0.75f },
		new S { name = "Bright Yellow",    style = 0, color = new Color(0.90f, 0.74f, 0.36f), grime = 0.55f },
		new S { name = "Bright Pink",      style = 0, color = new Color(0.84f, 0.58f, 0.54f), grime = 0.55f },
		new S { name = "Bright Mint",      style = 0, color = new Color(0.56f, 0.74f, 0.62f), grime = 0.55f },
		new S { name = "Bright Blue",      style = 0, color = new Color(0.22f, 0.40f, 0.72f), grime = 0.5f },    // cobalt shop rows
		new S { name = "Bright Orange",    style = 0, color = new Color(0.86f, 0.56f, 0.34f), grime = 0.55f },
		new S { name = "Bright Purple",    style = 0, color = new Color(0.58f, 0.52f, 0.66f), grime = 0.55f },
		new S { name = "Tower Glass Blue", style = 3, color = new Color(0.50f, 0.58f, 0.66f), grime = 0.3f },
		new S { name = "Tower Glass Green",style = 2, color = new Color(0.86f, 0.62f, 0.52f), grime = 0.6f },    // now: salmon modernist tower
		new S { name = "Tower White",      style = 2, color = new Color(0.92f, 0.88f, 0.80f), grime = 0.65f },   // cream modernist tower
		new S { name = "Tower Bronze",     style = 2, color = new Color(0.80f, 0.64f, 0.42f), grime = 0.6f },    // ochre / bronze (Sozacom-like colour)
	};

	public static void Apply() { Run(true); }
	public static void Revert() { Run(false); }

	static void Run(bool v20)
	{
		Shader to = Shader.Find(v20 ? "Tosakana/Facade" : "Tosakana/Building");
		if (to == null) { Debug.LogError("TOSAKANA-V20LOOK shader missing"); return; }
		int n = 0;
		foreach (S s in Table)
		{
			Material m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/" + s.name + ".mat");
			if (m == null) { Debug.LogWarning("TOSAKANA-V20LOOK no material " + s.name); continue; }
			if (v20)
			{
				// keep the V19 colour so Revert can put it back
				EditorPrefs.SetString("TosakanaV19Color " + s.name, ColorUtility.ToHtmlStringRGBA(m.color));
				m.shader = to;
				m.color = s.color; m.SetFloat("_Style", s.style); m.SetFloat("_Grime", s.grime);
				m.SetColor("_FrameColor", s.style == 3 ? new Color(0.2f, 0.22f, 0.24f) : new Color(0.93f, 0.92f, 0.88f));
			}
			else
			{
				m.shader = to;
				Color c; if (ColorUtility.TryParseHtmlString("#" + EditorPrefs.GetString("TosakanaV19Color " + s.name, ""), out c)) m.color = c;
			}
			EditorUtility.SetDirty(m); n++;
		}
		AssetDatabase.SaveAssets();
		Debug.Log("TOSAKANA-V20LOOK " + (v20 ? "applied" : "reverted") + " on " + n + " building materials");
	}
}
