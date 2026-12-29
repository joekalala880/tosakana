using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Version 19b: the pause menu of Gombe and the open world (Esc). The older PauseMenu lives only in the Main scene, so here
// nobody could change the subtitles and the saved settings were never read. Same settings (GameSettings), kept for next time.
// Mouse, or arrow keys + Enter. GombeGame adds it, so the scene does not have to be built again.
public class GombeMenu : MonoBehaviour
{
	public static GombeMenu Instance { get; private set; }
	public static bool IsOpenNow { get { return Instance != null && Instance.IsOpen; } }
	public bool IsOpen { get; private set; }

	public static readonly string[] Rows = { "Subtitles", "Music (radio)", "Effects", "Voices", "Mouse speed", "Invert mouse Y", "Graphics", "You play as" };   // (V20: Joel or Nzola; before, only the old city had a screen for it)
	public const int SubtitleRow = 0, PersonRow = 7;
	static bool Seated { get { return BenchmarkPlay.Instance != null && BenchmarkPlay.Instance.InCar; } }
	Text[] values;
	Image[] rowBacks;
	GameObject panel;
	int selected;
	float timeBefore = 1f;
	CursorLockMode lockBefore;

	static readonly Color Gold = new Color(1f, 0.8f, 0.25f), RowColor = new Color(1, 1, 1, 0.07f), Picked = new Color(1f, 0.8f, 0.25f, 0.28f);

	void Awake()
	{
		Instance = this;
		GameSettings.Load();   // V20: with the graphics level (chosen for this computer on the first start)
	}

	void OnDestroy()
	{
		if (IsOpen) { Time.timeScale = timeBefore; AudioListener.pause = false; }
		if (Instance == this) Instance = null;
	}

	void Update()
	{
		if (FeedbackPanel.Instance != null && FeedbackPanel.Instance.IsOpen) return;   // (its own Esc closes it)
		if (CreditsPanel.Instance != null && CreditsPanel.Instance.IsOpen) return;
		if (Input.GetKeyDown(KeyCode.Escape) && !BigMap.AppSwitchKeys()) { if (IsOpen) Close(); else Open(); return; }
		if (!IsOpen) return;
		if (Input.GetKeyDown(KeyCode.DownArrow)) Select(selected + 1);
		if (Input.GetKeyDown(KeyCode.UpArrow)) Select(selected - 1);
		if (selected < Rows.Length)
		{
			if (Input.GetKeyDown(KeyCode.LeftArrow)) Change(selected, -1);
			if (Input.GetKeyDown(KeyCode.RightArrow)) Change(selected, +1);
		}
		else if (Input.GetKeyDown(KeyCode.Return)) Close();
	}

	public void Open()
	{
		if (IsOpen || Time.timeScale == 0f) return;   // (something else has already stopped the game)
		if (panel == null) Build();
		IsOpen = true;
		timeBefore = Time.timeScale;
		Time.timeScale = 0f;
		AudioListener.pause = true;
		lockBefore = Cursor.lockState;
		Cursor.lockState = CursorLockMode.None;
		Cursor.visible = true;
		panel.SetActive(true);
		Select(0);
		Refresh();
	}

	public void Close()
	{
		if (!IsOpen) return;
		IsOpen = false;
		GameSettings.Save(false);
		panel.SetActive(false);
		Time.timeScale = timeBefore;
		AudioListener.pause = false;
		Cursor.lockState = lockBefore;
		Cursor.visible = lockBefore != CursorLockMode.Locked;
	}

	public string ValueText(int row) { return values != null ? values[row].text : ""; }

	static float Step(float v, float d, float min, float max) { return Mathf.Clamp(Mathf.Round((v + d) * 10f) / 10f, min, max); }

	public void Change(int row, int dir)
	{
		switch (row)
		{
			case 0: int n = GameSettings.SubtitleNames.Length; GameSettings.Subtitles = (GameSettings.Subtitles + dir + n) % n; break;
			case 1: GameSettings.Music = Step(GameSettings.Music, dir * 0.1f, 0f, 1f); break;
			case 2: GameSettings.Effects = Step(GameSettings.Effects, dir * 0.1f, 0f, 1f); break;
			case 3: GameSettings.Voices = Step(GameSettings.Voices, dir * 0.1f, 0f, 1f); break;
			case 4: GameSettings.Mouse = Step(GameSettings.Mouse, dir * 0.1f, 0.3f, 2.5f); break;
			case 5: GameSettings.InvertY = !GameSettings.InvertY; break;
			case 6: GameSettings.Quality = Mathf.Clamp((GameSettings.Quality < 0 ? 2 : GameSettings.Quality) + dir, 0, GameSettings.QualityNames.Length - 1); GameSettings.ApplyQuality(); break;   // V20
			case PersonRow: if (!Seated) { Appearance.Load(); LookChoice look = Appearance.Current; look.woman = !look.woman; Appearance.Set(look); } break;
		}
		if (GombeStory.Instance != null) GombeStory.Instance.ApplySubtitleSetting();   // a line on the screen changes at once
		Refresh();
	}

	void Refresh()
	{
		if (values == null) return;
		values[0].text = GameSettings.SubtitleNames[GameSettings.Subtitles];
		values[1].text = Mathf.RoundToInt(GameSettings.Music * 100) + "%";
		values[2].text = Mathf.RoundToInt(GameSettings.Effects * 100) + "%";
		values[3].text = Mathf.RoundToInt(GameSettings.Voices * 100) + "%";
		values[4].text = GameSettings.Mouse.ToString("0.0") + "x";
		values[5].text = GameSettings.InvertY ? "On" : "Off";
		values[6].text = GameSettings.Quality < 0 ? "High" : GameSettings.QualityNames[GameSettings.Quality];
		Appearance.Load(); values[PersonRow].text = (Appearance.Current.woman ? "Nzola" : "Joel") + (Seated ? " (on foot)" : "");
	}

	void Select(int i)
	{
		selected = (i + rowBacks.Length) % rowBacks.Length;
		for (int k = 0; k < rowBacks.Length; k++) rowBacks[k].color = k == selected ? Picked : RowColor;
	}

	// ---------- The page ----------
	void Build()
	{
		if (FindObjectOfType<EventSystem>() == null) new GameObject("Event System", typeof(EventSystem), typeof(StandaloneInputModule));
		GameObject root = new GameObject("Gombe Menu", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
		root.transform.SetParent(transform, false);
		Canvas canvas = root.GetComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = 100;
		CanvasScaler scaler = root.GetComponent<CanvasScaler>();
		scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		scaler.referenceResolution = new Vector2(1920, 1080);
		scaler.matchWidthOrHeight = 0.5f;
		panel = Box(root.transform, "Shade", Vector2.zero, new Vector2(4000, 3000), new Color(0.02f, 0.02f, 0.04f, 0.7f)).gameObject;
		Transform page = Box(panel.transform, "Page", Vector2.zero, new Vector2(900, 800), new Color(0.07f, 0.07f, 0.1f, 0.96f)).transform;
		Label(page, "PAUSE", new Vector2(0, 330), new Vector2(800, 80), 56, TextAnchor.MiddleCenter, Gold);
		values = new Text[Rows.Length];
		rowBacks = new Image[Rows.Length + 1];
		for (int i = 0; i < Rows.Length; i++)
		{
			int row = i;
			rowBacks[i] = Box(page, "Row " + Rows[i], new Vector2(0, 238 - i * 63), new Vector2(800, 57), RowColor);
			Transform r = rowBacks[i].transform;
			Label(r, Rows[i], new Vector2(-180, 0), new Vector2(400, 60), 30, TextAnchor.MiddleLeft, Color.white);
			values[i] = Label(r, "", new Vector2(220, 0), new Vector2(210, 60), 30, TextAnchor.MiddleCenter, Gold);
			Press(r, "<", new Vector2(80, 0), new Vector2(60, 54), () => { Select(row); Change(row, -1); });
			Press(r, ">", new Vector2(360, 0), new Vector2(60, 54), () => { Select(row); Change(row, +1); });
		}
		rowBacks[Rows.Length] = Press(page, "Resume", new Vector2(-270, -290), new Vector2(250, 72), Close);
		Press(page, "Feedback (F1)", new Vector2(0, -290), new Vector2(250, 72), () => { Close(); if (FeedbackPanel.Instance != null) FeedbackPanel.Instance.OpenFromMenu(); });
		Press(page, "Credits", new Vector2(270, -290), new Vector2(250, 72), () => { Close(); CreditsPanel.Show(); });
		Label(page, "Esc = back to the game   ·   arrow keys also work", new Vector2(0, -360), new Vector2(800, 40), 20, TextAnchor.MiddleCenter, new Color(1, 1, 1, 0.6f));
	}

	static Image Box(Transform parent, string name, Vector2 at, Vector2 size, Color color)
	{
		RectTransform rt = (RectTransform)new GameObject(name, typeof(RectTransform), typeof(Image)).transform;
		rt.SetParent(parent, false);
		rt.anchoredPosition = at;
		rt.sizeDelta = size;
		Image im = rt.GetComponent<Image>();
		im.color = color;
		return im;
	}

	static Text Label(Transform parent, string text, Vector2 at, Vector2 size, int font, TextAnchor anchor, Color color)
	{
		RectTransform rt = (RectTransform)new GameObject("Text", typeof(RectTransform), typeof(Text)).transform;
		rt.SetParent(parent, false);
		rt.anchoredPosition = at;
		rt.sizeDelta = size;
		Text t = rt.GetComponent<Text>();
		t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
		t.text = text; t.fontSize = font; t.alignment = anchor; t.color = color; t.raycastTarget = false;
		return t;
	}

	static Image Press(Transform parent, string text, Vector2 at, Vector2 size, UnityEngine.Events.UnityAction action)
	{
		Image im = Box(parent, "Button " + text, at, size, new Color(1, 1, 1, 0.16f));
		Button b = im.gameObject.AddComponent<Button>();
		b.navigation = new Navigation { mode = Navigation.Mode.None };   // (the arrow keys are handled above)
		b.onClick.AddListener(action);
		Label(im.transform, text, Vector2.zero, size, 30, TextAnchor.MiddleCenter, Color.white);
		return im;
	}
}
