using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Version 16: the Universal Render Pipeline (URP) with a GTA-style look:
// soft sun shadows over a long distance, ambient occlusion in corners, bloom on bright lights,
// ACES film colors, a warm white balance, and a real sky photo (Poly Haven HDRI).
public static partial class CityBuilder
{
	const string SettingsFolder = "Assets/Settings";
	static UniversalRenderPipelineAsset urp;

	static void SetupURP()
	{
		Folder("Assets", "Settings");
		string pipePath = SettingsFolder + "/Tosakana URP.asset";
		string rendererPath = SettingsFolder + "/Tosakana URP Renderer.asset";
		urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipePath);
		if (urp == null)
		{
			// URP's own way of making a renderer (it fills in all the shaders it needs)
			MethodInfo create = typeof(UniversalRenderPipelineAsset).GetMethod("CreateRendererAsset", BindingFlags.NonPublic | BindingFlags.Static);
			var data = (UniversalRendererData)create.Invoke(null, new object[] { rendererPath, RendererType.UniversalRenderer, false, "Renderer" });
			AddAmbientOcclusion(data);
			urp = UniversalRenderPipelineAsset.Create(data);
			AssetDatabase.CreateAsset(urp, pipePath);
		}
		// Forward+: many lights can touch the same road (the street lamps at night)
		ScriptableRendererData rendererData = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(rendererPath);
		if (rendererData != null)
		{
			SerializedObject rd = new SerializedObject(rendererData);
			rd.FindProperty("m_RenderingMode").intValue = (int)RenderingMode.ForwardPlus;
			rd.ApplyModifiedPropertiesWithoutUndo();
			EditorUtility.SetDirty(rendererData);
		}
		SerializedObject so = new SerializedObject(urp);
		so.FindProperty("m_SupportsHDR").boolValue = true;
		so.FindProperty("m_MSAA").intValue = 4;
		so.FindProperty("m_RequireDepthTexture").boolValue = true;
		so.FindProperty("m_MainLightShadowmapResolution").intValue = 4096;
		so.FindProperty("m_ShadowDistance").floatValue = 220f;
		so.FindProperty("m_ShadowCascadeCount").intValue = 4;
		so.FindProperty("m_SoftShadowsSupported").boolValue = true;
		so.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)LightRenderingMode.PerPixel;
		so.FindProperty("m_AdditionalLightsPerObjectLimit").intValue = 4;
		so.ApplyModifiedPropertiesWithoutUndo();
		EditorUtility.SetDirty(urp);

		// Use it everywhere: the project and every quality level
		GraphicsSettings.defaultRenderPipeline = urp;
		int level = QualitySettings.GetQualityLevel();
		for (int i = 0; i < QualitySettings.names.Length; i++)
		{
			QualitySettings.SetQualityLevel(i, false);
			QualitySettings.renderPipeline = urp;
		}
		QualitySettings.SetQualityLevel(level, false);
		AssetDatabase.SaveAssets();
	}

	// Screen-space ambient occlusion: soft dark corners where walls meet the ground
	static void AddAmbientOcclusion(UniversalRendererData data)
	{
		System.Type t = typeof(UniversalRendererData).Assembly.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion");
		if (t == null) return;
		var feature = (ScriptableRendererFeature)ScriptableObject.CreateInstance(t);
		feature.name = "Ambient Occlusion";
		AssetDatabase.AddObjectToAsset(feature, data);
		data.rendererFeatures.Add(feature);
		string guid;
		long localId;
		if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out guid, out localId))
		{
			FieldInfo map = typeof(ScriptableRendererData).GetField("m_RendererFeatureMap", BindingFlags.NonPublic | BindingFlags.Instance);
			if (map != null) ((List<long>)map.GetValue(data)).Add(localId);
		}
		SerializedObject so = new SerializedObject(feature);
		SerializedProperty intensity = so.FindProperty("m_Settings.Intensity");
		if (intensity != null) intensity.floatValue = 1.4f;
		SerializedProperty radius = so.FindProperty("m_Settings.Radius");
		if (radius != null) radius.floatValue = 0.4f;
		so.ApplyModifiedPropertiesWithoutUndo();
		EditorUtility.SetDirty(data);
	}

	// The film look: colors, bloom, a soft vignette
	static void MakePostProcessing()
	{
		string path = SettingsFolder + "/Tosakana Look.asset";
		AssetDatabase.DeleteAsset(path);
		VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
		AssetDatabase.CreateAsset(profile, path);

		Tonemapping tone = profile.Add<Tonemapping>(true);
		tone.mode.Override(TonemappingMode.ACES);
		Bloom bloom = profile.Add<Bloom>(true);
		bloom.threshold.Override(1.05f);
		bloom.intensity.Override(0.55f);
		bloom.scatter.Override(0.65f);
		ColorAdjustments color = profile.Add<ColorAdjustments>(true);
		color.postExposure.Override(0.35f);
		color.contrast.Override(14f);
		color.saturation.Override(6f);
		WhiteBalance white = profile.Add<WhiteBalance>(true);
		white.temperature.Override(9f);   // the warm tropical sun
		white.tint.Override(2f);
		Vignette vignette = profile.Add<Vignette>(true);
		vignette.intensity.Override(0.2f);
		vignette.smoothness.Override(0.45f);
		ShadowsMidtonesHighlights smh = profile.Add<ShadowsMidtonesHighlights>(true);
		smh.shadows.Override(new Vector4(0.95f, 0.98f, 1.05f, -0.02f));   // a little blue in the shadows
		smh.highlights.Override(new Vector4(1.04f, 1.0f, 0.94f, 0f));     // a little gold in the light
		foreach (VolumeComponent c in profile.components)
		{
			c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
			AssetDatabase.AddObjectToAsset(c, profile);
		}
		EditorUtility.SetDirty(profile);
		AssetDatabase.SaveAssets();

		GameObject go = new GameObject("Post Processing (GTA look)");
		Volume v = go.AddComponent<Volume>();
		v.isGlobal = true;
		v.sharedProfile = profile;
		v.priority = 1;
	}

	static void CameraLook(Camera cam, bool post)
	{
		UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
		data.renderPostProcessing = post;
		data.antialiasing = post ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.None;
		data.antialiasingQuality = AntialiasingQuality.High;
		data.renderShadows = post;
	}

	// A real sky: Poly Haven's partly cloudy sky photo (DayNight makes it dark at night)
	static void SkyPhoto()
	{
		string hdr = "Assets/Textures/PolyHaven/sky_hdri.hdr";
		TextureImporter imp = AssetImporter.GetAtPath(hdr) as TextureImporter;
		if (imp != null && imp.textureShape != TextureImporterShape.Texture2D)
		{
			imp.textureShape = TextureImporterShape.Texture2D;
			imp.SaveAndReimport();
		}
		Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(hdr);
		if (tex == null) return;
		Material sky = new Material(Shader.Find("Skybox/Panoramic"));
		sky.SetTexture("_MainTex", tex);
		sky.SetFloat("_Exposure", 1.15f);
		sky.SetFloat("_Rotation", 40f);
		RenderSettings.skybox = SaveMat(sky, "Sky Photo");
	}

	// ---------- URP materials ----------
	static Shader LitShader { get { return Shader.Find("Universal Render Pipeline/Lit"); } }
	static Shader UnlitShader { get { return Shader.Find("Universal Render Pipeline/Unlit"); } }

	static void SetTransparent(Material m)
	{
		m.SetFloat("_Surface", 1f);
		m.SetFloat("_Blend", 0f);
		m.SetOverrideTag("RenderType", "Transparent");
		m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
		m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
		m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
		m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
		m.SetFloat("_ZWrite", 0f);
		m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
		m.renderQueue = (int)RenderQueue.Transparent;
		m.SetShaderPassEnabled("ShadowCaster", false);
		m.SetShaderPassEnabled("DepthOnly", false);
	}

	static void SetCutout(Material m, float cutoff)
	{
		m.SetFloat("_AlphaClip", 1f);
		m.SetFloat("_Cutoff", cutoff);
		m.EnableKeyword("_ALPHATEST_ON");
		m.SetOverrideTag("RenderType", "TransparentCutout");
		m.renderQueue = (int)RenderQueue.AlphaTest;
	}

	// A photo-textured material laid by world position (ground, roads, sidewalks, grass...)
	static Material GroundMat(string name, string photo, float metersPerTile, Color tint, float smooth, float bump = 1f)
	{
		Material m = new Material(Shader.Find("Tosakana/Ground"));
		m.color = tint;
		m.mainTexture = Photo(photo + "_albedo");
		m.SetTexture("_BumpMap", PhotoNormal(photo + "_normal"));
		m.SetFloat("_BumpScale", bump);
		m.SetFloat("_Scale", 1f / metersPerTile);
		m.SetFloat("_Smoothness", smooth);
		return SaveMat(m, name);
	}

	static Texture2D Photo(string name)
	{
		string path = "Assets/Textures/PolyHaven/" + name + ".jpg";
		TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
		if (imp != null && (imp.textureType != TextureImporterType.Default || imp.anisoLevel < 4))
		{
			imp.textureType = TextureImporterType.Default;
			imp.anisoLevel = 8;
			imp.SaveAndReimport();
		}
		return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
	}

	static Texture2D PhotoNormal(string name)
	{
		string path = "Assets/Textures/PolyHaven/" + name + ".jpg";
		TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
		if (imp != null && imp.textureType != TextureImporterType.NormalMap)
		{
			imp.textureType = TextureImporterType.NormalMap;
			imp.anisoLevel = 8;
			imp.SaveAndReimport();
		}
		return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
	}
}
