using System;
using System.Collections.Generic;
using UnityEngine;

// Version 20: the AI voice cast. Every character keeps one voice for the whole game.
// Voices live in Assets/Resources/Voices/AI/<voice id>/<line name>.wav and are listed in Resources/Voices/AI/cast.json.
// A voice is used ONLY when cast.json marks it approved (it sounds like real Kinois, judged by Joel and Kinois)
// AND license_ok (the model, its base model and its training data allow commercial game use, in writing).
// Until then the game uses Joel's recordings as before; they stay as a backup.
public static class VoiceCast
{
	[Serializable] public class Entry
	{
		public string id, gender, age, role;
		public string character;      // a named person: "You", "Kasongo", "Nzola", "Bozi", "Mpiana", "Moyibi"
		public string[] speaks;       // who can have this voice: "police", "driver", "vendor_woman", "man", "woman", "NARRATOR"...
		public bool approved, license_ok;
		public bool Speaks(string who) { return who != null && (role == who || (speaks != null && Array.IndexOf(speaks, who) >= 0)); }
	}
	[Serializable] class CastFile { public Entry[] voices; }

	static List<Entry> usable;
	static readonly Dictionary<int, string> chosen = new Dictionary<int, string>();

	public static List<Entry> Usable
	{
		get
		{
			if (usable != null) return usable;
			usable = new List<Entry>();
			TextAsset t = Resources.Load<TextAsset>("Voices/AI/cast");
			if (t != null)
			{
				CastFile f = JsonUtility.FromJson<CastFile>(t.text);
				if (f != null && f.voices != null) Take(f.voices);
			}
			return usable;
		}
	}

	static void Take(Entry[] all) { foreach (Entry e in all) if (e.approved && e.license_ok && !string.IsNullOrEmpty(e.id)) usable.Add(e); }

	// (for the checks: this cast instead of the file)
	public static void UseForTest(Entry[] all) { chosen.Clear(); usable = new List<Entry>(); Take(all); }

	public static bool HasAIVoices { get { return Usable.Count > 0; } }

	// Who is this? A story name, else what they do, else man / woman. gender is null when it does not matter.
	static readonly string[,] Names = { { "Kasongo", "Kasongo" }, { "Nzola", "Nzola" }, { "Bozi", "Bozi" }, { "Mpiana", "Mpiana" }, { "Moyibi", "Moyibi" }, { "Thief", "Moyibi" }, { "Runner", "Moyibi" } };
	public static void Describe(GameObject who, out string character, out string role, out string gender)
	{
		character = null; role = null; gender = "male";
		if (who.GetComponent<PlayerController>() != null) { character = "You"; role = "player"; return; }
		Body body = who.GetComponentInChildren<Body>();
		TrafficDriver driver = who.GetComponent<TrafficDriver>();
		if (driver != null) { role = driver.police ? "police" : "driver"; return; }
		if (who.GetComponent<TrafficOfficer>() != null || who.GetComponent<PoliceFoot>() != null) { role = "police"; return; }
		for (int i = 0; i < Names.GetLength(0); i++) if (who.name.Contains(Names[i, 0])) { character = Names[i, 1]; break; }
		if (character == "Nzola") { gender = "female"; role = "woman"; return; }
		if (character != null) { role = "man"; return; }
		if (body == null) { role = "driver"; return; }                     // (a car, taxi or wewa of the traffic)
		bool woman = MetaHumanCast.IsWoman(body);
		Pedestrian p = who.GetComponent<Pedestrian>();
		gender = woman || (p != null && p.carriesBasin) ? "female" : "male";
		role = p != null && p.carriesBasin ? "vendor_woman" : gender == "female" ? "woman" : "man";
	}

	// The voice of a character: kept for its whole life. A named person has their own voice; others share the voices that
	// fit what they do, then their gender. The pick is stable (the same person always has the same voice).
	public static string For(GameObject who, string role = null, string gender = null)
	{
		if (who == null || Usable.Count == 0) return null;
		int k = who.GetInstanceID();
		string id;
		if (chosen.TryGetValue(k, out id)) return id;
		string character, r, g; Describe(who, out character, out r, out g);
		if (role == null) role = r;
		if (gender == null) gender = g;
		Entry own = character == null ? null : Usable.Find(e => e.character == character);
		if (own != null) id = own.id;
		else
		{
			List<Entry> pool = Usable.FindAll(e => e.Speaks(role));
			if (pool.Count == 0) pool = Usable.FindAll(e => e.gender == gender);
			if (pool.Count == 0) return null;                              // (never a man's voice on a woman)
			id = pool[(int)((uint)k * 2654435761u >> 8) % pool.Count].id;
		}
		chosen[k] = id;
		return id;
	}

	// A named person's own voice ("Ya Kasongo", "Mama Nzola", "You"...), or null
	public static string OfCharacter(string name)
	{
		string c = name == "You" ? "You" : null;
		for (int i = 0; c == null && name != null && i < Names.GetLength(0); i++) if (name.Contains(Names[i, 0])) c = Names[i, 1];
		Entry e = c == null ? null : Usable.Find(x => x.character == c);
		return e != null ? e.id : null;
	}

	public static string NarratorVoice { get { Entry e = Usable.Find(x => x.Speaks("NARRATOR")); return e != null ? e.id : null; } }
	public static Entry Get(string id) { return Usable.Find(e => e.id == id); }

	public static void Forget() { usable = null; chosen.Clear(); }
}
