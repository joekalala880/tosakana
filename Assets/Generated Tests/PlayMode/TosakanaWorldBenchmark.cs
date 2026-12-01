using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Run with: -runTests -testPlatform PlayMode -testFilter TosakanaWorldBenchmark
// The streamed Kinshasa world: frame accuracy (C# vs pipeline), a 120 km/h drive with no holes, pictures.
public class TosakanaWorldBenchmark
{
	[UnityTest, Timeout(1500000)]
	public IEnumerator DriveThroughKinshasa()
	{
		SceneManager.LoadScene("Gombe");
		yield return null;
		Type taker = Type.GetType("WorldBenchmarkTaker, Assembly-CSharp");
		Component c = new GameObject("World Benchmark").AddComponent(taker);
		float timeout = Time.realtimeSinceStartup + 1400;
		while (!(bool)taker.GetProperty("Finished").GetValue(c) && Time.realtimeSinceStartup < timeout) yield return null;
		Assert.IsTrue((bool)taker.GetProperty("Finished").GetValue(c), "the benchmark did not finish");
		double err = (double)taker.GetProperty("FrameError").GetValue(c);
		Assert.That(err, Is.GreaterThanOrEqualTo(0).And.LessThan(0.01), "C# world frame differs from the pipeline by " + err + " m");
		Assert.That((int)taker.GetProperty("Holes").GetValue(c), Is.LessThan(30), "too many frames with no ground loaded under you");
	}
}
