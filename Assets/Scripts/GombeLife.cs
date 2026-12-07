using System.Collections.Generic;
using UnityEngine;

// Version 17: life in Gombe. Cars and yellow taxis drive in their lanes on the real streets and turn at the crossroads;
// people walk on the sidewalks; vendors sell from their basins. Only the ones near you exist: when a car or a person is
// far away, it is moved to a new place near you (a pool, so the city stays full without slowing your Mac down).
public class GombeLife : MonoBehaviour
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
	public int carCount = 45;
	public int peopleCount = 110;
	public float radius = 330f;         // cars and people further than this are moved near you

	class Mover
	{
		public Transform t;
		public bool car;
		public int path;
		public float dist;
		public float speed, wanted;
		public int dir = 1;               // people can walk both ways
		public Body body;
		public float cycle;
		public bool down;                 // knocked down by a car
		public float downTimer;
		public int health = 100;
		public int mood;                  // 0 = walking, 1 = fighting you, 2 = running away
		public float moodTimer, attackTimer, windup;
	}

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
	public int PeopleCount { get { return people.Count; } }
	public int Recycled { get; private set; }
	public int Vendors { get; private set; }

	static readonly Color[] Clothes =
	{
		new Color(0.85f, 0.15f, 0.15f), new Color(0.1f, 0.35f, 0.8f), new Color(0.95f, 0.8f, 0.15f), new Color(0.9f, 0.9f, 0.88f),
		new Color(0.15f, 0.6f, 0.3f), new Color(0.6f, 0.2f, 0.6f), new Color(0.95f, 0.5f, 0.1f), new Color(0.2f, 0.2f, 0.22f),
	};
	static readonly Color[] Legs = { new Color(0.12f, 0.12f, 0.18f), new Color(0.25f, 0.3f, 0.5f), new Color(0.4f, 0.3f, 0.2f), new Color(0.15f, 0.15f, 0.15f), new Color(0.85f, 0.82f, 0.7f) };
	static readonly Color[] Skins = { new Color(0.36f, 0.22f, 0.14f), new Color(0.27f, 0.16f, 0.1f), new Color(0.45f, 0.29f, 0.18f), new Color(0.2f, 0.12f, 0.08f) };

	void Start()
	{
		play = FindObjectOfType<BenchmarkPlay>();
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
		for (int i = 0; i < carCount; i++) cars.Add(NewCar(i));
		for (int i = 0; i < peopleCount; i++) people.Add(NewPerson());
		UpdateVendors();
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
	Mover NewCar(int i)
	{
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
		Mover m = new Mover { t = go.transform, car = true };
		PlaceCar(m, true);
		return m;
	}

	void PlaceCar(Mover m, bool anywhere)
	{
		Transform f = Focus();
		for (int tries = 0; tries < 40; tries++)
		{
			Vector2 pick;
			if (!PickNear(laneCells, f, anywhere ? 0f : 90f, radius * 0.9f, out pick)) continue;
			int lane = (int)pick.x;
			float d = pick.y;
			Vector3 dir;
			Vector3 p = Sample(lanePoints, laneStart[lane], laneLen[lane], d, out dir);
			float fromYou = f != null ? Vector3.Distance(p, f.position) : 0f;
			if (f != null && (fromYou > radius * 0.9f || (!anywhere && fromYou < 90f))) continue;
			bool crowded = false;
			foreach (Mover o in cars) if (o != m && o.t != null && (o.t.position - p).sqrMagnitude < 15f * 15f) { crowded = true; break; }
			if (crowded) continue;
			m.path = lane;
			m.dist = d;
			m.wanted = laneSpeed[lane] * Random.Range(0.85f, 1.1f);
			m.speed = m.wanted * 0.5f;
			m.t.SetPositionAndRotation(p, Quaternion.LookRotation(dir));
			return;
		}
	}

	void DriveCar(Mover m, float dt, Transform f)
	{
		// Slow down for a car, a person or you in front
		Vector3 fwd = m.t.forward, pos = m.t.position;
		float target = m.wanted;
		foreach (Mover o in cars)
		{
			if (o == m) continue;
			Vector3 d = o.t.position - pos;
			float ahead = Vector3.Dot(d, fwd);
			if (ahead > 0f && ahead < 13f && Mathf.Abs(Vector3.Dot(d, m.t.right)) < 2.2f) target = Mathf.Min(target, (ahead - 6f) * 1.2f);
		}
		if (f != null)
		{
			Vector3 d = f.position - pos;
			float ahead = Vector3.Dot(d, fwd);
			if (ahead > 0f && ahead < 14f && Mathf.Abs(Vector3.Dot(d, m.t.right)) < 2.5f) target = Mathf.Min(target, (ahead - 6f) * 1.2f);
		}
		// Red light ahead: stop at the line
		if (TrafficSignals.Instance != null)
		{
			float toLine = TrafficSignals.Instance.StopDistance(pos, fwd);
			if (toLine >= 0f) target = Mathf.Min(target, (toLine - 2f) * 1.1f);
		}
		target = Mathf.Max(0f, target);
		m.speed = Mathf.MoveTowards(m.speed, target, (target < m.speed ? 9f : 3f) * dt);
		m.dist += m.speed * dt;
		float[] len = laneLen[m.path];
		if (m.dist >= len[len.Length - 1])
		{
			List<int> next = laneNext[m.path];
			if (next.Count == 0) { PlaceCar(m, false); Recycled++; return; }
			m.dist -= len[len.Length - 1];
			m.path = next[Random.Range(0, next.Count)];
			len = laneLen[m.path];
		}
		Vector3 dir;
		Vector3 p = Sample(lanePoints, laneStart[m.path], len, m.dist, out dir);
		m.t.position = p;
		if (dir.sqrMagnitude > 0.01f)
			m.t.rotation = Quaternion.Slerp(m.t.rotation, Quaternion.LookRotation(dir), Mathf.Clamp01(dt * 6f));
	}

	// ---------- People ----------
	Mover NewPerson()
	{
		GameObject go = Instantiate(personPrefab, transform);
		go.name = "Gombe Person";
		Pedestrian old = go.GetComponent<Pedestrian>();
		if (old != null) Destroy(old);   // they walk the real sidewalks, not the old grid
		Dress(go);
		CrowdBaker.BakePerson(go);   // Version 18: one draw instead of ~34 (same look, same movement)
		Mover m = new Mover { t = go.transform, car = false, body = go.GetComponent<Body>() };
		PlacePerson(m, true);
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
			Vector2 pick;
			if (!PickNear(walkCells, f, anywhere ? 0f : 50f, radius * 0.6f, out pick)) continue;
			int path = (int)pick.x;
			float d = pick.y;
			Vector3 dir;
			Vector3 p = Sample(walkPoints, walkStart[path], walkLen[path], d, out dir);
			float fromYou = f != null ? Vector3.Distance(p, f.position) : 0f;
			if (f != null && (fromYou > radius * 0.6f || (!anywhere && fromYou < 50f))) continue;
			m.path = path;
			m.dist = d;
			m.dir = Random.value < 0.5f ? 1 : -1;
			m.speed = Random.Range(1.1f, 1.6f);
			m.t.SetPositionAndRotation(p, Quaternion.LookRotation(dir * m.dir));
			return;
		}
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
			Vector3 d = m.t.position - play.car.transform.position;
			d.y = 0;
			if (d.magnitude < 2.4f) { KnockDown(m); return; }
		}
		float[] len = walkLen[m.path];
		m.dist += m.speed * m.dir * dt;
		if (m.dist <= 0f || m.dist >= len[len.Length - 1]) m.dir = -m.dir;   // the end of the sidewalk: turn around
		Vector3 dir;
		Vector3 p = Sample(walkPoints, walkStart[m.path], len, m.dist, out dir);
		m.t.position = p;
		m.t.rotation = Quaternion.Slerp(m.t.rotation, Quaternion.LookRotation(dir * m.dir), Mathf.Clamp01(dt * 5f));
		m.cycle += dt * m.speed * 3.2f;
		if (m.body != null) m.body.Walk(m.cycle, 1f);
	}

	void KnockDown(Mover m, bool byCar = true)
	{
		m.down = true;
		m.downTimer = 7f;
		m.mood = 0;
		if (m.body != null) m.body.Lie();
		// lying on the back in the street
		m.t.rotation = Quaternion.LookRotation(Vector3.up, -m.t.forward);
		m.t.position += Vector3.up * 0.25f;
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
				if (r.name == "Shirt") { r.GetPropertyBlock(mpb); mpb.SetColor("_BaseColor", new Color(0.12f, 0.12f, 0.12f)); r.SetPropertyBlock(mpb); }
			}
			CrowdBaker.BakePerson(m.t.gameObject);   // again: the bandana and the black shirt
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
			float d = Vector3.Distance(m.t.position, pos);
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
		if (rb != null) { rb.isKinematic = false; rb.velocity = Vector3.zero; }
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
		float dt = Time.deltaTime;
		vendorTimer -= dt;
		if (vendorTimer < 0f) { vendorTimer = 1f; UpdateVendors(); }
		Transform f = Focus();
		foreach (Mover m in cars) DriveCar(m, dt, f);
		foreach (Mover m in people) WalkPerson(m, dt);
		if (f != null) foreach (Mover m in police) DrivePolice(m, dt, f);
		if (f != null && runnerCar != null && runnerCar.t != null) DriveRunner(runnerCar, dt, f);
		// Far away: come back near you
		if (f == null) return;
		float r2 = radius * radius;
		foreach (Mover m in cars)
			if ((m.t.position - f.position).sqrMagnitude > r2) { PlaceCar(m, false); Recycled++; }
		foreach (Mover m in people)
			if (!m.down && m.mood == 0 && (m.t.position - f.position).sqrMagnitude > r2 * 0.36f) { PlacePerson(m, false); Recycled++; }
		foreach (Mover m in police)
			if ((m.t.position - f.position).sqrMagnitude > r2 * 2f) PlacePolice(m);
	}
}
