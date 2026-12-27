using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// V20: turns the game-ready Fab vehicles (tools/blender/vehicles/make_lods.py output, copied to
// Assets/ThirdParty/V20Vehicles/<name>/: <name>.fbx, textures/, <name>_materials.json) into prefabs the VehicleFactory loads:
// Assets/ThirdParty/V20Vehicles/Resources/V20Vehicles/<Kind>.prefab. URP Lit materials (paint, normal, metal/smoothness,
// occlusion, glowing lights, see-through glass), a LODGroup tuned for long Kinshasa jams, no colliders (the car has its own).
// Fab Standard License; Assets/ThirdParty stays out of the public repository. Run: -executeMethod V20VehicleSetup.Ensure
public static class V20VehicleSetup
{
	const string Root = "Assets/ThirdParty/V20Vehicles";
	static readonly Dictionary<string, string> KindOf = new Dictionary<string, string> { { "taxi", "TaxiJaune" }, { "pickup", "Pickup" }, { "suv", "SUV" }, { "truck", "BoxTruck" } };

	[MenuItem("Tosakana/V20 vehicles")]
	public static void Ensure()
	{
		if (!Directory.Exists(Root)) { Debug.Log("TOSAKANA-V20VEH no " + Root); return; }
		Directory.CreateDirectory(Root + "/Resources/V20Vehicles");
		foreach (KeyValuePair<string, string> kv in KindOf)
		{
			string dir = Root + "/" + kv.Key, fbx = dir + "/" + kv.Key + ".fbx", js = dir + "/" + kv.Key + "_materials.json";
			if (!File.Exists(fbx) || !File.Exists(js)) { Debug.Log("TOSAKANA-V20VEH missing " + fbx); continue; }
			Dictionary<string, object> man = MiniJson.Parse(File.ReadAllText(js)) as Dictionary<string, object>;
			AssetDatabase.Refresh();
			Shader lit = Shader.Find("Universal Render Pipeline/Lit");
			ModelImporter mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
			mi.globalScale = 1f; mi.useFileScale = true; mi.importAnimation = false; mi.importCameras = false; mi.importLights = false;
			mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; mi.isReadable = false; mi.addCollider = false;
			mi.meshCompression = ModelImporterMeshCompression.Medium;
			foreach (KeyValuePair<string, object> m in man)
			{
				Dictionary<string, object> e = (Dictionary<string, object>)m.Value;
				string mp = dir + "/" + m.Key + ".mat";
				Material mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
				if (mat == null) { mat = new Material(lit); AssetDatabase.CreateAsset(mat, mp); }
				mat.shader = lit;
				Texture2D T(string key, bool normal, bool srgb)
				{
					object f; if (!e.TryGetValue(key, out f) || !(f is string)) return null;
					string tp = dir + "/textures/" + (string)f;
					TextureImporter ti = AssetImporter.GetAtPath(tp) as TextureImporter;
					if (ti == null) return null;
					bool ch = false;
					if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ch = true; }
					if (!normal && ti.sRGBTexture != srgb) { ti.sRGBTexture = srgb; ch = true; }
					if (ti.textureCompression != TextureImporterCompression.CompressedHQ) { ti.textureCompression = TextureImporterCompression.CompressedHQ; ch = true; }
					if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; ch = true; }
					if (ch) ti.SaveAndReimport();
					return AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
				}
				Texture2D d = T("diffuse", false, true), n = T("normal", true, false), ms = T("ms", false, false), em = T("emm", false, true), op = T("opc", false, false);
				mat.SetColor("_BaseColor", Color.white);
				if (d != null) mat.SetTexture("_BaseMap", d);
				if (n != null) { mat.SetTexture("_BumpMap", n); mat.EnableKeyword("_NORMALMAP"); }
				if (ms != null)
				{
					mat.SetTexture("_MetallicGlossMap", ms); mat.EnableKeyword("_METALLICSPECGLOSSMAP"); mat.SetFloat("_Smoothness", 1f);
					mat.SetTexture("_OcclusionMap", ms); mat.EnableKeyword("_OCCLUSIONMAP");
				}
				else { mat.SetFloat("_Metallic", 0f); mat.SetFloat("_Smoothness", 0.45f); }
				if (em != null) { mat.SetTexture("_EmissionMap", em); mat.SetColor("_EmissionColor", Color.white * 1.5f); mat.EnableKeyword("_EMISSION"); mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
				object g; bool glass = e.TryGetValue("glass", out g) && g is bool && (bool)g;
				if (glass)
				{
					mat.SetFloat("_Surface", 1f); mat.SetFloat("_Blend", 0f);
					mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
					mat.SetFloat("_ZWrite", 0f); mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); mat.renderQueue = 3000;
					mat.SetColor("_BaseColor", new Color(0.12f, 0.15f, 0.17f, 0.45f)); mat.SetFloat("_Smoothness", 0.95f);
					mat.SetTexture("_BaseMap", null);
				}
				EditorUtility.SetDirty(mat);
				mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.Key), mat);
			}
			mi.SaveAndReimport();
			GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
			GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(src);
			PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
			foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
			// the LODs: close detail only near the camera, a silhouette for the far jam
			List<Renderer>[] lv = { new List<Renderer>(), new List<Renderer>(), new List<Renderer>(), new List<Renderer>() };
			List<Renderer> wheels = new List<Renderer>();
			foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true))
			{
				r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
				if (r.name.StartsWith("Wheel")) { wheels.Add(r); continue; }
				for (int i = 0; i < 4; i++) if (r.name == "Body_LOD" + i) lv[i].Add(r);
				if (r.name == "Body_LOD3") r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			}
			LODGroup lg = go.GetComponent<LODGroup>(); if (lg == null) lg = go.AddComponent<LODGroup>();
			List<Renderer> l0 = new List<Renderer>(lv[0]); l0.AddRange(wheels);
			List<Renderer> l1 = new List<Renderer>(lv[1]); l1.AddRange(wheels);
			List<Renderer> l2 = new List<Renderer>(lv[2]); l2.AddRange(wheels);   // (wheels drop out with the last level)
			lg.SetLODs(new[] { new LOD(0.30f, l0.ToArray()), new LOD(0.10f, l1.ToArray()), new LOD(0.035f, l2.ToArray()), new LOD(0.006f, lv[3].ToArray()) });
			lg.fadeMode = LODFadeMode.None;
			string pf = Root + "/Resources/V20Vehicles/" + kv.Value + ".prefab";
			PrefabUtility.SaveAsPrefabAsset(go, pf);
			Bounds b = new Bounds(); bool any = false;
			foreach (Renderer r in lv[0]) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
			string msg = "TOSAKANA-V20VEH " + kv.Key + " -> " + pf + ": LOD triangles " + Tris(lv[0]) + "/" + Tris(lv[1]) + "/" + Tris(lv[2]) + "/" + Tris(lv[3]) + ", " + wheels.Count + " wheels, size " + b.size.ToString("0.00");
			Object.DestroyImmediate(go);
			AssetDatabase.SaveAssets();
			Debug.Log(msg);
		}
		AssetDatabase.SaveAssets();
	}

	static int Tris(List<Renderer> rs) { int t = 0; foreach (Renderer r in rs) { MeshFilter f = r.GetComponent<MeshFilter>(); if (f != null && f.sharedMesh != null) t += (int)(f.sharedMesh.triangles.Length / 3); } return t; }
}
