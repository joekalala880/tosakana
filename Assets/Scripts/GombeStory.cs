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
		public string boss;           // Beat: the person who talked becomes the strongest enemy
		public string spawn, spawnLabel;   // Drive (on arrival) / Chase (the driver): a person who appears
		public Color spawnTop = Color.white, spawnLegs = new Color(0.2f, 0.2f, 0.25f);
	}

	public bool Running { get; private set; }
	public bool Done { get; private set; }
	public int StepIndex { get; private set; }
	public Kind CurrentKind { get { return StepIndex < steps.Count ? steps[StepIndex].kind : Kind.End; } }
	public int Fails { get; private set; }
	public string LastSubtitle { get; private set; } = "";

	// Version 19: which languages are shown (the Subtitles setting)
	public void ApplySubtitleSetting()
	{
		if (lingalaText != null) lingalaText.gameObject.SetActive(GameSettings.ShowLingala);
		if (frenchText != null) frenchText.gameObject.SetActive(GameSettings.ShowFrench);
		if (englishText != null) englishText.gameObject.SetActive(GameSettings.ShowEnglish);
	}

	readonly List<Step> steps = new List<Step>();
	BenchmarkPlay play;
	GombeGame game;
	GombeLife life;
	Transform kasongo, runner;
	readonly Dictionary<string, Transform> cast = new Dictionary<string, Transform>();
	Transform Who(string name) { Transform t; return name == null || name == "Kasongo" || !cast.TryGetValue(name, out t) || t == null ? kasongo : t; }
	// Who says this line: the person named in it when they are standing here, else the person the scene is with
	Transform TalkerOf(Step s, Line l)
	{
		Transform scene = Who(s.speaker), t = null;
		if (l.who.Contains("Kasongo")) t = kasongo;
		else foreach (KeyValuePair<string, Transform> c in cast) if (c.Value != null && (l.who.Contains(c.Key) || c.Value.name == l.who)) t = c.Value;
		return t != null && t.gameObject.activeInHierarchy && (t.position - play.player.transform.position).sqrMagnitude < 8f * 8f ? t : scene;
	}

	public int Mission { get; private set; }
	public int MissionsDone { get; private set; }
	public static readonly string[] Titles = { "Ebandeli  ·  The beginning", "Bozi azongi  ·  Bozi comes back", "Sape na Kin  ·  The sapeur's suit" };
	static readonly int[] Rewards = { 1000, 1500, 2000 };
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
		if (m == 2) { BuildMission3(); return; }
		string meet = "Place du Soldat Congolais", market = "Grand Marché de Kinshasa";
		steps.Add(new Step { kind = Kind.GoTo, place = meet, objective = "Go and meet <b>Ya Kasongo</b> at <b>" + meet + "</b>" });
		steps.Add(new Step { kind = Kind.Talk, speaker = "Kasongo", lines = new[]
		{
			new Line("Ya Kasongo", "Ah, mwana! Okomi na Kin, boyei malamu.", "Ah, petit! Te voilà à Kin, bienvenue.", "Ah, kid! You made it to Kin, welcome."),
			new Line("You", "Mbote Ya Kasongo. Nazali na mosala te...", "Bonjour Ya Kasongo. Je n'ai pas de travail...", "Hello Ya Kasongo. I have no job..."),
			new Line("Ya Kasongo", "Mosala ezali! Mama Nzola na zando azali na mobulu. Kende na ngai.", "Du travail, il y en a! Mama Nzola au marché a des ennuis. Emmène-moi.", "There is work! Mama Nzola at the market is in trouble. Take me there."),
		}});
		steps.Add(new Step { kind = Kind.Drive, place = market, objective = "Get a car and drive <b>Ya Kasongo</b> to the <b>Grand Marché</b>",
			spawn = "Nzola", spawnLabel = "Mama Nzola", spawnTop = new Color(0.9f, 0.4f, 0.1f), spawnLegs = new Color(0.9f, 0.4f, 0.1f) });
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
		steps.Add(new Step { kind = Kind.Chase, objective = "Get a car and <b>catch Bozi's car</b> (the dark red one)",
			spawn = "Bozi", spawnLabel = "Bozi", spawnTop = new Color(0.08f, 0.08f, 0.08f) });
		steps.Add(new Step { kind = Kind.Talk, speaker = "Bozi", lines = new[]
		{
			new Line("Bozi", "Ozali nani yo? Kende!", "T'es qui toi? Dégage!", "Who are you? Get lost!"),
			new Line("You", "Zongisa biloko ya Mama Nzola.", "Rends les affaires de Mama Nzola.", "Give back Mama Nzola's things."),
			new Line("Bozi", "Bana! Bobeta ye!", "Les gars! Frappez-le!", "Boys! Beat him!"),
		}});
		steps.Add(new Step { kind = Kind.Beat, enemies = 4, boss = "Bozi", objective = "Beat <b>Bozi</b> and his boys" });
		steps.Add(new Step { kind = Kind.LosePolice, objective = "The police are coming! <b>Lose the police</b>" });
		steps.Add(new Step { kind = Kind.Talk, speaker = "Kasongo", lines = new[]
		{
			new Line("Ya Kasongo", "Bozi akozonga lisusu te. Ozali mobali ya solo!", "Bozi ne reviendra plus. Tu es un vrai homme!", "Bozi won't come back again. You are a real man!"),
			new Line("Ya Kasongo", "Mama Nzola apesi yo mbongo. Kin ebandi koyeba yo.", "Mama Nzola te donne de l'argent. Kin commence à te connaître.", "Mama Nzola gives you money. Kin is starting to know you."),
		}});
		steps.Add(new Step { kind = Kind.End });
	}

	// Mission 3: the sapeurs' contest. Ya Kasongo's famous suit is stolen from the tailor: get it back in time for the show.
	void BuildMission3()
	{
		string meet = "Marché Somba Zigida", tailor = "Marché des Valeurs", show = "Place du Soldat Congolais";
		steps.Add(new Step { kind = Kind.GoTo, place = meet, objective = "Meet <b>Ya Kasongo</b> at the <b>Somba Zigida market</b>" });
		steps.Add(new Step { kind = Kind.Talk, speaker = "Kasongo", lines = new[]
		{
			new Line("Ya Kasongo", "Lelo ezali concours ya ba sapeurs! Costume na ngai ezali epai ya Papa Mpiana, tailleur.", "Aujourd'hui c'est le concours des sapeurs! Mon costume est chez Papa Mpiana, le tailleur.", "Today is the sapeurs' contest! My suit is at Papa Mpiana's, the tailor."),
			new Line("You", "Tokende, Ya Kasongo!", "Allons-y, Ya Kasongo!", "Let's go, Ya Kasongo!"),
		}});
		steps.Add(new Step { kind = Kind.Drive, place = tailor, objective = "Drive <b>Ya Kasongo</b> to the tailor at the <b>Marché des Valeurs</b>",
			spawn = "Mpiana", spawnLabel = "Papa Mpiana", spawnTop = new Color(0.95f, 0.95f, 0.92f), spawnLegs = new Color(0.1f, 0.1f, 0.12f) });
		steps.Add(new Step { kind = Kind.Talk, speaker = "Mpiana", lines = new[]
		{
			new Line("Papa Mpiana", "Kasongo... moyibi ayibi costume na yo! Akimi na motuka ya motane.", "Kasongo... un voleur a pris ton costume! Il s'est enfui dans une voiture rouge.", "Kasongo... a thief took your suit! He ran off in a red car."),
			new Line("Ya Kasongo", "Mwana, landa ye noki!", "Petit, suis-le vite!", "Kid, follow him, fast!"),
		}});
		steps.Add(new Step { kind = Kind.Chase, objective = "<b>Catch the thief's car</b> (the dark red one)",
			spawn = "Thief", spawnLabel = "Moyibi", spawnTop = new Color(0.25f, 0.2f, 0.15f) });
		steps.Add(new Step { kind = Kind.Talk, speaker = "Thief", lines = new[]
		{
			new Line("Moyibi", "Bolimbisa! Bozi nde atindaki ngai!", "Pardon! C'est Bozi qui m'a envoyé!", "Sorry! It was Bozi who sent me!"),
			new Line("You", "Pesa costume ya Ya Kasongo.", "Rends le costume de Ya Kasongo.", "Give back Ya Kasongo's suit."),
			new Line("Moyibi", "Baninga! Bobeta ye!", "Les amis! Frappez-le!", "Friends! Beat him!"),
		}});
		steps.Add(new Step { kind = Kind.Beat, enemies = 3, boss = "Thief", objective = "Beat the <b>thief</b> and his friends, get the suit back" });
		steps.Add(new Step { kind = Kind.Drive, place = show, objective = "The show starts soon! Drive <b>Ya Kasongo</b> to <b>" + show + "</b>" });
		steps.Add(new Step { kind = Kind.Talk, speaker = "Kasongo", lines = new[]
		{
			new Line("Ya Kasongo", "Tala ngai! Sapeur ya solo azongi!", "Regarde-moi! Le vrai sapeur est de retour!", "Look at me! The real sapeur is back!"),
			new Line("Ya Kasongo", "Matondo mwana. Kin mobimba eyebi kombo na yo sikoyo.", "Merci petit. Tout Kin connaît ton nom maintenant.", "Thank you, kid. All of Kin knows your name now."),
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
			Transform t = Who(s.speaker);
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
			if (s.boss != null && enemies.Count > 0)
			{
				// the one who talked is now fighting you (the strongest)
				Transform b;
				if (cast.TryGetValue(s.boss, out b) && b != null) { enemies[0].position = b.position; Destroy(b.gameObject); cast.Remove(s.boss); }
				enemies[0].name = s.boss;
				life.MakeBoss(enemies[0]);
			}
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
						if (s.spawn != null)
							cast[s.spawn] = MakePerson(s.spawnLabel, play.player.transform.position + play.player.transform.forward * 2f - new Vector3(3f, 0, 3f), s.spawnTop, s.spawnLegs);
					}
					Next();
				}
				break;
			}
			case Kind.Talk:
				lineTimer += Time.deltaTime;
				FaceSpeaker(s);
				if (lineTimer > 4.5f || (!GombeMenu.IsOpenNow && Input.GetKeyDown(KeyCode.Space))) { line++; lineTimer = 0f; if (line >= s.lines.Length) EndTalk(); else ShowLine(); }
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
					if (s.spawn != null) cast[s.spawn] = MakePerson(s.spawnLabel, runner.position - runner.right * 2.2f - new Vector3(3f, 0, 3f), s.spawnTop, s.spawnLegs);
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
		ApplySubtitleSetting();
		LastSubtitle = l.lingala;
		// Version 18: the line is said out loud when it has a recording (Resources/Voices/<line>.wav, the same names as
		// Tools > Tosakana > Record Voices); lines with no recording yet are listed in story_lines_to_record.txt in the game's data folder (DevFiles)
		Lingala.Line spoken = new Lingala.Line(l.lingala, l.english);
		Transform talker = l.who == "You" ? play.player.transform : TalkerOf(s, l);
		if (talker != null && Voice.SayAs(talker.gameObject, spoken, l.who) == null) NoteMissing(l);
		if (StepIndex + 1 < steps.Count && steps[StepIndex + 1].kind == Kind.LosePolice) { }
	}

	static readonly HashSet<string> missingNoted = new HashSet<string>();
	static void NoteMissing(Line l)
	{
		string key = new Lingala.Line(l.lingala, l.english).Key;
		if (!missingNoted.Add(key)) return;
		try
		{
			// (V20p: writing to Downloads made macOS ask for permission and the game froze until someone answered:
			//  a game writes only to its own data folder, or to the folder a test names)
			string dir = DevFiles.Folder();
			System.IO.Directory.CreateDirectory(dir);
			System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "story_lines_to_record.txt"), key + ".wav\t" + l.who + "\t" + l.lingala + "\t" + l.english + "\n");
		}
		catch (System.Exception) { }
	}

	// The cutscene (Version 17): black cinema bars, a wide two-shot to open, then over-the-shoulder shots that cut
	// between the two as they talk (always from the same side, like a film), a slow push-in on each line. The one
	// talking moves their mouth; both turn to face each other.
	GameObject bars;
	int shotLine = -1; float savedFov = -1f;

	void Letterbox(bool on)
	{
		if (bars == null && on)
		{
			bars = new GameObject("Cinema Bars");
			Canvas c = bars.AddComponent<Canvas>();
			c.renderMode = RenderMode.ScreenSpaceOverlay;
			c.sortingOrder = -5;   // under the subtitles
			for (int i = 0; i < 2; i++)
			{
				GameObject g = new GameObject(i == 0 ? "Top" : "Bottom");
				g.transform.SetParent(bars.transform, false);
				Image im = g.AddComponent<Image>();
				im.color = Color.black;
				RectTransform r = im.rectTransform;
				r.anchorMin = new Vector2(0, i == 0 ? 0.9f : 0f); r.anchorMax = new Vector2(1, i == 0 ? 1f : 0.1f);
				r.offsetMin = r.offsetMax = Vector2.zero;
			}
		}
		if (bars != null) bars.SetActive(on);
		Camera cam = Camera.main;
		if (cam != null)
		{
			if (on && savedFov < 0f) { savedFov = cam.fieldOfView; cam.fieldOfView = 34f; }
			if (!on && savedFov > 0f) { cam.fieldOfView = savedFov; savedFov = -1f; }
		}
		if (!on) shotLine = -1;
	}

	static void Talking(Transform t, bool on)
	{
		MetaHumanMotion m = MetaHumanCast.Of(t);
		if (m != null) m.talking = on;
	}

	void FaceSpeaker(Step s)
	{
		Line now = s.lines[Mathf.Min(line, s.lines.Length - 1)];
		Transform other = now.who == "You" ? Who(s.speaker) : TalkerOf(s, now);
		if (other == null) return;
		Transform me = play.player.transform;
		bool youTalk = s.lines[Mathf.Min(line, s.lines.Length - 1)].who == "You";
		if (kasongo != null && kasongo != other) Talking(kasongo, false);
		foreach (KeyValuePair<string, Transform> c in cast) if (c.Value != null && c.Value != other) Talking(c.Value, false);
		Talking(me, youTalk); Talking(other, !youTalk);
		Letterbox(true);
		// the two face each other
		Vector3 axis = other.position - me.position; axis.y = 0;
		if (axis.sqrMagnitude < 0.01f) axis = me.forward;
		axis.Normalize();
		other.rotation = Quaternion.Slerp(other.rotation, Quaternion.LookRotation(-axis), 1f - Mathf.Exp(-6f * Time.deltaTime));
		me.rotation = Quaternion.Slerp(me.rotation, Quaternion.LookRotation(axis), 1f - Mathf.Exp(-6f * Time.deltaTime));
		Vector3 side = Vector3.Cross(Vector3.up, axis);   // the camera always stays on this side of the two (no jump over the line)
		float push = Mathf.Clamp01(lineTimer / 4.5f);
		Vector3 pos, look;
		if (line == 0 && lineTimer < 1.6f)
		{
			// opening: a wide shot of both, from the side
			Vector3 mid = (me.position + other.position) * 0.5f;
			pos = mid + side * (3.4f - push * 0.6f) + Vector3.up * 1.6f - axis * 0.4f;
			look = mid + Vector3.up * 1.4f;
		}
		else
		{
			Transform talker = youTalk ? me : other, listener = youTalk ? other : me;
			Vector3 toTalker = (talker.position - listener.position); toTalker.y = 0; toTalker.Normalize();
			pos = listener.position - toTalker * (1.55f - 0.3f * push) + side * 0.62f + Vector3.up * 1.72f;
			look = talker.position + Vector3.up * 1.52f + side * 0.1f;
		}
		Transform cam = Camera.main.transform;
		bool cut = shotLine != line || (line == 0 && lineTimer >= 1.6f && lineTimer - Time.deltaTime < 1.6f);
		shotLine = line;
		Quaternion want = Quaternion.LookRotation(look - pos);
		if (cut) cam.SetPositionAndRotation(pos, want);
		else
		{
			float k = 1f - Mathf.Exp(-5f * Time.deltaTime);
			cam.SetPositionAndRotation(Vector3.Lerp(cam.position, pos, k), Quaternion.Slerp(cam.rotation, want, k));
		}
	}

	void EndTalk()
	{
		Step st = steps[StepIndex];
		Talking(play.player.transform, false); Talking(kasongo, false);
		foreach (KeyValuePair<string, Transform> c in cast) if (c.Value != null) Talking(c.Value, false);
		Letterbox(false);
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
		Letterbox(false);
		play.cameraOverride = false;
		game.HideTarget();
		game.Paused = false;
		if (kasongo != null) Destroy(kasongo.gameObject);
		foreach (Transform t in cast.Values) if (t != null) Destroy(t.gameObject);
		cast.Clear();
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
