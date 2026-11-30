using UnityEngine;

// The places of Kinshasa for the maps: the city view (C) and the big map show a flat icon for each famous place
// (plane = the airport, ring = the fight ring, stall = the market...) and the name of every commune.
// Version 16: nothing floats in the sky any more; the icons are only on the maps.
public class PlacePins : MonoBehaviour
{
	[System.Serializable]
	public class Pin
	{
		public string name;
		public string info;
		public string glyph;         // the map icon (see MapGlyphs), empty for a commune (just its name)
		public Transform root;       // where the place is (in the air above it, for the city view)
		public Vector3 goTo;         // where "Go there" puts you
		public Texture2D icon { get { return MapGlyphs.Get(glyph); } }
	}

	public static PlacePins Instance { get; private set; }
	public Pin[] pins;
	public bool bigMode;            // the city view is open

	void Awake() { Instance = this; }

	public Vector3 PinPosition(int i) { return pins[i].root != null ? pins[i].root.position : pins[i].goTo; }

	public int Find(string name)
	{
		for (int i = 0; i < pins.Length; i++)
			if (pins[i].name == name) return i;
		return -1;
	}
}
