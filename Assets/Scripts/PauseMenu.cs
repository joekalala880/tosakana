using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Version 15: Esc = the pause menu. Resume, Save, Load, Settings, Stats, Back to the title.
// The game also saves by itself (Autosave) every few minutes and after each mission.
public class PauseMenu : MonoBehaviour
{
	public static PauseMenu Instance { get; private set; }
	public static bool IsOpenNow { get { return Instance != null && Instance.IsOpen; } }
	public static int EscUsedFrame = -1;   // the map or the city view closed with Esc this frame: don't open the menu

	[Header("Pages")]
	public GameObject panel;
	public GameObject mainPage, slotsPage, settingsPage, statsPage;
	[Header("Main page")]
	public Button resumeButton, saveButton, loadButton, settingsButton, statsButton, titleButton;
	public Text rankText;
	[Header("Save / load page")]
	public Text slotsTitle;
	public Button[] slotButtons;      // 0 = autosave, 1-3
	public Text[] slotTexts;
	public Button slotsBack;
	[Header("Settings page")]
	public Text[] settingValues;      // music, effects, voices, mouse, invert, quality
	public Button[] settingMinus, settingPlus;
	public Button settingsBack;
	[Header("Stats page")]
	public Text statsText;
	public Button statsBack;
	[Header("In the game")]
	public Text toast;                // "Saved" in the corner
	public float autosaveMinutes = 3f;

	public bool IsOpen { get; private set; }
	public bool SavingMode { get; private set; }
	public string Page { get; private set; } = "";

	float toastTimer;
	float autosaveTimer;
	CursorLockMode lockBefore;

	void Awake()
	{
		Instance = this;
		GameSettings.Load();
		if (panel != null) panel.SetActive(false);
	}

	void Start()
	{
		AddSubtitleRow();
		resumeButton.onClick.AddListener(Close);
		saveButton.onClick.AddListener(() => ShowSlots(true));
		loadButton.onClick.AddListener(() => ShowSlots(false));
		settingsButton.onClick.AddListener(() => Show("settings"));
		statsButton.onClick.AddListener(() => Show("stats"));
		titleButton.onClick.AddListener(BackToTitle);
		for (int i = 0; i < slotButtons.Length; i++) { int s = i; slotButtons[i].onClick.AddListener(() => PickSlot(s)); }
		slotsBack.onClick.AddListener(() => Show("main"));
		settingsBack.onClick.AddListener(() => { GameSettings.Save(); Show("main"); });
		statsBack.onClick.AddListener(() => Show("main"));
		for (int i = 0; i < settingMinus.Length; i++) { int k = i; settingMinus[i].onClick.AddListener(() => ChangeSetting(k, -1)); }
		for (int i = 0; i < settingPlus.Length; i++) { int k = i; settingPlus[i].onClick.AddListener(() => ChangeSetting(k, +1)); }
	}

	void Update()
	{
		TosakanaGame game = TosakanaGame.Instance;
		if (toast != null)
		{
			toastTimer -= Time.unscaledDeltaTime;
			toast.color = new Color(1f, 1f, 1f, Mathf.Clamp01(toastTimer));
		}
		if (game == null || !game.IsPlaying) return;

		// Autosave every few minutes of play
		if (!IsOpen)
		{
			autosaveTimer += Time.deltaTime;
			if (autosaveTimer > autosaveMinutes * 60f) AutoSave();
		}

		if (!Input.GetKeyDown(KeyCode.Escape) || EscUsedFrame == Time.frameCount || BigMap.AppSwitchKeys()) return;
		if ((BigMap.Instance != null && BigMap.Instance.IsOpen) || CityView.IsOpenNow) return;
		if (!IsOpen) Open();
		else if (Page != "main") Show("main");
		else Close();
	}

	public void Open()
	{
		if (IsOpen) return;
		IsOpen = true;
		panel.SetActive(true);
		Time.timeScale = 0f;
		AudioListener.pause = true;
		lockBefore = Cursor.lockState;
		Cursor.lockState = CursorLockMode.None;
		Cursor.visible = true;
		Show("main");
	}

	public void Close()
	{
		if (!IsOpen) return;
		IsOpen = false;
		panel.SetActive(false);
		Time.timeScale = 1f;
		AudioListener.pause = false;
		Cursor.lockState = lockBefore == CursorLockMode.None ? CursorLockMode.Locked : lockBefore;
		Cursor.visible = Cursor.lockState != CursorLockMode.Locked;
		EscUsedFrame = Time.frameCount;
	}

	public void Show(string page)
	{
		Page = page;
		mainPage.SetActive(page == "main");
		slotsPage.SetActive(page == "slots");
		settingsPage.SetActive(page == "settings");
		statsPage.SetActive(page == "stats");
		TosakanaGame game = TosakanaGame.Instance;
		if (page == "main" && rankText != null)
		{
			int earned = GameStats.Now.moneyEarned;
			string next = Respect.Next(earned);
			rankText.text = Respect.Name(earned) + (next != "" ? "\n<size=20>Next: " + next + "</size>" : "\n<size=20>The top of the ladder!</size>");
		}
		if (page == "settings") RefreshSettings();
		if (page == "stats" && statsText != null) statsText.text = GameStats.Now.Describe();
	}

	// ----- Save / Load -----
	public void ShowSlots(bool saving)
	{
		SavingMode = saving;
		Show("slots");
		slotsTitle.text = saving ? "SAVE YOUR GAME" : "LOAD A GAME";
		for (int s = 0; s < slotButtons.Length; s++)
		{
			SaveData d = SaveSystem.Read(s);
			slotTexts[s].text = "<b>" + SaveSystem.SlotName(s) + "</b>\n" + (d != null ? d.Summary() : "<i>empty</i>");
			// You can't save over the autosave yourself, and you can't load an empty slot
			slotButtons[s].interactable = saving ? s != 0 : d != null;
		}
	}

	public void PickSlot(int slot)
	{
		if (SavingMode)
		{
			bool ok = SaveSystem.Save(slot);
			Toast(ok ? "Saved in " + SaveSystem.SlotName(slot) : "Could not save");
			ShowSlots(true);
		}
		else if (SaveSystem.Exists(slot))
		{
			Close();
			SaveSystem.Load(slot);
			Toast("Loaded " + SaveSystem.SlotName(slot));
		}
	}

	public void AutoSave()
	{
		autosaveTimer = 0;
		TosakanaGame game = TosakanaGame.Instance;
		if (game == null || !game.IsPlaying || game.InPlane) return;
		if (PoliceManager.Instance != null && PoliceManager.Instance.Stars > 0) return;   // not while the police are after you
		if (SaveSystem.Save(0)) Toast("Autosave ✓");
	}

	public void Toast(string message)
	{
		if (toast == null) return;
		toast.text = "✓  " + message;
		toastTimer = 2.5f;
	}

	// ----- Settings -----
	public void ChangeSetting(int k, int dir)
	{
		switch (k)
		{
			case 0: GameSettings.Music = Step(GameSettings.Music, dir * 0.1f, 0f, 1f); break;
			case 1: GameSettings.Effects = Step(GameSettings.Effects, dir * 0.1f, 0f, 1f); break;
			case 2: GameSettings.Voices = Step(GameSettings.Voices, dir * 0.1f, 0f, 1f); break;
			case 3: GameSettings.Mouse = Step(GameSettings.Mouse, dir * 0.1f, 0.3f, 2.5f); break;
			case 4: GameSettings.InvertY = !GameSettings.InvertY; break;
			case 6: GameSettings.Subtitles = (GameSettings.Subtitles + dir + GameSettings.SubtitleNames.Length) % GameSettings.SubtitleNames.Length; break;
			case 5:
				int q = GameSettings.Quality < 0 ? 2 : GameSettings.Quality;
				GameSettings.Quality = Mathf.Clamp(q + dir, 0, GameSettings.QualityNames.Length - 1);
				GameSettings.ApplyQuality();
				break;
		}
		RefreshSettings();
	}

	// Version 19: a 7th settings row, "Subtitles", made from the Graphics row (so older menus get it without a rebuild);
	// the rows are packed 80 px apart instead of 90 so the page keeps the same size.
	void AddSubtitleRow()
	{
		if (settingValues == null || settingValues.Length != 6 || settingMinus.Length != 6 || settingPlus.Length != 6) return;
		Transform page = settingValues[5].transform.parent;
		Text name5 = null;
		foreach (Text t in page.GetComponentsInChildren<Text>(true))
			if (t.name == "Setting Name" && Mathf.Abs(((RectTransform)t.transform).anchoredPosition.y - ((RectTransform)settingValues[5].transform).anchoredPosition.y) < 1f) name5 = t;
		if (name5 == null) return;
		RectTransform Copy(Component c) { RectTransform r = (RectTransform)Instantiate(c.gameObject, page).transform; r.anchoredPosition += new Vector2(0, -90f); return r; }
		Text name6 = Copy(name5).GetComponent<Text>(); name6.text = "Subtitles";
		Text value6 = Copy(settingValues[5]).GetComponent<Text>();
		Button minus6 = Copy(settingMinus[5]).GetComponent<Button>(), plus6 = Copy(settingPlus[5]).GetComponent<Button>();
		minus6.onClick.RemoveAllListeners(); plus6.onClick.RemoveAllListeners();
		settingValues = new List<Text>(settingValues) { value6 }.ToArray();
		settingMinus = new List<Button>(settingMinus) { minus6 }.ToArray();
		settingPlus = new List<Button>(settingPlus) { plus6 }.ToArray();
		float top = ((RectTransform)settingValues[0].transform).anchoredPosition.y;
		foreach (Transform c in page)
		{
			RectTransform r = c as RectTransform;
			if (r == null || !(c.name == "Setting Name" || c.name == "Setting Value" || c.name == "Minus" || c.name == "Plus")) continue;
			int row = Mathf.RoundToInt((top - r.anchoredPosition.y) / 90f);
			r.anchoredPosition = new Vector2(r.anchoredPosition.x, top - row * 80f);
		}
	}

	static float Step(float v, float d, float min, float max) { return Mathf.Clamp(Mathf.Round((v + d) * 10f) / 10f, min, max); }

	void RefreshSettings()
	{
		if (settingValues == null || settingValues.Length < 6) return;
		settingValues[0].text = Mathf.RoundToInt(GameSettings.Music * 100) + "%";
		settingValues[1].text = Mathf.RoundToInt(GameSettings.Effects * 100) + "%";
		settingValues[2].text = Mathf.RoundToInt(GameSettings.Voices * 100) + "%";
		settingValues[3].text = GameSettings.Mouse.ToString("0.0") + "×";
		settingValues[4].text = GameSettings.InvertY ? "On" : "Off";
		settingValues[5].text = GameSettings.Quality < 0 ? "Default" : GameSettings.QualityNames[GameSettings.Quality];
		if (settingValues.Length > 6) settingValues[6].text = GameSettings.SubtitleNames[GameSettings.Subtitles];
	}

	public void BackToTitle()
	{
		IsOpen = false;
		Time.timeScale = 1f;
		AudioListener.pause = false;
		SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
	}
}
