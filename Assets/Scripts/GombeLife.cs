using System.Collections.Generic;
using UnityEngine;

// Version 17: life in Gombe. Cars and yellow taxis drive in their lanes on the real streets and turn at the crossroads;
// people walk on the sidewalks; vendors sell from their basins. Only the ones near you exist: when a car or a person is
// far away, it is moved to a new place near you (a pool, so the city stays full without slowing your Mac down).
public partial class GombeLife : MonoBehaviour, IOriginShift   // (how many, by commune, hour and road: World/StreetDensity.cs)
{
	[Header("Lanes (cars) and sidewalks (people), made from the real streets")]
	public Vector3[] lanePoints;
	public int[] laneStart, laneLength;
	public float[] laneSpeed;           // m/s: avenues faster than small streets
	public Vector3[] walkPoints;
	public int[] walkStart, walkLength;

	[Header("Who")]
	public GameObject carPrefab;
	public GameObject personPrefab;
	public GameObject policePrefab;
	public Material[] carColors;
	public Material taxiColor;
	public Vector3[] vendorSpots;       // street vendors with their basins (they stay in their place)
	public float[] vendorYaw;
	public int carCount = 80;   // V20: the boulevards were nearly empty with 45 (Kinshasa's main roads are packed)
	public int peopleCount = 110;
	public float radius = 330f;         // cars and people further than this are moved near you

	class Mover
	{
		public Transform t;
		public bool car;
		public int path;
		public float dist;
		public float half = 2f;           // half its length (a bus is 6 m, a wewa 1 m)
		public MotoLean moto;
		public float speed, wanted;
		public int dir = 1;               // people can walk both ways
		public Body body;
		public float cycle;
		public bool down;                 // knocked down by a car
		public float downTimer;
		public int health = 100;
		public int mood;                  // 0 = walking, 1 = fighting you, 2 = running away
		public float moodTimer, attackTimer, windup;
		// V20 street reactions: a jump out of the way of your car, a stop to stare at an accident
		public float look; public float dodge, gawk;
		public Vector3 off, dodgeDir, gawkAt;
		public float stuck, backing;   // V20p: no gridlock
		public float lat, latWant, latHold; public bool giving;
		// V20: taxis and minibuses pick people up: role 1 taxi, 2 minibus or bus; stopFor = the person they stop for
		public int role; public float nextStop, dwell, stopTimer; public Mover stopFor, ride;
		public float side, sideWant, room = 1f;   // V20p: on foot, the step to the side (m, + = right) and the pace kept behind someone   // V20: pulled to the side of the lane (to let someone pass, or a wewa through a gap)
	}
	public int Dodged { get; private set; }
	// for the checks: traffic vehicles closer than their own size (their bodies inside each other), worst case now
	public int Overlapping()
	{
		int n = 0;
		for (int i = 0; i < cars.Count; i++)
			for (int j = i + 1; j < cars.Count; j++)
			{
				Mover a = cars[i], b = cars[j];
				if (a.t == null || b.t == null || (a.t.position - b.t.position).sqrMagnitude > 200f) continue;
				float g = Gap(a, a.t.position, a.t.forward, b);
				if (g < -0.3f)   // bodies inside each other by more than 30 cm
				{
					n++;
					if (n == 1) Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
						"TOSAKANA-OVERLAP {0} and {1}: {2:0.0} m inside; speeds {3:0.0}/{4:0.0}, side {5:0.0}/{6:0.0}, backing {7:0.0}/{8:0.0}, stuck {9:0}/{10:0} s, lanes {11}/{12}, angle {13:0}",
						a.t.name, b.t.name, -g, a.speed, b.speed, a.lat, b.lat, a.backing, b.backing, a.stuck, b.stuck, a.path, b.path, Vector3.Angle(a.t.forward, b.t.forward)));
				}
			}
		return n;
	}
	public int Refused { get; private set; }   // moves refused because they would touch another vehicle

	// a vehicle's body as circles along its length (a wewa: one small circle; a car: two; a bus: three)
	static int Circles(Mover m, Vector3 pos, Vector3 fwd, Vector3[] c, out float r)
	{
		if (m.half <= 1.2f) { r = 0.5f; c[0] = pos; return 1; }
		r = 0.95f;
		int n = m.half > 3.5f ? 3 : 2;
		float reach = m.half - r;
		for (int i = 0; i < n; i++) c[i] = pos + fwd * Mathf.Lerp(-reach, reach, n == 1 ? 0.5f : i / (float)(n - 1));
		return n;
	}
	readonly Vector3[] ca = new Vector3[3], cb = new Vector3[3];
	float Gap(Mover a, Vector3 pa, Vector3 fa, Mover b)
	{
		float ra, rb;
		int na = Circles(a, pa, fa, ca, out ra), nb = Circles(b, b.t.position, b.t.forward, cb, out rb);
		float best = float.MaxValue;
		for (int i = 0; i < na; i++) for (int j = 0; j < nb; j++) { Vector3 d = cb[j] - ca[i]; d.y = 0; best = Mathf.Min(best, d.magnitude - ra - rb); }
		return best;
	}
	// would this move bring m's body into (or deeper into) another vehicle's?
	bool WouldTouch(Mover m, Vector3 p, Vector3 dir)
	{
		Vector3 nf = dir.sqrMagnitude > 0.01f ? dir.normalized : m.t.forward;
		foreach (Mover o in cars)
		{
			if (o == m || o.t == null) continue;
			Vector3 d = o.t.position - p;
			float lim = m.half + o.half + 1f;
			if (d.x * d.x + d.z * d.z > lim * lim) continue;
			float after = Gap(m, p, nf, o);
			if (after < 0.15f && after < Gap(m, m.t.position, m.t.forward, o) - 0.001f) return true;
		}
		return false;
	}
	int baseCars = -1, basePeople = -1;
	// V20: Low / Medium / High changed in the pause menu: fewer or more cars and people, at once
	public void ApplyGraphics()
	{
		if (baseCars < 0) return;   // (not started yet: Start reads the level)
		WakeNobody();
		int wantCars = Mathf.RoundToInt(baseCars * GameSettings.Share), wantPeople = Mathf.RoundToInt(basePeople * GameSettings.Share);
		while (cars.Count > wantCars) { Mover m = cars[cars.Count - 1]; cars.RemoveAt(cars.Count - 1); if (m.t != null) Destroy(m.t.gameObject); }
		while (cars.Count < wantCars) cars.Add(NewCar(Random.Range(0, 100)));
		for (int i = people.Count - 1; i >= 0 && people.Count > wantPeople; i--)
		{
			Mover m = people[i];
			if (m.down || m.mood != 0) continue;   // (not someone in the middle of something)
			people.RemoveAt(i); if (m.t != null) Destroy(m.t.gameObject);
		}
		while (people.Count < wantPeople) people.Add(NewPerson());
		carCount = wantCars; peopleCount = wantPeople;
	}
	public int Unjammed { get; private set; }
	public int PulledAside { get; private set; }   // V20: moved to the side of the lane to let someone pass / slip through
	public int GaveWay { get; private set; }       // V20: gave way at a crossroads (priorité à droite)
	public int Rerouted { get; private set; }
	public int Pickups { get; private set; }      // V20: people who waved down a taxi or a minibus and got in
	public int DropOffs { get; private set; }     // V20: passengers getting off a minibus or a bus
	public int StopsMissed { get; private set; }  // V20: stops given up (the person walked away, was hit, or the car could not reach them)      // V20: took another street because the next one was jammed
	static float HalfWidth(Mover m) { return m.half < 1.3f ? 0.4f : m.half > 2.6f ? 1.25f : 0.9f; }   // wewa, car, bus
	static Vector3 Side(Vector3 dir, float lat) { if (lat == 0f || dir.sqrMagnitude < 0.01f) return Vector3.zero; Vector3 r = Vector3.Cross(Vector3.up, dir.normalized); return r * lat; }
	// no vehicle body (and not you) within 0.3 m of m's body if it stood at p
	bool Clear(Mover m, Vector3 p, Vector3 dir)
	{
		foreach (Mover o in cars)
		{
			if (o == m || o.t == null) continue;
			Vector3 d = o.t.position - p;
			float lim = m.half + o.half + 1f;
			if (d.x * d.x + d.z * d.z > lim * lim) continue;
			if (Gap(m, p, dir, o) < 0.3f) return false;
		}
		Transform f = Focus();
		if (f != null && (f.position - p).sqrMagnitude < (m.half + 2.5f) * (m.half + 2.5f)) return false;
		return true;
	}
	// at a crossroads: drivers avoid the street where cars are standing still (another way round), otherwise any way
	int Choose(List<int> next)
	{
		if (next.Count == 1) return next[0];
		int pick = next[Random.Range(0, next.Count)];
		if (Jam(pick) < 2) return pick;
		int best = pick, bestJam = int.MaxValue;
		foreach (int b in next) { int j = Jam(b); if (j < bestJam) { bestJam = j; best = b; } }
		if (best != pick) Rerouted++;
		return best;
	}
	int Jam(int lane)
	{
		Vector3 s0 = lanePoints[laneStart[lane]];
		int n = 0;
		foreach (Mover o in cars) if (o.t != null && o.speed < 0.5f && (o.t.position - s0).sqrMagnitude < 25f * 25f) n++;
		return n;
	}
	public int BackedUp { get; private set; }
	public int Horns { get; private set; }
	float hornNext;
	GameSound soundCache;
	GameSound GameSoundCached() { if (soundCache == null) soundCache = FindObjectOfType<GameSound>(); return soundCache; }

	// in your camera's view and near enough to see (a car may only leave a jam where you can't see it go)
	static bool InYourSight(Vector3 p)
	{
		Camera c = Camera.main;
		if (c == null) return false;
		Vector3 v = c.WorldToViewportPoint(p);
		return v.z > 0f && v.z < 160f && v.x > -0.15f && v.x < 1.15f && v.y > -0.15f && v.y < 1.15f;
	}

	// the lane behind this car is free for a few metres (backing up never touches anybody either)
	bool BehindFree(Mover m)
	{
		Vector3 back = -m.t.forward, pos = m.t.position;
		foreach (Mover o in cars)
		{
			if (o == m) continue;
			Vector3 d = o.t.position - pos;
			float behind = Vector3.Dot(d, back);
			if (behind > 0f && behind < m.half + o.half + 3f && Mathf.Abs(Vector3.Dot(d, m.t.right)) < 2f) return false;
		}
		Transform f = Focus();
		if (f != null) { Vector3 d = f.position - pos; float behind = Vector3.Dot(d, back); if (behind > 0f && behind < m.half + 5f && Mathf.Abs(Vector3.Dot(d, m.t.right)) < 2.5f) return false; }
		return true;
	}
	float greetNext;

	readonly List<Mover> cars = new List<Mover>(), people = new List<Mover>(), police = new List<Mover>();
	public int PoliceCount { get { return police.Count; } }
	public int KnockedDown { get; private set; }
	const float Cell = 100f;
	readonly Dictionary<Vector2Int, List<Vector2>> laneCells = new Dictionary<Vector2Int, List<Vector2>>(), walkCells = new Dictionary<Vector2Int, List<Vector2>>();
	readonly Dictionary<int, GameObject> vendorsNow = new Dictionary<int, GameObject>();
	float vendorTimer;
	float[][] laneLen, walkLen;          // distance from the start of each point
	List<int>[] laneNext;                // which lanes start where a lane ends
	Transform focus;
	BenchmarkPlay play;

	public int CarCount { get { return cars.Count; } }
	// Version 19: traffic behaviour for the heavy-traffic test (a jam that moves, not parked cars)
	public int MovingCars { get { int n = 0; foreach (Mover m in cars) if (m.speed > 0.5f) n++; return n; } }
	public int WalkingPeople { get { int n = 0; foreach (Mover m in people) if (!m.down && m.speed > 0.2f) n++; return n; } }
	public float AverageCarSpeed { get { float v = 0; foreach (Mover m in cars) v += m.speed; return cars.Count > 0 ? v / cars.Count : 0; } }
	public int PeopleCount { get { return people.Count; } }
	public int Recycled { get; private set; }
	// long vehicles (half length 3 m and more: minibus, bus, truck): how far their body ends leave the lane, in metres.
	// "lift" = height of a body end above or below the lane under it; "swing" = how far the back axle sits off the lane.
	public float LongLiftMax, LongSwingMax; public int LongSamples, LongLifted;
	public void ResetLongStats() { LongLiftMax = LongSwingMax = 0f; LongSamples = LongLifted = 0; }
	// V20 (30 Dec): long vehicles ride on two axles that each follow the lane, so on hills and in bends the body tilts and turns
	// like a real bus instead of pivoting about its middle. -oneAxle is the old way (for comparison).
	public static readonly bool OneAxle = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-oneAxle") >= 0;
	public int Vendors { get; private set; }

	static readonly Color[] Clothes =
	{
		new Color(0.85f, 0.15f, 0.15f), new Color(0.1f, 0.35f, 0.8f), new Color(0.95f, 0.8f, 0.15f), new Color(0.9f, 0.9f, 0.88f),
		new Color(0.15f, 0.6f, 0.3f), new Color(0.6f, 0.2f, 0.6f), new Color(0.95f, 0.5f, 0.1f), new Color(0.2f, 0.2f, 0.22f),
	};
	static readonly Color[] Legs = { new Color(0.12f, 0.12f, 0.18f), new Color(0.25f, 0.3f, 0.5f), new Color(0.4f, 0.3f, 0.2f), new Color(0.15f, 0.15f, 0.15f), new Color(0.85f, 0.82f, 0.7f) };
	static readonly Color[] Skins = { new Color(0.36f, 0.22f, 0.14f), new Color(0.27f, 0.16f, 0.1f), new Color(0.45f, 0.29f, 0.18f), new Color(0.2f, 0.12f, 0.08f) };

	public static GombeLife Instance { get; private set; }
	void Awake() { Instance = this; FloatingOrigin.Listeners.Add(this); }
	void OnDestroy() { FloatingOrigin.Listeners.Remove(this); if (Instance == this) Instance = null; }

	// V20p: beyond 12 km the scene moves back by whole kilometers (FloatingOrigin). The lanes, sidewalks and vendor spots
	// move with it, so the traffic keeps living there. The cells keep (path, distance) only: they just change their key.
	// (The cars and people are in the scene, so they move with it.)
	public void OnOriginShift(Vector3 delta)
	{
		Shift(lanePoints, delta); Shift(walkPoints, delta); Shift(vendorSpots, delta);
		foreach (Mover m in people) m.gawkAt += delta;
		Vector2Int k = new Vector2Int(Mathf.RoundToInt(delta.x / Cell), Mathf.RoundToInt(delta.z / Cell));
		Rekey(laneCells, k); Rekey(walkCells, k);
	}
	static void Shift(Vector3[] a, Vector3 d) { if (a != null) for (int i = 0; i < a.Length; i++) a[i] += d; }
	static void Rekey(Dictionary<Vector2Int, List<Vector2>> cells, Vector2Int k)
	{
		if (k == Vector2Int.zero) return;
		List<KeyValuePair<Vector2Int, List<Vector2>>> all = new List<KeyValuePair<Vector2Int, List<Vector2>>>(cells);
		cells.Clear();
		foreach (KeyValuePair<Vector2Int, List<Vector2>> e in all) cells[e.Key + k] = e.Value;
	}

	// V20p: are there lanes within r of p? (FloatingOrigin lets the life sleep only where there are none: with no lane
	// near, every car would be "too far from you" and re-placed every frame)
	public bool LanesNear(Vector3 p, float r)
	{
		int reach = Mathf.CeilToInt(r / Cell), cx = Mathf.FloorToInt(p.x / Cell), cz = Mathf.FloorToInt(p.z / Cell);
		for (int a = -reach; a <= reach; a++)
			for (int b = -reach; b <= reach; b++)
			{
				List<Vector2> list;
				if (laneCells.TryGetValue(new Vector2Int(cx + a, cz + b), out list) && list.Count > 0) return true;
			}
		return false;
	}
	bool started;

	void Start()
	{
		play = FindObjectOfType<BenchmarkPlay>();
		if (carCount < 80) carCount = 80;   // V20 (the scene still holds V19's 45)
		if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-heavyTraffic") >= 0) { carCount *= 2; peopleCount *= 2; }   // Version 19: rush-hour test
		laneLen = Lengths(lanePoints, laneStart, laneLength);
		walkLen = Lengths(walkPoints, walkStart, walkLength);
		Index(lanePoints, laneStart, laneLen, laneCells, 20f);
		Index(walkPoints, walkStart, walkLen, walkCells, 15f);
		// Connect the lanes: the next lane starts near where this one ends and does not turn back
		laneNext = new List<int>[laneStart.Length];
		for (int a = 0; a < laneStart.Length; a++)
		{
			laneNext[a] = new List<int>();
			Vector3 end = LanePoint(a, laneLength[a] - 1), endDir = (end - LanePoint(a, laneLength[a] - 2)).normalized;
			foreach (int b in LanesStartingNear(end))
			{
				if (a == b) continue;
				Vector3 s = LanePoint(b, 0);
				if ((s - end).sqrMagnitude > 14f * 14f) continue;
				Vector3 sDir = (LanePoint(b, 1) - s).normalized;
				if (Vector3.Dot(endDir, sDir) > -0.4f) laneNext[a].Add(b);
			}
		}
		started = true;
		foreach (System.Action a in pendingStreets) a();
		pendingStreets.Clear();
		baseCars = carCount; basePeople = peopleCount;   // V20: the graphics level sets the share (High = all)
		carCount = Mathf.RoundToInt(baseCars * GameSettings.Share); peopleCount = Mathf.RoundToInt(basePeople * GameSettings.Share);
		for (int i = 0; i < carCount; i++) cars.Add(NewCar(i));
		for (int i = 0; i < peopleCount; i++) people.Add(NewPerson());
		UpdateVendors();
	}

	// ---------- V20p: the communes ----------
	// Gombe's lanes and sidewalks were drawn by hand for Gombe only: outside it the streets were empty. Each streamed tile of
	// the real map (KinshasaWorld) now adds its own roads: a lane each way (one on a one-way street), a sidewalk each side,
	// following the hills. The same cars, wewas, buses and people then come and go around you wherever you are.
	// Added once per tile and kept (the movers hold lane numbers), a few hundred points a tile.
	public static readonly bool NoStreets = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-noStreets") >= 0;   // (to compare)
	readonly HashSet<long> streetTiles = new HashSet<long>();
	readonly List<System.Action> pendingStreets = new List<System.Action>();
	public int StreetTiles { get { return streetTiles.Count; } }
	public int Lanes { get { return laneStart != null ? laneStart.Length : 0; } }

	public void AddStreets(long key, WorldTile t, Vector3 origin, float yOff)
	{
		if (t == null || t.roads == null || streetTiles.Contains(key) || NoStreets) return;
		if (!started) { pendingStreets.Add(() => AddStreets(key, t, origin, yOff)); return; }
		streetTiles.Add(key);
		StreetDensity.AddHouses(t, origin + FloatingOrigin.WorldOffset); List<float> wb = new List<float>();
		float tStart = Time.realtimeSinceStartup;
		List<Vector3> lp = new List<Vector3>(), wp = new List<Vector3>();
		List<int> ls = new List<int>(), ll = new List<int>(), ws = new List<int>(), wl = new List<int>();
		List<float> lv = new List<float>();
		foreach (WorldTile.Road r in t.roads)
		{
			if (r.pts == null || r.pts.Length < 2 || (r.flags & (2 | 4 | 8)) != 0) continue;   // bridges, tunnels, name-only
			if (WorldMesher.InHandBuilt(t, r.pts[0]) && WorldMesher.InHandBuilt(t, r.pts[r.pts.Length - 1])) continue;   // Gombe's own lanes there
			bool drive = r.cls >= 1 && r.cls <= 6, walk = (r.cls >= 3 && r.cls <= 6) || r.cls == 9 || r.cls == 10;
			if (!drive && !walk) continue;
			List<Vector2> c = new List<Vector2>();
			for (int i = 0; i < r.pts.Length - 1; i++)
			{
				int cuts = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(r.pts[i], r.pts[i + 1]) / 8f));
				for (int k = 0; k < cuts; k++) c.Add(Vector2.Lerp(r.pts[i], r.pts[i + 1], k / (float)cuts));
			}
			c.Add(r.pts[r.pts.Length - 1]);
			foreach (List<Vector2> part in OutsideGombe(t, c))
			{
				float half = r.width * 0.5f;
				if (drive)
				{
					float speed = r.cls <= 2 ? 15f : r.cls == 3 ? 13f : r.cls <= 5 ? 11f : 8f;
					bool oneway = (r.flags & 1) != 0;
					Side(t, origin, yOff, part, oneway ? 0f : half * 0.5f, false, lp, ls, ll, 0.12f); lv.Add(speed);
					if (!oneway) { Side(t, origin, yOff, part, half * 0.5f, true, lp, ls, ll, 0.12f); lv.Add(speed); }
				}
				if (walk)
				{
					wb.Add(StreetDensity.RoadPeople(r.cls)); if (r.cls < 9) wb.Add(StreetDensity.RoadPeople(r.cls));
					if (r.cls >= 9) Side(t, origin, yOff, part, 0f, false, wp, ws, wl, 0.05f);
					else { Side(t, origin, yOff, part, half + 1.3f, false, wp, ws, wl, 0.05f); Side(t, origin, yOff, part, half + 1.3f, true, wp, ws, wl, 0.05f); }
				}
			}
		}
		int lane0 = laneStart.Length, walk0 = walkStart.Length;
		Append(ref lanePoints, ref lanePointsUsed, ref laneStart, ref laneLength, lp, ls, ll);
		Append(ref walkPoints, ref walkPointsUsed, ref walkStart, ref walkLength, wp, ws, wl);
		if (laneSpeed == null || laneSpeed.Length < lane0) { float[] sp = new float[lane0]; for (int i = 0; i < lane0; i++) sp[i] = laneSpeed != null && i < laneSpeed.Length ? laneSpeed[i] : 11f; laneSpeed = sp; }
		System.Array.Resize(ref laneSpeed, laneStart.Length);
		{ int had = walkBusy != null ? walkBusy.Length : 0; System.Array.Resize(ref walkBusy, walkStart.Length); for (int i = had; i < walk0; i++) walkBusy[i] = 1f; for (int i = 0; i < wb.Count; i++) walkBusy[walk0 + i] = wb[i]; }
		for (int i = 0; i < lv.Count; i++) laneSpeed[lane0 + i] = lv[i];
		laneLen = Grow(laneLen, lanePoints, laneStart, laneLength, lane0);
		walkLen = Grow(walkLen, walkPoints, walkStart, walkLength, walk0);
		IndexFrom(lanePoints, laneStart, laneLen, laneCells, 20f, lane0);
		IndexFrom(walkPoints, walkStart, walkLen, walkCells, 15f, walk0);
		// connect: new lanes to whatever starts near their end, and old lanes that end near a new lane's start
		System.Array.Resize(ref laneNext, laneStart.Length);
		for (int a = lane0; a < laneStart.Length; a++) laneNext[a] = Connect(a);
		for (int b = lane0; b < laneStart.Length; b++)
		{
			Vector3 s0 = LanePoint(b, 0), sDir = (LanePoint(b, 1) - s0).normalized;
			foreach (int a in LanesEndingNear(s0))
			{
				if (a == b || a >= lane0 || laneNext[a].Contains(b)) continue;
				Vector3 end = LanePoint(a, laneLength[a] - 1), endDir = (end - LanePoint(a, laneLength[a] - 2)).normalized;
				if ((s0 - end).sqrMagnitude <= 14f * 14f && Vector3.Dot(endDir, sDir) > -0.4f) laneNext[a].Add(b);
			}
		}
		if (streetTiles.Count <= 40 || streetTiles.Count % 20 == 0)
			Debug.Log("TOSAKANA-STREETS tile " + streetTiles.Count + ": +" + (laneStart.Length - lane0) + " lanes, +" + (walkStart.Length - walk0) + " sidewalks in " + ((Time.realtimeSinceStartup - tStart) * 1000f).ToString("0") + " ms (" + laneStart.Length + " lanes, " + lanePoints.Length + " points in all)");
	}

	// a road that crosses the edge of the hand-built Gombe: only its pieces outside. The rest lies 3 m under Gombe's own streets,
	// and people and cars went along it there, out of sight (Kinshasa commune, 29 Dec 2026)
	static List<List<Vector2>> OutsideGombe(WorldTile t, List<Vector2> c)
	{
		List<List<Vector2>> parts = new List<List<Vector2>>(); List<Vector2> now = null;
		foreach (Vector2 q in c)
		{
			if (WorldMesher.InHandBuilt(t, q)) { now = null; continue; }
			if (now == null) { now = new List<Vector2>(); parts.Add(now); }
			now.Add(q);
		}
		parts.RemoveAll(x => x.Count < 2);
		return parts;
	}

	static void Side(WorldTile t, Vector3 origin, float yOff, List<Vector2> c, float offset, bool back, List<Vector3> pts, List<int> start, List<int> len, float lift)
	{
		start.Add(pts.Count);
		int n = c.Count;
		for (int j = 0; j < n; j++)
		{
			int i = back ? n - 1 - j : j;
			Vector2 d = (c[Mathf.Min(i + 1, n - 1)] - c[Mathf.Max(i - 1, 0)]).normalized;
			if (back) d = -d;
			Vector2 q = c[i] + new Vector2(d.y, -d.x) * offset;   // to the right of the way it goes (Kinshasa drives on the right)
			q.x = Mathf.Clamp(q.x, 0f, t.size - 0.01f); q.y = Mathf.Clamp(q.y, 0f, t.size - 0.01f);
			pts.Add(origin + new Vector3(q.x, t.Height(q.x, q.y, yOff) + lift, q.y));
		}
		len.Add(n);
	}

	int lanePointsUsed = -1, walkPointsUsed = -1;
	static void Append(ref Vector3[] pts, ref int used, ref int[] start, ref int[] count, List<Vector3> np, List<int> ns, List<int> nc)
	{
		if (used < 0) used = pts != null ? pts.Length : 0;
		int p0 = used, s0 = start != null ? start.Length : 0;
		used = p0 + np.Count; if (pts == null || pts.Length < used) System.Array.Resize(ref pts, used + used / 3 + 1000);
		System.Array.Resize(ref start, s0 + ns.Count); System.Array.Resize(ref count, s0 + nc.Count);
		for (int i = 0; i < np.Count; i++) pts[p0 + i] = np[i];
		for (int i = 0; i < ns.Count; i++) { start[s0 + i] = p0 + ns[i]; count[s0 + i] = nc[i]; }
	}

	static float[][] Grow(float[][] old, Vector3[] pts, int[] start, int[] count, int from)
	{
		float[][] r = new float[start.Length][];
		for (int p = 0; p < from; p++) r[p] = old[p];
		for (int p = from; p < start.Length; p++)
		{
			r[p] = new float[count[p]];
			for (int i = 1; i < count[p]; i++) r[p][i] = r[p][i - 1] + Vector3.Distance(pts[start[p] + i - 1], pts[start[p] + i]);
		}
		return r;
	}

	static void IndexFrom(Vector3[] pts, int[] start, float[][] len, Dictionary<Vector2Int, List<Vector2>> cells, float step, int from)
	{
		for (int p = from; p < start.Length; p++)
		{
			float total = len[p][len[p].Length - 1];
			for (float d = 0; d <= total; d += step)
			{
				Vector3 dir;
				Vector3 at = Sample(pts, start[p], len[p], d, out dir);
				Vector2Int c = new Vector2Int(Mathf.FloorToInt(at.x / Cell), Mathf.FloorToInt(at.z / Cell));
				List<Vector2> list;
				if (!cells.TryGetValue(c, out list)) { list = new List<Vector2>(); cells[c] = list; }
				list.Add(new Vector2(p, d));
			}
		}
	}

	List<int> Connect(int a)
	{
		List<int> next = new List<int>();
		Vector3 end = LanePoint(a, laneLength[a] - 1), endDir = (end - LanePoint(a, laneLength[a] - 2)).normalized;
		foreach (int b in LanesStartingNear(end))
		{
			if (a == b) continue;
			Vector3 s0 = LanePoint(b, 0);
			if ((s0 - end).sqrMagnitude > 14f * 14f) continue;
			if (Vector3.Dot(endDir, (LanePoint(b, 1) - s0).normalized) > -0.4f) next.Add(b);
		}
		return next;
	}

	// V20p: for a driver following a route (the test autopilot): the point of a real lane near a route point, going the
	// route's way. The route is the map's centre line; lanes are where cars really drive (right side, round central islands).
	public bool LaneAim(Vector3 near, Vector3 routeDir, float within, out Vector3 aim)
	{
		aim = near;
		if (laneCells == null || laneStart == null) return false;
		routeDir.y = 0; routeDir.Normalize();
		float best = within * within;
		bool found = false;
		Vector2Int c = new Vector2Int(Mathf.FloorToInt(near.x / Cell), Mathf.FloorToInt(near.z / Cell));
		for (int a = -1; a <= 1; a++)
			for (int b = -1; b <= 1; b++)
			{
				List<Vector2> list;
				if (!laneCells.TryGetValue(new Vector2Int(c.x + a, c.y + b), out list)) continue;
				foreach (Vector2 e in list)
				{
					int lane = (int)e.x;
					Vector3 dir;
					Vector3 p = Sample(lanePoints, laneStart[lane], laneLen[lane], e.y, out dir);
					float dx = p.x - near.x, dz = p.z - near.z, d2 = dx * dx + dz * dz;
					if (d2 >= best || dir.x * routeDir.x + dir.z * routeDir.z < 0.8f) continue;
					best = d2; aim = p; found = true;
				}
			}
		return found;
	}

	// V20p: a driver that follows the lanes like the traffic does (the test autopilot). It keeps its lane (lane, dist) between
	// calls; at a lane's end it takes the next lane that heads most towards goal (the route, further on).
	// Returns false when no lane is near (then the caller steers by the route alone).
	public bool LaneFollow(Vector3 pos, Vector3 fwd, Vector3 goal, float look, ref int lane, ref float dist, out Vector3 aim)
	{
		aim = pos;
		if (laneCells == null || laneStart == null) return false;
		fwd.y = 0; fwd.Normalize();
		Vector3 dir;
		// still on our lane? (within 7 m of where we think we are)
		if (lane >= 0 && lane < laneStart.Length)
		{
			float[] L = laneLen[lane];
			for (int k = 0; k < 40; k++)   // move dist up to the car
			{
				Vector3 a = Sample(lanePoints, laneStart[lane], L, dist, out dir), b = Sample(lanePoints, laneStart[lane], L, dist + 1.5f, out dir);
				if ((b - pos).sqrMagnitude < (a - pos).sqrMagnitude && dist + 1.5f <= L[L.Length - 1]) dist += 1.5f; else break;
			}
			Vector3 here = Sample(lanePoints, laneStart[lane], L, dist, out dir);
			if (dist >= L[L.Length - 1] - 0.5f)
			{
				int nx = BestNext(lane, goal);
				if (nx >= 0) { lane = nx; dist = 0f; here = Sample(lanePoints, laneStart[lane], laneLen[lane], 0f, out dir); }
			}
			if ((here - pos).sqrMagnitude > 7f * 7f) lane = -1;
		}
		if (lane < 0)
		{
			float best = 15f * 15f;
			Vector2Int c = new Vector2Int(Mathf.FloorToInt(pos.x / Cell), Mathf.FloorToInt(pos.z / Cell));
			Vector3 toGoal = goal - pos; toGoal.y = 0; toGoal.Normalize();
			for (int a = -1; a <= 1; a++)
				for (int b = -1; b <= 1; b++)
				{
					List<Vector2> list;
					if (!laneCells.TryGetValue(new Vector2Int(c.x + a, c.y + b), out list)) continue;
					foreach (Vector2 e in list)
					{
						int ln = (int)e.x;
						Vector3 p = Sample(lanePoints, laneStart[ln], laneLen[ln], e.y, out dir);
						float d2 = (p - pos).sqrMagnitude;
						if (d2 >= best || Vector3.Dot(dir, fwd) < 0.5f || Vector3.Dot(dir, toGoal) < 0f) continue;
						best = d2; lane = ln; dist = e.y;
					}
				}
			if (lane < 0) return false;
		}
		// the aim: look metres further along the lane, into the next lane if needed (without committing to it yet)
		int l2 = lane; float d = dist + look;
		for (int hop = 0; hop < 3; hop++)
		{
			float total = laneLen[l2][laneLen[l2].Length - 1];
			if (d <= total) break;
			int nx = BestNext(l2, goal);
			if (nx < 0) { d = total; break; }
			d -= total; l2 = nx;
		}
		aim = Sample(lanePoints, laneStart[l2], laneLen[l2], d, out dir);
		return true;
	}

	int BestNext(int lane, Vector3 goal)
	{
		List<int> next = laneNext[lane];
		if (next == null || next.Count == 0) return -1;
		Vector3 end = LanePoint(lane, laneLength[lane] - 1), toGoal = goal - end; toGoal.y = 0; toGoal.Normalize();
		int best = -1; float bd = -2f;
		foreach (int n in next)
		{
			Vector3 far = Sample(lanePoints, laneStart[n], laneLen[n], Mathf.Min(25f, laneLen[n][laneLen[n].Length - 1]), out Vector3 dd) - end; far.y = 0;
			float s2 = Vector3.Dot(far.normalized, toGoal);
			if (s2 > bd) { bd = s2; best = n; }
		}
		return best;
	}

	List<int> LanesEndingNear(Vector3 p)
	{
		List<int> r = new List<int>();
		Vector2Int c = new Vector2Int(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell));
		for (int a = -1; a <= 1; a++)
			for (int b = -1; b <= 1; b++)
			{
				List<Vector2> list;
				if (!laneCells.TryGetValue(new Vector2Int(c.x + a, c.y + b), out list)) continue;
				foreach (Vector2 e in list) if (!r.Contains((int)e.x)) r.Add((int)e.x);
			}
		return r;
	}

	bool vendorsStarted;
	void UpdateVendors()
	{
		Transform f = Focus();
		if (vendorSpots == null || f == null) return;
		// Version 18: after the first fill, at most 6 new vendors a second (they appear 300 m away), so making many in one
		// frame never causes a stutter
		int made = 0, limit = vendorsStarted ? 6 : int.MaxValue;
		vendorsStarted = true;
		for (int i = 0; i < vendorSpots.Length; i++)
		{
			float d = (vendorSpots[i] - f.position).sqrMagnitude;
			GameObject have;
			bool exists = vendorsNow.TryGetValue(i, out have);
			if (exists && d > 380f * 380f) { Destroy(have); vendorsNow.Remove(i); continue; }
			if (exists || d > 300f * 300f) continue;
			if (made >= limit) continue;
			made++;
			{
				GameObject v = Instantiate(personPrefab, vendorSpots[i], Quaternion.Euler(0, vendorYaw[i], 0), transform);
				vendorsNow[i] = v;
				v.name = "Gombe Vendor";
				Pedestrian old = v.GetComponent<Pedestrian>();
				if (old != null) Destroy(old);
				Dress(v);
				foreach (Renderer r in v.GetComponentsInChildren<Renderer>(true))
					if (r.name == "Basin" || r.name == "Goods") r.gameObject.SetActive(true);
				Body b = v.GetComponent<Body>();
				if (b != null) b.Stand();
				CrowdBaker.BakePerson(v);
			}
		}
		Vendors = vendorsNow.Count;
	}

	static float[][] Lengths(Vector3[] pts, int[] start, int[] count)
	{
		float[][] r = new float[start.Length][];
		for (int p = 0; p < start.Length; p++)
		{
			r[p] = new float[count[p]];
			for (int i = 1; i < count[p]; i++) r[p][i] = r[p][i - 1] + Vector3.Distance(pts[start[p] + i - 1], pts[start[p] + i]);
		}
		return r;
	}

	// Every few meters of every lane / sidewalk, filed by 100 m cell
	static void Index(Vector3[] pts, int[] start, float[][] len, Dictionary<Vector2Int, List<Vector2>> cells, float step)
	{
		for (int p = 0; p < start.Length; p++)
		{
			float total = len[p][len[p].Length - 1];
			for (float d = 0; d <= total; d += step)
			{
				Vector3 dir;
				Vector3 at = Sample(pts, start[p], len[p], d, out dir);
				Vector2Int c = new Vector2Int(Mathf.FloorToInt(at.x / Cell), Mathf.FloorToInt(at.z / Cell));
				List<Vector2> list;
				if (!cells.TryGetValue(c, out list)) { list = new List<Vector2>(); cells[c] = list; }
				list.Add(new Vector2(p, d));
			}
		}
	}

	// A random spot (path, distance) between minD and maxD from you
	bool PickNear(Dictionary<Vector2Int, List<Vector2>> cells, Transform f, float minD, float maxD, out Vector2 pick)
	{
		pick = Vector2.zero;
		Vector3 c = f != null ? f.position : Vector3.zero;
		int reach = Mathf.CeilToInt(maxD / Cell);
		for (int tries = 0; tries < 12; tries++)
		{
			Vector2Int cell = new Vector2Int(Mathf.FloorToInt(c.x / Cell) + Random.Range(-reach, reach + 1), Mathf.FloorToInt(c.z / Cell) + Random.Range(-reach, reach + 1));
			List<Vector2> list;
			if (!cells.TryGetValue(cell, out list) || list.Count == 0) continue;
			Vector3 center = new Vector3((cell.x + 0.5f) * Cell, 0, (cell.y + 0.5f) * Cell);
			float dist = Vector3.Distance(new Vector3(c.x, 0, c.z), center);
			if (dist < minD || dist > maxD) continue;
			pick = list[Random.Range(0, list.Count)];
			return true;
		}
		return false;
	}

	List<int> LanesStartingNear(Vector3 p)
	{
		List<int> r = new List<int>();
		Vector2Int c = new Vector2Int(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell));
		for (int a = -1; a <= 1; a++)
			for (int b = -1; b <= 1; b++)
			{
				List<Vector2> list;
				if (!laneCells.TryGetValue(new Vector2Int(c.x + a, c.y + b), out list)) continue;
				foreach (Vector2 e in list) if (e.y == 0f && !r.Contains((int)e.x)) r.Add((int)e.x);
			}
		return r;
	}

	Vector3 LanePoint(int lane, int i) { return lanePoints[laneStart[lane] + Mathf.Clamp(i, 0, laneLength[lane] - 1)]; }

	static Vector3 Sample(Vector3[] pts, int start, float[] len, float d, out Vector3 dir)
	{
		int n = len.Length;
		d = Mathf.Clamp(d, 0, len[n - 1]);
		int i = 1;
		while (i < n - 1 && len[i] < d) i++;
		Vector3 a = pts[start + i - 1], b = pts[start + i];
		float seg = Mathf.Max(0.001f, len[i] - len[i - 1]);
		dir = (b - a).normalized;
		return Vector3.Lerp(a, b, (d - len[i - 1]) / seg);
	}

	Transform Focus()
	{
		if (play == null) return null;
		return play.InCar ? play.car.transform : play.player.transform;
	}

	// ---------- Cars ----------
	// Out of every 20 vehicles: 6 taxis jaunes, 5 wewas, 3 esprits de mort, 2 midibuses, 1 city bus, 3 private cars.
	// (An estimate from the reference photos, not a traffic count.) -oldTraffic: the plain cars, to compare speed.
	static bool? oldTraffic;
	static bool KinshasaMix(int i, out VehicleFactory.Kind kind)
	{
		kind = VehicleFactory.Kind.TaxiJaune;
		if (oldTraffic == null) oldTraffic = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-oldTraffic") >= 0;
		if (oldTraffic.Value) return false;
		switch (i * 7 % 20)   // (7 and 20 share no factor: every 20 in a row have exactly this mix, well stirred)
		{
			case 0: case 1: case 2: case 3: case 4: case 5: return true;
			case 6: case 7: case 8: case 9: case 10: kind = VehicleFactory.Kind.Wewa; return true;
			case 11: case 12: case 13: kind = VehicleFactory.Kind.EspritDeMort; return true;
			case 14: case 15: kind = VehicleFactory.Kind.MidibusVie; return true;
			case 16: kind = VehicleFactory.Kind.CityBus; return true;
			// the private cars: V20's professional pickup, SUV and box truck when they are in the build, else the plain cars
			case 17: kind = VehicleFactory.Kind.Pickup; return VehicleFactory.HasModel(kind);
			case 18: kind = VehicleFactory.Kind.SUV; return VehicleFactory.HasModel(kind);
			case 19: kind = VehicleFactory.Kind.BoxTruck; return VehicleFactory.HasModel(kind);
			default: return false;
		}
	}

	Mover NewCar(int i)
	{
		VehicleFactory.Kind kind;
		if (KinshasaMix(i, out kind))
		{
			// Version 19c: Kinshasa's own vehicles in the traffic, with their taxi signs, bus panels and delivery boxes (ads)
			CarController cc = VehicleFactory.Build(kind, Vector3.zero, 0f, Random.Range(0, 10000));
			GameObject v = cc.gameObject;
			v.name = "Gombe Car";
			v.transform.SetParent(transform, true);
			cc.enabled = false;   // it follows its lane until you take it
			Rigidbody body = v.GetComponent<Rigidbody>();
			body.isKinematic = true;
			body.interpolation = RigidbodyInterpolation.None;
			Mover k = new Mover { t = v.transform, car = true, half = VehicleFactory.SpecOf(kind).len * 0.5f, moto = v.GetComponent<MotoLean>() };
			k.role = kind == VehicleFactory.Kind.TaxiJaune ? 1 : (kind == VehicleFactory.Kind.EspritDeMort || kind == VehicleFactory.Kind.MidibusVie || kind == VehicleFactory.Kind.CityBus) ? 2 : 0;
			k.nextStop = Time.time + Random.Range(5f, 40f);
			if (k.moto != null) k.moto.npcRider = true;
			PlaceCar(k, true);
			return k;
		}
		GameObject go = Instantiate(carPrefab, transform);
		go.name = "Gombe Car";
		foreach (MonoBehaviour mb in go.GetComponents<MonoBehaviour>()) mb.enabled = false;   // these cars follow their lane, not the old grid
		Rigidbody rb = go.GetComponent<Rigidbody>();
		if (rb != null) rb.isKinematic = true;
		bool taxi = i % 3 == 0;   // Kinshasa's yellow taxis
		Material paint = taxi ? taxiColor : carColors[Random.Range(0, carColors.Length)];
		foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
			if (r.name == "Body" || r.name == "Cabin" || r.name == "Pillar") r.sharedMaterial = paint;
		CrowdBaker.BakeCar(go);
		Mover m = new Mover { t = go.transform, car = true, role = taxi ? 1 : 0, nextStop = Time.time + Random.Range(5f, 40f) };
		PlaceCar(m, true);
		return m;
	}

	void PlaceCar(Mover m, bool anywhere)
	{
		Transform f = Focus();
		for (int tries = 0; tries < 40; tries++)
		{
			Vector2 pick, pick0 = Vector2.zero;
			bool spot = !StreetDensity.Off && PickSpot(false, anywhere, out pick0); pick = pick0;
			if (!spot && (tries < 30 && laneSpots.sum.Count > 0 || !PickNear(laneCells, f, anywhere ? 0f : 90f, radius * 0.9f, out pick))) continue;
			int lane = (int)pick.x;
			float d = pick.y;
			// V20: most traffic on the boulevards and avenues, less in the small streets (the picks were even, so the main roads looked empty)
			float ls = laneSpeed != null && lane < laneSpeed.Length ? laneSpeed[lane] : 15f;
			if (!spot && tries < 30 && Random.value > (ls >= 13f ? 1f : ls >= 11f ? 0.55f : 0.2f)) continue;
			Vector3 dir;
			Vector3 p = Sample(lanePoints, laneStart[lane], laneLen[lane], d, out dir);
			if (!spot && !GoodRoad(p, anywhere, tries)) continue;
			float fromYou = f != null ? Vector3.Distance(p, f.position) : 0f;
			if (!spot && f != null && (fromYou > radius * 0.9f || (!anywhere && fromYou < 90f))) continue;
			bool crowded = false;
			foreach (Mover o in cars) if (o != m && o.t != null && (o.t.position - p).sqrMagnitude < (11f + m.half + o.half) * (11f + m.half + o.half)) { crowded = true; break; }
			if (crowded) continue;
			m.path = lane;
			m.dist = d;
			m.lat = m.latWant = m.latHold = 0f; m.stuck = m.backing = 0f; m.giving = false; CancelStop(m);   // (a fresh start in the new place)
			m.wanted = laneSpeed[lane] * Random.Range(0.85f, 1.1f);
			m.speed = m.wanted * 0.5f;
			m.t.SetPositionAndRotation(p, Quaternion.LookRotation(dir));
			return;
		}
	}

	// Version 19c: metres (center to center) to the nearest traffic car in this lane ahead; 999 = free road
	public float GapAhead(Vector3 pos, Vector3 fwd)
	{
		float best = 999f;
		Vector3 right = Vector3.Cross(Vector3.up, fwd);
		foreach (Mover o in cars)
		{
			if (o.t == null) continue;
			Vector3 d = o.t.position - pos;
			float along = Vector3.Dot(d, fwd), ahead = along - (o.half - 2f);   // (a bus counts from its back bumper)
			if (along > 0f && ahead < best && Mathf.Abs(Vector3.Dot(d, right)) < 2.2f) best = ahead;
		}
		foreach (Mover o in people)   // a person on the road counts too
		{
			if (o.t == null || o.down) continue;
			Vector3 d = o.t.position - pos;
			float ahead = Vector3.Dot(d, fwd);
			if (ahead > 0f && ahead < best && Mathf.Abs(Vector3.Dot(d, right)) < 1.4f) best = ahead;
		}
		return best;
	}

	// ---------- V20: taxis and minibuses stop for people ----------
	// In Kinshasa you stand at the roadside and hold your arm out; a taxi or a "esprit de mort" pulls over to the right,
	// you get in, and it goes. Minibuses and buses also let people off. Only near you (where you can see it), never
	// in a crossroads, and the stopped vehicle counts as a normal obstacle: the cars behind wait, honk or go round it.
	void CancelStop(Mover m)
	{
		if (m.stopFor != null && m.stopFor.mood == 3) m.stopFor.mood = 0;
		m.stopFor = null; m.dwell = 0f; m.stopTimer = 0f;
	}

	Vector3 DoorOf(Mover m) { return m.t.position + m.t.right * (HalfWidth(m) + 0.5f); }

	void ServeStop(Mover m, float dt, Transform f, ref float target, ref bool blocked)
	{
		if (m.dwell > 0f)   // stopped at the roadside
		{
			m.dwell -= dt; target = 0f; m.latHold = 0.5f;
			if (m.stopFor != null && (m.stopFor.mood != 3 || m.stopFor.ride != m)) m.stopFor = null;   // (they got in, or left)
			if (m.dwell <= 0f)
			{
				if (m.stopFor != null) { StopsMissed++; m.stopFor.mood = 0; m.stopFor = null; }
				m.nextStop = Time.time + (m.role == 1 ? Random.Range(40f, 110f) : Random.Range(25f, 70f));
				m.latHold = 0f;   // (back into the lane)
			}
			return;
		}
		if (m.stopFor != null)   // pulling over for someone who waved
		{
			Mover p = m.stopFor;
			m.stopTimer += dt;
			Vector3 d = p.t.position - m.t.position;
			float ahead = Vector3.Dot(d, m.t.forward);
			if (p.mood != 3 || p.ride != m || p.down || m.stopTimer > 14f || ahead < -m.half - 3f)
			{ StopsMissed++; CancelStop(m); m.nextStop = Time.time + 20f; return; }
			float pull = m.half < 1.3f ? 0.8f : 1.0f;
			if (m.latWant < pull && Clear(m, m.t.position + m.t.right * (pull - m.lat), m.t.forward)) m.latWant = pull;
			m.latHold = 0.5f;
			float room = ahead - 0.5f;   // (the door next to them)
			target = Mathf.Min(target, Mathf.Max(0f, room) * 0.9f);
			if (m.speed < 0.3f && room < 2.5f)
			{
				m.dwell = m.role == 1 ? Random.Range(5f, 7f) : Random.Range(7f, 11f);
				if (m.role == 2 && Random.value < 0.6f) DropOff(m);
				GameSound gs = GameSoundCached();
				if (gs != null && f != null && (m.t.position - f.position).sqrMagnitude < 60f * 60f && Random.value < 0.5f) gs.HornAt(m.t.position);   // (a short tap: "I'm here")
			}
			return;
		}
		// looking for someone at the roadside (only near you, moving, not at a crossroads)
		if (Time.time < m.nextStop || f == null || m.speed < 2f || m.backing > 0f || blocked) return;
		if ((m.t.position - f.position).sqrMagnitude > 110f * 110f) { m.nextStop = Time.time + 3f; return; }
		float[] len = laneLen[m.path];
		float left = len[len.Length - 1] - m.dist;
		if (left < 25f || m.dist < 10f) { m.nextStop = Time.time + 1f; return; }   // (not just before or after a crossroads)
		Mover best = null; float bestAhead = 99f;
		foreach (Mover p in people)
		{
			if (p.mood != 0 || p.down || p.dodge > 0f || p.gawk > 0f || p.t == null) continue;
			Vector3 d = p.t.position - m.t.position;
			if (Mathf.Abs(d.y) > 2f) continue;
			float ahead = Vector3.Dot(d, m.t.forward), side = Vector3.Dot(d, m.t.right);
			if (ahead < 10f + m.speed || ahead > 28f || side < HalfWidth(m) + 0.8f || side > HalfWidth(m) + 6f) continue;
			if (ahead < bestAhead) { bestAhead = ahead; best = p; }
		}
		if (best == null || Random.value > 0.5f) { m.nextStop = Time.time + Random.Range(2f, 6f); return; }
		best.mood = 3; best.ride = m; best.moodTimer = 0f;
		m.stopFor = best; m.stopTimer = 0f;
	}

	// someone waved: arm out until the vehicle is close and slow, then walk to its door and get in
	void Board(Mover m, float dt)
	{
		Mover v = m.ride;
		if (v == null || v.t == null || v.stopFor != m) { m.mood = 0; return; }
		m.moodTimer += dt;
		Vector3 door = DoorOf(v);
		Vector3 to = door - m.t.position; to.y = 0f;
		if (v.speed > 1.2f || to.magnitude > 9f)
		{
			// waiting: face the street, arm out
			Vector3 look = v.t.position - m.t.position; look.y = 0f;
			if (look.sqrMagnitude > 0.01f) m.t.rotation = Quaternion.Slerp(m.t.rotation, Quaternion.LookRotation(look), Mathf.Clamp01(dt * 6f));
			if (m.body != null) m.body.Hail(m.moodTimer * 6f);
			return;
		}
		if (to.magnitude < 0.6f && v.dwell > 0f)
		{
			// in: this person is now a passenger (they come back later as someone else on a sidewalk)
			Pickups++;
			v.stopFor = null;
			if (v.dwell > 2.5f) v.dwell = Random.Range(1.2f, 2.2f);
			m.ride = null;
			PlacePerson(m, false);
			return;
		}
		float step = Mathf.Min(to.magnitude, 1.6f * dt);
		Vector3 mv = to.normalized * step;
		m.off += mv; m.t.position += mv;   // (off: they walk back onto the sidewalk smoothly if they leave)
		m.t.rotation = Quaternion.Slerp(m.t.rotation, Quaternion.LookRotation(to), Mathf.Clamp01(dt * 8f));
		m.cycle += dt * 1.6f * 3.2f;
		if (m.body != null) m.body.Walk(m.cycle, 1f);
	}

	// a minibus or a bus at a stop: one passenger gets off on the sidewalk side and walks away
	void DropOff(Mover v)
	{
		Transform f = Focus();
		Mover far = null; float farD = 0f;
		foreach (Mover p in people)
		{
			if (p.mood != 0 || p.down || p.t == null) continue;
			float d = f != null ? (p.t.position - f.position).sqrMagnitude : 0f;
			if (d > farD) { farD = d; far = p; }
		}
		if (far == null || farD < 60f * 60f) return;   // (only someone far from you, so nobody vanishes in front of you)
		Vector3 door = DoorOf(v);
		Vector2 pick;
		if (!PickNearWalk(door, 12f, out pick)) return;
		far.path = (int)pick.x; far.dist = pick.y; far.dir = Random.value < 0.5f ? 1 : -1;
		Vector3 dir;
		Vector3 side = Sample(walkPoints, walkStart[far.path], walkLen[far.path], far.dist, out dir);
		far.off = door - side; far.off.y = 0f;
		far.t.position = side + far.off;
		far.dodge = 0f; far.gawk = 0f;
		DropOffs++;
	}

	void DriveCar(Mover m, float dt, Transform f)
	{
		// Slow down for a car, a person or you in front
		Vector3 fwd = m.t.forward, pos = m.t.position;
		float target = m.wanted;
		// V20p: no gridlock, and no car ever drives into another. Before, a car stopped for anything in front of it, crossing
		// cars included: at a crossroads with no lights two crossing cars each saw the other ahead and both waited for ever
		// (moving cars fell from 80 to 21). Now:
		//  - a car whose body is right in front (closer than both half lengths + 1 m) always stops: nobody drives through anybody;
		//  - giving way before that: same way = keep your distance; crossing = only the one with the lower number gives way
		//    (so two, three or four cars at a crossroads never all wait for each other); oncoming = only nearly head-on;
		//  - still stuck after 8 s (no red light): out of your sight the car leaves (it is placed elsewhere near you, like
		//    any car that drives away); in your sight the driver backs up 2 s along the lane if the road behind is free.
		bool blocked = false, givingNow = false, forYou = false;
		foreach (Mover o in cars)
		{
			if (o == m) continue;
			Vector3 d = o.t.position - pos;
			float ahead = Vector3.Dot(d, fwd);
			if (ahead <= 0f || ahead > m.half + o.half + 9f) continue;
			float side = Mathf.Abs(Vector3.Dot(d, m.t.right));
			float wide = HalfWidth(m) + HalfWidth(o);   // V20: real widths (a wewa beside a car fits where a car does not)
			if (ahead < m.half + o.half + 1f && side < wide + 0.2f) { blocked = true; target = 0f; continue; }
			float same = Vector3.Dot(o.t.forward, fwd);
			if (same > 0.5f) { if (side > wide + 0.3f) continue; }
			else if (same < -0.5f) { if (side > 1.2f) continue; }
			else
			{
				// V20: a crossroads without lights: give way to the car coming from your right (priorité à droite, as in
				// Kinshasa); after 4 s of waiting a driver loses patience and goes if the other one is not moving (the lower
				// number first when both are impatient). The body check above still stops anyone from driving into anyone.
				if (side > 2.2f) continue;
				bool fromRight = Vector3.Dot(d, m.t.right) > 0f;
				bool give = fromRight;
				if (m.stuck > 4f && o.speed < 0.3f) give = o.stuck > 4f && o.t.GetInstanceID() < m.t.GetInstanceID();
				if (!give) continue;
				givingNow = true;
			}
			float room = ahead - m.half - o.half - 2f;   // free road minus 2 m
			if (room < 7f) target = Mathf.Min(target, room * 1.2f);
		}
		if (givingNow && !m.giving) GaveWay++;   // (counted once each time a driver starts to give way, not every frame)
		m.giving = givingNow;
		if (f != null)   // (you: always respected, even when squeezing through)
		{
			Vector3 d = f.position - pos;
			float ahead = Vector3.Dot(d, fwd);
			float room = ahead - m.half - 4f;
			if (ahead > 0f && room < 8f && Mathf.Abs(Vector3.Dot(d, m.t.right)) < 2.5f) { target = Mathf.Min(target, room * 1.2f); forYou = room < 2f; }
		}
		// Red light ahead: stop at the line
		if (TrafficSignals.Instance != null)
		{
			float toLine = TrafficSignals.Instance.StopDistance(pos, fwd);
			if (toLine >= 0f) target = Mathf.Min(target, (toLine - 2f) * 1.1f);
		}
		if (m.role != 0) ServeStop(m, dt, f, ref target, ref blocked);
		target = Mathf.Max(0f, target);
		bool redLight = TrafficSignals.Instance != null && TrafficSignals.Instance.StopDistance(pos, fwd) >= 0f;
		if (m.speed < 0.3f && !redLight && m.dwell <= 0f && m.stopFor == null) m.stuck += dt; else m.stuck = 0f;
		// impatient drivers: a horn (and now and then a shout) after a few seconds in a jam
		if (m.stuck > 3f && Time.time > hornNext && f != null && (pos - f.position).sqrMagnitude < 60f * 60f && Random.value < dt * 0.25f)
		{
			hornNext = Time.time + Random.Range(1.5f, 4f); Horns++;
			GameSound gs = GameSoundCached();
			if (gs != null) gs.HornAt(pos);
			if (Random.value < 0.3f) Voice.Say(m.t.gameObject, Lingala.Pick(Lingala.Honk), false);
		}
		// V20: getting out of a jam the way drivers do. Wewas slip through a gap at once; a car that waits pulls to the
		// side to let the other one pass (narrow streets, head-on) or edges round what blocks it, then backs up; it is
		// only taken away as a last resort, after 15 s, and never where you can see it.
		bool wewa = m.half < 1.3f;
		if ((blocked || (forYou && m.stuck > 2f)) && m.latHold <= 0f && (wewa || m.stuck > 3f || forYou))   // (V20: for your car too, in a narrow street)
		{
			float reach = wewa ? 1.7f : 0.9f;
			float[] tries = { reach, -reach, reach * 0.5f, -reach * 0.5f };   // (the right side first: you pull over to the right)
			foreach (float t in tries)
			{
				if (Mathf.Abs(t - m.lat) < 0.2f) continue;
				Vector3 at = pos + m.t.right * (t - m.lat) + fwd * (blocked ? m.half + 0.8f : 0f);   // (for your car: just to the side, where it stands)
				if (Clear(m, at, fwd)) { m.latWant = t; m.latHold = 3f; PulledAside++; break; }
			}
		}
		if (m.stuck > 8f)
		{
			if (!blocked || BehindFree(m)) { if (m.backing <= 0f) { m.backing = 2f; m.stuck = 4f; BackedUp++; } }
			if (m.stuck > 15f && !InYourSight(pos)) { m.stuck = 0f; m.lat = m.latWant = 0f; PlaceCar(m, false); Recycled++; Unjammed++; return; }
		}
		// back to the middle of the lane once the way is clear
		if (m.latHold > 0f) m.latHold -= dt;
		else if (m.latWant != 0f && !blocked && m.speed > 1f) m.latWant = 0f;
		if (m.backing > 0f)
		{
			m.backing -= dt;
			m.speed = 0f;
			if (!BehindFree(m)) return;
			float back = Mathf.Max(0f, m.dist - 1.3f * dt);
			Vector3 bd;
			Vector3 bp = Sample(lanePoints, laneStart[m.path], laneLen[m.path], back, out bd) + Side(bd, m.lat);
			if (WouldTouch(m, bp, m.t.forward)) { m.backing = 0f; Refused++; return; }   // (backing never goes into anyone either)
			m.dist = back; m.t.position = bp;
			return;
		}
		m.speed = Mathf.MoveTowards(m.speed, target, (target < m.speed ? 9f : 3f) * dt);
		int pathBefore = m.path; float distBefore = m.dist;
		m.dist += m.speed * dt;
		float[] len = laneLen[m.path];
		if (m.dist >= len[len.Length - 1])
		{
			List<int> next = laneNext[m.path];
			if (next.Count == 0) { PlaceCar(m, false); Recycled++; return; }
			m.dist -= len[len.Length - 1];
			m.path = Choose(next);
			len = laneLen[m.path];
		}
		Vector3 dir;
		Vector3 p = Sample(lanePoints, laneStart[m.path], len, m.dist, out dir);
		bool longOne = m.half >= 3f;
		if (longOne && !OneAxle)
		{
			// axles at 60% of the half length from the middle; each one on the lane (clamped at the lane's ends)
			float ax = m.half * 0.6f; Vector3 fd, bd2;
			Vector3 fa = Sample(lanePoints, laneStart[m.path], len, m.dist + ax, out fd), ba = Sample(lanePoints, laneStart[m.path], len, m.dist - ax, out bd2);
			Vector3 along = fa - ba;
			if (along.sqrMagnitude > 1f) { p = (fa + ba) * 0.5f; dir = along.normalized; }
		}
		float latBefore = m.lat;
		m.lat = Mathf.MoveTowards(m.lat, m.latWant, (wewa ? 1.6f : 0.8f) * dt);
		p += Side(dir, m.lat);
		// V20: the turn the body makes this frame, checked together with the move (a bus swinging round a corner
		// could put its back end into the car beside it)
		Quaternion rot = dir.sqrMagnitude > 0.01f ? (longOne && !OneAxle ? Quaternion.LookRotation(dir) : Quaternion.Slerp(m.t.rotation, Quaternion.LookRotation(dir), Mathf.Clamp01(dt * 6f))) : m.t.rotation;   // (two axles: the body points from the back axle to the front one)
		// V20p: the last guard, whatever the rules above decided: never move into another vehicle's body
		if ((m.speed > 0f || m.lat != latBefore) && WouldTouch(m, p, rot * Vector3.forward))   // (V20: sliding sideways too; a stopped car may still finish its turn, or corners would jam)
		{
			m.path = pathBefore; m.dist = distBefore; m.lat = latBefore; m.speed = 0f; Refused++;
			return;
		}
		m.t.position = p;
		if (longOne && m.speed > 0.5f && m.dist > m.half && m.dist + m.half < len[len.Length - 1])   // (only where the whole body is on one lane: at a lane's ends the samples are clamped)
		{
			// how well the body sits on the lane: its two ends against the lane points under them, and the back axle's side offset
			Vector3 fw = m.t.forward, d0; float ax = m.half * 0.6f;
			Vector3 lf = Sample(lanePoints, laneStart[m.path], len, m.dist + m.half, out d0), lb = Sample(lanePoints, laneStart[m.path], len, m.dist - m.half, out d0);
			Vector3 ef = p + fw * m.half, eb = p - fw * m.half;
			float lift = Mathf.Max(Mathf.Abs(ef.y - lf.y), Mathf.Abs(eb.y - lb.y));
			Vector3 lba = Sample(lanePoints, laneStart[m.path], len, m.dist - ax, out d0) + Side(d0, m.lat), rear = p - fw * ax;
			float swing = new Vector2(rear.x - lba.x, rear.z - lba.z).magnitude;
			LongSamples++; if (lift > 0.3f) LongLifted++;
			if (lift > LongLiftMax) LongLiftMax = lift; if (swing > LongSwingMax) LongSwingMax = swing;
		}
		if (dir.sqrMagnitude > 0.01f)
		{
			float yaw = m.t.eulerAngles.y;
			m.t.rotation = rot;
			if (m.moto != null) m.moto.Npc(m.speed, dt > 0f ? Mathf.DeltaAngle(yaw, m.t.eulerAngles.y) / dt : 0f);   // wewas lean into bends
		}
	}

	// ---------- People ----------
	Mover NewPerson(bool anywhere = true)
	{
		GameObject go = Instantiate(personPrefab, transform);
		go.name = "Gombe Person";
		Pedestrian old = go.GetComponent<Pedestrian>();
		if (old != null) Destroy(old);   // they walk the real sidewalks, not the old grid
		Dress(go);
		CrowdBaker.BakePerson(go);   // Version 18: one draw instead of ~34 (same look, same movement)
		Mover m = new Mover { t = go.transform, car = false, body = go.GetComponent<Body>() };
		PlacePerson(m, anywhere);
		return m;
	}

	void Dress(GameObject go)
	{
		Color shirt = Clothes[Random.Range(0, Clothes.Length)], legs = Legs[Random.Range(0, Legs.Length)], skin = Skins[Random.Range(0, Skins.Length)];
		bool woman = Random.value < 0.5f, pagne = woman && Random.value < 0.6f;
		MaterialPropertyBlock mpb = new MaterialPropertyBlock();
		foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
		{
			Color? c = null;
			switch (r.name)
			{
				case "Shirt": c = shirt; break;
				case "Skin": c = skin; break;
				case "Lips": c = new Color(skin.r * 0.62f, skin.g * 0.5f, skin.b * 0.5f); break;
				case "Pants": c = pagne ? skin : legs; break;
				case "Wrap": r.gameObject.SetActive(pagne); c = Clothes[Random.Range(0, Clothes.Length)]; break;
				case "Scarf": r.gameObject.SetActive(woman && Random.value < 0.4f); c = Clothes[Random.Range(0, Clothes.Length)]; break;
				case "Beard": r.gameObject.SetActive(!woman && Random.value < 0.3f); break;
				case "Bandana": case "Basin": case "Goods": r.gameObject.SetActive(false); break;
			}
			if (c.HasValue) { r.GetPropertyBlock(mpb); mpb.SetColor("_BaseColor", c.Value); r.SetPropertyBlock(mpb); }
		}
	}

	void PlacePerson(Mover m, bool anywhere)
	{
		m.health = 100;
		m.mood = 0;
		m.windup = 0f;
		Transform f = Focus();
		for (int tries = 0; tries < 40; tries++)
		{
			Vector2 pick, pick0 = Vector2.zero;
			bool spot = !StreetDensity.Off && PickSpot(true, anywhere, out pick0); pick = pick0;
			if (!spot && (tries < 30 && walkSpots.sum.Count > 0 || !PickNear(walkCells, f, anywhere ? 0f : 50f, radius * 0.6f, out pick))) continue;
			int path = (int)pick.x;
			float d = pick.y;
			Vector3 dir;
			Vector3 p = Sample(walkPoints, walkStart[path], walkLen[path], d, out dir);
			if (!spot && !GoodWalk(path, p, anywhere, tries)) continue;
			float fromYou = f != null ? Vector3.Distance(p, f.position) : 0f;
			if (!spot && f != null && (fromYou > radius * 0.6f || (!anywhere && fromYou < 50f))) continue;
			m.path = path;
			m.dist = d;
			m.dir = Random.value < 0.5f ? 1 : -1;
			if (spot && f != null && fromYou > 90f && Random.value < 0.6f) m.dir = Vector3.Dot(dir, f.position - p) >= 0f ? 1 : -1;   // (from far away, most come your way)
			m.speed = Random.Range(1.1f, 1.6f);
			m.side = m.sideWant = 0.3f; m.room = 1f; m.off = Vector3.zero;
			m.t.SetPositionAndRotation(p, Quaternion.LookRotation(dir * m.dir));
			return;
		}
	}

	// the street or sidewalk under a point (cars and people don't count); the fallback when nothing is found
	static readonly RaycastHit[] groundHits = new RaycastHit[8];
	static float GroundY(Vector3 p, float fallback)
	{
		int n = Physics.RaycastNonAlloc(p + Vector3.up * 1.2f, Vector3.down, groundHits, 3.5f, ~0, QueryTriggerInteraction.Ignore);
		float best = float.NegativeInfinity;
		for (int i = 0; i < n; i++)
			if (groundHits[i].collider.attachedRigidbody == null && groundHits[i].point.y < p.y + 0.6f && groundHits[i].point.y > best) best = groundHits[i].point.y;
		return float.IsNegativeInfinity(best) ? fallback : best;
	}

	Vector3[] walkerAt = new Vector3[0];   // where everyone stood at the start of this frame (for making room)
	public static bool NoRoom = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-noMakeRoom") >= 0;   // (the old way, people walk through each other)
	public int SideSteps { get; private set; }
	// for the checks: walkers (and you) closer than 0.45 m to each other right now, i.e. bodies inside each other
	public int WalkersInside()
	{
		int n = 0;
		System.Collections.Generic.List<Vector3> at = new System.Collections.Generic.List<Vector3>();
		foreach (Mover m in people) if (!m.down && m.mood == 0 && m.gawk <= 0f && m.dodge <= 0f && m.speed > 0.2f && m.t != null) at.Add(m.t.position);
		if (play != null && !play.InCar && play.player != null) at.Add(play.player.transform.position);
		for (int i = 0; i < at.Count; i++)
			for (int j = i + 1; j < at.Count; j++)
			{ Vector3 d = at[i] - at[j]; d.y = 0f; if (d.sqrMagnitude < 0.45f * 0.45f && Mathf.Abs(at[i].y - at[j].y) < 1.5f) n++; }
		return n;
	}   // for the checks: how often someone stepped aside for another walker or for you

	// V20p: people on foot make room, like on a real sidewalk: they keep a little to the right, step aside for someone coming
	// the other way (or for you), and slow down behind someone they can't pass. Before, they walked through each other.
	void MakeRoom(Mover m, Vector3 centre, Vector3 fwd, float dt)
	{
		Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
		Vector3 me = centre + right * m.side;
		float want = 0.3f, room = 1f;
		bool stepped = false;
		for (int i = 0; i < people.Count; i++)
		{
			Mover o = people[i];
			if (o == m || o.down || o.car) continue;
			Vector3 d = walkerAt[i] - me; d.y = 0f;
			if (d.sqrMagnitude > 9f) continue;
			float ahead = Vector3.Dot(d, fwd), side = Vector3.Dot(d, right);
			if (ahead < 0.05f || ahead > 2.6f || Mathf.Abs(side) > 0.85f) continue;
			if (Vector3.Dot(o.t.forward, fwd) < 0.3f) { want = side > 0.05f ? -0.7f : 0.7f; stepped = true; }   // coming the other way (or standing across): pass on the free side
			else if (ahead < 1.4f) { room = Mathf.Min(room, Mathf.Clamp01((ahead - 0.55f) / 0.85f)); if (m.speed > o.speed + 0.1f) { want = side > 0.05f ? -0.7f : 0.7f; stepped = true; } }   // same way, slower: overtake, or keep the pace
		}
		if (play != null && !play.InCar && play.player != null)
		{
			Vector3 d = play.player.transform.position - me; d.y = 0f;
			float ahead = Vector3.Dot(d, fwd), side = Vector3.Dot(d, right);
			if (ahead > 0.05f && ahead < 3f && Mathf.Abs(side) < 0.95f)
			{
				want = side > 0.05f ? -0.8f : 0.8f; stepped = true;
				if (ahead < 0.9f && Mathf.Abs(side - m.side) < 0.6f) room = 0f;   // right in front: wait for the step aside
			}
		}
		if (stepped && Mathf.Abs(m.sideWant - 0.3f) < 0.01f) SideSteps++;   // (counted once, when the step aside starts)
		m.sideWant = want;
		m.side = Mathf.MoveTowards(m.side, want, dt * 1.1f);
		m.room = Mathf.MoveTowards(m.room, room, dt * 3f);
	}

	void WalkPerson(Mover m, float dt)
	{
		if (m.down)
		{
			m.downTimer -= dt;
			if (m.downTimer <= 0f) { m.down = false; m.health = 100; if (m.body != null) m.body.Stand(); PlacePerson(m, false); }
			return;
		}
		if (m.mood == 1) { Fight(m, dt); return; }
		if (m.mood == 2) { Flee(m, dt); return; }
		// Hit by your car
		if (play != null && play.InCar && Mathf.Abs(play.car.Speed) > 5f)
		{
			Transform ct = play.car.transform;
			Vector3 d = m.t.position - ct.position;
			d.y = 0;
			if (d.magnitude < 2.4f) { KnockDown(m); return; }
			// V20: a car coming fast at you: most people jump out of the way (the last metres, like in the real street)
			float ahead = Vector3.Dot(d, ct.forward * Mathf.Sign(play.car.Speed)), side = Vector3.Dot(d, ct.right);
			if (m.dodge <= 0f && ahead > 2f && ahead < 4f + Mathf.Abs(play.car.Speed) * 0.45f && Mathf.Abs(side) < 2.3f)
			{
				uint h = (uint)m.t.GetInstanceID() * 2654435761u;
				if ((h >> 7) % 10 < 8)   // (8 in 10 see it coming)
				{
					m.dodge = 0.55f; Dodged++;
					if (Random.value < 0.6f) Voice.Say(m.t.gameObject, Lingala.Pick(Lingala.WatchOut), false);   // V20p: "Keba!" as they jump
					m.dodgeDir = ct.right * (side >= 0f ? 1f : -1f); m.dodgeDir.y = 0;
				}
				else m.dodge = -1f;   // (did not see it: no second chance for this car pass)
			}
		}
		if (m.dodge < 0f && (play == null || !play.InCar || (m.t.position - play.car.transform.position).sqrMagnitude > 400f)) m.dodge = 0f;
		if (m.dodge > 0f)
		{
			m.dodge = Mathf.Max(0f, m.dodge - dt);
			m.off += m.dodgeDir * 5.5f * dt;
			m.t.position += m.dodgeDir * 5.5f * dt;
			{ Vector3 at = m.t.position; float cy = at.y - m.off.y, g = GroundY(at, at.y); m.off.y = g - cy; at.y = g; m.t.position = at; }   // (feet on the street when the jump goes off the curb)
			m.t.rotation = Quaternion.Slerp(m.t.rotation, Quaternion.LookRotation(m.dodgeDir), Mathf.Clamp01(dt * 12f));
			m.cycle += dt * 5.5f * 3.2f;
			if (m.body != null) m.body.Walk(m.cycle, 1.3f);
			return;
		}
		if (m.mood == 3) { Board(m, dt); return; }   // V20: waving down a taxi, then getting in
		// V20: someone was knocked down nearby: stop and stare for a few seconds
		if (m.gawk > 0f)
		{
			m.gawk -= dt;
			Vector3 look = m.gawkAt - m.t.position; look.y = 0;
			if (look.sqrMagnitude > 0.01f) m.t.rotation = Quaternion.Slerp(m.t.rotation, Quaternion.LookRotation(look), Mathf.Clamp01(dt * 4f));
			if (m.body != null) m.body.Walk(m.cycle, 0f);
			return;
		}
		float[] len = walkLen[m.path];
		// V20: rain makes people hurry
		float hurry = Weather.Instance != null && Weather.Instance.raining ? 1.4f : 1f;
		// V20p: someone who turns round first turns on the spot, then walks off (before, they slid backwards while turning)
		Vector3 dir;
		Sample(walkPoints, walkStart[m.path], len, m.dist, out dir);
		float facing = dir.sqrMagnitude > 0.01f ? Mathf.Clamp01(Vector3.Dot(m.t.forward, dir * m.dir) * 1.25f) : 1f;
		hurry *= facing;
		float pace = NoRoom ? 1f : m.room;
		m.dist += m.speed * hurry * pace * m.dir * dt;
		if (m.dist <= 0f) m.dir = 1; else if (m.dist >= len[len.Length - 1]) m.dir = -1;   // the end of the sidewalk: turn around
		if (!StreetDensity.Off && (m.look -= dt) <= 0f)   // V20: a house stands on the sidewalk a little further on: turn around (they walked through its corner)
		{
			m.look = Random.Range(0.6f, 0.9f); Vector3 on2; Vector3 here = Sample(walkPoints, walkStart[m.path], len, m.dist, out on2), next = Sample(walkPoints, walkStart[m.path], len, Mathf.Clamp(m.dist + m.dir * 2.2f, 0f, len[len.Length - 1]), out on2);
			if (HouseOn(next) && !HouseOn(here)) m.dir = -m.dir;
		}
		Vector3 p = Sample(walkPoints, walkStart[m.path], len, m.dist, out dir);
		// V20p: on foot, the people you pass sometimes greet you ("Mbote!", "Sango nini, ndeko?"), never more than one every 6 s
		if (play != null && !play.InCar && Time.time > greetNext && play.player != null && (play.player.transform.position - m.t.position).sqrMagnitude < 9f)
		{
			greetNext = Time.time + Random.Range(6f, 14f);
			if (Random.value < 0.5f) Voice.Say(m.t.gameObject, Lingala.Pick(Lingala.Greetings), false);
		}
		m.off = Vector3.MoveTowards(m.off, Vector3.zero, dt * 0.8f);   // (back to the sidewalk slowly after a jump aside)
		if (!NoRoom && dir.sqrMagnitude > 0.01f) { Vector3 fw = dir * m.dir; fw.y = 0f; fw.Normalize(); MakeRoom(m, p, fw, dt); p += new Vector3(fw.z, 0f, -fw.x) * m.side; }
		m.t.position = p + m.off;
		m.t.rotation = Quaternion.Slerp(m.t.rotation, Quaternion.LookRotation(dir * m.dir), Mathf.Clamp01(dt * 5f));
		m.cycle += dt * m.speed * hurry * pace * 3.2f;
		if (m.body != null) m.body.Walk(m.cycle, hurry * pace);
	}

	void KnockDown(Mover m, bool byCar = true)
	{
		m.down = true;
		m.downTimer = 7f;
		m.mood = 0;
		if (m.body != null) m.body.Lie();
		// V20: the people nearby stop and look (V20p: and the one hit cries out, then a witness shouts)
		Voice.Say(m.t.gameObject, Lingala.Pick(Lingala.Hit));
		Mover witness = null;
		foreach (Mover o in people)
			if (o != m && !o.down && o.mood == 0 && (o.t.position - m.t.position).sqrMagnitude < 18f * 18f)
			{ o.gawk = Random.Range(3f, 7f); o.gawkAt = m.t.position; if (witness == null) witness = o; }
		if (witness != null) Voice.Say(witness.t.gameObject, Lingala.Pick(Lingala.Help), false);
		// lying on the back in the street
		m.t.rotation = Quaternion.LookRotation(Vector3.up, -m.t.forward);
		// (on the ground under them: someone who had jumped off the curb into the street used to lie at sidewalk height, floating)
		Vector3 at = m.t.position; at.y = GroundY(at, at.y) + 0.25f; m.t.position = at;
		KnockedDown++;
		GameSound gs = FindObjectOfType<GameSound>();
		if (gs != null) gs.PunchAt(m.t.position);
		if (byCar && GombePolice.Instance != null) GombePolice.Instance.ReportCrime(1, "You hit someone with your car!");
	}

	// ---------- Fights ----------
	public int Fighting { get { int n = 0; foreach (Mover m in people) if (m.mood == 1) n++; return n; } }
	public int Fleeing { get { int n = 0; foreach (Mover m in people) if (m.mood == 2) n++; return n; } }

	// Your punch or kick: the person in front of you (within 2 m) is hit
	public bool HitPerson(Vector3 from, Vector3 fwd, int damage, bool heavy)
	{
		Mover best = null;
		float bestD = 2.1f;
		foreach (Mover m in people)
		{
			if (m.down) continue;
			Vector3 d = m.t.position - from;
			d.y = 0;
			if (d.magnitude < bestD && Vector3.Dot(d.normalized, fwd) > 0.3f) { bestD = d.magnitude; best = m; }
		}
		if (best == null) return false;
		best.health -= damage;
		GameSound gs = FindObjectOfType<GameSound>();
		if (gs != null) gs.PunchAt(best.t.position);
		if (best.body != null) best.body.Do(Body.Move.Hit, 0.5f);
		best.t.position += fwd * (heavy ? 0.6f : 0.25f);
		if (best.health <= 0) { KnockDown(best, false); return true; }
		if (best.mood == 0)
		{
			// half of the people fight back, the others run away; a friend close by may join the fight
			best.mood = Random.value < 0.5f ? 1 : 2;
			best.moodTimer = best.mood == 2 ? 6f : 30f;
			best.attackTimer = 0.8f;
			if (best.mood == 1)
				foreach (Mover o in people)
					if (o != best && o.mood == 0 && !o.down && (o.t.position - best.t.position).sqrMagnitude < 36f && Random.value < 0.35f)
					{ o.mood = 1; o.moodTimer = 30f; o.attackTimer = 1.6f; break; }
		}
		return true;
	}

	// ---------- For the story ----------
	// People who come to fight you (Bozi's boys): they wear red bandanas
	static readonly Color[] BoysShirts = { new Color(0.45f, 0.08f, 0.07f), new Color(0.12f, 0.12f, 0.13f), new Color(0.3f, 0.32f, 0.16f), new Color(0.1f, 0.16f, 0.38f) };   // (so you can tell them, and yourself, apart)
	public List<Transform> SpawnEnemies(Vector3 at, int n)
	{
		List<Transform> list = new List<Transform>();
		for (int i = 0; i < n; i++)
		{
			Mover m = NewPerson();
			m.t.position = at + new Vector3(Random.Range(-3f, 3f), 0.25f, Random.Range(-3f, 3f));
			m.mood = 1;
			m.moodTimer = 9999f;
			m.attackTimer = 1f + i * 0.6f;
			m.health = 70;
			MaterialPropertyBlock mpb = new MaterialPropertyBlock();
			foreach (Renderer r in m.t.GetComponentsInChildren<Renderer>(true))
			{
				if (r.name == "Bandana") r.gameObject.SetActive(true);
				if (r.name == "Shirt") { r.GetPropertyBlock(mpb); mpb.SetColor("_BaseColor", BoysShirts[i % BoysShirts.Length]); r.SetPropertyBlock(mpb); }
			}
			CrowdBaker.BakePerson(m.t.gameObject);   // again: the bandana and the shirt
			m.t.name = "Bozi's Boy";
			people.Add(m);
			list.Add(m.t);
		}
		return list;
	}

	public bool IsUp(Transform t)
	{
		foreach (Mover m in people) if (m.t == t) return !m.down && m.mood == 1;   // still fighting you
		return false;
	}

	public void KnockDownTransform(Transform t)
	{
		foreach (Mover m in people) if (m.t == t && !m.down) { KnockDown(m, false); return; }
	}

	// ---------- The story's chase: a car that runs away from you on the streets ----------
	Mover runnerCar;
	bool runnerStopped;

	public Transform SpawnRunner(Vector3 near)
	{
		RemoveRunner();
		GameObject go = Instantiate(carPrefab, transform);
		go.name = "Bozi's Car";
		foreach (MonoBehaviour mb in go.GetComponents<MonoBehaviour>()) mb.enabled = false;
		Rigidbody rb = go.GetComponent<Rigidbody>();
		if (rb != null) rb.isKinematic = true;
		Material dark = new Material(carColors[0]) { color = new Color(0.35f, 0.04f, 0.05f) };
		foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
			if (r.name == "Body" || r.name == "Cabin" || r.name == "Pillar") r.sharedMaterial = dark;
		runnerCar = new Mover { t = go.transform, car = true };
		runnerStopped = false;
		for (int tries = 0; tries < 40; tries++)
		{
			Vector2 pick;
			if (!PickNearPos(laneCells, near, 25f, 70f, out pick)) continue;
			Vector3 dir;
			Vector3 p = Sample(lanePoints, laneStart[(int)pick.x], laneLen[(int)pick.x], pick.y, out dir);
			runnerCar.path = (int)pick.x; runnerCar.dist = pick.y; runnerCar.speed = 0f;
			go.transform.SetPositionAndRotation(p, Quaternion.LookRotation(dir));
			break;
		}
		return go.transform;
	}

	public void StopRunner() { runnerStopped = true; }
	public void RemoveRunner() { if (runnerCar != null && runnerCar.t != null) Destroy(runnerCar.t.gameObject); runnerCar = null; }

	void DriveRunner(Mover m, float dt, Transform f)
	{
		if (runnerStopped) { m.speed = Mathf.MoveTowards(m.speed, 0f, 12f * dt); }
		else m.speed = Mathf.MoveTowards(m.speed, 13f, 4f * dt);
		m.dist += m.speed * dt;
		float[] len = laneLen[m.path];
		if (m.dist >= len[len.Length - 1])
		{
			List<int> next = laneNext[m.path];
			if (next.Count == 0) { m.dist = len[len.Length - 1]; m.speed = 0f; return; }
			// at each crossroad: the street that goes away from you
			int best = next[0];
			float bestD = -1f;
			foreach (int n in next)
			{
				float d = (LanePoint(n, laneLength[n] - 1) - f.position).sqrMagnitude + Random.Range(0f, 300f);
				if (d > bestD) { bestD = d; best = n; }
			}
			m.dist -= len[len.Length - 1];
			m.path = best;
			len = laneLen[m.path];
		}
		Vector3 dir;
		Vector3 q = Sample(lanePoints, laneStart[m.path], len, m.dist, out dir);
		m.t.position = q;
		if (dir.sqrMagnitude > 0.01f) m.t.rotation = Quaternion.Slerp(m.t.rotation, Quaternion.LookRotation(dir), Mathf.Clamp01(dt * 6f));
	}

	// Bozi is stronger than his boys
	public void MakeBoss(Transform t)
	{
		foreach (Mover m in people) if (m.t == t) { m.health = 160; m.attackTimer = 0.6f; }
	}

	// V20: a sidewalk spot near a point (PickNearPos samples car lanes)
	bool PickNearWalk(Vector3 c, float maxD, out Vector2 pick)
	{
		pick = Vector2.zero;
		int reach = Mathf.CeilToInt(maxD / Cell);
		float bestD = maxD;
		bool found = false;
		for (int x = -reach; x <= reach; x++)
			for (int z = -reach; z <= reach; z++)
			{
				List<Vector2> list;
				if (!walkCells.TryGetValue(new Vector2Int(Mathf.FloorToInt(c.x / Cell) + x, Mathf.FloorToInt(c.z / Cell) + z), out list)) continue;
				for (int i = 0; i < list.Count; i += 1 + list.Count / 40)
				{
					Vector3 dir;
					Vector3 p = Sample(walkPoints, walkStart[(int)list[i].x], walkLen[(int)list[i].x], list[i].y, out dir);
					float d = Vector2.Distance(new Vector2(c.x, c.z), new Vector2(p.x, p.z));
					if (d < bestD) { bestD = d; pick = list[i]; found = true; }
				}
			}
		return found;
	}

	bool PickNearPos(Dictionary<Vector2Int, List<Vector2>> cells, Vector3 c, float minD, float maxD, out Vector2 pick)
	{
		pick = Vector2.zero;
		int reach = Mathf.CeilToInt(maxD / Cell);
		for (int tries = 0; tries < 20; tries++)
		{
			Vector2Int cell = new Vector2Int(Mathf.FloorToInt(c.x / Cell) + Random.Range(-reach, reach + 1), Mathf.FloorToInt(c.z / Cell) + Random.Range(-reach, reach + 1));
			List<Vector2> list;
			if (!cells.TryGetValue(cell, out list) || list.Count == 0) continue;
			Vector2 e = list[Random.Range(0, list.Count)];
			Vector3 dir;
			Vector3 p = Sample(lanePoints, laneStart[(int)e.x], laneLen[(int)e.x], e.y, out dir);
			float d = Vector3.Distance(new Vector3(c.x, 0, c.z), new Vector3(p.x, 0, p.z));
			if (d < minD || d > maxD) continue;
			pick = e;
			return true;
		}
		return false;
	}

	public void CalmEveryone()
	{
		foreach (Mover m in people) if (m.mood != 0 && !m.down) { m.mood = 0; PlacePerson(m, false); }
	}

	// Fighting you: fists up, come close, wind up, punch
	void Fight(Mover m, float dt)
	{
		Transform you = play != null ? play.player.transform : null;
		m.moodTimer -= dt;
		if (you == null || play.InCar || m.moodTimer <= 0f || (you.position - m.t.position).sqrMagnitude > 30f * 30f)
		{ m.mood = 0; PlacePerson(m, false); return; }
		Vector3 to = you.position - m.t.position;
		to.y = 0;
		if (to.sqrMagnitude > 0.01f) m.t.rotation = Quaternion.Slerp(m.t.rotation, Quaternion.LookRotation(to), Mathf.Clamp01(dt * 8f));
		float dist = to.magnitude;
		if (dist > 1.3f) m.t.position += to.normalized * Mathf.Min(3.2f, dist) * dt;
		Vector3 p = m.t.position; p.y = you.position.y - 0.02f; m.t.position = p;
		if (m.windup > 0f)
		{
			m.windup -= dt;
			if (m.body != null) m.body.Do(Body.Move.Windup, 1f - m.windup / 0.35f);
			if (m.windup <= 0f)
			{
				if (m.body != null) m.body.Do(Body.Move.Cross, 0.5f);
				GombeFight fight = FindObjectOfType<GombeFight>();
				if (dist < 1.9f && fight != null) fight.TakeHit(9, m.t.position);
				m.attackTimer = Random.Range(0.9f, 1.6f);
			}
			return;
		}
		if (m.body != null) m.body.Guard(Mathf.Sin(Time.time * 6f) * 3f);
		m.attackTimer -= dt;
		if (m.attackTimer <= 0f && dist < 2.2f) m.windup = 0.35f;
	}

	// Running away from you
	void Flee(Mover m, float dt)
	{
		m.moodTimer -= dt;
		Transform you = play != null ? play.player.transform : null;
		if (you == null || m.moodTimer <= 0f) { m.mood = 0; PlacePerson(m, false); return; }
		Vector3 away = m.t.position - you.position;
		away.y = 0;
		away = away.sqrMagnitude < 0.01f ? m.t.forward : away.normalized;
		m.t.rotation = Quaternion.Slerp(m.t.rotation, Quaternion.LookRotation(away), Mathf.Clamp01(dt * 8f));
		m.t.position += m.t.forward * 5.5f * dt;
		m.cycle += dt * 5.5f * 3.2f;
		if (m.body != null) m.body.Walk(m.cycle, 1.3f);
	}

	// For the checks: knock down the person nearest to you
	public void TestHit()
	{
		Transform f = Focus();
		Mover best = null;
		foreach (Mover m in people) if (!m.down && (best == null || (m.t.position - f.position).sqrMagnitude < (best.t.position - f.position).sqrMagnitude)) best = m;
		if (best != null) KnockDown(best);
	}

	// ---------- Stealing a car from the traffic ----------
	public int CarsStolen { get; private set; }

	// You press E next to a city car: the driver is pulled out (they run away or fight you), the car is yours
	public CarController TakeCarNear(Vector3 pos, float maxDistance)
	{
		Mover best = null;
		float bestD = maxDistance;
		foreach (Mover m in cars)
		{
			float d = Vector3.Distance(m.t.position, pos) - Mathf.Max(0f, m.half - 2f);   // (a bus is long: you can stand at its door)
			if (d < bestD) { bestD = d; best = m; }
		}
		if (best == null) return null;
		cars.Remove(best);
		GameObject go = best.t.gameObject;
		go.name = "Stolen Car";
		go.transform.SetParent(null, true);
		CarController cc = go.GetComponent<CarController>();
		if (cc == null) return null;
		cc.enabled = true;
		Rigidbody rb = go.GetComponent<Rigidbody>();
		if (rb != null) { rb.isKinematic = false; rb.velocity = Vector3.zero; rb.interpolation = RigidbodyInterpolation.Interpolate; }
		if (best.moto != null) best.moto.npcRider = false;
		Transform driver = go.transform.Find("Driver");
		if (driver != null) driver.gameObject.SetActive(false);
		// the driver gets out on the left side
		Mover p = NewPerson();
		p.t.position = go.transform.position - go.transform.right * 2.2f + Vector3.up * 0.25f;
		p.t.rotation = Quaternion.LookRotation(pos - p.t.position + Vector3.forward * 0.01f);
		p.mood = Random.value < 0.5f ? 1 : 2;
		p.moodTimer = p.mood == 1 ? 25f : 6f;
		p.attackTimer = 1.2f;
		people.Add(p);
		cars.Add(NewCar(Random.Range(0, 100)));   // the traffic stays full
		CarsStolen++;
		if (GombePolice.Instance != null) GombePolice.Instance.ReportCrime(1, "You stole a car!  Motuka na ngai!");
		return cc;
	}

	// ---------- Police cars ----------
	public void SetPoliceCount(int n)
	{
		while (police.Count > n) { Mover m = police[police.Count - 1]; police.RemoveAt(police.Count - 1); if (m.t != null) Destroy(m.t.gameObject); }
		if (policePrefab == null) return;
		while (police.Count < n)
		{
			GameObject go = Instantiate(policePrefab, transform);
			go.name = "Gombe Police";
			foreach (MonoBehaviour mb in go.GetComponents<MonoBehaviour>()) if (!(mb is PoliceLights)) mb.enabled = false;
			Rigidbody rb = go.GetComponent<Rigidbody>();
			if (rb != null) rb.isKinematic = true;
			Mover m = new Mover { t = go.transform, car = true };
			PlacePolice(m);
			police.Add(m);
			PoliceLights pl = go.GetComponent<PoliceLights>();
			if (pl != null) pl.Set(true);
		}
	}

	void PlacePolice(Mover m)
	{
		Transform f = Focus();
		for (int tries = 0; tries < 30; tries++)
		{
			Vector2 pick;
			if (!PickNear(laneCells, f, 70f, 150f, out pick)) continue;
			Vector3 dir;
			Vector3 p = Sample(lanePoints, laneStart[(int)pick.x], laneLen[(int)pick.x], pick.y, out dir);
			m.path = (int)pick.x; m.dist = pick.y; m.speed = 8f;
			m.t.SetPositionAndRotation(p, Quaternion.LookRotation(dir));
			return;
		}
		m.t.position = f.position + new Vector3(150f, 0, 0);
	}

	public float NearestPolice(Vector3 p)
	{
		float best = float.MaxValue;
		foreach (Mover m in police) best = Mathf.Min(best, Vector3.Distance(m.t.position, p));
		return best;
	}

	void DrivePolice(Mover m, float dt, Transform f)
	{
		int stars = GombePolice.Instance != null ? GombePolice.Instance.Stars : 1;
		float top = 16f + stars * 1.5f;
		Vector3 to = f.position - m.t.position;
		to.y = 0;
		if (to.magnitude < 60f)
		{
			// close: drive straight at you, slow down right next to you
			float want = Mathf.Min(top, Mathf.Max(0f, (to.magnitude - 4.5f) * 1.6f));
			m.speed = Mathf.MoveTowards(m.speed, want, 10f * dt);
			if (to.sqrMagnitude > 0.01f) m.t.rotation = Quaternion.Slerp(m.t.rotation, Quaternion.LookRotation(to), Mathf.Clamp01(dt * 4f));
			Vector3 p = m.t.position + m.t.forward * m.speed * dt;
			p.y = f.position.y > 0.5f ? 0.1f : 0.1f;
			m.t.position = p;
			return;
		}
		// far: follow the streets, choosing at each crossroad the street that gets closer to you
		m.speed = Mathf.MoveTowards(m.speed, top, 6f * dt);
		m.dist += m.speed * dt;
		float[] len = laneLen[m.path];
		if (m.dist >= len[len.Length - 1])
		{
			List<int> next = laneNext[m.path];
			if (next.Count == 0) { PlacePolice(m); return; }
			int best = next[0];
			float bestD = float.MaxValue;
			foreach (int n in next)
			{
				Vector3 end = LanePoint(n, laneLength[n] - 1);
				float d = (end - f.position).sqrMagnitude + Random.Range(0f, 400f);
				if (d < bestD) { bestD = d; best = n; }
			}
			m.dist -= len[len.Length - 1];
			m.path = best;
			len = laneLen[m.path];
		}
		Vector3 dir;
		Vector3 q = Sample(lanePoints, laneStart[m.path], len, m.dist, out dir);
		m.t.position = q;
		if (dir.sqrMagnitude > 0.01f) m.t.rotation = Quaternion.Slerp(m.t.rotation, Quaternion.LookRotation(dir), Mathf.Clamp01(dt * 6f));
	}

	void Update()
	{
		System.Diagnostics.Stopwatch pw = PerfClock.Start();
		try { UpdateLife(); } finally { PerfClock.Add("life", pw); }
	}

	void UpdateLife()
	{
		float dt = Time.deltaTime;
		vendorTimer -= dt;
		if (vendorTimer < 0f) { vendorTimer = 1f; UpdateVendors(); }
		Transform f = Focus();
		Density(dt, f);
		System.Diagnostics.Stopwatch tw = PerfClock.Start();
		foreach (Mover m in cars) DriveCar(m, dt, f);
		PerfClock.Add("traffic", tw); tw = PerfClock.Start();
		if (walkerAt.Length < people.Count) walkerAt = new Vector3[people.Count * 2];
		for (int i = 0; i < people.Count; i++) walkerAt[i] = people[i].t.position;
		foreach (Mover m in people) WalkPerson(m, dt);
		PerfClock.Add("people", tw);
		if (f != null) foreach (Mover m in police) DrivePolice(m, dt, f);
		if (f != null && runnerCar != null && runnerCar.t != null) DriveRunner(runnerCar, dt, f);
		// Far away: come back near you
		if (f == null) return;
		float r2 = radius * radius;
		foreach (Mover m in cars)
			if ((m.t.position - f.position).sqrMagnitude > CarsFar * CarsFar) { PlaceCar(m, false); Recycled++; }
		foreach (Mover m in people)
			if (!m.down && m.mood == 0 && (m.t.position - f.position).sqrMagnitude > PeopleFar * PeopleFar) { PlacePerson(m, false); Recycled++; }
		foreach (Mover m in police)
			if ((m.t.position - f.position).sqrMagnitude > r2 * 2f) PlacePolice(m);
	}
}
