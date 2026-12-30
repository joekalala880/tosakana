using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Version 17: the realistic Congolese characters made in MetaHuman Creator (Unreal 5.7) and exported as FBX.
// The files live in Assets/ThirdParty/MetaHumans (not in git: MetaHuman assets may only be shared inside a game).
// Tools > Tosakana > Set Up MetaHumans: import settings, URP materials (skin, eyes, hair cards), and one prefab
// per person (body + face + outfit + hair + eyebrows on one skeleton).
public static class MetaHumanSetup
{
	const string Root = "Assets/ThirdParty/MetaHumans";
	public static readonly string[] People = { "Joel", "Nzola" };

	[MenuItem("Tools/Tosakana/Set Up MetaHumans")]
	public static void SetUp()
	{
		if (!AssetDatabase.IsValidFolder(Root)) { Debug.LogWarning("TOSAKANA-MH: no " + Root + " (export the MetaHumans from Unreal first)"); return; }
		foreach (string p in People) SetUpPerson(p);
		// the list the game loads at run time (Resources, inside the git-ignored ThirdParty folder)
		if (!AssetDatabase.IsValidFolder(Root + "/Resources")) AssetDatabase.CreateFolder(Root, "Resources");
		string libPath = Root + "/Resources/MetaHumanLibrary.asset";
		MetaHumanLibrary lib = AssetDatabase.LoadAssetAtPath<MetaHumanLibrary>(libPath);
		if (lib == null) { lib = ScriptableObject.CreateInstance<MetaHumanLibrary>(); AssetDatabase.CreateAsset(lib, libPath); }
		lib.man = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Joel/MetaHuman Joel.prefab");
		lib.woman = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Nzola/MetaHuman Nzola.prefab");
		EditorUtility.SetDirty(lib);
		AssetDatabase.SaveAssets();
		Debug.Log("TOSAKANA-MH library: man " + (lib.man != null) + ", woman " + (lib.woman != null));
	}

	static void SetUpPerson(string person)
	{
		string dir = Root + "/" + person;
		if (!AssetDatabase.IsValidFolder(dir)) return;
		// 1. Import settings: centimeters to meters, keep the skeleton, no animation in these files
		foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { dir }))
		{
			string path = AssetDatabase.GUIDToAssetPath(guid);
			ModelImporter mi = AssetImporter.GetAtPath(path) as ModelImporter;
			if (mi == null) continue;
			bool changed = false;
			if (!mi.useFileScale || mi.globalScale != 1f) { mi.useFileScale = true; mi.globalScale = 1f; changed = true; }
			if (mi.importAnimation) { mi.importAnimation = false; changed = true; }
			if (mi.materialImportMode != ModelImporterMaterialImportMode.None) { mi.materialImportMode = ModelImporterMaterialImportMode.None; changed = true; }
			if (mi.importBlendShapes != path.Contains("FaceMesh")) { mi.importBlendShapes = path.Contains("FaceMesh"); changed = true; }
			// (the Humanoid avatar is built later from the finished skeleton: the body file has no head bone)
			if (path.Contains("BodyMesh") && mi.animationType != ModelImporterAnimationType.Generic)
			{
				mi.animationType = ModelImporterAnimationType.Generic;
				changed = true;
			}
			if (changed) mi.SaveAndReimport();
		}
		foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir + "/Textures" }))
		{
			string path = AssetDatabase.GUIDToAssetPath(guid);
			TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
			if (ti == null) continue;
			bool normal = path.EndsWith("_N_VT.png") || path.EndsWith("_N.png") || path.EndsWith("_Normal.png") || path.Contains("Tangent");
			bool changed = false;
			if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; changed = true; }
			if (ti.maxTextureSize > 2048) { ti.maxTextureSize = 2048; changed = true; }
			if (changed) ti.SaveAndReimport();
		}

		// 2. Materials (URP Lit)
		Folder(dir, "Materials");
		Material skinBody = Lit(dir, person + " Skin Body", Tex(dir, "T_Body_BC_VT"), Tex(dir, "T_Body_N_VT"), 0.35f);
		Material skinHead = Lit(dir, person + " Skin Head", Tex(dir, "T_Head_LOD1_BC_VT"), Tex(dir, "T_Head_LOD1_N_VT"), 0.4f);
		// the face has 9 pieces: 0 skin, 1 teeth, 2 saliva, 3 left eye, 4 right eye, 5 eye shell (clear),
		// 6 eyelashes, 7 eye edge (clear), 8 cartilage (skin)
		Material eyes = Lit(dir, person + " Eyes", Tex(dir, "DCC_Eyes_Color") ?? Tex(dir, "T_EyeScleraL_BC"), null, 0.85f);
		Material teeth = Lit(dir, person + " Teeth", Tex(dir, "DCC_Teeth_Color"), null, 0.35f); teeth.SetColor("_BaseColor", new Color(0.58f, 0.575f, 0.56f));   // (inside the mouth there is less light: pure white teeth glowed in the shade)
		Material lashes = HairCards(dir, person + " Eyelashes", Tex(dir, "DCC_Eyelashes_Color"));
		Material clear = Lit(dir, person + " Clear", null, null, 0f);
		clear.SetFloat("_Surface", 1f);
		clear.SetOverrideTag("RenderType", "Transparent");
		clear.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
		clear.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
		clear.SetFloat("_ZWrite", 0f);
		clear.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
		clear.renderQueue = (int)RenderQueue.Transparent;
		clear.color = new Color(1, 1, 1, 0f);
		Material[] facePieces = { skinHead, teeth, clear, eyes, eyes, clear, lashes, clear, skinHead };
		Material hair = HairCards(dir, person + " Hair", FirstTex(dir, "Hair_", "_CardsAtlas_Attribute"));
		Material brows = HairCards(dir, person + " Brows", FirstTex(dir, "Eyebrows_", "_CardsAtlas_Attribute"));
		Material shirt = Lit(dir, person + " Shirt", null, null, 0.15f);
		shirt.color = new Color(0.92f, 0.92f, 0.9f);
		Material trousers = Lit(dir, person + " Trousers", null, null, 0.2f);
		trousers.color = new Color(0.12f, 0.13f, 0.17f);
		// Version 17: real clothes from Fab (Textures/Clothing): a top, trousers and shoes, each with its own fabric normal map
		Material top = null, bottom = null, shoes = null;
		if (AssetDatabase.IsValidFolder(dir + "/Textures/Clothing"))
		{
			bool joel = person == "Joel";
			top = Lit(dir, person + " Top", null, ClothTex(dir, joel ? "top_hoodie_N" : "techwear_bodyShapeH_Jacket_Normal"), 0.12f);
			top.color = joel ? new Color(0.11f, 0.11f, 0.12f) : new Color(0.15f, 0.16f, 0.14f);
			bottom = Lit(dir, person + " Bottom", joel ? ClothTex(dir, "btm_jeans_nrm_D") : null, ClothTex(dir, joel ? "btm_jeans_nrm_N" : "techwear_Pants_Normal"), 0.18f);
			bottom.color = joel ? Color.white : new Color(0.08f, 0.08f, 0.09f);
			shoes = Lit(dir, person + " Shoes", null, ClothTex(dir, joel ? "shs_casualsneakers_N" : "techwear_Shoes_Normal"), 0.35f);
			shoes.color = joel ? new Color(0.9f, 0.9f, 0.88f) : new Color(0.06f, 0.06f, 0.07f);
		}

		// 3. One prefab. The BODY skeleton is the base (legs, arms, fingers); the face file's extra facial bones
		//    are grafted onto it under the same parents, then face, body and outfit all use one skeleton.
		GameObject body = Load(dir, "SKM_MH_" + person + "_BodyMesh");
		GameObject face = Load(dir, "SKM_MH_" + person + "_FaceMesh");
		if (body == null || face == null) { Debug.LogWarning("TOSAKANA-MH: missing body or face for " + person); return; }
		GameObject root = Object.Instantiate(body);
		root.name = "MetaHuman " + person;
		Dictionary<string, Transform> byName = new Dictionary<string, Transform>();
		foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) { string k = t.name.ToLowerInvariant(); if (!byName.ContainsKey(k)) byName[k] = t; }
		foreach (SkinnedMeshRenderer smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
		{
			smr.name = "Body";
			Material[] bm = new Material[smr.sharedMesh.subMeshCount];
			for (int m = 0; m < bm.Length; m++) bm[m] = skinBody;
			smr.sharedMaterials = bm;
		}
		// graft the facial bones (in hierarchy order, so a parent always exists before its children)
		GameObject faceInst = Object.Instantiate(face);
		int grafted = 0;
		foreach (Transform t in faceInst.GetComponentsInChildren<Transform>(true))
		{
			string k = t.name.ToLowerInvariant();
			if (byName.ContainsKey(k) || t.parent == null || t == faceInst.transform) continue;
			if (t.GetComponent<Renderer>() != null) continue;
			Transform parent;
			if (!byName.TryGetValue(t.parent.name.ToLowerInvariant(), out parent)) continue;
			GameObject bone = new GameObject(t.name);
			bone.transform.SetParent(parent, false);
			bone.transform.localPosition = t.localPosition;
			bone.transform.localRotation = t.localRotation;
			bone.transform.localScale = t.localScale;
			byName[k] = bone.transform;
			grafted++;
		}
		int attached = 0, missing = 0;
		System.Action<GameObject, string> attach = (GameObject inst, string kind) =>
		{
			foreach (SkinnedMeshRenderer smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
			{
				Transform[] mapped = new Transform[smr.bones.Length];
				for (int i = 0; i < smr.bones.Length; i++)
				{
					Transform t = null;
					if (smr.bones[i] != null) byName.TryGetValue(smr.bones[i].name.ToLowerInvariant(), out t);
					if (t == null) { missing++; t = root.transform; }
					mapped[i] = t;
				}
				GameObject holder = new GameObject(kind);
				holder.transform.SetParent(root.transform, false);
				SkinnedMeshRenderer copy = holder.AddComponent<SkinnedMeshRenderer>();
				copy.sharedMesh = smr.sharedMesh;
				// the clothes sit a few millimetres further out, so the skin under them never shows through when arms and legs bend
				if (kind.StartsWith("Outfit")) copy.sharedMesh = Inflated(smr.sharedMesh, dir + "/" + person + " " + kind + " Mesh.asset", 0.006f);
				copy.bones = mapped;
				Transform rb = null;
				if (smr.rootBone != null) byName.TryGetValue(smr.rootBone.name.ToLowerInvariant(), out rb);
				copy.rootBone = rb != null ? rb : root.transform;
				copy.localBounds = smr.localBounds;
				Material[] mats = new Material[smr.sharedMesh.subMeshCount];
				if (kind.StartsWith("Outfit") && top != null)
				{
					// each piece by where it sits on the body: top (upper body), trousers, shoes (at the feet)
					for (int m = 0; m < mats.Length; m++)
					{
						float c = smr.sharedMesh.GetSubMesh(m).bounds.center.z;
						float f = Mathf.InverseLerp(outfitMinZ, outfitMaxZ, c);
						mats[m] = f > 0.55f ? top : f < 0.13f ? shoes : bottom;
						Debug.Log("TOSAKANA-MH " + person + " " + kind + " piece " + m + " at " + f.ToString("0.00") + " -> " + mats[m].name);
					}
					copy.sharedMaterials = mats;
					copy.quality = SkinQuality.Bone4;
					attached++;
					continue;
				}
				// the outfit's pieces come in any order: the one higher on the body is the shirt
				int shirtPiece = 0;
				if (kind == "Outfit")
					for (int m = 1; m < smr.sharedMesh.subMeshCount; m++)
						if (smr.sharedMesh.GetSubMesh(m).bounds.center.z > smr.sharedMesh.GetSubMesh(shirtPiece).bounds.center.z) shirtPiece = m;
				for (int m = 0; m < mats.Length; m++)
					mats[m] = kind == "Face" ? facePieces[Mathf.Min(m, facePieces.Length - 1)] : (m == shirtPiece ? shirt : trousers);
				copy.sharedMaterials = mats;
				copy.quality = SkinQuality.Bone4;
				attached++;
			}
		};
		attach(faceInst, "Face");
		Object.DestroyImmediate(faceInst);
		// every outfit file (MH_<person>_Outfits, _Outfits_2, ...): one garment each, or several pieces in one
		List<GameObject> outfitSrcs = new List<GameObject>();
		for (int k = 1; k <= 8; k++)
		{
			GameObject src = Load(dir, "MH_" + person + "_Outfits" + (k == 1 ? "" : "_" + k));
			if (src != null) outfitSrcs.Add(src);
		}
		outfitMinZ = float.MaxValue; outfitMaxZ = float.MinValue;
		foreach (GameObject src in outfitSrcs)
			foreach (SkinnedMeshRenderer r in src.GetComponentsInChildren<SkinnedMeshRenderer>(true))
				for (int m = 0; m < r.sharedMesh.subMeshCount; m++)
				{
					Bounds b = r.sharedMesh.GetSubMesh(m).bounds;
					outfitMinZ = Mathf.Min(outfitMinZ, b.min.z); outfitMaxZ = Mathf.Max(outfitMaxZ, b.max.z);
				}
		for (int k = 0; k < outfitSrcs.Count; k++)
		{
			GameObject o = Object.Instantiate(outfitSrcs[k]);
			attach(o, k == 0 ? "Outfit" : "Outfit " + (k + 1));
			Object.DestroyImmediate(o);
		}

		// hair cards and eyebrows: static meshes in the character's space; they then follow the head bone
		Transform head = null;
		byName.TryGetValue("head", out head);
		if (head == null) foreach (var kv in byName) if (kv.Key.EndsWith("head") && !kv.Key.Contains("facial")) { head = kv.Value; break; }
		foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { dir }))
		{
			string path = AssetDatabase.GUIDToAssetPath(guid);
			string file = Path.GetFileNameWithoutExtension(path);
			if (!file.StartsWith("Hair_") && !file.StartsWith("Eyebrows_")) continue;
			GameObject inst = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
			inst.name = file.StartsWith("Hair_") ? "Hair" : "Eyebrows";
			// the cards are modeled in the character's space (about 1.8 m up); the file's child already has the
			// axis fix, so the root goes in at zero, then the hair follows the head bone (keeping where it is)
			inst.transform.SetParent(root.transform, false);
			inst.transform.localPosition = Vector3.zero;
			inst.transform.localRotation = Quaternion.identity;
			inst.transform.localScale = Vector3.one;
			if (head != null) inst.transform.SetParent(head, true);
			foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
			{
				r.sharedMaterial = file.StartsWith("Hair_") ? hair : brows;
				r.shadowCastingMode = file.StartsWith("Hair_") ? ShadowCastingMode.On : ShadowCastingMode.Off;
			}
			attached++;
		}

		// remove the body FBX's own extra objects that are not the skeleton or meshes we use
		string prefabPath = dir + "/MetaHuman " + person + ".prefab";
		// the Humanoid avatar, built from the finished skeleton (body + grafted head) with an explicit bone map
		// the FBX root carries Unreal's axis turn (-90 on X); move it down into the children so the prefab root is upright
		// (Unity's Humanoid reads "up" from the root: with the turn left on the root the person would lie on their back)
		List<Transform> kids = new List<Transform>();
		foreach (Transform c in root.transform) kids.Add(c);
		foreach (Transform c in kids) c.SetParent(null, true);
		root.transform.rotation = Quaternion.identity; root.transform.localScale = Vector3.one;
		foreach (Transform c in kids) c.SetParent(root.transform, true);
		Avatar avatar = BuildAvatar(root, dir + "/" + person + " Avatar.asset");
		Animator anim = root.GetComponent<Animator>();
		if (anim == null) anim = root.AddComponent<Animator>();
		anim.avatar = avatar;
		anim.applyRootMotion = false;
		anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
		if (root.GetComponent<MetaHumanMotion>() == null) root.AddComponent<MetaHumanMotion>();
		Debug.Log("TOSAKANA-MH " + person + " avatar: " + (avatar != null ? (avatar.isHuman ? "Humanoid OK" : "not human") + (avatar.isValid ? ", valid" : ", INVALID") : "none"));
		int boneCount = root.GetComponentsInChildren<Transform>(true).Length;
		PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
		Object.DestroyImmediate(root);
		Debug.Log("TOSAKANA-MH " + person + ": " + grafted + " facial bones grafted, prefab with " + boneCount + " bones, " + attached + " parts, " + missing + " bones not found, head bone " + (head != null ? head.name : "none"));
	}

	static Mesh Inflated(Mesh src, string path, float amount)
	{
		Mesh m = Object.Instantiate(src);
		m.name = Path.GetFileNameWithoutExtension(path);
		m.vertices = MetaHumanClothes.Wider(src, amount);   // (seams stay closed; afterwards run Tools > Tosakana > Close Seams And Feet)
		m.RecalculateBounds();
		AssetDatabase.DeleteAsset(path);
		AssetDatabase.CreateAsset(m, path);
		return m;
	}

	// Unreal / MetaHuman bone names -> Unity's human bones
	static readonly string[,] HumanMap =
	{
		{ "Hips", "pelvis" }, { "Spine", "spine_01" }, { "Chest", "spine_03" }, { "UpperChest", "spine_05" },
		{ "Neck", "neck_01" }, { "Head", "head" },
		{ "LeftShoulder", "clavicle_l" }, { "LeftUpperArm", "upperarm_l" }, { "LeftLowerArm", "lowerarm_l" }, { "LeftHand", "hand_l" },
		{ "RightShoulder", "clavicle_r" }, { "RightUpperArm", "upperarm_r" }, { "RightLowerArm", "lowerarm_r" }, { "RightHand", "hand_r" },
		{ "LeftUpperLeg", "thigh_l" }, { "LeftLowerLeg", "calf_l" }, { "LeftFoot", "foot_l" }, { "LeftToes", "ball_l" },
		{ "RightUpperLeg", "thigh_r" }, { "RightLowerLeg", "calf_r" }, { "RightFoot", "foot_r" }, { "RightToes", "ball_r" },
	};

	static Avatar BuildAvatar(GameObject root, string path)
	{
		Dictionary<string, Transform> all = new Dictionary<string, Transform>();
		foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (!all.ContainsKey(t.name)) all[t.name] = t;
		List<HumanBone> human = new List<HumanBone>();
		for (int i = 0; i < HumanMap.GetLength(0); i++)
		{
			if (!all.ContainsKey(HumanMap[i, 1])) { Debug.LogWarning("TOSAKANA-MH: no bone " + HumanMap[i, 1]); continue; }
			HumanBone hb = new HumanBone { humanName = HumanMap[i, 0], boneName = HumanMap[i, 1] };
			hb.limit.useDefaultValues = true;
			human.Add(hb);
		}
		// Unity's Humanoid expects the reference pose to be a T-pose; MetaHumans stand in an A-pose, so pose the limbs
		// straight out (arms sideways, legs down), record that pose for the avatar, then put the A-pose back.
		Transform[] bones = root.GetComponentsInChildren<Transform>(true);
		Quaternion[] keep = new Quaternion[bones.Length];
		for (int i = 0; i < bones.Length; i++) keep[i] = bones[i].localRotation;
		System.Action<string, string, Vector3> aim = (b, c, dir) =>
		{
			if (!all.ContainsKey(b) || !all.ContainsKey(c)) return;
			Transform bt = all[b];
			bt.rotation = Quaternion.FromToRotation(all[c].position - bt.position, dir) * bt.rotation;
		};
		foreach (string side in new[] { "l", "r" })
		{
			Vector3 outward = side == "l" ? Vector3.left : Vector3.right;   // the person faces +Z, their left is -X
			aim("upperarm_" + side, "lowerarm_" + side, outward);
			aim("lowerarm_" + side, "hand_" + side, outward);
			aim("hand_" + side, "middle_01_" + side, outward);
			aim("thigh_" + side, "calf_" + side, Vector3.down);
			aim("calf_" + side, "foot_" + side, Vector3.down);
		}
		List<SkeletonBone> skel = new List<SkeletonBone>();
		foreach (Transform t in bones)
			skel.Add(new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale });
		for (int i = 0; i < bones.Length; i++) bones[i].localRotation = keep[i];
		HumanDescription d = new HumanDescription
		{
			human = human.ToArray(), skeleton = skel.ToArray(),
			upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f,
			armStretch = 0.05f, legStretch = 0.05f, feetSpacing = 0f, hasTranslationDoF = false,
		};
		Avatar a = AvatarBuilder.BuildHumanAvatar(root, d);
		a.name = Path.GetFileNameWithoutExtension(path);
		AssetDatabase.DeleteAsset(path);
		AssetDatabase.CreateAsset(a, path);
		return a;
	}

	// ---------- helpers ----------
	static void Folder(string parent, string name) { if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name); }

	static GameObject Load(string dir, string file) { return AssetDatabase.LoadAssetAtPath<GameObject>(dir + "/" + file + ".fbx"); }

	static float outfitMinZ, outfitMaxZ;
	static Texture2D ClothTex(string dir, string name) { return AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Textures/Clothing/" + name + ".png"); }
	static Texture2D Tex(string dir, string name) { return AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Textures/" + name + ".png"); }

	static Texture2D FirstTex(string dir, string start, string end)
	{
		foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir + "/Textures" }))
		{
			string p = AssetDatabase.GUIDToAssetPath(guid);
			string f = Path.GetFileNameWithoutExtension(p);
			if (f.Contains(start) && f.EndsWith(end)) return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
		}
		return null;
	}

	static Material Lit(string dir, string name, Texture2D albedo, Texture2D normal, float smooth)
	{
		Material m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
		if (albedo != null) m.SetTexture("_BaseMap", albedo);
		if (normal != null) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
		m.SetFloat("_Smoothness", smooth);
		return Save(dir, name, m);
	}

	// Hair cards: alpha-cut strips of hair (the attribute atlas holds the coverage in its red channel)
	static Material HairCards(string dir, string name, Texture2D atlas)
	{
		Material m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
		m.color = new Color(0.035f, 0.03f, 0.028f);
		if (atlas != null) m.SetTexture("_BaseMap", atlas);
		m.SetFloat("_AlphaClip", 1f);
		m.SetFloat("_Cutoff", 0.35f);
		m.EnableKeyword("_ALPHATEST_ON");
		m.SetFloat("_Cull", 0f);   // both sides of each strip
		m.SetFloat("_Smoothness", 0.45f);
		m.renderQueue = (int)RenderQueue.AlphaTest;
		return Save(dir, name, m);
	}

	static Material Save(string dir, string name, Material m)
	{
		string path = dir + "/Materials/" + name + ".mat";
		m.name = name;   // (CopySerialized copies the name too)
		Material old = AssetDatabase.LoadAssetAtPath<Material>(path);
		if (old != null) { EditorUtility.CopySerialized(m, old); return old; }
		AssetDatabase.CreateAsset(m, path);
		return m;
	}

	static void Paint(GameObject go, Material a, Material b)
	{
		foreach (SkinnedMeshRenderer r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
		{
			Material[] mats = new Material[r.sharedMesh != null ? r.sharedMesh.subMeshCount : 1];
			for (int i = 0; i < mats.Length; i++) mats[i] = i == 0 ? a : b;
			r.sharedMaterials = mats;
		}
	}
}
