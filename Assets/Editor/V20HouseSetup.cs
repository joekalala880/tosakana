using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// V20: Kinshasa-style walled compounds (parcelles) from the Naija Surulere Free Pack (Melange Studio, Fab Standard License),
// made game-ready by tools/blender/env/make_houses.py and copied to Assets/ThirdParty/V20Houses/<Type>/.
// Builds Assets/ThirdParty/V20Houses/Resources/V20Houses/<Type>.prefab: URP Lit materials (the window bars, railings and
// security doors are alpha-cut cards), a LODGroup for long streets, and a mesh collider from the simplest level
// (V20p: a building without a collider let Joel walk through its wall).
// Assets/ThirdParty stays out of the public repository. Run: -executeMethod V20HouseSetup.Ensure
public static class V20HouseSetup
{
	const string Root = "Assets/ThirdParty/V20Houses";
	public static readonly string[] Types = { "Bungalow_3Bed", "FaceMeIFaceYou", "Duplex", "BlockOfFlats_3Storey" };

	[MenuItem("Tosakana/V20 houses")]
	public static void Ensure()
	{
		if (!Directory.Exists(Root)) { Debug.Log("TOSAKANA-V20HOUSE no " + Root); return; }
		Directory.CreateDirectory(Root + "/Resources/V20Houses");
		AssetDatabase.Refresh();
		Shader lit = Shader.Find("Universal Render Pipeline/Lit");
		foreach (string T in Types)
		{
			string dir = Root + "/" + T, fbx = dir + "/" + T + ".fbx", js = dir + "/" + T + "_materials.json";
			if (!File.Exists(fbx) || !File.Exists(js)) { Debug.Log("TOSAKANA-V20HOUSE missing " + fbx); continue; }
			Dictionary<string, object> man = MiniJson.Parse(File.ReadAllText(js)) as Dictionary<string, object>;
			ModelImporter mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
			mi.globalScale = 1f; mi.useFileScale = true; mi.importAnimation = false; mi.importCameras = false; mi.importLights = false;
			mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; mi.isReadable = false; mi.addCollider = false;
			mi.meshCompression = ModelImporterMeshCompression.Medium;
			int masked = 0;
			foreach (KeyValuePair<string, object> m in man)
			{
				Dictionary<string, object> e = (Dictionary<string, object>)m.Value;
				string mp = dir + "/" + Safe(m.Key) + ".mat";
				Material mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
				if (mat == null) { mat = new Material(lit); AssetDatabase.CreateAsset(mat, mp); }
				mat.shader = lit;
				mat.SetColor("_BaseColor", Color.white);
				object f;
				if (e.TryGetValue("diffuse", out f) && f is string)
				{
					string tp = dir + "/textures/" + (string)f;
					TextureImporter ti = AssetImporter.GetAtPath(tp) as TextureImporter;
					if (ti != null)
					{
						ti.sRGBTexture = true; ti.mipmapEnabled = true; ti.textureCompression = TextureImporterCompression.CompressedHQ;
						ti.alphaIsTransparency = true; ti.maxTextureSize = 2048; ti.SaveAndReimport();
						mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp));
					}
				}
				else if (e.TryGetValue("color", out f) && f is List<object>)
				{
					List<object> c = (List<object>)f;
					mat.SetColor("_BaseColor", new Color(Num(c[0]), Num(c[1]), Num(c[2])));
				}
				mat.SetFloat("_Metallic", 0f); mat.SetFloat("_Smoothness", 0.18f);   // (plaster, paint and old iron: matte)
				object cut; bool cutout = e.TryGetValue("cutout", out cut) && cut is bool && (bool)cut;
				mat.SetFloat("_AlphaClip", cutout ? 1f : 0f); mat.SetFloat("_Cutoff", 0.5f);
				if (cutout) { mat.EnableKeyword("_ALPHATEST_ON"); mat.SetFloat("_Cull", 0f); mat.renderQueue = 2450; masked++; }
				else { mat.DisableKeyword("_ALPHATEST_ON"); mat.SetFloat("_Cull", 2f); mat.renderQueue = -1; }
				mat.enableInstancing = true;
				EditorUtility.SetDirty(mat);
				mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.Key), mat);
			}
			mi.SaveAndReimport();
			GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
			PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
			go.name = T;
			Renderer h0 = null, h1 = null, h2 = null, h3 = null, c0 = null;
			foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true))
			{
				if (r.name == "House_LOD0") h0 = r; else if (r.name == "House_LOD1") h1 = r; else if (r.name == "House_LOD2") h2 = r; else if (r.name == "House_LOD3") h3 = r; else if (r.name == "Cards_LOD0") c0 = r;
			}
			if (h0 == null || h1 == null || h2 == null) { Debug.Log("TOSAKANA-V20HOUSE " + T + ": levels missing"); Object.DestroyImmediate(go); continue; }
			if (c0 != null) c0.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // (thin bars: shadows cost more than they show)
			h2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			LODGroup lg = go.GetComponent<LODGroup>(); if (lg == null) lg = go.AddComponent<LODGroup>();   // (Unity makes one itself for *_LOD0.. names)
			List<Renderer> l0 = new List<Renderer> { h0 }, l1 = new List<Renderer> { h1 };
			if (c0 != null) { l0.Add(c0); l1.Add(c0); }
			if (h3 != null) { h3.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lg.SetLODs(new[] { new LOD(0.22f, l0.ToArray()), new LOD(0.07f, l1.ToArray()), new LOD(0.025f, new[] { h2 }), new LOD(0.006f, new[] { h3 }) }); }
			else lg.SetLODs(new[] { new LOD(0.22f, l0.ToArray()), new LOD(0.07f, l1.ToArray()), new LOD(0.01f, new[] { h2 }) });
			lg.fadeMode = LODFadeMode.None;
			MeshCollider mc = h2.gameObject.AddComponent<MeshCollider>();
			mc.sharedMesh = h2.GetComponent<MeshFilter>().sharedMesh;
			go.isStatic = true; foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = true;
			string pf = Root + "/Resources/V20Houses/" + T + ".prefab";
			PrefabUtility.SaveAsPrefabAsset(go, pf);
			Bounds b = h0.bounds;
			string msg = "TOSAKANA-V20HOUSE " + T + " -> " + pf + ": LOD triangles " + Tris(h0) + "/" + Tris(h1) + "/" + Tris(h2) + " + cards " + Tris(c0) +
				", " + man.Count + " materials (" + masked + " see-through), collider from the simplest level, size " + b.size.ToString("0.0");
			Object.DestroyImmediate(go);
			AssetDatabase.SaveAssets();
			Debug.Log(msg);
		}
	}

	static string Safe(string s) { foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_'); return s.Replace('.', '_'); }
	static float Num(object o) { return o is double ? (float)(double)o : o is long ? (long)o : 0f; }
	static int Tris(Renderer r) { if (r == null) return 0; MeshFilter f = r.GetComponent<MeshFilter>(); return f != null && f.sharedMesh != null ? f.sharedMesh.triangles.Length / 3 : 0; }
}
