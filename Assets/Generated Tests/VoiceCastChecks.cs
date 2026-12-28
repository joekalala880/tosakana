using System.Collections.Generic;
using System.Text;
using UnityEngine;

// The AI voice cast, checked with invented voices (short silent clips): who gets which voice, story lines in the voice of
// whoever says them, and Joel's recordings only as a backup. Run() returns what is wrong ("" = all fine).
public static class VoiceCastChecks
{
	static readonly List<GameObject> made = new List<GameObject>();
	static StringBuilder bad; static int count;

	static VoiceCast.Entry V(string id, string gender, string character, bool ok, params string[] speaks)
	{ return new VoiceCast.Entry { id = id, gender = gender, character = character, speaks = speaks, approved = ok, license_ok = true }; }
	static GameObject New(string name) { GameObject g = new GameObject(name); made.Add(g); return g; }
	static void Clip(string voice, Lingala.Line l) { string k = "AI/" + voice + "/" + l.Key; Voice.PutForTest(k, AudioClip.Create(k, 2400, 1, 24000, false)); }
	static string ClipOf(VoiceSpeaker s) { return s != null && s.CurrentClip != null ? s.CurrentClip.name : "none"; }
	static void Same(string what, object want, object got) { count++; if (!Equals(want, got)) bad.AppendLine(what + ": wanted " + (want ?? "nothing") + ", got " + (got ?? "nothing")); }
	static void Fresh(params VoiceCast.Entry[] cast) { Voice.ForgetRecordings(); Voice.QuietUntil = 0f; Voice.Talking = null; VoiceCast.UseForTest(cast); }

	public static string Run()
	{
		bad = new StringBuilder(); count = 0; New("ears").AddComponent<AudioListener>();
		VoiceCast.Entry[] cast = { V("joel", "male", "You", true, "player"), V("kasongo", "male", "Kasongo", true, "man"), V("mama", "female", "Nzola", true, "woman", "vendor_woman"),
			V("cop", "male", null, true, "police"), V("cab", "male", null, true, "driver"), V("nar", "female", null, true, "NARRATOR"), V("notyet", "male", null, false, "man", "police") };

		Fresh(cast);
		Same("Ya Kasongo", "kasongo", VoiceCast.For(New("Ya Kasongo"))); Same("Mama Nzola", "mama", VoiceCast.For(New("Mama Nzola")));
		Same("a car in the traffic", "cab", VoiceCast.For(New("Taxi 12"))); Same("police", "cop", VoiceCast.For(New("someone"), "police"));
		Same("narrator", "nar", VoiceCast.NarratorVoice); Same("you", "joel", VoiceCast.OfCharacter("You")); Same("unknown name", null, VoiceCast.OfCharacter("Somebody"));
		int wrong = 0; for (int i = 0; i < 40; i++) if (VoiceCast.For(New("p" + i), "man", "male") == "notyet") wrong++;
		Same("a voice that is not approved is never used", 0, wrong);
		GameObject same = New("same"); Same("one person keeps one voice", VoiceCast.For(same, "man", "male"), VoiceCast.For(same, "man", "male"));

		// a story line in the voice of whoever says it, whoever stands there
		Lingala.Line l = new Lingala.Line("Malamu mingi! Okomi mwana ya Kin solo.", "");
		Clip("kasongo", l); Clip("mama", l);
		Same("his line, her body", "AI/kasongo/" + l.Key, ClipOf(Voice.SayAs(New("Mama Nzola"), l, "Ya Kasongo")));
		Same("no voice and no recording: silent", null, Voice.SayAs(New("Bozi"), new Lingala.Line("Eloko oyo ezali te mpo na test.", ""), "Bozi"));

		Fresh(cast); l = Lingala.PlayerSays[0]; Clip("cab", l); Clip("mama", l);
		Same("same gender before Joel's recording", "AI/cab/" + l.Key, Voice.ClipFor(l, "cop").name);
		Clip("nar", Lingala.Busted); Voice.Narrator.voiceId = null; Voice.SayToYou(Lingala.Busted);
		Same("the narrator", "AI/nar/" + Lingala.Busted.Key, ClipOf(Voice.Narrator));

		Fresh(V("notyet", "male", "Kasongo", false, "man"));
		Same("nothing approved: no AI voices", false, VoiceCast.HasAIVoices); Same("nothing approved: Ya Kasongo", null, VoiceCast.For(New("Ya Kasongo")));
		Same("nothing approved: Joel's recording plays", "mbote", Voice.ClipFor(l, null).name);

		if (Voice.Narrator != null) Object.DestroyImmediate(Voice.Narrator.gameObject);
		foreach (GameObject g in made) Object.DestroyImmediate(g);
		made.Clear(); Voice.ForgetRecordings(); Voice.QuietUntil = 0f; Voice.Talking = null;
		Debug.Log("TOSAKANA-VOICECAST " + count + " checks" + (bad.Length == 0 ? ", all fine" : ", wrong:\n" + bad));
		return bad.ToString();
	}
}
