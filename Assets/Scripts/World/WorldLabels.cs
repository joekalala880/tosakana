using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

// Version 18: the real name of the street you are on and the commune you are in (OpenStreetMap), shown bottom right
// when it changes, like "Avenue de la Libération · Kintambo". Started by KinshasaWorld.
public class WorldLabels : MonoBehaviour
{
	public string Street { get; private set; } = "";
	public string Commune { get; private set; } = "";
	class Commune_ { public string name; public List<Vector2[]> rings = new List<Vector2[]>(); public Rect box; }
	readonly List<Commune_> communes = new List<Commune_>();
	Text label; CanvasGroup group;
	float timer, showUntil;
	string shown = "";

	public void Load(string dir)
	{
		string path = Path.Combine(dir, "communes.json");
		if (!File.Exists(path)) return;
		string json = File.ReadAllText(path);
		// [{"name": "...", "rings": [[[x, z], ...], ...]}, ...]
		foreach (Match m in Regex.Matches(json, "\\{\"name\":\\s*\"((?:[^\"\\\\]|\\\\.)*)\",\\s*\"rings\":\\s*\\[(.*?)\\]\\]\\]\\}"))
		{
			Commune_ c = new Commune_ { name = Regex.Unescape(m.Groups[1].Value) };
			foreach (Match ring in Regex.Matches(m.Groups[2].Value + "]]", "\\[(\\[[-0-9., ]+\\](?:,\\s*\\[[-0-9., ]+\\])*)\\]"))
			{
				List<Vector2> pts = new List<Vector2>();
				foreach (Match p in Regex.Matches(ring.Groups[1].Value, "\\[(-?[0-9.]+),\\s*(-?[0-9.]+)\\]"))
					pts.Add(new Vector2(float.Parse(p.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), float.Parse(p.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture)));
				if (pts.Count >= 3) c.rings.Add(pts.ToArray());
			}
			if (c.rings.Count == 0) continue;
			float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue;
			foreach (Vector2[] r in c.rings) foreach (Vector2 p in r) { x0 = Mathf.Min(x0, p.x); z0 = Mathf.Min(z0, p.y); x1 = Mathf.Max(x1, p.x); z1 = Mathf.Max(z1, p.y); }
			c.box = Rect.MinMaxRect(x0, z0, x1, z1);
			communes.Add(c);
		}
		var shapes = new List<(string, Vector2[][], Rect)>();
		foreach (Commune_ c in communes) shapes.Add((c.name, c.rings.ToArray(), c.box));
		CommuneLooks.SetShapes(shapes);   // V20 step 4: the look of each commune's buildings
		Debug.Log("TOSAKANA-WORLD labels: " + communes.Count + " communes");
	}

	void Start()
	{
		GameObject cv = new GameObject("Place Name");
		cv.transform.SetParent(transform, false);
		Canvas canvas = cv.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = 4;
		CanvasScaler sc = cv.AddComponent<CanvasScaler>();
		sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		sc.referenceResolution = new Vector2(1920, 1080);
		group = cv.AddComponent<CanvasGroup>();
		group.alpha = 0f;
		GameObject t = new GameObject("Label");
		t.transform.SetParent(cv.transform, false);
		label = t.AddComponent<Text>();
		label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
		label.fontSize = 34;
		label.fontStyle = FontStyle.Bold;
		label.alignment = TextAnchor.LowerRight;
		label.color = new Color(1f, 0.97f, 0.88f);
		Outline o = t.AddComponent<Outline>();
		o.effectColor = new Color(0, 0, 0, 0.85f);
		o.effectDistance = new Vector2(2, -2);
		RectTransform rt = label.rectTransform;
		rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 0);
		rt.anchoredPosition = new Vector2(-48, 150);
		rt.sizeDelta = new Vector2(1100, 120);
	}

	void Update()
	{
		timer -= Time.unscaledDeltaTime;
		if (timer <= 0f)
		{
			timer = 0.5f;
			Vector3 real = FloatingOrigin.Focus() + FloatingOrigin.WorldOffset;
			Commune = CommuneAt(new Vector2(real.x, real.z));
			string st = StreetAt(real);
			if (st != "" || Vector3.Distance(real, lastStreetAt) > 60f) { if (st != "") lastStreetAt = real; Street = st; }
			string now = Street != "" ? Street + (Commune != "" ? "  ·  " + Commune : "") : Commune;
			if (now != shown && now != "") { shown = now; label.text = now; showUntil = Time.unscaledTime + 4.5f; }
		}
		if (group != null)
		{
			float target = Time.unscaledTime < showUntil ? 1f : 0f;
			group.alpha = Mathf.MoveTowards(group.alpha, target, Time.unscaledDeltaTime * 1.5f);
		}
	}
	Vector3 lastStreetAt;

	public string CommuneAt(Vector2 p)
	{
		foreach (Commune_ c in communes)
		{
			if (!c.box.Contains(p)) continue;
			bool inside = false;
			foreach (Vector2[] r in c.rings) if (Inside(r, p)) inside = !inside;
			if (inside) return c.name;
		}
		return "";
	}

	static bool Inside(Vector2[] r, Vector2 p)
	{
		bool c = false;
		for (int i = 0, j = r.Length - 1; i < r.Length; j = i++)
			if ((r[i].y > p.y) != (r[j].y > p.y) && p.x < (r[j].x - r[i].x) * (p.y - r[i].y) / (r[j].y - r[i].y) + r[i].x) c = !c;
		return c;
	}

	// the nearest named street within 25 m (this tile and the ones around it)
	public string StreetAt(Vector3 real)
	{
		KinshasaWorld w = KinshasaWorld.Instance;
		if (w == null) return "";
		float best = 25f * 25f; string name = "";
		for (int dx = -1; dx <= 1; dx++)
			for (int dz = -1; dz <= 1; dz++)
			{
				WorldTile t = w.TileAt(real + new Vector3(dx * 300f, 0, dz * 300f));
				if (t == null) continue;
				Vector2 p = new Vector2(real.x - t.ix * t.size, real.z - t.iz * t.size);
				foreach (WorldTile.Road r in t.roads)
				{
					if (r.name < 0 || r.name >= t.names.Length) continue;
					for (int i = 1; i < r.pts.Length; i++)
					{
						float d = SegDist2(p, r.pts[i - 1], r.pts[i]);
						if (d < best) { best = d; name = t.names[r.name]; }
					}
				}
			}
		return name;
	}

	static float SegDist2(Vector2 p, Vector2 a, Vector2 b)
	{
		Vector2 ab = b - a;
		float t = ab.sqrMagnitude > 0 ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0;
		return (a + ab * t - p).sqrMagnitude;
	}
}
