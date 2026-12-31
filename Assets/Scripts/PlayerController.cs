using UnityEngine;

// Walk, run and jump. Moves the way the camera is looking.
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
	public float walkSpeed = 4.5f;
	public float runSpeed = 9f;
	public float jumpSpeed = 6f;
	public float gravity = 20f;
	public float turnSpeed = 720f;

	[Header("Body parts that swing when walking")]
	public Transform leftLeg;
	public Transform rightLeg;
	public Transform leftArm;
	public Transform rightArm;

	// Test hooks for the play-mode checks
	[HideInInspector] public Vector2 testMove;
	[HideInInspector] public bool testRun;

	public float CurrentSpeed { get; private set; }

	CharacterController cc;
	// V20p: someone walking into the side of a bus climbed its wheel ball (0.82 m up, then stuck). The wheels stay as they
	// are (balls inside the body made the cars stick on curbs more: 12+ stops in 6 km against 7); you slide off them instead.
	static readonly bool ClimbWheels = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-climbWheels") >= 0;
	Vector3 wheelPush;
	public int WheelSlides { get; private set; }   // (for the tests)
	void OnControllerColliderHit(ControllerColliderHit hit)
	{
		if (ClimbWheels || !(hit.collider is SphereCollider) || hit.collider.attachedRigidbody == null || hit.normal.y < 0.05f) return;
		if (hit.collider.GetComponentInParent<CarController>() == null) return;
		Vector3 away = hit.normal; away.y = 0f;
		if (away.sqrMagnitude < 0.0001f) { away = transform.position - hit.collider.bounds.center; away.y = 0f; }
		if (away.sqrMagnitude < 0.0001f) return;
		if (wheelPush == Vector3.zero) WheelSlides++;
		wheelPush = away.normalized * 2.5f + Vector3.down * 3f;
	}
	Body body;
	float verticalSpeed;
	float walkCycle;

	public bool Grounded { get { return cc != null && cc.isGrounded; } }
	public float WalkCycle { get { return walkCycle; } }

	void Awake()
	{
		cc = GetComponent<CharacterController>();
		cc.minMoveDistance = 0f;   // (at 1000 frames a second a step is under a millimetre: Unity skipped it and you never started)
		body = GetComponent<Body>();
	}

	// V20p: you move like a person. Walking is 1.6 m/s, a jog 3.8, a sprint 6.6 (before: "walking" at 4.5 and running at 9 m/s, full
	// speed in one frame and turning like a robot; that is why the legs could never look right). The body has weight: it needs a
	// moment to speed up and to stop, slows down in a sharp turn, turns on its feet before it walks the other way, and goes a
	// little slower uphill. (-oldMotion = as before, to compare)
	//   keyboard:   W A S D = walk, hold Shift = jog, Shift twice and hold = sprint, Z = always jog (on / off)
	//   controller: left stick a little = walk, all the way = jog, press the stick (or A) = sprint until you let go
	// It answers at once: you are at walking speed a third of a second after the key, whatever way you were facing.
	public const float Walk = 1.75f, Jog = 4.0f, Sprint = 6.8f;
	[HideInInspector] public bool testSprint;
	public bool Airborne { get { return airTime > 0.14f; } }
	public bool Sprinting { get { return sprint; } }
	float airTime, blocked, turnV, now, lastShift = -9f, hill; bool sprint, jumped; Vector2 lastTest; float testYaw;

	public static bool AlwaysJog;
	static bool Keys() { return Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.RightArrow); }
	// (button numbers of an Xbox or PlayStation pad on macOS: A / cross and the left stick, older and newer drivers)
	static bool PadSprint() { return Input.GetKeyDown(KeyCode.JoystickButton8) || Input.GetKeyDown(KeyCode.JoystickButton11) || Input.GetKeyDown(KeyCode.JoystickButton16) || Input.GetKeyDown(KeyCode.JoystickButton0); }
	[HideInInspector] public bool testStick;     // the checks: testMove is a controller stick

	// how fast you want to go, for how far the stick is pushed
	public static float StickSpeed(float push) { return push < 0.62f ? Mathf.Lerp(0.8f, Walk, Mathf.InverseLerp(0.15f, 0.55f, push)) : Mathf.Lerp(Walk, Jog, Mathf.InverseLerp(0.62f, 0.95f, push)); }

	void Move(Vector2 input, bool run, bool playing, float yaw, float dt)
	{
		bool stick = testStick || (playing && testMove == Vector2.zero && input != Vector2.zero && !Keys());
		if (playing && Input.GetKeyDown(KeyCode.Z)) AlwaysJog = !AlwaysJog;
		if (playing && !stick && AlwaysJog) run = true;
		Vector3 move = Quaternion.Euler(0, yaw, 0) * new Vector3(input.x, 0, input.y);
		float amount = move.magnitude;
		if (playing && (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift)))
		{
			if (Time.unscaledTime - lastShift < 0.4f) sprint = true;
			lastShift = Time.unscaledTime;
		}
		if (stick && playing && PadSprint()) sprint = true;
		if ((!run && !stick) || amount < 0.1f) sprint = false;
		float want = amount < 0.1f ? 0f : testSprint || sprint ? Sprint : stick && !run ? StickSpeed(amount) : run ? Jog : Walk;

		// turning: quick when standing or walking, in a curve when running; it starts and ends softly
		float face = transform.eulerAngles.y, off = 0f;
		if (amount > 0.1f)
		{
			off = Mathf.DeltaAngle(face, Quaternion.LookRotation(move).eulerAngles.y);
			float most = Mathf.Lerp(430f, 210f, Mathf.InverseLerp(1.75f, 6.8f, now));
			turnV = Mathf.MoveTowards(turnV, Mathf.Clamp(off * 9f, -most, most), 4200f * dt);
			if (Mathf.Abs(turnV * dt) > Mathf.Abs(off)) turnV = off / Mathf.Max(dt, 0.0001f);
		}
		else turnV = Mathf.MoveTowards(turnV, 0f, 4200f * dt);
		transform.rotation = Quaternion.Euler(0, face + turnV * dt, 0);

		// a sharp turn costs speed; turning right round means stopping first
		float sharp = Mathf.Abs(off);
		want *= sharp > 110f ? 0.12f : Mathf.Lerp(1f, 0.45f, Mathf.InverseLerp(35f, 110f, sharp));
		want *= 1f - Mathf.Clamp(hill, -0.2f, 0.6f) * 0.45f;
		float rate = want > now ? Mathf.Lerp(5.2f, 5.6f, Mathf.InverseLerp(0f, 2f, now)) : Mathf.Lerp(4.5f, 8.5f, Mathf.InverseLerp(1.5f, 6f, now));
		if (cc.isGrounded || airTime < 0.1f) now = Mathf.MoveTowards(now, want, rate * dt);

		if (cc.isGrounded)
		{
			airTime = 0f; jumped = false;
			verticalSpeed = -2f - now * 0.7f;                 // (stays on the stairs and the hill on the way down)
			if (playing && Input.GetKeyDown(KeyCode.Space)) { verticalSpeed = Mathf.Min(jumpSpeed, 5.2f); jumped = true; airTime = 0.15f; }
		}
		else
		{
			airTime += dt;
			if (!jumped && verticalSpeed < -1.9f && airTime < dt * 1.5f) verticalSpeed = -1f;   // walked over an edge: fall from rest
			verticalSpeed -= gravity * dt;
		}
		Vector3 from = transform.position;
		cc.Move((transform.forward * now + Vector3.up * verticalSpeed) * dt);
		Vector3 d = transform.position - from; float flat = new Vector2(d.x, d.z).magnitude;
		// walked into a wall: you stop, the legs do not go on
		// (only when it lasts: one tiny blocked step at a high frame rate is not a wall)
		blocked = dt > 0f && flat / dt < now * 0.5f ? blocked + dt : 0f;
		if (blocked > 0.05f) now = Mathf.MoveTowards(now, Mathf.Max(0.0f, flat / dt), 14f * dt);
		hill = Mathf.Lerp(hill, cc.isGrounded && flat > 0.001f ? Mathf.Clamp(d.y / flat, -0.6f, 0.6f) : 0f, 1f - Mathf.Exp(-5f * dt));
		CurrentSpeed = now;
	}

	void Update()
	{
		TosakanaGame game = TosakanaGame.Instance;
		bool playing = game == null || game.IsPlaying;
		float dt = Time.deltaTime;

		Vector2 input = testMove;
		bool run = testRun;
		if (playing)
		{
			input += new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
			run |= Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
		}
		else
			input = Vector2.zero;
		input = Vector2.ClampMagnitude(input, 1f);

		// Move the way the camera looks
		// (V20p: in Gombe too. Before, Gombe used the way you already face: left, right and back only made you spin on the spot)
		float yaw = game != null ? game.cameraRig.Yaw : transform.eulerAngles.y;
		if (game == null && !MetaHumanMotion.OldMotion)
		{
			BenchmarkPlay bp = BenchmarkPlay.Instance;
			if (testMove != lastTest) { testYaw = transform.eulerAngles.y; lastTest = testMove; }   // (a check walks from where it faces)
			yaw = testMove != Vector2.zero ? testYaw : bp != null && bp.rig != null ? bp.rig.Yaw : yaw;
		}
		if (!MetaHumanMotion.OldMotion) Move(input, run || testSprint, playing, yaw, dt);
		else
		{
			Vector3 move = Quaternion.Euler(0, yaw, 0) * new Vector3(input.x, 0, input.y);
			float speed = run ? runSpeed : walkSpeed;
			if (move.sqrMagnitude > 0.01f)
				transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(move), turnSpeed * dt);
			if (cc.isGrounded)
			{
				verticalSpeed = -1f;
				if (playing && Input.GetKeyDown(KeyCode.Space))
					verticalSpeed = jumpSpeed;
			}
			else
				verticalSpeed -= gravity * dt;
			cc.Move((move * speed + Vector3.up * verticalSpeed) * dt);
			CurrentSpeed = move.magnitude * speed;
		}

		// V20p: walking into a car's wheel (a ball that sticks out at the side) slides you off it instead of up it
		if (wheelPush != Vector3.zero) { cc.Move(wheelPush * dt); wheelPush = Vector3.zero; }

		// Swing arms and legs (with knees and elbows bending)
		walkCycle += dt * CurrentSpeed * (MetaHumanMotion.OldMotion ? 1.7f : Mathf.Lerp(3.9f, 2.6f, CurrentSpeed / 6f));
		if (body != null)
		{
			body.Walk(walkCycle, Mathf.Clamp01(CurrentSpeed / 6f) + (CurrentSpeed > 0.2f ? 0.25f : 0f));
			return;
		}
		float swing = Mathf.Sin(walkCycle) * Mathf.Clamp01(CurrentSpeed / 3f) * 35f;
		if (leftLeg != null) leftLeg.localRotation = Quaternion.Euler(swing, 0, 0);
		if (rightLeg != null) rightLeg.localRotation = Quaternion.Euler(-swing, 0, 0);
		if (leftArm != null) leftArm.localRotation = Quaternion.Euler(-swing * 0.8f, 0, 0);
		if (rightArm != null) rightArm.localRotation = Quaternion.Euler(swing * 0.8f, 0, 0);
	}

	public void Teleport(Vector3 position, float yaw)
	{
		if (cc == null)
			cc = GetComponent<CharacterController>();
		cc.enabled = false;
		transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
		cc.enabled = true;
		verticalSpeed = 0; now = turnV = hill = airTime = blocked = 0f; CurrentSpeed = 0f;
	}
}
