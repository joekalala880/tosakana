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
		skies = new HashSet<Cubemap>(Resources.FindObjectsOfTypeAll<Cubemap>());   // (before the first tile: these are in use)
		Refresh();
	}

	void Update()
	{
		timer -= Time.unscaledDeltaTime;
		if (timer > 0) return;
		timer = 0.4f;
		FreeSkies();   // (once for all the tiles that left)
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
				int index = i; List<Mesh> own = OldKeep ? null : OwnMeshes(SceneManager.GetSceneByName(tileScenes[i]));
				AsyncOperation op = SceneManager.UnloadSceneAsync(tileScenes[i]);
				if (op != null && own != null) op.completed += _ => { if (!loaded.Contains(index) && !loading.Contains(index)) foreach (Mesh m in own) if (m != null) { if (m.GetInstanceID() < 0 || m.name.StartsWith("Combined Mesh")) Destroy(m); else Resources.UnloadAsset(m); } skiesDue = true; };
			}
		}
		Settled = !anyToLoad && loading.Count == 0;
	}

	// Unity takes a tile's objects away with its scene but keeps their meshes for good: every new part of Gombe you saw stayed in memory
	// (300 MB more after ten stops, 29 Dec 2026). These meshes belong to one tile only, so they can go with it; what tiles share stays.
	// The "Combined Mesh" and tower ones lie inside the scene itself (number below 0) and come new with every load: those are destroyed.
	// (Resources.UnloadUnusedAssets would look through the whole game and stop it for a moment.)   -keepTileMeshes: as before, to compare
	static readonly bool OldKeep = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-keepTileMeshes") >= 0;
	static List<Mesh> OwnMeshes(Scene scene)
	{
		HashSet<Mesh> own = new HashSet<Mesh>();
		if (scene.IsValid() && scene.isLoaded)
			foreach (GameObject g in scene.GetRootGameObjects())
			{
				foreach (MeshFilter f in g.GetComponentsInChildren<MeshFilter>(true)) if (IsOwn(f.sharedMesh)) own.Add(f.sharedMesh);
				foreach (MeshCollider c in g.GetComponentsInChildren<MeshCollider>(true)) if (IsOwn(c.sharedMesh)) own.Add(c.sharedMesh);
			}
		return new List<Mesh>(own);
	}
	// Every tile scene also brings a small picture of the sky for reflections (a cube picture without a name). Only the main scene's is used.
	HashSet<Cubemap> skies; bool skiesDue;
	void FreeSkies()
	{
		if (!skiesDue || skies == null || loading.Count > 0) return; skiesDue = false;
		foreach (Cubemap c in Resources.FindObjectsOfTypeAll<Cubemap>()) if (c.name == "" && !skies.Contains(c)) Destroy(c);
	}
	static bool IsOwn(Mesh m)
	{
		if (m == null) return false; string n = m.name;
		if (n.StartsWith("Combined Mesh") || n.StartsWith("Gombe_Tile_")) return true;
		for (int k = n.IndexOf("_T", System.StringComparison.Ordinal); k >= 0; k = n.IndexOf("_T", k + 2, System.StringComparison.Ordinal)) if (k + 2 < n.Length && char.IsDigit(n[k + 2])) return true;   // Sidewalks_T31
		return false;
	}

	// How far you are from the nearest edge of a tile
	float DistanceToTile(Vector3 p, int i)
	{
		Vector3 c = tileCenters[i];
		float dx = Mathf.Max(0f, Mathf.Abs(p.x - c.x) - tileSize / 2f), dz = Mathf.Max(0f, Mathf.Abs(p.z - c.z) - tileSize / 2f);
		return Mathf.Sqrt(dx * dx + dz * dz);
	}
}
