using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Keeps the player near the scene origin so positions stay precise anywhere in the 165 km wide province.
// When the player gets farther than `threshold` from the origin, everything in the loaded scenes moves back by the
// same amount (whole kilometers), and listeners (IOriginShift) move the positions they keep in arrays.
// WorldOffset = how far the scene has been moved: real world position = scene position + WorldOffset.
// (Version 18: the whole urban core lies within 16 km of Gombe, where floats are still precise to about 2 mm, so the
// threshold is 12 km; the hand-built Gombe systems are only shifted back when you return.)
public interface IOriginShift { void OnOriginShift(Vector3 delta); }

public class FloatingOrigin : MonoBehaviour
{
	public static FloatingOrigin Instance { get; private set; }
	public static Vector3 WorldOffset { get; private set; }
	public static readonly List<IOriginShift> Listeners = new List<IOriginShift>();
	public float threshold = 12000f;
	public int Shifts { get; private set; }
	static readonly int OriginId = Shader.PropertyToID("_TosakanaOrigin");

	void Awake() { Instance = this; WorldOffset = Vector3.zero; Shader.SetGlobalVector(OriginId, Vector3.zero); }
	void OnDestroy() { if (Instance == this) { Instance = null; WorldOffset = Vector3.zero; Shader.SetGlobalVector(OriginId, Vector3.zero); } }

	public static Vector3 Focus()
	{
		BenchmarkPlay play = BenchmarkPlay.Instance;
		if (play != null) return play.InCar ? play.car.transform.position : play.player.transform.position;
		return Camera.main != null ? Camera.main.transform.position : Vector3.zero;
	}

	// The traffic and people (GombeLife) need lanes near you: where there are none, they would all be "too far from you"
	// and re-placed every frame (measured: a big cost). They sleep there and wake up when lanes are near again.
	// (V18 kept them to the Gombe box and asleep while the origin was moved; V20p gives every streamed tile lanes and
	// GombeLife moves its lanes with the origin, so they now live in every commune.)
	GombeLife life; float lifeTimer;
	public bool GombeAwake { get; private set; } = true;
	void UpdateGombeLife()
	{
		if (life == null) life = FindObjectOfType<GombeLife>();
		if (life == null) return;
		bool lanes = life.LanesNear(Focus(), 400f);
		GombeAwake = lanes || !PerfFlags.On("gombesleep");
		if (life.enabled != GombeAwake) life.enabled = GombeAwake;
	}

	void LateUpdate()
	{
		lifeTimer -= Time.unscaledDeltaTime;
		if (lifeTimer <= 0f) { lifeTimer = 0.5f; UpdateGombeLife(); }
		Vector3 f = Focus();
		f.y = 0;
		// back near Gombe: return exactly to the real origin (the hand-built Gombe systems keep their routes in it)
		if (WorldOffset != Vector3.zero && (f + WorldOffset).magnitude < threshold * 0.66f) { Shift(WorldOffset); return; }
		if (f.magnitude < threshold) return;
		// move by whole kilometers, so the numbers stay round
		Vector3 delta = new Vector3(-Mathf.Round(f.x / 1000f) * 1000f, 0, -Mathf.Round(f.z / 1000f) * 1000f);
		Shift(delta);
	}

	public void Shift(Vector3 delta)
	{
		for (int s = 0; s < SceneManager.sceneCount; s++)
		{
			Scene sc = SceneManager.GetSceneAt(s);
			if (!sc.isLoaded) continue;
			foreach (GameObject g in sc.GetRootGameObjects()) g.transform.position += delta;
		}
		foreach (Rigidbody rb in FindObjectsOfType<Rigidbody>()) rb.position = rb.transform.position;
		Physics.SyncTransforms();
		WorldOffset -= delta;
		Shader.SetGlobalVector(OriginId, WorldOffset);
		foreach (IOriginShift l in Listeners.ToArray()) l.OnOriginShift(delta);
		Shifts++;
		UpdateGombeLife();
		Debug.Log("TOSAKANA-WORLD origin moved by " + delta + ", world offset now " + WorldOffset);
	}
}
