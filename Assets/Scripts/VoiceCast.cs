using System;
using System.Collections.Generic;
using UnityEngine;

// Version 20: the AI voice cast. Every character keeps one voice for the whole game.
// Voices live in Assets/Resources/Voices/AI/<voice id>/<line name>.wav and are listed in Resources/Voices/AI/cast.json.
// A voice is used ONLY when cast.json marks it approved (it sounds like real Kinois, judged by Joel and Kinois)
// AND license_ok (the model, its base model and its training data allow commercial game use, in writing).
// Until then the game uses Joel's recordings as before; they stay as a backup (and as an option in a later setting).
public static class VoiceCast
{
	[Serializable] public class Entry { public string id, gender, age, role; public bool approved, license_ok; }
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
				if (f != null && f.voices != null)
					foreach (Entry e in f.voices) if (e.approved && e.license_ok && !string.IsNullOrEmpty(e.id)) usable.Add(e);
			}
			return usable;
		}
	}

	public static bool HasAIVoices { get { return Usable.Count > 0; } }

	// The voice of a character: kept for its whole life. A role (police, vendor, wewa...) is matched first, then
	// gender, then any voice; the pick is stable (the same character always gets the same voice).
	public static string For(GameObject who, string role = null, string gender = null)
	{
		if (who == null || Usable.Count == 0) return null;
		int k = who.GetInstanceID();
		string id;
		if (chosen.TryGetValue(k, out id)) return id;
		List<Entry> pool = Usable.FindAll(e => role != null && e.role == role);
		if (pool.Count == 0) pool = Usable.FindAll(e => gender != null && e.gender == gender);
		if (pool.Count == 0) pool = Usable;
		int h = Mathf.Abs(who.name.GetHashCode() * 31 + k);
		id = pool[h % pool.Count].id;
		chosen[k] = id;
		return id;
	}

	public static void Forget() { usable = null; chosen.Clear(); }
}
