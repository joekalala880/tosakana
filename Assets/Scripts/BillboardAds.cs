using UnityEngine;
using UnityEngine.UI;

// Version 14: big digital billboards around Kinshasa. Each one changes its ad every few seconds.
// All the ads are made up for the game (no real brands).
public class BillboardAds : MonoBehaviour
{
	public static readonly string[][] Ads =
	{
		new[] { "TOSAKANA FM 243", "Rumba na ndombolo 24/24  ·  press N in your car" },
		new[] { "RING YA KIN", "Fight tonight at Place du 30 Juin  ·  win $1,500" },
		new[] { "MAMA NTEMBA", "Pondu, fufu na mbisi  ·  Ngiri-Ngiri" },
		new[] { "ALLEZ LES LEOPARDS!", "Stade des Martyrs  ·  Sunday 16:00" },
		new[] { "SAPE NA KIN", "Matonge fashion  ·  be the best dressed" },
		new[] { "KIN MOBILE", "Allo? Bolingo!  ·  call home for less" },
		new[] { "TOSAKANA CITY VIEW", "Press C to see all of Kin  ·  click a pin to go" },
		new[] { "BOKOMI MALAMU!", "Welcome to Kinshasa  ·  Kin la belle" },
	};

	public Text[] titles;
	public Text[] lines;
	public Renderer[] screens;
	public Material[] looks;          // the screen colors (one per ad, they repeat)
	public float seconds = 9f;

	public int AdShowing(int board) { return (board + step) % Ads.Length; }

	int step;
	float timer;

	void Start() { Show(); }

	void Update()
	{
		timer += Time.deltaTime;
		if (timer < seconds) return;
		timer = 0;
		step++;
		Show();
	}

	public void Show()
	{
		for (int b = 0; b < titles.Length; b++)
		{
			int ad = AdShowing(b);
			if (titles[b] != null) titles[b].text = Ads[ad][0];
			if (lines[b] != null) lines[b].text = Ads[ad][1];
			if (screens[b] != null && looks != null && looks.Length > 0) screens[b].sharedMaterial = looks[ad % looks.Length];
		}
	}

	public void Next() { step++; Show(); }
}
