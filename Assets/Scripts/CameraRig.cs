using UnityEngine;

// Third-person camera. The mouse turns it. In a car it goes back behind the car by itself.
// It moves closer when a wall is in the way.
public class CameraRig : MonoBehaviour
{
	public Transform target;
	public float footDistance = 5.5f;
	public float footHeight = 1.8f;
	public float carDistance = 8.5f;
	public float carHeight = 2.6f;
	public float mouseSensitivity = 3f;
	public bool titleMode;
	public bool lookScreen = true;                       // title = the "Your look" screen
	public Vector3 lookOffset = new Vector3(0f, 1.35f, -3.6f);

	[Header("Inside the car (V)")]
	public bool insideView;
	public Vector3 driverEyes = new Vector3(-0.45f, 1.56f, -0.2f);   // where your eyes are, sitting at the wheel
	float lookAround;

	public float Yaw { get { return yaw; } }

	float yaw;
	float pitch = 12f;
	bool followCar;
	float lastMouse = -10f;
	const int Mask = ~((1 << 2) | (1 << 30) | (1 << 31));   // ignore the player, cars, place pins and map icons

	static bool noPad;
	static Vector2 PadLook()
	{
		if (noPad) return Vector2.zero;
		try
		{
			Vector2 v = new Vector2(Input.GetAxisRaw("Pad Look X"), -Input.GetAxisRaw("Pad Look Y")); float m = v.magnitude;
			return m < 0.18f ? Vector2.zero : v / m * Mathf.Pow(Mathf.InverseLerp(0.18f, 1f, m), 1.6f);   // fine near the middle, fast at the edge
		}
		catch (System.ArgumentException) { noPad = true; return Vector2.zero; }   // (the axes are not in this project's settings)
	}

	float customDistance, customHeight;

	// V20p: on foot the camera is a person following you, not a pole fixed to your back: a little to the right so you see the
	// street ahead, closer when you stand or walk, further back when you sprint; stairs and curbs do not shake it; it turns
	// slowly behind you when you leave the mouse alone; a wall brings it in at once and it goes back out gently.
	Vector3 soft, softV; float softDist = 4f, shoulder = 0.4f, footFov = -1f, wide, swayT; Transform softOf; Camera cam; PlayerController walker;
	void OnFoot(float dt, float sens)
	{
		if (softOf != target) { softOf = target; soft = target.position; softV = Vector3.zero; walker = target.GetComponent<PlayerController>(); }
		if ((target.position - soft).sqrMagnitude > 9f) { soft = target.position; softV = Vector3.zero; }
		float speed = walker != null ? walker.CurrentSpeed : 0f, fast = Mathf.InverseLerp(2.5f, 6.6f, speed);
		Vector3 to = target.position;
		float y = Mathf.SmoothDamp(soft.y, to.y, ref softV.y, walker != null && walker.Airborne ? 0.10f : 0.16f, 50f, dt);
		soft.x = Mathf.SmoothDamp(soft.x, to.x, ref softV.x, 0.07f, 100f, dt); soft.z = Mathf.SmoothDamp(soft.z, to.z, ref softV.z, 0.07f, 100f, dt); soft.y = y;
		if (speed > 0.6f && Time.time - lastMouse > 1.6f)
		{
			float off = Mathf.DeltaAngle(yaw, target.eulerAngles.y);
			if (Mathf.Abs(off) < 135f) yaw += off * Mathf.Clamp01(dt * Mathf.Lerp(0.7f, 1.5f, fast));   // (walking towards the camera: leave it)
			pitch = Mathf.Lerp(pitch, 11f, dt * 0.6f);
		}
		float wantDist = Mathf.Lerp(Mathf.Lerp(3.7f, 4.1f, Mathf.Clamp01(speed / 1.6f)), 5.0f, fast), height = Mathf.Lerp(1.52f, 1.45f, fast);
		Quaternion q = Quaternion.Euler(pitch, yaw, 0);
		Vector3 chest = soft + Vector3.up * height, side = Quaternion.Euler(0, yaw, 0) * Vector3.right;
		RaycastHit h;
		float room = Physics.SphereCast(chest, 0.2f, side, out h, 0.45f, Mask, QueryTriggerInteraction.Ignore) ? Mathf.Max(0f, h.distance - 0.05f) : 0.42f;
		shoulder = Mathf.Lerp(shoulder, room, 1f - Mathf.Exp(-6f * dt));
		Vector3 pivot = chest + side * shoulder, back = q * Vector3.back;
		if (Physics.SphereCast(pivot, 0.22f, back, out h, wantDist, Mask, QueryTriggerInteraction.Ignore)) wantDist = Mathf.Max(0.6f, h.distance - 0.08f);
		softDist = wantDist < softDist ? Mathf.Lerp(softDist, wantDist, 1f - Mathf.Exp(-30f * dt)) : Mathf.Lerp(softDist, wantDist, 1f - Mathf.Exp(-2.6f * dt));
		if (wantDist < softDist - 0.02f && wantDist < 3f) softDist = wantDist;   // never look through a wall
		swayT += dt * (1f + speed * 0.5f); float s = 0.012f + 0.02f * fast;
		Vector3 hand = side * (Mathf.PerlinNoise(swayT * 0.7f, 3f) - 0.5f) * s + Vector3.up * (Mathf.PerlinNoise(swayT * 0.9f, 7f) - 0.5f) * s;
		transform.position = pivot + back * softDist + hand;
		transform.rotation = q;
		wide = Mathf.Lerp(wide, fast * 6f, 1f - Mathf.Exp(-3f * dt));
		if (cam == null) cam = GetComponent<Camera>();
		if (cam != null) { if (footFov < 0f) footFov = cam.fieldOfView; cam.fieldOfView = footFov + wide; }
	}

	public void SetTarget(Transform t, bool car)
	{
		SetTarget(t, car, 0f, 0f);
	}

	// A plane needs the camera further back: give a distance and height
	public void SetTarget(Transform t, bool car, float distance, float height)
	{
		target = t;
		followCar = car;
		customDistance = distance;
		customHeight = height;
		if (car)
			yaw = t.eulerAngles.y;
	}

	public void SetYaw(float value) { yaw = value; }
	public void SetPitch(float value) { pitch = value; }

	void LateUpdate()
	{
		if (target == null)
			return;
		float dt = Time.deltaTime;

		// Version 14: the "Your look" screen: the camera looks at you, standing on your little stage
		if (titleMode && lookScreen)
		{
			Vector3 p = target.position;
			transform.position = p + lookOffset;
			transform.LookAt(p + Vector3.up * 1.0f);
			return;
		}
		// Title screen: slowly fly around the city
		if (titleMode)
		{
			yaw += dt * 5f;
			Vector3 center = new Vector3(230, 10, -20);
			transform.position = center + Quaternion.Euler(0, yaw, 0) * new Vector3(0, 190, -420);
			transform.LookAt(center);
			return;
		}

		float mx = 0, my = 0;
		if (Cursor.lockState == CursorLockMode.Locked)
		{
			mx = Input.GetAxis("Mouse X");
			my = Input.GetAxis("Mouse Y");
		}
		Vector2 pad = PadLook(); mx += pad.x * dt * 55f; my += pad.y * dt * 38f;   // the right stick of a controller
		if (Mathf.Abs(mx) + Mathf.Abs(my) > 0.01f)
			lastMouse = Time.time;
		float sens = mouseSensitivity * GameSettings.Mouse;   // Version 15: the Mouse settings
		if (GameSettings.InvertY) my = -my;
		yaw += mx * sens;
		pitch = Mathf.Clamp(pitch - my * sens, -5f, 55f);

		if (followCar && Time.time - lastMouse > 1.2f)
		{
			yaw = Mathf.LerpAngle(yaw, target.eulerAngles.y, dt * 4f);
			pitch = Mathf.Lerp(pitch, 10f, dt * 2f);
		}

		// Inside the car: you see through the front window, the mouse lets you look left and right
		if (insideView && followCar && target.GetComponent<CarController>() != null)
		{
			lookAround = Mathf.Clamp(lookAround + mx * sens, -100f, 100f);
			if (Time.time - lastMouse > 1.2f)
				lookAround = Mathf.Lerp(lookAround, 0, dt * 3f);
			transform.SetPositionAndRotation(target.TransformPoint(driverEyes), target.rotation * Quaternion.Euler(4f, lookAround, 0));
			return;
		}

		if (!followCar && customDistance <= 0 && !MetaHumanMotion.OldMotion) { OnFoot(dt, sens); return; }
		if (footFov > 0f && wide > 0f) { wide = 0f; cam.fieldOfView = footFov; }
		softOf = null;
		float distance = customDistance > 0 ? customDistance : followCar ? carDistance : footDistance;
		float height = customHeight > 0 ? customHeight : followCar ? carHeight : footHeight;
		Vector3 pivot = target.position + Vector3.up * height;
		Vector3 back = Quaternion.Euler(pitch, yaw, 0) * Vector3.back;
		Vector3 want = pivot + back * distance;

		RaycastHit hit;
		if (Physics.SphereCast(pivot, 0.3f, back, out hit, distance, Mask, QueryTriggerInteraction.Ignore))
			want = pivot + back * Mathf.Max(0.5f, hit.distance - 0.1f);

		transform.position = want;
		transform.rotation = Quaternion.LookRotation(pivot - want);
	}
}
