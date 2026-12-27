using UnityEngine;

// Version 19c: how Kinshasa's own vehicles drive. Each kind has its own engine power, weight, brakes, tyre grip, turning circle and
// springs, so a loaded bus pulls away slowly, needs a long road to stop and leans in a bend, and a wewa is quick and light.
// The numbers are typical for the class of vehicle (a small hatchback, an old 207-type van, a County-type midibus, a 12 m city bus,
// a 125 cc moto); they are not measurements of one real vehicle.
// The tyres: engine, brakes and bends share one amount of grip, which is lower on dirt. What the tyres cannot hold slides,
// and the slide ends as fast as the grip allows (never like ice, never glued to the road).
[System.Serializable]
public class DriveSpec
{
	public float power;        // engine watts per kg
	public float pull;         // strongest normal acceleration (m/s2); first gear can pull harder uphill
	public float brake;        // hard braking on dry asphalt (m/s2)
	public float grip;         // sideways grip on dry asphalt, in g
	public float turnRadius;   // the smallest circle (m, radius)
	public float steerTime;    // seconds from straight to full lock
	public float springHz, damping, pitchSoft, rollSoft;   // springs: how fast they swing, and degrees per m/s2
	public float axleFront, axleBack, track, wheelR;
	public bool moto;
}

[RequireComponent(typeof(CarController))]
public class VehicleBody : MonoBehaviour
{
	const float G = 9.81f;
	public DriveSpec spec;
	public Transform sway;            // everything on the springs (the wheels stay on the road)

	public bool Grounded { get; private set; }
	public WorldTile.Surface Surface { get; private set; }
	public float Slide { get; private set; }      // sideways speed over the road (m/s)
	public float Grade { get; private set; }      // slope along the vehicle: 0.1 = climbs 10 %
	public float SideG { get; private set; }
	public float SwayPitch { get { return pitch; } }
	public float PotholeNow { get; private set; }   // metres a wheel is down in a hole now
	float lastHolePitch, lastHoleRoll, lastHoleHeave;
	public float SwayRoll { get { return roll; } }

	Vector3 up = Vector3.up;
	bool settle = true;               // just put down: take the slope of the road at once
	float gas, pedal, wheel, nextSurface, dist;
	float pitch, pitchV, roll, rollV, heave, heaveV, accLong, accSide;

	// tyre grip: dry asphalt 1; dirt 0.65; in the rain wet asphalt 0.65 (old, worn tyres), mud 0.4 (the earth turns slippery); rolling: mud holds the wheels
	public static float? testWet;   // (the physics lab)
	static float WetNow { get { return testWet ?? Weather.Wet; } }
	static float Grip(WorldTile.Surface s) { float w = WetNow; return s == WorldTile.Surface.Paved ? 1f - 0.35f * w : s == WorldTile.Surface.Dirt ? 0.65f - 0.25f * w : 0.55f - 0.25f * w; }
	static float Rolling(WorldTile.Surface s) { float w = WetNow; return s == WorldTile.Surface.Paved ? 0.015f : s == WorldTile.Surface.Dirt ? 0.035f + 0.04f * w : 0.06f + 0.06f * w; }
	public float GripNow { get { return spec.grip * Grip(Surface); } }

	public void Rest() { settle = true; gas = pedal = wheel = 0f; accLong = accSide = 0f; }

	// The fastest this vehicle can take a bend of this radius without sliding (for the drivers)
	public float CornerSpeed(float radius) { return Mathf.Sqrt(Mathf.Max(0.5f, radius) * spec.grip * Grip(Surface) * G * 0.7f); }

	// One physics step. Returns the forward speed; steerNow: how hard it turns (yaw rate / turnRate), for the leaning moto.
	public float Drive(Rigidbody rb, float throttle, float steer, bool brake, float maxSpeed, float reverseSpeed, float turnRate, float dt, out float steerNow)
	{
		if (Time.time >= nextSurface) { nextSurface = Time.time + 0.2f; FindSurface(); }
		FindGround(dt);
		// its nose keeps pointing the same way, laid on the slope (going through a compass angle made it steer itself off a hill)
		Quaternion rot = Quaternion.LookRotation(Vector3.ProjectOnPlane(rb.rotation * Vector3.forward, up), up);
		Vector3 fwd = rot * Vector3.forward, right = rot * Vector3.right, v = rb.velocity;
		float vf = Vector3.Dot(v, fwd), vs = Vector3.Dot(v, right), vn = Vector3.Dot(v, up);
		Grade = fwd.y;
		steerNow = 0f;
		// feet and hands take time: pedals and steering wheel do not jump
		gas = Mathf.MoveTowards(gas, throttle, dt * 4f);
		pedal = Mathf.MoveTowards(pedal, brake ? 1f : 0f, dt * 6f);
		wheel = Mathf.MoveTowards(wheel, steer, dt / Mathf.Max(0.05f, spec.steerTime));
		rb.angularVelocity = Vector3.zero;
		if (!Grounded) { rb.MoveRotation(rot); Slide = vs; accLong = accSide = 0f; return vf; }   // in the air: only gravity

		// (in the rain the old drum brakes hold about 15 % less: water in the drums)
		float mu = Grip(Surface), speed = Mathf.Abs(vf);
		float hill = -G * fwd.y;                       // gravity along the road (minus = holds back going up)
		float roll0 = Rolling(Surface) * G;
		float drag = Mathf.Max(0f, spec.power / maxSpeed - 0.015f * G) / (maxSpeed * maxSpeed) * vf * vf;   // so the engine just reaches maxSpeed
		float push = 0f, hold = roll0 + drag;
		bool on = Mathf.Abs(throttle) > 0.05f, against = on && vf * throttle < 0f && speed > 0.5f;
		if (against) hold += Mathf.Min(spec.brake * (1f - 0.15f * WetNow), mu * G * 0.95f) * Mathf.Abs(gas);             // the other pedal is the brake
		else if (on)
		{
			float dir = Mathf.Sign(throttle), top = dir > 0 ? maxSpeed : reverseSpeed;
			float most = Mathf.Min(spec.power / Mathf.Max(speed, 2f), mu * G * 0.55f);             // engine, and what the driven wheels can hold
			float want = spec.pull * (dir > 0 ? 1f : 0.7f) * Mathf.Abs(gas) + hold + Mathf.Max(0f, -hill * dir);
			if (speed < top) push = dir * Mathf.Min(want, most);
		}
		else hold += speed < 0.6f ? spec.brake : 0.5f;                                            // engine braking; standing still: the handbrake
		if (pedal > 0f) hold += Mathf.Min(spec.brake * (1f - 0.15f * WetNow), mu * G * 0.95f) * pedal;
		float before = vf;
		vf = Mathf.MoveTowards(vf + (push + hill) * dt, 0f, hold * dt);
		float along = (vf - before) / dt;

		// bends: the turning circle at low speed, the tyres' grip at speed; braking and pulling leave less grip for the bend
		float side = spec.grip * mu * G * Mathf.Sqrt(1f - Mathf.Min(0.75f, Mathf.Pow((along - hill) / (mu * G), 2f)));
		float curve = Mathf.Min(1f / spec.turnRadius, side * 0.88f / Mathf.Max(1f, vf * vf));
		float yawRate = vf * wheel * curve;
		steerNow = yawRate * Mathf.Rad2Deg / Mathf.Max(1f, turnRate);
		SteerAngle = Mathf.Atan((spec.axleFront - spec.axleBack) * wheel * curve) * Mathf.Rad2Deg;
		Vector3 flat = fwd * vf + right * vs;
		Quaternion turn = Quaternion.AngleAxis(yawRate * Mathf.Rad2Deg * dt, up);
		Vector3 fwd2 = turn * fwd, right2 = turn * right;
		float vs2 = Mathf.MoveTowards(Vector3.Dot(flat, right2), 0f, side * dt);
		Slide = vs2;
		SideG = vf * yawRate / G;
		rb.MoveRotation(turn * rot);
		rb.velocity = fwd2 * vf + right2 * vs2 + up * vn;
		// the tyres hold the vehicle on a slope: gravity along the road is already counted in "hill"
		Vector3 g = Physics.gravity;
		rb.AddForce(-(g - up * Vector3.Dot(g, up)), ForceMode.Acceleration);
		accLong = Mathf.Lerp(accLong, along, dt * 12f); accSide = Mathf.Lerp(accSide, vf * yawRate, dt * 12f);
		dist += speed * dt;
		return vf;
	}

	public float SteerAngle { get; private set; }

	// the slope under the wheels (cars are on layer 2, which rays pass through)
	void FindGround(float dt)
	{
		Vector3 fl, fr, bl, br, n = Vector3.up;
		int hits = 0; float low = 0f;
		float w = spec.moto ? 0.15f : spec.track * 0.5f;
		if (Hit(-w, spec.axleFront, out fl, ref low)) hits++;
		if (Hit(w, spec.axleFront, out fr, ref low)) hits++;
		if (Hit(-w, spec.axleBack, out bl, ref low)) hits++;
		if (Hit(w, spec.axleBack, out br, ref low)) hits++;
		Grounded = hits >= 2 && low / hits < 0.4f;   // (the wheels hang less than 40 cm above the road)
		if (hits == 4)
		{
			Vector3 f = (fl + fr - bl - br) * 0.5f, r = (fr + br - fl - bl) * 0.5f;   // (a moto too stands on the road's own slope; MotoLean keeps the rider upright)
			n = Vector3.Cross(f, r).normalized;
			if (Vector3.Angle(n, Vector3.up) > 22f) n = Vector3.Slerp(Vector3.up, n, 22f / Vector3.Angle(n, Vector3.up));   // a curb or a hole, not a hill
		}
		else n = up;
		up = settle && hits == 4 ? n : Vector3.Slerp(up, n, Mathf.Clamp01(dt * 9f)).normalized;
		if (hits == 4) settle = false;
	}

	// straight down from above the wheel (a long bus put down on a steep hill has its front wheels under the road for a moment)
	bool Hit(float x, float z, out Vector3 p, ref float low)
	{
		RaycastHit h;
		Vector3 foot = transform.TransformPoint(new Vector3(x, 0f, z)); float above = 0.8f + Mathf.Abs(z) * 0.25f;
		bool ok = Physics.Raycast(foot + Vector3.up * above, Vector3.down, out h, above + 1.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
		p = h.point;
		if (ok) low += foot.y - p.y;
		return ok;
	}

	public static WorldTile.Surface? testSurface;   // (the physics lab: tools/physlab)
	void FindSurface()
	{
		if (testSurface.HasValue) { Surface = testSurface.Value; return; }
		Surface = WorldTile.Surface.Paved;   // (hand-built Gombe: asphalt)
		KinshasaWorld w = KinshasaWorld.Instance;
		if (w == null) return;
		Vector3 real = transform.position + FloatingOrigin.WorldOffset;
		if (KinshasaWorld.InHandBuiltGombe(real)) return;
		WorldTile t = w.TileAt(real);
		if (t != null) Surface = t.SurfaceAt(real.x - Mathf.Floor(real.x / t.size) * t.size, real.z - Mathf.Floor(real.z / t.size) * t.size);
	}

	// The springs: the body dips when braking, squats when pulling away, leans out of bends, and shakes on dirt
	public void Springs(float speed, MotoLean moto) { Springs(speed, moto, Mathf.Min(Time.deltaTime, 0.05f)); }
	public void Springs(float speed, MotoLean moto, float dt)
	{
		if (dt <= 0f || sway == null) return;
		float rough = Surface == WorldTile.Surface.Paved ? 0.004f : Surface == WorldTile.Surface.Dirt ? 0.03f : 0.045f;
		rough *= Mathf.Clamp01(Mathf.Abs(speed) / 6f);
		float b1 = Mathf.PerlinNoise(dist * 0.9f, 3.1f) - 0.5f, b2 = Mathf.PerlinNoise(dist * 0.7f, 17.7f) - 0.5f, b3 = Mathf.PerlinNoise(dist * 0.6f, 41.3f) - 0.5f;
		float w = spec.springHz * 2f * Mathf.PI;
		Spring(ref pitch, ref pitchV, Mathf.Clamp(-accLong * spec.pitchSoft, -4f, 4f) + b2 * rough * 50f, w, dt);
		Spring(ref roll, ref rollV, Mathf.Clamp(accSide * spec.rollSoft, -5f, 5f) + b3 * rough * 60f, w, dt);
		// potholes: each wheel that drops in tips the body that way (and a fast hit kicks the springs)
		float holeHeave = 0f, holePitch = 0f, holeRoll = 0f;
		if (Surface == WorldTile.Surface.Dirt)
		{
			float tw = spec.moto ? 0f : spec.track * 0.5f; Vector3 off = FloatingOrigin.WorldOffset;
			float fl = RoadFeatures.WheelDrop(transform.TransformPoint(new Vector3(-tw, 0, spec.axleFront)) + off, spec.wheelR), fr = RoadFeatures.WheelDrop(transform.TransformPoint(new Vector3(tw, 0, spec.axleFront)) + off, spec.wheelR);
			float bl = RoadFeatures.WheelDrop(transform.TransformPoint(new Vector3(-tw, 0, spec.axleBack)) + off, spec.wheelR), br = RoadFeatures.WheelDrop(transform.TransformPoint(new Vector3(tw, 0, spec.axleBack)) + off, spec.wheelR);
			float len = Mathf.Max(1f, spec.axleFront - spec.axleBack);
			holeHeave = -(fl + fr + bl + br) * 0.25f;
			holePitch = ((fl + fr) - (bl + br)) * 0.5f / len * Mathf.Rad2Deg;
			holeRoll = spec.moto ? 0f : ((fl + bl) - (fr + br)) * 0.5f / Mathf.Max(0.5f, spec.track) * Mathf.Rad2Deg;
			PotholeNow = Mathf.Max(Mathf.Max(fl, fr), Mathf.Max(bl, br));
		}
		else PotholeNow = 0f;
		pitchV += (holePitch - lastHolePitch) * 4f; rollV += (holeRoll - lastHoleRoll) * 4f; heaveV += (holeHeave - lastHoleHeave) * 4f;
		lastHolePitch = holePitch; lastHoleRoll = holeRoll; lastHoleHeave = holeHeave;
		Spring(ref heave, ref heaveV, b1 * rough * 2f + holeHeave, w, dt);
		heave = Mathf.Clamp(heave, -0.08f, 0.08f);
		if (moto != null) { moto.pitch = pitch; sway.localPosition = new Vector3(0, heave * 0.5f, 0); return; }   // (MotoLean turns it)
		sway.localPosition = new Vector3(0, heave, 0);
		sway.localRotation = Quaternion.Euler(pitch, 0, roll);
	}

	void Spring(ref float x, ref float vx, float target, float w, float dt)
	{
		for (int i = 0; i < 2; i++) { float h = dt * 0.5f; vx += ((target - x) * w * w - 2f * spec.damping * w * vx) * h; x += vx * h; }
	}
}
