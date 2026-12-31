using System;
using System.Collections;
using System.IO;
using UnityEngine;

// Pictures of the Version 17 Gombe benchmark: street level, the character, driving, from the sky, at night.
public class GombeSnapshotTaker : MonoBehaviour
{
	public bool Finished { get; private set; }
	const int Width = 1600, Height = 900;

	IEnumerator Start()
	{
		Camera cam = Camera.main;
		RenderTexture rt = new RenderTexture(Width, Height, 24);
		BenchmarkPlay bp = FindObjectOfType<BenchmarkPlay>();
		DayNight dn = FindObjectOfType<DayNight>();
		string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads/Tosakana_Files");
		Directory.CreateDirectory(folder);
		DayNight.Hold = true; dn.SetHour(10.5f);
		// wait for the city tiles around you to load (world streaming)
		WorldStreamer streamer = FindObjectOfType<WorldStreamer>();
		float wait = Time.realtimeSinceStartup + 60f;
		while (streamer != null && (!streamer.Settled || streamer.LoadedCount == 0) && Time.realtimeSinceStartup < wait) yield return null;
		if (streamer != null) Debug.Log("TOSAKANA-GOMBE-STREAM " + streamer.LoadedCount + " of " + streamer.tileScenes.Length + " tiles loaded");
		yield return new WaitForSeconds(1.2f);
		bp.rig.SetYaw(bp.player.transform.eulerAngles.y + 20f);
		bp.rig.SetPitch(6f);
		yield return new WaitForSeconds(0.5f);
		Save(cam, rt, folder, "60_gombe_street_level");

		// The character, seen from the front
		bp.cameraOverride = true;
		Transform p = bp.player.transform;
		cam.transform.SetPositionAndRotation(p.position + p.forward * 3.2f + Vector3.up * 1.5f, Quaternion.LookRotation(-p.forward + Vector3.down * 0.12f));
		yield return null;
		Save(cam, rt, folder, "61_gombe_character");
		bp.cameraOverride = false;

		// From the sky
		bp.aerial = true;
		yield return null;
		yield return null;
		Save(cam, rt, folder, "62_gombe_aerial");
		bp.aerial = false;
		bp.cameraOverride = true;
		cam.transform.SetPositionAndRotation(new Vector3(-520f, 520f, -620f), Quaternion.LookRotation(new Vector3(520f, -470f, 620f)));
		yield return null;
		Save(cam, rt, folder, "63_gombe_aerial_wide");
		bp.cameraOverride = false;

		// Driving on Boulevard du 30 Juin
		bp.player.Teleport(bp.car.transform.position - bp.car.transform.right * 2.4f, bp.car.transform.eulerAngles.y);
		yield return null;
		bp.ToggleCar();
		bp.car.testThrottle = 1f;
		bp.car.testBrake = false;
		yield return new WaitForSeconds(2.5f);
		Save(cam, rt, folder, "64_gombe_driving");
		bp.car.testThrottle = 0f;

		// A busy street: traffic, taxis, people, vendors
		GombeLife life = FindObjectOfType<GombeLife>();
		bp.ToggleCar();
		yield return null;
		bp.rig.SetYaw(bp.player.transform.eulerAngles.y - 25f);
		bp.rig.SetPitch(4f);
		yield return new WaitForSeconds(3f);
		Save(cam, rt, folder, "66_gombe_busy_street");
		if (life != null) Debug.Log("TOSAKANA-GOMBE-LIFE cars " + life.CarCount + ", people " + life.PeopleCount + ", vendors " + life.Vendors + ", recycled " + life.Recycled);
		if (life != null)
		{
			// V20p: people make room on the sidewalk: bodies inside each other, the old way and the new way, 8 s each
			int[] inside = new int[2]; int steps0 = life.SideSteps;
			for (int k = 0; k < 2; k++)
			{
				GombeLife.NoRoom = k == 0;
				yield return new WaitForSeconds(2f);
				for (int s = 0; s < 32; s++) { inside[k] += life.WalkersInside(); yield return new WaitForSeconds(0.25f); }
			}
			GombeLife.NoRoom = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-noMakeRoom") >= 0;
			Debug.Log("TOSAKANA-GOMBE-ROOM pairs of walkers inside each other over 32 looks: old way " + inside[0] + ", making room " + inside[1] + "; side steps " + (life.SideSteps - steps0));
		}
		{
			// V20 step 6: the vendors' stalls are solid (a ray down onto one stops at its collider, not the ground)
			CapsuleCollider[] stalls = System.Array.FindAll(FindObjectsOfType<CapsuleCollider>(), c => c.name == StallColliders.Holder);
			bool solid = false;
			if (stalls.Length > 0)
			{
				Vector3 top = stalls[0].transform.TransformPoint(stalls[0].center) + Vector3.up * 1.5f;   // (above the capsule top, 0.9 m over its centre)
				RaycastHit h;
				solid = Physics.Raycast(top, Vector3.down, out h, 3f, ~0, QueryTriggerInteraction.Ignore) && h.collider == stalls[0];
			}
			Debug.Log("TOSAKANA-GOMBE-STALLS " + stalls.Length + " stall colliders loaded (" + StallColliders.Added + " added) -> " + (stalls.Length > 0 && solid ? "PASS" : "FAIL"));
		}

		// A crossroad with traffic lights, and the Fleuve Congo
		TrafficSignals ts = FindObjectOfType<TrafficSignals>();
		if (ts != null && ts.centers.Length > 0)
		{
			int best = 0;
			for (int i = 1; i < ts.centers.Length; i++)
				if ((ts.centers[i] - bp.player.transform.position).sqrMagnitude < (ts.centers[best] - bp.player.transform.position).sqrMagnitude) best = i;
			Vector3 c = ts.centers[best];
			bp.cameraOverride = true;
			cam.transform.SetPositionAndRotation(c - ts.axis[best] * 38f + Vector3.up * 5f, Quaternion.LookRotation(ts.axis[best] * 38f - Vector3.up * 3.5f));
			yield return new WaitForSeconds(1f);
			Save(cam, rt, folder, "67_gombe_traffic_lights");
			Debug.Log("TOSAKANA-GOMBE-SIGNALS " + ts.centers.Length + " crossroads with lights");
		}
		bp.cameraOverride = true;
		bp.aerial = true;   // load a wide area first
		yield return new WaitForSeconds(4f);
		bp.aerial = false;
		cam.transform.SetPositionAndRotation(new Vector3(300f, 90f, 350f), Quaternion.LookRotation(new Vector3(0.3f, -0.35f, 1f)));
		yield return new WaitForSeconds(0.5f);
		Save(cam, rt, folder, "68_gombe_fleuve_congo");
		// Kinshasa houses with sloped tin and tile roofs (south of Gombe)
		cam.transform.SetPositionAndRotation(new Vector3(-300f, 70f, -1500f), Quaternion.LookRotation(new Vector3(0.6f, -0.55f, 1f)));
		bp.player.Teleport(new Vector3(-150f, 1f, -1300f), 0f);
		yield return new WaitForSeconds(5f);
		cam.transform.SetPositionAndRotation(new Vector3(-300f, 70f, -1500f), Quaternion.LookRotation(new Vector3(0.6f, -0.55f, 1f)));
		Save(cam, rt, folder, "69_gombe_houses_roofs");
		// At eye level in a neighborhood street: walled yards, gates, electric poles
		GombeLife lifeN = FindObjectOfType<GombeLife>();
		if (lifeN != null)
		{
			Vector3 want = new Vector3(-150f, 0, -1300f);
			int bestPath = 0;
			float bestD = float.MaxValue;
			for (int k = 0; k < lifeN.walkStart.Length; k++)
			{
				float dd = (lifeN.walkPoints[lifeN.walkStart[k]] - want).sqrMagnitude;
				if (dd < bestD && lifeN.walkLength[k] > 12) { bestD = dd; bestPath = k; }
			}
			Vector3 p0 = lifeN.walkPoints[lifeN.walkStart[bestPath]], p1 = lifeN.walkPoints[lifeN.walkStart[bestPath] + 8];
			cam.transform.SetPositionAndRotation(p0 + Vector3.up * 1.7f, Quaternion.LookRotation((p1 - p0).normalized + Vector3.down * 0.03f));
			yield return new WaitForSeconds(2f);
			Save(cam, rt, folder, "70_gombe_neighborhood_street");
		}
		// Close looks at the new details: walled yards with gates, and shop fronts
		yield return LookAt(cam, rt, folder, "Yard Marker", "71_gombe_walled_yards", new Vector3(0f, 3.5f, 0f));
		yield return LookAt(cam, rt, folder, "Shop Marker", "72_gombe_shop_fronts", new Vector3(0f, 2f, 0f));
		// The Grand Marché de Kinshasa (its real outline from the map)
		bp.player.Teleport(new Vector3(711f, 1f, -800f), 0f);
		yield return new WaitForSeconds(6f);
		cam.transform.SetPositionAndRotation(new Vector3(711f, 38f, -830f), Quaternion.LookRotation(new Vector3(0f, -0.45f, 1f)));
		yield return new WaitForSeconds(0.5f);
		Save(cam, rt, folder, "73_grand_marche");
		bp.cameraOverride = false;

		// The game: a job with the arrow, the yellow light, the mini-map, the street name and the money
		GombeGame gg = FindObjectOfType<GombeGame>();
		if (gg != null)
		{
			Canvas canvas = GameObject.Find("Canvas").GetComponent<Canvas>();
			canvas.renderMode = RenderMode.ScreenSpaceCamera;
			canvas.worldCamera = cam;
			canvas.planeDistance = 1;
			bp.cameraOverride = false;
			if (!bp.InCar) { bp.player.Teleport(bp.car.transform.position - bp.car.transform.right * 2.4f, bp.car.transform.eulerAngles.y); yield return null; bp.ToggleCar(); }
			gg.StartJob(bp.car.transform.position);
			bp.car.testThrottle = 0.6f;
			yield return new WaitForSeconds(2.5f);
			bp.car.testThrottle = 0f;
			bp.car.testBrake = true;
			yield return new WaitForSeconds(0.6f);
			Save(cam, rt, folder, "74_gombe_job_hud");
			int before = gg.Money;
			string street = gg.Street;
			bp.car.testBrake = false;
			bp.ToggleCar();
			yield return null;
			gg.TestArrive();
			yield return new WaitForSeconds(0.4f);
			bool picked = gg.Stage == 2;
			gg.TestArrive();
			yield return new WaitForSeconds(0.4f);
			Debug.Log("TOSAKANA-GOMBE-GAME street \"" + street + "\", places " + gg.placeNames.Length + ", picked up " + picked + ", jobs done " + gg.JobsDone + ", money " + before + " -> " + gg.Money);

			// The police: knock someone down -> stars -> police cars come -> stopped next to them = BUSTED
			GombeLife lifeP = FindObjectOfType<GombeLife>();
			GombePolice gp = FindObjectOfType<GombePolice>();
			bp.player.Teleport(bp.car.transform.position - bp.car.transform.right * 2.4f, bp.car.transform.eulerAngles.y);
			yield return null;
			bp.ToggleCar();
			bp.car.testBrake = true;
			lifeP.TestHit();
			lifeP.TestHit();
			int starsNow = gp.Stars;
			float far = lifeP.NearestPolice(bp.car.transform.position);
			float waitP = Time.time + 25f;
			bool shot = false;
			while (gp.Stars > 0 && Time.time < waitP)
			{
				if (!shot && lifeP.NearestPolice(bp.car.transform.position) < 30f)
				{
					shot = true;
					Save(cam, rt, folder, "75_gombe_police_chase");
				}
				yield return null;
			}
			Debug.Log("TOSAKANA-GOMBE-POLICE knocked down " + lifeP.KnockedDown + ", stars " + starsNow + ", police cars " + (lifeP.PoliceCount) + ", first at " + far.ToString("0") + " m, busted " + gp.Busts + ", money " + gg.Money);
			if (!shot) Save(cam, rt, folder, "75_gombe_police_chase");
			// A street fight: punch the person in front of you, they fight back or run
			GombeFight gf = FindObjectOfType<GombeFight>();
			if (bp.InCar) bp.ToggleCar();
			yield return null;
			GameObject target = null;
			float tBest = float.MaxValue;
			foreach (GameObject go in FindObjectsOfType<GameObject>())
				if (go.name == "Gombe Person" && go.transform.up.y > 0.9f)
				{
					float dd = (go.transform.position - bp.player.transform.position).sqrMagnitude;
					if (dd < tBest) { tBest = dd; target = go; }
				}
			int hitsBefore = gf.Hits;
			bool fightShot = false;
			if (target != null)
			{
				float until = Time.time + 6f;
				while (Time.time < until && target != null && target.transform.up.y > 0.9f)
				{
					Vector3 tp = target.transform.position;
					Vector3 face = tp - bp.player.transform.position; face.y = 0;
					bp.player.Teleport(tp - face.normalized * 1.3f + Vector3.up * 0.1f, Quaternion.LookRotation(face).eulerAngles.y);
					bp.rig.SetYaw(Quaternion.LookRotation(face).eulerAngles.y + 40f);
					bp.rig.SetPitch(6f);
					gf.testPunch = true;
					yield return new WaitForSeconds(0.35f);
					if (!fightShot && gf.Hits - hitsBefore >= 2) { fightShot = true; Save(cam, rt, folder, "76_gombe_street_fight"); }
				}
			}
			Debug.Log("TOSAKANA-GOMBE-FIGHT hits " + (gf.Hits - hitsBefore) + ", fighting you " + lifeP.Fighting + ", running away " + lifeP.Fleeing + ", knocked down " + lifeP.KnockedDown + ", your health " + gf.Health + ", stars " + gp.Stars);
			gp.ResetWanted();
			lifeP.CalmEveryone();

			// Steal a car from the traffic
			if (bp.InCar) bp.ToggleCar();
			yield return null;
			GameObject cityCar = null;
			float cBest = float.MaxValue;
			foreach (GameObject go in FindObjectsOfType<GameObject>())
				if (go.name == "Gombe Car")
				{
					float dd = (go.transform.position - bp.player.transform.position).sqrMagnitude;
					if (dd < cBest) { cBest = dd; cityCar = go; }
				}
			bool stole = false;
			if (cityCar != null)
			{
				bp.player.Teleport(cityCar.transform.position - cityCar.transform.right * 2.5f + Vector3.up * 0.3f, cityCar.transform.eulerAngles.y);
				bp.ToggleCar();
				stole = bp.InCar && bp.car.gameObject == cityCar;
				bp.rig.SetYaw(cityCar.transform.eulerAngles.y + 200f);
				bp.rig.SetPitch(10f);
				yield return new WaitForSeconds(0.6f);
				Save(cam, rt, folder, "77_gombe_stole_car");
				// the police come: stay stopped, they should catch you
				bp.car.testBrake = true;
				float waitB = Time.time + 30f;
				int bustsBefore = gp.Busts;
				while (gp.Stars > 0 && Time.time < waitB) yield return null;
				Debug.Log("TOSAKANA-GOMBE-CARJACK stole " + stole + ", cars stolen " + lifeP.CarsStolen + ", driver fights " + lifeP.Fighting + " / runs " + lifeP.Fleeing + ", busted " + (gp.Busts - bustsBefore) + " (stars now " + gp.Stars + ")");
			}
			gp.ResetWanted();
			lifeP.CalmEveryone();

			// The story: Chapter 1, mission 1
			GombeStory story = FindObjectOfType<GombeStory>();
			if (story != null)
			{
				if (bp.InCar) bp.ToggleCar();
				for (int mission = 0; mission < GombeStory.Titles.Length; mission++)
				{
				int moneyBeforeStory = gg.Money;
				story.Begin(mission);
				string log = "";
				bool talkShot = mission > 0, beatShot = mission > 0, chaseShot = false;
				for (int guard = 0; guard < 40 && story.Running; guard++)
				{
					GombeStory.Kind k = story.CurrentKind;
					log += k + " ";
					if (k == GombeStory.Kind.Chase && !chaseShot)
					{
						chaseShot = true;
						if (!bp.InCar) { bp.player.Teleport(bp.car.transform.position - bp.car.transform.right * 2.4f, bp.car.transform.eulerAngles.y); bp.ToggleCar(); }
						Transform rc = GameObject.Find("Bozi's Car").transform;
						yield return new WaitForSeconds(1.5f);
						bp.car.Teleport(rc.position - rc.forward * 16f + Vector3.up * 0.3f, rc.eulerAngles.y);
						bp.rig.SetYaw(rc.eulerAngles.y);
						bp.rig.SetPitch(8f);
						WorldStreamer ws = FindObjectOfType<WorldStreamer>();
						float wWait = Time.realtimeSinceStartup + 40f;
						yield return new WaitForSeconds(0.6f);
						while (ws != null && !ws.Settled && Time.realtimeSinceStartup < wWait) yield return null;
						yield return new WaitForSeconds(0.5f);
						bp.car.Teleport(rc.position - rc.forward * 16f + Vector3.up * 0.3f, rc.eulerAngles.y);
						yield return new WaitForSeconds(0.3f);
						Save(cam, rt, folder, "80_story_chase_bozi");
					}
					if (k == GombeStory.Kind.Talk && !talkShot) { yield return new WaitForSeconds(0.5f); talkShot = true; Save(cam, rt, folder, "78_story_cutscene"); }
					if (k == GombeStory.Kind.Beat && !beatShot)
					{
						yield return new WaitForSeconds(1.5f);
						beatShot = true;
						cam.transform.SetPositionAndRotation(bp.player.transform.position - bp.player.transform.forward * 5f + Vector3.up * 2.5f, Quaternion.LookRotation(bp.player.transform.forward + Vector3.down * 0.15f));
						bp.cameraOverride = true;
						yield return null;
						Save(cam, rt, folder, "79_story_bozi_boys");
						bp.cameraOverride = false;
					}
					story.TestSkipStep();
					yield return new WaitForSeconds(0.6f);
				}
				Debug.Log("TOSAKANA-GOMBE-STORY mission " + (mission + 1) + " steps: " + log + "| missions done " + story.MissionsDone + ", money " + moneyBeforeStory + " -> " + gg.Money + ", fails " + story.Fails);
				}
			}

			gg.SaveGame();
			int m1 = gg.Money;
			gg.AddMoney(999);
			bool loaded = gg.LoadGame();
			Debug.Log("TOSAKANA-GOMBE-SAVE loaded " + loaded + ", money back to " + gg.Money + " (saved " + m1 + ")");
			GombeGame.DeleteSave();
			canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		}

		// At night
		dn.SetHour(21f);
		yield return new WaitForSeconds(0.5f);
		Save(cam, rt, folder, "65_gombe_night");
		Finished = true;
	}

	// Look at a marked shop or yard near you (markers are made by the city builder)
	IEnumerator LookAt(Camera cam, RenderTexture rt, string folder, string marker, string picture, Vector3 offset)
	{
		Vector3 player = FindObjectOfType<BenchmarkPlay>().player.transform.position;
		Transform best = null;
		float bestD = float.MaxValue;
		foreach (Transform t in FindObjectsOfType<Transform>())
		{
			if (t.name != marker) continue;
			float d = (t.position - player).sqrMagnitude;
			if (d < bestD) { bestD = d; best = t; }
		}
		if (best == null) { Debug.Log("TOSAKANA-GOMBE-SNAPSHOT no " + marker + " loaded"); yield break; }
		// stand at the marker (across the street), a little up, looking at the place
		cam.transform.SetPositionAndRotation(best.position + Vector3.up * offset.y, Quaternion.LookRotation(best.forward + Vector3.down * 0.18f));
		yield return new WaitForSeconds(0.5f);
		Save(cam, rt, folder, picture);
	}

	static void Save(Camera cam, RenderTexture rt, string folder, string name)
	{
		cam.targetTexture = rt;
		cam.Render();
		RenderTexture.active = rt;
		Texture2D tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
		tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
		tex.Apply();
		RenderTexture.active = null;
		cam.targetTexture = null;
		File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
		Debug.Log("TOSAKANA-SNAPSHOT " + name);
	}
}
