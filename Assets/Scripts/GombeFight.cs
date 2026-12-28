using UnityEngine;
using UnityEngine.UI;

// Version 17: fighting on foot in the real Kinshasa.
// Left click or R = punch (click fast: jab, cross, hook), G = kick, hold B or right click = block.
// The person you hit may fight back (fists up, punches you) or run away. Fighting in the street = a wanted star.
// Lose all your health and you are KNOCKED OUT (you lose some money and wake up a bit further away).
public class GombeFight : MonoBehaviour
{
	public Text healthText, moveText;
	public int maxHealth = 100;
	public int Health { get; private set; }
	public bool Blocking { get; private set; }
	public int Hits { get; private set; }
	public int KnockOuts { get; private set; }

	public bool testPunch, testKick;

	static readonly Body.Move[] Combo = { Body.Move.Jab, Body.Move.Cross, Body.Move.Hook };
	static readonly int[] ComboDamage = { 14, 18, 28 };
	BenchmarkPlay play;
	GombeLife life;
	GombeGame game;
	Body body;
	Body.Move move = Body.Move.None;
	float moveTime, moveLength = 0.32f, comboTimer, lastHurt;
	int combo;
	bool landed;

	void Start()
	{
		play = FindObjectOfType<BenchmarkPlay>();
		life = FindObjectOfType<GombeLife>();
		game = FindObjectOfType<GombeGame>();
		body = play.player.GetComponent<Body>();
		Health = maxHealth;
	}

	void Update()
	{
		if (GombeMenu.IsOpenNow) return;   // paused
		if (play == null || play.InCar) { move = Body.Move.None; Blocking = false; ShowHealth(); return; }
		float dt = Time.deltaTime;
		comboTimer -= dt;
		bool mouse = Cursor.lockState == CursorLockMode.Locked;
		bool punch = testPunch || Input.GetKeyDown(KeyCode.R) || (mouse && Input.GetMouseButtonDown(0));
		bool kick = testKick || Input.GetKeyDown(KeyCode.G);
		testPunch = testKick = false;
		Blocking = Input.GetKey(KeyCode.B) || (mouse && Input.GetMouseButton(1));
		if (move == Body.Move.None && !Blocking)
		{
			if (punch)
			{
				combo = comboTimer > 0f ? (combo + 1) % Combo.Length : 0;
				Begin(Combo[combo], 0.3f);
				comboTimer = 0.7f;
			}
			else if (kick) Begin(Body.Move.Kick, 0.45f);
		}
		if (move != Body.Move.None)
		{
			moveTime += dt;
			// the hit lands in the middle of the move
			if (!landed && moveTime > moveLength * 0.45f)
			{
				landed = true;
				int dmg = move == Body.Move.Kick ? 32 : ComboDamage[combo];
				if (life != null && life.HitPerson(play.player.transform.position, play.player.transform.forward, dmg, move == Body.Move.Kick || move == Body.Move.Hook))
				{
					Hits++;
					if (GombePolice.Instance != null && GombePolice.Instance.Stars == 0 && Hits % 3 == 1)
						GombePolice.Instance.ReportCrime(1, "Fighting in the street!");
				}
			}
			if (moveTime >= moveLength) move = Body.Move.None;
		}
		// health comes back slowly when nobody hits you
		if (Time.time - lastHurt > 6f && Health < maxHealth && Time.frameCount % 20 == 0) Health++;
		ShowHealth();
	}

	void Begin(Body.Move m, float length)
	{
		move = m;
		moveTime = 0f;
		moveLength = length;
		landed = false;
		GameSound gs = FindObjectOfType<GameSound>();
		if (gs != null) gs.Whoosh();
		if (moveText != null) moveText.text = m.ToString().ToUpper();
	}

	void LateUpdate()
	{
		if (body == null || play == null || play.InCar) return;
		if (move != Body.Move.None) body.Do(move, moveTime / moveLength);
		else if (Blocking) body.Do(Body.Move.Block, 0.5f);
	}

	// Someone punches you
	public void TakeHit(int damage, Vector3 from)
	{
		if (play.InCar) return;
		if (Blocking) damage /= 4;
		Health = Mathf.Max(0, Health - damage);
		lastHurt = Time.time;
		if (!Blocking && body != null) body.Do(Body.Move.Hit, 0.5f);   // the head snaps back (before, you did not react at all)
		GameSound gs = FindObjectOfType<GameSound>();
		if (gs != null) gs.PunchAt(play.player.transform.position);
		if (Health > 0) return;
		// Knocked out
		KnockOuts++;
		Health = maxHealth;
		if (life != null) life.CalmEveryone();
		if (game != null)
		{
			int lose = Mathf.Min(100, game.Money);
			game.AddMoney(-lose);
			game.Big("KNOCKED OUT", "Bakwei! You lost $" + lose, new Color(1f, 0.3f, 0.3f));
		}
		Transform p = play.player.transform;
		play.player.Teleport(p.position - (from - p.position).normalized * 25f + Vector3.up * 0.5f, p.eulerAngles.y);
	}

	void ShowHealth()
	{
		if (healthText == null) return;
		healthText.text = play != null && !play.InCar && (Health < maxHealth || move != Body.Move.None || Blocking)
			? "<color=#ff6655>♥</color> " + Health + (Blocking ? "   <color=#9fd3ff>BLOCK</color>" : "") : "";
		if (moveText != null && move == Body.Move.None) moveText.text = "";
	}
}
