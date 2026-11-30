using System;
using System.IO;
using UnityEngine;

// Version 15: what you have done (the Stats page of the pause menu). Saved with your game.
[Serializable]
public class GameStats
{
	public int missionsPassed;
	public int moneyEarned;
	public int fightsWon;
	public int carsStolen;
	public int timesBusted;
	public float metersOnFoot;
	public float metersDriven;
	public float secondsPlayed;

	public static GameStats Now = new GameStats();

	public string Describe()
	{
		return "Missions passed: " + missionsPassed +
			"\nMoney earned: $" + moneyEarned.ToString("N0") +
			"\nFights won: " + fightsWon +
			"\nCars stolen: " + carsStolen +
			"\nBusted: " + timesBusted +
			"\nWalked: " + (metersOnFoot / 1000f).ToString("0.0") + " km   ·   Driven: " + (metersDriven / 1000f).ToString("0.0") + " km" +
			"\nTime played: " + Mathf.FloorToInt(secondsPlayed / 3600f) + " h " + Mathf.FloorToInt(secondsPlayed / 60f % 60f).ToString("00") + " min";
	}
}

// Everything a save file keeps
[Serializable]
public class SaveData
{
	public int version = 15;
	public string savedAt;
	public string place;            // where you were (the commune)
	public int money;
	public bool goalReached;
	public LookChoice look;
	public float x, y, z, yaw;
	public float hour;
	public int missionsCompleted;
	public GameStats stats;

	public string Summary()
	{
		return place + "  ·  $" + money.ToString("N0") + "  ·  " + Respect.Name(stats != null ? stats.moneyEarned : 0) + "\n<size=18>" + savedAt + "</size>";
	}
}

// The respect ladder: the game does not end at $25,000. There is always a next rank.
public static class Respect
{
	public static readonly string[] Names = { "Mwana ya Kin", "Bilenge ya Kin", "Yaya ya quartier", "Mokonzi ya Kinshasa", "Nkolo ya Kin", "Legend of Kin" };
	public static readonly int[] Needed = { 0, 5000, 12000, 25000, 60000, 150000 };   // money earned in total

	public static int Rank(int earned)
	{
		int r = 0;
		for (int i = 0; i < Needed.Length; i++) if (earned >= Needed[i]) r = i;
		return r;
	}

	public static string Name(int earned) { return Names[Rank(earned)]; }

	// The next rank and how much more money it needs (or "" at the top)
	public static string Next(int earned)
	{
		int r = Rank(earned);
		if (r >= Names.Length - 1) return "";
		return Names[r + 1] + " at $" + Needed[r + 1].ToString("N0") + " earned";
	}
}

// Save slots: 0 = autosave, 1-3 = your saves. JSON files next to the game's settings.
public static class SaveSystem
{
	public const int Slots = 4;
	public static string Folder
	{
		get
		{
			// The automatic checks save in their own folder, so they never touch your saves
			string f = Path.Combine(Application.persistentDataPath, Application.isBatchMode ? "CheckSaves" : "Saves");
			Directory.CreateDirectory(f);
			return f;
		}
	}

	public static string SlotName(int slot) { return slot == 0 ? "Autosave" : "Save " + slot; }
	static string PathOf(int slot) { return Path.Combine(Folder, "slot" + slot + ".json"); }

	public static bool Exists(int slot) { return File.Exists(PathOf(slot)); }

	public static SaveData Read(int slot)
	{
		try { return Exists(slot) ? JsonUtility.FromJson<SaveData>(File.ReadAllText(PathOf(slot))) : null; }
		catch (Exception e) { Debug.LogWarning("Tosakana: could not read " + SlotName(slot) + ": " + e.Message); return null; }
	}

	public static void Delete(int slot) { if (Exists(slot)) File.Delete(PathOf(slot)); }

	// The newest save of all (for "Continue" on the title screen)
	public static int Latest()
	{
		int best = -1;
		DateTime bestTime = DateTime.MinValue;
		for (int s = 0; s < Slots; s++)
			if (Exists(s))
			{
				DateTime t = File.GetLastWriteTime(PathOf(s));
				if (t > bestTime) { bestTime = t; best = s; }
			}
		return best;
	}

	public static bool Save(int slot)
	{
		TosakanaGame game = TosakanaGame.Instance;
		if (game == null || !game.IsPlaying) return false;
		SaveData d = new SaveData();
		d.savedAt = DateTime.Now.ToString("ddd d MMM yyyy, HH:mm");
		// On foot: where you stand. In a car or a plane: where you got in (on the ground, next to it)
		Vector3 p = game.InVehicle ? game.Focus.position + game.Focus.right * -2.5f : game.player.transform.position;
		d.place = game.missions.ZoneName(p);
		d.money = game.Money;
		d.goalReached = game.GoalReached;
		d.look = Appearance.Current;
		d.x = p.x; d.y = Mathf.Max(0.05f, game.InPlane ? 0.05f : p.y); d.z = p.z;
		d.yaw = game.Focus.eulerAngles.y;
		DayNight dn = game.GetComponent<DayNight>();
		d.hour = dn != null ? dn.hour : 9f;
		d.missionsCompleted = game.missions.Completed;
		d.stats = GameStats.Now;
		try
		{
			File.WriteAllText(PathOf(slot), JsonUtility.ToJson(d, true));
			return true;
		}
		catch (Exception e)
		{
			Debug.LogWarning("Tosakana: could not save: " + e.Message);
			return false;
		}
	}

	public static bool Load(int slot)
	{
		SaveData d = Read(slot);
		TosakanaGame game = TosakanaGame.Instance;
		if (d == null || game == null) return false;
		game.LoadFrom(d);
		return true;
	}
}
