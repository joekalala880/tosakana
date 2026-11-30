using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Run with: -runTests -testPlatform PlayMode -testFilter TosakanaGombeSnapshot
[Explicit("Saves preview pictures of the Gombe benchmark; run on purpose")]
public class TosakanaGombeSnapshot
{
	[UnityTest, Timeout(1000000)]
	public IEnumerator TakeGombePictures()
	{
		SceneManager.LoadScene("Gombe");
		yield return null;
		Type taker = Type.GetType("GombeSnapshotTaker, Assembly-CSharp");
		Component c = new GameObject("Gombe Snapshot").AddComponent(taker);
		var finished = taker.GetProperty("Finished");
		float timeout = Time.realtimeSinceStartup + 900;
		while (!(bool)finished.GetValue(c) && Time.realtimeSinceStartup < timeout)
			yield return null;
		Assert.IsTrue((bool)finished.GetValue(c));
	}
}
