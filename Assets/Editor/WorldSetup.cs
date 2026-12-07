using UnityEditor;
using UnityEngine;

// Version 18: the materials of the streamed Kinshasa world (Resources/World/WorldLook.asset).
public static class WorldSetup
{
	[MenuItem("Tools/Tosakana/World Look (streamed Kinshasa)")]
	public static void CreateLook()
	{
		if (!AssetDatabase.IsValidFolder("Assets/Resources/World")) AssetDatabase.CreateFolder("Assets/Resources", "World");
		const string groundPath = "Assets/Materials/World Ground.mat";
		Material ground = AssetDatabase.LoadAssetAtPath<Material>(groundPath);
		if (ground == null)
		{
			ground = new Material(Shader.Find("Tosakana/WorldTerrain"));
			AssetDatabase.CreateAsset(ground, groundPath);
		}
		ground.shader = Shader.Find("Tosakana/WorldTerrain");
		Material earth = Load("Gombe Earth") ?? Load("Red Earth");
		if (earth != null && earth.HasProperty("_MainTex")) ground.SetTexture("_MainTex", earth.GetTexture("_MainTex"));
		ground.SetFloat("_Scale", 0.15f);
		ground.SetFloat("_Smoothness", 0.05f);
		EditorUtility.SetDirty(ground);

		string path = "Assets/Resources/World/WorldLook.asset";
		WorldLook look = AssetDatabase.LoadAssetAtPath<WorldLook>(path);
		if (look == null) { look = ScriptableObject.CreateInstance<WorldLook>(); AssetDatabase.CreateAsset(look, path); }
		look.ground = ground;
		look.asphalt = Load("Asphalt");
		look.dirt = Load("Red Earth");
		System.Collections.Generic.List<Material> walls = new System.Collections.Generic.List<Material>();
		foreach (string n in new[] { "House Cream", "House Sand", "House White", "House Pale Blue", "House Terracotta", "House Gray" })
		{
			Material m = Load(n);
			if (m != null) walls.Add(m);
		}
		look.walls = walls.ToArray();
		look.water = Load("Fleuve Congo");
		// the Gombe crowd and traffic, fused into one mesh each (CrowdBaker): one vertex-color material, loaded at run time
		const string crowdPath = "Assets/Resources/World/CrowdVertexColor.mat";
		Material crowd = AssetDatabase.LoadAssetAtPath<Material>(crowdPath);
		if (crowd == null) { crowd = new Material(Shader.Find("Tosakana/VertexColorLit")); AssetDatabase.CreateAsset(crowd, crowdPath); }
		crowd.shader = Shader.Find("Tosakana/VertexColorLit");
		crowd.SetFloat("_Smoothness", 0.15f);
		EditorUtility.SetDirty(crowd);
		EditorUtility.SetDirty(look);
		AssetDatabase.SaveAssets();
		Debug.Log("TOSAKANA-WORLD look: ground " + (ground.GetTexture("_MainTex") != null) + ", asphalt " + (look.asphalt != null) + ", dirt " + (look.dirt != null) + ", " + walls.Count + " wall materials");
	}

	static Material Load(string name) { return AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/" + name + ".mat"); }
}
