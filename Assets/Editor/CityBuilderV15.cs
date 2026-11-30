using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Version 15: the pause menu (Esc) with Save, Load, Settings and Stats, and "Continue" on the title screen.
public static partial class CityBuilder
{
	static readonly Color MenuDark = new Color(0.07f, 0.05f, 0.08f, 0.94f);
	static readonly Color MenuButton = new Color(1f, 1f, 1f, 0.1f);
	static readonly Color MenuGold = new Color(1f, 0.84f, 0.1f);

	static Text MenuTitle(Transform parent, string text, float y)
	{
		return Label(parent, "Page Title", text, 46, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(700, 60), MenuGold, FontStyle.Bold);
	}

	static RectTransform Page(Transform parent, string name)
	{
		RectTransform rt = Stretch(new GameObject(name, typeof(RectTransform)), parent);
		return rt;
	}

	static void MakePauseMenu(TosakanaGame game, Transform canvas)
	{
		Sprite round = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
		PauseMenu menu = game.gameObject.AddComponent<PauseMenu>();

		// The "Saved" message (in the game, bottom right above the area name)
		menu.toast = Label(canvas, "Save Toast", "", 26, TextAnchor.MiddleRight, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-40, 150), new Vector2(600, 40), Color.white, FontStyle.Bold);
		menu.toast.color = new Color(1, 1, 1, 0);

		RectTransform panel = Stretch(new GameObject("Pause Menu", typeof(RectTransform), typeof(Image)), canvas);
		panel.GetComponent<Image>().color = new Color(0.02f, 0.02f, 0.04f, 0.78f);
		panel.GetComponent<Image>().raycastTarget = true;
		menu.panel = panel.gameObject;
		RectTransform box = Rect(panel, "Menu Box", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820, 860), MenuDark, round);
		box.GetComponent<Image>().type = Image.Type.Sliced;
		box.GetComponent<Image>().raycastTarget = true;

		// Main page
		RectTransform main = Page(box, "Main Page");
		menu.mainPage = main.gameObject;
		Text logo = MenuTitle(main, "PAUSE", -40);
		logo.fontSize = 60;
		menu.rankText = Label(main, "Rank", "", 30, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -120), new Vector2(760, 80), Color.white, FontStyle.Bold);
		string[] names = { "Resume", "Save game", "Load game", "Settings", "Stats", "Back to the title" };
		Button[] b = new Button[names.Length];
		for (int i = 0; i < names.Length; i++)
			b[i] = MakeButton(main, names[i], names[i], new Vector2(0.5f, 1), new Vector2(0, -250 - i * 92), new Vector2(460, 74), i == 0 ? MenuGold : MenuButton, 30, round);
		b[0].GetComponentInChildren<Text>().color = new Color(0.12f, 0.08f, 0.02f);
		menu.resumeButton = b[0];
		menu.saveButton = b[1];
		menu.loadButton = b[2];
		menu.settingsButton = b[3];
		menu.statsButton = b[4];
		menu.titleButton = b[5];
		Label(main, "Esc Hint", "Esc = back to the game", 20, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 22), new Vector2(600, 30), new Color(1, 1, 1, 0.6f), FontStyle.Italic);

		// Save / load page
		RectTransform slots = Page(box, "Slots Page");
		menu.slotsPage = slots.gameObject;
		menu.slotsTitle = MenuTitle(slots, "SAVE YOUR GAME", -40);
		List<Button> slotButtons = new List<Button>();
		List<Text> slotTexts = new List<Text>();
		for (int s = 0; s < SaveSystem.Slots; s++)
		{
			Button sb = MakeButton(slots, "Slot " + s, "", new Vector2(0.5f, 1), new Vector2(0, -170 - s * 140), new Vector2(700, 122), MenuButton, 24, round);
			Text t = Label(sb.transform, "Slot Text", "", 26, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(30, 0), new Vector2(640, 110), Color.white, FontStyle.Normal);
			t.supportRichText = true;
			slotButtons.Add(sb);
			slotTexts.Add(t);
		}
		menu.slotButtons = slotButtons.ToArray();
		menu.slotTexts = slotTexts.ToArray();
		menu.slotsBack = MakeButton(slots, "Back", "Back", new Vector2(0.5f, 0), new Vector2(0, 60), new Vector2(300, 64), MenuButton, 28, round);

		// Settings page
		RectTransform settings = Page(box, "Settings Page");
		menu.settingsPage = settings.gameObject;
		MenuTitle(settings, "SETTINGS", -40);
		string[] rows = { "Music (radio)", "Effects", "Voices", "Mouse speed", "Invert mouse Y", "Graphics" };
		List<Text> values = new List<Text>();
		List<Button> minus = new List<Button>(), plus = new List<Button>();
		for (int i = 0; i < rows.Length; i++)
		{
			float y = -160 - i * 90;
			Label(settings, "Setting Name", rows[i], 30, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(70, y), new Vector2(330, 50), Color.white, FontStyle.Bold);
			minus.Add(MakeButton(settings, "Minus", "◀", new Vector2(0, 1), new Vector2(460, y), new Vector2(64, 60), MenuButton, 26, round));
			values.Add(Label(settings, "Setting Value", "", 30, TextAnchor.MiddleCenter, new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(590, y), new Vector2(180, 50), MenuGold, FontStyle.Bold));
			plus.Add(MakeButton(settings, "Plus", "▶", new Vector2(0, 1), new Vector2(720, y), new Vector2(64, 60), MenuButton, 26, round));
		}
		menu.settingValues = values.ToArray();
		menu.settingMinus = minus.ToArray();
		menu.settingPlus = plus.ToArray();
		menu.settingsBack = MakeButton(settings, "Back", "Done", new Vector2(0.5f, 0), new Vector2(0, 60), new Vector2(300, 64), MenuGold, 28, round);
		menu.settingsBack.GetComponentInChildren<Text>().color = new Color(0.12f, 0.08f, 0.02f);

		// Stats page
		RectTransform stats = Page(box, "Stats Page");
		menu.statsPage = stats.gameObject;
		MenuTitle(stats, "YOUR STORY SO FAR", -40);
		menu.statsText = Label(stats, "Stats", "", 32, TextAnchor.UpperLeft, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -150), new Vector2(660, 520), Color.white, FontStyle.Normal);
		menu.statsText.lineSpacing = 1.3f;
		menu.statsBack = MakeButton(stats, "Back", "Back", new Vector2(0.5f, 0), new Vector2(0, 60), new Vector2(300, 64), MenuButton, 28, round);

		slots.gameObject.SetActive(false);
		settings.gameObject.SetActive(false);
		stats.gameObject.SetActive(false);
		panel.gameObject.SetActive(false);

		// "Continue" on the title screen (only shows when there is a save)
		LookScreen look = game.GetComponent<LookScreen>();
		Transform lookPanel = game.titlePanel.transform.Find("Look Panel");
		if (look != null && lookPanel != null)
		{
			look.continueButton = MakeButton(lookPanel, "Continue", "CONTINUE", new Vector2(0.5f, 0), new Vector2(0, 236), new Vector2(450, 52), new Color(0.1f, 0.55f, 0.32f), 22, round);
			Transform summary = lookPanel.Find("Summary");
			if (summary != null) ((RectTransform)summary).anchoredPosition = new Vector2(0, 186);
		}
	}
}
