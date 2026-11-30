using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Version 17: the Fleuve Congo along the north of the city (its banks from OpenStreetMap), traffic lights at the big
// crossroads, and sloped tin / tile roofs on the small houses.
public static partial class CityBuilder
{
	const float WaterCell = 6f;
	static Material riverMat, tinRoof, tileRoof, signalBox, lampOff, lampRed, lampAmber, lampGreen;
	public static int RiverCells, SignalCount;

	// ---------- The river: draw the banks on a grid, then fill the water from a point in the middle of the river ----------
	static void BuildRiverFromMap()
	{
		RiverCells = 0;
		string path = "Assets/Data/OSM/kinshasa_river.json";
		if (!File.Exists(path)) return;
		var root = (Dictionary<string, object>)MiniJson.Parse(File.ReadAllText(path));
		int nx = Mathf.CeilToInt((areaXMax - areaXMin) / WaterCell), nz = Mathf.CeilToInt((areaZMax - areaZMin) / WaterCell);
		bool[,] wall = new bool[nx, nz], water = new bool[nx, nz];
		foreach (object o in (List<object>)root["elements"])
		{
			var e = (Dictionary<string, object>)o;
			if ((string)e["type"] != "way" || !e.ContainsKey("geometry")) continue;
			List<Vector3> pts = new List<Vector3>();
			foreach (object g in (List<object>)e["geometry"]) pts.Add(LatLon((Dictionary<string, object>)g));
			foreach (Vector3 p in Resample(pts, WaterCell * 0.5f))
			{
				int x = Mathf.FloorToInt((p.x - areaXMin) / WaterCell), z = Mathf.FloorToInt((p.z - areaZMin) / WaterCell);
				for (int a = -1; a <= 1; a++)
					for (int b = -1; b <= 1; b++)
						if (x + a >= 0 && z + b >= 0 && x + a < nx && z + b < nz) wall[x + a, z + b] = true;
			}
		}
		// Fill from the middle of the river north of Gombe
		Vector3 seed = new Vector3(800f, 0, Mathf.Min(1500f, areaZMax - 30f));
		Stack<Vector2Int> todo = new Stack<Vector2Int>();
		todo.Push(new Vector2Int(Mathf.FloorToInt((seed.x - areaXMin) / WaterCell), Mathf.FloorToInt((seed.z - areaZMin) / WaterCell)));
		int count = 0;
		while (todo.Count > 0)
		{
			Vector2Int c = todo.Pop();
			if (c.x < 0 || c.y < 0 || c.x >= nx || c.y >= nz || water[c.x, c.y] || wall[c.x, c.y]) continue;
			water[c.x, c.y] = true;
			count++;
			todo.Push(new Vector2Int(c.x + 1, c.y)); todo.Push(new Vector2Int(c.x - 1, c.y));
			todo.Push(new Vector2Int(c.x, c.y + 1)); todo.Push(new Vector2Int(c.x, c.y - 1));
		}
		if (count > nx * nz * 0.45f)
		{
			Debug.LogWarning("TOSAKANA-GOMBE: the river leaked into the city (" + count + " cells), no river this time");
			return;
		}
		// the bank cells next to the water are water too (no gap at the shore)
		bool[,] wet = (bool[,])water.Clone();
		for (int x = 1; x < nx - 1; x++)
			for (int z = 1; z < nz - 1; z++)
				if (wall[x, z] && (water[x + 1, z] || water[x - 1, z] || water[x, z + 1] || water[x, z - 1])) wet[x, z] = true;
		// One quad per run of water in each row, cut at the tiles
		for (int z = 0; z < nz; z++)
		{
			int x = 0;
			while (x < nx)
			{
				if (!wet[x, z]) { x++; continue; }
				int start = x;
				Vector3 a = new Vector3(areaXMin + start * WaterCell, 0, areaZMin + z * WaterCell);
				Vector2Int tile = TileOf(a + new Vector3(1, 0, 1));
				while (x < nx && wet[x, z] && TileOf(new Vector3(areaXMin + x * WaterCell + 1, 0, areaZMin + z * WaterCell + 1)) == tile) x++;
				float x0 = areaXMin + start * WaterCell, x1 = areaXMin + x * WaterCell, z0 = areaZMin + z * WaterCell, z1 = z0 + WaterCell;
				curTile = tile;
				MeshPart p = Part("River", riverMat, false);
				int s = p.v.Count;
				p.v.Add(new Vector3(x0, 0.04f, z1)); p.v.Add(new Vector3(x1, 0.04f, z1)); p.v.Add(new Vector3(x0, 0.04f, z0)); p.v.Add(new Vector3(x1, 0.04f, z0));
				p.t.AddRange(new[] { s, s + 1, s + 2, s + 2, s + 1, s + 3 });
				for (float cx = x0; cx < x1; cx += WaterCell) OccMarkCircle(new Vector3(cx + WaterCell / 2f, 0, (z0 + z1) / 2f), WaterCell * 0.6f);
				RiverCells += x - start;
			}
		}
	}

	// ---------- Traffic lights ----------
	static void BuildSignals(TrafficSignals ts)
	{
		var at = new Dictionary<Vector2Int, List<int>>();
		for (int r = 0; r < gombeRoads.Count; r++)
			foreach (Vector3 p in gombeRoads[r].pts)
			{
				Vector2Int k = new Vector2Int(Mathf.RoundToInt(p.x * 10f), Mathf.RoundToInt(p.z * 10f));
				List<int> list;
				if (!at.TryGetValue(k, out list)) { list = new List<int>(); at[k] = list; }
				if (!list.Contains(r)) list.Add(r);
			}
		List<Vector3> centers = new List<Vector3>(), axes = new List<Vector3>();
		List<float> radii = new List<float>();
		foreach (var kv in at)
		{
			List<int> roads = kv.Value;
			if (roads.Count < 2) continue;
			int big = 0, maxRank = -1, main = roads[0];
			float wide = 0;
			foreach (int r in roads)
			{
				if (gombeRoads[r].rank >= 1) big++;
				if (gombeRoads[r].rank > maxRank) { maxRank = gombeRoads[r].rank; main = r; }
				wide = Mathf.Max(wide, gombeRoads[r].w);
			}
			if (big < 2 || maxRank < 2) continue;
			Vector3 c = new Vector3(kv.Key.x / 10f, RoadY, kv.Key.y / 10f);
			if (!Inside(c, -30f)) continue;
			bool close = false;
			foreach (Vector3 o in centers) if ((o - c).sqrMagnitude < 40f * 40f) { close = true; break; }
			if (close) continue;   // the two sides of a boulevard make two crossroads close together: one set of lights
			// the main road's direction here
			List<Vector3> mp = gombeRoads[main].pts;
			int nearest = 0;
			for (int i = 1; i < mp.Count; i++) if ((mp[i] - c).sqrMagnitude < (mp[nearest] - c).sqrMagnitude) nearest = i;
			Vector3 axis = (mp[Mathf.Min(mp.Count - 1, nearest + 1)] - mp[Mathf.Max(0, nearest - 1)]);
			axis.y = 0;
			axis = axis.sqrMagnitude < 0.01f ? Vector3.forward : axis.normalized;
			float radius = wide / 2f + 4.5f;
			centers.Add(c); axes.Add(axis); radii.Add(radius);
			int index = centers.Count - 1;
			Vector3 perp = new Vector3(-axis.z, 0, axis.x);
			foreach (float s in new[] { 1f, -1f })
			{
				Vector3 pole = c + (axis + perp) * s * radius * 0.78f;
				SignalPole(TileRoot(TileOf(pole)), pole + Vector3.up * (SidewalkY - RoadY), index, axis * s, perp * s);
			}
		}
		ts.centers = centers.ToArray();
		ts.axis = axes.ToArray();
		ts.radius = radii.ToArray();
		SignalCount = centers.Count;
	}

	static void SignalPole(Transform parent, Vector3 at, int signal, Vector3 face0, Vector3 face1)
	{
		Shape(parent, PrimitiveType.Cylinder, "Signal Pole", darkMetal, at + Vector3.up * 2.4f, new Vector3(0.18f, 2.4f, 0.18f), Vector3.zero, true);
		Head(parent, at + Vector3.up * 4.3f, face0, signal, 0);
		Head(parent, at + Vector3.up * 4.3f, face1, signal, 1);
	}

	// One traffic light facing the cars that come toward it
	static void Head(Transform parent, Vector3 at, Vector3 face, int signal, int group)
	{
		GameObject head = new GameObject("Traffic Light");
		head.transform.SetParent(parent);
		head.transform.SetPositionAndRotation(at + face * 0.22f, Quaternion.LookRotation(face));
		Part(head, PrimitiveType.Cube, signalBox, Vector3.zero, new Vector3(0.38f, 1.05f, 0.28f));
		SignalHead sh = head.AddComponent<SignalHead>();
		sh.signal = signal;
		sh.group = group;
		sh.red = Part(head, PrimitiveType.Sphere, lampOff, new Vector3(0, 0.32f, 0.13f), Vector3.one * 0.24f).GetComponent<Renderer>();
		sh.amber = Part(head, PrimitiveType.Sphere, lampOff, new Vector3(0, 0f, 0.13f), Vector3.one * 0.24f).GetComponent<Renderer>();
		sh.green = Part(head, PrimitiveType.Sphere, lampOff, new Vector3(0, -0.32f, 0.13f), Vector3.one * 0.24f).GetComponent<Renderer>();
		sh.redOn = lampRed; sh.amberOn = lampAmber; sh.greenOn = lampGreen; sh.off = lampOff;
	}

	// ---------- Sloped roofs (gable) for small houses: rusty tin or orange tiles ----------
	static bool GableRoof(List<Vector3> poly, float h, MeshPart walls)
	{
		if (poly.Count != 4) return false;
		Vector3 e0 = poly[1] - poly[0], e1 = poly[2] - poly[1];
		if (Mathf.Abs(Vector3.Dot(e0.normalized, e1.normalized)) > 0.2f) return false;   // only (almost) rectangles
		bool along0 = e0.magnitude >= e1.magnitude;   // the ridge goes along the long side
		Vector3 a = poly[0], b = poly[1], c = poly[2], d = poly[3];
		if (!along0) { Vector3 t = a; a = b; b = c; c = d; d = t; }
		// a-b and d-c are the long sides; the ridge goes from the middle of a-d to the middle of b-c
		float span = Vector3.Distance(a, d);
		float rise = Mathf.Clamp(span * 0.28f, 0.8f, 3f);
		Vector3 over = (b - a).normalized * 0.35f, outA = (a - d).normalized * 0.45f;
		Vector3 up = Vector3.up * h, top = Vector3.up * (h + rise);
		Vector3 r0 = (a + d) / 2f - over, r1 = (b + c) / 2f + over;
		bool tin = rng.NextDouble() < 0.65;
		MeshPart roof = Part(tin ? "Tin Roofs" : "Tile Roofs", tin ? tinRoof : tileRoof, false);
		// two slopes (with a little overhang)
		Quad(roof, b + over + outA + up, r1 + top, r0 + top, a - over + outA + up);
		Quad(roof, d - over - outA + up, r0 + top, r1 + top, c + over - outA + up);
		// the triangle ends (gables) in the wall color
		MeshPart gables = walls;
		int s = gables.v.Count;
		gables.v.Add(a + up); gables.v.Add(d + up); gables.v.Add((a + d) / 2f + top);
		gables.v.Add(c + up); gables.v.Add(b + up); gables.v.Add((b + c) / 2f + top);
		gables.t.AddRange(new[] { s, s + 1, s + 2, s + 3, s + 4, s + 5 });
		return true;
	}

	static void RiverAndSignalMaterials()
	{
		riverMat = Mat("Fleuve Congo", new Color(0.3f, 0.29f, 0.24f), 0.97f);   // brown water, shiny: it mirrors the sky
		tinRoof = GroundMat("Tin Roof", "rusty_corrugated_iron", 2.5f, Color.white, 0.35f);
		tileRoof = GroundMat("Tile Roof", "roof_tiles_14", 2.5f, Color.white, 0.15f);
		tinRoof.SetFloat("_Cull", 0f);   // roofs: both sides
		tileRoof.SetFloat("_Cull", 0f);
		signalBox = Mat("Signal Box", new Color(0.08f, 0.08f, 0.09f), 0.4f);
		lampOff = Mat("Signal Off", new Color(0.12f, 0.12f, 0.12f), 0.6f);
		lampRed = Unlit("Signal Red", new Color(1f, 0.12f, 0.08f));
		lampAmber = Unlit("Signal Amber", new Color(1f, 0.62f, 0.05f));
		lampGreen = Unlit("Signal Green", new Color(0.15f, 1f, 0.35f));
	}
}
