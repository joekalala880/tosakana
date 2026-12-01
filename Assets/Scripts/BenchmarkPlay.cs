using UnityEngine;
using UnityEngine.UI;

// Version 17: free roam in the Gombe benchmark (the real streets of Gombe from OpenStreetMap).
// W A S D walk, Shift run, E get in / out of the car, then W A S D drive and Space brake,
// C = the view from the sky, Esc = free the mouse.
public class BenchmarkPlay : MonoBehaviour
{
	public PlayerController player;
	public CarController car;
	public CameraRig rig;
	public Text info;
	public bool aerial;
	public bool cameraOverride;   // (for pictures: someone else places the camera)
	public Vector3 aerialCenter;

	public bool InCar { get; private set; }
	public static BenchmarkPlay Instance { get; private set; }
	void Awake() { Instance = this; }

	void Start()
	{
		Cursor.lockState = CursorLockMode.Locked;
		Cursor.visible = false;
		rig.titleMode = false;
		rig.SetTarget(player.transform, false);
		rig.SetYaw(player.transform.eulerAngles.y);
	}

	void Update()
	{
		if (Input.GetKeyDown(KeyCode.E)) ToggleCar();
		if (Input.GetKeyDown(KeyCode.C)) aerial = !aerial;
		if (Input.GetKeyDown(KeyCode.Escape)) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
		else if (Input.GetMouseButtonDown(0)) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }

		if (InCar && !Application.isBatchMode)   // (the picture-taking check drives by itself)
		{
			car.testThrottle = Input.GetAxisRaw("Vertical");
			car.testSteer = Input.GetAxisRaw("Horizontal");
			car.testBrake = Input.GetKey(KeyCode.Space);
		}
		if (info != null)
			info.text = (InCar ? Mathf.RoundToInt(Mathf.Abs(car.Speed) * 3.6f) + " km/h   ·   E = get out   ·   C = view from the sky" :
				"W A S D walk   ·   Shift run   ·   E = car   ·   C = view from the sky");
	}

	void LateUpdate()
	{
		if (cameraOverride) { rig.enabled = false; return; }
		rig.enabled = !aerial;
		if (!aerial) return;
		Transform focus = InCar ? car.transform : player.transform;
		Vector3 c = focus.position;
		Camera.main.transform.SetPositionAndRotation(c + new Vector3(-260f, 330f, -260f), Quaternion.LookRotation(new Vector3(260f, -330f, 260f)));
	}

	public void ToggleCar()
	{
		if (!InCar)
		{
			if (Vector3.Distance(player.transform.position, car.transform.position) > 6f)
			{
				// not next to your own car: take a car from the traffic (Version 17)
				GombeLife life = FindObjectOfType<GombeLife>();
				CarController stolen = life != null ? life.TakeCarNear(player.transform.position, 5f) : null;
				if (stolen == null) return;
				car = stolen;
			}
			InCar = true;
			player.gameObject.SetActive(false);
			car.SetDriver(true);
			rig.SetTarget(car.transform, true);
			if (MetaHumanCast.Instance != null) MetaHumanCast.Instance.EnterCar(car.transform);   // step to the door, sit down
		}
		else
		{
			InCar = false;
			car.testThrottle = 0;
			car.testSteer = 0;
			car.testBrake = true;
			car.SetDriver(false);
			player.Teleport(car.transform.position - car.transform.right * 2.6f + Vector3.up * 0.1f, car.transform.eulerAngles.y);
			player.gameObject.SetActive(true);
			rig.SetTarget(player.transform, false);
			if (MetaHumanCast.Instance != null) MetaHumanCast.Instance.ExitCar(car.transform);    // stand up, step out
		}
	}
}
