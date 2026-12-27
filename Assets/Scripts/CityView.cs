using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Version 14: C = the city view. All of Kinshasa seen from the sky, like a toy city,
// with a pin over every place. Drag (or W A S D) to move, mouse wheel to zoom.
// Click a pin: a card tells you about the place, then "Go there" takes you there (or "Waypoint").
// C or Esc = back to the street. The game waits while you look.
public class CityView : MonoBehaviour
{
	public static CityView Instance { get; private set; }
	public static bool IsOpenNow { get { return Instance != null && Instance.IsOpen; } }

	public GameObject panel;
	public RectTransform labelLayer;
	public Font font;
	public GameObject card;
	public Text cardTitle, cardInfo;
	public RawImage cardIcon;
	public Button goButton, waypointButton, closeButton;
	public float minHeight = 45f, maxHeight = 460f;

	public bool IsOpen { get; private set; }
	public int Selected { get; private set; } = -1;
	public float Height { get { return height; } }

	Vector3 focus;
	float height = 170f;
	bool dragging;
	Vector2 dragStart, lastMouse;
	Vector3 camPos;
	Quaternion camRot;
	CursorLockMode lockBefore;
	bool hudBefore = true;
	readonly List<Text> labels = new List<Text>();
	readonly List<RawImage> markers = new List<RawImage>();

	void Awake()
	{
		Instance = this;
		if (panel != null) panel.SetActive(false);
	}

	void Start()
	{
		if (goButton != null) goButton.onClick.AddListener(GoThere);
		if (waypointButton != null) waypointButton.onClick.AddListener(PutWaypoint);
		if (closeButton != null) closeButton.onClick.AddListener(() => ShowCard(-1));
		PlacePins pins = PlacePins.Instance;
		if (pins == null || labelLayer == null) return;
		foreach (PlacePins.Pin p in pins.pins)
		{
			GameObject go = new GameObject("Pin Label", typeof(RectTransform), typeof(Text), typeof(Outline));
			RectTransform rt = (RectTransform)go.transform;
			rt.SetParent(labelLayer, false);
			rt.sizeDelta = new Vector2(260, 30);
			Text t = go.GetComponent<Text>();
			t.font = font;
			t.text = p.name;
			t.fontSize = 19;
			t.fontStyle = FontStyle.Bold;
			t.alignment = TextAnchor.UpperCenter;
			bool commune = string.IsNullOrEmpty(p.glyph);
			t.color = commune ? new Color(1f, 1f, 1f, 0.95f) : new Color(1f, 0.95f, 0.8f);
			t.fontSize = commune ? 22 : 18;
			t.text = commune ? p.name.ToUpper() : p.name;
			t.raycastTarget = false;
			go.GetComponent<Outline>().effectColor = new Color(0, 0, 0, 0.85f);
			labels.Add(t);
			// the flat map icon above the name (famous places only)
			RawImage icon = null;
			if (!commune)
			{
				GameObject ig = new GameObject("Pin Icon", typeof(RectTransform), typeof(RawImage));
				RectTransform irt = (RectTransform)ig.transform;
				irt.SetParent(labelLayer, false);
				irt.sizeDelta = new Vector2(46, 46);
				icon = ig.GetComponent<RawImage>();
				icon.texture = p.icon;
				icon.raycastTarget = false;
			}
			markers.Add(icon);
		}
	}

	// Can you open it now?
	public string WhyNot()
	{
		TosakanaGame game = TosakanaGame.Instance;
		if (game == null || !game.IsPlaying) return "not playing";
		if (game.InPlane) return "Land the plane first";
		if (PoliceManager.Instance != null && PoliceManager.Instance.Stars > 0) return "The police are after you!";
		if (BigMap.Instance != null && BigMap.Instance.IsOpen) return "Close the map first";
		return null;
	}

	public bool Open()
	{
		TosakanaGame game = TosakanaGame.Instance;
		string why = WhyNot();
		if (why != null)
		{
			if (game != null && game.IsPlaying) game.ShowBig("NOT NOW", why, new Color(1f, 0.5f, 0.3f), 1.6f);
			return false;
		}
		IsOpen = true;
		Camera cam = Camera.main;
		camPos = cam.transform.position;
		camRot = cam.transform.rotation;
		game.cameraRig.enabled = false;
		hudBefore = game.hud.activeSelf;
		game.hud.SetActive(false);   // only the city, the pins and the card
		panel.SetActive(true);
		ShowCard(-1);
		if (PlacePins.Instance != null) PlacePins.Instance.bigMode = true;
		Time.timeScale = 0f;
		lockBefore = Cursor.lockState;
		Cursor.lockState = CursorLockMode.None;
		Cursor.visible = true;
		focus = new Vector3(game.Focus.position.x, 0, game.Focus.position.z + 40f);
		height = 170f;
		Place();
		return true;
	}

	public void Close()
	{
		if (!IsOpen) return;
		IsOpen = false;
		PauseMenu.EscUsedFrame = Time.frameCount;
		panel.SetActive(false);
		if (PlacePins.Instance != null) PlacePins.Instance.bigMode = false;
		Camera cam = Camera.main;
		cam.transform.SetPositionAndRotation(camPos, camRot);
		TosakanaGame game = TosakanaGame.Instance;
		if (game != null) { game.cameraRig.enabled = true; game.hud.SetActive(hudBefore); }
		Time.timeScale = 1f;
		Cursor.lockState = lockBefore;
		Cursor.visible = lockBefore != CursorLockMode.Locked;
	}

	void OnDisable() { if (IsOpen) Close(); }

	void Update()
	{
		if (!IsOpen)
		{
			TosakanaGame game = TosakanaGame.Instance;
			if (game != null && game.IsPlaying && !BigMap.IsOpenNow && Input.GetKeyDown(KeyCode.C) && !game.InPlane && !BigMap.AppSwitchKeys())
				Open();
			return;
		}
		if ((Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.Escape)) && !BigMap.AppSwitchKeys())
		{
			if (Selected >= 0 && Input.GetKeyDown(KeyCode.Escape)) ShowCard(-1);
			else Close();
			return;
		}
		float dt = Time.unscaledDeltaTime;
		float wheel = Input.mouseScrollDelta.y;
		if (Mathf.Abs(wheel) > 0.01f)
			height = Mathf.Clamp(height * (1f - wheel * 0.1f), minHeight, maxHeight);
		Vector2 keys = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
		focus += new Vector3(keys.x, 0, keys.y) * height * 1.1f * dt;

		bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
		Vector2 mouse = Input.mousePosition;
		if (Input.GetMouseButtonDown(0) && !overUi) { dragging = false; dragStart = mouse; lastMouse = mouse; }
		if (Input.GetMouseButton(0) && !overUi)
		{
			if ((mouse - dragStart).magnitude > 6f) dragging = true;
			if (dragging)
			{
				Vector2 d = mouse - lastMouse;
				float perPixel = height * 2.2f / Mathf.Max(1f, Screen.height);
				focus -= new Vector3(d.x, 0, d.y) * perPixel;
			}
			lastMouse = mouse;
		}
		if (Input.GetMouseButtonUp(0) && !dragging && !overUi)
			ShowCard(PinAtScreen(mouse));
		focus.x = Mathf.Clamp(focus.x, -320f, 1150f);
		focus.z = Mathf.Clamp(focus.z, -330f, 330f);
		Place();
	}

	void LateUpdate()
	{
		if (IsOpen) Labels();
	}

	// The camera: high up, looking down at an angle (like a toy city on a table)
	void Place()
	{
		Camera cam = Camera.main;
		Vector3 pos = focus + new Vector3(0, height, -height * 0.78f);
		cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(focus - pos));
	}

	void Labels()
	{
		PlacePins pins = PlacePins.Instance;
		Camera cam = Camera.main;
		if (pins == null || cam == null) return;
		for (int i = 0; i < labels.Count && i < pins.pins.Length; i++)
		{
			Vector3 v = cam.WorldToViewportPoint(pins.PinPosition(i));
			bool show = v.z > 0 && v.x > 0.01f && v.x < 0.99f && v.y > 0.02f && v.y < 0.98f;
			labels[i].gameObject.SetActive(show);
			if (markers[i] != null) markers[i].gameObject.SetActive(show);
			if (!show) continue;
			Rect r = labelLayer.rect;
			Vector2 at = new Vector2(r.xMin + v.x * r.width, r.yMin + v.y * r.height);
			labels[i].rectTransform.anchoredPosition = at + new Vector2(0, markers[i] != null ? -34f : 0f);
			if (markers[i] != null) markers[i].rectTransform.anchoredPosition = at;
		}
	}

	// The pin under the mouse (or -1)
	public int PinAtScreen(Vector2 screen)
	{
		PlacePins pins = PlacePins.Instance;
		Camera cam = Camera.main;
		if (pins == null) return -1;
		int best = -1;
		float bestD = Screen.height * 0.05f;
		for (int i = 0; i < pins.pins.Length; i++)
		{
			Transform r = pins.pins[i].root;
			if (r == null) continue;
			Vector3 s = cam.WorldToScreenPoint(r.position);
			if (s.z <= 0) continue;
			float d = Vector2.Distance(screen, new Vector2(s.x, s.y));
			if (d < bestD) { bestD = d; best = i; }
		}
		return best;
	}

	public Vector2 PinScreenPoint(int i)
	{
		Transform r = PlacePins.Instance.pins[i].root;
		Vector3 s = Camera.main.WorldToScreenPoint(r.position);
		return new Vector2(s.x, s.y);
	}

	public void ShowCard(int i)
	{
		Selected = i;
		if (card == null) return;
		card.SetActive(i >= 0);
		if (i < 0) return;
		PlacePins.Pin p = PlacePins.Instance.pins[i];
		cardTitle.text = p.name;
		cardInfo.text = p.info;
		cardIcon.texture = p.icon;
		cardIcon.enabled = p.icon != null;   // communes have no icon, just their name
		TosakanaGame.Instance.sound.Pickup();
	}

	public void GoThere()
	{
		if (Selected < 0) return;
		PlacePins.Pin p = PlacePins.Instance.pins[Selected];
		TosakanaGame game = TosakanaGame.Instance;
		Close();
		game.TravelTo(p.goTo);
		game.ShowBig("OKOMI!", "You are at " + p.name + "  ·  " + "Okomi na " + p.name, new Color(0.3f, 0.85f, 0.5f), 2f);
	}

	public void PutWaypoint()
	{
		if (Selected < 0) return;
		PlacePins.Pin p = PlacePins.Instance.pins[Selected];
		BigMap.SetWaypoint(p.goTo);
		Close();
		TosakanaGame.Instance.ShowBig("WAYPOINT", p.name + "  ·  follow the purple line", new Color(0.8f, 0.5f, 1f), 1.6f);
	}
}
