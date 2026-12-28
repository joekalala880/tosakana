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
		// Version 19c: the dirt streets get their own shader (wheel tracks, potholes, puddles and mud when it rains)
		const string dirtPath = "Assets/Materials/Dirt Road.mat";
		Material dirt = AssetDatabase.LoadAssetAtPath<Material>(dirtPath);
		if (dirt == null) { dirt = new Material(Shader.Find("Tosakana/DirtRoad")); AssetDatabase.CreateAsset(dirt, dirtPath); }
		dirt.shader = Shader.Find("Tosakana/DirtRoad");
		Texture2D red = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/PolyHaven/red_dirt_mud_01_albedo.jpg");
		Texture2D redN = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/PolyHaven/red_dirt_mud_01_normal.jpg");
		if (red != null) dirt.SetTexture("_MainTex", red);
		if (redN != null) dirt.SetTexture("_BumpMap", redN);
		dirt.SetColor("_Color", new Color(0.95f, 0.85f, 0.78f));
		dirt.SetFloat("_Scale", 0.33f); dirt.SetFloat("_Potholes", RoadFeatures.Share);
		EditorUtility.SetDirty(dirt);
		look.dirt = dirt;
		// the particles (dust, mud, rain): a material in Resources keeps the URP particle shader in the build
		const string partPath = "Assets/Resources/World/Particles.mat";
		Material part = AssetDatabase.LoadAssetAtPath<Material>(partPath);
		if (part == null) { part = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(part, partPath); }
		part.SetFloat("_Surface", 1f); part.SetFloat("_Blend", 0f); part.SetFloat("_ZWrite", 0f);
		part.SetOverrideTag("RenderType", "Transparent"); part.renderQueue = 3000; part.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
		EditorUtility.SetDirty(part);
		System.Collections.Generic.List<Material> walls = new System.Collections.Generic.List<Material>();
		foreach (string n in new[] { "House Cream", "House Sand", "House White", "House Pale Blue", "House Terracotta", "House Gray",
			"Bright Yellow", "Bright Orange", "Bright Mint", "Bright Blue", "Bright Pink", "Bright Purple" })   // (V20 step 4: the bright ones are for the cité, see CommuneLooks)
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
		Debug.Log("TOSAKANA-WORLD look: ground " + (ground.GetTexture("_MainTex") != null) + ", asphalt " + (look.asphalt != null) + ", dirt " + (look.dirt != null ? look.dirt.shader.name : "none") + ", " + walls.Count + " wall materials");
	}

	static Material Load(string name) { return AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/" + name + ".mat"); }
}
