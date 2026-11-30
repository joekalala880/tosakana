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
		dn.SetHour(10.5f);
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
		bp.rig.enabled = false;
		Transform p = bp.player.transform;
		cam.transform.SetPositionAndRotation(p.position + p.forward * 3.2f + Vector3.up * 1.5f, Quaternion.LookRotation(-p.forward + Vector3.down * 0.12f));
		yield return null;
		Save(cam, rt, folder, "61_gombe_character");
		bp.rig.enabled = true;

		// From the sky
		bp.aerial = true;
		yield return null;
		yield return null;
		Save(cam, rt, folder, "62_gombe_aerial");
		bp.aerial = false;
		bp.rig.enabled = false;
		cam.transform.SetPositionAndRotation(new Vector3(-520f, 520f, -620f), Quaternion.LookRotation(new Vector3(520f, -470f, 620f)));
		yield return null;
		Save(cam, rt, folder, "63_gombe_aerial_wide");
		bp.rig.enabled = true;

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

		// At night
		dn.SetHour(21f);
		yield return new WaitForSeconds(0.5f);
		Save(cam, rt, folder, "65_gombe_night");
		Finished = true;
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
