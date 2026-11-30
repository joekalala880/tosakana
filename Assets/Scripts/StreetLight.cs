using System.Collections.Generic;
using UnityEngine;

// A street lamp's real light. All of them register here, so the day and night can switch them
// even when they live in a city tile that was loaded later (world streaming).
[RequireComponent(typeof(Light))]
public class StreetLight : MonoBehaviour
{
	public static readonly List<Light> All = new List<Light>();
	public static bool On;
	Light l;

	void OnEnable()
	{
		l = GetComponent<Light>();
		l.enabled = On;
		All.Add(l);
	}

	void OnDisable() { All.Remove(l); }
}
