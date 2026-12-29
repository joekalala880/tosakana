using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// V20 step 6: the street vendors' stalls in Gombe (GombeDetail.Stall: table, goods, pole, umbrella) had no colliders, so
// the player ran through them. GombeMergeProps has since merged them into one mesh per umbrella colour, so the separate
// tables are gone. tools/world/gombe_stalls.py reads each umbrella out of those merged meshes and writes the ground point
// under it (Resources/World/GombeStalls.txt, tile coordinates); when a Gombe tile scene loads, its tile root gets one
// object with a round capsule per stall, covering the table and the pole. People walk their paths without physics, so
// only the player and cars meet them. (The Grand Marche tables of the old city already had colliders.)
public static class StallColliders
{
	public static int Added;
	public const string Holder = "Stall Colliders";
	static Dictionary<string, Vector3[]> byTile;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	static void Boot()
	{
		SceneManager.sceneLoaded += (s, m) => AddTo(s);
		for (int i = 0; i < SceneManager.sceneCount; i++) AddTo(SceneManager.GetSceneAt(i));
	}

	static void Load()
	{
		byTile = new Dictionary<string, Vector3[]>();
		TextAsset t = Resources.Load<TextAsset>("World/GombeStalls");
		if (t == null) return;
		var inv = System.Globalization.CultureInfo.InvariantCulture;
		foreach (string line in t.text.Split('\n'))
		{
			string[] f = line.Trim().Split(' ');
			if (f.Length < 2) continue;
			var pts = new Vector3[f.Length - 1];
			for (int i = 1; i < f.Length; i++)
			{
				string[] c = f[i].Split(',');
				pts[i - 1] = new Vector3(float.Parse(c[0], inv), float.Parse(c[1], inv), float.Parse(c[2], inv));
			}
			byTile[f[0]] = pts;
		}
	}

	public static int AddTo(Scene s)
	{
		if (!s.isLoaded || !s.name.StartsWith("Gombe Tile ")) return 0;
		if (byTile == null) Load();
		string tile = s.name.Substring("Gombe Tile ".Length);
		Vector3[] pts;
		if (!byTile.TryGetValue(tile, out pts)) return 0;
		Transform root = null;
		foreach (GameObject g in s.GetRootGameObjects()) if (g.name == "Tile " + tile) { root = g.transform; break; }
		if (root == null || root.Find(Holder) != null) return 0;
		var go = new GameObject(Holder);
		go.isStatic = true;
		go.transform.SetParent(root, false);
		foreach (Vector3 p in pts)
		{
			var c = go.AddComponent<CapsuleCollider>();
			c.radius = 0.8f; c.height = 1.8f; c.direction = 1; c.center = p + new Vector3(0, 0.9f, 0);
		}
		Added += pts.Length;
		return pts.Length;
	}
}
