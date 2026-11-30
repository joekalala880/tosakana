using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Version 14: the "Your look" screen before you enter Kinshasa.
// Man or woman, skin, hair, clothes, or "Surprise me". Drag your character to turn them.
// "Enter Kinshasa" (or Enter) starts the game. Your look is remembered for next time.
public class LookScreen : MonoBehaviour
{
	public Button manButton, womanButton, surpriseButton, enterButton;
	public Button continueButton;         // Version 15: load your newest save
	public Button[] skinButtons;
	public Button[] hairButtons;
	public Button[] outfitButtons;
	public Text summary;
	public GameObject stage;              // the round stage under your feet
	public Color selectedColor = new Color(1f, 0.78f, 0.2f);
	public Color normalColor = new Color(1f, 1f, 1f, 0.12f);

	TosakanaGame game;

	void Start()
	{
		game = TosakanaGame.Instance;
		Appearance.Load();
		manButton.onClick.AddListener(() => Change(c => { c.woman = false; if (c.hair == Appearance.HeadWrap) c.hair = Appearance.Short; return c; }));
		womanButton.onClick.AddListener(() => Change(c => { c.woman = true; if (c.hair == Appearance.Bald || c.hair == Appearance.Short) c.hair = Appearance.Braids; return c; }));
		for (int i = 0; i < skinButtons.Length; i++) { int k = i; skinButtons[i].onClick.AddListener(() => Change(c => { c.skin = k; return c; })); }
		for (int i = 0; i < hairButtons.Length; i++) { int k = i; hairButtons[i].onClick.AddListener(() => Change(c => { c.hair = k; return c; })); }
		for (int i = 0; i < outfitButtons.Length; i++) { int k = i; outfitButtons[i].onClick.AddListener(() => Change(c => { c.outfit = k; return c; })); }
		surpriseButton.onClick.AddListener(() => Change(c => Appearance.Random()));
		enterButton.onClick.AddListener(() => { if (game != null) game.StartGame(); });
		if (continueButton != null)
		{
			int latest = SaveSystem.Latest();
			continueButton.gameObject.SetActive(latest >= 0);
			if (latest >= 0)
			{
				SaveData d = SaveSystem.Read(latest);
				Text t = continueButton.GetComponentInChildren<Text>();
				if (t != null && d != null) t.text = "CONTINUE  ·  " + d.place + "  ·  $" + d.money.ToString("N0");
				continueButton.onClick.AddListener(() => SaveSystem.Load(SaveSystem.Latest()));
			}
		}
		Appearance.Set(Appearance.Current);
		Refresh();
	}

	void Change(System.Func<LookChoice, LookChoice> how)
	{
		Appearance.Set(how(Appearance.Current));
		Refresh();
	}

	public void Refresh()
	{
		LookChoice c = Appearance.Current;
		Paint(manButton, !c.woman);
		Paint(womanButton, c.woman);
		for (int i = 0; i < hairButtons.Length; i++) Paint(hairButtons[i], c.hair == i);
		for (int i = 0; i < outfitButtons.Length; i++) Paint(outfitButtons[i], c.outfit == i);
		for (int i = 0; i < skinButtons.Length; i++)
		{
			Transform ring = skinButtons[i].transform.Find("Ring");
			if (ring != null) ring.gameObject.SetActive(c.skin == i);
		}
		if (summary != null) summary.text = Appearance.Describe(c);
	}

	void Paint(Button b, bool on)
	{
		if (b == null) return;
		b.GetComponent<Image>().color = on ? selectedColor : normalColor;
		Text t = b.GetComponentInChildren<Text>();
		if (t != null) t.color = on ? new Color(0.1f, 0.08f, 0.05f) : Color.white;
	}

	void Update()
	{
		bool title = game != null && game.CurrentState == TosakanaGame.State.Title;
		if (stage != null && stage.activeSelf != title) stage.SetActive(title);
		if (!title) return;
		// Drag your character to turn them around
		bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
		if (Input.GetMouseButton(0) && !overUi)
			game.player.transform.Rotate(0, -Input.GetAxis("Mouse X") * 6f, 0);
		else
			game.player.transform.Rotate(0, Time.deltaTime * 12f, 0);   // slowly turns by itself
	}
}
