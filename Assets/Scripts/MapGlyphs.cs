using System.Collections.Generic;
using UnityEngine;

// Version 16: flat map icons, like the ones on a GPS or the GTA map: a white symbol on a colored round badge.
// Drawn in code (no picture files): plane, ring, market, stadium, boat, flag, warning, you, mission, waypoint.
public static class MapGlyphs
{
	public static readonly Dictionary<string, Color> Colors = new Dictionary<string, Color>
	{
		{ "plane", new Color(0.16f, 0.45f, 0.9f) },
		{ "ring", new Color(0.86f, 0.16f, 0.16f) },
		{ "market", new Color(0.95f, 0.55f, 0.1f) },
		{ "stadium", new Color(0.15f, 0.62f, 0.3f) },
		{ "boat", new Color(0.1f, 0.55f, 0.7f) },
		{ "flag", new Color(0.1f, 0.35f, 0.85f) },
		{ "warning", new Color(0.55f, 0.06f, 0.06f) },
		{ "mission", new Color(0.98f, 0.78f, 0.1f) },
		{ "waypoint", new Color(0.62f, 0.25f, 0.9f) },
		{ "police", new Color(0.12f, 0.3f, 0.95f) },
	};

	static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();
	const int S = 64;

	public static Texture2D Get(string name)
	{
		if (string.IsNullOrEmpty(name)) return null;
		Texture2D t;
		if (cache.TryGetValue(name, out t) && t != null) return t;
		t = Draw(name);
		cache[name] = t;
		return t;
	}

	public static Sprite Sprite(string name)
	{
		Texture2D t = Get(name);
		return t == null ? null : UnityEngine.Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
	}

	static Texture2D Draw(string name)
	{
		Color badge;
		if (!Colors.TryGetValue(name, out badge)) badge = new Color(0.3f, 0.3f, 0.35f);
		Color[] px = new Color[S * S];
		for (int y = 0; y < S; y++)
			for (int x = 0; x < S; x++)
			{
				// Round badge with a thin white edge and soft outside
				float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(S / 2f, S / 2f));
				float a = Mathf.Clamp01(31.5f - d);
				Color c = d > 28.5f ? Color.white : badge;
				c.a = a;
				// The symbol (in -1..1 space, y up)
				float u = (x + 0.5f) / S * 2f - 1f, v = (y + 0.5f) / S * 2f - 1f;
				if (d < 28f && Symbol(name, u * 1.35f, v * 1.35f)) c = new Color(1, 1, 1, a);
				px[y * S + x] = c;
			}
		Texture2D t = new Texture2D(S, S, TextureFormat.RGBA32, true);
		t.wrapMode = TextureWrapMode.Clamp;
		t.SetPixels(px);
		t.Apply();
		return t;
	}

	static bool Box(float u, float v, float x0, float y0, float x1, float y1) { return u >= x0 && u <= x1 && v >= y0 && v <= y1; }
	static bool Circle(float u, float v, float cx, float cy, float r) { return (u - cx) * (u - cx) + (v - cy) * (v - cy) <= r * r; }
	static bool Ring(float u, float v, float cx, float cy, float r, float w) { float d = Mathf.Sqrt((u - cx) * (u - cx) + (v - cy) * (v - cy)); return d <= r && d >= r - w; }
	// Triangle pointing up between y0 (base) and y1 (tip), half-width hw at the base
	static bool Tri(float u, float v, float cx, float y0, float y1, float hw) { if (v < Mathf.Min(y0, y1) || v > Mathf.Max(y0, y1)) return false; float k = (v - y0) / (y1 - y0); return Mathf.Abs(u - cx) <= hw * (1 - k); }

	static bool Symbol(string name, float u, float v)
	{
		switch (name)
		{
			case "plane":   // seen from above, nose up
				return Box(u, v, -0.09f, -0.75f, 0.09f, 0.75f) || Circle(u, v, 0, 0.72f, 0.09f) || Tri(u, v, 0, -0.05f, 0.35f, 0.8f) && v < 0.12f ||
					Tri(u, v, 0, -0.72f, -0.45f, 0.35f) && v < -0.5f;
			case "ring":    // a boxing ring: posts and ropes
				return Box(u, v, -0.62f, -0.62f, -0.48f, 0.62f) || Box(u, v, 0.48f, -0.62f, 0.62f, 0.62f) ||
					Box(u, v, -0.62f, 0.44f, 0.62f, 0.52f) || Box(u, v, -0.62f, 0.12f, 0.62f, 0.2f) || Box(u, v, -0.62f, -0.2f, 0.62f, -0.12f) || Box(u, v, -0.75f, -0.62f, 0.75f, -0.5f);
			case "market":  // a stall with a striped awning
				return (Tri(u, v, 0, 0.12f, 0.6f, 0.75f) && Mathf.Repeat(u * 4f, 1f) < 0.65f) || Box(u, v, -0.6f, -0.6f, 0.6f, -0.45f) ||
					Box(u, v, -0.55f, -0.6f, -0.42f, 0.12f) || Box(u, v, 0.42f, -0.6f, 0.55f, 0.12f) || Box(u, v, -0.3f, -0.4f, 0.3f, -0.15f);
			case "stadium": // an oval stadium with the pitch
				return (Ring(u * 0.75f, v, 0, 0, 0.55f, 0.16f)) || Box(u, v, -0.05f, -0.3f, 0.05f, 0.3f);
			case "boat":    // a ferry: hull, cabin, chimney
				return Tri(u, -v, 0, 0.15f, 0.55f, 0.8f) && v > -0.55f || Box(u, v, -0.4f, -0.15f, 0.35f, 0.2f) || Box(u, v, 0.05f, 0.2f, 0.2f, 0.5f);
			case "flag":    // the flag on its pole
				return Box(u, v, -0.55f, -0.75f, -0.43f, 0.75f) || Box(u, v, -0.43f, 0.05f, 0.6f, 0.7f) && !(Mathf.Abs((u + 0.43f) / 1.03f - (v - 0.05f) / 0.65f) < 0.12f);
			case "warning": // an exclamation mark
				return Box(u, v, -0.12f, -0.2f, 0.12f, 0.72f) || Circle(u, v, 0, -0.5f, 0.15f);
			case "mission": // a star
				{
					float a = Mathf.Atan2(v, u) + Mathf.PI / 2f;
					float r = Mathf.Sqrt(u * u + v * v);
					float k = Mathf.Cos(5f * a) * 0.5f + 0.5f;
					return r < Mathf.Lerp(0.32f, 0.75f, Mathf.Pow(k, 2f));
				}
			case "waypoint": // a map pin
				return (Circle(u, v, 0, 0.22f, 0.45f) && !Circle(u, v, 0, 0.22f, 0.17f)) || Tri(u, -v, 0, 0.0f, 0.75f, 0.33f) && v < 0.0f;
			case "police":  // a shield with a star
				return Tri(u, -v, 0, -0.1f, 0.75f, 0.55f) && v < -0.1f || Box(u, v, -0.55f, -0.1f, 0.55f, 0.6f);
		}
		return false;
	}
}
