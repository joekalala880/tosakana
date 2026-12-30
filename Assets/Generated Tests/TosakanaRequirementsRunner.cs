using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Play-mode checks for Tosakana. Results are logged with the prefix "TOSAKANA-CHECK".
public class TosakanaRequirementsRunner : MonoBehaviour
{
	int passed, failed;
	TosakanaGame game;
	MissionManager missions;
	PlayerController player;
	CameraRig rig;
	MiniMap map;
	CarController taxi;

	IEnumerator Start()
	{
		DontDestroyOnLoad(gameObject);
		game = FindObjectOfType<TosakanaGame>();
		missions = game.missions;
		player = game.player;
		rig = game.cameraRig;
		map = game.GetComponent<MiniMap>();
		yield return null;
		// The police wait until the Version 3 checks, so stars from earlier tests don't get in the way
		PoliceManager.Instance.enabled = false;
		// No random street fights during the checks (Version 12 starts one itself)
		if (StreetFights.Instance != null) StreetFights.Instance.enabled = false;

		// ---- Title ----
		Check("Starts on the title screen (HUD hidden)", game.CurrentState == TosakanaGame.State.Title && game.titlePanel.activeSelf && !game.hud.activeSelf);
		Check("Title shows TOSAKANA and 'Made by Joel Kalala'", HasText(game.titlePanel, "TOSAKANA") && HasText(game.titlePanel, "Made by Joel Kalala"));
		int buildings = 0;
		foreach (Transform t in GameObject.Find("City").GetComponentsInChildren<Transform>())
			if (t.name == "Building" || t.name == "Warehouse") buildings++;
		Check("City is built (" + buildings + " buildings, " + CarController.All.Count + " cars, " + missions.places.Length + " places)",
			buildings > 450 && CarController.All.Count >= 40 && missions.places.Length == 22);

		// ---- Version 14: the "Your look" screen ----
		LookScreen look = game.GetComponent<LookScreen>();
		Appearance you14 = player.GetComponent<Appearance>();
		Check("Title = the \"Your look\" screen: you stand on a stage, the camera looks at you", look != null && look.stage.activeSelf &&
			Vector3.Distance(rig.transform.position, player.transform.position) < 6f && HasText(game.titlePanel, "Your look") && HasText(game.titlePanel, "ENTER KINSHASA"));
		look.womanButton.onClick.Invoke();
		yield return null;
		Check("Woman: braids, earrings, no beard, lipstick (" + Appearance.Describe(Appearance.Current) + ")", Appearance.Current.woman && you14.HairShowing(Appearance.Braids) &&
			FindDeep(player.transform, "Earring").gameObject.activeSelf && !FindDeep(player.transform, "Beard").gameObject.activeSelf &&
			FindDeep(player.transform, "Lips").GetComponent<Renderer>().sharedMaterial.name == "Lipstick");
		look.skinButtons[0].onClick.Invoke();
		yield return null;
		Check("Skin color 1 goes on the face and hands", Close(you14.SkinColor, Appearance.SkinColors[0]) && Close(FindDeep(player.transform, "Skin").GetComponent<Renderer>().sharedMaterial.color, Appearance.SkinColors[0]));
		look.hairButtons[Appearance.Afro].onClick.Invoke();
		yield return null;
		Check("Afro hair (and the hat makes room for it)", you14.HairShowing(Appearance.Afro) && !you14.HairShowing(Appearance.Braids) && !FindDeep(player.transform, "Hat").gameObject.activeSelf);
		look.outfitButtons[PlayerLooks.Pagne].onClick.Invoke();
		yield return null;
		PlayerLooks looks14 = player.GetComponent<PlayerLooks>();
		Check("Pagne for a woman = a long wax dress (" + looks14.TopMaterial + ")", looks14.outfit == PlayerLooks.Pagne && looks14.TopMaterial == "Wax Pagne" &&
			FindDeep(player.transform, "Pagne Dress").gameObject.activeSelf);
		look.manButton.onClick.Invoke();
		yield return null;
		Check("Man in the pagne: a wax shirt, no dress, the beard is back", !Appearance.Current.woman && !FindDeep(player.transform, "Pagne Dress").gameObject.activeSelf &&
			FindDeep(player.transform, "Beard").gameObject.activeSelf && looks14.TopMaterial == "Wax Pagne");
		look.surpriseButton.onClick.Invoke();
		yield return null;
		Check("Surprise me = a random look (" + look.summary.text + ")", look.summary.text.Length > 10);
		float lookYaw = player.transform.eulerAngles.y;
		yield return new WaitForSeconds(0.3f);
		Check("Your character turns on the stage", Mathf.Abs(Mathf.DeltaAngle(lookYaw, player.transform.eulerAngles.y)) > 0.5f);
		Appearance.ResetToDefault();
		look.Refresh();
		yield return null;

		game.StartGame();
		yield return null;
		Check("Enter starts the game, first job: Grand Marché -> Gombe", game.IsPlaying && game.hud.activeSelf && !game.titlePanel.activeSelf &&
			missions.CurrentStep == MissionManager.Step.GoToPickup && missions.Pickup.placeName == "Grand Marché" && missions.Dropoff.placeName == "Gombe");
		yield return null;
		Check("Mission text says where to go", missions.missionText.text.Contains("Grand Marché") && missions.titleText.text.Contains("MISSION 1"));
		Check("Yellow marker is at Grand Marché", missions.marker.gameObject.activeSelf && Flat(missions.marker.position - missions.Pickup.markerPosition) < 0.1f);

		// ---- Walking ----
		yield return new WaitForSeconds(0.3f);
		Vector3 p0 = player.transform.position;
		player.testMove = new Vector2(0, 1);
		yield return new WaitForSeconds(0.5f);
		float walked = Flat(player.transform.position - p0);
		player.testRun = true;
		p0 = player.transform.position;
		yield return new WaitForSeconds(0.5f);
		float ran = Flat(player.transform.position - p0);
		player.testMove = Vector2.zero;
		player.testRun = false;
		Check("Walk with WASD (" + walked.ToString("0.0") + " m in 0.5 s)", walked > 0.4f && walked < 1.2f);   // (V20p: a human walk, 1.75 m/s, was 4.5)
		Check("Shift = run faster (" + ran.ToString("0.0") + " m in 0.5 s)", ran > walked * 1.5f);

		// ---- Getting in the car ----
		taxi = GameObject.Find("Taxi (yours)").GetComponent<CarController>();
		Check("Your taxi is parked next to you", taxi != null && Flat(taxi.transform.position - player.transform.position) < 12f);
		ClearAround(taxi.transform.position, 12f);
		player.Teleport(taxi.transform.position - taxi.transform.right * 2.5f, taxi.transform.eulerAngles.y);
		yield return null;
		yield return null;
		Check("Hint: 'Press E to get in the car'", game.hintText.text.Contains("Press E"));
		bool entered = game.ToggleCar();
		yield return null;
		Check("E = get in the car (player hidden, camera follows the car)", entered && game.InCar && game.CurrentCar == taxi && !player.gameObject.activeSelf && rig.target == taxi.transform);

		// ---- Driving ----
		ClearAround(new Vector3(-90f, 0, 29f), 60f);
		taxi.Teleport(new Vector3(-130f, 0f, 29f), 90f);   // on Boulevard du 30 Juin, going east
		rig.SetYaw(90f);
		yield return new WaitForFixedUpdate();
		Vector3 c0 = taxi.transform.position;
		taxi.testThrottle = 1;
		yield return new WaitForSeconds(1.5f);
		float moved = Flat(taxi.transform.position - c0);
		Check("W = drive (" + Mathf.RoundToInt(taxi.Speed * 3.6f) + " km/h, " + moved.ToString("0") + " m in 1.5 s)", taxi.Speed > 12f && moved > 10f);
		Check("Speed shows on the screen (" + game.speedText.text + ")", game.speedText.text.EndsWith("km/h") && game.speedText.text != "0 km/h");
		Check("Engine sound is on and gets higher with speed (pitch " + game.sound.EnginePitch.ToString("0.00") + ")", game.sound.EngineVolume > 0.1f && game.sound.EnginePitch > 0.9f);
		Check("Area name on the boulevard (" + game.zoneText.text + ")", game.zoneText.text == "Boulevard du 30 Juin");

		float yaw0 = taxi.transform.eulerAngles.y;
		taxi.testSteer = -1;
		yield return new WaitForSeconds(0.4f);
		taxi.testSteer = 0;
		float turned = Mathf.Abs(Mathf.DeltaAngle(yaw0, taxi.transform.eulerAngles.y));
		Check("A/D = steer (turned " + turned.ToString("0") + "°)", turned > 15f);

		taxi.testThrottle = 0;
		taxi.testBrake = true;
		yield return new WaitForSeconds(1.2f);
		taxi.testBrake = false;
		Check("Space = brake (speed now " + taxi.Speed.ToString("0.0") + " m/s)", Mathf.Abs(taxi.Speed) < 0.5f);

		// ---- Buildings are solid ----
		ClearAround(new Vector3(-116f, 0, 90f), 20f);
		taxi.Teleport(new Vector3(-116f, 0f, 87f), 0f);   // facing a warehouse at the port
		yield return new WaitForFixedUpdate();
		taxi.testThrottle = 1;
		yield return new WaitForSeconds(2.5f);
		taxi.testThrottle = 0;
		Check("Car can't drive through buildings (stopped at z " + taxi.transform.position.z.ToString("0.0") + ", wall at 98)", taxi.transform.position.z < 97f && taxi.transform.position.z > 90f);

		// ---- Getting out ----
		yield return new WaitForSeconds(0.5f);
		game.ToggleCar();
		yield return null;
		Check("E again = get out (player next to the car)", !game.InCar && player.gameObject.activeSelf && Flat(player.transform.position - taxi.transform.position) < 5f);

		player.Teleport(new Vector3(-110f, 0.05f, 94f), 0f);
		rig.SetYaw(0f);
		yield return null;
		player.testMove = new Vector2(0, 1);
		player.testRun = true;   // (V20p: walking is slower now: jog, so the wall is really reached)
		yield return new WaitForSeconds(3f);
		player.testMove = Vector2.zero; player.testRun = false;
		Check("Player can't walk through buildings (z " + player.transform.position.z.ToString("0.0") + ", wall at 98)", player.transform.position.z < 97.9f);

		// ---- Mission: pick up and deliver ----
		player.Teleport(taxi.transform.position - taxi.transform.right * 2.3f, 0f);
		yield return null;
		game.ToggleCar();
		taxi.Teleport(missions.Pickup.markerPosition, 90f);
		yield return null;
		yield return null;
		Check("Drive into the marker = package picked up", missions.CurrentStep == MissionManager.Step.Deliver && game.bigText.text.Contains("PICKED UP"));
		Check("Timer starts (" + missions.timerText.text + "), marker moves to Gombe", missions.timeLeft > 15f && missions.timerText.text.Contains(":") &&
			Flat(missions.marker.position - missions.Dropoff.markerPosition) < 0.1f);

		int money0 = game.Money;
		int reward = missions.Reward;
		taxi.Teleport(missions.Dropoff.markerPosition, 90f);
		yield return null;
		yield return null;
		Check("Deliver in time = MISSION PASSED +$" + reward + " (money $" + game.Money + ")", missions.CurrentStep == MissionManager.Step.Passed && game.Money == money0 + reward && reward >= 200 && game.bigText.text == "MISSION PASSED");
		Check("Money shows on the screen (" + game.moneyText.text + ")", game.moneyText.text == "$" + game.Money.ToString("N0"));
		Check("End of the mission: the customer blesses you (\"" + Voice.Narrator.LastLingala + "\")", IsLine(Voice.Narrator.LastLingala, Lingala.Blessings));

		missions.waitTimer = 0.01f;
		yield return new WaitForSeconds(0.15f);
		Check("A new job starts (" + missions.Pickup.placeName + " -> " + missions.Dropoff.placeName + ")", missions.CurrentStep == MissionManager.Step.GoToPickup &&
			missions.Completed == 1 && missions.Pickup != missions.Dropoff && missions.titleText.text.Contains("MISSION 2"));

		// ---- Mission failed ----
		Place from = missions.Pickup, to = missions.Dropoff;
		taxi.Teleport(from.markerPosition, 0f);
		yield return null;
		yield return null;
		missions.timeLeft = 0.01f;
		yield return new WaitForSeconds(0.15f);
		Check("Too slow = MISSION FAILED (no money)", missions.CurrentStep == MissionManager.Step.Failed && game.Money == money0 + reward && game.bigText.text == "MISSION FAILED");
		taxi.Teleport(new Vector3(0, 0, -87f), 0f);
		missions.waitTimer = 0.01f;
		yield return new WaitForSeconds(0.15f);
		Check("After failing you can try the same job again", missions.CurrentStep == MissionManager.Step.GoToPickup && missions.Pickup == from && missions.Dropoff == to);

		// ---- Area names and mini-map ----
		taxi.Teleport(new Vector3(87f, 0f, 87f), 0f);
		yield return null;
		yield return null;
		Check("Area name in Gombe (" + game.zoneText.text + ")", game.zoneText.text == "Gombe");
		Check("Mini-map camera follows you", map.mapCam.targetTexture != null && Flat(map.mapCam.transform.position - taxi.transform.position) < 0.5f);
		Check("Mini-map shows where to go (yellow dot on)", map.targetIcon.gameObject.activeSelf);
		RawImage mapImage = System.Array.Find(game.hud.GetComponentsInChildren<RawImage>(), r => r.name == "Mini-Map");
		Check("Mini-map is on the HUD", mapImage != null && mapImage.texture == map.mapCam.targetTexture);

		// ================= Version 2: traffic and people =================
		TrafficManager tm = TrafficManager.Instance;
		Check("Traffic: " + tm.ActiveCount + " cars driving around the city", tm.ActiveCount >= tm.carCount - 1);
		float speedSum = 0;
		int onLane = 0, turns = 0, n = 0;
		// Watch for 1 second: a car counts as "in its lane" if it was in the lane (not in the middle of a turn) at some point
		var inLane = new System.Collections.Generic.HashSet<TrafficDriver>();
		for (int sample = 0; sample < 10; sample++)
		{
			foreach (TrafficDriver d in tm.Drivers)
				if (d != null && d.enabled && d.LaneError < 1.5f) inLane.Add(d);
			yield return new WaitForSeconds(0.1f);
		}
		foreach (TrafficDriver d in tm.Drivers)
		{
			if (d == null || !d.enabled) continue;
			n++;
			speedSum += Mathf.Abs(d.GetComponent<CarController>().Speed);
			if (inLane.Contains(d)) onLane++;
			turns += d.TurnsMade;
		}
		Check("Traffic is moving (average " + Mathf.RoundToInt(speedSum / n * 3.6f) + " km/h)", speedSum / n > 4f);
		Check("Traffic drives on the right side, in its lane (" + onLane + " of " + n + ")", onLane >= n * 0.75f);
		Check("Traffic turns at crossroads (" + turns + " turns so far)", turns >= 3);

		// Traffic stops for you
		game.ToggleCar();   // get out
		yield return null;
		TrafficDriver stopper = tm.Drivers.Find(d => d != null && d.enabled);
		CarController stopCar = stopper.GetComponent<CarController>();
		Vector3 laneAhead = tm.LanePoint(1, 0, 1, 26f);   // southern street, going east
		ClearAround(laneAhead, 40f, stopCar);
		stopper.PlaceAt(1, 0, 1, 4f);
		player.Teleport(new Vector3(laneAhead.x, 0.05f, laneAhead.z), 270f);
		float placed = Time.time, honkWait = Time.time + 7f;   // (only a shout from after now: a driver who had just shouted at someone else ended the wait at once, 22 m away)
		while (Time.time < honkWait && !(IsLine(Said(stopper.gameObject), Lingala.Honk) && stopper.GetComponent<VoiceSpeaker>().LastTime > placed))
			yield return null;
		float gap = Flat(stopCar.transform.position - player.transform.position);
		string inFront = "";   // (who else stands in front of the car, when it stops too early)
		foreach (RaycastHit rh in Physics.SphereCastAll(stopCar.transform.position + Vector3.up * 0.8f, 0.9f, stopCar.transform.forward, 14f))
			if (rh.collider.GetComponentInParent<CarController>() != stopCar && rh.collider.GetComponentInParent<PlayerController>() == null && (rh.collider.GetComponentInParent<CarController>() != null || rh.collider.GetComponentInParent<Pedestrian>() != null)) inFront += " " + rh.collider.transform.root.name + "/" + rh.collider.name + " " + rh.distance.ToString("0.0") + " m";
		Check("Traffic stops for people in the road (stopped " + gap.ToString("0.0") + " m away" + (inFront == "" ? "" : ", in front:" + inFront) + ")", Mathf.Abs(stopCar.Speed) < 1f && gap > 2.2f && gap < 12f && stopper.Blocked);
		Check("The waiting driver shouts in Lingala (\"" + Said(stopper.gameObject) + "\")", IsLine(Said(stopper.gameObject), Lingala.Honk));

		// Taking a car from the traffic
		ClearAround(stopCar.transform.position, 14f, stopCar);   // only this car next to you
		player.Teleport(stopCar.transform.position - stopCar.transform.right * 2.4f, 0f);
		yield return null;
		int peopleBefore = Pedestrian.All.Count;
		bool took = game.ToggleCar();
		yield return null;
		yield return null;
		Check("E on a traffic car = you take it and the driver gets out", took && game.CurrentCar == stopCar && !stopper.enabled && Pedestrian.All.Count == peopleBefore + 1);
		Pedestrian angryDriver = Pedestrian.All[Pedestrian.All.Count - 1];
		Check("The driver shouts \"" + Said(angryDriver.gameObject) + "\"", IsLine(Said(angryDriver.gameObject), Lingala.Thief));
		yield return new WaitForSeconds(0.3f);
		Check("A new car joins the traffic, so the city stays busy (" + tm.ActiveCount + ")", tm.ActiveCount >= tm.carCount);

		// ---- People ----
		Check("People: " + Pedestrian.All.Count + " people in the city", Pedestrian.All.Count >= 60);
		var before = new System.Collections.Generic.Dictionary<Pedestrian, Vector3>();
		foreach (Pedestrian p in Pedestrian.All) before[p] = p.transform.position;
		yield return new WaitForSeconds(1.5f);
		int walking = 0, onSidewalk = 0, crossings = 0;
		foreach (Pedestrian p in Pedestrian.All)
		{
			Vector3 v;
			if (before.TryGetValue(p, out v) && Flat(p.transform.position - v) > 1f) walking++;
			if (p.Crossing || OnSidewalk(p.transform.position)) onSidewalk++;
			crossings += p.Crossings;
		}
		Check("People walk around (" + walking + " of " + before.Count + " moved)", walking >= before.Count * 0.8f);
		Check("People stay on the sidewalks unless crossing (" + onSidewalk + " of " + Pedestrian.All.Count + ")", onSidewalk >= Pedestrian.All.Count * 0.9f);
		Check("People cross the streets (" + crossings + " crossings so far)", crossings >= 1);

		// People jump out of the way of a fast car
		Pedestrian jumper = Pedestrian.All.Find(p => p.role == Pedestrian.Role.Normal && !p.hangOut && !p.cheering && !p.Crossing && !p.IsDown);
		jumper.testHold = true;
		ClearAround(new Vector3(-110f, 0, -87f), 30f, stopCar);
		stopCar.Teleport(new Vector3(-132f, 0f, -87f), 90f);
		jumper.transform.position = new Vector3(-114f, 0.06f, -87f);
		stopCar.testThrottle = 1;
		yield return new WaitForSeconds(1.7f);
		stopCar.testThrottle = 0;
		Check("People jump out of the way of a fast car (" + jumper.Dodges + " jump)", jumper.Dodges > 0 && !jumper.IsDown);
		Check("...and shout \"" + Said(jumper.gameObject) + "\"", IsLine(Said(jumper.gameObject), Lingala.WatchOut));
		jumper.testHold = false;

		// A car that hits someone knocks them down; they get back up
		Pedestrian unlucky = Pedestrian.All.Find(p => p.role == Pedestrian.Role.Normal && !p.hangOut && !p.cheering && p != jumper && !p.Crossing && !p.IsDown);
		unlucky.testHold = true;
		unlucky.testNoDodge = true;
		ClearAround(new Vector3(-60f, 0, -87f), 25f, stopCar);
		stopCar.Teleport(new Vector3(-76f, 0f, -87f), 90f);
		unlucky.transform.position = new Vector3(-64f, 0.06f, -87f);
		stopCar.testThrottle = 1;
		yield return new WaitForSeconds(1.5f);
		stopCar.testThrottle = 0;
		stopCar.testBrake = true;
		Check("A car that hits someone knocks them down", unlucky.IsDown && unlucky.Knockdowns == 1);
		Check("...and they say \"" + Said(unlucky.gameObject) + "\"", IsLine(Said(unlucky.gameObject), Lingala.Hit));
		yield return new WaitForSeconds(3.2f);
		stopCar.testBrake = false;
		Check("...and they get back up", !unlucky.IsDown);
		unlucky.testHold = false;
		unlucky.testNoDodge = false;

		// ================= Version 3: police and wanted stars =================
		PoliceManager pm = PoliceManager.Instance;
		pm.ResetWanted();
		pm.bustSeconds = 999f;   // no BUSTED until the check that waits for it
		pm.enabled = true;
		yield return null;
		Check("Police cars patrol the city (" + pm.Police.Count + "), no stars yet", pm.Police.Count >= 2 && pm.Stars == 0 && pm.ChasingCount == 0 && StarsLit(pm) == 0);
		PoliceLights firstLights = pm.Police[0].GetComponent<PoliceLights>();
		Check("Police cars show on the mini-map", firstLights.mapIcon.gameObject.layer == 31 && firstLights.mapIcon.gameObject.activeInHierarchy);

		// Crime: hit a person with your car
		Pedestrian victim = Pedestrian.All.Find(p => p.role == Pedestrian.Role.Normal && !p.hangOut && !p.cheering && p != unlucky && !p.Crossing && !p.IsDown);
		victim.testHold = true;
		victim.testNoDodge = true;
		ClearAround(new Vector3(-8f, 0, -87f), 25f, stopCar);
		stopCar.Teleport(new Vector3(-20f, 0f, -87f), 90f);
		victim.transform.position = new Vector3(-8f, 0.06f, -87f);
		yield return null;
		stopCar.testThrottle = 1;
		yield return new WaitForSeconds(0.6f);
		stopCar.testThrottle = 0;
		victim.KnockDown(stopCar);   // (the crash itself is checked in Version 2)
		stopCar.testBrake = true;
		yield return null;
		Check("Hitting a person with your car = 1 wanted star (\"" + pm.wantedText.text + "\")", victim.IsDown && pm.Stars == 1 && StarsLit(pm) == 1);
		victim.testHold = false;
		victim.testNoDodge = false;

		yield return new WaitForSeconds(2.5f);
		Check("A police car chases you with flashing lights and siren", pm.ChasingCount >= 1 && ChaserLightsOn(pm));
		pm.ReportCrime(1, "Another crime");
		yield return new WaitForSeconds(2.5f);
		Check("More stars = more police (" + pm.Stars + " stars, " + pm.ChasingCount + " chasing)", pm.Stars == 2 && pm.ChasingCount >= 2 && StarsLit(pm) == 2);

		// Stay stopped: the police come and catch you
		pm.bustSeconds = 1.5f;
		int moneyBefore = game.Money;
		float closest = float.MaxValue;
		float giveUp = Time.time + 50f;
		string shout = "";
		while (pm.Busts == 0 && Time.time < giveUp)
		{
			foreach (TrafficDriver d in pm.Police)
				if (d != null && d.Chasing)
				{
					closest = Mathf.Min(closest, Flat(d.transform.position - stopCar.transform.position));
					if (IsLine(Said(d.gameObject), Lingala.Police)) shout = Said(d.gameObject);
				}
			yield return null;
		}
		Check("Police shout in Lingala when they are close (\"" + shout + "\")", shout != "");
		stopCar.testBrake = false;
		Check("Police drive through the streets to you (closest " + closest.ToString("0.0") + " m)", closest < 8f);
		Check("Caught while stopped = BUSTED (fine $" + (moneyBefore - game.Money) + "), stars gone, back at the start", pm.Busts == 1 && pm.Stars == 0 &&
			game.Money == moneyBefore - Mathf.Min(moneyBefore, pm.bustFine) && !game.InCar && Flat(player.transform.position - game.RespawnPoint) < 1f && game.bigText.text == "BUSTED");
		Check("After BUSTED the police stop chasing", pm.ChasingCount == 0 && pm.Police.Count == pm.patrolCars);

		// Get away from the police: they lose you
		pm.escapeBaseSeconds = 0.5f;
		pm.escapePerStar = 0.5f;
		pm.ReportCrime(2, "Escape test");
		float ready = Time.time + 20f;
		while ((pm.ChasingCount < pm.Stars || !pm.Seen) && Time.time < ready)
			yield return null;
		int far = 0;
		foreach (TrafficDriver d in pm.Police)
			if (d.Chasing)
				d.Car.Teleport(new Vector3(300f + 12f * far++, 0f, 300f), 0f);
		bool sawSearching = false;
		float end = Time.time + 5f;
		while (pm.Stars > 0 && Time.time < end)
		{
			sawSearching |= pm.Searching;
			yield return null;
		}
		Check("Far from the police: the stars blink, then YOU LOST THE POLICE (" + far + " sent away, stars " + pm.Stars + ")", far >= 2 && sawSearching && pm.Stars == 0 && pm.Escapes == 1 && game.bigText.text.Contains("LOST"));
		pm.escapeBaseSeconds = 5f;
		pm.escapePerStar = 2f;

		// Steal a police car
		pm.ResetWanted();
		yield return new WaitForSeconds(0.2f);
		TrafficDriver cop = pm.Police.Find(d => d != null && d.enabled);
		player.Teleport(cop.transform.position - cop.transform.right * 2.4f, 0f);
		ClearAround(cop.transform.position, 10f, cop.Car);
		yield return null;
		bool tookCop = game.ToggleCar();
		yield return null;
		Check("Stealing a police car = 2 stars (\"" + pm.wantedText.text + "\")", tookCop && game.CurrentCar == cop.Car && pm.Stars == 2 && pm.wantedText.text.Contains("police car"));
		yield return new WaitForSeconds(0.3f);
		Check("The stolen police car is yours now (lights off, not in the police list)", !pm.Police.Contains(cop) && !cop.GetComponent<PoliceLights>().On);
		pm.ResetWanted();

		// ================= Version 4: Kinshasa communes and Lingala =================
		string[] communes = { "Gombe", "Matonge", "Lemba", "Ngiri-Ngiri", "Bandal", "Bumbu", "Selembao", "Mont-Ngafula", "Kintambo", "Limete", "Kalamu", "Lingwala",
			"Matete", "Masina", "N'djili", "Kimbanseke", "Kingasani" };
		int found = 0;
		string missing = "";
		foreach (string name in communes)
		{
			Place place = System.Array.Find(missions.places, pl => pl.placeName == name);
			if (place != null && missions.CommuneAt(place.transform.position) == name) found++;
			else missing += name + " ";
		}
		Check("All 17 communes are in the city, each with a mission place (" + found + "/17) " + missing, found == 17);

		if (game.InCar) game.ToggleCar();
		yield return null;
		player.Teleport(new Vector3(58f, 0.05f, -94.6f), 0f);   // a sidewalk in Lemba
		yield return null;
		yield return null;
		Check("Entering a commune: \"" + game.areaBanner.text + "\" / \"" + game.areaBannerSub.text + "\"", game.areaBanner.text == "Bokomi malamu na LEMBA" && game.areaBannerSub.text == "Welcome to Lemba");
		Check("Area name at the bottom right says Lemba (" + game.zoneText.text + ")", game.zoneText.text == "Lemba");
		// On the road between Lemba and the next commune: no new welcome (it used to flip back and forth)
		string communeBefore = game.CurrentCommune;
		player.Teleport(new Vector3(87f, 0.05f, -94.6f), 0f);   // the street on Lemba's east side
		yield return null;
		yield return null;
		Check("On the border road the welcome does not change (still " + game.CurrentCommune + ")", game.CurrentCommune == communeBefore);
		player.Teleport(new Vector3(58f, 0.05f, -94.6f), 0f);
		yield return null;
		Check("People do not talk on their own (only when you do something)", !Pedestrian.greetOnTheirOwn);

		// Talk to someone with T
		Pedestrian friend = Pedestrian.All.Find(p => p.role == Pedestrian.Role.Normal && !p.hangOut && !p.cheering && !p.IsDown && !p.Crossing && !p.carriesBasin);
		friend.testHold = true;
		friend.testNoDodge = true;
		friend.transform.position = player.transform.position + new Vector3(1.8f, 0.01f, 0.5f);
		ClearAround(player.transform.position, 8f);
		ClearPeopleAround(player.transform.position, 6f, friend);
		yield return null;
		yield return null;
		Check("Hint: \"" + game.hintText.text + "\"", game.hintText.text.Contains("Press T to talk") && game.hintText.text.Contains("Loba"));
		Pedestrian talked = game.TalkToNearest();
		yield return null;
		Check("T = you say \"" + Said(player.gameObject) + "\"", talked == friend && Said(player.gameObject) == "Mbote!");
		yield return new WaitForSeconds(1.1f);
		Check("...and they answer \"" + Said(friend.gameObject) + "\" and stop to look at you", friend.Talking && IsLine(Said(friend.gameObject), Lingala.Answers[0]));
		yield return new WaitForSeconds(0.3f);
		game.TalkToNearest();
		yield return new WaitForSeconds(1.1f);
		Check("T again = the next line (\"" + Said(player.gameObject) + "\" -> \"" + Said(friend.gameObject) + "\")",
			Said(player.gameObject) == "Sango nini?" && IsLine(Said(friend.gameObject), Lingala.Answers[1]));
		// (an answer waits, 4 seconds at most, until the voice before it has finished: wait for its turn, and ask once more if it was dropped)
		VoiceSpeaker answers = friend.GetComponent<VoiceSpeaker>();
		for (float w = 0f; w < 5f && answers.CurrentClip == null; w += Time.deltaTime) yield return null;
		if (answers.CurrentClip == null)
		{
			for (float w = 0f; w < 12f && Voice.BusyImportant; w += Time.deltaTime) yield return null;
			game.TalkToNearest();
			for (float w = 0f; w < 6f && answers.CurrentClip == null; w += Time.deltaTime) yield return null;
		}
		friend.testHold = false;
		friend.testNoDodge = false;
		Check("The mission says it in Lingala too", missions.missionText.text.Contains("Kende kozwa paquet") || missions.missionText.text.Contains("Mema yango"));

		// ================= Version 5: voices and roulage =================
		Check("No speech bubbles: people talk out loud (no bubbles in the city)", GameObject.Find("Speech Bubble") == null && friend.GetComponent<VoiceSpeaker>() != null);
		VoiceSpeaker friendVoice = friend.GetComponent<VoiceSpeaker>();
		Check("People speak with your recorded voice (" + (friendVoice.CurrentClip != null ? friendVoice.CurrentClip.name : "none") + ")",
			friendVoice.LastWasRecording && friendVoice.CurrentClip != null && !friendVoice.CurrentClip.name.StartsWith("Murmur"));
		int withVoice = 0;
		foreach (var kv in Lingala.AllSpoken())
			if (Voice.HasRecording(kv.Value)) withVoice++;
		Check("Lines recorded in your voice: " + withVoice + " / " + Lingala.AllSpoken().Count, withVoice == Lingala.AllSpoken().Count);
		Check("Everyone talks with your real voice (no pitch change, no fake murmur)", friendVoice.GetComponent<AudioSource>().pitch == 1f);
		var spoken = Lingala.AllSpoken();
		var keys = new System.Collections.Generic.HashSet<string>();
		bool keysOk = true;
		foreach (var kv in spoken)
			keysOk &= kv.Value.Key.Length > 0 && keys.Add(kv.Value.Key);
		Check("Every line has its own recording name (" + spoken.Count + " lines to record)", keysOk && spoken.Count >= 55);
		string wav = System.IO.Path.Combine(Application.temporaryCachePath, "tosakana_test.wav");
		float[] tone = new float[22050];
		for (int i = 0; i < tone.Length; i++) tone[i] = Mathf.Sin(i * 0.1f) * 0.5f;
		WavFile.Write(wav, tone, 22050);
		byte[] bytes = System.IO.File.ReadAllBytes(wav);
		Check("Recordings are saved as .wav files (" + bytes.Length + " bytes)", bytes.Length == 44 + tone.Length * 2 && System.Text.Encoding.ASCII.GetString(bytes, 0, 4) == "RIFF" && System.Text.Encoding.ASCII.GetString(bytes, 8, 4) == "WAVE");
		Check("Quiet start and end are cut from recordings", WavFile.Clean(new float[44100], 44100).Length == 0);

		// Roulage
		int switches = 0;
		foreach (TrafficOfficer o in TrafficOfficer.All) switches += o.Switches;
		Check("Roulage officers stand at " + TrafficOfficer.All.Count + " crossroads and switch the traffic (" + switches + " whistles)", TrafficOfficer.All.Count == 6 && switches >= 6);

		TrafficOfficer officer = TrafficOfficer.At(3, 2);
		officer.testFreeze = true;
		officer.SetPhase(1);   // east-west may go, so cars going north must wait
		TrafficDriver waiter = tm.Drivers.Find(d => d != null && d.enabled);
		Vector3 crossroads = tm.Node(3, 2);
		ClearAround(crossroads + new Vector3(0, 0, -25f), 30f, waiter.Car);
		waiter.PlaceAt(3, 1, 0, 6f);   // going north toward the officer
		yield return new WaitForSeconds(5f);
		float before2 = crossroads.z - waiter.transform.position.z;
		Check("Traffic stops when the roulage says stop (" + before2.ToString("0.0") + " m before the crossroads)", waiter.WaitingForRoulage && Mathf.Abs(waiter.Car.Speed) < 1f && before2 > 6f && before2 < 20f);
		officer.SetPhase(0);   // now north-south may go
		yield return new WaitForSeconds(3f);
		Check("...and goes when the roulage says go", !waiter.WaitingForRoulage && waiter.transform.position.z > crossroads.z - 5f);
		officer.testFreeze = false;

		// Don't hit the roulage!
		pm.ResetWanted();
		TrafficOfficer target = TrafficOfficer.All.Find(o => o.nodeA == 2 && o.nodeB == 4);
		float upWait = Time.time + 6f;
		while (target.IsDown && Time.time < upWait)
			yield return null;
		Vector3 spot = target.transform.position;
		if (!game.InCar)
		{
			player.Teleport(taxi.transform.position - taxi.transform.right * 2.3f, 0f);
			yield return null;
			game.ToggleCar();
		}
		CarController myCar = game.CurrentCar;
		ClearAround(spot, 25f, myCar);
		myCar.Teleport(new Vector3(spot.x - 18f, 0f, spot.z), 90f);
		myCar.testThrottle = 1;
		yield return new WaitForSeconds(1.7f);
		myCar.testThrottle = 0;
		myCar.testBrake = true;
		Check("Hitting a roulage officer: he falls (\"" + Said(target.gameObject) + "\") and you get 2 stars (" + pm.Stars + ")", target.IsDown && pm.Stars == 2 && IsLine(Said(target.gameObject), Lingala.Hit));
		yield return new WaitForSeconds(0.5f);
		myCar.testBrake = false;
		pm.ResetWanted();

		// ================= Version 6: fights, bigger Kinshasa, the airport =================
		if (game.InCar) game.ToggleCar();
		pm.ResetWanted();
		pm.enabled = false;   // keep the police away during the first fights
		yield return null;
		PlayerCombat fists = player.GetComponent<PlayerCombat>();
		fists.Heal();
		player.Teleport(new Vector3(58f, 0.05f, -94.6f), 90f);   // Lemba sidewalk

		// Punch someone who runs away
		Pedestrian runner = Pedestrian.All.Find(p => p.role == Pedestrian.Role.Normal && !p.hangOut && !p.cheering && !p.IsDown && !p.Crossing && p.CurrentMood == Pedestrian.Mood.Walk);
		runner.testHold = true;
		runner.testNoDodge = true;
		runner.testForceFlee = true;
		runner.transform.position = player.transform.position + new Vector3(1.2f, 0.01f, 0);
		ClearPeopleAround(player.transform.position, 4f, runner);
		yield return null;
		Component hit = fists.Punch();
		Check("Left click / R = punch: the person falls (\"" + Said(runner.gameObject) + "\")", hit == runner && runner.IsDown && runner.Punched == 1);
		Check("Hitting a person = 1 wanted star (" + pm.Stars + ")", pm.Stars == 1);
		runner.testHold = false;
		Vector3 fleeFrom = runner.transform.position;
		yield return new WaitForSeconds(4.5f);
		Check("Some people run away shouting \"" + Said(runner.gameObject) + "\" (" + Flat(runner.transform.position - fleeFrom).ToString("0") + " m)",
			runner.CurrentMood == Pedestrian.Mood.Flee && Flat(runner.transform.position - fleeFrom) > 5f && IsLine(Said(runner.gameObject), Lingala.Help));
		runner.testForceFlee = false;
		runner.testNoDodge = false;

		// Punch someone who fights back
		Pedestrian boxer = Pedestrian.All.Find(p => p.role == Pedestrian.Role.Normal && !p.hangOut && !p.cheering && p != runner && !p.IsDown && !p.Crossing && p.CurrentMood == Pedestrian.Mood.Walk);
		boxer.testHold = true;
		boxer.testNoDodge = true;
		boxer.testForceFight = true;
		boxer.transform.position = player.transform.position + new Vector3(-1.2f, 0.01f, 0);
		ClearPeopleAround(player.transform.position, 4f, boxer);
		fists.Heal();
		yield return new WaitForSeconds(0.5f);
		int healthBefore = fists.Health;
		fists.Punch();
		boxer.testHold = false;
		yield return new WaitForSeconds(5f);
		Check("Some people fight back (\"" + Said(boxer.gameObject) + "\"): your health " + healthBefore + " -> " + fists.Health,
			boxer.CurrentMood == Pedestrian.Mood.Fight && fists.Health < healthBefore && IsLine(Said(boxer.gameObject), Lingala.FightBack));
		Component again = null;
		for (int k = 0; k < 12 && !boxer.IsDown; k++)
		{
			boxer.transform.position = player.transform.position + player.transform.forward * 1.1f;
			Component c = fists.Punch();
			if (c == boxer) again = c;
			yield return new WaitForSeconds(0.5f);
		}
		Check("You can punch back: a few punches and they fall again (" + boxer.Punched + " punches)", again == boxer && boxer.IsDown && boxer.Punched >= 2);
		// (beaten people run away; this one gets up and comes back for more)
		float upWait6 = Time.time + 5f;
		while (boxer.IsDown && Time.time < upWait6) yield return null;
		yield return new WaitForSeconds(0.6f);
		boxer.HealFully();
		boxer.AttackYou();
		fists.SetHealth(5);
		float koWait = Time.time + 8f;
		while (fists.KnockOuts == 0 && Time.time < koWait)
			yield return null;
		Check("When your health runs out: KNOCKED OUT (\"" + game.bigSubText.text + "\"), back at the start with full health",
			fists.KnockOuts == 1 && game.bigText.text == "KNOCKED OUT" && Flat(player.transform.position - game.RespawnPoint) < 1f && fists.Health == fists.maxHealth);
		boxer.testForceFight = false;
		boxer.testNoDodge = false;

		// Police on foot
		pm.ResetWanted();
		pm.enabled = true;
		pm.bustSeconds = 60f;   // no BUSTED while we fight
		fists.Heal();
		pm.ReportCrime(2, "Fight test");
		float copWait = Time.time + 40f;
		while (PoliceFoot.All.Count == 0 && Time.time < copWait)
			yield return null;
		Check("Wanted and walking: police get out of their car (" + PoliceFoot.All.Count + " on foot)", PoliceFoot.All.Count >= 1);
		PoliceFoot cop2 = PoliceFoot.All.Count > 0 ? PoliceFoot.All[0] : null;
		float near2 = Time.time + 12f;
		while (cop2 != null && Flat(cop2.transform.position - player.transform.position) > 2f && Time.time < near2)
			yield return null;
		Check("The officer runs to you and shouts (\"" + (cop2 != null ? Said(cop2.gameObject) : "") + "\")", cop2 != null && Flat(cop2.transform.position - player.transform.position) < 2.5f && IsLine(Said(cop2.gameObject), Lingala.PoliceOnFoot));
		int starsBefore = pm.Stars;
		for (int k = 0; k < 6 && cop2 != null && !cop2.IsDown; k++)
		{
			player.transform.rotation = Quaternion.LookRotation(cop2.transform.position - player.transform.position);
			// make sure he is the closest one
			foreach (PoliceFoot other in PoliceFoot.All)
				if (other != cop2) other.transform.position += Vector3.right * 6f;
			cop2.transform.position = player.transform.position + player.transform.forward * 1.1f;
			fists.Punch();
			yield return new WaitForSeconds(0.55f);
		}
		Check("Three punches knock a police officer down (stars " + starsBefore + " -> " + pm.Stars + ")", cop2 != null && cop2.IsDown && pm.Stars > starsBefore);
		pm.bustSeconds = 1.5f;
		int bustsBefore = pm.Busts;
		float bustWait = Time.time + 40f;
		while (pm.Busts == bustsBefore && Time.time < bustWait)
			yield return null;
		Check("Stand still next to the police = BUSTED", pm.Busts == bustsBefore + 1 && PoliceFoot.All.Count == 0);

		// Boulevard Lumumba to N'djili airport
		pm.ResetWanted();
		pm.enabled = false;
		player.Teleport(taxi.transform.position - taxi.transform.right * 2.3f, 0f);
		yield return null;
		game.ToggleCar();
		CarController ride = game.CurrentCar;
		ClearAround(new Vector3(570f, 0, 29f), 60f, ride);
		ride.Teleport(new Vector3(528f, 0f, 29f), 90f);
		ride.testThrottle = 1;
		yield return new WaitForSeconds(4f);
		ride.testThrottle = 0;
		ride.testBrake = true;
		yield return new WaitForSeconds(1f);
		Check("Boulevard Lumumba takes you out of town to the airport (x " + ride.transform.position.x.ToString("0") + ", \"" + game.zoneText.text + "\")",
			ride.transform.position.x > 600f && game.zoneText.text == "Aéroport de N'djili");
		Check("Welcome banner: \"" + game.areaBanner.text + "\"", game.areaBanner.text.Contains("N'DJILI"));
		int planes = 0;
		foreach (Transform t in GameObject.Find("City").GetComponentsInChildren<Transform>())
			if (t.name.StartsWith("Plane")) planes++;
		PlaneTakeoff flyer = FindObjectOfType<PlaneTakeoff>();
		float flyX = flyer.transform.position.x;
		yield return new WaitForSeconds(1f);
		Check("Planes at the airport (" + planes + "), one takes off again and again (" + flyer.Takeoffs + " takeoffs so far)",
			planes >= 4 && (flyer.Takeoffs >= 1 || Mathf.Abs(flyer.transform.position.x - flyX) > 5f));
		Place airport = System.Array.Find(missions.places, pl => pl.placeName == "Aéroport de N'djili");
		Check("The airport is a mission place", airport != null);

		// The police follow you there
		pm.enabled = true;
		pm.ReportCrime(2, "Airport test");
		float closestAir = float.MaxValue;
		float airWait = Time.time + 60f;
		while (closestAir > 30f && Time.time < airWait)
		{
			foreach (TrafficDriver d in pm.Police)
				if (d != null && d.Chasing)
					closestAir = Mathf.Min(closestAir, Flat(d.transform.position - ride.transform.position));
			yield return null;
		}
		Check("The police follow you to the airport (closest " + closestAir.ToString("0") + " m)", closestAir < 30f);
		ride.testBrake = false;
		pm.ResetWanted();

		// ================= Version 7: fly a plane =================
		pm.ResetWanted();
		pm.enabled = false;
		game.LeaveVehicle();
		yield return null;
		PlaneController jet = PlaneController.All.Find(pl => pl.OnGround && !pl.HasPilot);
		Check("You can fly " + PlaneController.All.Count + " planes at the airport", PlaneController.All.Count == 3 && jet != null);
		Vector3 nose = jet.transform.position + jet.transform.forward * 21f;
		player.Teleport(new Vector3(nose.x, 0.05f, nose.z), jet.transform.eulerAngles.y + 180f);
		ClearAround(nose, 10f);
		yield return null;
		yield return null;
		Check("Hint next to a plane: \"" + game.hintText.text + "\"", game.hintText.text.Contains("get in the plane") && game.hintText.text.Contains("Kota na avion"));
		bool boarded = game.ToggleCar();
		yield return null;
		Check("E next to a plane = you get in (the camera follows the plane)", boarded && game.InPlane && game.CurrentPlane == jet && !player.gameObject.activeSelf && rig.target == jet.transform);

		// Take off from the runway
		jet.Place(new Vector3(640f, jet.Home.y, -95f), 90f);
		jet.testThrottle = 1;
		yield return new WaitForSeconds(4f);
		Check("W = speed up on the runway (" + Mathf.RoundToInt(jet.Speed * 3.6f) + " km/h)", jet.Speed > 30f && jet.OnGround);
		jet.testPitch = 1;
		yield return new WaitForSeconds(4f);
		Check("↑ or Space = take off and climb (" + jet.Altitude.ToString("0") + " m high)", jet.Altitude > 15f && !jet.OnGround);
		Check("Speed and height on the screen (\"" + game.speedText.text + "\")", game.speedText.text.Contains("km/h") && game.speedText.text.EndsWith(" m"));
		float jetYaw = jet.transform.eulerAngles.y;
		jet.testPitch = 0;
		jet.testTurn = 1;
		yield return new WaitForSeconds(2f);
		jet.testTurn = 0;
		Check("A/D = turn in the air (" + Mathf.Abs(Mathf.DeltaAngle(jetYaw, jet.transform.eulerAngles.y)).ToString("0") + "°)", Mathf.Abs(Mathf.DeltaAngle(jetYaw, jet.transform.eulerAngles.y)) > 30f);
		Check("The mini-map and area name follow the plane", Flat(map.mapCam.transform.position - jet.transform.position) < 1f && game.Focus == jet.transform);
		Check("You can't get out while flying", !game.ToggleCar() && game.InPlane);

		// Crash into a Gombe tower
		int moneyBeforeCrash = game.Money;
		jet.testThrottle = 0;
		jet.Place(new Vector3(48f, 20f, 15f), 0f, 50f);   // straight at a Gombe tower
		float crashWait = Time.time + 4f;
		while (jet.Crashes == 0 && Time.time < crashWait)
			yield return null;
		yield return null;
		Check("Fly into a building = CRASHED (\"" + game.bigSubText.text + "\"), you wait at the airport",
			jet.Crashes == 1 && game.bigText.text == "CRASHED" && !game.InPlane && player.gameObject.activeSelf &&
			game.Money == moneyBeforeCrash - Mathf.Min(moneyBeforeCrash, 100) && player.transform.position.x > 600f && jet.OnGround);

		// Get in again and get out on the ground
		Vector3 nose2 = jet.transform.position + jet.transform.forward * 21f;
		player.Teleport(new Vector3(nose2.x, 0.05f, nose2.z), 0f);
		yield return null;
		game.ToggleCar();
		yield return null;
		bool leftPlane = game.ToggleCar();
		yield return null;
		Check("E on the ground, stopped = get out of the plane", leftPlane && !game.InPlane && player.gameObject.activeSelf);

		// ================= Version 8: a rich man with a goal =================
		game.LeaveVehicle();
		pm.ResetWanted();
		pm.enabled = false;
		yield return null;
		bool dressed = true;
		foreach (string part in new[] { "Hat", "Sunglasses", "Tie", "Gold Chain", "Jacket" })
			dressed &= FindDeep(player.transform, part) != null;
		Check("You are a rich sapeur (suit, hat, sunglasses, tie, gold chain)", dressed);
		Check("Your own car is a shiny black luxury car (no taxi stripe)", taxi.transform.Find("Stripe") == null && taxi.transform.Find("Body").GetComponent<Renderer>().sharedMaterial.color.grayscale < 0.1f);
		Check("The goal on screen: \"" + game.goalText.text + "\"", game.goalMoney == 25000 && game.goalText.text.Contains("25,000"));
		missions.StartMission(missions.Find("Gombe"), missions.Find("Matonge"));
		player.Teleport(new Vector3(-116f, 0.05f, -36.6f), 0f);
		yield return null;
		yield return null;
		TargetArrow ta = game.GetComponent<TargetArrow>();
		Vector3 toTarget = missions.Target.markerPosition - player.transform.position;
		toTarget.y = 0;
		float arrowAngle = Vector3.Angle(ta.PointsTo, toTarget.normalized);
		Check("A yellow arrow over your head points to the mission (off by " + arrowAngle.ToString("0") + "°)", ta.arrow.gameObject.activeSelf && arrowAngle < 5f && ta.arrow.position.y > player.transform.position.y + 2f);
		game.AddMoney(game.goalMoney - game.Money + 10);
		yield return null;
		Check("Earn $25,000 = \"" + game.bigText.text + "\" (" + game.bigSubText.text + ")", game.GoalReached && game.bigText.text.StartsWith("MOKONZI") && game.goalText.text.StartsWith("Mokonzi"));

		// Landing a plane is easy now
		PlaneController lander = PlaneController.All.Find(pl => !pl.HasPilot && pl.OnGround);
		Vector3 noseL = lander.transform.position + lander.transform.forward * 21f;
		player.Teleport(new Vector3(noseL.x, 0.05f, noseL.z), 0f);
		yield return null;
		game.ToggleCar();
		int crashesBefore = lander.Crashes;
		lander.Place(new Vector3(760f, lander.Home.y + 40f, -95f), 90f, 40f);
		lander.testPitch = -1;
		float landWait = Time.time + 15f;
		while (!lander.OnGround && Time.time < landWait)
			yield return null;
		Check("Hold ↓ to come down: the plane levels out near the ground and lands softly", lander.OnGround && lander.Crashes == crashesBefore && game.InPlane);
		lander.testPitch = 0;
		lander.testThrottle = -1;
		yield return new WaitForSeconds(3f);
		lander.testThrottle = 0;
		bool gotOut = game.ToggleCar();
		yield return null;
		Check("S to stop, then E to get out (speed " + Mathf.RoundToInt(lander.Speed * 3.6f) + " km/h)", gotOut && !game.InPlane);

		// ================= Version 9: the pistol =================
		player.Teleport(new Vector3(58f, 0.05f, -94.6f), 90f);
		rig.SetYaw(90f);
		rig.SetPitch(8f);
		ClearAround(player.transform.position, 25f);
		yield return null;
		yield return null;
		PlayerWeapons gun = player.GetComponent<PlayerWeapons>();
		gun.SetPistol(true);
		yield return null;
		Check("Q = take out the pistol (\"" + gun.weaponText.text + "\", + in the middle of the screen)", gun.PistolOut && gun.crosshair.enabled && gun.pistolModel.activeSelf && gun.weaponText.text.StartsWith("PISTOL"));
		Camera cam = rig.GetComponent<Camera>();
		Ray aim = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
		float tHit = aim.direction.y < -0.01f ? (aim.origin.y - 1f) / -aim.direction.y : 12f;
		Vector3 spot2 = aim.GetPoint(tHit);
		Pedestrian target2 = Pedestrian.All.Find(p => p.role == Pedestrian.Role.Normal && !p.hangOut && !p.cheering && !p.IsDown && !p.Crossing && p.CurrentMood == Pedestrian.Mood.Walk);
		Pedestrian bystander = Pedestrian.All.Find(p => p.role == Pedestrian.Role.Normal && !p.hangOut && !p.cheering && p != target2 && !p.IsDown && !p.Crossing && p.CurrentMood == Pedestrian.Mood.Walk);
		target2.testHold = true;
		target2.testNoDodge = true;
		ClearPeopleAround(spot2, 6f, target2);
		target2.transform.position = new Vector3(spot2.x, 0.06f, spot2.z);
		bystander.transform.position = player.transform.position + new Vector3(-4f, 0.01f, 3f);
		pm.ResetWanted();
		yield return null;
		Component shotHit = gun.Shoot();
		Check("Left click with the pistol = shoot: the person falls (" + (shotHit != null ? shotHit.name : "missed") + ")", shotHit == target2 && target2.IsDead);
		Check("Shooting gives wanted stars (" + pm.Stars + ")", pm.Stars >= 2);
		Check("Gunshots scare people: they run away", bystander.CurrentMood == Pedestrian.Mood.Flee);
		yield return new WaitForSeconds(3f);
		Check("Someone you shot doesn't get up", target2 != null && target2.IsDead);
		GameObject copGo = Instantiate(pm.officerPrefab, new Vector3(spot2.x, 0.06f, spot2.z), Quaternion.identity);
		PoliceFoot cop3 = copGo.GetComponent<PoliceFoot>();
		cop3.Init(null);
		Destroy(target2.gameObject);
		yield return new WaitForSeconds(0.3f);
		Component shotCop = gun.Shoot();
		Check("Shoot a police officer: he goes down (stars " + pm.Stars + ")", shotCop == cop3 && cop3.IsDown);
		gun.SetPistol(false);
		yield return null;
		Check("Q again = back to your fists", !gun.PistolOut && !gun.crosshair.enabled && gun.weaponText.text.StartsWith("FISTS"));
		pm.ResetWanted();

		// ================= Version 10: inside the car, which way to go, the mission card =================
		pm.ResetWanted();
		pm.enabled = false;
		game.LeaveVehicle();
		yield return null;
		missions.StartMission(missions.Find("Grand Marché"), missions.Find("Gombe"));
		yield return null;
		string card = missions.briefingText.text;
		Check("New mission card: what to pick up, for whom, where, the pay and your goal (" + missions.Item + " for " + missions.Customer + ")",
			missions.BriefingShowing && card.Contains("Pick up") && card.Contains(missions.Item) && card.Contains("Bring it to") && card.Contains(missions.Customer) &&
			card.Contains("Grand Marché") && card.Contains("Gombe") && card.Contains("Pay:") && card.Contains("goal"));
		Check("Mission box: \"" + missions.missionText.text.Split('\n')[0] + "\"", missions.missionText.text.StartsWith("STEP 1 of 2") && missions.missionText.text.Contains(missions.Item));

		TargetArrow guide = game.GetComponent<TargetArrow>();
		player.Teleport(new Vector3(10f, 0.05f, -36.6f), 0f);
		rig.SetYaw(0f);
		yield return null;
		yield return null;
		Vector3 camFlat = rig.transform.forward;
		camFlat.y = 0;
		Vector3 toPickup = missions.Pickup.markerPosition - player.transform.position;
		toPickup.y = 0;
		float wantAngle = Vector3.SignedAngle(camFlat, toPickup, Vector3.up);
		float shownAngle = -guide.hudArrow.localEulerAngles.z;
		Check("Arrow on the screen points to the mission (" + guide.hudText.text + ")",
			guide.hudArrow.gameObject.activeSelf && Mathf.Abs(Mathf.DeltaAngle(shownAngle, wantAngle)) < 3f && guide.hudText.text.Contains("Grand Marché") && guide.hudText.text.EndsWith(" m"));

		TrafficDriver cityCar = tm.Drivers.Find(d => d != null && d.enabled);
		Renderer window = cityCar.transform.Find("Glass").GetComponent<Renderer>();
		Check("City cars have a driver inside and see-through windows", cityCar.transform.Find("Driver").gameObject.activeSelf && window.sharedMaterial.renderQueue >= 3000);   // URP: a transparent material

		player.Teleport(taxi.transform.position - taxi.transform.right * 2.3f, 0f);
		ClearAround(taxi.transform.position, 8f);
		yield return null;
		game.ToggleCar();
		yield return null;
		Check("You sit at the wheel of your car (seen through the windows)", game.InCar && game.CurrentCar == taxi && game.seatedYou.activeSelf && game.seatedYou.transform.parent == taxi.transform);
		game.ToggleInsideView();
		yield return null;
		yield return null;
		Vector3 eyes = taxi.transform.TransformPoint(rig.driverEyes);
		Vector3 lookFlat = rig.transform.forward;
		lookFlat.y = 0;
		Check("V = view from inside the car, looking where you drive", rig.insideView && Vector3.Distance(rig.transform.position, eyes) < 0.05f &&
			Vector3.Dot(lookFlat.normalized, taxi.transform.forward) > 0.95f && !game.seatedYou.activeSelf);
		taxi.testThrottle = 1;
		yield return new WaitForSeconds(0.8f);
		taxi.testThrottle = 0;
		taxi.testBrake = true;
		// the camera follows in LateUpdate, so it can be one frame of driving behind
		float oneFrame = Mathf.Abs(taxi.Speed) * Time.deltaTime * 1.5f;
		Check("Driving from inside: the camera moves with the car", Vector3.Distance(rig.transform.position, taxi.transform.TransformPoint(rig.driverEyes)) < 0.05f + oneFrame);
		yield return new WaitForSeconds(0.8f);
		taxi.testBrake = false;
		game.ToggleInsideView();
		yield return null;
		Check("V again = view from behind (you can see yourself again)", !rig.insideView && game.seatedYou.activeSelf);
		game.ToggleCar();
		yield return null;
		Check("Get out: you are not sitting in the car anymore", !game.InCar && !game.seatedYou.activeSelf && player.gameObject.activeSelf);

		cityCar = tm.Drivers.Find(d => d != null && d.enabled && !d.police);
		player.Teleport(cityCar.transform.position - cityCar.transform.right * 2.4f, 0f);
		yield return null;
		ClearAround(cityCar.transform.position, 8f, cityCar.Car);
		game.ToggleCar();
		yield return null;
		Check("Take a city car: their driver gets out, you sit at the wheel", game.CurrentCar == cityCar.Car && !cityCar.transform.Find("Driver").gameObject.activeSelf && game.seatedYou.transform.parent == cityCar.transform);
		game.LeaveVehicle();
		pm.ResetWanted();

		// ================= Version 11: day and night, the car radio, flags, clothes =================
		DayNight dn = game.GetComponent<DayNight>();
		CarRadio radio = game.GetComponent<CarRadio>();
		dn.SetHour(9f);
		float h0 = dn.hour;
		yield return new WaitForSeconds(2f);
		Check("Time goes by: the clock moves (" + dn.clockText.text + ")", dn.hour > h0 + 0.03f && dn.clockText.text.Contains(":") && !dn.IsNight);
		float dayLight = dn.sun.intensity;
		Check("In the day the windows don't glow", dn.WindowGlow < 0.05f && dn.Darkness < 0.1f);
		dn.SetHour(22f);
		yield return null;
		Check("Night: dark sky, moonlight, the clock shows the moon (" + dn.clockText.text + ")", dn.IsNight && dn.Darkness > 0.9f && dn.sun.intensity < dayLight * 0.3f && dn.clockText.text.StartsWith("☾ 22:"));
		Check("Night: windows glow and the street lamps shine", dn.WindowGlow > 0.6f && dn.lampGlow.color.r > 0.9f && GameObject.Find("Street Lamps").transform.childCount > 60);
		dn.SetHour(17.6f);
		yield return null;
		Check("Sunset: the sky turns orange", RenderSettings.fogColor.r > RenderSettings.fogColor.b + 0.15f && !dn.IsNight);
		dn.SetHour(22f);

		player.Teleport(taxi.transform.position - taxi.transform.right * 2.3f, 0f);
		ClearAround(taxi.transform.position, 8f);
		yield return null;
		Check("Radio is off when you walk", !radio.On);
		game.ToggleCar();
		yield return null;
		yield return null;
		Check("Get in a car: the radio plays (" + radio.Current.name + " · " + radio.NowPlaying + ")", game.InCar && radio.On && radio.NowPlaying != null && radio.radioText.text.Contains("RADIO"));
		Check("Tosakana FM plays rumba made by the game (" + radio.Current.songs.Count + " songs, " + Mathf.RoundToInt(radio.Current.songs[0].length) + " s)", radio.Stations[0].name == "Tosakana FM" && radio.Stations[0].songs.Count >= 2 && radio.Stations[0].songs[0].length > 60f);
		Check("Night driving: your car turns its headlights on", dn.carLights.enabled && Vector3.Distance(dn.carLights.transform.position, taxi.transform.position) < 4f);
		int stationBefore = radio.StationIndex;
		radio.NextStation();
		yield return null;
		Check("N = next station (" + radio.Stations.Count + " station(s), now " + radio.Current.name + ")", radio.On && (radio.Stations.Count > 1 ? radio.StationIndex != stationBefore : radio.StationIndex == 0));
		game.ToggleCar();
		yield return null;
		yield return null;
		Check("Get out: the radio stops and the headlights go off", !radio.On && !dn.carLights.enabled && radio.radioText.text == "");
		dn.SetHour(10f);
		yield return null;

		// (Version 19b: every flag is measured; one flag alone can sit at the top of its swing and look still for 0.4 s,
		// which made this check fail by chance about 4 % of the time)
		FlagWave[] flags = FindObjectsOfType<FlagWave>();
		Quaternion[] r0 = new Quaternion[flags.Length];
		for (int i = 0; i < flags.Length; i++) r0[i] = flags[i].transform.localRotation;
		yield return new WaitForSeconds(0.4f);
		int flagsMoved = 0;
		for (int i = 0; i < flags.Length; i++) if (Quaternion.Angle(r0[i], flags[i].transform.localRotation) > 0.5f) flagsMoved++;
		Check("DRC flags wave in the wind all over the city (" + flags.Length + " flags, " + flagsMoved + " moved in 0.4 s)", flags.Length >= 20 && flagsMoved >= flags.Length * 0.8f);

		PlayerLooks looks = player.GetComponent<PlayerLooks>();
		Check("You start in the sapeur suit (" + looks.TopMaterial + ")", !looks.street && looks.TopMaterial == "Sapeur Jacket" && FindDeep(player.transform, "Hat").gameObject.activeSelf && !FindDeep(player.transform, "Cap").gameObject.activeSelf);
		game.ChangeClothes();
		yield return null;
		Check("O = street look: Leopards jersey, jeans, sneakers, cap (" + looks.TopMaterial + ")", looks.street && looks.TopMaterial == "Leopards Blue" &&
			FindDeep(player.transform, "Trousers").GetComponent<Renderer>().sharedMaterial.name == "Jeans" && FindDeep(player.transform, "Shoe").GetComponent<Renderer>().sharedMaterial.name == "White" &&
			FindDeep(player.transform, "Cap").gameObject.activeSelf && !FindDeep(player.transform, "Hat").gameObject.activeSelf);
		game.ToggleCar();
		yield return null;
		Check("In the car you wear the same clothes", game.InCar && game.seatedYou.GetComponent<PlayerLooks>().street);
		game.ToggleCar();
		yield return null;
		game.ChangeClothes();
		yield return null;
		Check("O again = the pagne (wax shirt) (" + looks.TopMaterial + ")", looks.outfit == PlayerLooks.Pagne && looks.TopMaterial == "Wax Pagne");
		game.ChangeClothes();
		Check("O again = back in the sapeur suit", !looks.street && looks.outfit == PlayerLooks.Sapeur && FindDeep(player.transform, "Hat").gameObject.activeSelf);

		// ================= Version 12: real bodies and faces, better fights, street fights, kuluna, the ring =================
		if (game.InVehicle) game.LeaveVehicle();
		pm.ResetWanted();
		pm.enabled = false;
		yield return null;
		fists.Heal();
		Body you = player.GetComponent<Body>();
		Check("You have a real body: knees, elbows, shoulders, spine and head", you != null && you.leftKnee != null && you.rightKnee != null && you.leftElbow != null && you.rightElbow != null && you.spine != null && you.head != null);
		Check("...and a real face: eyes, eyebrows, nose, lips, ears and a short beard (" + CountNamed(you.head, "Skin") + " skin parts)",
			FindDeep(you.head, "Eye") != null && FindDeep(you.head, "Eye White") != null && FindDeep(you.head, "Brow") != null && FindDeep(you.head, "Lips") != null &&
			FindDeep(you.head, "Beard") != null && CountNamed(you.head, "Skin") >= 6);
		Pedestrian someone = Pedestrian.All.Find(p => p.role == Pedestrian.Role.Normal && !p.hangOut && !p.cheering && p.role == Pedestrian.Role.Normal && !p.IsDown);
		Body theirs = someone.GetComponent<Body>();
		Check("People in the street have real bodies and faces too", theirs != null && theirs.leftKnee != null && FindDeep(theirs.head, "Eye") != null && FindDeep(theirs.head, "Lips") != null && FindDeep(theirs.head, "Brow") != null);

		player.Teleport(new Vector3(58f, 0.05f, -94.6f), 90f);
		rig.SetYaw(90f);
		yield return null;
		player.testMove = new Vector2(0, 1);
		float maxKnee = 0, maxElbow = 0;
		float walkFrom = Time.time;   // (V20p: a full stride, about 1.1 s; 50 frames were only a part of a step on a fast computer)
		for (int k = 0; k < 50 || Time.time - walkFrom < 1.5f; k++)
		{
			yield return null;
			maxKnee = Mathf.Max(maxKnee, Quaternion.Angle(you.leftKnee.localRotation, Quaternion.identity));
			maxElbow = Mathf.Max(maxElbow, Quaternion.Angle(you.rightElbow.localRotation, Quaternion.identity));
		}
		player.testMove = Vector2.zero;
		Check("Walking: your knees and elbows bend (knee " + maxKnee.ToString("0") + "°, elbow " + maxElbow.ToString("0") + "°)", maxKnee > 20f && maxElbow > 10f);
		yield return new WaitForSeconds(0.3f);

		// Combo: jab, cross, hook
		PedestrianManager people = PedestrianManager.Instance;
		Pedestrian dummy = people.Spawn(player.transform.position + player.transform.forward * 1.1f, 270f);
		dummy.SetRole(Pedestrian.Role.Fighter, "Test dummy", 200, 0, 0f, 0.01f);
		ClearPeopleAround(player.transform.position, 5f, dummy);
		yield return null;
		var moves = new System.Collections.Generic.List<Body.Move>();
		for (int k = 0; k < 3; k++)
		{
			dummy.transform.position = player.transform.position + player.transform.forward * 1.1f;
			fists.Punch();
			moves.Add(fists.LastMove);
			yield return new WaitForSeconds(0.3f);
		}
		Check("Click fast = a combo: " + string.Join(", ", moves) + " (their health 200 -> " + dummy.Health + ")",
			moves[0] == Body.Move.Jab && moves[1] == Body.Move.Cross && moves[2] == Body.Move.Hook && dummy.Health == 200 - 12 - 16 - 26);
		Check("Their health bar shows on the screen (" + fists.foeName.text + ")", fists.foeBar.activeSelf && fists.foeName.text.Contains("Test dummy"));
		Destroy(dummy.gameObject);
		yield return new WaitForSeconds(0.8f);

		Pedestrian dummy2 = people.Spawn(player.transform.position + player.transform.forward * 1.2f, 270f);
		dummy2.SetRole(Pedestrian.Role.Fighter, "Test dummy 2", 50, 0, 0f, 0.01f);
		ClearPeopleAround(player.transform.position, 5f, dummy2);
		yield return null;
		dummy2.transform.position = player.transform.position + player.transform.forward * 1.2f;
		Component kicked = fists.Kick();
		yield return null;
		Check("G = kick: a strong kick knocks them down", kicked == dummy2 && dummy2.IsDown && fists.LastMove == Body.Move.Kick);
		Destroy(dummy2.gameObject);

		fists.Heal();
		fists.testBlock = true;
		yield return null;
		int hp0 = fists.Health;
		fists.TakeDamage(12);
		Check("Right click / B = block: a punch hurts much less (" + (hp0 - fists.Health) + " instead of 12)", fists.Blocking && hp0 - fists.Health <= 3);
		fists.testBlock = false;
		yield return null;
		Vector3 before12 = player.transform.position;
		fists.testDodge = true;
		yield return null;
		hp0 = fists.Health;
		fists.TakeDamage(12);
		bool missed = fists.Health == hp0;
		yield return new WaitForSeconds(0.4f);
		Check("X = dodge: you jump to the side and the punch misses (" + Flat(player.transform.position - before12).ToString("0.0") + " m)", missed && Flat(player.transform.position - before12) > 1f);

		// A fighter gets ready before punching (you can see it coming)
		Pedestrian boxer2 = people.Spawn(player.transform.position + player.transform.forward * 1.1f, 270f);
		boxer2.SetRole(Pedestrian.Role.Fighter, "Boxer", 100, 6, 0f, 3f);
		ClearPeopleAround(player.transform.position, 5f, boxer2);
		boxer2.AttackYou();
		fists.Heal();
		bool sawWindup = false;
		float wait12 = Time.time + 4f;
		while (fists.Health == fists.maxHealth && Time.time < wait12)
		{
			if (Quaternion.Angle(boxer2.GetComponent<Body>().rightShoulder.localRotation, Quaternion.Euler(-45f, -10f, -18f)) > 40f) sawWindup = true;
			yield return null;
		}
		Check("Enemies pull their fist back before they punch, then hit you (health " + fists.Health + ")", sawWindup && fists.Health < fists.maxHealth);
		Destroy(boxer2.gameObject);
		fists.Heal();
		yield return new WaitForSeconds(0.5f);

		// Street fights
		StreetFights sf = game.GetComponent<StreetFights>();
		sf.Stop();
		var walkers = Pedestrian.All.FindAll(p => p.role == Pedestrian.Role.Normal && p.CurrentMood == Pedestrian.Mood.Walk && !p.IsDown && !p.carriesBasin && !p.cheering && !p.hangOut && !p.Crossing && !p.Talking);
		Pedestrian fa = walkers[0], fb = walkers[1], fan1 = walkers[2];
		Vector3 spotSF = player.transform.position + new Vector3(0, 0, 0);
		player.Teleport(spotSF + new Vector3(-12f, 0, 0), 90f);
		fa.transform.position = spotSF + new Vector3(-0.8f, 0.01f, 0);
		fb.transform.position = spotSF + new Vector3(0.8f, 0.01f, 0);
		fan1.transform.position = spotSF + new Vector3(0, 0.01f, 3f);
		ClearPeopleAround(spotSF, 8f, null);
		fa.transform.position = spotSF + new Vector3(-0.8f, 0.01f, 0);
		fb.transform.position = spotSF + new Vector3(0.8f, 0.01f, 0);
		fan1.transform.position = spotSF + new Vector3(0, 0.01f, 3f);
		yield return null;
		int startedBefore = sf.Started;
		sf.Begin(fa, fb);
		yield return new WaitForSeconds(1f);
		Check("Street fight: two people start fighting each other (\"" + game.bigText.text + "\")", sf.Started == startedBefore + 1 && fa.FoePerson == fb && fb.FoePerson == fa && game.bigText.text == "STREET FIGHT!");
		Check("People stop and watch the fight (" + sf.Watchers.Count + " watching)", sf.Watchers.Count >= 1 && sf.Watchers.TrueForAll(w => w.cheering));
		float sfWait = Time.time + 15f;
		while (fa.HitsTaken + fb.HitsTaken < 2 && Time.time < sfWait)
			yield return null;
		Check("They really hit each other (" + (fa.HitsTaken + fb.HitsTaken) + " hits)", fa.HitsTaken + fb.HitsTaken >= 2);
		Pedestrian joinTarget = !fa.IsDown ? fa : fb;
		float joinWait = Time.time + 4f;
		while (joinTarget.IsDown && Time.time < joinWait) yield return null;
		player.Teleport(joinTarget.transform.position - Vector3.right * 1.1f, 90f);
		ClearPeopleAround(player.transform.position, 3f, joinTarget);
		yield return null;
		joinTarget.transform.position = player.transform.position + player.transform.forward * 1.1f;
		fists.Punch();
		yield return null;
		Check("Join in: hit one of them and they fight you instead", joinTarget.FoePerson == null && (joinTarget.FightingYou || joinTarget.IsDown));
		sf.Stop();
		foreach (Pedestrian p in new[] { fa, fb, fan1 }) if (p != null) p.CalmDown();
		pm.ResetWanted();
		fists.Heal();
		yield return new WaitForSeconds(0.5f);

		// Kuluna
		Kuluna gangs = game.GetComponent<Kuluna>();
		Check("Kuluna gangs wait at a corner in " + gangs.Gangs.Count + " communes (3 each, red dots on the map)",
			gangs.Gangs.Count == 3 && gangs.Gangs.TrueForAll(g => g.members.Count == 3 && g.members.TrueForAll(m => m.hangOut && m.role == Pedestrian.Role.Kuluna)));
		Kuluna.Gang gang = gangs.Gangs[0];
		Check("Kuluna look different: tank tops and red bandanas", FindDeep(gang.members[0].transform, "Bandana").gameObject.activeSelf);
		player.Teleport(gang.spot + new Vector3(10f, 0.05f, 0), 270f);
		float angryWait = Time.time + 3f;
		while (!gang.angry && Time.time < angryWait) yield return null;
		yield return null;
		Check("Walk close: the kuluna attack you all together (\"" + game.bigText.text + "\")", gang.angry && gang.members.TrueForAll(m => m.FightingYou) && game.bigText.text == "KULUNA!");
		int money12 = game.Money;
		int punches12 = 0;
		float gangWait = Time.time + 90f;
		while (!gang.beaten && Time.time < gangWait)
		{
			fists.Heal();
			Pedestrian t = gang.members.Find(m => !m.Defeated && !m.IsDown);
			if (t == null) { yield return null; continue; }
			ClearPeopleAround(player.transform.position, 3f, t);
			foreach (Pedestrian other in gang.members) if (other != t && !other.IsDown) other.transform.position = player.transform.position - player.transform.forward * 2.5f + Vector3.right * 0.5f;
			t.transform.position = player.transform.position + player.transform.forward * 1.1f;
			fists.Punch();
			punches12++;
			yield return new WaitForSeconds(0.32f);
		}
		Check("Beat all 3 kuluna (" + punches12 + " punches): +$" + (game.Money - money12) + ", and no police stars", gang.beaten && game.Money - money12 == gangs.reward && pm.Stars == 0 && gangs.Beaten == 1);
		yield return new WaitForSeconds(0.5f);

		// The fight ring
		FightClub club = game.GetComponent<FightClub>();
		pm.ResetWanted();
		fists.Heal();
		player.Teleport(club.ringCenter + new Vector3(-1.5f, 0.1f, 0), 90f);
		float ringWait = Time.time + 3f;
		while (club.CurrentState != FightClub.State.Countdown && Time.time < ringWait) yield return null;
		Check("Walk into the ring at Place du 30 Juin: a fighter comes (" + (club.Opponent != null ? club.Opponent.displayName : "none") + ", $" + club.Prize + ") and people watch",
			club.CurrentState == FightClub.State.Countdown && club.Opponent != null && club.Crowd.Count == 6 && club.Crowd.TrueForAll(c => c.cheering));
		float bellWait = Time.time + 4f;
		while (club.CurrentState != FightClub.State.Fighting && Time.time < bellWait) yield return null;
		yield return null;
		Check("3, 2, 1, BETA! The fighter comes for you", club.CurrentState == FightClub.State.Fighting && club.Opponent.FightingYou);
		int moneyRing = game.Money;
		int prize = club.Prize;
		float fightWait = Time.time + 60f;
		while (club.Wins == 0 && club.CurrentState == FightClub.State.Fighting && Time.time < fightWait)
		{
			fists.Heal();
			if (club.Opponent != null && !club.Opponent.IsDown)
			{
				Vector3 op = player.transform.position + player.transform.forward * 1.1f;
				club.Opponent.transform.position = new Vector3(op.x, club.Opponent.transform.position.y, op.z);
				fists.Punch();
			}
			yield return new WaitForSeconds(0.32f);
		}
		Check("Win the ring fight: +$" + (game.Money - moneyRing) + ", next time a stronger fighter for $" + club.Prize,
			club.Wins == 1 && game.Money - moneyRing == prize && club.Level == 1 && club.Prize == 600 && game.bigText.text == "YOU WIN!");
		player.Teleport(new Vector3(8f, 0.05f, -22.6f), 90f);

		// ================= Version 13: carjacking, fights that grow, the big map and the GPS =================
		pm.ResetWanted();
		pm.enabled = false;
		fists.Heal();
		yield return new WaitForSeconds(0.3f);
		// Pull a driver out of their car
		game.carjackFightChance = 1f;
		TrafficDriver victimCar = tm.Drivers.Find(d => d != null && d.enabled && !d.police);
		player.Teleport(victimCar.transform.position - victimCar.transform.right * 2.4f, 0f);
		yield return null;
		ClearAround(victimCar.transform.position, 8f, victimCar.Car);
		ClearPeopleAround(victimCar.transform.position, 8f, null);
		game.ToggleCar();
		yield return null;
		Pedestrian owner = game.LastJackedDriver;
		Check("Steal a car: you pull the driver out, they fall on the road and shout (\"" + (owner != null ? Said(owner.gameObject) : "") + "\")",
			game.InCar && game.CurrentCar == victimCar.Car && owner != null && owner.IsDown && IsLine(Said(owner.gameObject), Lingala.Thief));
		CarController stolen = game.CurrentCar;
		stolen.testBrake = true;
		int pulledBefore = game.TimesPulledOut;
		float pullWait = Time.time + 10f;
		while (game.TimesPulledOut == pulledBefore && Time.time < pullWait)
			yield return null;
		stolen.testBrake = false;
		Check("Stay still and the owner runs to the car and pulls YOU out (\"" + game.bigText.text + "\")",
			game.TimesPulledOut == pulledBefore + 1 && !game.InCar && game.bigText.text == "PULLED OUT!");
		yield return new WaitForSeconds(0.3f);
		Check("...then the owner fights you", owner.FightingYou);
		owner.CalmDown();
		owner.ownsYourCar = false;
		game.carjackFightChance = 0.5f;
		pm.ResetWanted();
		fists.Heal();
		yield return new WaitForSeconds(0.5f);

		// Hit someone and their friend joins the fight
		Pedestrian.friendJoinChance = 1f;
		var calm = Pedestrian.All.FindAll(p => p.role == Pedestrian.Role.Normal && p.CurrentMood == Pedestrian.Mood.Walk && !p.IsDown && !p.carriesBasin && !p.cheering && !p.hangOut);
		Pedestrian hitMe = calm[0], buddy = calm[1];
		player.Teleport(new Vector3(-116f, 0.05f, -94.6f), 90f);
		yield return null;
		ClearPeopleAround(player.transform.position, 12f, null);
		hitMe.testHold = true; hitMe.testNoDodge = true;
		buddy.testHold = true; buddy.testNoDodge = true;
		hitMe.transform.position = player.transform.position + player.transform.forward * 1.1f;
		buddy.transform.position = player.transform.position + player.transform.forward * 3f + Vector3.forward * 1.5f;
		yield return null;
		Component punched = fists.Punch();
		yield return null;
		if (!buddy.FightingYou) Debug.Log("TOSAKANA-CHECK note: the punch hit " + (punched == null ? "nobody" : punched.name + " (" + punched.GetType().Name + ")") + ", the one placed in front was " + hitMe.name);
		Check("Punch someone in the face: a friend standing close comes to fight you too", buddy.FightingYou);
		Pedestrian.friendJoinChance = 0.35f;
		hitMe.testHold = false; hitMe.testNoDodge = false;
		buddy.testHold = false; buddy.testNoDodge = false;
		hitMe.CalmDown(); buddy.CalmDown();
		pm.ResetWanted();
		fists.Heal();

		// The big map
		BigMap big = game.GetComponent<BigMap>();
		Gps gps = game.GetComponent<Gps>();
		big.Open();
		yield return new WaitForSecondsRealtime(0.2f);
		Check("Tab = the big map: the game stops, " + big.LabelCount + " names of places, a legend", big.IsOpen && big.panel.activeSelf && Time.timeScale == 0f && big.LabelCount >= 20 && big.mapCam.enabled);
		Transform airportIcon = big.iconLayer.Find("Map Icon ✈");
		Transform legendBox = big.panel.transform.Find("Legend");
		Check("Big map: the airport icon shows, on top of the legend", airportIcon != null && airportIcon.gameObject.activeInHierarchy && legendBox != null &&
			big.iconLayer.GetSiblingIndex() > legendBox.GetSiblingIndex());
		Vector3 wp = big.SetWaypointAtViewport(new Vector2(0.75f, 0.5f));
		yield return new WaitForSecondsRealtime(0.1f);
		big.Close();
		yield return null;
		Check("Click the map = a waypoint (" + wp.x.ToString("0") + ", " + wp.z.ToString("0") + "), Tab again = back to the game", BigMap.HasWaypoint && !big.IsOpen && Time.timeScale == 1f);
		MiniMap mini = game.GetComponent<MiniMap>();
		Check("The waypoint shows on the mini-map (purple)", mini.waypointIcon.gameObject.activeSelf);
		gps.Refresh();
		Vector3 gpsEnd = gps.Points[gps.Points.Count - 1];
		Vector3 goalNow = gps.ToMission ? missions.Target.markerPosition : BigMap.Waypoint;
		Check("GPS: a line on the roads shows the way (" + gps.Points.Count + " points, " + gps.Length().ToString("0") + " m, to the " + (gps.ToMission ? "mission" : "waypoint") + ")",
			gps.Showing && gps.Points.Count >= 3 && Flat(gpsEnd - goalNow) < 1f);
		bool onRoads = true;
		for (int i = 1; i < gps.Points.Count - 1; i++)
		{
			Vector3 a = gps.Points[i], b = gps.Points[i + 1];
			if (i + 1 == gps.Points.Count - 1) break;   // the last bit goes from the street to the spot
			if (Mathf.Abs(a.x - b.x) > 1f && Mathf.Abs(a.z - b.z) > 1f) onRoads = false;   // no cutting through blocks
		}
		Check("GPS goes along the streets (straight lines, turns at crossroads)", onRoads);
		// No mission: the arrow and the GPS go to the waypoint
		missions.CancelForTest();
		yield return null;
		gps.Refresh();
		yield return null;
		TargetArrow guide13 = game.GetComponent<TargetArrow>();
		Check("No mission: the arrow and the purple GPS line go to your waypoint (\"" + guide13.hudText.text + "\")",
			!gps.ToMission && gps.Showing && guide13.hudText.text.StartsWith("Waypoint") && Flat(gps.Points[gps.Points.Count - 1] - BigMap.Waypoint) < 1f);
		player.Teleport(BigMap.Waypoint + Vector3.up * 0.05f, 0f);
		float wpWait = Time.time + 2f;
		while (BigMap.HasWaypoint && Time.time < wpWait) yield return null;
		Check("Get there: the waypoint goes away", !BigMap.HasWaypoint);
		player.Teleport(new Vector3(8f, 0.05f, -22.6f), 90f);

		// ================= Version 14: the toy-city look, emoji pins, billboards, the city view =================
		if (game.InVehicle) game.LeaveVehicle();
		pm.ResetWanted();
		missions.CancelForTest();
		BigMap.ClearWaypoint();
		Material side = FindDeep(GameObject.Find("City").transform, "Sidewalk").GetComponent<Renderer>().sharedMaterial;
		Material river = FindDeep(GameObject.Find("City").transform, "Water").GetComponent<Renderer>().sharedMaterial;
		Check("Version 16: real photo textures on the ground (" + side.shader.name + "), the brown Fleuve Congo", side.shader.name == "Tosakana/Ground" && side.mainTexture != null &&
			river.color.r > river.color.b);
		PlacePins pins = PlacePins.Instance;
		int withIcon = 0;
		foreach (PlacePins.Pin p in pins.pins) if (p.icon != null) withIcon++;
		Check("Places on the maps (" + pins.pins.Length + " places, " + withIcon + " famous places with a flat map icon)", pins.pins.Length >= 26 && withIcon >= 9 &&
			pins.Find("Matonge") >= 0 && pins.pins[pins.Find("Aéroport de N'djili")].icon != null && pins.pins[pins.Find("Ring ya Kin")].icon != null && pins.Find("Grand Marché") >= 0);
		Check("Version 16: nothing floats in the sky (no emoji pins in the street)", GameObject.Find("Place Pins").GetComponentsInChildren<Renderer>(true).Length == 0);
		BillboardAds ads = game.GetComponent<BillboardAds>();
		string ad0 = ads.titles[0].text;
		ads.Next();
		Check("Billboards around the city (" + ads.titles.Length + "), the ads change (\"" + ad0 + "\" -> \"" + ads.titles[0].text + "\")",
			ads.titles.Length >= 8 && ad0.Length > 0 && ads.titles[0].text != ad0 && ads.lines[0].text.Length > 0);
		Check("FLEUVE CONGO is written on the water", GameObject.Find("Fleuve Congo Text") != null && GameObject.Find("Fleuve Congo Text").GetComponent<Text>().text.Contains("C O N G O"));

		CityView view = CityView.Instance;
		Vector3 camBefore = Camera.main.transform.position;
		Check("C = the city view from the sky (the game waits)", view.Open() && view.IsOpen && Time.timeScale == 0f && Camera.main.transform.position.y > 100f && pins.bigMode && BigMap.IsOpenNow);
		yield return null;
		int pick = view.PinAtScreen(view.PinScreenPoint(pins.Find("Matonge")));
		view.ShowCard(pick);
		Check("Click a pin: a card about the place (\"" + view.cardTitle.text + "\": " + view.cardInfo.text + ")", pick == pins.Find("Matonge") && view.card.activeSelf && view.cardTitle.text == "Matonge");
		view.GoThere();
		yield return null;
		Vector3 matongeGo = pins.pins[pins.Find("Matonge")].goTo;
		Check("Go there: you walk out in Matonge (" + Flat(player.transform.position - matongeGo).ToString("0.0") + " m)", !view.IsOpen && Time.timeScale == 1f && Flat(player.transform.position - matongeGo) < 2f && !pins.bigMode);
		CarController ride14 = null;
		foreach (CarController c in CarController.All) if (!c.HasDriver && c.GetComponent<TrafficDriver>() == null) { ride14 = c; break; }
		if (ride14 == null) ride14 = taxi;
		player.Teleport(ride14.transform.position - ride14.transform.right * 2.4f, 90f);
		yield return null;
		game.ToggleCar();
		yield return null;
		view.Open();
		yield return null;
		view.ShowCard(pins.Find("Gombe"));
		view.GoThere();
		yield return new WaitForSeconds(0.2f);
		Vector3 gombeGo = pins.pins[pins.Find("Gombe")].goTo;
		Check("In a car: Go there takes you and the car to a street in Gombe (" + Flat(game.CurrentCar.transform.position - gombeGo).ToString("0") + " m)", game.InCar && Flat(game.CurrentCar.transform.position - gombeGo) < 45f);
		view.Open();
		yield return null;
		view.ShowCard(pins.Find("Stade des Martyrs"));
		view.PutWaypoint();
		Check("Waypoint button: the purple GPS line goes to the Stade des Martyrs", BigMap.HasWaypoint && Flat(BigMap.Waypoint - pins.pins[pins.Find("Stade des Martyrs")].goTo) < 1f && !view.IsOpen);
		BigMap.ClearWaypoint();
		game.LeaveVehicle();
		yield return null;
		player.Teleport(new Vector3(8f, 0.05f, -22.6f), 90f);

		// ================= Version 15: save and load, the pause menu, settings, stats, the respect ladder =================
		for (int sl = 0; sl < SaveSystem.Slots; sl++) SaveSystem.Delete(sl);
		PauseMenu menu = PauseMenu.Instance;
		menu.Open();
		yield return null;
		Check("Esc = the pause menu: the game waits (" + menu.rankText.text.Split('\n')[0] + ")", menu.IsOpen && Time.timeScale == 0f && BigMap.IsOpenNow && menu.mainPage.activeSelf && menu.rankText.text.Length > 3);
		menu.Show("settings");
		menu.ChangeSetting(0, -1);
		menu.ChangeSetting(3, +1);
		menu.ChangeSetting(4, +1);
		Check("Settings: music " + menu.settingValues[0].text + ", mouse " + menu.settingValues[3].text + ", invert Y " + menu.settingValues[4].text,
			Mathf.Approximately(GameSettings.Music, 0.9f) && Mathf.Approximately(GameSettings.Mouse, 1.1f) && GameSettings.InvertY && menu.settingValues[0].text == "90%");
		GameSettings.ResetToDefault();
		menu.Show("stats");
		Check("Stats: " + GameStats.Now.missionsPassed + " missions, $" + GameStats.Now.moneyEarned + " earned, " + GameStats.Now.metersOnFoot.ToString("0") + " m walked, " + GameStats.Now.secondsPlayed.ToString("0") + " s played",
			GameStats.Now.missionsPassed >= 1 && GameStats.Now.moneyEarned > 0 && GameStats.Now.metersOnFoot > 10f && GameStats.Now.secondsPlayed > 10f && menu.statsText.text.Contains("Missions passed"));
		menu.ShowSlots(false);
		Check("Load page: empty slots can't be loaded", !menu.slotButtons[1].interactable && menu.slotTexts[1].text.Contains("empty"));
		menu.Close();
		yield return null;
		Check("Resume: the game goes on", !menu.IsOpen && Time.timeScale == 1f && !BigMap.IsOpenNow);

		// Save, change everything, load it back
		player.Teleport(new Vector3(58f, 0.05f, -94.6f), 45f);   // Lemba
		yield return null;
		int moneySaved = game.Money;
		LookChoice lookSaved = new LookChoice { woman = true, skin = 1, hair = Appearance.Afro, outfit = PlayerLooks.Street };
		Appearance.Set(lookSaved);
		game.GetComponent<DayNight>().SetHour(15f);
		bool saved = SaveSystem.Save(1);
		SaveData sd = SaveSystem.Read(1);
		Check("Save game: slot 1 = \"" + (sd != null ? sd.Summary().Split('\n')[0] : "") + "\"", saved && sd != null && sd.money == moneySaved && sd.place == "Lemba" && sd.look.woman);
		game.AddMoney(777);
		Appearance.ResetToDefault();
		player.Teleport(new Vector3(8f, 0.05f, -22.6f), 90f);
		game.GetComponent<DayNight>().SetHour(22f);
		yield return null;
		bool loaded = SaveSystem.Load(1);
		yield return null;
		Check("Load game: money, place, look and time of day come back ($" + game.Money + ", " + game.zoneText.text + ")", loaded && game.Money == moneySaved &&
			Flat(player.transform.position - new Vector3(58f, 0, -94.6f)) < 1f && Appearance.Current.woman && Appearance.Current.hair == Appearance.Afro &&
			Mathf.Abs(game.GetComponent<DayNight>().hour - 15f) < 0.1f && game.IsPlaying);
		menu.AutoSave();
		Check("Autosave: the game saves by itself (" + menu.toast.text + ")", SaveSystem.Exists(0) && SaveSystem.Latest() >= 0 && menu.toast.text.Contains("Autosave"));
		menu.ShowSlots(true);
		Check("Save page: you can't save over the autosave, the other slots are free", !menu.slotButtons[0].interactable && menu.slotButtons[2].interactable);
		menu.Close();
		Appearance.ResetToDefault();

		// The game does not end at $25,000
		Check("The respect ladder: " + string.Join(" → ", Respect.Names), Respect.Rank(0) == 0 && Respect.Name(25000) == "Mokonzi ya Kinshasa" && Respect.Next(25000).StartsWith("Nkolo ya Kin") && Respect.Next(200000) == "");
		Check("After $25,000 the game goes on, with a next goal (\"" + game.goalText.text + "\")", game.IsPlaying && (!game.GoalReached || game.goalText.text.Contains("next:")));
		Check("Title screen has Continue (shows when there is a save)", game.GetComponent<LookScreen>().continueButton != null);
		for (int sl = 0; sl < SaveSystem.Slots; sl++) SaveSystem.Delete(sl);
		player.Teleport(new Vector3(8f, 0.05f, -22.6f), 90f);

		// ================= Version 16: URP, the GTA-style look, real photo textures =================
		var pipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
		Check("The game runs on URP (" + (pipeline != null ? pipeline.name : "none") + "), long soft sun shadows (" + (pipeline != null ? pipeline.shadowDistance : 0) + " m)",
			pipeline != null && pipeline.shadowDistance >= 150f && pipeline.supportsSoftShadows);
		var camData = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(Camera.main);
		var volume = FindObjectOfType<UnityEngine.Rendering.Volume>();
		UnityEngine.Rendering.Universal.Tonemapping tone16 = null;
		bool hasTone = volume != null && volume.sharedProfile != null && volume.sharedProfile.TryGet(out tone16);
		Check("Film look: post-processing on the camera, ACES colors, bloom", camData.renderPostProcessing && hasTone && tone16.mode.value == UnityEngine.Rendering.Universal.TonemappingMode.ACES &&
			volume.sharedProfile.Has<UnityEngine.Rendering.Universal.Bloom>());
		Check("A real sky photo (" + (RenderSettings.skybox != null ? RenderSettings.skybox.shader.name : "none") + ")", RenderSettings.skybox != null && RenderSettings.skybox.shader.name == "Skybox/Panoramic");
		// No broken (pink) materials: every material in the city uses a URP shader or one of ours
		int broken = 0, total = 0;
		string brokenNames = "";
		System.Collections.Generic.HashSet<Material> seen = new System.Collections.Generic.HashSet<Material>();
		foreach (Renderer r in FindObjectsOfType<Renderer>(true))
			foreach (Material m in r.sharedMaterials)
			{
				if (m == null || !seen.Add(m)) continue;
				total++;
				string sh = m.shader.name;
				bool ok = m.shader.isSupported && (sh.StartsWith("Universal Render Pipeline/") || sh.StartsWith("Tosakana/") || sh.StartsWith("GUI/") || sh.StartsWith("UI/") || sh == "Sprites/Default");
				if (!ok) { broken++; if (brokenNames.Length < 160) brokenNames += m.name + " (" + sh + ") "; }
			}
		Check("No broken materials after the switch (" + total + " materials, " + broken + " broken) " + brokenNames, broken == 0 && total > 50);
		Renderer bld = null;
		foreach (Renderer r in GameObject.Find("City").GetComponentsInChildren<Renderer>()) if (r.name == "Building" && (r.sharedMaterial.shader.name == "Tosakana/Building" || r.sharedMaterial.shader.name == "Tosakana/Facade")) { bld = r; break; }   // (V20: the facade shader keeps the same wall and roof textures)
		Check("Buildings: real plaster walls and tile / tin / concrete roofs", bld != null && bld.sharedMaterial.GetTexture("_WallTex") != null && bld.sharedMaterial.GetTexture("_RoofTex") != null);
		Pedestrian clothed16 = Pedestrian.All.Find(pp => pp != null && !pp.IsDown);
		MaterialPropertyBlock block = new MaterialPropertyBlock();
		bool painted = false;
		foreach (Renderer r in clothed16.GetComponentsInChildren<Renderer>()) { r.GetPropertyBlock(block); if (block.GetColor("_BaseColor") != new Color(0, 0, 0, 0)) { painted = true; break; } }
		Check("People still get their own clothes colors (URP)", painted);

		Debug.Log("TOSAKANA-CHECK DONE: " + passed + " passed, " + failed + " failed");
	}

	static bool Close(Color a, Color b) { return Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.02f; }

	void Check(string name, bool ok)
	{
		if (ok) passed++; else failed++;
		Debug.Log("TOSAKANA-CHECK " + (ok ? "PASS " : "FAIL ") + name);
	}

	// Moves other cars out of the way of a test
	void ClearAround(Vector3 p, float radius, CarController keep = null)
	{
		int k = 0;
		foreach (CarController car in CarController.All.ToArray())
			if (car != taxi && car != keep && Flat(car.transform.position - p) < radius)
				car.Teleport(new Vector3(-250f - 8f * k++, 0f, -250f), 0f);
	}

	static Transform FindDeep(Transform root, string name)
	{
		foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
			if (t.name == name) return t;
		return null;
	}

	// Moves other people a little away (so the right person is the closest)
	static void ClearPeopleAround(Vector3 p, float radius, Pedestrian keep)
	{
		foreach (Pedestrian other in Pedestrian.All)
			if (other != keep && Flat(other.transform.position - p) < radius)
				other.transform.position += (other.transform.position - p).normalized * radius + Vector3.forward * 0.1f;
	}

	// Inside the sidewalk ring of a block (between 19.5 and 23 m from the block center, along one side)
	static bool OnSidewalk(Vector3 p)
	{
		float bx = -116f + Mathf.Round((p.x + 116f) / 58f) * 58f;
		float bz = -116f + Mathf.Round((p.z + 116f) / 58f) * 58f;
		float dx = Mathf.Abs(p.x - bx), dz = Mathf.Abs(p.z - bz);
		return Mathf.Max(dx, dz) > 19.5f && Mathf.Max(dx, dz) < 23f;
	}

	// What this person, car or you said out loud in the last few seconds
	static string Said(GameObject who)
	{
		VoiceSpeaker v = who.GetComponent<VoiceSpeaker>();
		return v != null && v.LastLingala != null && Time.time - v.LastTime < 8f ? v.LastLingala : "";
	}

	static bool IsLine(string text, Lingala.Line[] lines)
	{
		foreach (Lingala.Line l in lines)
			if (l.lingala == text) return true;
		return false;
	}

	static int StarsLit(PoliceManager pm)
	{
		int lit = 0;
		foreach (RawImage star in pm.starIcons)
			if (star.color.a > 0.3f) lit++;
		return lit;
	}

	static bool ChaserLightsOn(PoliceManager pm)
	{
		foreach (TrafficDriver d in pm.Police)
			if (d != null && d.Chasing)
			{
				PoliceLights l = d.GetComponent<PoliceLights>();
				if (l.On && l.siren.clip != null) return true;
			}
		return false;
	}

	static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }

	static int CountNamed(Transform root, string name)
	{
		int n = 0;
		foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
			if (t.name == name) n++;
		return n;
	}

	static bool HasText(GameObject root, string value)
	{
		foreach (Text t in root.GetComponentsInChildren<Text>(true))
			if (t.text.Contains(value)) return true;
		return false;
	}
}
