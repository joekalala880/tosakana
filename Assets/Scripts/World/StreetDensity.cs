using System.Collections.Generic;
using UnityEngine;

// V20p: how full the streets are, everywhere in Kinshasa and not only in Gombe. Four things decide it:
//   1. the roads really around you (metres of boulevard, avenue, small street) and the houses along them (from the map tiles):
//      an empty hill or a field road in Maluku stays quiet, a dense cité is full;
//   2. the commune (how many people are outside, how many cars, how late it stays awake);
//   3. the hour (the morning and evening rush, the quiet after midnight);
//   4. the rain (fewer people walk).
// The commune numbers are an artistic reading of the city, not a survey: change them here.
// Cars and people that are not needed SLEEP: switched off and out of every list, so they cost nothing. Only the ones around
// you are moved, drawn and thought about. They fall asleep and wake up away from you or behind the camera.
// Start the game with -noDensity for the same number everywhere, as before.
public static class StreetDensity
{
	public static readonly bool Off = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-noDensity") >= 0;

	public struct Life { public float people, cars, night; public Life(float p, float c, float n) { people = p; cars = c; night = n; } }
	//                                                                              people cars  night (0 = asleep early, 1 = awake all night)
	static readonly Dictionary<string, Life> ByCommune = new Dictionary<string, Life> {
		{ "Gombe",        new Life(1.00f, 1.00f, 0.35f) },   // offices, boulevards
		{ "Kinshasa",     new Life(1.25f, 1.00f, 0.35f) }, { "Barumbu",     new Life(1.15f, 0.95f, 0.35f) }, { "Lingwala",    new Life(1.05f, 0.90f, 0.45f) },   // the big market side
		{ "Kalamu",       new Life(1.25f, 0.95f, 0.90f) }, { "Kasa-Vubu",   new Life(1.20f, 0.95f, 0.80f) }, { "Bandalungwa", new Life(1.15f, 0.90f, 0.90f) },   // Matonge, Victoire, Bandal: awake late
		{ "Ngiri-Ngiri",  new Life(1.15f, 0.80f, 0.60f) }, { "Kintambo",    new Life(1.10f, 0.95f, 0.50f) },
		{ "Limete",       new Life(0.95f, 1.00f, 0.35f) }, { "Ngaliema",    new Life(0.85f, 0.90f, 0.30f) }, { "Mont Ngafula", new Life(0.75f, 0.70f, 0.20f) },
		{ "Lemba",        new Life(1.10f, 0.90f, 0.60f) }, { "Matete",      new Life(1.20f, 0.85f, 0.50f) }, { "Ngaba",        new Life(1.20f, 0.90f, 0.50f) },
		{ "Makala",       new Life(1.15f, 0.70f, 0.40f) }, { "Bumbu",       new Life(1.20f, 0.65f, 0.40f) }, { "Selembao",     new Life(1.10f, 0.70f, 0.35f) },
		{ "Kisenso",      new Life(1.05f, 0.45f, 0.30f) }, { "N'djili",     new Life(1.20f, 0.85f, 0.50f) }, { "Masina",       new Life(1.25f, 0.95f, 0.50f) },
		{ "Kimbanseke",   new Life(1.10f, 0.60f, 0.35f) }, { "Nsele",       new Life(0.70f, 0.70f, 0.20f) }, { "Maluku",       new Life(0.55f, 0.50f, 0.15f) } };
	static readonly Life Other = new Life(0.5f, 0.5f, 0.15f);
	public static int Known { get { return ByCommune.Count; } }
	public static Life Of(string commune) { Life l; return commune != null && ByCommune.TryGetValue(commune, out l) ? l : Other; }

	// 0..1 over the day (hour, value); in between a straight line
	static readonly float[] CarDay    = { 0f, .10f, 4f, .12f, 5.5f, .50f, 7f, 1f, 9.5f, .95f, 12f, .85f, 15f, .95f, 17f, 1f, 19f, .95f, 21f, .55f, 23f, .22f, 24f, .10f };
	static readonly float[] PeopleDay = { 0f, .05f, 4f, .08f, 5.5f, .50f, 7f, 1f, 10f, .95f, 13f, .85f, 16f, .95f, 18f, 1f, 20f, .70f, 22f, .28f, 24f, .05f };
	static float At(float[] c, float h) { for (int i = 2; i < c.Length; i += 2) if (h <= c[i]) return Mathf.Lerp(c[i - 1], c[i + 1], Mathf.InverseLerp(c[i - 2], c[i], h)); return c[c.Length - 1]; }
	public static float Cars(Life l, float hour) { float d = At(CarDay, hour); return l.cars * Mathf.Max(d, Late(hour) * l.night * 0.45f); }
	public static float People(Life l, float hour) { float d = At(PeopleDay, hour); return l.people * Mathf.Max(d, Late(hour) * l.night * 0.6f); }
	static float Late(float h) { return h >= 19f ? 1f - Mathf.InverseLerp(23.5f, 24f, h) * 0.3f : h < 4f ? Mathf.Lerp(0.7f, 0.1f, h / 4f) : 0f; }

	// how much of the traffic or of the walkers a road of this kind gets
	public static float RoadCars(float laneSpeed) { return laneSpeed >= 13f ? 1f : laneSpeed >= 11f ? 0.55f : 0.16f; }
	public static float RoadPeople(byte cls) { return cls <= 3 ? 1f : cls == 4 ? 0.95f : cls == 5 ? 0.85f : cls == 6 ? 0.6f : cls == 9 ? 0.9f : 0.35f; }

	// ---- the houses: built floor area in each 100 m square, in real coordinates (0 = nothing, 1 = a full cité block) ----
	static readonly Dictionary<Vector2Int, float> built = new Dictionary<Vector2Int, float>(); static readonly HashSet<Vector2Int> known = new HashSet<Vector2Int>();
	static Vector2Int CellOf(float x, float z) { return new Vector2Int(Mathf.FloorToInt(x / 100f), Mathf.FloorToInt(z / 100f)); }
	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Clear() { built.Clear(); known.Clear(); }
	public static void AddHouses(WorldTile t, Vector3 real)
	{
		for (float x = 50f; x < t.size; x += 100f) for (float z = 50f; z < t.size; z += 100f) known.Add(CellOf(real.x + x, real.z + z));
		if (t.buildings == null) return;
		foreach (WorldTile.Building b in t.buildings)
		{
			if (b.pts == null || b.pts.Length < 3) continue;
			float a = 0f; Vector2 c = Vector2.zero;
			for (int i = 0, j = b.pts.Length - 1; i < b.pts.Length; j = i++) { a += b.pts[j].x * b.pts[i].y - b.pts[i].x * b.pts[j].y; c += b.pts[i]; }
			c /= b.pts.Length; Vector2Int k = CellOf(real.x + c.x, real.z + c.y); float v;
			built.TryGetValue(k, out v); built[k] = v + Mathf.Abs(a) * 0.5f * Mathf.Clamp(b.levels, 1, 4) / 2600f;
		}
	}
	// 0.08 (open land) .. 1 (full); 1 where the map tile is not known (Gombe's own hand-built streets)
	public static float Houses(Vector3 real)
	{
		if (KinshasaWorld.InHandBuiltGombe(real)) return 1f;
		Vector2Int k = CellOf(real.x, real.z); if (!known.Contains(k)) return 1f;
		float s = 0f; for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) { float v; if (built.TryGetValue(new Vector2Int(k.x + a, k.y + b), out v)) s += Mathf.Min(1f, v) * (a == 0 && b == 0 ? 2f : 1f); }
		return Mathf.Lerp(0.08f, 1f, Mathf.Clamp01(s / 5f));   // (streets, yards and squares are part of a full neighbourhood)
	}
}

public partial class GombeLife
{
	readonly List<Mover> carsAsleep = new List<Mover>(), peopleAsleep = new List<Mover>();
	float nextSay, densTimer, countTimer, hourNow = 10f, roadM, walkM, housesNow = 1f; DayNight dayNight; WorldLabels labels; float[] walkBusy; string communeNow = ""; Camera eye;
	public int CarsWanted { get; private set; } public int PeopleWanted { get; private set; }
	public int CarsAsleep { get { return carsAsleep.Count; } } public int PeopleAsleep { get { return peopleAsleep.Count; } }
	public string DensityReport()
	{
		return communeNow + " at " + hourNow.ToString("0.0") + " h: cars " + cars.Count + " of " + CarsWanted + ", people " + people.Count + " of " + PeopleWanted + " (asleep " + carsAsleep.Count + " and " + peopleAsleep.Count
			+ "); roads count " + roadM.ToString("0") + ", walks " + walkM.ToString("0") + ", houses " + housesNow.ToString("0.00") + "; " + walkSay;
	}

	void Density(float dt, Transform f)
	{
		if (StreetDensity.Off || f == null || baseCars < 0) return;
		Vector3 realAt = f.position + FloatingOrigin.WorldOffset;
		if ((realAt - lastFocus).sqrMagnitude > 40f * 40f) { arriving = 3f; calm = arrivedFor = 0f; countTimer = 0f; walkSpots.sum.Clear(); laneSpots.sum.Clear(); } lastFocus = realAt;
		if (arriving > 0f)
		{
			// the map comes in piece by piece: wait until it is all there and no new street has come for a second, then spread everybody once more
			// over all of it (Ngaliema: the pieces came with more than a second between them, and everybody was put on the first ones, far from you)
			arrivedFor += dt; bool ready = arrivedFor > 1.5f && (KinshasaWorld.Instance == null || KinshasaWorld.Instance.Settled) || arrivedFor > 25f;
			int have = walkSpots.pick.Count + laneSpots.pick.Count; calm = have > 0 && have == spotsBefore ? calm + dt : 0f; spotsBefore = have; countTimer = Mathf.Min(countTimer, 0.4f);
			if (calm > 1f && ready)
			{
				foreach (Mover m in people) if (m.t != null && !m.down && m.mood == 0 && m.ride == null) PlacePerson(m, true);
				foreach (Mover m in cars) if (m.t != null && m.stopFor == null && m.ride == null && m.dwell <= 0f) PlaceCar(m, true);
				arriving = calm = 0f;
			}
		}
		countTimer -= dt; if (countTimer <= 0f || CarsWanted < 0) { countTimer = 1.5f; CountAround(f.position); FindSpots(f.position); if (Time.realtimeSinceStartup > nextSay) { nextSay = Time.realtimeSinceStartup + 60f; Debug.Log("TOSAKANA-DENSITY " + DensityReport()); } }
		densTimer -= dt; if (densTimer > 0f) return; densTimer = 0.2f;
		if (eye == null) eye = Camera.main;
		// a few at a time
		for (int i = 0; i < 3 && cars.Count > CarsWanted; i++) if (!Rest(cars, carsAsleep, f)) break;
		for (int i = 0; i < 4 && people.Count > PeopleWanted; i++) if (!Rest(people, peopleAsleep, f)) break;
		for (int i = 0; i < 2 && cars.Count < CarsWanted; i++) Rouse(cars, carsAsleep, true);
		for (int i = 0; i < 3 && people.Count < PeopleWanted; i++) Rouse(people, peopleAsleep, false);
	}

	// what is around you: metres of road and sidewalk (a boulevard counts more than a small street, houses count), the commune, the hour
	void CountAround(Vector3 at)
	{
		if (dayNight == null) dayNight = FindObjectOfType<DayNight>(); if (labels == null) labels = FindObjectOfType<WorldLabels>();
		if (dayNight != null) hourNow = dayNight.hour;
		Vector3 off = FloatingOrigin.WorldOffset, real = at + off;
		communeNow = labels != null ? labels.CommuneAt(new Vector2(real.x, real.z)) : "Gombe"; if (string.IsNullOrEmpty(communeNow) && KinshasaWorld.InHandBuiltGombe(real)) communeNow = "Gombe";
		roadM = walkM = 0f; float hs = 0f; int hn = 0, cx = Mathf.FloorToInt(at.x / Cell), cz = Mathf.FloorToInt(at.z / Cell);
		for (int a = -3; a <= 3; a++)
			for (int b = -3; b <= 3; b++)
			{
				if (a * a + b * b > 10) continue;
				Vector2Int k = new Vector2Int(cx + a, cz + b); List<Vector2> list; bool near = a * a + b * b <= 5;
				float h = StreetDensity.Houses(new Vector3((k.x + 0.5f) * Cell, 0, (k.y + 0.5f) * Cell) + off); hs += h; hn++;
				if (laneCells.TryGetValue(k, out list)) foreach (Vector2 e in list) { int l = (int)e.x; roadM += 20f * StreetDensity.RoadCars(laneSpeed != null && l < laneSpeed.Length ? laneSpeed[l] : 11f) * Mathf.Lerp(0.45f, 1f, h); }
				if (near && walkCells.TryGetValue(k, out list)) foreach (Vector2 e in list) walkM += 15f * WalkBusy((int)e.x) * h;
			}
		housesNow = hs / Mathf.Max(1, hn);
		StreetDensity.Life life = StreetDensity.Of(communeNow); float wet = Weather.Instance != null && Weather.Instance.raining ? 0.6f : 1f, share = GameSettings.Share;
		// at the busiest hour: a car every 45 m of lane, someone every 18 m of sidewalk; never more than your graphics level allows
		CarsWanted = Mathf.RoundToInt(Mathf.Min(baseCars * share * 1.05f, Mathf.Min(baseCars * share, roadM / 45f) * StreetDensity.Cars(life, hourNow)));
		PeopleWanted = Mathf.RoundToInt(Mathf.Min(basePeople * share * 1.25f, Mathf.Min(basePeople * share, walkM / 18f) * StreetDensity.People(life, hourNow) * wet));
	}

	// for the checks: the nearest car lane, and who is there now
	public bool StreetNear(Vector3 near, out Vector3 at, out Vector3 along)
	{
		at = along = Vector3.zero; float best = 1e9f; int cx = Mathf.FloorToInt(near.x / Cell), cz = Mathf.FloorToInt(near.z / Cell);
		for (int a = -4; a <= 4; a++) for (int b = -4; b <= 4; b++)
		{
			List<Vector2> list; if (!laneCells.TryGetValue(new Vector2Int(cx + a, cz + b), out list)) continue;
			foreach (Vector2 e in list)
			{
				Vector3 dir, p = Sample(lanePoints, laneStart[(int)e.x], laneLen[(int)e.x], e.y, out dir); float d = new Vector2(p.x - near.x, p.z - near.z).sqrMagnitude; if (d >= best || dir.sqrMagnitude < 0.1f) continue; dir.Normalize();
				Vector3 q = p + Vector3.Cross(Vector3.up, dir) * 4.5f;   // (the roadside, not the lane)
				if (Wall(q + Vector3.up * 70f, Vector3.down, 67.5f, 0.6f) || Wall(q + Vector3.up * 1.6f - dir * 6f, dir, 22f, 0.5f)) continue;   // (some houses stand on the roadside: not there)
				best = d; at = q; along = dir;
			}
		}
		return best < 1e8f;
	}
	static bool Wall(Vector3 from, Vector3 way, float far, float wide) { RaycastHit h; return Physics.SphereCast(from, wide, way, out h, far, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && h.rigidbody == null; }
	// for the films: a straight, free stretch of sidewalk near a point
	public bool LongWalk(Vector3 near, float length, out Vector3 at, out float yaw)
	{
		at = near; yaw = 0f; float best = 1e9f; int cx = Mathf.FloorToInt(near.x / Cell), cz = Mathf.FloorToInt(near.z / Cell);
		for (int a = -4; a <= 4; a++) for (int b = -4; b <= 4; b++)
		{
			List<Vector2> list; if (!walkCells.TryGetValue(new Vector2Int(cx + a, cz + b), out list)) continue;
			foreach (Vector2 e in list)
			{
				int w = (int)e.x; float[] len = walkLen[w]; if (e.y + length > len[len.Length - 1]) continue;
				Vector3 d0, d1, p = Sample(walkPoints, walkStart[w], len, e.y, out d0), q = Sample(walkPoints, walkStart[w], len, e.y + length * 0.5f, out d1), z = Sample(walkPoints, walkStart[w], len, e.y + length, out d1);
				float d = (p - near).sqrMagnitude; if (d >= best) continue; Vector3 v = z - p; v.y = 0f; if (v.magnitude < length * 0.99f) continue; v.Normalize();
				Vector3 m = q - p; m.y = 0f; if ((m - v * Vector3.Dot(m, v)).magnitude > 0.5f) continue;
				RaycastHit h; if (Physics.SphereCast(p + Vector3.up * 1.1f, 0.45f, v, out h, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && h.rigidbody == null) continue;
				Vector3 s = Vector3.Cross(Vector3.up, v); if (Physics.Raycast(p + Vector3.up * 1.1f + v * 10f, s, 4.6f) || Physics.Raycast(p + Vector3.up * 1.1f + v * 25f, s, 4.6f)) continue;   // (room for the side camera)
				best = d; at = p; yaw = Quaternion.LookRotation(v).eulerAngles.y;
			}
		}
		return best < 1e8f;
	}
	public void CountLife(out int c, out int cm, out int p, out int pm)
	{
		c = cm = p = pm = 0; Transform f = Focus(); if (f == null) return;
		foreach (Mover m in cars) if (m.t != null && (m.t.position - f.position).sqrMagnitude < radius * radius) { c++; if (m.speed > 0.5f) cm++; }
		foreach (Mover m in people) if (m.t != null && (m.t.position - f.position).sqrMagnitude < radius * radius * 0.4f) { p++; if (!m.down && m.gawk <= 0f) pm++; }
	}

	// (the checks) how many you can really see from here: in the picture, not behind a house; and everybody within 60 m
	public void CountSeen(out int people1, out int cars1, out int near)
	{
		people1 = cars1 = near = 0; eye = Camera.main; Transform f = Focus(); if (f == null || eye == null) return;
		foreach (Mover m in people) if (m.t != null) { if (Seen(m.t.position, 110f)) people1++; if ((m.t.position - f.position).sqrMagnitude < 3600f) near++; }
		foreach (Mover m in cars) if (m.t != null && Seen(m.t.position, 160f)) cars1++;
	}

	// (the checks, to find what costs time) hide or show the bodies of the street: "people", "cars", "shadows"
	public void PerfHide(string what, bool hide)
	{
		foreach (Mover m in what == "cars" ? cars : people) if (m.t != null) foreach (Renderer x in m.t.GetComponentsInChildren<Renderer>(true))
			if (what == "shadows") x.shadowCastingMode = hide ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On; else x.forceRenderingOff = hide;
	}

	float WalkBusy(int walk) { return walkBusy != null && walk < walkBusy.Length ? walkBusy[walk] : 1f; }   // (Gombe's own sidewalks: 1)

	// ---- where they go: the street you are on and the busy ones around it, not every back alley in a circle of 200 m (130 people were
	// "around you" and the street looked empty). A list of the free places near you, with how busy each is; made every 1.5 s.
	class Spots { public readonly List<Vector2> pick = new List<Vector2>(); public readonly List<Vector3> pos = new List<Vector3>(); public readonly List<float> sum = new List<float>(); }
	readonly Spots walkSpots = new Spots(), laneSpots = new Spots(); readonly HashSet<int> yours = new HashSet<int>(); Vector3 lastFocus; float arriving = 3f, calm, arrivedFor; int spotsBefore;
	bool Driving { get { return play != null && play.InCar; } }
	float PeopleFar { get { return StreetDensity.Off ? radius * 0.6f : Driving ? 235f : 170f; } }
	float CarsFar { get { return StreetDensity.Off ? radius : Driving ? 330f : 270f; } }
	bool Arriving { get { return !StreetDensity.Off && arriving > 0f; } }   // (just loaded or jumped across the map: fill the street at once)

	void FindSpots(Vector3 at)
	{
		Gather(laneSpots, laneCells, lanePoints, laneStart, laneLen, at, CarsFar - 15f, 22f, false);
		Gather(walkSpots, walkCells, walkPoints, walkStart, walkLen, at, PeopleFar - 12f, 16f, true);
	}
	void Gather(Spots s, Dictionary<Vector2Int, List<Vector2>> cells, Vector3[] pts, int[] start, float[][] lens, Vector3 at, float far, float beside, bool walk)
	{
		s.pick.Clear(); s.pos.Clear(); s.sum.Clear(); yours.Clear(); at.y = 0f; int covered = 0; float nearest = beside; if (!walk) line = Vector3.zero;   // (the line of the road you are on, found with the lanes, is used for its sidewalks too)
		int r = Mathf.CeilToInt(far / Cell), cx = Mathf.FloorToInt(at.x / Cell), cz = Mathf.FloorToInt(at.z / Cell); Vector3 dir;
		for (int a = -r; a <= r; a++) for (int b = -r; b <= r; b++)
		{
			List<Vector2> list; if (!cells.TryGetValue(new Vector2Int(cx + a, cz + b), out list)) continue;
			foreach (Vector2 e in list)
			{
				Vector3 p = Sample(pts, start[(int)e.x], lens[(int)e.x], e.y, out dir); float dx = p.x - at.x, dz = p.z - at.z, d = dx * dx + dz * dz;
				if (d > far * far) continue; if (walk && Covered(p)) { covered++; continue; }   // (a house stands on this piece of sidewalk)
				if (d < beside * beside) yours.Add((int)e.x); s.pick.Add(e); s.pos.Add(p); if (walk || d > 1600f) continue;
				Vector3 way = dir.normalized; float along = Mathf.Abs(dx * way.x + dz * way.z), off1 = Mathf.Abs(dx * way.z - dz * way.x); if (along < 14f && off1 + along * 0.05f < nearest) { nearest = off1 + along * 0.05f; on = p; line = Vector3.Cross(Vector3.up, way); }
			}
		}
		// your own street: the pieces beside you, and those further along the same line (many streets are cut in pieces at every crossing)
		mine.Clear(); for (int i = 0; i < s.pick.Count; i++) mine.Add(yours.Contains((int)s.pick[i].x) || line != Vector3.zero && Mathf.Abs(Vector3.Dot(s.pos[i] - on, line)) < 15f);
		float own = 0f, other = 0f; List<float> w = spotW; w.Clear(); Vector3 off = FloatingOrigin.WorldOffset;
		for (int i = 0; i < s.pick.Count; i++)
		{
			int k = (int)s.pick[i].x; float d = Vector3.Distance(s.pos[i], at + Vector3.up * s.pos[i].y);
			float v = (walk ? WalkBusy(k) * WalkBusy(k) * StreetDensity.Houses(s.pos[i] + off) : StreetDensity.RoadCars(laneSpeed != null && k < laneSpeed.Length ? laneSpeed[k] : 11f)) * Mathf.Lerp(1f, 0.2f, d / far);
			w.Add(v); if (mine[i]) own += v; else other += v;
		}
		// about half of everybody is on your own street (never more than one person every 6 m of it, or one car every 25 m)
		float room = 0f; foreach (bool m in mine) if (m) room += walk ? 15f / 6f : 20f / 25f;
		float share = Mathf.Min(walk ? 0.6f : 0.5f, room / Mathf.Max(1f, walk ? PeopleWanted : CarsWanted)), up = own > 0f && other > 0f ? Mathf.Max(1f, share * other / ((1f - share) * own)) : 1f, total = 0f;
		for (int i = 0; i < w.Count; i++) { total += w[i] * (mine[i] ? up : 1f); s.sum.Add(total); }
		if (walk) walkSay = "your street has room for " + room.ToString("0") + " (" + yours.Count + " pieces beside you), share " + share.ToString("0.00") + ", " + s.pick.Count + " places free, " + covered + " under houses";
	}
	Vector3 line, on; readonly List<bool> mine = new List<bool>(); string walkSay = "";
	static bool HouseOn(Vector3 p) { RaycastHit h; return Physics.Raycast(p + Vector3.up * 70f, Vector3.down, out h, 69.8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && (h.collider.name.StartsWith("Buildings") || h.collider.name.StartsWith("Houses")); }
	static bool Covered(Vector3 p) { RaycastHit h; return Physics.Raycast(p + Vector3.up * 70f, Vector3.down, out h, 67.8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && h.rigidbody == null; }
	// (the checks) where the people are, along your street (metres ahead of you: how many) and elsewhere
	public string Where(Vector3 at, Vector3 along)
	{
		int[] n = new int[9]; int seen = 0, hid = 0, side = 0; foreach (Mover m in people) if (m.t != null) { Vector3 d = m.t.position - at; d.y = 0f; float a = Vector3.Dot(d, along); if ((d - along * a).magnitude > 18f) { side++; continue; } n[Mathf.Clamp(Mathf.RoundToInt(a / 40f) + 4, 0, 8)]++; if (a > 0f && a < 100f) { if (Seen(m.t.position, 110f)) seen++; else hid++; } }
		return "on this street, 40 m pieces from behind to ahead: " + string.Join(" ", n) + "; ahead within 100 m: " + seen + " in sight, " + hid + " hidden; other streets " + side;
	}
	// (the checks) what stands over the sidewalks within 80 m of you: name, how high, how many places, one of them (real map metres)
	public string Roofs(Vector3 at)
	{
		Dictionary<string, int> n = new Dictionary<string, int>(); Dictionary<string, string> one = new Dictionary<string, string>(); int free = 0; Vector3 dir, off = FloatingOrigin.WorldOffset; int cx = Mathf.FloorToInt(at.x / Cell), cz = Mathf.FloorToInt(at.z / Cell), r = Mathf.CeilToInt(80f / Cell);
		for (int a = -r; a <= r; a++) for (int b = -r; b <= r; b++)
		{
			List<Vector2> list; if (!walkCells.TryGetValue(new Vector2Int(cx + a, cz + b), out list)) continue;
			foreach (Vector2 e in list)
			{
				Vector3 p = Sample(walkPoints, walkStart[(int)e.x], walkLen[(int)e.x], e.y, out dir); if (new Vector2(p.x - at.x, p.z - at.z).sqrMagnitude > 6400f) continue;
				RaycastHit h; if (!Physics.Raycast(p + Vector3.up * 70f, Vector3.down, out h, 67.8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || h.rigidbody != null) { free++; continue; }
				Transform t = h.collider.transform; string k = t.name + (t.parent != null ? " in " + t.parent.name : ""); int c; n.TryGetValue(k, out c); n[k] = c + 1; one[k] = (h.point.y - p.y).ToString("0") + " m up, triangle " + h.triangleIndex + ", place " + (p + off).ToString("F1");
			}
		}
		string say = "sidewalk places within 80 m: " + free + " free"; foreach (var kv in n) say += "; " + kv.Value + " under [" + kv.Key + "] " + one[kv.Key]; return say;
	}
	readonly List<float> spotW = new List<float>();

	// a place for someone who comes or comes back: not before your eyes (behind a house, behind you, or far away), unless you just arrived
	bool PickSpot(bool walk, bool anywhere, out Vector2 pick)
	{
		Spots s = walk ? walkSpots : laneSpots; pick = Vector2.zero; if (s.sum.Count == 0 || s.sum[s.sum.Count - 1] <= 0f) return false;
		int i = s.sum.BinarySearch(Random.value * s.sum[s.sum.Count - 1]); if (i < 0) i = ~i; i = Mathf.Min(i, s.sum.Count - 1);
		if (!anywhere && !Arriving)
		{
			Transform f = Focus(); float near = walk ? 30f : 60f; if (f != null && (s.pos[i] - f.position).sqrMagnitude < near * near) return false;
			if (f != null && Driving && Mathf.Abs(play.car.Speed) > 5f && Vector3.Dot(s.pos[i] - f.position, f.forward * Mathf.Sign(play.car.Speed)) < 0f && Random.value < 0.8f) return false;   // (you drive on: ahead of you)
			if (Seen(s.pos[i], walk ? 125f : 200f)) return false;
		}
		pick = s.pick[i]; if (walk) pick.y += Random.Range(-7f, 7f); return true;
	}

	bool Seen(Vector3 p, float far)
	{
		if (eye == null) return false; Vector3 d = p - eye.transform.position; float m = d.magnitude;
		if (m >= far || Vector3.Dot(eye.transform.forward, d) <= m * 0.55f) return false;
		RaycastHit h; Vector3 to = p + Vector3.up * 1.7f - eye.transform.position;   // (a house or a wall in between: you can't see it)
		return !(Physics.Raycast(eye.transform.position, to, out h, to.magnitude - 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && h.rigidbody == null);
	}

	bool Rest(List<Mover> awake, List<Mover> asleep, Transform f)
	{
		int best = -1; float bd = 45f * 45f;
		for (int i = 0; i < awake.Count; i++)
		{
			Mover m = awake[i]; if (m.t == null || m.down || m.mood != 0 || m.ride != null || m.stopFor != null || m.dwell > 0f || m.gawk > 0f || m.dodge > 0f) continue;
			float d = (m.t.position - f.position).sqrMagnitude; if (d <= bd || Seen(m.t.position, m.car ? 190f : 130f)) continue; bd = d; best = i;
		}
		if (best < 0) return false;
		Mover s = awake[best]; awake.RemoveAt(best); s.t.gameObject.SetActive(false); asleep.Add(s); return true;
	}

	void Rouse(List<Mover> awake, List<Mover> asleep, bool car)
	{
		Mover m;
		if (asleep.Count > 0) { m = asleep[asleep.Count - 1]; asleep.RemoveAt(asleep.Count - 1); if (m.t == null) return; m.t.gameObject.SetActive(true); if (car) PlaceCar(m, false); else PlacePerson(m, false); }
		else m = car ? NewCar(Random.Range(0, 100)) : NewPerson(false);
		awake.Add(m);
	}

	void WakeNobody() { foreach (Mover m in carsAsleep) if (m.t != null) Destroy(m.t.gameObject); foreach (Mover m in peopleAsleep) if (m.t != null) Destroy(m.t.gameObject); carsAsleep.Clear(); peopleAsleep.Clear(); }

	// is this a good place for a walker? (busy streets and full neighbourhoods first; not popping up before your eyes)
	bool GoodWalk(int path, Vector3 p, bool anywhere, int tries)
	{
		if (StreetDensity.Off) return true;
		if (!anywhere && tries < 34 && Seen(p, 120f)) return false;
		return tries >= 28 || Random.value <= WalkBusy(path) * StreetDensity.Houses(p + FloatingOrigin.WorldOffset);
	}
	bool GoodRoad(Vector3 p, bool anywhere, int tries)
	{
		if (StreetDensity.Off) return true;
		if (!anywhere && tries < 34 && Seen(p, 170f)) return false;
		return true;
	}
}
