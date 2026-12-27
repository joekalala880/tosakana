using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

// Version 19c, for the tests: catches every frame longer than 0.25 s and says where the time went. Unity gives a frame's timings a few
// frames later, so the old report (which read them at once) showed a normal earlier frame, not the frozen one. This waits 8 frames and
// takes the longest of the last 12. "present" = waiting for the screen (macOS hands out the next picture; it gives up after 1 s).
// The clock time is logged too, so scripts/freeze_log.sh can read what macOS did in that second.
public class FreezeWatch : MonoBehaviour
{
	public static int Count { get; private set; }
	static FreezeWatch instance;
	readonly FrameTiming[] ft = new FrameTiming[12];
	float last; int lookIn = -1, gc, gcAt; string when, state; float length;


	public static void Begin() { if (instance == null) instance = new GameObject("Freeze Watch").AddComponent<FreezeWatch>(); }

	void OnEnable() { last = Time.realtimeSinceStartup; gc = GC.CollectionCount(0); }
	void OnApplicationFocus(bool on) { Debug.Log("TOSAKANA-FREEZE window " + (on ? "in front" : "NOT in front") + " at " + Clock()); }
	static string Clock() { return DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture); }

	void Update()
	{
		FrameTimingManager.CaptureFrameTimings();
		float now = Time.realtimeSinceStartup, dt = now - last; last = now;
		int g = GC.CollectionCount(0);
		if (dt > 0.25f && Time.frameCount > 5 && lookIn < 0)
		{
			Count++; length = dt; when = Clock(); lookIn = 8;
			state = string.Format(CultureInfo.InvariantCulture, "GC {0}, focus {1}, memory {2} MB", g - gc, Application.isFocused, UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() >> 20);
		}
		gc = g;
		if (lookIn < 0 || --lookIn > 0) return;
		lookIn = -1;
		uint n = FrameTimingManager.GetLatestTimings((uint)ft.Length, ft);
		int worst = -1;
		for (int i = 0; i < n; i++) if (worst < 0 || ft[i].cpuFrameTime > ft[worst].cpuFrameTime) worst = i;
		if (worst < 0) { Debug.Log(string.Format(CultureInfo.InvariantCulture, "TOSAKANA-FREEZE {0:0} ms, ended {1}; no timings; {2}", length * 1000f, when, state)); return; }
		FrameTiming f = ft[worst];
		string cause = f.cpuFrameTime < length * 500f ? "not in these frames" : f.cpuMainThreadPresentWaitTime > length * 600f ? "WAITING FOR THE SCREEN" : f.cpuRenderThreadFrameTime > length * 600f ? "render thread" : f.gpuFrameTime > length * 600f ? "graphics chip" : f.cpuMainThreadFrameTime > length * 600f ? "GAME WORK on the main thread" : "mixed";
		Debug.Log(string.Format(CultureInfo.InvariantCulture, "TOSAKANA-FREEZE {0:0} ms, ended {1}; cause: {2}; that frame: whole {3:0}, main {4:0}, present {5:0}, render {6:0}, gpu {7:0} ms; {8}",
			length * 1000f, when, cause, f.cpuFrameTime, f.cpuMainThreadFrameTime, f.cpuMainThreadPresentWaitTime, f.cpuRenderThreadFrameTime, f.gpuFrameTime, state));
	}
}
