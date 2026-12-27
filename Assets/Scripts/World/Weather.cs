using UnityEngine;

// Version 19c: rain. -rain starts the game in a storm, F10 switches it. While it rains the roads get wet over a minute (DirtRoad shader:
// puddles and mud), tyres hold less (VehicleBody), and after the rain the ground dries over about ten minutes.
public class Weather : MonoBehaviour
{
	public static Weather Instance { get; private set; }
	public static float Wet { get; private set; }          // 0 dry .. 1 soaked
	public bool raining;
	ParticleSystem rain;
	static readonly int WetId = Shader.PropertyToID("_TosakanaWet");

	public static void Ensure() { if (Instance == null) new GameObject("Weather").AddComponent<Weather>(); }

	void Awake()
	{
		Instance = this;
		string[] a = System.Environment.GetCommandLineArgs();
		raining = System.Array.IndexOf(a, "-rain") >= 0;
		if (raining && System.Array.IndexOf(a, "-wetNow") >= 0) Wet = 1f;
		Shader.SetGlobalFloat(WetId, Wet);
	}

	void Update()
	{
		if (Input.GetKeyDown(KeyCode.F10)) raining = !raining;
		Wet = Mathf.MoveTowards(Wet, raining ? 1f : 0f, Time.deltaTime / (raining ? 60f : 600f));
		Shader.SetGlobalFloat(WetId, Wet);
		Camera cam = Camera.main;
		if (raining && rain == null) rain = MakeRain();
		if (rain != null)
		{
			if (cam != null) rain.transform.position = cam.transform.position + cam.transform.forward * 8f + Vector3.up * 14f;
			var e = rain.emission; e.rateOverTime = raining ? 2600f : 0f;
		}
	}

	// streaks falling around the camera (one particle system, world space, no collisions: cheap)
	ParticleSystem MakeRain()
	{
		GameObject go = new GameObject("Rain");
		go.transform.SetParent(transform, false);
		ParticleSystem ps = go.AddComponent<ParticleSystem>();
		ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
		var m = ps.main; m.loop = true; m.startLifetime = 1.1f; m.startSpeed = 0f; m.startSize = 0.025f; m.maxParticles = 4000;
		m.simulationSpace = ParticleSystemSimulationSpace.World; m.gravityModifier = 0f; m.startColor = new Color(0.75f, 0.78f, 0.82f, 0.35f);
		var v = ps.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
		v.x = new ParticleSystem.MinMaxCurve(-1.2f, -0.6f); v.y = new ParticleSystem.MinMaxCurve(-24f, -18f); v.z = new ParticleSystem.MinMaxCurve(0f, 0f);
		var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(40f, 1f, 40f);
		ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
		r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.035f; r.lengthScale = 1f;
		r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
		r.sharedMaterial = RoadDust.ParticleMaterial();
		ps.Play();
		return ps;
	}
}
