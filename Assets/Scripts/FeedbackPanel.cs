using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

// Version 20 (public alpha): players report a bug, suggest a feature or rate the game, from F1 (or the pause menu).
// The game adds what helps us fix things: version, computer, graphics level, FPS, the street and commune in the game.
// No name, e-mail or real-world location unless the player types it. Saved as a small file in the player's game folder
// (Application.persistentDataPath/Feedback), shown on screen so testers can send it. Online sending only after approval.
public class FeedbackPanel : MonoBehaviour
{
	public static FeedbackPanel Instance { get; private set; }
	public bool IsOpen { get; private set; }
	public static string Folder { get { return Path.Combine(Application.persistentDataPath, "Feedback"); } }

	static readonly string[] Kinds = { "Bug", "Idea", "Rating" };
	static readonly string[] KindLabels = { "Report a bug  ·  Signaler un bug", "Suggest a feature  ·  Proposer une idée", "Rate the game  ·  Noter le jeu" };
	int kind, stars;
	GameObject panel;
	InputField box;
	Toggle shotToggle;
	Text kindText, starText, status;
	Image[] kindButtons = new Image[3];
	float timeBefore = 1f;
	CursorLockMode lockBefore;
	bool cursorBefore;
	byte[] shot;
	float fps = 60f;
	static readonly Color Gold = new Color(1f, 0.8f, 0.25f);

	public static void Ensure() { if (Instance == null) new GameObject("Feedback").AddComponent<FeedbackPanel>(); }

	void Awake() { if (Instance != null && Instance != this) { Destroy(gameObject); return; } Instance = this; DontDestroyOnLoad(gameObject); }

	void Update()
	{
		if (Time.unscaledDeltaTime > 0f) fps = Mathf.Lerp(fps, 1f / Time.unscaledDeltaTime, 0.05f);
		if (Input.GetKeyDown(KeyCode.F1)) { if (IsOpen) Close(); else StartCoroutine(OpenWithShot()); }
		if (IsOpen && Input.GetKeyDown(KeyCode.Escape)) Close();
	}

	public void OpenFromMenu() { StartCoroutine(OpenWithShot()); }

	System.Collections.IEnumerator OpenWithShot()
	{
		yield return new WaitForEndOfFrame();   // the picture of the game, before the panel covers it
		Texture2D t = ScreenCapture.CaptureScreenshotAsTexture();
		if (t != null) { shot = t.EncodeToJPG(70); Destroy(t); }
		Open();
	}

	public void Open()
	{
		if (IsOpen) return;
		if (panel == null) Build();
		IsOpen = true; panel.SetActive(true);
		timeBefore = Time.timeScale; Time.timeScale = 0f;
		lockBefore = Cursor.lockState; cursorBefore = Cursor.visible; Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
		status.text = ""; box.text = ""; stars = 0; Pick(kind); ShowStars();
		box.ActivateInputField();
	}

	public void Close()
	{
		if (!IsOpen) return;
		IsOpen = false; panel.SetActive(false);
		Time.timeScale = timeBefore; Cursor.lockState = lockBefore; Cursor.visible = cursorBefore;
	}

	// what the game knows about where and how the player is playing (nothing personal)
	public string Context()
	{
		StringBuilder s = new StringBuilder();
		Camera cam = Camera.main;
		string street = "", commune = "";
		Vector3 real = Vector3.zero;
		if (cam != null)
		{
			real = cam.transform.position + FloatingOrigin.WorldOffset;
			KinshasaWorld w = KinshasaWorld.Instance;
			WorldLabels l = w != null ? w.GetComponent<WorldLabels>() : null;
			if (l != null) { street = l.Street; commune = l.Commune; }
		}
		Add(s, "game_version", Application.version + " (" + Application.unityVersion + ")");
		Add(s, "scene", UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
		Add(s, "os", SystemInfo.operatingSystem);
		Add(s, "cpu", SystemInfo.processorType + ", " + SystemInfo.processorCount + " threads");
		Add(s, "memory_mb", SystemInfo.systemMemorySize.ToString(CultureInfo.InvariantCulture));
		Add(s, "gpu", SystemInfo.graphicsDeviceName + " (" + SystemInfo.graphicsMemorySize + " MB)");
		Add(s, "screen", Screen.width + "x" + Screen.height + (Screen.fullScreen ? " full screen" : " window"));
		Add(s, "graphics_level", QualitySettings.names[QualitySettings.GetQualityLevel()]);
		Add(s, "fps", fps.ToString("0", CultureInfo.InvariantCulture));
		Add(s, "street", street); Add(s, "commune", commune);
		Add(s, "game_position", string.Format(CultureInfo.InvariantCulture, "{0:0},{1:0},{2:0}", real.x, real.y, real.z));
		Add(s, "play_minutes", (Time.realtimeSinceStartup / 60f).ToString("0", CultureInfo.InvariantCulture));
		Add(s, "subtitles", GameSettings.Subtitles.ToString(CultureInfo.InvariantCulture));
		return s.ToString();
	}

	static void Add(StringBuilder s, string k, string v) { s.Append(k).Append(": ").Append((v ?? "").Replace("\n", " ")).Append('\n'); }

	// writes the report; returns its path (also used by the automated test)
	public string Save(string kindName, int rating, string text, bool withShot)
	{
		Directory.CreateDirectory(Folder);
		string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
		string path = Path.Combine(Folder, "tosakana_" + kindName.ToLowerInvariant() + "_" + stamp + ".txt");
		StringBuilder s = new StringBuilder();
		s.Append("TOSAKANA feedback\n");
		Add(s, "type", kindName);
		if (rating > 0) Add(s, "stars", rating + " / 5");
		Add(s, "time", DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
		s.Append(Context());
		s.Append("---\n").Append(text ?? "").Append('\n');
		File.WriteAllText(path, s.ToString(), Encoding.UTF8);
		if (withShot && shot != null) File.WriteAllBytes(Path.ChangeExtension(path, ".jpg"), shot);
		return path;
	}

	void Send()
	{
		if (kind == 2 && stars == 0) { status.text = "Choose 1 to 5 stars  ·  Choisis 1 à 5 étoiles"; return; }
		if (kind != 2 && box.text.Trim().Length < 3) { status.text = "Write a few words  ·  Écris quelques mots"; return; }
		string p = Save(Kinds[kind], stars, box.text, shotToggle.isOn);
		Debug.Log("TOSAKANA-FEEDBACK saved " + p);
		status.text = "Saved, thank you! Matondo!  ·  " + p;
		box.text = ""; stars = 0; ShowStars();
	}

	void Pick(int k)
	{
		kind = k;
		for (int i = 0; i < 3; i++) kindButtons[i].color = i == k ? new Color(1f, 0.8f, 0.25f, 0.45f) : new Color(1, 1, 1, 0.14f);
		kindText.text = KindLabels[k];
		starText.transform.parent.gameObject.SetActive(k == 2);
	}

	void ShowStars() { starText.text = new string('★', stars) + new string('☆', 5 - stars); }

	void Build()
	{
		Canvas c = new GameObject("Feedback Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
		c.transform.SetParent(transform, false);
		c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 500;
		CanvasScaler sc = c.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
		if (UnityEngine.EventSystems.EventSystem.current == null)
			new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.EventSystems.StandaloneInputModule)).transform.SetParent(transform, false);
		panel = Box(c.transform, "Shade", Vector2.zero, new Vector2(4000, 3000), new Color(0.02f, 0.02f, 0.04f, 0.75f)).gameObject;
		Transform page = Box(panel.transform, "Page", Vector2.zero, new Vector2(1000, 760), new Color(0.07f, 0.07f, 0.1f, 0.97f)).transform;
		Label(page, "FEEDBACK  ·  AVIS", new Vector2(0, 330), new Vector2(900, 70), 46, Gold);
		for (int i = 0; i < 3; i++) { int k = i; kindButtons[i] = Press(page, Kinds[i], new Vector2(-300 + i * 300, 250), new Vector2(260, 60), () => Pick(k)); }
		kindText = Label(page, "", new Vector2(0, 190), new Vector2(900, 40), 24, Color.white);
		Image starRow = Box(page, "Stars", new Vector2(0, 130), new Vector2(520, 70), new Color(0, 0, 0, 0));
		starText = Label(starRow.transform, "", Vector2.zero, new Vector2(520, 70), 54, Gold);
		for (int i = 0; i < 5; i++) { int n = i + 1; Image hit = Box(starRow.transform, "Star " + n, new Vector2(-208 + i * 104, 0), new Vector2(100, 70), new Color(0, 0, 0, 0.01f)); hit.gameObject.AddComponent<Button>().onClick.AddListener(() => { stars = n; ShowStars(); }); }
		// the text box
		Image back = Box(page, "Text Box", new Vector2(0, -40), new Vector2(880, 240), new Color(1, 1, 1, 0.92f));
		Text t = Label(back.transform, "", Vector2.zero, new Vector2(850, 220), 26, Color.black); t.alignment = TextAnchor.UpperLeft; t.supportRichText = false; t.raycastTarget = true;
		Text hint = Label(back.transform, "What happened? What would you like? (Lingala, français, English)", Vector2.zero, new Vector2(850, 220), 26, new Color(0, 0, 0, 0.4f)); hint.alignment = TextAnchor.UpperLeft;
		box = back.gameObject.AddComponent<InputField>(); box.textComponent = t; box.placeholder = hint; box.lineType = InputField.LineType.MultiLineNewline; box.characterLimit = 2000;
		// the screenshot choice
		Image tb = Box(page, "Screenshot", new Vector2(-300, -200), new Vector2(40, 40), new Color(1, 1, 1, 0.9f));
		Image check = Box(tb.transform, "Check", Vector2.zero, new Vector2(26, 26), new Color(0.15f, 0.6f, 0.25f));
		shotToggle = tb.gameObject.AddComponent<Toggle>(); shotToggle.graphic = check; shotToggle.isOn = true;
		Label(page, "Add a screenshot of the game  ·  Joindre une capture", new Vector2(40, -200), new Vector2(620, 40), 22, Color.white).alignment = TextAnchor.MiddleLeft;
		Press(page, "Save  ·  Enregistrer", new Vector2(-170, -280), new Vector2(320, 64), Send);
		Press(page, "Close  ·  Fermer", new Vector2(170, -280), new Vector2(320, 64), Close);
		status = Label(page, "", new Vector2(0, -345), new Vector2(960, 36), 18, new Color(1, 1, 1, 0.75f));
		Label(page, "Nothing personal is sent. The file stays on your computer: " + Folder, new Vector2(0, -375), new Vector2(960, 30), 16, new Color(1, 1, 1, 0.5f));
		panel.SetActive(false);
	}

	internal static Image Box(Transform parent, string name, Vector2 at, Vector2 size, Color color)
	{
		RectTransform rt = (RectTransform)new GameObject(name, typeof(RectTransform), typeof(Image)).transform;
		rt.SetParent(parent, false); rt.anchoredPosition = at; rt.sizeDelta = size;
		Image im = rt.GetComponent<Image>(); im.color = color; return im;
	}

	internal static Text Label(Transform parent, string text, Vector2 at, Vector2 size, int font, Color color)
	{
		RectTransform rt = (RectTransform)new GameObject("Text", typeof(RectTransform), typeof(Text)).transform;
		rt.SetParent(parent, false); rt.anchoredPosition = at; rt.sizeDelta = size;
		Text t = rt.GetComponent<Text>();
		t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
		t.text = text; t.fontSize = font; t.alignment = TextAnchor.MiddleCenter; t.color = color; t.raycastTarget = false;
		return t;
	}

	internal static Image Press(Transform parent, string text, Vector2 at, Vector2 size, UnityEngine.Events.UnityAction action)
	{
		Image im = Box(parent, "Button " + text, at, size, new Color(1, 1, 1, 0.16f));
		im.gameObject.AddComponent<Button>().onClick.AddListener(action);
		Label(im.transform, text, Vector2.zero, size, 24, Color.white);
		return im;
	}
}
