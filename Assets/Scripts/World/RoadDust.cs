using UnityEngine;

// Version 19c: dust behind a vehicle on a dry dirt street, mud splashes on a wet one. One shared particle system for every vehicle
// (Emit at the rear wheels), and only near the camera, so a busy street stays cheap.
[RequireComponent(typeof(CarController))]
public class RoadDust : MonoBehaviour
{
	static ParticleSystem dust;
	static Material mat;
	CarController car;
	float next, carry;
	WorldTile.Surface surface = WorldTile.Surface.Paved;

	public static Material ParticleMaterial()
	{
		if (mat == null)
		{
			Material baseMat = Resources.Load<Material>("World/Particles");   // (made by World Look, so the shader is in the build)
			Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
			mat = baseMat != null ? new Material(baseMat) : new Material(s);
			mat.name = "Tosakana Particles";
			mat.SetFloat("_Surface", 1f); mat.SetFloat("_Blend", 0f);   // transparent, alpha blended
			mat.SetOverrideTag("RenderType", "Transparent"); mat.renderQueue = 3000;
			mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); mat.SetInt("_ZWrite", 0);
			mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
			Texture2D t = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };   // a soft round puff
			for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) { float d = new Vector2(x - 15.5f, y - 15.5f).magnitude / 15.5f; t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d))); }
			t.Apply(); mat.SetTexture("_BaseMap", t); mat.mainTexture = t;
		}
		return mat;
	}

	static ParticleSystem System()
	{
		if (dust != null) return dust;
		GameObject go = new GameObject("Road Dust");
		dust = go.AddComponent<ParticleSystem>();
		dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
		var m = dust.main; m.loop = true; m.playOnAwake = false; m.maxParticles = 1500; m.simulationSpace = ParticleSystemSimulationSpace.World; m.gravityModifier = 0.02f;
		var e = dust.emission; e.rateOverTime = 0f;
		var sz = dust.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.5f, 1, 2.2f));
		var col = dust.colorOverLifetime; col.enabled = true;
		Gradient g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) }); col.color = g;
		ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
		r.sharedMaterial = ParticleMaterial(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
		r.sortingFudge = 10f;
		dust.Play();
		return dust;
	}

	public static int Emitted { get; private set; }   // (for the tests)

	void Awake() { car = GetComponent<CarController>(); }

	void Update()
	{
		Camera cam = Camera.main;
		if (cam == null || (cam.transform.position - transform.position).sqrMagnitude > 70f * 70f) return;
		if (Time.time >= next) { next = Time.time + 0.25f; surface = Surface(); }
		float v = Mathf.Abs(car.Speed);
		if (surface == WorldTile.Surface.Paved || v < 3f) return;
		bool mud = Weather.Wet > 0.35f;
		carry += Time.deltaTime * (mud ? v * 1.2f : v * 2.2f);   // particles per second grow with speed
		int n = (int)carry; if (n <= 0) return;
		carry -= n;
		ParticleSystem ps = System();
		BoxCollider box = GetComponent<BoxCollider>();
		float back = box != null ? box.center.z - box.size.z * 0.5f : -2f, half = box != null ? box.size.x * 0.45f : 0.8f;
		var p = new ParticleSystem.EmitParams();
		for (int i = 0; i < n; i++)
		{
			float side = (i & 1) == 0 ? -half : half;
			p.position = transform.TransformPoint(new Vector3(side, 0.15f, back)) + Random.insideUnitSphere * 0.2f;
			if (mud)
			{
				p.velocity = -transform.forward * v * 0.15f + Vector3.up * Random.Range(1.5f, 3f) + Random.insideUnitSphere;
				p.startSize = Random.Range(0.06f, 0.14f); p.startLifetime = 0.7f; p.startColor = new Color(0.28f, 0.17f, 0.1f, 0.9f);
			}
			else
			{
				p.velocity = -transform.forward * v * 0.25f + Vector3.up * Random.Range(0.3f, 1.2f) + Random.insideUnitSphere * 0.6f;
				p.startSize = Random.Range(1.2f, 2.4f) * Mathf.Clamp(v / 12f, 0.5f, 1.4f); p.startLifetime = Random.Range(2f, 3.5f);
				p.startColor = new Color(0.72f, 0.52f, 0.38f, 0.22f);   // Kinshasa's red dust
			}
			ps.Emit(p, 1);
		}
		Emitted += n;
	}

	WorldTile.Surface Surface()
	{
		VehicleBody b = car.body;
		if (b != null) return b.Surface;
		KinshasaWorld w = KinshasaWorld.Instance;
		if (w == null) return WorldTile.Surface.Paved;
		Vector3 real = transform.position + FloatingOrigin.WorldOffset;
		if (KinshasaWorld.InHandBuiltGombe(real)) return WorldTile.Surface.Paved;
		WorldTile t = w.TileAt(real);
		return t == null ? WorldTile.Surface.Paved : t.SurfaceAt(real.x - Mathf.Floor(real.x / t.size) * t.size, real.z - Mathf.Floor(real.z / t.size) * t.size);
	}
}
