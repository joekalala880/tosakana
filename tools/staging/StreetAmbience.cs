using System.Collections.Generic;
using UnityEngine;

// Version 20 (staging): the sound of Kinshasa's streets, all made in code (0 bytes of download, no recordings, no songs).
//  - Beds that follow the listener: traffic rumble (busier on big roads), crowd murmur (markets, stops), night insects and
//    frogs (near the river), rain on tin roofs.
//  - Things placed in the world: bar speakers playing our own rumba / sebene loops (guitar by Karplus-Strong, bass,
//    drums; every bar gets its own original loop from a seed), generators humming, horns, wewas buzzing past.
// The murmur is not words: it is a voice-like noise shaped by moving vowel formants (a, e, ɛ, i, o, ɔ, u, the vowels of
// Lingala), so a crowd sounds like a crowd without any recorded speech. Real lines come from the approved voices only.
public static class StreetAmbience
{
	public const int Rate = 44100;
	static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

	static AudioClip Clip(string name, float[] data, bool keep = true)
	{
		var c = AudioClip.Create(name, data.Length, 1, Rate, false); c.SetData(data, 0);
		if (keep) { c.hideFlags = HideFlags.DontUnloadUnusedAsset; clips[name] = c; }
		return c;
	}
	static bool Cached(string name, out AudioClip c) { return clips.TryGetValue(name, out c) && c != null; }

	// seamless loop: crossfade the last half second into the start
	static float[] Loopable(float[] a, float fade = 0.5f)
	{
		int f = (int)(fade * Rate); int n = a.Length - f; var o = new float[n];
		for (int i = 0; i < n; i++) o[i] = a[i];
		for (int i = 0; i < f; i++) { float t = i / (float)f; o[i] = a[n + i] * (1f - t) + a[i] * t; }
		return o;
	}
	static void Normalize(float[] a, float peak) { float m = 1e-6f; foreach (float x in a) m = Mathf.Max(m, Mathf.Abs(x)); float k = peak / m; for (int i = 0; i < a.Length; i++) a[i] *= k; }

	// ---------- beds ----------
	// Traffic: brown noise rumble, a slow swell of engines, tyre hiss, and the odd distant horn
	public static AudioClip Traffic(int seed = 1)
	{
		AudioClip c; if (Cached("traffic" + seed, out c)) return c;
		var r = new System.Random(seed); int n = Rate * 20; var a = new float[n]; float brown = 0, hiss = 0, lp = 0;
		for (int i = 0; i < n; i++)
		{
			float w = (float)r.NextDouble() * 2f - 1f; brown = Mathf.Clamp(brown + w * 0.02f, -1f, 1f) * 0.998f;
			hiss = hiss * 0.6f + w * 0.4f;
			float t = i / (float)Rate; float swell = 0.6f + 0.4f * Mathf.Sin(t * 0.31f) * Mathf.Sin(t * 0.13f + 1f);
			float engine = Mathf.Sin(t * 2f * Mathf.PI * (38f + 6f * Mathf.Sin(t * 0.4f))) * 0.15f * swell;
			lp += (brown * swell + engine - lp) * 0.08f;
			a[i] = lp * 0.9f + hiss * 0.025f * swell;
		}
		// distant horns (short, two-tone, muffled)
		for (int k = 0; k < 7; k++)
		{
			int at = r.Next(n - Rate); float f = 380f + (float)r.NextDouble() * 160f, len = 0.15f + (float)r.NextDouble() * 0.5f;
			for (int i = 0; i < len * Rate; i++) { float t = i / (float)Rate, env = Mathf.Min(1f, t * 40f) * Mathf.Min(1f, (len - t) * 30f); a[at + i] += (Mathf.Sign(Mathf.Sin(t * f * 6.283f)) + Mathf.Sign(Mathf.Sin(t * f * 1.26f * 6.283f))) * 0.03f * env; }
		}
		Normalize(a, 0.5f); return Clip("traffic" + seed, Loopable(a));
	}

	// Crowd murmur: many "voices" of formant-filtered pulses with Lingala vowel targets and syllable rhythm
	static readonly float[,] Vowels = { { 800, 1200 }, { 400, 2200 }, { 550, 1850 }, { 280, 2500 }, { 450, 900 }, { 600, 950 }, { 320, 800 } };
	public static AudioClip Murmur(int voices = 14, int seed = 3)
	{
		AudioClip c; string key = "murmur" + voices + "_" + seed; if (Cached(key, out c)) return c;
		var r = new System.Random(seed); int n = Rate * 16; var a = new float[n];
		for (int v = 0; v < voices; v++)
		{
			bool woman = r.NextDouble() < 0.5; float f0 = woman ? 190f + (float)r.NextDouble() * 50f : 105f + (float)r.NextDouble() * 35f;
			float gain = 0.3f + (float)r.NextDouble() * 0.7f, phase = 0; int i = r.Next(Rate * 2);
			// resonators (two formants) as simple two-pole filters
			float y1a = 0, y2a = 0, y1b = 0, y2b = 0;
			while (i < n)
			{
				// a phrase of 3-9 syllables, then a pause (people take turns)
				int syl = 3 + r.Next(7);
				for (int s = 0; s < syl && i < n; s++)
				{
					int vi = r.Next(7); float F1 = Vowels[vi, 0] * (woman ? 1.15f : 1f), F2 = Vowels[vi, 1] * (woman ? 1.12f : 1f);
					int len = (int)(Rate * (0.11f + (float)r.NextDouble() * 0.12f)); float pitch = f0 * (1f + 0.15f * (float)(r.NextDouble() - 0.4));
					float ra = Mathf.Exp(-Mathf.PI * 90f / Rate), rb = Mathf.Exp(-Mathf.PI * 120f / Rate);
					float ca = 2f * ra * Mathf.Cos(2f * Mathf.PI * F1 / Rate), cb = 2f * rb * Mathf.Cos(2f * Mathf.PI * F2 / Rate);
					for (int k = 0; k < len && i < n; k++, i++)
					{
						phase += pitch / Rate; float src = phase >= 1f ? 1f : 0f; if (phase >= 1f) phase -= 1f;
						src += ((float)r.NextDouble() - 0.5f) * 0.05f;   // breath
						float env = Mathf.Sin(Mathf.PI * k / len);
						float ya = src + ca * y1a - ra * ra * y2a; y2a = y1a; y1a = ya;
						float yb = src + cb * y1b - rb * rb * y2b; y2b = y1b; y1b = yb;
						a[i] += (ya * 0.6f + yb * 0.4f) * env * gain * 0.01f;
					}
				}
				i += (int)(Rate * (0.3f + (float)r.NextDouble() * 2.2f));
			}
		}
		// a room of people is muffled by distance: low-pass, and a little noise floor
		float lp = 0; for (int i = 0; i < n; i++) { lp += (a[i] - lp) * 0.25f; a[i] = lp + ((float)r.NextDouble() - 0.5f) * 0.004f; }
		Normalize(a, 0.45f); return Clip(key, Loopable(a));
	}

	// Night: crickets (fast chirps ~4.5 kHz) and frogs (low croaks) - near the river and in the green communes
	public static AudioClip Night(bool frogs, int seed = 5)
	{
		AudioClip c; string key = "night" + frogs + seed; if (Cached(key, out c)) return c;
		var r = new System.Random(seed); int n = Rate * 12; var a = new float[n];
		for (int k = 0; k < 9; k++)   // crickets
		{
			float f = 4000f + (float)r.NextDouble() * 1200f, rate = 12f + (float)r.NextDouble() * 10f, g = 0.2f + (float)r.NextDouble() * 0.5f; float off = (float)r.NextDouble();
			for (int i = 0; i < n; i++) { float t = i / (float)Rate; float gate = Mathf.Repeat(t * rate + off, 1f) < 0.35f ? 1f : 0f; float burst = Mathf.Repeat(t * 0.7f + off, 1f) < 0.6f ? 1f : 0f; a[i] += Mathf.Sin(t * f * 6.283f) * gate * burst * g * 0.05f; }
		}
		if (frogs)
			for (int k = 0; k < 40; k++)
			{
				int at = r.Next(n - Rate); float f = 180f + (float)r.NextDouble() * 220f, len = 0.08f + (float)r.NextDouble() * 0.15f;
				for (int i = 0; i < len * Rate; i++) { float t = i / (float)Rate; a[at + i] += Mathf.Sin(t * f * 6.283f + 3f * Mathf.Sin(t * 40f * 6.283f)) * Mathf.Sin(Mathf.PI * t / len) * 0.12f; }
			}
		Normalize(a, 0.35f); return Clip(key, Loopable(a));
	}

	// Rain on corrugated tin roofs: hiss plus many small metallic pings
	public static AudioClip Rain(float heavy = 0.7f, int seed = 7)
	{
		AudioClip c; string key = "rain" + heavy + seed; if (Cached(key, out c)) return c;
		var r = new System.Random(seed); int n = Rate * 10; var a = new float[n]; float lp = 0, hp = 0;
		for (int i = 0; i < n; i++) { float w = (float)r.NextDouble() * 2f - 1f; lp += (w - lp) * 0.35f; hp = w - lp; a[i] = (lp * 0.5f + hp * 0.15f) * heavy * 0.4f; }
		int drops = (int)(900 * heavy);
		for (int k = 0; k < drops; k++)
		{
			int at = r.Next(n - 4000); float f = 1800f + (float)r.NextDouble() * 4000f, g = (float)r.NextDouble() * 0.12f;
			for (int i = 0; i < 1500; i++) { float t = i / (float)Rate; a[at + i] += Mathf.Sin(t * f * 6.283f) * Mathf.Exp(-t * 90f) * g; }
		}
		Normalize(a, 0.5f); return Clip(key, Loopable(a));
	}

	// ---------- emitters ----------
	// Bar music: our own rumba / sebene loop. Two guitars (Karplus-Strong plucks: a lead playing fast arpeggios and a
	// rhythm guitar), bass on the root, kick / snare / hi-hat in a 4/4 rumba feel. 8 bars, made from the seed, so every bar
	// in the city plays something different - and nothing is copied from any song.
	public static AudioClip BarMusic(int seed)
	{
		AudioClip c; string key = "bar" + seed; if (Cached(key, out c)) return c;
		var r = new System.Random(seed); float bpm = 118f + r.Next(20); float beat = 60f / bpm; int bars = 8; int n = (int)(bars * 4 * beat * Rate); var a = new float[n];
		int[] scale = { 0, 2, 4, 5, 7, 9, 11, 12, 14, 16 };
		float root = 196f * Mathf.Pow(2f, r.Next(7) / 12f);   // somewhere from G3
		int[][] progs = { new[] { 0, 3, 4, 3 }, new[] { 0, 4, 3, 4 }, new[] { 0, 3, 0, 4 }, new[] { 0, 5, 3, 4 } };   // I-IV-V-IV and friends, major keys
		int[] prog = progs[r.Next(progs.Length)];
		for (int bar = 0; bar < bars; bar++)
		{
			int deg = prog[bar % 4]; float chordRoot = root * Mathf.Pow(2f, scale[deg] / 12f);
			float barT = bar * 4 * beat;
			// bass: root on 1, fifth on the "and" of 2, root on 3, passing note on 4
			Pluck(a, barT, chordRoot / 2f, 0.9f, 0.22f, 0.996f);
			Pluck(a, barT + beat * 1.5f, chordRoot * 1.5f / 2f, 0.7f, 0.22f, 0.996f);
			Pluck(a, barT + beat * 2f, chordRoot / 2f, 0.8f, 0.22f, 0.996f);
			Pluck(a, barT + beat * 3.5f, chordRoot * Mathf.Pow(2f, 2f / 12f) / 2f, 0.6f, 0.2f, 0.995f);
			// rhythm guitar: chord stabs on the off-beats
			for (int k = 0; k < 4; k++)
				foreach (int iv in new[] { 0, 4, 7 }) Pluck(a, barT + beat * (k + 0.5f) + iv * 0.004f, chordRoot * Mathf.Pow(2f, iv / 12f), 0.25f, 0.12f, 0.99f);
			// lead guitar: sebene-style running arpeggio in sixteenths (a pattern chosen per bar)
			int pat = r.Next(3);
			for (int s = 0; s < 16; s++)
			{
				int step = pat == 0 ? new[] { 0, 2, 4, 7, 4, 2, 4, 7 }[s % 8] : pat == 1 ? new[] { 7, 4, 2, 0, 2, 4, 7, 9 }[s % 8] : new[] { 0, 4, 2, 7, 4, 9, 7, 4 }[s % 8];
				float f = chordRoot * 2f * Mathf.Pow(2f, (scale[Mathf.Min(step, 9)] - scale[0]) / 12f);
				Pluck(a, barT + s * beat / 4f, f, 0.32f + (s % 4 == 0 ? 0.1f : 0f), 0.1f, 0.993f);
			}
			// drums: kick on 1 and 3, snare on the 4 "and" (rumba), hi-hat sixteenths
			for (int k = 0; k < 4; k++)
			{
				if (k % 2 == 0) Kick(a, barT + k * beat);
				for (int s = 0; s < 4; s++) Hat(a, barT + k * beat + s * beat / 4f, s == 2 ? 0.5f : 0.25f, r);
			}
			Snare(a, barT + beat * 3.5f, r); if (bar % 2 == 1) Snare(a, barT + beat * 1.5f, r);
		}
		Normalize(a, 0.6f); return Clip(key, a);
	}
	static void Pluck(float[] a, float at, float f, float g, float len, float decay)
	{
		int start = (int)(at * Rate); int period = Mathf.Max(2, (int)(Rate / f)); var buf = new float[period]; var rr = new System.Random((int)(f * 100) + start);
		for (int i = 0; i < period; i++) buf[i] = (float)rr.NextDouble() * 2f - 1f;
		int total = (int)(len * 6f * Rate); int idx = 0;
		for (int i = 0; i < total && start + i < a.Length; i++)
		{
			int nx = (idx + 1) % period; float v = buf[idx]; buf[idx] = (buf[idx] + buf[nx]) * 0.5f * decay; idx = nx;
			a[start + i] += v * g * 0.3f;
		}
	}
	static void Kick(float[] a, float at) { int s = (int)(at * Rate); for (int i = 0; i < 0.25f * Rate && s + i < a.Length; i++) { float t = i / (float)Rate; a[s + i] += Mathf.Sin(6.283f * (55f * t + 60f * (1f - Mathf.Exp(-t * 30f)) / 30f)) * Mathf.Exp(-t * 14f) * 0.5f; } }
	static void Snare(float[] a, float at, System.Random r) { int s = (int)(at * Rate); for (int i = 0; i < 0.18f * Rate && s + i < a.Length; i++) { float t = i / (float)Rate; a[s + i] += (((float)r.NextDouble() * 2f - 1f) * 0.7f + Mathf.Sin(t * 190f * 6.283f) * 0.3f) * Mathf.Exp(-t * 22f) * 0.25f; } }
	static void Hat(float[] a, float at, float g, System.Random r) { int s = (int)(at * Rate); float prev = 0; for (int i = 0; i < 0.04f * Rate && s + i < a.Length; i++) { float w = (float)r.NextDouble() * 2f - 1f; float hp = w - prev; prev = w; a[s + i] += hp * Mathf.Exp(-i / (float)Rate * 90f) * g * 0.08f; } }

	// Generator (the city's backup power): 50 Hz and harmonics, a little uneven
	public static AudioClip Generator()
	{
		AudioClip c; if (Cached("generator", out c)) return c;
		var r = new System.Random(11); int n = Rate * 4; var a = new float[n];
		for (int i = 0; i < n; i++) { float t = i / (float)Rate; float wob = 1f + 0.01f * Mathf.Sin(t * 6.283f * 0.7f); a[i] = (Mathf.Sin(t * 50f * wob * 6.283f) * 0.5f + Mathf.Sin(t * 100f * wob * 6.283f) * 0.3f + Mathf.Sin(t * 150f * 6.283f) * 0.15f + Mathf.Sign(Mathf.Sin(t * 25f * 6.283f)) * 0.08f + ((float)r.NextDouble() - 0.5f) * 0.1f); }
		Normalize(a, 0.4f); return Clip("generator", Loopable(a, 0.2f));
	}

	// A wewa two-stroke: buzzy, rising when it pulls away (play on a moving AudioSource for the Doppler)
	public static AudioClip Wewa()
	{
		AudioClip c; if (Cached("wewa", out c)) return c;
		var r = new System.Random(13); int n = Rate * 3; var a = new float[n]; float ph = 0, lp = 0;
		for (int i = 0; i < n; i++) { float t = i / (float)Rate; float f = 90f + 25f * Mathf.Sin(t * 1.3f); ph += f / Rate; float saw = (ph % 1f) * 2f - 1f; float pop = (ph % 1f) < 0.08f ? 1f : 0f; lp += ((saw * 0.6f + pop * 0.8f + ((float)r.NextDouble() - 0.5f) * 0.3f) - lp) * 0.3f; a[i] = lp; }
		Normalize(a, 0.5f); return Clip("wewa", Loopable(a, 0.2f));
	}

	// ---------- helpers for the game ----------
	// A looping 3D source (bars, generators, markets): logarithmic rolloff, max distance in metres
	public static AudioSource Emitter(Transform at, AudioClip clip, float volume, float maxDistance)
	{
		var s = at.gameObject.AddComponent<AudioSource>(); s.clip = clip; s.loop = true; s.spatialBlend = 1f; s.volume = volume;
		s.rolloffMode = AudioRolloffMode.Logarithmic; s.minDistance = maxDistance * 0.08f; s.maxDistance = maxDistance; s.dopplerLevel = 0.6f;
		s.time = Random.value * clip.length; s.Play(); return s;
	}
}

// The listener's beds: crossfades traffic / murmur / night / rain by what is around (the game sets the inputs every frame)
public class AmbienceMixer : MonoBehaviour
{
	[Range(0, 1)] public float traffic = 0.6f, crowd = 0.3f, night, nearRiver, rain;
	AudioSource sTraffic, sCrowd, sNight, sRain;
	void Start()
	{
		sTraffic = Bed(StreetAmbience.Traffic()); sCrowd = Bed(StreetAmbience.Murmur()); sNight = Bed(StreetAmbience.Night(true)); sRain = Bed(StreetAmbience.Rain());
	}
	AudioSource Bed(AudioClip c) { var s = gameObject.AddComponent<AudioSource>(); s.clip = c; s.loop = true; s.spatialBlend = 0f; s.volume = 0f; s.time = Random.value * c.length; s.Play(); return s; }
	void Update()
	{
		float k = 1f - Mathf.Exp(-Time.deltaTime * 1.5f);   // smooth over about a second
		sTraffic.volume = Mathf.Lerp(sTraffic.volume, traffic * 0.5f * (1f - rain * 0.3f), k);
		sCrowd.volume = Mathf.Lerp(sCrowd.volume, crowd * 0.4f * (1f - night * 0.5f) * (1f - rain * 0.6f), k);
		sNight.volume = Mathf.Lerp(sNight.volume, night * (0.25f + nearRiver * 0.3f) * (1f - rain), k);
		sRain.volume = Mathf.Lerp(sRain.volume, rain * 0.6f, k);
	}
}
