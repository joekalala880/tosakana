using UnityEngine;

// Version 17: moves a MetaHuman (a Unity Humanoid) without animation files. Every frame it writes Unity's muscle
// values (HumanPoseHandler) as amounts added to the person's own standing pose, blended smoothly from pose to pose.
//  - walking and running follow how fast the person really moves over the ground (no sliding feet): the stride
//    gets longer and the steps faster as the speed goes up, the hips bob and sway, the arms swing against the legs
//  - each person has a walking style (stride, arm swing, posture, bounce, hip sway)
//  - fighting guard, jab, cross, hook, kick, block, getting hit, wind-up, cheering, lying, driving
//  - the face: blinking, talking (jaw), and moods (calm, angry, hurt, happy) moved with the facial bones
// The game's Body component sends the poses here (Body.mh), so the player, the crowd and the police all use it.
[DefaultExecutionOrder(60)]   // after MetaHumanCast has put the person in their place this frame (a planted foot must not lag behind)
public class MetaHumanMotion : MonoBehaviour
{
	public enum Pose { Idle, Walk, Guard, Jab, Cross, Hook, Kick, Block, Hit, Lie, Drive, Windup, Cheer }
	public enum Mood { Auto, Calm, Angry, Hurt, Happy }

	public Pose pose = Pose.Idle;
	public float poseTime;          // 0..1 for a move (punch, kick)
	public float speed = -1f;       // m/s; below 0 = measured from how the person moves
	public Mood mood = Mood.Auto;
	public bool talking;
	public bool faceOn = true;      // facial animation (switched off far from the camera)
	public Transform speaker;       // the person this MetaHuman plays (their recorded Lingala voice moves the mouth)

	[Header("Walking style")]
	public float stepScale = 1f, armSwing = 1f, lean = 0f, bounce = 1f, sway = 1f, tempo = 1f;

	[Header("V20: motion capture + feet on the ground")]
	public bool carry;              // walks carrying a load (a basin on the head, a sack)
	public float idleKind = -1f;    // standing: 0 plain, 1 talking, 2 on the phone, 3 arms folded (-1 = chosen at random)
	public static bool MocapOff = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-noMocap") >= 0;    // (the checks can switch it off to compare; -noMocap for the speed test)
	public bool noMocap;            // this person only (the before/after lab)
	// V20p: walking, jogging, sprinting, stopping and turning with planted feet (HumanGait). -oldMotion = as before, to compare.
	public static readonly bool OldMotion = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-oldMotion") >= 0;
	public bool oldMotion;          // this person only (the lab)
	public bool you, woman;         // the player; walks like a woman
	public bool airborne;           // the player jumps or falls
	HumanGait gait; float gaitW = 1f, gaitUpper = 1f;
	public HumanGait Gait { get { return gait; } }
	public float GaitShown { get { return gaitW; } }   // 1 = all steps, 0 = all clip (a fight, a seat)
	public bool Walks { get { return gait != null && gait.Ready && !oldMotion && !OldMotion; } }
	// V20 behaviour: who this person is and what they do when they stop (LocomotionSetup.Acts)
	public enum Role { Walker, Vendor }
	public enum Act { None = 0, Sit = 1, SitTalk = 2, Eat = 3, Sell = 4, Squat = 5, Lean = 6, Dance = 7, Kneel = 8, Nod = 9, ShakeHead = 10, Show = 11, Push = 12, Drive = 13 }
	public Role role;
	public int forceAct = -1;       // a story or a mission can ask for one activity; -1 = chosen by the person
	public float camDist;           // set by MetaHumanCast: far away, the foot IK is skipped (animation level of detail)
	int act, personSeed; float actTimer, stillTime, style;
	public int CurrentAct { get { return act; } }
	// the same person always walks the same way: a formal walk for some, brisk or slow for others (seed = the person)
	public void SetPerson(int id, Role r)
	{
		personSeed = id; role = r; act = 0; actTimer = 0f; stillTime = 0f;
		System.Random rr = new System.Random(id);
		style = rr.NextDouble() < 0.28 ? 1f : 0f;
		idleKind = rr.NextDouble() < 0.45 ? 0f : rr.Next(1, 4);
		if (anim != null && anim.enabled) { anim.SetFloat("Style", style); anim.SetFloat("IdleKind", idleKind); anim.SetInteger("Act", 0); }
	}
	// what to do while standing still: vendors sell (picking up goods, squatting by the basin, showing, nodding); others talk,
	// phone, eat or drink, fold their arms, nod or shake the head. Changes every few seconds, never while moving.
	int ChooseAct(System.Random rr)
	{
		double u = rr.NextDouble();
		if (role == Role.Vendor)
			return u < 0.30 ? (int)Act.Sell : u < 0.55 ? (int)Act.Squat : u < 0.70 ? (int)Act.Show : u < 0.82 ? (int)Act.Nod : 0;
		return u < 0.62 ? 0 : u < 0.76 ? (int)Act.Eat : u < 0.86 ? (int)Act.Nod : u < 0.94 ? (int)Act.ShakeHead : (int)Act.Show;
	}
	// ---------- step 5: fighting from motion capture (Quaternius UAL, CC0) ----------
	// The game says what happens (a punch, a hit, a fall), often for a single frame; here the move then plays to its end.
	// A punch starts inside its clip so that the fist is out exactly when the game counts the hit. No kick or block in the
	// library: those stay this script's own poses, from and to the same guard.
	enum F { None, Guard, Jab, Cross, Hook, HookRec, HitHead, HitChest, Fall, Knock }
	static readonly int[] FState = { 0, Animator.StringToHash("F_Guard"), Animator.StringToHash("F_Jab"), Animator.StringToHash("F_Cross"), Animator.StringToHash("F_Hook"), Animator.StringToHash("F_HookRec"),
		Animator.StringToHash("F_HitHead"), Animator.StringToHash("F_HitChest"), Animator.StringToHash("F_Fall"), Animator.StringToHash("F_Knock") };
	static readonly float[] FLen = { 0f, 1f, 0.87f, 1.0f, 0.47f, 0.60f, 0.43f, 0.33f, 2.40f, 0.83f };      // seconds
	static readonly float[] FReach = { 0f, 0f, 0.22f, 0.29f, 0.27f, 0f, 0f, 0f, 0f, 0f };                   // when the fist is furthest out (measured)
	F fNow; float fLeft, fAge, lastStrike = -99f, lastHit = -99f, armsW; int strikeFrame = -99, hitFrame = -99, fightCount; Pose strikePose; float strikeT; bool canFight, down; float clock; int ticks;   // (this person's own clock: seconds and frames)
	public bool Falling { get { return down && canFight && Mocap; } }   // the clip lays the body down: MetaHumanCast keeps the root upright
	public string FightMove { get { return fNow.ToString(); } }
	bool Punching { get { return fNow == F.Jab || fNow == F.Cross || fNow == F.Hook; } }

	// Punches and hits start and stop sharply in the clips: here the upper body follows them through two soft steps, so no joint
	// changes its speed at once. The delay this costs (SoftLag) is taken off when a punch starts: the fist still lands on time.
	public static float SoftTime = 0.025f;
	static readonly float[] SoftLag = { 0f, 0f, 0.05f, 0.02f, 0.01f, 0f, 0f, 0f, 0f, 0f };   // per move (F), measured
	static readonly HumanBodyBones[] SoftBones = { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head, HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm,
		HumanBodyBones.LeftHand, HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand };
	Transform[] softB; Quaternion[] soft1, soft2; float softW, softUntil;
	void SoftStart()
	{
		softUntil = clock + 0.9f;
		if (softB == null)
		{
			System.Collections.Generic.List<Transform> l = new System.Collections.Generic.List<Transform>();
			foreach (HumanBodyBones h in SoftBones) { Transform b = anim.GetBoneTransform(h); if (b != null) l.Add(b); }
			softB = l.ToArray(); soft1 = new Quaternion[softB.Length]; soft2 = new Quaternion[softB.Length];
		}
		if (softW <= 0f) for (int i = 0; i < softB.Length; i++) soft1[i] = soft2[i] = softB[i].localRotation;   // (still the pose of the frame before)
		softW = 1f;
	}
	void Soften(float dt)
	{
		if (softW <= 0f || softB == null) return;
		if (clock > softUntil) softW = Mathf.MoveTowards(softW, 0f, dt * 4f);
		if (softW <= 0f) return;
		float k = 1f - Mathf.Exp(-dt / Mathf.Max(0.0005f, SoftTime * softW));
		for (int i = 0; i < softB.Length; i++)
		{
			soft1[i] = Quaternion.Slerp(soft1[i], softB[i].localRotation, k); soft2[i] = Quaternion.Slerp(soft2[i], soft1[i], k);
			softB[i].localRotation = soft2[i];
		}
	}

	// The steps between the car door and the street: turn towards the car, walk to the door, turn to the seat (and back when getting out)
	public const float DoorSeconds = 1.2f, DoorShare = 0.45f;   // the whole way; the part of it on foot
	public static void DoorPath(float w, bool entering, Vector3 from, Quaternion fromRot, Vector3 door, Quaternion seatRot, out Vector3 at, out Quaternion rot)
	{
		at = Vector3.Lerp(from, door, Mathf.Lerp(w, Mathf.SmoothStep(0f, 1f, w), 0.6f)); Vector3 dir = door - from; dir.y = 0f;
		if (dir.sqrMagnitude <= 0.04f) { rot = Quaternion.Slerp(fromRot, seatRot, Mathf.SmoothStep(0f, 1f, w)); return; }
		Quaternion walk = Quaternion.LookRotation(entering ? dir : -dir);
		rot = Quaternion.Slerp(Quaternion.Slerp(fromRot, walk, Mathf.SmoothStep(0f, 1f, w / 0.6f)), seatRot, Mathf.SmoothStep(0f, 1f, (w - 0.4f) / 0.6f));
	}

	void Play(F f, float reachIn, float fade)
	{
		SoftStart(); if (FReach[(int)f] > 0f) reachIn = Mathf.Max(0.05f, reachIn - SoftLag[(int)f]);
		float v = 1f, from = 0f;
		if (FReach[(int)f] > 0f) { v = Mathf.Clamp(FReach[(int)f] / Mathf.Max(0.05f, reachIn), 0.8f, 1.3f); from = Mathf.Max(0f, FReach[(int)f] - reachIn * v); }
		anim.SetFloat("FightSpeed", v); anim.SetInteger("Act", 50);
		anim.CrossFadeInFixedTime(FState[(int)f], fade, 0, from);
		fNow = f; fAge = 0f; fLeft = (FLen[(int)f] - from) / v;
	}

	// what the game just asked for (called from SetPose)
	void FightEvent(Pose p, float t)
	{
		int fr = ticks;
		if (p == Pose.Lie)
		{
			if (!down) { down = true; Play(clock - lastHit < 0.6f ? F.Fall : F.Knock, 0f, 0.08f); }   // beaten: collapses; run into by a car: thrown back
			return;
		}
		if (p == Pose.Walk || p == Pose.Idle || p == Pose.Guard || p == Pose.Drive) { if (down) { down = false; fNow = F.None; } return; }
		if (down) return;
		if (p == Pose.Hit)
		{
			if (fr - hitFrame > 1) { fightCount++; lastHit = clock; Play((fightCount & 1) == 0 ? F.HitHead : F.HitChest, 0f, 0.04f); }
			hitFrame = fr; return;
		}
		if (p != Pose.Jab && p != Pose.Cross && p != Pose.Hook && p != Pose.Windup) return;
		bool fresh = fr - strikeFrame > 2 || p != strikePose || t < strikeT - 0.01f;
		// the crowd's punch: a wind-up (0.35 s), then one frame of "Cross" at the hit: that is the punch already on its way
		if (p == Pose.Cross && strikePose == Pose.Windup && fr - strikeFrame <= 2) fresh = false;
		strikeFrame = fr; strikePose = p; strikeT = t; lastStrike = clock;
		if (!fresh) return;
		fightCount++;
		if (p == Pose.Windup) Play((fightCount & 1) == 0 ? F.Jab : F.Cross, 0.35f * (1f - t), 0.10f);
		else Play(p == Pose.Jab ? F.Jab : p == Pose.Cross ? F.Cross : F.Hook, t >= 0.45f ? 0.05f : 0.135f, 0.05f);   // (GombeFight: the hit counts 0.135 s after the click)
	}

	// Every frame: does the move go on, fall back to the guard, or end? Returns true while a fight clip is the body's base.
	bool FightStep(float dt, float sp)
	{
		if (!canFight) return false;
		fLeft -= dt; fAge += dt;
		bool scripted = pose == Pose.Kick || pose == Pose.Block;
		if (scripted) lastStrike = clock;
		if (down) { armsW = 0f; return true; }                                       // stays on the last frame of the fall
		if (fNow == F.Hook && fLeft <= 0.05f) Play(F.HookRec, 0f, 0.05f);
		bool moving = sp > 0.8f;
		if (fNow != F.None && fNow != F.Guard && (fLeft <= 0.08f || (moving && fAge > 0.4f))) fNow = F.None;
		bool guard = pose == Pose.Guard || clock - lastStrike < 1.6f;            // fists stay up a moment after the last punch
		if (fNow == F.None && guard && !moving) { anim.SetInteger("Act", 50); anim.CrossFadeInFixedTime(FState[(int)F.Guard], 0.16f, 0, 0f); fNow = F.Guard; }
		if (fNow == F.Guard && (!guard || moving)) fNow = F.None;
		armsW = Mathf.MoveTowards(armsW, guard && moving && fNow == F.None ? 1f : 0f, dt * 6f);
		anim.SetLayerWeight(1, armsW);
		return fNow != F.None;
	}

	// Do the feet point the way the person faces? 1 = yes, -1 = backwards (V20 once shipped everyone walking backwards: now checked)
	public float FeetForward()
	{
		if (legC[0] == null || legC[1] == null || legC[0].childCount == 0) return 1f;
		if (toes[0] == null) { Animator a = GetComponent<Animator>(); toes[0] = a.GetBoneTransform(HumanBodyBones.LeftToes); toes[1] = a.GetBoneTransform(HumanBodyBones.RightToes); }
		if (toes[0] == null || toes[1] == null) return 1f;
		Vector3 d = toes[0].position - legC[0].position + toes[1].position - legC[1].position; d.y = 0f;
		return Vector3.Dot(d.normalized, transform.forward);
	}
	readonly Transform[] toes = new Transform[2];

	// Stepping into the punch: 0 .. 1, highest when the fist is out (MetaHumanCast moves the person that much closer for a moment)
	public float Lunge { get; private set; }
	public Vector3 aside;   // the same step as MetaHumanCast put it into the position this frame: the legs must not take it for running
	Vector3 lastAside;
	void LungeStep(float dt)
	{
		bool into = (Punching && fAge < 0.24f) || (pose == Pose.Kick && poseTime < 0.6f);
		Lunge = Mathf.MoveTowards(Lunge, into ? 1f : 0f, dt * (into ? 9f : 3.2f));
	}

	// Fists. The fingers are not part of Unity's human rig here (the clips leave them open), so they are closed by hand:
	// every finger joint bends further the way it already bends a little in the resting hand.
	class Finger { public Transform t; public Quaternion rest; public Vector3 axis; public float deg; }
	readonly System.Collections.Generic.List<Finger> fingers = new System.Collections.Generic.List<Finger>(); float fist;
	void FindFingers()
	{
		foreach (Transform t in transform.GetComponentsInChildren<Transform>(true))
			foreach (string f in new[] { "index", "middle", "ring", "pinky", "thumb" })
				foreach (string side in new[] { "_l", "_r" })
					if (t.name == f + "_01" + side)
					{
						Transform b = Child(t, f + "_02" + side), c = b != null ? Child(b, f + "_03" + side) : null;
						if (c == null) continue;
						Vector3 bend = Vector3.Cross(b.position - t.position, c.position - b.position);
						if (bend.sqrMagnitude < 1e-10f) continue;
						float[] deg = f == "thumb" ? new[] { 18f, 30f, 35f } : new[] { 68f, 88f, 55f };
						Transform[] j = { t, b, c };
						for (int i = 0; i < 3; i++) fingers.Add(new Finger { t = j[i], rest = j[i].localRotation, axis = j[i].InverseTransformDirection(bend.normalized), deg = deg[i] });
					}
	}
	static Transform Child(Transform p, string n) { foreach (Transform c in p) if (c.name == n) return c; return null; }
	void Fists(float dt, bool closed)
	{
		// (relaxed hands are a little curled; running closes them half)
		float easy = Walks ? Mathf.Lerp(0.22f, 0.5f, Mathf.InverseLerp(2f, 3f, gait.Speed)) : 0f;
		float was = fist; fist = Mathf.MoveTowards(fist, closed ? 1f : easy, dt * 7f);
		if (fist <= 0f && was <= 0f) return;
		foreach (Finger f in fingers) f.t.localRotation = f.rest * Quaternion.AngleAxis(f.deg * fist, f.axis);
	}

	// Alive in the guard: the hips rock a little over feet that stay where they are
	void GuardBob(float t)
	{
		if (hips == null || legA[0] == null || legA[1] == null) return;
		Vector3 f0 = legC[0].position, f1 = legC[1].position; Quaternion r0 = legC[0].rotation, r1 = legC[1].rotation;
		hips.position += transform.up * (Mathf.Sin(t * 6.2f) * 0.012f - 0.012f) + transform.right * Mathf.Sin(t * 3.1f) * 0.015f;
		TwoBone(legA[0], legB[0], legC[0], f0); TwoBone(legA[1], legB[1], legC[1], f1); legC[0].rotation = r0; legC[1].rotation = r1;
	}

	// a person who is already on the ground when a MetaHuman takes over
	public void LieAlready() { pose = Pose.Lie; if (!canFight) return; down = true; fNow = F.Fall; fLeft = 0f; anim.SetInteger("Act", 50); anim.Play(FState[(int)F.Fall], 0, 0.98f); }

	static RuntimeAnimatorController loco; static bool locoTried;
	Animator anim; HumanPose ap; float procW = 1f, ikW, pelvisOff;
	Transform hips; readonly Transform[] legA = new Transform[2], legB = new Transform[2], legC = new Transform[2];
	readonly float[] footOff = new float[2], footRest = new float[2];
	public bool Mocap { get { return anim != null && anim.enabled; } }

	HumanPoseHandler handler;
	HumanPose hp;
	Quaternion restRot; Vector3 restPos;
	float[] rest, target, cur;
	int[] idx;
	float phase, measured, hurtTimer, blinkTimer = 2f, blink, seed;
	Vector3 lastPos; bool hasLast, snap = true;
	Vector3 bodyOffset; float bodyRoll, bodyYaw;
	public float MeasuredSpeed { get { return measured; } }
	public float MouthOpen { get { return faceJaw; } }
	public bool LipSyncing { get { return voiceSrc != null && voice != null && voice.Speaking; } }

	static int M(string name) { for (int i = 0; i < HumanTrait.MuscleCount; i++) if (HumanTrait.MuscleName[i] == name) return i; return -1; }
	static readonly string[] Names =
	{
		"Spine Front-Back", "Chest Front-Back", "Head Nod Down-Up", "Head Turn Left-Right",
		"Left Upper Leg Front-Back", "Left Lower Leg Stretch", "Left Foot Up-Down",
		"Right Upper Leg Front-Back", "Right Lower Leg Stretch", "Right Foot Up-Down",
		"Left Arm Down-Up", "Left Arm Front-Back", "Left Forearm Stretch", "Left Forearm Twist In-Out",
		"Right Arm Down-Up", "Right Arm Front-Back", "Right Forearm Stretch", "Right Forearm Twist In-Out",
		"Spine Twist Left-Right", "Left Shoulder Down-Up", "Right Shoulder Down-Up",
		"Left Upper Leg In-Out", "Right Upper Leg In-Out", "Spine Left-Right", "Head Tilt Left-Right",
		"Left Hand Down-Up", "Right Hand Down-Up", "Chest Twist Left-Right", "Neck Nod Down-Up",
	};
	enum K { Spine, Chest, HeadNod, HeadTurn, LLeg, LKnee, LFoot, RLeg, RKnee, RFoot, LArmUp, LArmFwd, LElbow, LTwist, RArmUp, RArmFwd, RElbow, RTwist, Twist, LShoulder, RShoulder, LLegIn, RLegIn, SpineSide, HeadTilt, LHand, RHand, ChestTwist, NeckNod }

	// ---------- face ----------
	// MetaHuman faces are moved by many small joints side by side (Unreal's rig logic drives them); here each group
	// (lower jaw + lower lip + chin + teeth, each eyelid, each brow, each mouth corner) moves around its own pivot.
	class Group
	{
		public Transform[] b; public Vector3[] p; public Quaternion[] r; public Transform pivot;
		public void Reset() { for (int i = 0; i < b.Length; i++) { b[i].localPosition = p[i]; b[i].localRotation = r[i]; } }
		public void Turn(Quaternion q)
		{
			if (pivot == null) return;
			Vector3 c = pivot.position;
			for (int i = 0; i < b.Length; i++) { b[i].position = c + q * (b[i].position - c); b[i].rotation = q * b[i].rotation; }
		}
		public void Move(Vector3 d) { for (int i = 0; i < b.Length; i++) b[i].position += d; }
	}
	Transform head;
	Group jawG, lidL, lidR, lowL, lowR, browL, browR, cornL, cornR, lipsG;
	float[] lipSide; bool[] lipLow; Vector3[] lipKeep;
	Vector3 headRight, headUp;   // the person's right / up in the head bone's space
	float faceJaw, faceSmile, faceFrown, faceSquint;
	VoiceSpeaker voice; AudioSource voiceSrc; float voiceLook, voiceLevel;
	readonly float[] voiceBuf = new float[256];

	// Lip sync: how loud the person's recording is right now (0..1), or -1 when they are not speaking a recording
	float VoiceOpen(float dt)
	{
		if (speaker == null) { voice = null; return -1f; }
		if (voice == null || voice.transform != speaker)
		{
			if (Time.time < voiceLook) return -1f;
			voiceLook = Time.time + 0.5f;
			voice = speaker.GetComponent<VoiceSpeaker>(); voiceSrc = null;
			if (voice == null) return -1f;
		}
		if (!voice.Speaking || voice.CurrentClip == null) return -1f;
		if (voiceSrc == null || voiceSrc.clip != voice.CurrentClip)
		{
			voiceSrc = null;
			foreach (AudioSource a in voice.GetComponents<AudioSource>()) if (a.clip == voice.CurrentClip) { voiceSrc = a; break; }
			if (voiceSrc == null) return -1f;
		}
		// (from the recording itself, at the place where it is now: what comes out of the source gets quieter with the distance, and the mouth
		// hardly opened when the camera was some meters away)
		AudioClip vc = voiceSrc.clip; float vol = 1f;
		if (vc.loadType != AudioClipLoadType.DecompressOnLoad || vc.samples <= voiceBuf.Length || !vc.GetData(voiceBuf, Mathf.Clamp(voiceSrc.timeSamples, 0, vc.samples - voiceBuf.Length - 1))) { voiceSrc.GetOutputData(voiceBuf, 0); vol = Mathf.Max(0.05f, voiceSrc.volume); }
		float sum = 0f;
		for (int i = 0; i < voiceBuf.Length; i++) sum += voiceBuf[i] * voiceBuf[i];
		float rms = Mathf.Sqrt(sum / voiceBuf.Length) / vol;
		// syllables: open quickly on a loud sound, close a little slower
		float target = Mathf.Clamp01((rms - 0.015f) * 5f);
		voiceLevel = Mathf.Lerp(voiceLevel, target, 1f - Mathf.Exp(-(target > voiceLevel ? 40f : 18f) * dt));
		return voiceLevel;
	}

	// The shape of the lips: read from the sentence itself (Lingala writes its vowels as it says them, French "ou", "au", "on" are round),
	// by how far the recording is. The loudness still opens the jaw. x = round (o, u), y = wide (e, i), z = closed (m, b, p)
	string shapeText; readonly System.Collections.Generic.List<Vector4> shapes = new System.Collections.Generic.List<Vector4>(); float lipRound, lipWide, lipShut;
	public static void Shapes(string text, System.Collections.Generic.List<Vector4> to)
	{
		to.Clear(); if (string.IsNullOrEmpty(text)) return;
		string s = text.ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD); float at = 0f;
		for (int i = 0; i < s.Length; i++)
		{
			char c = s[i], n = i + 1 < s.Length ? s[i + 1] : ' ';
			if (c == '\u0301' || c == '\u0300' || c == '\u0302' || c == '\u030C' || c == '\u0308' || c == '\u0327') continue;   // accents
			float len = 0f; Vector3 v = Vector3.zero;
			if ((c == 'o' && (n == 'u' || n == 'n')) || (c == 'a' && n == 'u')) { v.x = 1f; len = 1.7f; i++; }
			else if (c == 'o' || c == 'u' || c == '\u0254') { v.x = c == 'u' ? 1f : 0.8f; len = 1.5f; }
			else if (c == 'w') { v.x = 0.9f; len = 0.7f; }
			else if (c == 'i' || c == 'y') { v.y = 1f; len = c == 'i' ? 1.3f : 0.6f; }
			else if (c == 'e' || c == '\u025B') { v.y = 0.6f; len = 1.4f; }
			else if (c == 'a') len = 1.6f;
			else if (c == 'm' || c == 'b' || c == 'p') { v.z = 1f; len = 0.8f; }
			else if (c == '.' || c == '!' || c == '?') len = i > s.Length - 3 ? 0f : 3f;
			else if (c == ',' || c == ';' || c == ':') len = 2f;
			else if (char.IsLetter(c)) len = 0.6f;
			else if (c == ' ') len = 0.25f;
			if (len <= 0f) continue;
			to.Add(new Vector4(at + len * 0.5f, v.x, v.y, v.z)); at += len;
		}
		for (int i = 0; i < to.Count; i++) { Vector4 q = to[i]; q.x /= Mathf.Max(0.01f, at); to[i] = q; }
	}
	void Lips(float dt, bool speaking)
	{
		Vector3 want = Vector3.zero;
		if (speaking && voice != null && voiceSrc != null && voiceSrc.clip != null && voice.LastWasRecording)
		{
			if (shapeText != voice.LastLingala) { shapeText = voice.LastLingala; Shapes(shapeText, shapes); }
			// (recordings begin and end with a short silence)
			float len = voiceSrc.clip.length, p = Mathf.InverseLerp(0.06f, Mathf.Max(0.2f, len - 0.12f), voiceSrc.time), best = 9f;
			foreach (Vector4 q in shapes) { float d = Mathf.Abs(q.x - p); if (d < best) { best = d; want = new Vector3(q.y, q.z, q.w); } }
		}
		float k = 1f - Mathf.Exp(-22f * dt); lipRound = Mathf.Lerp(lipRound, want.x, k); lipWide = Mathf.Lerp(lipWide, want.y, k); lipShut = Mathf.Lerp(lipShut, want.z, 1f - Mathf.Exp(-40f * dt));
	}
	// for the pictures and the checks
	// how far the lips are apart and how wide the mouth is, in mm, read from the face as it is now
	public bool Mouth(out float gap, out float width)
	{
		gap = width = 0f; if (head == null || lipsG == null || cornL == null || cornR == null || cornL.b.Length == 0 || cornR.b.Length == 0) return false;
		Vector3 up = head.TransformDirection(headUp), lo = Vector3.zero, hi = Vector3.zero, l = Vector3.zero, r = Vector3.zero; int nl = 0, nh = 0;
		for (int i = 0; i < lipSide.Length; i++) if (Mathf.Abs(lipSide[i]) < 0.012f) { if (lipLow[i]) { lo += lipsG.b[i].position; nl++; } else { hi += lipsG.b[i].position; nh++; } }
		if (nl == 0 || nh == 0) return false; gap = Vector3.Dot(hi / nh - lo / nl, up) * 1000f;
		foreach (Transform t in cornL.b) l += t.position; foreach (Transform t in cornR.b) r += t.position; width = (l / cornL.b.Length - r / cornR.b.Length).magnitude * 1000f; return true;
	}
	public Transform Head { get { return head; } }
	public void SetLips(float round, float wide, float shut) { lipRound = round; lipWide = wide; lipShut = shut; }

	void Awake() { Init(); seed = Random.value * 100f; }

	public bool Init()
	{
		if (handler != null) return true;
		Animator a = GetComponent<Animator>();
		if (a == null || a.avatar == null || !a.avatar.isHuman) { enabled = false; return false; }
		handler = new HumanPoseHandler(a.avatar, transform);
		gait = new HumanGait(a) { seed = Random.value };   // (reads the resting body, before any clip plays)
		handler.GetHumanPose(ref hp);
		restRot = hp.bodyRotation; restPos = hp.bodyPosition;
		rest = (float[])hp.muscles.Clone();
		target = (float[])rest.Clone();
		cur = (float[])rest.Clone();
		idx = new int[Names.Length];
		for (int i = 0; i < Names.Length; i++) idx[i] = M(Names[i]);
		FindFace(a); FindFingers();
		// V20: the legs, for putting the feet on the ground (curbs, slopes, steps)
		hips = a.GetBoneTransform(HumanBodyBones.Hips);
		HumanBodyBones[] la = { HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg }, lb = { HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg }, lc = { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot };
		for (int i = 0; i < 2; i++) { legA[i] = a.GetBoneTransform(la[i]); legB[i] = a.GetBoneTransform(lb[i]); legC[i] = a.GetBoneTransform(lc[i]); footRest[i] = legC[i] != null ? legC[i].position.y - transform.position.y : 0.08f; }
		// V20: standing and walking are played from motion capture (Quaternius UAL, CC0) when the controller is in the build;
		// without it (or with MocapOff) the muscles are written by this script as before
		if (!locoTried) { locoTried = true; loco = Resources.Load<RuntimeAnimatorController>("CrowdLocomotion"); }
		if (loco != null && !MocapOff && !noMocap)
		{
			a.runtimeAnimatorController = loco; a.applyRootMotion = false; a.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // (not CullUpdateTransforms: when a person came into view, Unity wrote the clip's pose over ours for one picture)
			if (idleKind < 0f) idleKind = Random.value < 0.55f ? 0f : Random.Range(1, 4);
			a.SetFloat("IdleKind", idleKind);
			anim = a; a.enabled = true; procW = 0f;
			canFight = a.layerCount > 1 && a.HasState(0, FState[(int)F.Jab]);   // (an older controller has no fight states)
		}
		else a.enabled = false;   // no animation clips: the muscles are written by this script
		return true;
	}

	void FindFace(Animator a)
	{
		head = a.GetBoneTransform(HumanBodyBones.Head);
		if (head == null) return;
		Transform[] all = head.GetComponentsInChildren<Transform>(true);
		Transform Find(string n) { foreach (Transform t in all) if (t.name == n) return t; return null; }
		Group G(Transform pivot, System.Func<string, bool> pick)
		{
			System.Collections.Generic.List<Transform> l = new System.Collections.Generic.List<Transform>();
			foreach (Transform t in all) if (t.name.StartsWith("FACIAL_") && pick(t.name)) l.Add(t);
			Group g = new Group { b = l.ToArray(), p = new Vector3[l.Count], r = new Quaternion[l.Count], pivot = pivot };
			for (int i = 0; i < l.Count; i++) { g.p[i] = l[i].localPosition; g.r[i] = l[i].localRotation; }
			return g;
		}
		jawG = G(Find("FACIAL_C_Jaw"), n => !n.Contains("Upper") && (n.Contains("LipLower") || n.Contains("Chin") || n.Contains("TeethLower") ||
			n.Contains("MouthLower") || n.Contains("Tongue") || n.Contains("LowerLip") || n.Contains("MouthInteriorLower") || n == "FACIAL_C_Jaw"));
		foreach (string side in new[] { "L", "R" })
		{
			string pre = "FACIAL_" + side + "_";
			Transform eye = Find(pre + "Eye");
			Group up = G(eye, n => n.StartsWith(pre) && ((n.Contains("EyelidUpper") && !n.Contains("Furrow")) || n.Contains("EyelashesUpper")));
			Group low = G(eye, n => n.StartsWith(pre) && (n.Contains("EyelidLower") || n.Contains("EyelashesLower")));
			Group brow = G(null, n => n.StartsWith(pre) && (n.Contains("ForeheadIn") || n.Contains("ForeheadMid") || n.Contains("Brow")));
			Group corn = G(null, n => n.StartsWith(pre) && n.Contains("LipCorner"));
			if (side == "L") { lidL = up; lowL = low; browL = brow; cornL = corn; } else { lidR = up; lowR = low; browR = brow; cornR = corn; }
		}
		lipsG = G(null, n => (n.Contains("LipUpper") || n.Contains("LipLower")) && !n.Contains("Corner"));   // (moves on top of the jaw: never reset by itself)
		Vector3 mid = Vector3.zero; foreach (Transform b in lipsG.b) mid += b.position; if (lipsG.b.Length > 0) mid /= lipsG.b.Length;
		lipSide = new float[lipsG.b.Length]; lipLow = new bool[lipsG.b.Length]; lipKeep = new Vector3[lipsG.b.Length]; for (int i = 0; i < lipSide.Length; i++) { lipSide[i] = Vector3.Dot(lipsG.b[i].position - mid, transform.right); lipKeep[i] = lipsG.b[i].localPosition; lipLow[i] = lipsG.b[i].name.Contains("LipLower"); }
		headRight = head.InverseTransformDirection(transform.right);
		headUp = head.InverseTransformDirection(transform.up);
	}

	void OnDestroy() { if (handler != null) handler.Dispose(); }

	// V20 foot IK. The person stands with their root on the ground under them (MetaHumanCast / the player's controller); here
	// each foot looks at the ground right under it: if it is higher (a curb) the leg bends to put the foot on it, if it is lower
	// (the street below the curb, the downhill side) the hips come down so that foot can reach it. The foot is tilted to the slope.
	void FootIK(float dt)
	{
		if (hips == null || legC[0] == null || legC[1] == null || legA[0] == null || legB[0] == null) return;
		float rootY = transform.position.y, k = snap ? 1f : 1f - Mathf.Exp(-14f * dt);
		Vector3[] tgt = new Vector3[2]; Vector3[] nrm = new Vector3[2]; float[] plant = new float[2];
		for (int i = 0; i < 2; i++)
		{
			Vector3 f = legC[i].position; float g; Vector3 n;
			float off = MetaHumanCast.GroundOf(new Vector3(f.x, rootY, f.z), out g, out n) ? Mathf.Clamp(g - rootY, -0.4f, 0.4f) : 0f;
			footOff[i] = Mathf.Lerp(footOff[i], off, k);
			nrm[i] = n;
			plant[i] = Mathf.Clamp01(1f - (f.y - rootY - footRest[i]) / 0.12f);   // 1 = on the ground, 0 = lifted in a step
		}
		pelvisOff = Mathf.Lerp(pelvisOff, Mathf.Min(0f, Mathf.Min(footOff[0], footOff[1])), k);
		Vector3[] f0 = { legC[0].position, legC[1].position };
		hips.position += Vector3.up * pelvisOff * ikW;
		for (int i = 0; i < 2; i++)
		{
			tgt[i] = f0[i] + Vector3.up * footOff[i];
			Quaternion footRot = legC[i].rotation;
			TwoBone(legA[i], legB[i], legC[i], Vector3.Lerp(legC[i].position, tgt[i], ikW));
			legC[i].rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, nrm[i]), plant[i] * ikW) * footRot;
		}
	}

	// bend the knee so the foot reaches the target, then swing the whole leg from the hip to point at it
	void TwoBone(Transform a, Transform b, Transform c, Vector3 target)
	{
		Vector3 pa = a.position, pb = b.position, pc = c.position;
		float la = (pb - pa).magnitude, lb = (pc - pb).magnitude;
		if (la < 1e-4f || lb < 1e-4f) return;
		float d = Mathf.Clamp((target - pa).magnitude, Mathf.Abs(la - lb) + 0.01f, la + lb - 0.002f);
		Vector3 ba = pa - pb, bc = pc - pb;
		float now = Vector3.Angle(ba, bc), want = Mathf.Acos(Mathf.Clamp((la * la + lb * lb - d * d) / (2f * la * lb), -1f, 1f)) * Mathf.Rad2Deg;
		Vector3 n = Vector3.Cross(ba, bc);
		if (n.sqrMagnitude < 1e-8f) n = -transform.right;   // a straight leg: the knee bends forward
		b.rotation = Quaternion.AngleAxis(want - now, n.normalized) * b.rotation;
		a.rotation = Quaternion.FromToRotation(c.position - pa, target - pa) * a.rotation;
	}

	// Jump straight to the new pose (after a teleport or when this body is handed to another person)
	public void Snap() { snap = true; hasLast = false; measured = 0f; fNow = F.None; down = false; lastStrike = lastHit = -99f; armsW = 0f; Lunge = 0f; softW = 0f; if (gait != null) gait.Reset(); }

	// Body calls this
	public void SetPose(Pose p, float t = 0f)
	{
		if (p == Pose.Hit && pose != Pose.Hit) hurtTimer = 1.2f;
		if (canFight && Mocap) FightEvent(p, t);
		pose = p; poseTime = t;
	}

	// ---------- the muscles: amounts added to the standing pose (directions measured on this skeleton) ----------
	void Add(K k, float v) { int i = idx[(int)k]; if (i >= 0) target[i] += v; }
	void LegFwd(bool left, float a) { Add(left ? K.LLeg : K.RLeg, -a); }
	void Knee(bool left, float bend) { Add(left ? K.LKnee : K.RKnee, -bend); }
	void ArmDown(bool left, float a) { Add(left ? K.LArmUp : K.RArmUp, -a); }
	void ArmFwd(bool left, float a) { Add(left ? K.LArmFwd : K.RArmFwd, -a); }
	void Elbow(bool left, float bend) { Add(left ? K.LElbow : K.RElbow, -bend); }

	// This body has just been given to a person who is walking at "v" (or stands), in the step "phase": the first picture is already
	// right. (Before, it was shown for one picture without any pose, and then began to walk from standing.)
	int begun = -1;
	public void Begin(Vector3 v, float stepPhase)
	{
		if (handler == null) return;
		v.y = 0f; float dt = Mathf.Max(Time.deltaTime, 0.001f);
		if (anim != null && anim.enabled) { anim.SetFloat("Speed", v.magnitude); anim.Update(0f); }
		gaitUpper = carry ? 0f : 1f; Apply(dt);              // (all weights at once)
		if (Walks && gaitW > 0.5f) gait.WalkOn(v, stepPhase);
		measured = v.magnitude; lastPos = transform.position - v * dt; hasLast = true;
		if (anim != null && anim.enabled) anim.Update(0f);
		Apply(dt); begun = Time.frameCount;
	}
	public float StepPhase { get { return Walks && gaitW > 0.5f && gait.Speed > 0.25f ? gait.Phase : -1f; } }   // -1: not walking

	void LateUpdate() { if (begun != Time.frameCount) Apply(Time.deltaTime); }

	public void Apply(float dt)
	{
		if (handler == null) return;
		clock += dt; ticks++;
		float t = clock + seed;

		// how fast the person really moves over the ground
		Vector3 p = transform.position;
		if (hasLast && dt > 0f)
		{
			Vector3 v = p - lastPos - (aside - lastAside); v.y = 0f;
			float s = v.magnitude / dt;
			if (s < 25f) measured = Mathf.Lerp(measured, s, 1f - Mathf.Exp(-10f * dt));
		}
		lastPos = p; hasLast = true; lastAside = aside;
		float sp = speed >= 0f ? speed : measured;

		System.Array.Copy(rest, target, rest.Length);
		bodyOffset = Vector3.zero; bodyRoll = 0f; bodyYaw = 0f;
		// arms relaxed by the sides, breathing
		float breathe = Mathf.Sin(t * 1.7f);
		ArmDown(true, 0.6f); ArmDown(false, 0.6f); ArmFwd(true, 0.08f); ArmFwd(false, 0.08f);
		Elbow(true, 0.18f); Elbow(false, 0.2f);
		Add(K.Chest, breathe * 0.025f);
		Add(K.LShoulder, breathe * 0.02f); Add(K.RShoulder, breathe * 0.02f);
		float rate = 12f;

		switch (pose)
		{
			case Pose.Idle:
			case Pose.Walk:
			{
				float move = Mathf.Clamp01(sp / 1.1f);
				float run = Mathf.Clamp01((sp - 2.4f) / 3f);
				// one step = half a cycle; longer steps when faster
				float step = Mathf.Lerp(0.68f, 1.45f, Mathf.Clamp01(sp / 7f)) * stepScale;
				phase += dt * sp / step * Mathf.PI * tempo;
				if (move < 0.05f) phase = Mathf.MoveTowards(phase, Mathf.Round(phase / Mathf.PI) * Mathf.PI, dt * 3f);
				float s = Mathf.Sin(phase), c = Mathf.Cos(phase);
				float leg = Mathf.Lerp(0.3f, 0.62f, run) * move * stepScale;
				LegFwd(true, s * leg); LegFwd(false, -s * leg);
				// the knee folds while the leg swings forward, and the trailing leg kicks up when running
				float swingKnee = Mathf.Lerp(0.55f, 1.25f, run) * move;
				Knee(true, Mathf.Max(0f, c) * swingKnee + Mathf.Max(0f, -s) * run * 0.5f + 0.06f * move);
				Knee(false, Mathf.Max(0f, -c) * swingKnee + Mathf.Max(0f, s) * run * 0.5f + 0.06f * move);
				Add(K.LFoot, Mathf.Max(0f, c) * 0.25f * move); Add(K.RFoot, Mathf.Max(0f, -c) * 0.25f * move);
				float arm = Mathf.Lerp(0.2f, 0.55f, run) * move * armSwing;
				ArmFwd(true, -s * arm); ArmFwd(false, s * arm);
				Elbow(true, Mathf.Lerp(0.18f, 1.05f, run) + Mathf.Max(0f, -s) * 0.15f * move);
				Elbow(false, Mathf.Lerp(0.2f, 1.05f, run) + Mathf.Max(0f, s) * 0.15f * move);
				ArmDown(true, -run * 0.12f); ArmDown(false, -run * 0.12f);
				Add(K.Spine, run * 0.22f + lean * move); Add(K.Chest, lean * 0.5f);
				Add(K.Twist, s * 0.06f * move); Add(K.ChestTwist, -s * 0.08f * move);
				Add(K.HeadNod, -run * 0.12f);
				// the hips: up and down with each step, side to side over the standing foot
				float walkBob = (Mathf.Abs(c) - 0.6f) * 0.028f * (1f - run);
				float runBob = (Mathf.Abs(s) - 0.5f) * 0.05f * run;
				bodyOffset.y = (walkBob + runBob) * move * bounce;
				bodyRoll = s * 3.5f * sway * move * (1f - run * 0.6f);
				bodyYaw = s * 4f * move;
				// standing still: weight shifts from foot to foot, the head looks around
				float idle = 1f - move;
				float shift = Mathf.Sin(t * 0.35f);
				Add(K.LLegIn, shift * 0.05f * idle); Add(K.RLegIn, -shift * 0.05f * idle);
				Knee(true, Mathf.Max(0f, shift) * 0.08f * idle); Knee(false, Mathf.Max(0f, -shift) * 0.08f * idle);
				bodyRoll += shift * 1.5f * idle;
				Add(K.HeadTurn, Mathf.Sin(t * 0.23f) * 0.2f * idle); Add(K.HeadNod, Mathf.Sin(t * 0.31f) * 0.05f * idle);
				rate = 10f;
				break;
			}
			case Pose.Guard:
			case Pose.Block:
			case Pose.Jab:
			case Pose.Cross:
			case Pose.Hook:
			case Pose.Windup:
			case Pose.Hit:
			{
				// fists up in front of the face, knees bent, light on the feet
				float bob = Mathf.Sin(t * 6f) * 0.03f;
				LegFwd(true, 0.18f); LegFwd(false, -0.12f); Knee(true, 0.22f + bob); Knee(false, 0.18f + bob);
				Add(K.LLegIn, -0.05f); Add(K.RLegIn, -0.05f);
				ArmDown(true, 0.42f); ArmDown(false, 0.45f); ArmFwd(true, 0.55f); ArmFwd(false, 0.45f);
				Elbow(true, 1.05f); Elbow(false, 1.1f); Add(K.Spine, 0.15f); Add(K.HeadNod, -0.12f);
				Add(K.Twist, -0.12f); Add(K.ChestTwist, -0.1f);
				bodyOffset.y = bob * 0.4f - 0.02f;
				float tt = Mathf.Clamp01(poseTime), hit = Mathf.Sin(tt * Mathf.PI);
				rate = 26f;
				if (pose == Pose.Jab) { ArmFwd(true, 0.32f * hit); Elbow(true, -1.05f * hit); ArmDown(true, -0.08f * hit); Add(K.Twist, -0.18f * hit); Add(K.ChestTwist, -0.15f * hit); }
				if (pose == Pose.Cross) { ArmFwd(false, 0.42f * hit); Elbow(false, -1.1f * hit); ArmDown(false, -0.1f * hit); Add(K.Twist, 0.4f * hit); Add(K.ChestTwist, 0.3f * hit); LegFwd(false, -0.1f * hit); Knee(false, 0.15f * hit); }
				if (pose == Pose.Hook)
				{
					float sw = Mathf.Clamp01(tt * 1.4f);
					ArmDown(false, -0.38f * hit); ArmFwd(false, 0.15f * hit); Elbow(false, -0.3f * hit);
					Add(K.Twist, Mathf.Lerp(-0.25f, 0.55f, sw)); Add(K.ChestTwist, Mathf.Lerp(-0.2f, 0.45f, sw));
				}
				if (pose == Pose.Windup) { ArmFwd(false, -0.45f * tt); Add(K.Twist, -0.35f * tt); Add(K.ChestTwist, -0.3f * tt); rate = 14f; }
				if (pose == Pose.Block) { ArmFwd(true, 0.2f); ArmFwd(false, 0.3f); Elbow(true, 0.35f); Elbow(false, 0.35f); ArmDown(true, -0.15f); ArmDown(false, -0.15f); Add(K.HeadNod, -0.25f); Add(K.Spine, 0.15f); }
				if (pose == Pose.Hit)
				{
					// the head snaps back, the body twists away
					Add(K.Spine, -0.45f * hit); Add(K.HeadNod, 0.55f * hit); Add(K.Twist, 0.25f * hit); Add(K.HeadTurn, 0.3f * hit);
					ArmDown(true, 0.2f * hit); ArmDown(false, 0.25f * hit); ArmFwd(true, -0.3f * hit); ArmFwd(false, -0.3f * hit);
					rate = 30f;
				}
				break;
			}
			case Pose.Kick:
			{
				float tt = Mathf.Clamp01(poseTime), hit = Mathf.Sin(tt * Mathf.PI);
				float chamber = Mathf.Clamp01(1f - Mathf.Abs(tt - 0.3f) * 3f);
				LegFwd(false, 0.95f * hit); Knee(false, 1.2f * chamber + 0.1f); Knee(true, 0.18f);
				ArmDown(true, 0.42f); ArmDown(false, 0.42f); ArmFwd(true, 0.5f); ArmFwd(false, 0.2f - 0.4f * hit); Elbow(true, 1f); Elbow(false, 0.8f);
				Add(K.Spine, -0.3f * hit); Add(K.HeadNod, -0.1f);
				rate = 40f;   // (a snap: the foot is out when the game counts the kick)
				break;
			}
			case Pose.Cheer:
			{
				float wave = Mathf.Sin(t * 7f) * 0.15f;
				ArmDown(true, -1.1f + wave); ArmDown(false, -1.1f - wave); Elbow(true, 0.3f); Elbow(false, 0.3f);
				Add(K.HeadNod, 0.15f); bodyOffset.y = Mathf.Abs(Mathf.Sin(t * 5f)) * 0.03f;
				break;
			}
			case Pose.Lie:
				// the whole body is laid down by the mover; arms and legs fall loose
				ArmDown(true, 0.15f); ArmDown(false, 0.55f); ArmFwd(true, -0.2f); Elbow(true, 0.5f); Elbow(false, 0.2f);
				LegFwd(true, 0.25f); Knee(true, 0.55f); Add(K.LLegIn, 0.1f); Add(K.RLegIn, 0.12f);
				Add(K.HeadTurn, 0.5f); Add(K.HeadNod, 0.15f);
				rate = 8f;
				break;
			case Pose.Drive:
				// sitting: thighs forward, knees bent, hands on the wheel
				LegFwd(true, 1.05f); LegFwd(false, 1.05f); Knee(true, 0.95f); Knee(false, 0.85f);
				Add(K.LLegIn, -0.05f); Add(K.RLegIn, -0.05f);
				ArmDown(true, 0.3f); ArmDown(false, 0.3f); ArmFwd(true, 0.62f); ArmFwd(false, 0.62f); Elbow(true, 0.55f); Elbow(false, 0.55f);
				Add(K.Spine, -0.12f); Add(K.HeadNod, 0.05f);
				rate = 9f;
				break;
		}

		// smooth from pose to pose (fast for punches, slower for walking)
		float k = snap ? 1f : 1f - Mathf.Exp(-rate * dt);
		for (int i = 0; i < cur.Length; i++) cur[i] = Mathf.Lerp(cur[i], Mathf.Clamp(target[i], -2f, 2f), k);
		bool standing = pose == Pose.Idle || pose == Pose.Walk || (pose == Pose.Drive && Mocap);   // (V20: driving from motion capture)
		bool fighting = Mocap && FightStep(dt, sp);
		if (Mocap)
		{
			// motion capture for standing and walking; the script's own poses for the rest, blended in and out (no snapping)
			// (step 5: punches, hits and falls are motion capture too; the kick and the block are still the script's, quickly in and out)
			bool own = pose == Pose.Kick || pose == Pose.Block || pose == Pose.Cheer;
			float wantProc = canFight ? (own ? 1f : 0f) : standing ? 0f : 1f;
			procW = snap ? wantProc : Mathf.MoveTowards(procW, wantProc, dt * (canFight ? 9f : 5f));
			anim.SetFloat("Speed", sp, 0.12f, Mathf.Max(dt, 0.0001f));
			anim.SetFloat("Carry", carry ? 1f : 0f, 0.25f, Mathf.Max(dt, 0.0001f));
			// activities when standing still (after 1.5 s), the driving pose from motion capture
			if (pose == Pose.Idle && sp < 0.15f) stillTime += dt; else stillTime = 0f;
			int want = 0;
			if (fighting) want = 50;
			else if (pose == Pose.Drive) want = (int)Act.Drive;
			else if (forceAct >= 0) want = forceAct;
			else if (stillTime > 1.5f)
			{
				actTimer -= dt;
				if (actTimer <= 0f)
				{
					System.Random rr = new System.Random(personSeed * 7919 + Mathf.FloorToInt(Time.time));
					act = ChooseAct(rr); actTimer = 5f + (float)rr.NextDouble() * 7f;
					if (act == 0) { idleKind = rr.NextDouble() < 0.4 ? 0f : rr.Next(1, 4); anim.SetFloat("IdleKind", idleKind); }
				}
				want = act;
			}
			else { act = 0; actTimer = 0f; }
			anim.SetInteger("Act", want);
			anim.SetFloat("Style", style);
			if (fighting && fNow == F.Guard && procW < 0.01f) GuardBob(t);
			anim.speed = sp > 6.5f ? sp / 6.5f : 1f;   // faster than the sprint clip: play it faster
			if (procW > 0.001f)
			{
				handler.GetHumanPose(ref ap);   // what the animation made this frame
				if (hp.muscles == null || hp.muscles.Length != cur.Length) hp.muscles = new float[cur.Length];
				for (int i = 0; i < cur.Length; i++) hp.muscles[i] = Mathf.Lerp(ap.muscles[i], cur[i], procW);
				hp.bodyPosition = Vector3.Lerp(ap.bodyPosition, restPos + bodyOffset, procW);
				hp.bodyRotation = Quaternion.Slerp(ap.bodyRotation, restRot * Quaternion.Euler(0f, bodyYaw, bodyRoll), procW);
				handler.SetHumanPose(ref hp);
			}
		}
		else
		{
			System.Array.Copy(cur, hp.muscles, cur.Length);
			hp.bodyPosition = restPos + bodyOffset;
			hp.bodyRotation = restRot * Quaternion.Euler(0f, bodyYaw, bodyRoll);
			handler.SetHumanPose(ref hp);
		}
		// the feet on the real ground: on a curb, a step or a slope each foot lands where the ground is (not in the air, not in it)
		bool seated = anim != null && anim.enabled && (anim.GetInteger("Act") == (int)Act.Drive || anim.GetInteger("Act") == (int)Act.Sit || anim.GetInteger("Act") == (int)Act.SitTalk);
		bool onFeet = (standing && !seated && camDist < 30f) || pose == Pose.Guard || pose == Pose.Block || pose == Pose.Cheer || pose == Pose.Jab || pose == Pose.Cross || pose == Pose.Hook || pose == Pose.Windup || pose == Pose.Hit;
		if (down || fNow == F.Hook || fNow == F.HookRec || fNow == F.Fall || fNow == F.Knock) onFeet = false;
		ikW = snap ? (onFeet ? 1f : 0f) : Mathf.MoveTowards(ikW, onFeet ? 1f : 0f, dt * 4f);
		if (Walks)
		{
			// standing and walking are the planted-feet gait; the clips keep the rest (sitting, selling, talking, fighting, driving)
			bool still = sp < 0.2f && gait.Speed < 0.25f;
			bool clipStand = still && !you && (idleKind > 0.5f || act != 0 || forceAct > 0);
			bool legs = (pose == Pose.Idle || pose == Pose.Walk || (pose == Pose.Guard && !still)) && !seated && !down && !clipStand && fNow == F.None;
			gaitW = snap ? (legs ? 1f : 0f) : Mathf.MoveTowards(gaitW, legs ? 1f : 0f, dt * 4.5f);
			bool clipArms = carry || armsW > 0.01f || (!still && forceAct > 0);
			gaitUpper = Mathf.MoveTowards(gaitUpper, clipArms ? 0f : 1f, dt * 4f);
			gait.stride = stepScale; gait.armSwing = armSwing; gait.sway = sway; gait.bounce = bounce; gait.lean = lean; gait.tempo = tempo; gait.woman = woman;
			gait.aside = aside; gait.upper = gaitUpper; gait.airborne = airborne;
			if (snap) gait.Reset();
			ikW = Mathf.Min(ikW, 1f - gaitW);
			if (ikW > 0.001f) FootIK(dt);
			if (gaitW > 0.001f) gait.Apply(dt, Mathf.SmoothStep(0f, 1f, gaitW), pose == Pose.Idle || still); else gait.Reset();
		}
		else if (ikW > 0.001f) FootIK(dt);
		if (canFight && Mocap) { if (down && fNow == F.Knock) softW = 0f; Soften(dt); LungeStep(dt); Fists(dt, !down && (clock - lastStrike < 1.6f || pose == Pose.Guard || pose == Pose.Block)); }
		snap = false;

		if (level != null && level.gameObject.activeSelf) level.rotation = transform.rotation;
		if (faceOn) Face(dt, t);
	}
	[System.NonSerialized] public Transform level;   // what is carried on the head: it goes with the head but never tilts

	// ---------- the face ----------
	void Face(float dt, float t)
	{
		if (head == null) return;
		Mood m = mood;
		hurtTimer -= dt;
		if (m == Mood.Auto)
		{
			if (hurtTimer > 0f || pose == Pose.Lie) m = Mood.Hurt;
			else if ((pose >= Pose.Guard && pose <= Pose.Block) || pose == Pose.Windup || clock - lastStrike < 1.6f) m = Mood.Angry;
			else if (pose == Pose.Cheer) m = Mood.Happy;
			else m = Mood.Calm;
		}
		float smile = m == Mood.Happy ? 1f : m == Mood.Calm ? 0.15f : 0f;
		float frown = m == Mood.Angry ? 1f : m == Mood.Hurt ? 0.6f : 0f;
		float squint = m == Mood.Hurt ? 0.55f : m == Mood.Angry ? 0.3f : 0f;
		float open = 0f;
		float spoken = VoiceOpen(dt);
		if (spoken >= 0f) open = spoken;
		else if (talking) open = Mathf.Clamp01(Mathf.PerlinNoise(t * 9f, seed) * 1.6f - 0.35f) * (0.6f + 0.4f * Mathf.Sin(t * 2.1f)) * 0.6f;
		Lips(dt, spoken >= 0f); open *= 1f - 0.75f * lipShut;
		if (m == Mood.Hurt && pose == Pose.Hit) open = Mathf.Max(open, 0.6f);
		if (pose == Pose.Lie) squint = 1f;
		float fk = 1f - Mathf.Exp(-14f * dt);
		faceJaw = Mathf.Lerp(faceJaw, open, talking || spoken >= 0f ? 1f - Mathf.Exp(-25f * dt) : fk);
		faceSmile = Mathf.Lerp(faceSmile, smile, fk);
		faceFrown = Mathf.Lerp(faceFrown, frown, fk);
		faceSquint = Mathf.Lerp(faceSquint, squint, fk);
		// blinking every few seconds
		blinkTimer -= dt;
		if (blinkTimer <= 0f) { blink = 1f; blinkTimer = Random.Range(2f, 5.5f); }
		blink = Mathf.MoveTowards(blink, 0f, dt * 7f);
		float lid = Mathf.Max(Mathf.Sin(blink * Mathf.PI), faceSquint * 0.55f);
		FaceBones(faceJaw, lid, faceSquint, faceFrown, faceSmile);
	}

	// Sets the facial bones directly (the editor pictures call this too)
	public void FaceBones(float jawOpen, float lid, float squint, float frown, float smile)
	{
		if (head == null || jawG == null) return;
		Vector3 right = head.TransformDirection(headRight), up = head.TransformDirection(headUp);
		for (int i = 0; i < lipKeep.Length; i++) lipsG.b[i].localPosition = lipKeep[i];
		jawOpen *= 1f - lipShut; jawG.Reset(); jawG.Turn(Quaternion.AngleAxis(jawOpen * (5.6f - 2.2f * lipRound - 2f * lipWide), right));   // (people open their mouth much less than one thinks)
		Vector3 ahead = Vector3.Cross(right, up);
		if (jawOpen > 0.01f) for (int i = 0; i < lipSide.Length; i++) { float mid1 = 1f - Mathf.Clamp01(Mathf.Abs(lipSide[i]) / 0.028f); lipsG.b[i].position += up * (jawOpen * mid1 * (lipLow[i] ? 0.0032f : 0.0014f)); }   // the lower lip hides most of the lower teeth, the upper lip lifts a little
		if (lipRound > 0.01f || lipWide > 0.01f)   // the lips: together and forward for "o", flat and wide for "i"
			for (int i = 0; i < lipSide.Length; i++) lipsG.b[i].position += right * (lipSide[i] * (0.16f * lipWide - 0.30f * lipRound)) + ahead * (0.005f * lipRound - 0.001f * lipWide);
		lidL.Reset(); lidL.Turn(Quaternion.AngleAxis(lid * 40f, right));
		lidR.Reset(); lidR.Turn(Quaternion.AngleAxis(lid * 40f, right));
		lowL.Reset(); lowL.Turn(Quaternion.AngleAxis(-squint * 9f, right));
		lowR.Reset(); lowR.Turn(Quaternion.AngleAxis(-squint * 9f, right));
		// brows: pulled down and in when angry (the person's left is -right)
		browL.Reset(); browL.Move((-up * 0.005f + right * 0.0025f) * frown);
		browR.Reset(); browR.Move((-up * 0.005f - right * 0.0025f) * frown);
		// mouth corners: up and out for a smile, down for a frown
		cornL.Reset(); cornL.Move(up * (0.006f * smile - 0.004f * frown) - right * (0.004f * smile + 0.004f * lipWide - 0.0075f * lipRound) + ahead * 0.003f * lipRound);
		cornR.Reset(); cornR.Move(up * (0.006f * smile - 0.004f * frown) + right * (0.004f * smile + 0.004f * lipWide - 0.0075f * lipRound) + ahead * 0.003f * lipRound);
	}
}
