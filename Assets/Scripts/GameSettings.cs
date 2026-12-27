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

	public static void ResetToDefault()
	{
		Music = Effects = Voices = Mouse = 1f;
		InvertY = false;
		Quality = -1;
		Subtitles = 0;
	}

	// Low / Medium / High: Unity's quality levels (shadows, anti-aliasing...) and how far you see
	public static void ApplyQuality()
	{
		if (Quality < 0) return;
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
