using UnityEngine;
using UnityEngine.UI;

// Version 17: the police in the real Kinshasa. Hit someone with your car and you get wanted stars;
// police cars come after you on the real streets (more stars, more cars). Stay far from them long enough
// and you lose them; let them catch you stopped and you are BUSTED (a fine, and you start clean).
public class GombePolice : MonoBehaviour
{
	public static GombePolice Instance { get; private set; }
	public Text starsText;
	public int maxStars = 5;
	public float seeDistance = 70f;
	public int fine = 200;

	public int Stars { get; private set; }
	public int Busts { get; private set; }
	public int Escapes { get; private set; }
	public float EscapeTime { get { return 5f + 2f * Stars; } }

	float escapeTimer, bustTimer;
	GombeLife life;
	GombeGame game;
	BenchmarkPlay play;

	void Awake() { Instance = this; }

	void Start()
	{
		life = FindObjectOfType<GombeLife>();
		game = FindObjectOfType<GombeGame>();
		play = FindObjectOfType<BenchmarkPlay>();
		UpdateStars();
	}

	public void ReportCrime(int stars, string what)
	{
		bool first = Stars == 0;
		Stars = Mathf.Min(maxStars, Stars + stars);
		escapeTimer = 0f;
		if (life != null) life.SetPoliceCount(Mathf.Min(5, Stars + 1));
		if (game != null) game.Big(first ? "WANTED" : "MORE POLICE", what + "  ·  Bakangi yo!", new Color(1f, 0.3f, 0.25f));
		UpdateStars();
	}

	void Update()
	{
		if (Stars == 0 || life == null || play == null) { bustTimer = 0f; return; }
		Transform f = play.InCar ? play.car.transform : play.player.transform;
		float nearest = life.NearestPolice(f.position);
		float speed = play.InCar ? Mathf.Abs(play.car.Speed) : 0f;
		// Lose them: out of their sight long enough
		if (nearest > seeDistance) escapeTimer += Time.deltaTime; else escapeTimer = 0f;
		if (escapeTimer > EscapeTime)
		{
			Stars = 0;
			Escapes++;
			life.SetPoliceCount(0);
			if (game != null) game.Big("YOU LOST THE POLICE", "Bakimi! (They lost you)", new Color(0.45f, 0.75f, 1f));
			UpdateStars();
			return;
		}
		// Caught: a police car right next to you while you are (almost) stopped
		if (nearest < 7f && speed < 2.5f) bustTimer += Time.deltaTime; else bustTimer = 0f;
		if (bustTimer > 1.5f)
		{
			Busts++;
			Stars = 0;
			bustTimer = 0f;
			life.SetPoliceCount(0);
			if (play.InCar) play.ToggleCar();
			if (game != null)
			{
				game.AddMoney(-Mathf.Min(fine, game.Money));
				game.Big("BUSTED", "Fine $" + fine + "  ·  Bakangi yo!", new Color(1f, 0.3f, 0.25f));
			}
			UpdateStars();
		}
		// the stars blink while they are looking for you
		if (starsText != null && escapeTimer > 0.5f) starsText.enabled = Mathf.Repeat(Time.time * 2.5f, 1f) > 0.35f;
	}

	void UpdateStars()
	{
		if (starsText == null) return;
		starsText.enabled = true;
		string s = "";
		for (int i = 0; i < maxStars; i++) s += i < Stars ? "★" : "<color=#ffffff40>★</color>";
		starsText.text = Stars > 0 ? s : "";
	}

	public void ResetWanted() { Stars = 0; escapeTimer = 0; bustTimer = 0; if (life != null) life.SetPoliceCount(0); UpdateStars(); }
}
