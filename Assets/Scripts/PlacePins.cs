using UnityEngine;

// Version 14: a round pin with an emoji floats over every place of Kinshasa
// (🇨🇩 Place du 30 Juin, 🧺 Grand Marché, 🏟 Stade des Martyrs, 🎷 Matonge, ✈ the airport...).
// The pins always face you. In the city view (C) they get big and you can click them.
public class PlacePins : MonoBehaviour
{
	[System.Serializable]
	public class Pin
	{
		public string name;
		public string info;
		public Transform root;       // the pin itself (floats in the air)
		public Vector3 goTo;         // where "Go there" puts you
		public Texture2D icon;
	}

	public static PlacePins Instance { get; private set; }
	public Pin[] pins;
	public bool bigMode;            // the city view is open
	public float nearHide = 22f;    // standing under a pin: hide it

	Vector3[] basePos;

	void Awake()
	{
		Instance = this;
		basePos = new Vector3[pins.Length];
		for (int i = 0; i < pins.Length; i++)
			if (pins[i].root != null) basePos[i] = pins[i].root.position;
	}

	void LateUpdate()
	{
		Camera cam = Camera.main;
		if (cam == null)
			return;
		TosakanaGame game = TosakanaGame.Instance;
		bool playing = game != null && game.IsPlaying;
		float t = Time.unscaledTime;
		for (int i = 0; i < pins.Length; i++)
		{
			Transform r = pins[i].root;
			if (r == null) continue;
			Vector3 d = basePos[i] - cam.transform.position;
			float dist = d.magnitude;
			bool show = bigMode || (playing && dist > nearHide);
			if (r.gameObject.activeSelf != show) r.gameObject.SetActive(show);
			if (!show) continue;
			float size = bigMode ? Mathf.Clamp(dist * 0.06f, 4f, 40f) : Mathf.Clamp(dist * 0.035f, 1.6f, 11f);
			r.localScale = Vector3.one * size;
			r.rotation = cam.transform.rotation;
			r.position = basePos[i] + Vector3.up * (Mathf.Sin(t * 1.6f + i) * 0.06f * size);
		}
	}

	// Where the pin floats (for the city view labels and clicks)
	public Vector3 PinPosition(int i) { return pins[i].root != null ? pins[i].root.position : basePos[i]; }

	public int Find(string name)
	{
		for (int i = 0; i < pins.Length; i++)
			if (pins[i].name == name) return i;
		return -1;
	}
}
