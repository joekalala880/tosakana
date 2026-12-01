using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Version 17: world streaming. The city is cut into 400 m x 400 m tiles, each one its own scene.
// The tiles near you are loaded (additive scene loading) and the far ones are unloaded,
// so a city of many kilometers runs on a laptop.
public class WorldStreamer : MonoBehaviour
{
	public string[] tileScenes;     // scene names (in Build Settings)
	public Vector3[] tileCenters;
	public float tileSize = 400f;
	public float loadRadius = 1000f;
	public float unloadRadius = 1300f;

	readonly HashSet<int> loaded = new HashSet<int>(), loading = new HashSet<int>();
	float timer;
	BenchmarkPlay play;
	DayNight dayNight;

	public int LoadedCount { get { return loaded.Count; } }
	public int LoadingCount { get { return loading.Count; } }
	public bool Settled { get; private set; }
	public static int SceneOpsThisFrame, SceneLoadsDone;   // (benchmarks) scene loads finished / unloads started this frame
	int opsFrame = -1;
	void Count() { if (opsFrame != Time.frameCount) { opsFrame = Time.frameCount; SceneOpsThisFrame = 0; } SceneOpsThisFrame++; }

	void Start()
	{
		play = FindObjectOfType<BenchmarkPlay>();
		dayNight = FindObjectOfType<DayNight>();
		Refresh();
	}

	void Update()
	{
		timer -= Time.unscaledDeltaTime;
		if (timer > 0) return;
		timer = 0.4f;
		Refresh();
	}

	Vector3 Focus()
	{
		if (play == null) return Vector3.zero;
		Transform f = play.InCar ? play.car.transform : play.player.transform;
		return f.position + FloatingOrigin.WorldOffset;   // tile centers are in real (not moved) coordinates
	}

	public void Refresh()
	{
		Vector3 f = Focus();
		bool anyToLoad = false;
		// from the sky you see further: load a bigger circle
		bool sky = play != null && play.aerial;
		float load = sky ? loadRadius * 1.8f : loadRadius, unload = sky ? unloadRadius * 1.6f : unloadRadius;
		for (int i = 0; i < tileScenes.Length; i++)
		{
			float d = DistanceToTile(f, i);
			if (d < load && !loaded.Contains(i) && !loading.Contains(i))
			{
				anyToLoad = true;
				int index = i;
				loading.Add(i);
				AsyncOperation op = SceneManager.LoadSceneAsync(tileScenes[i], LoadSceneMode.Additive);
				op.completed += _ =>
				{
					loading.Remove(index);
					Count(); SceneLoadsDone++;
					loaded.Add(index);
					// a tile loaded while the world is moved (FloatingOrigin) goes where the rest of the world is
					if (FloatingOrigin.WorldOffset != Vector3.zero)
						foreach (GameObject g in SceneManager.GetSceneByName(tileScenes[index]).GetRootGameObjects()) g.transform.position -= FloatingOrigin.WorldOffset;
					if (dayNight != null) dayNight.AdoptLamps(SceneManager.GetSceneByName(tileScenes[index]));
				};
			}
			else if (d > unload && loaded.Contains(i))
			{
				loaded.Remove(i);
				Count();
				SceneManager.UnloadSceneAsync(tileScenes[i]);
			}
		}
		Settled = !anyToLoad && loading.Count == 0;
	}

	// How far you are from the nearest edge of a tile
	float DistanceToTile(Vector3 p, int i)
	{
		Vector3 c = tileCenters[i];
		float dx = Mathf.Max(0f, Mathf.Abs(p.x - c.x) - tileSize / 2f), dz = Mathf.Max(0f, Mathf.Abs(p.z - c.z) - tileSize / 2f);
		return Mathf.Sqrt(dx * dx + dz * dz);
	}
}
