using System.Collections.Generic;
using UnityEngine;

// Version 20 (staging): people in the street talk to each other.
// A group of 2-4 standing people (PedestrianManager makes the groups) plays one conversation from
// Resources/street_conversations.tsv (tools/voice/street_conversations.tsv): the speaker turns to the others, gestures and
// (as a MetaHuman) shows the line's emotion on the face with the mouth moving; the listeners turn their heads to the
// speaker and react (a laugh, a nod, hands up). Close to you the line is spoken by its approved voice with a subtitle,
// through Voice.Say (the same rules as all voices: approved and licence-cleared only). Farther away it is just body language.
// Lines whose status is not "OK" (checked by a Kinois) are never used, except with -conversationDrafts for tests.
public class StreetConversation : MonoBehaviour
{
	public class ConvLine { public string conv, place, speaker, text, english, emotion, gesture; public int order; }
	static Dictionary<string, List<ConvLine>> all;
	public static bool Drafts;

	public static Dictionary<string, List<ConvLine>> All
	{
		get
		{
			if (all != null) return all;
			all = new Dictionary<string, List<ConvLine>>();
			Drafts = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-conversationDrafts") >= 0;
			var ta = Resources.Load<TextAsset>("street_conversations"); if (ta == null) return all;
			foreach (string row in ta.text.Split('\n'))
			{
				var c = row.TrimEnd('\r').Split('\t'); if (c.Length < 9 || c[0] == "conv") continue;
				if (c[8].Trim() != "OK" && !Drafts) continue;
				var l = new ConvLine { conv = c[0], place = c[1], order = int.Parse(c[2]), speaker = c[3], text = c[4], english = c[5], emotion = c[6], gesture = c[7] };
				List<ConvLine> list; if (!all.TryGetValue(l.conv, out list)) all[l.conv] = list = new List<ConvLine>();
				list.Add(l);
			}
			foreach (var list in all.Values) list.Sort((a, b) => a.order.CompareTo(b.order));
			return all;
		}
	}

	// pick a conversation that fits the place ("market", "taxi stop", "any street"...)
	public static List<ConvLine> Pick(string place, System.Random r)
	{
		var fit = new List<List<ConvLine>>();
		foreach (var kv in All) if (kv.Value[0].place == place || kv.Value[0].place == "any street") fit.Add(kv.Value);
		return fit.Count == 0 ? null : fit[r.Next(fit.Count)];
	}

	public Body[] people;               // the group, in speaker order (speaker names are matched to people by their order of first appearance)
	public string place = "any street";
	public float hearRange = 9f;        // closer than this: voice and subtitle; farther: body language only
	List<ConvLine> lines; readonly Dictionary<string, int> who = new Dictionary<string, int>();
	int index = -1; float lineEnd, nextConversation; Body speaking;
	static readonly System.Random rnd = new System.Random();

	void OnEnable() { nextConversation = Time.time + Random.Range(1f, 6f); }

	void Update()
	{
		if (people == null || people.Length < 2) return;
		if (lines == null)
		{
			if (Time.time < nextConversation) return;
			lines = Pick(place, rnd); if (lines == null) { enabled = false; return; }
			who.Clear(); index = -1; lineEnd = 0;
			foreach (var l in lines) if (!who.ContainsKey(l.speaker)) who[l.speaker] = Mathf.Min(who.Count, people.Length - 1);
		}
		if (Time.time < lineEnd) return;
		index++;
		if (index >= lines.Count) { lines = null; speaking = null; SetTalking(null, null); nextConversation = Time.time + Random.Range(8f, 25f); return; }
		var line = lines[index]; speaking = people[who[line.speaker]];
		float seconds = 0.9f + line.text.Length * 0.065f;   // a reading pace when there is no recording
		var cam = Camera.main;
		if (cam != null && speaking != null && (cam.transform.position - speaking.transform.position).sqrMagnitude < hearRange * hearRange && !Voice.Busy)
		{
			var sp = Voice.Say(speaking.gameObject, new Lingala.Line(line.text, line.english), false);
			if (sp != null && sp.CurrentClip != null) seconds = sp.CurrentClip.length + 0.25f;
		}
		lineEnd = Time.time + seconds;
		SetTalking(speaking, line);
	}

	void SetTalking(Body speaker, ConvLine line)
	{
		foreach (var b in people)
		{
			if (b == null || b.mh == null) continue;
			b.mh.talking = b == speaker;
			b.mh.mood = line == null ? MetaHumanMotion.Mood.Auto : b == speaker ? MoodOf(line.emotion)
				: line.emotion == "happy" ? MetaHumanMotion.Mood.Happy : MetaHumanMotion.Mood.Calm;
		}
	}
	static MetaHumanMotion.Mood MoodOf(string e) { return e == "angry" ? MetaHumanMotion.Mood.Angry : e == "happy" ? MetaHumanMotion.Mood.Happy : MetaHumanMotion.Mood.Calm; }

	// body language on top of the idle pose: the speaker gestures, everyone looks at the speaker
	void LateUpdate()
	{
		if (lines == null || speaking == null) return;
		float t = Time.time; var line = lines[Mathf.Clamp(index, 0, lines.Count - 1)];
		foreach (var b in people)
		{
			if (b == null || b.head == null || b.mh != null) continue;   // MetaHumans animate themselves (mood, mouth); simple bodies get the joints
			Vector3 to = (b == speaking ? Centre() : speaking.transform.position) - b.transform.position; to.y = 0;
			if (to.sqrMagnitude > 0.01f)
			{
				float yaw = Vector3.SignedAngle(b.transform.forward, to, Vector3.up);
				b.head.localRotation *= Quaternion.Euler(0, Mathf.Clamp(yaw, -60f, 60f) * 0.7f, 0);
				if (b.spine != null) b.spine.localRotation *= Quaternion.Euler(0, Mathf.Clamp(yaw, -60f, 60f) * 0.25f, 0);
			}
			if (b == speaking)
			{
				float g = Mathf.Sin(t * 3.1f) * 0.5f + 0.5f; bool big = line.emotion == "angry";
				if (b.rightShoulder != null) b.rightShoulder.localRotation *= Quaternion.Euler(-25f - g * (big ? 45f : 25f), 0, 8f);
				if (b.rightElbow != null) b.rightElbow.localRotation *= Quaternion.Euler(-40f - g * 30f, 0, 0);
				if (big && b.leftShoulder != null) b.leftShoulder.localRotation *= Quaternion.Euler(-20f - (1f - g) * 40f, 0, -8f);
				b.head.localRotation *= Quaternion.Euler(Mathf.Sin(t * 5.3f) * 4f, 0, 0);   // nodding with the words
			}
			else if (line.emotion == "happy" && Mathf.Repeat(t + b.GetInstanceID() * 0.37f, 4f) < 0.6f)
			{
				if (b.spine != null) b.spine.localRotation *= Quaternion.Euler(-6f, 0, 0);   // laughing: leaning back
			}
		}
	}
	Vector3 Centre() { Vector3 c = Vector3.zero; int n = 0; foreach (var b in people) if (b != null) { c += b.transform.position; n++; } return n > 0 ? c / n : transform.position; }
}
