using UnityEngine;

// Version 17: moves a MetaHuman (a Unity Humanoid) without animation files. Every frame it writes Unity's muscle
// values (HumanPoseHandler) as amounts added to the person's own standing pose, blended smoothly from pose to pose.
//  - walking and running follow how fast the person really moves over the ground (no sliding feet): the stride
//    gets longer and the steps faster as the speed goes up, the hips bob and sway, the arms swing against the legs
//  - each person has a walking style (stride, arm swing, posture, bounce, hip sway)
//  - fighting guard, jab, cross, hook, kick, block, getting hit, wind-up, cheering, lying, driving
//  - the face: blinking, talking (jaw), and moods (calm, angry, hurt, happy) moved with the facial bones
// The game's Body component sends the poses here (Body.mh), so the player, the crowd and the police all use it.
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
	Group jawG, lidL, lidR, lowL, lowR, browL, browR, cornL, cornR;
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
		voiceSrc.GetOutputData(voiceBuf, 0);
		float sum = 0f;
		for (int i = 0; i < voiceBuf.Length; i++) sum += voiceBuf[i] * voiceBuf[i];
		float rms = Mathf.Sqrt(sum / voiceBuf.Length) / Mathf.Max(0.05f, voiceSrc.volume);
		// syllables: open quickly on a loud sound, close a little slower
		float target = Mathf.Clamp01((rms - 0.015f) * 7f);
		voiceLevel = Mathf.Lerp(voiceLevel, target, 1f - Mathf.Exp(-(target > voiceLevel ? 40f : 18f) * dt));
		return voiceLevel;
	}

	void Awake() { Init(); seed = Random.value * 100f; }

	public bool Init()
	{
		if (handler != null) return true;
		Animator a = GetComponent<Animator>();
		if (a == null || a.avatar == null || !a.avatar.isHuman) { enabled = false; return false; }
		handler = new HumanPoseHandler(a.avatar, transform);
		handler.GetHumanPose(ref hp);
		restRot = hp.bodyRotation; restPos = hp.bodyPosition;
		rest = (float[])hp.muscles.Clone();
		target = (float[])rest.Clone();
		cur = (float[])rest.Clone();
		idx = new int[Names.Length];
		for (int i = 0; i < Names.Length; i++) idx[i] = M(Names[i]);
		FindFace(a);
		// V20: the legs, for putting the feet on the ground (curbs, slopes, steps)
		hips = a.GetBoneTransform(HumanBodyBones.Hips);
		HumanBodyBones[] la = { HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg }, lb = { HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg }, lc = { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot };
		for (int i = 0; i < 2; i++) { legA[i] = a.GetBoneTransform(la[i]); legB[i] = a.GetBoneTransform(lb[i]); legC[i] = a.GetBoneTransform(lc[i]); footRest[i] = legC[i] != null ? legC[i].position.y - transform.position.y : 0.08f; }
		// V20: standing and walking are played from motion capture (Quaternius UAL, CC0) when the controller is in the build;
		// without it (or with MocapOff) the muscles are written by this script as before
		if (!locoTried) { locoTried = true; loco = Resources.Load<RuntimeAnimatorController>("CrowdLocomotion"); }
		if (loco != null && !MocapOff && !noMocap)
		{
			a.runtimeAnimatorController = loco; a.applyRootMotion = false; a.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
			if (idleKind < 0f) idleKind = Random.value < 0.55f ? 0f : Random.Range(1, 4);
			a.SetFloat("IdleKind", idleKind);
			anim = a; a.enabled = true; procW = 0f;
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
	public void Snap() { snap = true; hasLast = false; measured = 0f; }

	// Body calls this
	public void SetPose(Pose p, float t = 0f)
	{
		if (p == Pose.Hit && pose != Pose.Hit) hurtTimer = 1.2f;
		pose = p; poseTime = t;
	}

	// ---------- the muscles: amounts added to the standing pose (directions measured on this skeleton) ----------
	void Add(K k, float v) { int i = idx[(int)k]; if (i >= 0) target[i] += v; }
	void LegFwd(bool left, float a) { Add(left ? K.LLeg : K.RLeg, -a); }
	void Knee(bool left, float bend) { Add(left ? K.LKnee : K.RKnee, -bend); }
	void ArmDown(bool left, float a) { Add(left ? K.LArmUp : K.RArmUp, -a); }
	void ArmFwd(bool left, float a) { Add(left ? K.LArmFwd : K.RArmFwd, -a); }
	void Elbow(bool left, float bend) { Add(left ? K.LElbow : K.RElbow, -bend); }

	void LateUpdate() { Apply(Time.deltaTime); }

	public void Apply(float dt)
	{
		if (handler == null) return;
		float t = Time.time + seed;

		// how fast the person really moves over the ground
		Vector3 p = transform.position;
		if (hasLast && dt > 0f)
		{
			Vector3 v = p - lastPos; v.y = 0f;
			float s = v.magnitude / dt;
			if (s < 25f) measured = Mathf.Lerp(measured, s, 1f - Mathf.Exp(-10f * dt));
		}
		lastPos = p; hasLast = true;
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
				rate = 24f;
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
		if (Mocap)
		{
			// motion capture for standing and walking; the script's own poses for the rest, blended in and out (no snapping)
			procW = snap ? (standing ? 0f : 1f) : Mathf.MoveTowards(procW, standing ? 0f : 1f, dt * 5f);
			anim.SetFloat("Speed", sp, 0.12f, Mathf.Max(dt, 0.0001f));
			anim.SetFloat("Carry", carry ? 1f : 0f, 0.25f, Mathf.Max(dt, 0.0001f));
			// activities when standing still (after 1.5 s), the driving pose from motion capture
			if (pose == Pose.Idle && sp < 0.15f) stillTime += dt; else stillTime = 0f;
			int want = 0;
			if (pose == Pose.Drive) want = (int)Act.Drive;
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
		ikW = snap ? (onFeet ? 1f : 0f) : Mathf.MoveTowards(ikW, onFeet ? 1f : 0f, dt * 4f);
		if (ikW > 0.001f) FootIK(dt);
		snap = false;

		if (faceOn) Face(dt, t);
	}

	// ---------- the face ----------
	void Face(float dt, float t)
	{
		if (head == null) return;
		Mood m = mood;
		hurtTimer -= dt;
		if (m == Mood.Auto)
		{
			if (hurtTimer > 0f || pose == Pose.Lie) m = Mood.Hurt;
			else if ((pose >= Pose.Guard && pose <= Pose.Block) || pose == Pose.Windup) m = Mood.Angry;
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
		jawG.Reset(); jawG.Turn(Quaternion.AngleAxis(jawOpen * 9f, right));
		lidL.Reset(); lidL.Turn(Quaternion.AngleAxis(lid * 40f, right));
		lidR.Reset(); lidR.Turn(Quaternion.AngleAxis(lid * 40f, right));
		lowL.Reset(); lowL.Turn(Quaternion.AngleAxis(-squint * 9f, right));
		lowR.Reset(); lowR.Turn(Quaternion.AngleAxis(-squint * 9f, right));
		// brows: pulled down and in when angry (the person's left is -right)
		browL.Reset(); browL.Move((-up * 0.005f + right * 0.0025f) * frown);
		browR.Reset(); browR.Move((-up * 0.005f - right * 0.0025f) * frown);
		// mouth corners: up and out for a smile, down for a frown
		cornL.Reset(); cornL.Move(up * (0.006f * smile - 0.004f * frown) - right * 0.004f * smile);
		cornR.Reset(); cornR.Move(up * (0.006f * smile - 0.004f * frown) + right * 0.004f * smile);
	}
}
