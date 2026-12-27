using UnityEngine;

// Version 15: your settings (pause menu → Settings). Remembered for next time.
public static class GameSettings
{
	public static float Music = 1f;       // the car radio
	public static float Effects = 1f;     // horn, punches, engine...
	public static float Voices = 1f;      // Lingala lines
	public static float Mouse = 1f;       // camera speed
	public static bool InvertY;
	public static int Quality = -1;       // -1 = Unity's default for this computer
	public static int Subtitles;          // Version 19: which subtitle languages (SubtitleNames)
	public static readonly string[] SubtitleNames = { "All 3", "Lingala+FR", "Lingala+EN", "Lingala", "Français", "English" };
	public static bool ShowLingala => Subtitles <= 3;
	public static bool ShowFrench => Subtitles == 0 || Subtitles == 1 || Subtitles == 4;
	public static bool ShowEnglish => Subtitles == 0 || Subtitles == 2 || Subtitles == 5;

	public static readonly string[] QualityNames = { "Low", "Medium", "High" };
	static bool loaded;

	public static void Load(bool graphics = true)   // graphics false: read the choice but leave this scene's own graphics level
	{
		if (loaded) { if (graphics && !Application.isBatchMode) ApplyQuality(); return; }
		loaded = true;
		if (Application.isBatchMode) return;   // the automatic checks use the defaults
		Music = PlayerPrefs.GetFloat("Tosakana.Music", 1f);
		Effects = PlayerPrefs.GetFloat("Tosakana.Effects", 1f);
		Voices = PlayerPrefs.GetFloat("Tosakana.Voices", 1f);
		Mouse = PlayerPrefs.GetFloat("Tosakana.Mouse", 1f);
		InvertY = PlayerPrefs.GetInt("Tosakana.InvertY", 0) == 1;
		Quality = PlayerPrefs.GetInt("Tosakana.Quality", -1);
		if (!PlayerPrefs.HasKey("Tosakana.Quality")) FirstStart();
		Subtitles = Mathf.Clamp(PlayerPrefs.GetInt("Tosakana.Subtitles", 0), 0, SubtitleNames.Length - 1);
		if (graphics) ApplyQuality();
	}

	public static void Save(bool graphics = true)
	{
		if (graphics) ApplyQuality();
		if (Application.isBatchMode) return;
		PlayerPrefs.SetFloat("Tosakana.Music", Music);
		PlayerPrefs.SetFloat("Tosakana.Effects", Effects);
		PlayerPrefs.SetFloat("Tosakana.Voices", Voices);
		PlayerPrefs.SetFloat("Tosakana.Mouse", Mouse);
		PlayerPrefs.SetInt("Tosakana.InvertY", InvertY ? 1 : 0);
		PlayerPrefs.SetInt("Tosakana.Quality", Quality);
		PlayerPrefs.SetInt("Tosakana.Subtitles", Subtitles);
		PlayerPrefs.Save();
	}

	// V20: the first time the game starts on a computer, it picks Low, Medium or High for that computer (the player can
	// change it in the pause menu at any time). Modest laptops (integrated Intel or AMD graphics, or under 12 GB of memory)
	// start on Low so they can reach 30 FPS; strong ones (Apple M chips, or 6 GB+ of graphics memory) on High.
	public static string FirstStartReason { get; private set; }
	public static int ChooseFor(string gpu, int gpuMB, int ramMB, int threads)
	{
		string g = (gpu ?? "").ToLowerInvariant();
		bool apple = g.Contains("apple");
		bool integrated = !apple && (g.Contains("intel") || g.Contains("vega") || g.Contains("radeon(tm) graphics") || g.Contains("uhd") || g.Contains("iris"));
		if (integrated || ramMB < 12000 || threads < 4) return 0;
		// Apple chips share memory with the graphics: an 8 GB M1 is a modest computer. High only with 16 GB+ and 10+ threads.
		if (apple) return ramMB >= 16000 && threads >= 10 ? 2 : 1;
		if (gpuMB >= 6000) return 2;
		return 1;
	}
	static void FirstStart()
	{
		Quality = ChooseFor(SystemInfo.graphicsDeviceName, SystemInfo.graphicsMemorySize, SystemInfo.systemMemorySize, SystemInfo.processorCount);
		FirstStartReason = SystemInfo.graphicsDeviceName + ", " + SystemInfo.graphicsMemorySize + " MB graphics, " + SystemInfo.systemMemorySize + " MB memory, " + SystemInfo.processorCount + " threads";
		Debug.Log("TOSAKANA-SETTINGS first start on this computer: graphics " + QualityNames[Quality] + " (" + FirstStartReason + ")");
		PlayerPrefs.SetInt("Tosakana.Quality", Quality);
		PlayerPrefs.Save();
	}

	public static void ResetToDefault()
	{
		Music = Effects = Voices = Mouse = 1f;
		InvertY = false;
		Quality = -1;
		Subtitles = 0;
	}

	// V20: what each level changes. High is the full game as designed; Medium and Low are for slower computers.
	//                       Low      Medium   High
	//  shadows              80 m, 2  150 m, 2 220 m, 4 cascades; vegetation casts shadows from Medium up
	//  textures             half     full     full
	//  anti-aliasing        off      2x       4x
	//  detail / far world   0.62x    0.8x     1.1 km / 3.2 km; detailed houses to 400 / 520 / 650 m
	//  close-up people      25 m     35 m     45 m (MetaHumans; farther away the lighter crowd body)
	//  traffic, pedestrians 55 %     80 %     80 cars, 110 people
	public static int Level { get { return Quality < 0 ? 2 : Quality; } }
	public static float Share { get { return Level == 2 ? 1f : Level == 1 ? 0.8f : 0.55f; } }
	public static float Reach { get { return Level == 2 ? 1f : Level == 1 ? 0.8f : 0.62f; } }

	// Low / Medium / High: Unity's quality levels (shadows, anti-aliasing...) and how far you see
	public static void ApplyQuality()
	{
		if (Quality < 0) return;
		ApplyQualityLevelOnly();   // (first: a Unity quality level resets anti-aliasing and shadows)
		ApplyRendering();
		ApplyWorld();
	}

	static void ApplyRendering()
	{
		var urp2 = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
		QualitySettings.globalTextureMipmapLimit = Level == 0 ? 1 : 0;
		QualitySettings.vSyncCount = 1;   // (V20: the Low and Very Low levels had no vsync: 280+ fps, a hot Mac and torn frames)
		if (urp2 != null)
		{
			urp2.shadowCascadeCount = Level == 2 ? 4 : 2;
			urp2.msaaSampleCount = Level == 2 ? 4 : Level == 1 ? 2 : 1;
		}
	}

	// the systems that exist now take the level; the ones made later read it when they start
	public static void ApplyWorld()
	{
		if (GombeLife.Instance != null) GombeLife.Instance.ApplyGraphics();
		if (KinshasaWorld.Instance != null) KinshasaWorld.Instance.ApplyGraphics();
		if (HouseKit.Instance != null) HouseKit.Instance.ApplyGraphics();
		if (MetaHumanCast.Instance != null) MetaHumanCast.Instance.range = Level == 2 ? 45f : Level == 1 ? 35f : 25f;
		ApplyVegetation();
	}

	static readonly System.Collections.Generic.List<Renderer> plants = new System.Collections.Generic.List<Renderer>();
	static int plantsScene = -1;
	static void ApplyVegetation()
	{
		int sc = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
		if (plantsScene != sc)
		{
			plants.Clear(); plantsScene = sc;
			foreach (Transform t in Object.FindObjectsOfType<Transform>())
				if (t.name == "Palm Tree" || t.name == "Mango Tree") plants.AddRange(t.GetComponentsInChildren<Renderer>(true));
		}
		var mode = Level == 0 ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
		foreach (Renderer r in plants) if (r != null) r.shadowCastingMode = mode;
	}

	static void ApplyQualityLevelOnly()
	{
		int levels = QualitySettings.names.Length;
		int level = Quality == 0 ? 0 : Quality == 1 ? levels / 2 : levels - 1;
		QualitySettings.SetQualityLevel(level, true);
		float shadows = Quality == 0 ? 80f : Quality == 1 ? 150f : 220f;
		QualitySettings.shadowDistance = shadows;
		var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
		if (urp != null) urp.shadowDistance = shadows;   // Version 16: URP keeps its own shadow distance
		Camera cam = Camera.main;
		if (cam != null) cam.farClipPlane = Quality == 0 ? 700f : 1500f;
	}
}
