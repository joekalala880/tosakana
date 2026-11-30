using UnityEngine;

// Version 17: traffic lights at the big crossroads. Two groups take turns: the cars going along the main road,
// then the cars crossing it (green 20 s, amber 3 s). Cars of the city stop at the line when their light is red.
public class TrafficSignals : MonoBehaviour
{
	public static TrafficSignals Instance { get; private set; }
	public Vector3[] centers;
	public float[] radius;
	public Vector3[] axis;            // the direction of the main road at the crossroad
	public const float Cycle = 46f;

	void Awake() { Instance = this; }

	// 0 = green, 1 = amber, 2 = red
	public int State(int signal, int group)
	{
		float t = Mathf.Repeat(Time.time + signal * 7.3f, Cycle);
		if (group == 1) t = Mathf.Repeat(t + Cycle / 2f, Cycle);
		return t < 20f ? 0 : t < 23f ? 1 : 2;
	}

	public int GroupOf(int signal, Vector3 travel) { return Mathf.Abs(Vector3.Dot(travel.normalized, axis[signal])) > 0.7f ? 0 : 1; }

	// How far to the stop line if a car going this way must stop (or -1)
	public float StopDistance(Vector3 pos, Vector3 fwd)
	{
		float best = -1f;
		Vector3 right = new Vector3(fwd.z, 0, -fwd.x);
		for (int i = 0; i < centers.Length; i++)
		{
			Vector3 d = centers[i] - pos;
			float ahead = Vector3.Dot(d, fwd);
			if (ahead < 0f || ahead > 45f || Mathf.Abs(Vector3.Dot(d, right)) > radius[i] + 3f) continue;
			float toLine = ahead - radius[i];
			if (toLine < 0.5f) continue;   // already in the crossroad: keep going
			int s = State(i, GroupOf(i, fwd));
			if (s == 2 || (s == 1 && toLine > 9f))
				if (best < 0f || toLine < best) best = toLine;
		}
		return best;
	}
}
