using System.Collections.Generic;
using UnityEngine;

// Plays the Lingala lines out loud.
// Your recordings live in Assets/Resources/Voices/<line name>.wav (make them with Tools > Tosakana > Record Voices).
// A computer voice can live in Assets/Resources/Voices/Computer/<line name>.wav.
// Version 20: approved AI voices (VoiceCast) come first, each character keeping its own voice; Joel's recordings are
// the backup when no approved AI voice has the line.
// A line you did not record stays quiet (no fake voice). Only one voice talks at a time.
public static class Voice
{
	static readonly Dictionary<string, AudioClip> recordings = new Dictionary<string, AudioClip>();
	static VoiceSpeaker narrator;

	public static AudioClip Recording(Lingala.Line line)
	{
		string key = line.Key;
		AudioClip clip;
		if (!recordings.TryGetValue(key, out clip))
		{
			clip = Resources.Load<AudioClip>("Voices/" + key);
			if (clip == null)
				clip = Resources.Load<AudioClip>("Voices/Computer/" + key);
			recordings[key] = clip;
		}
		return clip;
	}

	// Version 20: the line in this character's AI voice, else Joel's recording / the computer voice
	public static AudioClip ClipFor(Lingala.Line line, string voiceId)
	{
		if (!string.IsNullOrEmpty(voiceId))
		{
			string k = "AI/" + voiceId + "/" + line.Key;
			AudioClip ai = AIClip(k);
			if (ai != null) return ai;
			// this voice does not have the line: someone else of the same gender says it, before Joel's recording does
			VoiceCast.Entry me = VoiceCast.Get(voiceId);
			if (me != null)
				foreach (VoiceCast.Entry e in VoiceCast.Usable)
					if (e != me && e.gender == me.gender && (ai = AIClip("AI/" + e.id + "/" + line.Key)) != null) return ai;
		}
		return Recording(line);
	}

	static AudioClip AIClip(string k)
	{
		AudioClip ai;
		if (!recordings.TryGetValue(k, out ai)) { ai = Resources.Load<AudioClip>("Voices/" + k); recordings[k] = ai; }
		return ai;
	}

	// A story line: always in the voice of the person whose line it is, even when someone else stands in the picture.
	// Returns null (and says nothing) when there is neither an AI voice nor a recording for it.
	public static VoiceSpeaker SayAs(GameObject who, Lingala.Line line, string character)
	{
		string voice = VoiceCast.OfCharacter(character);
		if (who == null || ClipFor(line, voice) == null) return null;
		VoiceSpeaker speaker = who.GetComponent<VoiceSpeaker>();
		if (speaker == null) speaker = who.AddComponent<VoiceSpeaker>();
		speaker.Speak(line, true, voice);
		return speaker;
	}

	public static void PutForTest(string name, AudioClip clip) { recordings[name] = clip; }   // (for the checks)

	public static bool HasRecording(Lingala.Line line) { return Recording(line) != null; }
	public static void ForgetRecordings() { recordings.Clear(); VoiceCast.Forget(); }

	// Someone (a person, a car, you) says a line. The sound comes from where they are.
	// important (the default) = a reaction to what you do (hit, police, answers, horns): it waits its turn and is never skipped.
	// important = false (people saying hello as you walk by): only said when nobody else is talking and you are close.
	public static VoiceSpeaker Say(GameObject who, Lingala.Line line, bool important = true)
	{
		VoiceSpeaker speaker = who.GetComponent<VoiceSpeaker>();
		if (speaker == null)
			speaker = who.AddComponent<VoiceSpeaker>();
		speaker.Speak(line, important || who.GetComponent<PlayerController>() != null);
		return speaker;
	}

	// A voice you hear the same everywhere (the customer's blessing, the police "Bakangi yo!")
	public static VoiceSpeaker Narrator
	{
		get
		{
			if (narrator == null)
			{
				GameObject go = new GameObject("Narrator Voice");
				narrator = go.AddComponent<VoiceSpeaker>();
				narrator.MakeFlat();
			}
			return narrator;
		}
	}

	// important = false: only if nobody is talking (used for the commune welcomes, so they never interrupt a blessing or BUSTED)
	public static void SayToYou(Lingala.Line line, bool important = true)
	{
		Narrator.Speak(line, important);
	}

	// One voice at a time in the whole city
	public static VoiceSpeaker Talking;
	public static float QuietUntil;
	public static bool Busy { get { return (Talking != null && Talking.Speaking) || Time.time < QuietUntil; } }
	// V20p: background talk (greetings, street cries, horns' shouts) never blocks a line for you. Only an important line
	// (you, answers to you, the story, police, hits) makes an important line wait; a background line is cut off for it.
	public static bool QuietImportant;
	public static bool BusyImportant { get { return ((Talking != null && Talking.Speaking) || Time.time < QuietUntil) && QuietImportant; } }
	public static int CutOff;   // background lines cut off for an important one (for the checks)
}

// Put on anything that talks: with their AI voice once voices are approved, until then with your recordings.
public class VoiceSpeaker : MonoBehaviour
{
	public string LastLingala { get; private set; }
	public float LastTime { get; private set; }
	public bool LastWasRecording { get; private set; }
	public AudioClip CurrentClip { get { return source != null ? source.clip : null; } }
	public bool Speaking { get { return source != null && source.isPlaying; } }

	AudioSource source;

	void Awake()
	{
		source = gameObject.AddComponent<AudioSource>();
		source.playOnAwake = false;
		source.spatialBlend = 1f;
		source.rolloffMode = AudioRolloffMode.Linear;
		source.minDistance = 4f;
		source.maxDistance = 45f;
		source.volume = 1f;
		source.pitch = 1f;
	}

	// The narrator is heard the same everywhere
	public string voiceId;           // Version 20: this character's AI voice (VoiceCast), chosen the first time it speaks
	public string role, gender;      // optional hints for the cast: "police", "vendor", "wewa"...; "male" / "female"
	bool isNarrator;

	public void MakeFlat()
	{
		isNarrator = true;
		if (source == null) Awake();
		source.spatialBlend = 0f;
		source.pitch = 1f;
	}

	Lingala.Line waiting;
	string waitingVoice;
	bool currentImportant;
	bool hasWaiting;
	float waitUntil;

	public void Speak(Lingala.Line line, bool important, string asVoice = null)
	{
		if (source == null) Awake();
		if (voiceId == null) voiceId = isNarrator ? VoiceCast.NarratorVoice : VoiceCast.For(gameObject, role, gender);
		string use = asVoice ?? voiceId;
		AudioClip clip = Voice.ClipFor(line, use);
		bool busy = important ? Voice.BusyImportant : Voice.Busy;
		// A small line that can't be said now (someone else is talking, or you are far) is just skipped
		if (!important && (clip == null || busy || (source.spatialBlend > 0.5f && TooFar(30f))))
			return;
		LastWasRecording = clip != null;
		LastLingala = line.lingala;
		LastTime = Time.time;
		if (clip == null)
			return;
		currentImportant = important;
		if (source.spatialBlend > 0.5f && TooFar(45f))
			return;                      // too far to hear anyway
		if (!busy && important && Voice.Busy && Voice.Talking != null && Voice.Talking != this && Voice.Talking.Speaking)
		{
			Voice.Talking.source.Stop(); Voice.CutOff++;    // a background line gives way at once
		}
		if (busy)
		{
			waiting = line; waitingVoice = use;   // wait for the other voice to finish, then talk
			hasWaiting = true;
			waitUntil = Time.time + (source.spatialBlend > 0.5f ? 4f : 8f);
			return;
		}
		Play(clip);
	}

	bool TooFar(float meters)
	{
		TosakanaGame game = TosakanaGame.Instance;
		return game != null && game.Focus != null && Vector3.Distance(game.Focus.position, transform.position) > meters;
	}

	void Play(AudioClip clip)
	{
		source.Stop();
		source.clip = clip;
		source.volume = GameSettings.Voices;   // Version 15: the Voices setting
		source.Play();
		Voice.Talking = this;
		Voice.QuietImportant = currentImportant;
		Voice.QuietUntil = Time.time + clip.length + 0.4f;   // a short pause between voices
	}

	void Update()
	{
		if (!hasWaiting)
			return;
		if (Time.time > waitUntil)
			hasWaiting = false;
		else if (!(currentImportant ? Voice.BusyImportant : Voice.Busy))
		{
			if (currentImportant && Voice.Talking != null && Voice.Talking != this && Voice.Talking.Speaking) { Voice.Talking.source.Stop(); Voice.CutOff++; }
			AudioClip clip = Voice.ClipFor(waiting, waitingVoice);
			hasWaiting = false;
			if (clip != null) Play(clip);
		}
	}
}
