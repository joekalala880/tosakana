using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Run with: -runTests -testPlatform PlayMode -testFilter TosakanaMetaHumanPlay
// (set TOSAKANA_FRAMES to a folder to keep the film's frames)
[Explicit("Films the MetaHumans in Gombe and measures speed; run on purpose")]
public class TosakanaMetaHumanPlay
{
	[UnityTest, Timeout(1500000)]
	public IEnumerator FilmMetaHumans()
	{
		SceneManager.LoadScene("Gombe");
		yield return null;
		Type taker = Type.GetType("MetaHumanPlayTaker, Assembly-CSharp");
		Component c = new GameObject("MetaHuman Film").AddComponent(taker);
		var finished = taker.GetProperty("Finished");
		float timeout = Time.realtimeSinceStartup + 1400;
		while (!(bool)finished.GetValue(c) && Time.realtimeSinceStartup < timeout)
			yield return null;
		Assert.IsTrue((bool)finished.GetValue(c));
	}
}
