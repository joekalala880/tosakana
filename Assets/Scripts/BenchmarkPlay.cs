using UnityEngine;
using UnityEngine.UI;

// Version 17: free roam in the Gombe benchmark (the real streets of Gombe from OpenStreetMap).
// W A S D walk, hold Shift = jog, Shift twice and hold = sprint, Z = always jog, E get in / out of the car, then W A S D drive and Space brake,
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

	// V20: your own car is the professional yellow taxi (Fab model) when it is in the build; the scene's old car goes away.
	// Its extra parts (radio, sounds...) are added to the new car, so everything that used the old car still works.
	void Awake()
	{
		Instance = this;
		if (car == null || !VehicleFactory.HasModel(VehicleFactory.Kind.TaxiJaune)) return;
		CarController old = car;
		CarController nc = VehicleFactory.Build(VehicleFactory.Kind.TaxiJaune, old.transform.position, old.transform.eulerAngles.y, 7);
		nc.name = old.name;
		foreach (MonoBehaviour mb in old.GetComponents<MonoBehaviour>())
		{
			System.Type ty = mb.GetType();
			if (ty == typeof(CarController) || nc.GetComponent(ty) != null) continue;
			nc.gameObject.AddComponent(ty);
		}
		old.gameObject.SetActive(false); Destroy(old.gameObject);
		car = nc;
		Debug.Log("TOSAKANA-CAR V20: your car is the professional taxi model");
	}

	void Start()
	{
		Cursor.lockState = CursorLockMode.Locked;
		Cursor.visible = false;
		rig.titleMode = false;
		rig.SetTarget(player.transform, false);
		rig.SetYaw(player.transform.eulerAngles.y);
		// V20: the corner label shows the real build (set by TosakanaBuild), not the text saved in the scene
		foreach (UnityEngine.UI.Text t in FindObjectsOfType<UnityEngine.UI.Text>(true))
			if (t.name == "Credit") t.text = "TOSAKANA  ·  " + Application.version + "  ·  Gombe, Kinshasa  ·  map data © OpenStreetMap contributors";
	}

	void Update()
	{
		if (GombeMenu.IsOpenNow) return;   // the game is stopped: keys and clicks belong to the menu
		if (Input.GetKeyDown(KeyCode.E)) ToggleCar();
		if (Input.GetKeyDown(KeyCode.C)) aerial = !aerial;
		if (GombeMenu.Instance == null && Input.GetKeyDown(KeyCode.Escape)) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
		else if (Input.GetMouseButtonDown(0)) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }

		if (InCar && !Application.isBatchMode)   // (the picture-taking check drives by itself)
		{
			car.testThrottle = Input.GetAxisRaw("Vertical");
			car.testSteer = Input.GetAxisRaw("Horizontal");
			car.testBrake = Input.GetKey(KeyCode.Space);
		}
		if (info != null)
			info.text = (InCar ? Mathf.RoundToInt(Mathf.Abs(car.Speed) * 3.6f) + " km/h   ·   E = get out   ·   C = view from the sky" :
				"W A S D walk   ·   hold Shift jog   ·   Shift twice sprint   ·   E = car   ·   C = view from the sky");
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
				if (stolen == null) { Debug.Log("TOSAKANA-CAR could not get in: you are " + Vector3.Distance(player.transform.position, car.transform.position).ToString("0.0") + " m from the car and no traffic car is near"); return; }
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
			// Version 19c: who made you get out (the runway test lost the player between vehicles); one line per exit
			var caller = new System.Diagnostics.StackTrace(1, false).GetFrame(0); Debug.Log("TOSAKANA-CAR got out (called by " + (caller != null && caller.GetMethod() != null ? caller.GetMethod().DeclaringType?.Name + "." + caller.GetMethod().Name : "?") + ")");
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
