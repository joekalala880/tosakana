using UnityEngine;
using UnityEngine.UI;

// The sun goes around: morning, afternoon, sunset, night, sunrise. One full day takes about 12 minutes.
// At night the windows glow, the street lamps shine, and your car turns its headlights on.
public class DayNight : MonoBehaviour
{
	public Light sun;
	public static bool Hold;                // (the tests: the clock stands still, so pictures and times can be compared)
	public float dayMinutes = 12f;          // real minutes for one full day
	[Range(0, 24)] public float hour = 9f;  // starts in the morning
	public Material lampGlow;               // street lamp bulbs
	public Light carLights;                 // your car's headlights (follows the car you drive)
	public Light[] streetLights;            // Version 16: real lights in the boulevard lamps
	bool lampsOn;
	public Text clockText;

	public bool IsNight { get { return hour < 6f || hour > 19f; } }
	public float Darkness { get; private set; }   // 0 = full day, 1 = deep night
	public float WindowGlow { get { return Shader.GetGlobalFloat("_TosakanaNight"); } }

	static readonly Color daySky = new Color(0.55f, 0.62f, 0.74f), nightSky = new Color(0.22f, 0.26f, 0.4f);   // Version 16: moonlight you can see by
	static readonly Color dayFog = new Color(0.74f, 0.77f, 0.8f), duskFog = new Color(0.95f, 0.6f, 0.4f), nightFog = new Color(0.08f, 0.09f, 0.15f);
	static readonly Color daySun = new Color(1f, 0.95f, 0.84f), duskSun = new Color(1f, 0.55f, 0.3f), moon = new Color(0.55f, 0.65f, 1f);

	void Start()
	{
		RenderSettings.sun = sun;
		// A copy of the lamp material, so playing does not change the saved one
		if (lampGlow != null)
		{
			Material saved = lampGlow;
			savedLamp = saved;
			lampGlow = new Material(saved);
			foreach (Renderer r in FindObjectsOfType<Renderer>())
				if (r.sharedMaterial == saved) r.sharedMaterial = lampGlow;
		}
		Apply();
	}

	float skyExposure = -1f;
	[Tooltip("How bright the sky photo is in the day (the saved material is never read for this, so it can't get stuck dark)")]
	public float dayExposure = 1.15f;
	Material savedLamp;

	// Version 17: a city tile was just loaded: its lamp bulbs use the glowing copy too
	public void AdoptLamps(UnityEngine.SceneManagement.Scene scene)
	{
		if (savedLamp == null || !scene.IsValid()) return;
		foreach (GameObject root in scene.GetRootGameObjects())
			foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
				if (r.sharedMaterial == savedLamp) r.sharedMaterial = lampGlow;
	}

	void OnDestroy()
	{
		Shader.SetGlobalFloat("_TosakanaNight", 0f);
		// put the saved sky back the way it was
		// (only our own runtime copy: never the saved material file)
		if (RenderSettings.skybox != null && RenderSettings.skybox.name.EndsWith("(Tosakana)") && skyExposure >= 0f && RenderSettings.skybox.HasProperty("_Exposure"))
		{
			RenderSettings.skybox.SetFloat("_Exposure", skyExposure);
			if (RenderSettings.skybox.HasProperty("_Tint")) RenderSettings.skybox.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f));
		}
	}

	void Update()
	{
		TosakanaGame game = TosakanaGame.Instance;
		// V20: the big map has no TosakanaGame, and its clock stood still for ever: no evening, no night. There a day takes twice as long
		// (24 minutes): the ways are longer. In the pause menu the time stops by itself (deltaTime is 0).
		if (!Hold && (game == null || game.IsPlaying))
			hour = (hour + Time.deltaTime * 24f / (dayMinutes * (game == null ? 2f : 1f) * 60f)) % 24f;
		Apply();
	}

	public void SetHour(float h)
	{
		hour = ((h % 24f) + 24f) % 24f;
		Apply();
	}

	void Apply()
	{
		// e = how high the sun is: 1 at noon, 0 at 6:00 and 18:00, below 0 at night
		float e = Mathf.Sin((hour - 6f) / 12f * Mathf.PI);
		Darkness = Mathf.Clamp01(0.3f - e * 3f);   // the evening stays light until the sun is really down
		float sunsetGlow = Mathf.Clamp01(1f - Mathf.Abs(e) * 4f);   // strong when the sun is near the horizon

		if (sun != null)
		{
			if (e > 0f)
			{
				float elevation = Mathf.Max(3f, Mathf.Asin(e) * Mathf.Rad2Deg);
				float yaw = -90f + (hour - 6f) / 12f * 180f;              // from the east in the morning to the west at night
				sun.transform.rotation = Quaternion.Euler(elevation, yaw, 0);
				sun.color = Color.Lerp(duskSun, daySun, Mathf.Clamp01(e * 2.5f));
				sun.intensity = Mathf.Lerp(0.75f, 1.35f, Mathf.Clamp01(e * 2f));   // a bright golden evening
			}
			else
			{
				sun.transform.rotation = Quaternion.Euler(50f, 30f, 0);   // the moon
				sun.color = moon;
				sun.intensity = Mathf.Lerp(0.45f, 0.35f, Darkness);
			}
		}
		float sunset = sunsetGlow;
		RenderSettings.ambientSkyColor = Color.Lerp(daySky, nightSky, Darkness);
		RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.5f, 0.5f, 0.47f), new Color(0.16f, 0.17f, 0.26f), Darkness);
		RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.32f, 0.29f, 0.25f), new Color(0.07f, 0.07f, 0.1f), Darkness);
		Color fog = Color.Lerp(dayFog, nightFog, Darkness);
		RenderSettings.fogColor = Color.Lerp(fog, duskFog, sunset * (1f - Darkness * 0.7f));
		// Version 16: the sky photo gets darker and warmer in the evening
		Material sky = RenderSettings.skybox;
		// work on a copy of the sky material, so the saved material file never changes (it once kept the night value -> black day sky)
		if (sky != null && sky.name.EndsWith("(Tosakana)") == false && sky.HasProperty("_Exposure"))
		{
			sky = new Material(sky) { name = sky.name + " (Tosakana)" };
			RenderSettings.skybox = sky;
		}
		if (sky != null && sky.HasProperty("_Exposure"))
		{
			if (skyExposure < 0f) skyExposure = dayExposure;
			sky.SetFloat("_Exposure", Mathf.Lerp(skyExposure, 0.12f, Darkness));
			if (sky.HasProperty("_Tint")) sky.SetColor("_Tint", Color.Lerp(new Color(0.5f, 0.5f, 0.5f), new Color(0.62f, 0.45f, 0.38f), sunset * (1f - Darkness)));
		}
		Camera cam = Camera.main;
		if (cam != null)
		{
			cam.clearFlags = Darkness > 0.75f ? CameraClearFlags.SolidColor : CameraClearFlags.Skybox;
			cam.backgroundColor = RenderSettings.fogColor;
		}

		float glow = Mathf.Clamp01((Darkness - 0.35f) / 0.4f);
		Shader.SetGlobalFloat("_TosakanaNight", glow * 0.9f);
		bool lampsWanted = glow > 0.15f;
		if (lampsWanted != lampsOn)
		{
			lampsOn = lampsWanted;
			if (streetLights != null) foreach (Light l in streetLights) if (l != null) l.enabled = lampsWanted;
			StreetLight.On = lampsWanted;
			foreach (Light l in StreetLight.All) if (l != null) l.enabled = lampsWanted;
		}
		if (lampGlow != null)
			lampGlow.color = Color.Lerp(new Color(0.55f, 0.52f, 0.45f), new Color(1f, 0.85f, 0.45f), glow);

		TosakanaGame game = TosakanaGame.Instance;
		if (carLights != null)
		{
			bool on = glow > 0.2f && game != null && game.InCar;
			carLights.enabled = on;
			if (on)
			{
				Transform car = game.CurrentCar.transform;
				carLights.transform.SetPositionAndRotation(car.position + car.forward * 2.3f + Vector3.up * 0.9f, car.rotation * Quaternion.Euler(8f, 0, 0));
			}
		}
		if (clockText != null)
		{
			int h = Mathf.FloorToInt(hour), m = Mathf.FloorToInt((hour - h) * 60f);
			clockText.text = (IsNight ? "☾ " : "☀ ") + h.ToString("00") + ":" + m.ToString("00");
		}
	}
}
