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
	}

	readonly List<Mover> cars = new List<Mover>(), people = new List<Mover>();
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
		// Connect the lanes: the next lane starts near where this one ends and does not turn back
		laneNext = new List<int>[laneStart.Length];
		for (int a = 0; a < laneStart.Length; a++)
		{
			laneNext[a] = new List<int>();
			Vector3 end = LanePoint(a, laneLength[a] - 1), endDir = (end - LanePoint(a, laneLength[a] - 2)).normalized;
			for (int b = 0; b < laneStart.Length; b++)
			{
				if (a == b) continue;
				Vector3 s = LanePoint(b, 0);
				if ((s - end).sqrMagnitude > 14f * 14f) continue;
				Vector3 sDir = (LanePoint(b, 1) - s).normalized;
				if (Vector3.Dot(endDir, sDir) > -0.4f) laneNext[a].Add(b);
			}
		}
		for (int i = 0; i < carCount; i++) cars.Add(NewCar(i));
		if (vendorSpots != null)
			for (int i = 0; i < vendorSpots.Length; i++)
			{
				GameObject v = Instantiate(personPrefab, vendorSpots[i], Quaternion.Euler(0, vendorYaw[i], 0), transform);
				v.name = "Gombe Vendor";
				Pedestrian old = v.GetComponent<Pedestrian>();
				if (old != null) Destroy(old);
				Dress(v);
				foreach (Renderer r in v.GetComponentsInChildren<Renderer>(true))
					if (r.name == "Basin" || r.name == "Goods") r.gameObject.SetActive(true);
				Body b = v.GetComponent<Body>();
				if (b != null) b.Stand();
				Vendors++;
			}
		for (int i = 0; i < peopleCount; i++) people.Add(NewPerson());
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
		Mover m = new Mover { t = go.transform, car = true };
		PlaceCar(m, true);
		return m;
	}

	void PlaceCar(Mover m, bool anywhere)
	{
		Transform f = Focus();
		for (int tries = 0; tries < 40; tries++)
		{
			int lane = Random.Range(0, laneStart.Length);
			float d = Random.Range(0f, laneLen[lane][laneLen[lane].Length - 1]);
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
		Transform f = Focus();
		for (int tries = 0; tries < 40; tries++)
		{
			int path = Random.Range(0, walkStart.Length);
			float d = Random.Range(0f, walkLen[path][walkLen[path].Length - 1]);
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

	void Update()
	{
		float dt = Time.deltaTime;
		Transform f = Focus();
		foreach (Mover m in cars) DriveCar(m, dt, f);
		foreach (Mover m in people) WalkPerson(m, dt);
		// Far away: come back near you
		if (f == null) return;
		float r2 = radius * radius;
		foreach (Mover m in cars)
			if ((m.t.position - f.position).sqrMagnitude > r2) { PlaceCar(m, false); Recycled++; }
		foreach (Mover m in people)
			if ((m.t.position - f.position).sqrMagnitude > r2 * 0.36f) { PlacePerson(m, false); Recycled++; }
	}
}
