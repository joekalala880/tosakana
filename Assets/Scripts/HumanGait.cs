using UnityEngine;

// V20p: how people walk, jog, sprint, start, stop and turn. Our own animation, made in code from how real people move:
// step length and steps per minute for each speed, how long each foot stays on the ground, the roll from heel to toe,
// the hips rising and falling over the standing leg, the shoulders turning against the hips, the arms swinging with a little
// delay. (Before: one slow walk clip, played 1.8 times faster and mixed with a jog. In between, the feet slid and the body
// floated, like an astronaut.)
//
// The main idea: a foot on the ground is PLANTED at one place in the world. It does not move until it lifts. The body travels
// over it. The other foot swings to the place where the body will be when it lands, and that place is looked up on the real
// ground (a curb, a stair, a slope, a dirt road), so there is nothing left to slide or float.
//
// MetaHumanMotion owns one of these per person and mixes it with the clips (fighting, sitting, selling...).
public class HumanGait
{
	// ---------- the person's own way of walking ----------
	public float stride = 1f, armSwing = 1f, sway = 1f, bounce = 1f, lean = 0f, tempo = 1f;
	public bool woman;
	public bool airborne;            // jumping or falling (the player)
	public float seed;
	public Vector3 aside; Vector3 lastAside;   // how far the body is shown away from where the person really is (the step into a punch): not walking
	public static float FoldMin = 0.45f, FoldSoft = 0.15f, FoldLow = 0.40f;   // parts of the leg's length
	public float upper = 1f;         // 0 = keep the arms and back of the clip (carrying a basin, fists up)

	class Leg
	{
		public float full, mixed;   // (for the film test: how far the leg is stretched, how much of it is this gait)
		public Transform thigh, calf, foot, toe;
		public Quaternion thigh0, calf0, foot0, toe0;       // resting, seen from the root
		public Vector3 hip0, knee0, ankle0;
		public float side, ball, heel, high, joint;                // the foot: ankle to ball, ankle to heel, ankle above the ground
		// now
		public bool planted; public Vector3 at; public float yaw; public Vector3 normal = Vector3.up;   // the ground under the ankle, where this foot is
		public float u, pitch, dur; public Vector3 from; public float fromPitch; public bool stepping;  // in the air
		public float lift; public Vector3 goal; public float goalYaw; public Vector3 goalNormal = Vector3.up;
		public float knee; public Vector3 ankle; public Quaternion rot; public float spin, spinAt;   // how far the foot in the air still has to turn (it goes on the same way round, never the other way in one moment)
		public float p, toeBend, off;   // off: the moment in the cycle when it left the ground (its swing is measured from there, whatever the speed does)
	}
	bool rush;   // both feet left the ground early: the next one comes down a little sooner
	bool hasten; float shown, swRun, swStrike, swAmount;   // the speed that arms, hips and back show, and the shape of a step in the air: after running into a wall they need a moment to calm down
	class Arm { public Transform clav, up, low, hand; public Quaternion clav0, up0, low0, hand0; public Vector3 upDir, lowDir; public float side; }

	readonly Transform root;
	readonly Leg[] legs = new Leg[2]; readonly Arm[] arms = new Arm[2];
	readonly Transform hips; readonly Transform[] back = new Transform[5]; readonly Quaternion[] back0 = new Quaternion[5];   // spine, chest, upper chest, neck, head
	readonly Quaternion hips0; readonly Vector3 hipsAt; readonly float legLen;
	readonly Transform[] all; readonly Quaternion[] was;
	public bool Ready { get; private set; }

	float phase, body, moveW, pelvisV; bool moving; Vector3 vel, lastVel, accel; float yawRate, lastYaw; bool fresh = true;
	float baseY, pelvisY, dip, dipV, slope, idleT, standSide = 1f, standNow; Vector3 lastRoot; float still, airT;
	public float Phase { get { return phase; } }
	public float Speed { get { return vel.magnitude; } }
	public bool Planted(int i) { return legs[i].planted; }
	public Vector3 PlantPoint(int i) { return legs[i].at; }
	public float Miss(int i) { return (legs[i].foot.position - legs[i].ankle).magnitude; }   // (tests: how far the ankle is from where the step wants it)

	public HumanGait(Animator a)
	{
		root = a.transform; Quaternion inv = Quaternion.Inverse(root.rotation);
		Quaternion Q(Transform t) { return t != null ? inv * t.rotation : Quaternion.identity; }
		Vector3 P(Transform t) { return inv * (t.position - root.position); }
		hips = a.GetBoneTransform(HumanBodyBones.Hips);
		if (hips == null) return;
		hips0 = Q(hips); hipsAt = P(hips);
		HumanBodyBones[] b = { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head };
		for (int i = 0; i < 5; i++) { back[i] = a.GetBoneTransform(b[i]); back0[i] = Q(back[i]); }
		for (int i = 0; i < 2; i++)
		{
			Leg l = legs[i] = new Leg { side = i == 0 ? -1f : 1f };
			l.thigh = a.GetBoneTransform(i == 0 ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
			l.calf = a.GetBoneTransform(i == 0 ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
			l.foot = a.GetBoneTransform(i == 0 ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
			l.toe = a.GetBoneTransform(i == 0 ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
			if (l.thigh == null || l.calf == null || l.foot == null) return;
			l.thigh0 = Q(l.thigh); l.calf0 = Q(l.calf); l.foot0 = Q(l.foot); l.toe0 = Q(l.toe);
			l.hip0 = P(l.thigh); l.knee0 = P(l.calf); l.ankle0 = P(l.foot);
			l.high = Mathf.Clamp(l.ankle0.y, 0.05f, 0.22f);
			l.ball = l.toe != null ? Mathf.Clamp(P(l.toe).z - l.ankle0.z, 0.08f, 0.18f) : 0.13f; l.heel = 0.055f;
			l.joint = l.toe != null ? Mathf.Clamp(P(l.toe).y, 0.01f, l.high * 0.7f) : 0.025f;   // the toe joint above the ground: the foot rolls around it
			Arm m = arms[i] = new Arm { side = l.side };
			m.clav = a.GetBoneTransform(i == 0 ? HumanBodyBones.LeftShoulder : HumanBodyBones.RightShoulder);
			m.up = a.GetBoneTransform(i == 0 ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
			m.low = a.GetBoneTransform(i == 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
			m.hand = a.GetBoneTransform(i == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
			if (m.up == null || m.low == null || m.hand == null) return;
			m.clav0 = Q(m.clav); m.up0 = Q(m.up); m.low0 = Q(m.low); m.hand0 = Q(m.hand);
			m.upDir = (P(m.low) - P(m.up)).normalized; m.lowDir = (P(m.hand) - P(m.low)).normalized;
		}
		legLen = (legs[0].knee0 - legs[0].hip0).magnitude + (legs[0].ankle0 - legs[0].knee0).magnitude;
		System.Collections.Generic.List<Transform> list = new System.Collections.Generic.List<Transform> { hips };
		foreach (Transform t in back) if (t != null) list.Add(t);
		foreach (Leg l in legs) { list.Add(l.thigh); list.Add(l.calf); list.Add(l.foot); if (l.toe != null) list.Add(l.toe); }
		foreach (Arm m in arms) { if (m.clav != null) list.Add(m.clav); list.Add(m.up); list.Add(m.low); list.Add(m.hand); }
		all = list.ToArray(); was = new Quaternion[all.Length];
		Ready = true;
	}

	// after a teleport, or when this body is given to another person
	public void Reset() { fresh = true; }

	// This body takes over from another picture of the same person, who is already walking: walk on from the same step instead of
	// starting from standing. It takes some steps on paper (flat ground, no bones moved) until the step is the wanted one, and puts
	// them under the person.
	bool dry; Vector3 dryAt;
	public void WalkOn(Vector3 v, float wantPhase)
	{
		if (!Ready || v.magnitude < 0.25f) return;
		const float dt = 1f / 40f; Vector3 pos = root.position; dry = true; dryAt = pos; fresh = true; Apply(dt, 1f, false);
		for (int n = 0; n < 140; n++)
		{
			dryAt += v * dt; float a = Mathf.Repeat(wantPhase - phase, 1f); Apply(dt, 1f, false); float b = Mathf.Repeat(wantPhase - phase, 1f);
			if (n > 24 && b > a) break;   // (just past the wanted moment)
		}
		dry = false; Vector3 o = pos - v * Mathf.Max(Time.deltaTime, 0.001f) - dryAt; lastRoot += o;
		foreach (Leg l in legs)
		{
			l.at += o; l.from += o; l.goal += o; l.ankle += o; l.lift += o.y; float y; Vector3 n;
			if (GroundAt(l.at, out y, out n)) { float d = y - l.at.y; if (l.planted) { l.at.y += d; l.ankle.y += d; l.normal = n; } else { l.goal.y += d; l.goalNormal = n; l.at.y += d; } }
		}
	}
	// which part of a step the simple body (Body.Walk) shows, and back: both know when a leg is furthest in front and behind
	const float Down = 0.62f;
	public static float PhaseOf(float cycle) { float c = Mathf.Repeat(cycle / (2f * Mathf.PI) - 0.75f, 1f); return c < 0.5f ? c * 2f * Down : Down + (c - 0.5f) * 2f * (1f - Down); }
	public static float CycleOf(float phase) { float c = phase < Down ? phase / Down * 0.5f : 0.5f + (phase - Down) / (1f - Down) * 0.5f; return (c + 0.75f) * 2f * Mathf.PI; }

	static float Smooth(float a, float b, float x) { return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x)); }
	static float Wave(float phase, float peak) { return Mathf.Cos((phase - peak) * Mathf.PI * 2f); }   // 1 at "peak", once per cycle (two steps)

	// Steps per second for a speed. Walking: people keep step length / steps per minute constant (about 0.0065 for a man, 0.0060
	// for a woman). Running: the steps hardly get faster, they get longer.
	float StepRate(float v, float run, float size)
	{
		float ratio = (woman ? 0.36f : 0.39f) * size * stride * stride;
		float walk = v / Mathf.Sqrt(Mathf.Max(0.02f, ratio * v));
		float jog = (2.62f + 0.15f * (v - 2.2f)) / Mathf.Sqrt(size) / Mathf.Lerp(1f, stride, 0.5f);
		return Mathf.Lerp(walk, jog, run) * tempo;
	}

	bool GroundAt(Vector3 p, out float y, out Vector3 n)
	{
		if (dry) { y = dryAt.y; n = Vector3.up; return true; }
		if (MetaHumanCast.GroundOf(new Vector3(p.x, root.position.y, p.z), out y, out n) && y - root.position.y < 0.55f)
		{
			// far below the body (standing on something the feet do not see, like a car): the feet come up to the body little by little
			// (they jumped half a metre at once when the street was 0.55 m below)
			float below = root.position.y - y; if (below < 0.75f) { y = root.position.y - below * (1f - Smooth(0.45f, 0.75f, below)); return true; }
		}
		y = root.position.y; n = Vector3.up; return false;
	}

	void Plant(Leg l, Vector3 at, float yaw)
	{
		float y; Vector3 n; GroundAt(at, out y, out n);
		at.y = y; l.at = at; l.yaw = yaw; l.normal = n; l.planted = true; l.stepping = false; l.u = 0f; l.pitch = 0f;
	}

	// where the ankle is when the foot (its ground point "at") is tilted: toes up = it rolls on the heel, heel up = on the ball
	static Vector3 AnkleOf(Leg l, Vector3 at, Quaternion face, float pitch, float size)
	{
		float h = l.high * size, b = l.ball * size, k = l.heel * size;
		if (pitch >= 0f) return at + face * (new Vector3(0, 0, -k) + Quaternion.Euler(-pitch, 0, 0) * new Vector3(0, h, k));
		float j = l.joint * size;
		return at + face * (new Vector3(0, j, b) + Quaternion.Euler(-pitch, 0, 0) * new Vector3(0, h - j, -b));   // (around the toe joint: around the floor below it, the toes slid back)
	}
	static Quaternion Face(float yaw, Vector3 n) { return Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0, yaw, 0); }

	// ---------- one frame. w = how much of this is shown (the rest is the clip that the Animator just played) ----------
	public void Apply(float dt, float w, bool stand)
	{
		if (!Ready) return;
		Vector3 pos = dry ? dryAt : root.position; float yaw = root.eulerAngles.y;
		if (!fresh && (pos - lastRoot).sqrMagnitude > 4f) fresh = true;    // moved far in one frame: a teleport, or the whole world shifted
		if (fresh)
		{
			vel = lastVel = accel = Vector3.zero; yawRate = 0f; lastYaw = yaw; lastRoot = pos; baseY = pos.y; lastAside = aside; dip = dipV = 0f; moving = false; moveW = 0f; pelvisV = 0f; pelvisY = -999f; airT = 0f; slope = 0f; still = 0f;
			foreach (Leg l in legs) { Plant(l, Neutral(l, pos, yaw, 1f), yaw + l.side * 8f); }
			phase = seed % 1f; fresh = false;
		}
		if (dt <= 0f) dt = 0.0001f;
		float size = Mathf.Max(0.5f, root.lossyScale.y), L = legLen * size;

		// ---- speed, speeding up, turning ----
		Vector3 moved = pos - lastRoot, raw = (moved - (aside - lastAside)) / dt; raw.y = 0f; lastRoot = pos; lastAside = aside;
		if (raw.magnitude > 14f) raw = vel;
		vel = Vector3.Lerp(vel, raw, 1f - Mathf.Exp(-18f * dt));
		Vector3 ac = (vel - lastVel) / dt; lastVel = vel;
		accel = Vector3.Lerp(accel, Vector3.ClampMagnitude(ac, 9f), 1f - Mathf.Exp(-7f * dt));
		yawRate = Mathf.Lerp(yawRate, Mathf.Clamp(Mathf.DeltaAngle(lastYaw, yaw) / dt, -400f, 400f), 1f - Mathf.Exp(-10f * dt)); lastYaw = yaw;
		float v = vel.magnitude, run = Smooth(2.05f, 2.75f, v), fast = Smooth(3f, 7f, v);
		shown = Mathf.Max(v, Mathf.MoveTowards(shown, 0f, dt * 13f));
		Quaternion R = Quaternion.Euler(0, yaw, 0), inv = Quaternion.Inverse(R);
		Vector3 fwd = R * Vector3.forward, right = R * Vector3.right;

		// ---- the ground under the body, smoothly (stairs come as jumps) ----
		float ky = airborne ? 40f : 11f;
		baseY = Mathf.Lerp(baseY, pos.y, 1f - Mathf.Exp(-ky * dt));
		baseY = Mathf.Clamp(baseY, pos.y - 0.35f, pos.y + 0.35f);

		// ---- jumping ----
		if (airborne) airT += dt;
		else if (airT > 0f)
		{
			if (airT > 0.12f) { dipV = -Mathf.Clamp(airT * 2.6f, 0.4f, 2.0f); foreach (Leg l in legs) if (!l.planted) Plant(l, l.ankle - Vector3.up * l.high, yaw + l.side * 6f); }
			airT = 0f;
		}
		dipV += (-dip * 150f - dipV * 17f) * dt; dip += dipV * dt;           // the knees take the landing

		// ---- the steps ----
		bool go = v > (moving ? 0.12f : 0.22f) && !airborne;
		float hurry = Mathf.Clamp(Vector3.Dot(accel, v > 0.1f ? vel / v : fwd) * 0.24f, 0f, 1.3f);   // starting off: quick short steps, not one long lunge
		float sps = StepRate(Mathf.Max(v + hurry, 0.35f), run, size);
		float duty = Mathf.Lerp(Mathf.Lerp(0.66f, 0.585f, Smooth(0.6f, 2.1f, v)), Mathf.Lerp(0.38f, 0.225f, Smooth(2.4f, 7f, v)), run);
		if (go && !moving)
		{
			// the first step: the foot that is further back swings first
			float a = Vector3.Dot(legs[0].at - pos, vel), b = Vector3.Dot(legs[1].at - pos, vel);
			int first = !legs[0].planted ? 0 : !legs[1].planted ? 1 : Mathf.Abs(a - b) < 0.03f ? (standSide > 0f ? 0 : 1) : a < b ? 0 : 1;
			float start = duty - 0.09f; if (!legs[first].planted) { legs[first].off = duty; start = duty + legs[first].u * (1f - duty); }   // (already in the air: it goes on)
			phase = first == 0 ? start : start + 0.5f;   // (the heel comes up first)
			phase -= Mathf.Floor(phase);
		}
		moving = go;
		if (moving) { if (legs[0].planted || legs[1].planted) rush = false; if (hasten) phase += dt * sps * 0.9f; else if (rush) phase += dt * sps * 0.35f; hasten = false; phase += dt * sps * 0.5f; phase -= Mathf.Floor(phase); still = 0f; body += dt * sps * 0.5f; } else still += dt;
		// the body's own rhythm follows the feet softly (a step can be cut short; the hips and arms must not jump with it)
		{ float e = phase - body; e -= Mathf.Round(e); body += moveW < 0.05f ? e : e * (1f - Mathf.Exp(-9f * dt)); body -= Mathf.Floor(body); }
		moveW = Mathf.MoveTowards(moveW, moving ? 1f : 0f, dt * 5f);   // (the swinging of hips, shoulders and arms fades, it is never cut off)
		float cyc = 2f / sps, travel = v * duty * cyc;
		float width = Mathf.Lerp(woman ? 0.035f : 0.055f, woman ? 0.03f : 0.04f, run) * size, toeOut = Mathf.Lerp(woman ? 5f : 8f, 3f, run);
		float strike = Mathf.Lerp(Mathf.Lerp(8f, 21f, Smooth(0.5f, 1.6f, v)), Mathf.Lerp(9f, 1f, fast), run);          // toes up when the heel lands
		float push = Mathf.Lerp(Mathf.Lerp(26f, 56f, Smooth(0.4f, 1.7f, v)), Mathf.Lerp(52f, 66f, fast), run);          // heel up when the toes leave
		float flat = Mathf.Lerp(0.16f, 0.14f, run), off = Mathf.Lerp(0.56f, 0.46f, run);                                 // as parts of the time on the ground
		float land = travel * Mathf.Lerp(0.41f, Mathf.Lerp(0.375f, 0.33f, fast), run);                                    // how far ahead of the hips it lands

		for (int i = 0; i < 2; i++)
		{
			Leg l = legs[i];
			l.p = phase + (i == 0 ? 0f : 0.5f); l.p -= Mathf.Floor(l.p);
			if (airborne)
			{
				if (l.planted) { l.planted = false; l.from = l.ankle; l.fromPitch = l.pitch; l.off = duty; l.spin = 0f; l.spinAt = l.goalYaw; }
				float back1 = i == 0 ? 0.10f : -0.22f, up1 = i == 0 ? 0.24f : 0.10f, k = 1f - Mathf.Exp(-9f * dt);
				Vector3 want = pos + right * l.side * 0.09f + fwd * (back1 * Mathf.Clamp01(0.4f + v * 0.25f)) + Vector3.up * (l.high * size + up1 * Smooth(0f, 0.25f, airT));
				l.ankle = Vector3.Lerp(l.ankle + moved, want, k); l.pitch = Mathf.Lerp(l.pitch, -28f, k); l.rot = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(-l.pitch, 0, 0); l.toeBend = 0f;
				l.at = l.ankle; continue;
			}
			if (moving)
			{
				bool down = l.p < (l.planted ? duty : l.off);
				if (down && !l.planted) { float was1 = l.pitch; Plant(l, l.goal, l.goalYaw); l.pitch = was1; }
				// the body ran away from the foot (a sharp turn, a push): lift it now
				if (down && l.planted) { Vector3 d = l.at - pos; d.y = 0f; if (d.magnitude > L * 0.66f + 0.09f && l.p > duty * 0.4f && !legs[1 - i].planted && duty > 0.5f) hasten = true;   // (the other foot is still in the air: it comes down first, quicker; running, both feet are in the air anyway)
					else if (d.magnitude > L * 0.66f + 0.09f && l.p > duty * 0.4f && !legs[1 - i].planted) { down = false; rush = true; }   // running: only this foot lifts early (skipping ahead in the step made the other leg, in the air, jump by 80 degrees)
					else if (d.magnitude > L * 0.66f + 0.09f && l.p > duty * 0.4f) { down = false; phase += duty - l.p + 0.001f; phase -= Mathf.Floor(phase); l.p = duty + 0.001f; } }
				if (!down && l.planted) { Lift(l); l.off = Mathf.Min(l.p, 0.9f); }
				if (!down)
				{
					l.u = Mathf.Clamp01((l.p - l.off) / (1f - l.off)); float left = (1f - l.u) * (1f - l.off) * cyc;
					float turn = Mathf.Clamp(yawRate * left, -50f, 50f);
					Quaternion T = Quaternion.Euler(0, turn, 0);
					Vector3 dir = v > 0.3f ? T * (vel / v) : T * fwd;
					Vector3 g = pos + Quaternion.Euler(0, turn * 0.5f, 0) * vel * left + dir * (land - l.heel * 0f) + T * right * (l.side * width);
					Aim(l, g, yaw + turn + l.side * toeOut);
				}
				else
				{
					float s = l.p / duty;                                       // 0 heel lands .. 1 toes leave
					float tilt = s < flat ? strike * (1f - Mathf.SmoothStep(0f, 1f, s / flat)) : s > off ? -push * Mathf.Pow((s - off) / (1f - off), 1.75f) : 0f;
					l.pitch = Mathf.MoveTowards(l.pitch, tilt, dt * Mathf.Lerp(480f, 1700f, run));
				}
			}
			else
			{
				// standing: a foot in the air comes down; a foot too far from its place, or turned away from the body, makes a small step
				Vector3 n = Neutral(l, pos, yaw, size); float ny = yaw + l.side * (woman ? 7f : 11f);
				if (l.planted)
				{
					l.pitch = Mathf.MoveTowards(l.pitch, 0f, dt * 220f);
					Vector3 e = n - l.at; e.y = 0f; Leg o = legs[1 - i];
					float turned = Mathf.Abs(Mathf.DeltaAngle(l.yaw, ny));
					if (o.planted && (e.magnitude > 0.10f || turned > 32f) && still > 0.04f && (e.magnitude + turned * 0.004f >= (Neutral(o, pos, yaw, size) - o.at).magnitude))
					{ Lift(l); l.stepping = true; l.u = 0f; l.dur = Mathf.Lerp(0.30f, 0.42f, Mathf.Clamp01(e.magnitude * 2f)); }
				}
				if (!l.planted)
				{
					if (!l.stepping) { l.stepping = true; l.dur = 0.34f; }
					l.u = Mathf.Clamp01(l.u + dt / l.dur); Vector3 g0 = l.goal; Aim(l, Vector3.MoveTowards(new Vector3(g0.x, n.y, g0.z), n, dt * 7f), ny);
					if (l.u >= 1f) Plant(l, l.goal, l.goalYaw);
				}
			}
			// the ankle
			if (i == 0) { float q = moving ? 1000f : dt * 6f; swRun = Mathf.MoveTowards(swRun, moving ? run : 0f, q); swStrike = Mathf.MoveTowards(swStrike, moving ? strike : 4f, q * 20f); swAmount = Mathf.MoveTowards(swAmount, moving ? Mathf.Clamp01(v / 1.2f) : 0.35f, q); }
			if (l.planted)
			{
				// the body turned a lot over this foot: it turns with it, on the ball (people do; a foot cannot point backwards)
				float twist = Mathf.DeltaAngle(yaw, l.yaw);
				if (Mathf.Abs(twist) > 55f)
				{
					float ny1 = Mathf.MoveTowardsAngle(l.yaw, yaw + Mathf.Sign(twist) * 55f, dt * 850f); Vector3 b0 = Quaternion.Euler(0, l.yaw, 0) * new Vector3(0, 0, l.ball * size), b1 = Quaternion.Euler(0, ny1, 0) * new Vector3(0, 0, l.ball * size);
					l.at += b0 - b1; l.yaw = ny1;
				}
				Quaternion f = Face(l.yaw, l.normal);
				l.ankle = AnkleOf(l, l.at, f, l.pitch, size); l.rot = f * Quaternion.Euler(-l.pitch, 0, 0);
				l.toeBend = l.pitch < 0f ? -l.pitch : 0f;                      // the toes stay flat while the heel comes up
			}
			else { l.spin -= Mathf.DeltaAngle(l.spinAt, l.goalYaw); l.spinAt = l.goalYaw; if (Mathf.Abs(l.spin) > 100f) l.spin = Mathf.MoveTowards(l.spin, Mathf.Sign(l.spin) * 100f, dt * 700f); SwingFoot(l, swRun, fast, swStrike, size, swAmount); }
		}

		// ---- the hips ----
		// walking: highest over the standing leg, lowest when both feet are down. Running: the other way round, a spring.
		v = shown; run = Smooth(2.05f, 2.75f, v); fast = Smooth(3f, 7f, v);   // (from here on only the body above the feet)
		float m = Mathf.Clamp01(v / 1.1f), ph2 = body * 2f;
		float bobW = -Mathf.Cos((ph2 - 0.10f) * Mathf.PI * 2f) * 0.021f * Mathf.Lerp(0.5f, 1.25f, Smooth(0.5f, 2f, v)) * m;
		float bobR = -Mathf.Cos((ph2 - duty) * Mathf.PI * 2f) * Mathf.Lerp(0.042f, 0.030f, fast);
		float bob = Mathf.Lerp(bobW, bobR, run) * bounce * size * moveW;
		float sink = (Mathf.Lerp(0.012f, 0.026f, m) + 0.034f * run + 0.012f * fast) * size;   // knees never locked
		// standing: the weight rests on one leg, changes sides every now and then
		idleT += dt;
		if (!moving && stand) { float per = 7f + 3f * Mathf.Sin(seed * 7f); if (idleT > per) { idleT = 0f; standSide = -standSide; } }
		standNow = Mathf.Lerp(standNow, moving || airborne ? 0f : standSide * Smooth(0.5f, 2.0f, still), 1f - Mathf.Exp(-1.8f * dt));
		float side = -Wave(body, duty * 0.5f) * Mathf.Lerp(0.021f, 0.008f, run) * sway * size * m * moveW;     // over the standing foot (left foot first)
		side += standNow * 0.028f * size;

		// uphill and downhill: the feet tell (the place where each will be or is)
		Vector3 d01 = legs[0].at - legs[1].at; float dy = d01.y; d01.y = 0f; float run01 = Vector3.Dot(d01, fwd);
		float slopeNow = moving && Mathf.Abs(run01) > 0.25f ? Mathf.Clamp(dy / run01, -0.6f, 0.6f) : moving ? slope : 0f;
		slope = Mathf.Lerp(slope, slopeNow, 1f - Mathf.Exp(-4f * dt));

		float along = Vector3.Dot(accel, fwd);
		float leanF = Mathf.Lerp(Mathf.Lerp(1.5f, 3.5f, m), Mathf.Lerp(9f, 17f, fast), run) * (m > 0f ? m : 0f) + Mathf.Clamp(along * 1.7f, -9f, 12f) + slope * 16f + lean * 25f;
		float bank = Mathf.Clamp(-yawRate * v * 0.018f, -13f, 13f);                                              // leans into the curve
		Vector3 hp = new Vector3(pos.x, 0f, pos.z) + right * (side - Mathf.Sin(bank * Mathf.Deg2Rad) * 0.12f * m) + fwd * (Mathf.Clamp(-along * 0.006f, -0.04f, 0.04f));
		float y = baseY + hipsAt.y * size - sink + bob + dip - Mathf.Abs(standNow) * 0.008f - Mathf.Abs(slope) * 0.05f;
		// never higher than the legs can reach
		float reach = L * 0.996f, top = float.MaxValue;
		float yawH = Wave(body, 0.02f) * Mathf.Lerp(woman ? 6.5f : 4.5f, 6f, run) * m * moveW;             // the hip goes forward with its leg (left foot lands at 0)
		float list = Wave(body, duty * 0.42f) * Mathf.Lerp(woman ? 5.2f : 3.2f, 3.0f, run) * sway * m * moveW;   // the hip sinks on the side of the free leg
		list += -standNow * (woman ? 4.5f : 3f);
		Quaternion hipD = Quaternion.Euler(leanF * 0.35f, yawH, -list - bank * 0.5f);
		foreach (Leg l in legs)
		{
			// (a leg that is about to land, or has just left, counts more and more, or less and less: no jolt when it takes over)
			float k = l.planted ? 1f : moving ? Mathf.Max(Smooth(0.45f, 1f, l.u), 1f - Smooth(0f, 0.4f, l.u)) : 0f;
			if (k <= 0f || airborne) continue;
			Vector3 j = hp + R * (hipD * ((l.hip0 - hipsAt) * size)); Vector3 e = l.ankle - j; e.y = 0f;
			float hy = l.ankle.y + Mathf.Sqrt(Mathf.Max(0.01f, reach * reach - e.sqrMagnitude)) - (hipD * ((l.hip0 - hipsAt) * size)).y;
			if (hy < y) hy = Mathf.Lerp(y, hy, k);
			top = Mathf.Min(top, hy);
		}
		if (y > top) y = Mathf.Max(top, y - 0.16f * size);
		if (Mathf.Abs(pelvisY - y) > 0.5f) { pelvisY = y; pelvisV = 0f; }
		else pelvisY = Mathf.SmoothDamp(pelvisY, y, ref pelvisV, moving ? 0.05f : 0.08f, 20f, dt);   // (weight: the hips never change speed in one moment)
		hp.y = pelvisY;

		if (dry) return;
		// ---- write the bones ----
		Vector3 clipHips = hips.position;
		bool mix = w < 0.999f || upper < 0.999f;
		if (mix) for (int i = 0; i < all.Length; i++) was[i] = all[i].localRotation;
		hips.position = Vector3.Lerp(clipHips, hp + R * new Vector3(hipsAt.x, 0, hipsAt.z) * size, w);
		hips.rotation = R * hipD * hips0;

		float t = Time.time + seed * 13f, breath = Mathf.Sin(t * 1.55f);
		float yawC = -Wave(body, 0.05f) * Mathf.Lerp(4.5f, Mathf.Lerp(9f, 13f, fast), run) * m * moveW + Mathf.Sin(t * 0.21f) * 2f * (1f - moveW);   // the shoulders turn against the hips
		float headTurn = Mathf.Clamp(yawRate * 0.10f, -28f, 28f) + (1f - m) * (Mathf.PerlinNoise(t * 0.12f, seed) - 0.5f) * 34f * Smooth(1f, 3f, still);
		Quaternion chestD = Quaternion.Euler(leanF + breath * 0.5f * (1f + run) - (1f - m) * 1f, yawC, list * 0.45f - bank);
		Quaternion headD = Quaternion.Euler(leanF * 0.25f + 2f + -Mathf.Cos((ph2 - 0.1f) * Mathf.PI * 2f) * 0.8f * m * moveW, headTurn, -bank * 0.35f);
		Quaternion[] D = { Quaternion.Slerp(hipD, chestD, 0.4f), Quaternion.Slerp(hipD, chestD, 0.75f), chestD, Quaternion.Slerp(chestD, headD, 0.5f), headD };
		for (int i = 0; i < 5; i++) if (back[i] != null) back[i].rotation = R * D[i] * back0[i];

		for (int i = 0; i < 2; i++) MoveArm(arms[i], R * chestD, i, v, m, run, fast, breath, t);
		if (mix)
		{
			// the back and the arms of the clip where it is asked for (after the legs' turn of the hips)
			for (int i = 0; i < all.Length; i++)
			{
				float k = w * (IsUpper(i) ? upper : 1f);
				if (k < 0.999f) all[i].localRotation = Quaternion.Slerp(was[i], all[i].localRotation, k);
			}
		}
		foreach (Leg l in legs) l.knee = Mathf.Lerp(l.knee, Mathf.Clamp(Mathf.DeltaAngle(yaw, l.planted ? l.yaw : l.goalYaw), -60f, 60f) * 0.55f, 1f - Mathf.Exp(-13f * dt));
		for (int i = 0; i < 2; i++) MoveLeg(legs[i], R, w, size, run);
	}

	bool IsUpper(int i) { Transform x = all[i]; foreach (Transform b in back) if (b == x) return true; foreach (Arm m in arms) if (x == m.clav || x == m.up || x == m.low || x == m.hand) return true; return false; }

	Vector3 Neutral(Leg l, Vector3 pos, float yaw, float size)
	{
		float half = (woman ? 0.075f : 0.105f) * size;
		return pos + Quaternion.Euler(0, yaw, 0) * new Vector3(l.side * half, 0, (l.side > 0f ? 0.025f : -0.02f) * size);
	}

	// for the film test: what a leg is doing
	public string State(int i) { Leg l = legs[i]; return (l.planted ? "down" : "air") + " u" + l.u.ToString("0.00") + " p" + l.p.ToString("0.00") + " off" + l.off.ToString("0.00") + " pitch" + l.pitch.ToString("0") + " knee" + l.knee.ToString("0") + " full" + l.full.ToString("0.000") + " w" + l.mixed.ToString("0.00") + " hip" + (l.thigh.position.y - root.position.y).ToString("0.000") + " yaw" + root.eulerAngles.y.ToString("0") + " ankle" + (l.ankle.y - root.position.y).ToString("0.00") + " on" + ((l.planted ? l.at.y : l.goal.y) - root.position.y).ToString("0.00") + Under(l.planted ? l.at : l.goal); }
	// (for the test too: what the foot stands on or will land on)
	string Under(Vector3 p) { RaycastHit h; return Physics.Raycast(new Vector3(p.x, root.position.y + 1f, p.z), Vector3.down, out h, 2.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? " " + h.collider.name.Replace(' ', '_') + "@" + (h.point.y - root.position.y).ToString("0.00") : " nothing"; }
	void Lift(Leg l) { l.planted = false; l.lift = l.at.y; l.from = l.ankle; l.fromPitch = l.pitch; l.spin = 0f; l.spinAt = l.yaw; l.u = 0f; l.goal = l.at; l.goalYaw = l.yaw; l.goalNormal = l.normal; }

	void Aim(Leg l, Vector3 g, float yaw)
	{
		// the last part of the swing keeps its place: a person does not change where the foot lands at the last moment
		float k = l.u < 0.75f ? 1f : 0.25f;
		g = Vector3.Lerp(new Vector3(l.goal.x, 0, l.goal.z), new Vector3(g.x, 0, g.z), k);
		float y; Vector3 n; GroundAt(g, out y, out n); g.y = y;
		l.goal = g; l.goalYaw = Mathf.LerpAngle(l.goalYaw, yaw, k); l.goalNormal = n;
	}

	// the foot in the air: from where it left to where it will land, over the ground (and over a step)
	static void SwingFoot(Leg l, float run, float fast, float strike, float size, float amount)
	{
		float u = l.u, e = u * u * u * (u * (6f * u - 15f) + 10f);
		e = Mathf.Lerp(e, Mathf.SmoothStep(0f, 1f, u), 0.45f);
		// running: the foot leaves the ground already moving with the body (it cannot stay behind: the leg would be too short,
		// and it dragged), and it still moves a little when it lands
		float u2 = u * u, u3 = u2 * u; e = Mathf.Lerp(e, 3f * u2 - 2f * u3 + 0.82f * (u3 - 2f * u2 + u) + 0.2f * (u3 - u2), run);
		Quaternion f1 = Face(l.goalYaw, l.goalNormal);
		Vector3 to = AnkleOf(l, l.goal, f1, strike, size);
		Vector3 a = Vector3.Lerp(l.from, to, e);
		// height: the ankle leaves high (the heel is already up), comes low past the standing leg, a little up before the heel lands
		float down = Mathf.Lerp(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * 1.25f)), Mathf.SmoothStep(0f, 1f, (u - 0.25f) / 0.75f), run);
		float lift = Mathf.Lerp(0.035f, Mathf.Lerp(0.20f, 0.46f, fast), run) * amount * size;
		float shape = Mathf.Sin(Mathf.PI * Mathf.Pow(u, Mathf.Lerp(0.85f, Mathf.Lerp(0.8f, 0.92f, fast), run)));
		a.y = Mathf.Lerp(l.from.y, to.y, down) + lift * shape * Mathf.Lerp(1f, shape, run * 0.6f);
		float rise = to.y - l.from.y; if (rise > 0.02f) a.y += rise * 0.16f * Mathf.Sin(Mathf.PI * u) + (Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * 1.6f)) - down) * rise;   // up a step: first up, then forward
		// tilt: the toes hang after they leave, come up for the landing. Running: the sole turns up behind the body
		float hang = Mathf.Lerp(-12f, Mathf.Lerp(-62f, -98f, fast), run) * amount;
		float pitch = u < 0.32f ? Mathf.Lerp(l.fromPitch, Mathf.Min(l.fromPitch * 0.55f, hang), Mathf.SmoothStep(0f, 1f, u / 0.32f))
			: Mathf.Lerp(Mathf.Min(l.fromPitch * 0.55f, hang), strike, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.32f) / 0.58f)));
		// the toes and the heel clear the ground on the way (boots are longer and higher than sneakers)
		float under = Mathf.Lerp(l.lift, l.goal.y, u), rad = -pitch * Mathf.Deg2Rad, h = l.high * size;
		float toeLow = -h * Mathf.Cos(rad) - (l.ball + 0.07f) * size * Mathf.Sin(rad), heelLow = -h * Mathf.Cos(rad) + l.heel * size * Mathf.Sin(rad);
		float need = under + 0.022f * size * Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * 1.15f)) - Mathf.Min(toeLow, heelLow);
		float edge = Mathf.Min(1f, Mathf.Min(u / 0.18f, (1f - u) / 0.12f));   // (not at the very start and end: there the foot rolls on the ground)
		if (a.y < need) a.y = Mathf.Lerp(a.y, need, Mathf.SmoothStep(0f, 1f, edge));
		l.pitch = pitch; l.ankle = a; l.toeBend = Mathf.Max(0f, -l.fromPitch) * Mathf.Clamp01(1f - u * 4f);
		l.rot = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, l.goalNormal), e) * Quaternion.Euler(0, l.goalYaw + l.spin * (1f - e), 0) * Quaternion.Euler(-pitch, 0, 0);
		l.at = new Vector3(l.goal.x, l.goal.y, l.goal.z);
	}

	// hip, knee and ankle so that the ankle is exactly where the step wants it
	void MoveLeg(Leg l, Quaternion R, float w, float size, float run)
	{
		Quaternion t1 = l.thigh.rotation, c1 = l.calf.rotation, f1 = l.foot.rotation;   // (mixed with the clip above)
		Vector3 clipAnkle = l.foot.position;
		Vector3 target = Vector3.Lerp(clipAnkle, l.ankle, w);
		{	// a knee folds only so far (running up steps the foot came so close to the hip that the leg turned over): then the foot stays lower
			float full = ((l.knee0 - l.hip0).magnitude + (l.ankle0 - l.knee0).magnitude) * size, min = full * FoldMin, soft = full * FoldSoft;
			float low = l.thigh.position.y - target.y, most = full * FoldLow, ease = full * 0.12f;   // and never up at the hip
			if (low < most + ease) { float x = Mathf.Clamp01((most + ease - low) / (2f * ease)); target.y = l.thigh.position.y - (low <= most - ease ? most : low + ease * x * x); }
			Vector3 o = target - l.thigh.position; float len = o.magnitude;
			if (len < min + soft)
			{
				float x = Mathf.Clamp01((min + soft - len) / (2f * soft)); float keep = len <= min - soft ? min : len + soft * x * x;   // (gently, from a little before)
				float flat = o.x * o.x + o.z * o.z; if (flat < keep * keep) { target.y = l.thigh.position.y - Mathf.Sqrt(keep * keep - flat); }
			}
		}
		for (int pass = 0; pass < 2; pass++)   // (people have slightly different widths and heights: the second pass takes out what that leaves)
		{
			Vector3 a = l.thigh.position; float la = (l.knee0 - l.hip0).magnitude * size, lb = (l.ankle0 - l.knee0).magnitude * size;
			if (pass == 1) { la = (l.calf.position - l.thigh.position).magnitude; lb = (l.foot.position - l.calf.position).magnitude; }
			Vector3 d = target - a; l.full = d.magnitude / (la + lb); l.mixed = w; float len = Mathf.Clamp(d.magnitude, Mathf.Abs(la - lb) + 0.02f, (la + lb) * 0.9985f); d.Normalize();
			// the knee points where the foot points, a little outwards
			float out1 = l.side * (woman ? 1f : 4f);
			Vector3 axis = Quaternion.Euler(0, R.eulerAngles.y + l.knee + out1, 0) * Vector3.right;
			axis = (axis - d * Vector3.Dot(axis, d)).normalized;
			float cos = Mathf.Clamp((la * la + len * len - lb * lb) / (2f * la * len), -1f, 1f), ang = Mathf.Acos(cos) * Mathf.Rad2Deg;
			Vector3 th = Quaternion.AngleAxis(-ang, axis) * d, knee = a + th * la, ca = (a + d * len - knee).normalized;
			Quaternion tr = Turn(l.knee0 - l.hip0, Vector3.right, th, axis) * l.thigh0, cr = Turn(l.ankle0 - l.knee0, Vector3.right, ca, axis) * l.calf0;
			l.thigh.rotation = tr; l.calf.rotation = cr;
		}
		if (w < 0.999f) { l.thigh.rotation = Quaternion.Slerp(t1, l.thigh.rotation, w); l.calf.rotation = Quaternion.Slerp(c1, l.calf.rotation, w); }
		l.foot.rotation = Quaternion.Slerp(f1, l.rot * l.foot0, w);
		if (l.toe != null)
		{
			Quaternion q = l.rot * Quaternion.Euler(-l.toeBend, 0, 0) * l.toe0;
			l.toe.rotation = w >= 0.999f ? q : Quaternion.Slerp(l.toe.rotation, q, w);
		}
	}

	// the turn that takes a resting bone (its direction and its hinge) to a new direction and hinge
	static Quaternion Turn(Vector3 dir0, Vector3 axis0, Vector3 dir1, Vector3 axis1)
	{
		return Quaternion.LookRotation(dir1, Vector3.Cross(axis1, dir1)) * Quaternion.Inverse(Quaternion.LookRotation(dir0, Vector3.Cross(axis0, dir0)));
	}

	// Arms hang from relaxed shoulders. Walking: a loose pendulum from the shoulder, more to the back than to the front, the elbow
	// follows a moment later. Running: bent about 90 degrees, driving back, the hands a little towards the middle.
	void MoveArm(Arm a, Quaternion C, int i, float v, float m, float run, float fast, float breath, float t)
	{
		float peak = i == 0 ? 0.52f : 0.02f;                                       // the left arm is in front when the right foot lands
		float s = Wave(body, peak) * moveW, late = Wave(body, peak + 0.07f) * moveW;
		float own = 1f + (i == 0 ? 0.08f : -0.08f) * Mathf.Sin(seed * 31f);         // nobody swings both arms the same
		float amp = Mathf.Lerp(Mathf.Lerp(5f, 19f, Smooth(0.3f, 1.8f, v)), Mathf.Lerp(24f, 42f, fast), run) * armSwing * own * m;
		float mid = Mathf.Lerp(Mathf.Lerp(1f, -3f, m), Mathf.Lerp(-12f, -8f, fast), run);
		float flex = mid + s * amp + (1f - m) * Mathf.Sin(t * 0.4f + i * 2f) * 0.8f;
		float abd = Mathf.Lerp(woman ? 6f : 8.5f, 13f, run) + breath * 0.25f;
		float elbow = Mathf.Lerp(Mathf.Lerp(13f, 17f, m) + Mathf.Max(0f, late) * 15f * m * armSwing, Mathf.Lerp(84f, 92f, fast) + late * Mathf.Lerp(9f, 18f, fast), run);
		float inward = Mathf.Lerp(16f, 30f, run);
		Quaternion shrug = Quaternion.Euler(0, -a.side * s * Mathf.Lerp(1.5f, 4f, run) * m, a.side * (-1.5f + breath * 0.35f));   // the shoulder blade moves with the arm; shoulders low
		if (a.clav != null) a.clav.rotation = C * shrug * a.clav0;
		Vector3 dir = Quaternion.Euler(-flex, 0, 0) * new Vector3(a.side * Mathf.Sin(abd * Mathf.Deg2Rad), -Mathf.Cos(abd * Mathf.Deg2Rad), 0);
		Vector3 bend = (Vector3.forward - dir * dir.z).normalized;
		bend = Quaternion.AngleAxis(a.side * inward, dir) * bend;                   // the forearm folds a little across the body
		if (Vector3.Dot(bend, Vector3.right * a.side) > 0f) bend = Quaternion.AngleAxis(-2f * a.side * inward, dir) * bend;
		Vector3 up0 = (Vector3.forward - a.upDir * a.upDir.z).normalized, low0 = (Vector3.forward - a.lowDir * a.lowDir.z).normalized;
		float er = elbow * Mathf.Deg2Rad;
		Vector3 fd = dir * Mathf.Cos(er) + bend * Mathf.Sin(er), fu = bend * Mathf.Cos(er) - dir * Mathf.Sin(er);
		a.up.rotation = C * (Quaternion.LookRotation(dir, bend) * Quaternion.Inverse(Quaternion.LookRotation(a.upDir, up0)) * a.up0);
		Quaternion fore = Quaternion.LookRotation(fd, fu) * Quaternion.Inverse(Quaternion.LookRotation(a.lowDir, low0));
		a.low.rotation = C * (fore * a.low0);
		a.hand.rotation = C * (Quaternion.AngleAxis(-late * 5f * m, Vector3.right) * fore * a.hand0);   // the hand follows last
	}
}
