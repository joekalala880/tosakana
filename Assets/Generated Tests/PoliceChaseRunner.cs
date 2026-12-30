using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// How long until an officer on foot is out when you are wanted and stand still (old city, scene Main)? Many places, first the old way, then the new.
// (One full test run in four had no officer within 40 s, 29 Dec 2026.) Test filter TosakanaPoliceChase; results start with TOSAKANA-CHASE.
public class PoliceChaseRunner : MonoBehaviour
{
	const int Places = 60; const float Limit = 40f;

	IEnumerator Start()
	{
		TosakanaGame game = FindObjectOfType<TosakanaGame>(); PoliceManager pm = PoliceManager.Instance; yield return null;
		if (StreetFights.Instance != null) StreetFights.Instance.enabled = false;
		game.StartGame(); yield return new WaitForSeconds(2f);
		PlayerCombat fists = game.player.GetComponent<PlayerCombat>(); Random.InitState(7); List<Vector3> spots = new List<Vector3>();
		for (int i = 0; i < Places; i++) spots.Add(i % 5 == 0 || Pedestrian.All.Count == 0 ? game.RespawnPoint : Pedestrian.All[Random.Range(0, Pedestrian.All.Count)].transform.position);
		Time.timeScale = 2f; string sum = "";
		foreach (bool old in new[] { true, false })
		{
			PoliceManager.TestOldChase = old; int late = 0; float total = 0f, longest = 0f;
			for (int i = 0; i < Places; i++)
			{
				pm.ResetWanted(); foreach (PoliceFoot c in PoliceFoot.All.ToArray()) Destroy(c.gameObject);
				yield return new WaitForSeconds(3f);
				pm.bustSeconds = 600f; fists.Heal(); game.player.Teleport(spots[i], 90f); pm.ReportCrime(2, "Chase test " + old + i); float t0 = Time.time, note = 1f; string trail = "";
				while (PoliceFoot.All.Count == 0 && Time.time - t0 < Limit) {
					fists.Heal(); yield return null; if (Time.time - t0 < note) continue; note += 2f;
					trail += "\n   " + (Time.time - t0).ToString("0") + " s: stars " + pm.Stars + (pm.Searching ? " searching" : "") + (game.InVehicle ? " IN VEHICLE" : "") + (game.IsPlaying ? "" : " NOT PLAYING") + " you " + game.player.transform.position.ToString("0");
					foreach (TrafficDriver d in pm.Police) if (d != null && d.Chasing) trail += " [" + Vector3.Distance(d.transform.position, game.player.transform.position).ToString("0") + " m, speed " + d.Car.Speed.ToString("0") + ", " + d.NoCloser.ToString("0") + " s, " + (d.OfficerOut ? "officer out, " : "") + "up " + d.transform.up.y.ToString("0.0") + " at " + d.transform.position.ToString("0") + "]";
				}
				float took = Time.time - t0; bool came = PoliceFoot.All.Count > 0; total += took; longest = Mathf.Max(longest, took);
				if (!came) late++; if (took < 25f) continue;
				Debug.Log("TOSAKANA-CHASE " + (old ? "old" : "new") + " place " + i + " " + spots[i].ToString("0") + ": " + (came ? "came after " + took.ToString("0") + " s" : "NOBODY in " + Limit + " s") + trail);
			}
			sum += (old ? "old: " : "; new: ") + late + " of " + Places + " without an officer in " + Limit + " s, average " + (total / Places).ToString("0.0") + " s, longest " + longest.ToString("0") + " s"; if (!old) sum += late == 0 ? " ALL CAME" : " SOME LATE";
		}
		Time.timeScale = 1f; PoliceManager.TestOldChase = false; pm.StopEverything(); Debug.Log("TOSAKANA-CHASE DONE " + sum);
	}
}
