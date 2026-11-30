using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Version 17: the game in the real Kinshasa. The name of the street you are on (like a street sign),
// a mini-map, and jobs between real places: pick up a passenger or a package, take it across the city before
// the time runs out, and get paid. A yellow light shows where to go, the arrow at the top points the way.
public class GombeGame : MonoBehaviour
{
	[Header("Streets (real names from OpenStreetMap)")]
	public Vector3[] streetPoints;
	public int[] streetName;
	public string[] names;

	[Header("Places for the jobs")]
	public string[] placeNames;
	public Vector3[] placeSpots;      // on the road, where you stop

	[Header("Screen")]
	public Text streetText, moneyText, jobText, timerText, arrowText, bigText;
	public RectTransform arrow, mapArrow;
	public Camera mapCam;
	public Transform marker;          // the yellow light at the place to go
	public Transform mapDot;          // the yellow dot on the mini-map

	public int Money { get; private set; } = 500;
	public int JobsDone { get; private set; }
	public string Street { get; private set; } = "";
	public bool OnJob { get { return stage > 0; } }
	public int Stage { get { return stage; } }
	public int From { get; private set; }
	public int To { get; private set; }

	static readonly string[][] Jobs =
	{
		new[] { "a passenger", "Papa Mukendi is late for work" }, new[] { "a passenger", "Mama Nzuzi goes to the market" },
		new[] { "a box of medicine", "for the clinic" }, new[] { "a sack of rice", "for Maman Lisa's shop" },
		new[] { "a passenger", "a student going to class" }, new[] { "fresh fish", "before it gets warm" },
		new[] { "wedding pagnes", "for the bride's family" }, new[] { "a passenger", "a sapeur going to a party" },
	};

	BenchmarkPlay play;
	Dictionary<Vector2Int, List<int>> streetCells;
	int stage;                     // 0 = no job, 1 = go to the pickup, 2 = take it to the place
	int job;
	float timeLeft, bigTimer, nextJobTimer = 3f, nameTimer;
	const float Cell = 40f;

	void Start()
	{
		play = FindObjectOfType<BenchmarkPlay>();
		streetCells = new Dictionary<Vector2Int, List<int>>();
		for (int i = 0; i < streetPoints.Length; i++)
		{
			Vector2Int c = new Vector2Int(Mathf.FloorToInt(streetPoints[i].x / Cell), Mathf.FloorToInt(streetPoints[i].z / Cell));
			List<int> l;
			if (!streetCells.TryGetValue(c, out l)) { l = new List<int>(); streetCells[c] = l; }
			l.Add(i);
		}
		if (marker != null) marker.gameObject.SetActive(false);
		if (mapDot != null) mapDot.gameObject.SetActive(false);
		if (bigText != null) bigText.text = "";
	}

	Transform Focus() { return play.InCar ? play.car.transform : play.player.transform; }

	// The name of the nearest named street (within 25 m)
	public string StreetAt(Vector3 p)
	{
		int cx = Mathf.FloorToInt(p.x / Cell), cz = Mathf.FloorToInt(p.z / Cell);
		float best = 25f * 25f;
		int bestI = -1;
		for (int a = -1; a <= 1; a++)
			for (int b = -1; b <= 1; b++)
			{
				List<int> l;
				if (!streetCells.TryGetValue(new Vector2Int(cx + a, cz + b), out l)) continue;
				foreach (int i in l)
				{
					float d = (streetPoints[i] - p).sqrMagnitude;
					if (d < best) { best = d; bestI = i; }
				}
			}
		return bestI < 0 ? "" : names[streetName[bestI]];
	}

	void Update()
	{
		if (play == null) return;
		Transform f = Focus();
		Vector3 pos = f.position;
		float dt = Time.deltaTime;

		nameTimer -= dt;
		if (nameTimer <= 0f)
		{
			nameTimer = 0.3f;
			string s = StreetAt(pos);
			if (s != "") Street = s;
			if (streetText != null) streetText.text = Street;
		}
		if (moneyText != null) moneyText.text = "$" + Money.ToString("N0");

		// A new job after a short break
		if (stage == 0)
		{
			nextJobTimer -= dt;
			if (nextJobTimer <= 0f) StartJob(pos);
		}
		else
		{
			Vector3 target = placeSpots[stage == 1 ? From : To];
			if (stage == 2)
			{
				timeLeft -= dt;
				if (timeLeft <= 0f) { EndJob(false); return; }
			}
			Vector3 d = target - pos;
			d.y = 0;
			if (d.magnitude < 9f && (!play.InCar || Mathf.Abs(play.car.Speed) < 4f))
			{
				if (stage == 1) { stage = 2; timeLeft = TimeFor(placeSpots[From], placeSpots[To]); Big("PICKED UP", Jobs[job][0], new Color(1f, 0.85f, 0.2f)); }
				else EndJob(true);
				return;
			}
			ShowWay(target, d);
		}
		UpdateTexts();
		if (bigTimer > 0f) { bigTimer -= dt; if (bigTimer <= 0f && bigText != null) bigText.text = ""; }
	}

	void LateUpdate()
	{
		if (play == null || mapCam == null) return;
		Transform f = Focus();
		mapCam.transform.SetPositionAndRotation(new Vector3(f.position.x, 400f, f.position.z), Quaternion.Euler(90f, f.eulerAngles.y, 0f));
		if (mapArrow != null) mapArrow.localEulerAngles = Vector3.zero;   // the map turns with you, so you always point up
	}

	public void StartJob(Vector3 from)
	{
		if (placeSpots == null || placeSpots.Length < 2) return;
		// a pickup not too far, a drop-off on the other side of town
		int a = -1, b = -1;
		for (int tries = 0; tries < 60 && a < 0; tries++)
		{
			int i = Random.Range(0, placeSpots.Length);
			float d = Vector3.Distance(placeSpots[i], from);
			if (d > 60f && d < 900f) a = i;
		}
		if (a < 0) a = Random.Range(0, placeSpots.Length);
		for (int tries = 0; tries < 60 && b < 0; tries++)
		{
			int i = Random.Range(0, placeSpots.Length);
			float d = Vector3.Distance(placeSpots[i], placeSpots[a]);
			if (i != a && d > 600f && d < 3500f) b = i;
		}
		if (b < 0) b = (a + 1) % placeSpots.Length;
		From = a;
		To = b;
		job = Random.Range(0, Jobs.Length);
		stage = 1;
		if (marker != null) marker.gameObject.SetActive(true);
		if (mapDot != null) mapDot.gameObject.SetActive(true);
		Big("NEW JOB", "Pick up " + Jobs[job][0] + " at " + placeNames[a], new Color(0.4f, 0.85f, 1f));
	}

	float TimeFor(Vector3 a, Vector3 b) { return 25f + Vector3.Distance(a, b) * 1.4f / 11f; }   // about 40 km/h on the roads, with turns
	public int Pay { get { return 150 + Mathf.RoundToInt(Vector3.Distance(placeSpots[From], placeSpots[To]) * 0.35f / 10f) * 10; } }

	void EndJob(bool ok)
	{
		if (ok)
		{
			Money += Pay;
			JobsDone++;
			Big("JOB DONE  +$" + Pay, "Matondo! " + Jobs[job][1], new Color(0.3f, 1f, 0.45f));
		}
		else Big("TOO LATE", "No money this time", new Color(1f, 0.35f, 0.25f));
		stage = 0;
		nextJobTimer = 5f;
		if (marker != null) marker.gameObject.SetActive(false);
		if (mapDot != null) mapDot.gameObject.SetActive(false);
		if (arrow != null) arrow.gameObject.SetActive(false);
	}

	void ShowWay(Vector3 target, Vector3 d)
	{
		if (marker != null) marker.position = target;
		if (mapDot != null) mapDot.position = new Vector3(target.x, 300f, target.z);
		if (arrow != null)
		{
			arrow.gameObject.SetActive(true);
			Vector3 look = Camera.main.transform.forward;
			look.y = 0;
			float angle = Vector3.SignedAngle(look, d, Vector3.up);
			arrow.localEulerAngles = new Vector3(0, 0, -angle);
		}
		if (arrowText != null) arrowText.text = placeNames[stage == 1 ? From : To] + "  ·  " + Mathf.RoundToInt(d.magnitude) + " m";
	}

	void UpdateTexts()
	{
		if (jobText == null) return;
		if (stage == 0) { jobText.text = "Wait for a job..."; if (timerText != null) timerText.text = ""; if (arrowText != null) arrowText.text = ""; return; }
		jobText.text = stage == 1 ? "Pick up <b>" + Jobs[job][0] + "</b> at <b>" + placeNames[From] + "</b>"
			: "Take <b>" + Jobs[job][0] + "</b> to <b>" + placeNames[To] + "</b>   ·   $" + Pay;
		if (timerText != null)
			timerText.text = stage == 2 ? Mathf.FloorToInt(timeLeft / 60f) + ":" + Mathf.FloorToInt(timeLeft % 60f).ToString("00") : "";
	}

	void Big(string title, string sub, Color c)
	{
		if (bigText == null) return;
		bigText.text = "<size=56><b>" + title + "</b></size>\n" + sub;
		bigText.color = c;
		bigTimer = 3f;
	}

	// For the checks: skip straight to a stage
	public void TestArrive() { if (stage > 0) { Vector3 t = placeSpots[stage == 1 ? From : To]; play.player.Teleport(t + Vector3.up, 0f); } }
}
