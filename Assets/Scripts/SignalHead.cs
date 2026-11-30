using UnityEngine;

// One traffic light (red, amber, green). It lives in a city tile and asks TrafficSignals which color to show.
public class SignalHead : MonoBehaviour
{
	public int signal, group;
	public Renderer red, amber, green;
	public Material redOn, amberOn, greenOn, off;
	int shown = -1;

	void Update()
	{
		TrafficSignals ts = TrafficSignals.Instance;
		if (ts == null || ts.centers == null || signal >= ts.centers.Length) return;
		int s = ts.State(signal, group);
		if (s == shown) return;
		shown = s;
		red.sharedMaterial = s == 2 ? redOn : off;
		amber.sharedMaterial = s == 1 ? amberOn : off;
		green.sharedMaterial = s == 0 ? greenOn : off;
	}
}
