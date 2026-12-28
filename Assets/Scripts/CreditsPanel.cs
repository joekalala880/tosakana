using UnityEngine;
using UnityEngine.UI;

// Version 20: who made what, from the pause menu. The map, terrain and land cover licences require these credits inside
// the game. When an outside asset is added to Docs/LICENSES.md it is added here too.
public class CreditsPanel : MonoBehaviour
{
	public static CreditsPanel Instance { get; private set; }
	public bool IsOpen { get; private set; }
	GameObject root;
	float timeBefore = 1f;
	CursorLockMode lockBefore;
	bool cursorBefore;

	public static readonly string[,] Lines =
	{
		{ "Game", "Idea, direction and Lingala: Joel\nCode written with Claude Code (Anthropic)" },
		{ "Map", "Map data © OpenStreetMap contributors, Open Database License (ODbL) 1.0\nopenstreetmap.org/copyright" },
		{ "Terrain", "Produced using Copernicus WorldDEM-30 © DLR e.V. 2010-2014 and © Airbus Defence and Space GmbH 2014-2018, provided under COPERNICUS by the European Union and ESA; all rights reserved" },
		{ "Land cover", "© ESA WorldCover project 2021 / Contains modified Copernicus Sentinel data (2021) processed by ESA WorldCover consortium. CC BY 4.0; simplified for the game" },
		{ "Characters", "MetaHumans and their clothes: Epic Games\nMotion: Universal Animation Library by Quaternius (CC0)" },
		{ "Vehicles", "Some cars: Vehicle Variety Pack by Switchboard Studios (Fab)\nBuses, minibuses and wewas: made for TOSAKANA" },
		{ "Houses", "Some houses: Naija Surulere Free Pack by Melange Studio (Fab)" },
		{ "Textures", "Poly Haven (CC0)" },
		{ "Engine", "Made with Unity" },
	};
	public const string Fiction = "TOSAKANA is a work of fiction. People, gangs, shops and brands are invented.\nCe jeu est une fiction. Les personnes, les gangs, les boutiques et les marques sont inventés.";

	public static void Show()
	{
		if (Instance == null) Instance = new GameObject("Credits").AddComponent<CreditsPanel>();
		Instance.Open();
	}

	void Update() { if (IsOpen && Input.GetKeyDown(KeyCode.Escape)) Close(); }
	void OnDestroy() { if (IsOpen) Close(); if (Instance == this) Instance = null; }

	public void Open()
	{
		if (IsOpen) return;
		if (root == null) Build();
		IsOpen = true; root.SetActive(true);
		timeBefore = Time.timeScale; Time.timeScale = 0f;
		lockBefore = Cursor.lockState; cursorBefore = Cursor.visible; Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
	}

	public void Close()
	{
		if (!IsOpen) return;
		IsOpen = false; if (root != null) root.SetActive(false);
		Time.timeScale = timeBefore; Cursor.lockState = lockBefore; Cursor.visible = cursorBefore;
	}

	void Build()
	{
		root = new GameObject("Credits Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
		root.transform.SetParent(transform, false);
		Canvas c = root.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 500;
		CanvasScaler sc = root.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
		if (UnityEngine.EventSystems.EventSystem.current == null)
			new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.EventSystems.StandaloneInputModule)).transform.SetParent(transform, false);
		Transform shade = FeedbackPanel.Box(root.transform, "Shade", Vector2.zero, new Vector2(4000, 3000), new Color(0.02f, 0.02f, 0.04f, 0.75f)).transform;
		Transform page = FeedbackPanel.Box(shade, "Page", Vector2.zero, new Vector2(1300, 960), new Color(0.07f, 0.07f, 0.1f, 0.97f)).transform;
		FeedbackPanel.Label(page, "CREDITS  ·  CRÉDITS", new Vector2(0, 425), new Vector2(1200, 70), 44, Gold);
		float y = 370f;
		for (int i = 0; i < Lines.GetLength(0); i++)
		{
			Text what = FeedbackPanel.Label(page, Lines[i, 0], new Vector2(-490, 0), new Vector2(240, 40), 24, Gold);
			Text who = FeedbackPanel.Label(page, Lines[i, 1], new Vector2(130, 0), new Vector2(960, 40), 22, Color.white);
			what.alignment = TextAnchor.UpperLeft; who.alignment = TextAnchor.UpperLeft;
			float h = who.preferredHeight + 4f;   // (as many lines as it needs)
			who.rectTransform.sizeDelta = new Vector2(960, h); who.rectTransform.anchoredPosition = new Vector2(130, y - h / 2);
			what.rectTransform.sizeDelta = new Vector2(240, h); what.rectTransform.anchoredPosition = new Vector2(-490, y - h / 2);
			y -= h + 20f;
		}
		FeedbackPanel.Label(page, Fiction, new Vector2(0, -335), new Vector2(1200, 64), 20, new Color(1, 1, 1, 0.7f));
		FeedbackPanel.Press(page, "Close  ·  Fermer", new Vector2(0, -420), new Vector2(320, 64), Close);
		LowestLine = y;
	}

	public float LowestLine { get; private set; }   // (for the check: must stay above the fiction line, -300)
	static readonly Color Gold = new Color(1f, 0.8f, 0.25f);
}
