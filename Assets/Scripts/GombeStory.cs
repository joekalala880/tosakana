using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Version 17: the story in the real Kinshasa. Chapter 1, mission 1: "Ebandeli" (The beginning).
// Original characters: Ya Kasongo, an old sapeur who knows everybody in Kin; Mama Nzola, who sells pagnes
// at the Grand Marché; Bozi, a kuluna chief whose boys take money from the market.
// A mission is a list of steps: go somewhere, a talk (a small cutscene with subtitles in Lingala, French and English),
// drive someone, beat people, lose the police. Space skips a line of the talk.
public class GombeStory : MonoBehaviour
{
	public static GombeStory Instance { get; private set; }

	[Header("Screen")]
	public GameObject subtitlePanel;
	public Text speakerText, lingalaText, frenchText, englishText, objectiveText;

	public enum Kind { GoTo, Talk, Drive, Beat, LosePolice, Chase, End }

	[System.Serializable]
	public class Line { public string who, lingala, french, english; public Line(string w, string l, string f, string e) { who = w; lingala = l; french = f; english = e; } }

	public class Step
	{
		public Kind kind;
		public string place;          // GoTo / Drive: the name of a job place
		public string objective;
		public Line[] lines;          // Talk
		public string speaker;        // Talk: who you are talking to (Kasongo / Nzola)
		public int enemies;           // Beat
	}

	public bool Running { get; private set; }
	public bool Done { get; private set; }
	public int StepIndex { get; private set; }
	public Kind CurrentKind { get { return StepIndex < steps.Count ? steps[StepIndex].kind : Kind.End; } }
	public int Fails { get; private set; }
	public string LastSubtitle { get; private set; } = "";

	readonly List<Step> steps = new List<Step>();
	BenchmarkPlay play;
	GombeGame game;
	GombeLife life;
	Transform kasongo, nzola, bozi, runner;
	public int Mission { get; private set; }
	public int MissionsDone { get; private set; }
	public static readonly string[] Titles = { "Ebandeli  ·  The beginning", "Bozi azongi  ·  Bozi comes back" };
	static readonly int[] Rewards = { 1000, 1500 };
	readonly List<Transform> enemies = new List<Transform>();
	int line;
	float lineTimer, startTimer = 4f;
	const string SaveKey = "Tosakana.Story.Progress";

	void Awake() { Instance = this; }

	void Start()
	{
		play = FindObjectOfType<BenchmarkPlay>();
		game = FindObjectOfType<GombeGame>();
		life = FindObjectOfType<GombeLife>();
		if (subtitlePanel != null) subtitlePanel.SetActive(false);
		MissionsDone = Application.isBatchMode ? 0 : PlayerPrefs.GetInt(SaveKey, 0);
		Done = MissionsDone >= Titles.Length;
	}

	void BuildMission(int m)
	{
		steps.Clear();
		if (m == 1) { BuildMission2(); return; }
		string meet = "Place du Soldat Congolais", market = "Grand Marché de Kinshasa";
		steps.Add(new Step { kind = Kind.GoTo, place = meet, objective = "Go and meet <b>Ya Kasongo</b> at <b>" + meet + "</b>" });
		steps.Add(new Step { kind = Kind.Talk, speaker = "Kasongo", lines = new[]
		{
			new Line("Ya Kasongo", "Ah, mwana! Okomi na Kin, boyei malamu.", "Ah, petit! Te voilà à Kin, bienvenue.", "Ah, kid! You made it to Kin, welcome."),
			new Line("You", "Mbote Ya Kasongo. Nazali na mosala te...", "Bonjour Ya Kasongo. Je n'ai pas de travail...", "Hello Ya Kasongo. I have no job..."),
			new Line("Ya Kasongo", "Mosala ezali! Mama Nzola na zando azali na mobulu. Kende na ngai.", "Du travail, il y en a! Mama Nzola au marché a des ennuis. Emmène-moi.", "There is work! Mama Nzola at the market is in trouble. Take me there."),
		}});
		steps.Add(new Step { kind = Kind.Drive, place = market, objective = "Get a car and drive <b>Ya Kasongo</b> to the <b>Grand Marché</b>" });
		steps.Add(new Step { kind = Kind.Talk, speaker = "Nzola", lines = new[]
		{
			new Line("Mama Nzola", "Kasongo! Bana ya Bozi bazali kozwa mbongo na ngai mokolo nyonso.", "Kasongo! Les garçons de Bozi me prennent mon argent chaque jour.", "Kasongo! Bozi's boys take my money every day."),
			new Line("Ya Kasongo", "Mwana oyo akosunga yo. Tala, bango wana!", "Ce petit va t'aider. Regarde, les voilà!", "This kid will help you. Look, there they are!"),
		}});
		steps.Add(new Step { kind = Kind.Beat, enemies = 3, objective = "Beat <b>Bozi's boys</b> (punch: click / R, kick: G, block: B)" });
		steps.Add(new Step { kind = Kind.LosePolice, objective = "The police heard the fight! <b>Lose the police</b>" });
		steps.Add(new Step { kind = Kind.Talk, speaker = "Kasongo", lines = new[]
		{
			new Line("Ya Kasongo", "Malamu mingi! Okomi mwana ya Kin solo.", "Très bien! Tu es un vrai enfant de Kin.", "Very good! You are a real child of Kin."),
			new Line("Mama Nzola", "Matondo mingi, mwana. Zwa oyo.", "Merci beaucoup, petit. Prends ceci.", "Thank you so much, kid. Take this."),
		}});
		steps.Add(new Step { kind = Kind.End });
	}

	// Mission 2: Bozi comes back. He took Mama Nzola's truck of pagnes: chase him, then fight him and his boys.
	void BuildMission2()
	{
		string meet = "Marché municipal de Kalembelembe";
		steps.Add(new Step { kind = Kind.GoTo, place = meet, objective = "Ya Kasongo called you: meet him at the <b>Kalembelembe market</b>" });
		steps.Add(new Step { kind = Kind.Talk, speaker = "Kasongo", lines = new[]
		{
			new Line("Ya Kasongo", "Mwana, Bozi azongi! Ayibi kamio ya bilamba ya Mama Nzola.", "Petit, Bozi est revenu! Il a volé le camion de pagnes de Mama Nzola.", "Kid, Bozi is back! He stole Mama Nzola's truck of pagnes."),
			new Line("Ya Kasongo", "Tala, motuka wana ezali kokima! Landa ye!", "Regarde, la voiture là-bas s'enfuit! Suis-la!", "Look, that car is getting away! Follow it!"),
		}});
		steps.Add(new Step { kind = Kind.Chase, objective = "Get a car and <b>catch Bozi's car</b> (the dark red one)" });
		steps.Add(new Step { kind = Kind.Talk, speaker = "Bozi", lines = new[]
		{
			new Line("Bozi", "Ozali nani yo? Kende!", "T'es qui toi? Dégage!", "Who are you? Get lost!"),
			new Line("You", "Zongisa biloko ya Mama Nzola.", "Rends les affaires de Mama Nzola.", "Give back Mama Nzola's things."),
			new Line("Bozi", "Bana! Bobeta ye!", "Les gars! Frappez-le!", "Boys! Beat him!"),
		}});
		steps.Add(new Step { kind = Kind.Beat, enemies = 4, objective = "Beat <b>Bozi</b> and his boys" });
		steps.Add(new Step { kind = Kind.LosePolice, objective = "The police are coming! <b>Lose the police</b>" });
		steps.Add(new Step { kind = Kind.Talk, speaker = "Kasongo", lines = new[]
		{
			new Line("Ya Kasongo", "Bozi akozonga lisusu te. Ozali mobali ya solo!", "Bozi ne reviendra plus. Tu es un vrai homme!", "Bozi won't come back again. You are a real man!"),
			new Line("Ya Kasongo", "Mama Nzola apesi yo mbongo. Kin ebandi koyeba yo.", "Mama Nzola te donne de l'argent. Kin commence à te connaître.", "Mama Nzola gives you money. Kin is starting to know you."),
		}});
		steps.Add(new Step { kind = Kind.End });
	}

	int Place(string name)
	{
		for (int i = 0; i < game.placeNames.Length; i++) if (game.placeNames[i] == name) return i;
		for (int i = 0; i < game.placeNames.Length; i++) if (game.placeNames[i].Contains(name.Split(' ')[0])) return i;
		return 0;
	}

	public void Begin() { Begin(Mathf.Min(MissionsDone, Titles.Length - 1)); }

	public void Begin(int mission)
	{
		if (game == null || play == null) return;
		Mission = mission;
		BuildMission(mission);
		Running = true;
		StepIndex = 0;
		game.Paused = true;
		game.CancelJob();
		// Ya Kasongo waits at the meeting place in his best sapeur suit
		kasongo = MakePerson("Ya Kasongo", game.placeSpots[Place(steps[0].place)], new Color(0.95f, 0.9f, 0.3f), new Color(0.15f, 0.15f, 0.2f));
		game.Big("CHAPTER 1  ·  MISSION " + (mission + 1), Titles[mission], new Color(1f, 0.85f, 0.3f));
		EnterStep();
	}

	Transform MakePerson(string name, Vector3 at, Color top, Color legs)
	{
		if (life == null || life.personPrefab == null) return null;
		GameObject go = Instantiate(life.personPrefab, at + new Vector3(3f, 0.25f, 3f), Quaternion.identity);
		go.name = name;
		Pedestrian old = go.GetComponent<Pedestrian>();
		if (old != null) Destroy(old);
		MaterialPropertyBlock mpb = new MaterialPropertyBlock();
		foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
		{
			Color? c = r.name == "Shirt" ? top : r.name == "Pants" ? legs : (Color?)null;
			if (r.name == "Basin" || r.name == "Goods" || r.name == "Bandana" || r.name == "Wrap") r.gameObject.SetActive(false);
			if (c.HasValue) { r.GetPropertyBlock(mpb); mpb.SetColor("_BaseColor", c.Value); r.SetPropertyBlock(mpb); }
		}
		return go.transform;
	}

	void EnterStep()
	{
		Step s = steps[StepIndex];
		line = 0;
		lineTimer = 0f;
		if (objectiveText != null) objectiveText.text = s.objective ?? "";
		if (s.kind == Kind.Talk)
		{
			// whoever talks comes close (Ya Kasongo walks over after a fight)
			Transform t = s.speaker == "Nzola" ? nzola : s.speaker == "Bozi" ? bozi : kasongo;
			if (t != null && Flat(t.position - play.player.transform.position) > 12f)
				t.position = play.player.transform.position + play.player.transform.right * 2.5f + play.player.transform.forward * 1.5f;
			ShowLine();
			return;
		}
		if (s.kind == Kind.Chase && life != null) runner = life.SpawnRunner(play.player.transform.position);
		if (s.kind == Kind.Beat)
		{
			enemies.Clear();
			Vector3 c = play.player.transform.position;
			if (life != null) enemies.AddRange(life.SpawnEnemies(c + play.player.transform.forward * 6f, s.enemies));
			if (bozi != null) { Destroy(bozi.gameObject); bozi = null; }
			if (Mission == 1 && enemies.Count > 0) { enemies[0].name = "Bozi"; life.MakeBoss(enemies[0]); }
			return;
		}
		if (s.kind == Kind.LosePolice && GombePolice.Instance != null) GombePolice.Instance.ReportCrime(2, "Fighting at the Grand Marché!");
		if (s.kind == Kind.End) Finish();
	}

	void Next() { StepIndex++; if (StepIndex < steps.Count) EnterStep(); }

	void Update()
	{
		if (!Running)
		{
			if (!Done && !Application.isBatchMode && game != null && game.placeSpots != null)
			{
				startTimer -= Time.deltaTime;
				if (startTimer <= 0f) Begin();
			}
			return;
		}
		Step s = steps[StepIndex];
		Transform you = play.InCar ? play.car.transform : play.player.transform;
		switch (s.kind)
		{
			case Kind.GoTo:
			case Kind.Drive:
			{
				Vector3 target = game.placeSpots[Place(s.place)];
				game.ShowTarget(target, s.place);
				// Ya Kasongo rides with you (he hides in the car) and gets out at the market
				if (s.kind == Kind.Drive && kasongo != null) kasongo.gameObject.SetActive(!play.InCar);
				if (s.kind == Kind.Drive && kasongo != null && !play.InCar) kasongo.position = play.player.transform.position + play.player.transform.right * 1.5f;
				bool there = Flat(you.position - target) < 12f && (!play.InCar || Mathf.Abs(play.car.Speed) < 4f);
				if (there && (s.kind == Kind.GoTo || play.InCar))
				{
					game.HideTarget();
					if (s.kind == Kind.Drive)
					{
						if (play.InCar) play.ToggleCar();
						if (kasongo != null) { kasongo.gameObject.SetActive(true); kasongo.position = play.player.transform.position + play.player.transform.right * 1.8f; }
						nzola = MakePerson("Mama Nzola", play.player.transform.position + play.player.transform.forward * 2f - new Vector3(3f, 0, 3f), new Color(0.9f, 0.4f, 0.1f), new Color(0.9f, 0.4f, 0.1f));
					}
					Next();
				}
				break;
			}
			case Kind.Talk:
				lineTimer += Time.deltaTime;
				FaceSpeaker(s);
				if (lineTimer > 4.5f || Input.GetKeyDown(KeyCode.Space)) { line++; lineTimer = 0f; if (line >= s.lines.Length) EndTalk(); else ShowLine(); }
				break;
			case Kind.Chase:
			{
				if (runner == null) { Next(); break; }
				game.ShowTarget(runner.position, "Bozi's car");
				bool caught = play.InCar && Flat(you.position - runner.position) < 10f;
				if (caught)
				{
					game.HideTarget();
					life.StopRunner();
					if (play.InCar) play.ToggleCar();
					bozi = MakePerson("Bozi", runner.position - runner.right * 2.2f, new Color(0.08f, 0.08f, 0.08f), new Color(0.2f, 0.2f, 0.25f));
					Next();
				}
				break;
			}
			case Kind.Beat:
			{
				int standing = 0;
				foreach (Transform e in enemies) if (e != null && life.IsUp(e)) standing++;
				if (objectiveText != null) objectiveText.text = s.objective + "   ·   " + standing + " left";
				if (standing == 0) Next();
				break;
			}
			case Kind.LosePolice:
				if (GombePolice.Instance == null || GombePolice.Instance.Stars == 0)
				{
					if (GombePolice.Instance != null && GombePolice.Instance.Busts > bustsAtStart) { Fail("You got BUSTED"); return; }
					Next();
				}
				break;
		}
	}

	int bustsAtStart;

	void ShowLine()
	{
		Step s = steps[StepIndex];
		if (line == 0)
		{
			play.cameraOverride = true;
			if (play.InCar) play.ToggleCar();
			if (subtitlePanel != null) subtitlePanel.SetActive(true);
		}
		Line l = s.lines[line];
		speakerText.text = l.who;
		lingalaText.text = l.lingala;
		frenchText.text = l.french;
		englishText.text = l.english;
		LastSubtitle = l.lingala;
		if (StepIndex + 1 < steps.Count && steps[StepIndex + 1].kind == Kind.LosePolice) { }
	}

	// The cutscene camera: over your shoulder, looking at the one who talks
	void FaceSpeaker(Step s)
	{
		Transform other = s.speaker == "Nzola" && nzola != null ? nzola : s.speaker == "Bozi" && bozi != null ? bozi : kasongo;
		if (other == null) return;
		Transform me = play.player.transform;
		bool youTalk = s.lines[Mathf.Min(line, s.lines.Length - 1)].who == "You";
		Transform look = youTalk ? me : other, from = youTalk ? other : me;
		Vector3 d = look.position - from.position; d.y = 0;
		if (d.sqrMagnitude < 0.01f) d = Vector3.forward;
		Vector3 side = Vector3.Cross(Vector3.up, d.normalized);
		Camera.main.transform.position = from.position - d.normalized * 1.6f + side * 0.8f + Vector3.up * 1.75f;
		Camera.main.transform.LookAt(look.position + Vector3.up * 1.55f);
		other.LookAt(new Vector3(me.position.x, other.position.y, me.position.z));
	}

	void EndTalk()
	{
		play.cameraOverride = false;
		if (subtitlePanel != null) subtitlePanel.SetActive(false);
		if (StepIndex + 1 < steps.Count && steps[StepIndex + 1].kind == Kind.LosePolice) { }
		bustsAtStart = GombePolice.Instance != null ? GombePolice.Instance.Busts : 0;
		Next();
	}

	void Fail(string why)
	{
		Fails++;
		game.Big("MISSION FAILED", why + "  ·  Try again", new Color(1f, 0.35f, 0.25f));
		Cleanup();
		Running = false;
		startTimer = 6f;
	}

	void Finish()
	{
		Running = false;
		int reward = Rewards[Mission];
		game.AddMoney(reward);
		game.Big("MISSION PASSED  +$" + reward.ToString("N0"), "Chapter 1  ·  " + Titles[Mission], new Color(0.3f, 1f, 0.45f));
		MissionsDone = Mathf.Max(MissionsDone, Mission + 1);
		Done = MissionsDone >= Titles.Length;
		startTimer = 40f;   // the next mission comes a little later (do some jobs meanwhile)
		if (!Application.isBatchMode) { PlayerPrefs.SetInt(SaveKey, MissionsDone); PlayerPrefs.Save(); }
		Cleanup();
		game.SaveGame();
	}

	void Cleanup()
	{
		if (objectiveText != null) objectiveText.text = "";
		if (subtitlePanel != null) subtitlePanel.SetActive(false);
		play.cameraOverride = false;
		game.HideTarget();
		game.Paused = false;
		if (kasongo != null) Destroy(kasongo.gameObject);
		if (nzola != null) Destroy(nzola.gameObject);
		if (bozi != null) Destroy(bozi.gameObject);
		if (life != null) life.RemoveRunner();
		runner = null;
	}

	static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }

	// For the checks: do the current step for you
	public void TestSkipStep()
	{
		Step s = steps[StepIndex];
		if (s.kind == Kind.GoTo || s.kind == Kind.Drive)
		{
			Vector3 t = game.placeSpots[Place(s.place)];
			if (s.kind == Kind.Drive && !play.InCar)
			{
				play.player.Teleport(play.car.transform.position - play.car.transform.right * 2.4f, play.car.transform.eulerAngles.y);
				play.ToggleCar();
			}
			if (play.InCar) { play.car.Teleport(t + Vector3.up * 0.3f, play.car.transform.eulerAngles.y); }
			else play.player.Teleport(t + Vector3.up * 0.5f, 0f);
		}
		else if (s.kind == Kind.Talk) { line = s.lines.Length - 1; lineTimer = 99f; }
		else if (s.kind == Kind.Chase && runner != null)
		{
			if (!play.InCar) { play.player.Teleport(play.car.transform.position - play.car.transform.right * 2.4f, play.car.transform.eulerAngles.y); play.ToggleCar(); }
			play.car.Teleport(runner.position - runner.forward * 7f + Vector3.up * 0.3f, runner.eulerAngles.y);
		}
		else if (s.kind == Kind.Beat)
		{
			foreach (Transform e in enemies) if (e != null) life.KnockDownTransform(e);
		}
		else if (s.kind == Kind.LosePolice && GombePolice.Instance != null) GombePolice.Instance.ResetWanted();
	}
}
