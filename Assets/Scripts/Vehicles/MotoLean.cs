using UnityEngine;

// Version 19: a moto leans into its turns. The physics body stays upright (like every vehicle in the game, so it
// cannot fall over by itself); the "Lean" part (frame, wheels, rider, passenger) tilts around the line where the tyres
// touch the road, by how hard it turns and how fast it goes, like a real rider balancing (tan(lean) = v * yaw rate / g).
public class MotoLean : MonoBehaviour
{
	public Transform lean;
	public GameObject rider;          // shown when someone drives it (you, or a city wewa: npcRider)
	public bool npcRider;
	public float maxLean = 38f;
	[HideInInspector] public float pitch;   // from the springs (VehicleBody)
	CarController car;
	float angle;
	public float Angle { get { return angle; } }   // degrees, + = leaning right

	float npcSpeed, npcYaw;
	// a wewa in the traffic: GombeLife moves it, and tells it how fast it goes and turns (degrees per second)
	public void Npc(float speed, float yawDegrees) { npcSpeed = speed; npcYaw = yawDegrees; }

	void Awake() { car = GetComponent<CarController>(); }

	void LateUpdate()
	{
		if (car == null || lean == null) return;
		float v = npcRider ? npcSpeed : Mathf.Abs(car.Speed);
		float yawRate = (npcRider ? npcYaw : car.SteerNow * car.turnRate) * Mathf.Deg2Rad;            // rad/s
		float want = Mathf.Atan2(v * yawRate, 9.81f) * Mathf.Rad2Deg;           // the balance angle
		want = Mathf.Clamp(want, -maxLean, maxLean);
		angle = Mathf.Lerp(angle, want, Time.deltaTime * 6f);
		lean.localRotation = Quaternion.Euler(pitch, 0, -angle - Mathf.Asin(Mathf.Clamp(transform.right.y, -1f, 1f)) * Mathf.Rad2Deg);   // (upright also when the road slopes sideways)
		bool on = car.HasDriver || npcRider;
		if (rider != null && rider.activeSelf != on) rider.SetActive(on);
	}
}
