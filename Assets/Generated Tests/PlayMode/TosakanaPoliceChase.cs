using System;
using System.Collections;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Loads the Main scene in Play mode and runs PoliceChaseRunner (in the game's own assembly),
// then fails if any of its checks failed. Run from the command line with -runTests -testPlatform PlayMode.
[Explicit("120 police chases, about 5 minutes; run on purpose with -testFilter TosakanaPoliceChase")]
public class TosakanaPoliceChase
{
	[UnityTest, Timeout(1000000)]
	public IEnumerator AnOfficerAlwaysComes()
	{
		var log = new StringBuilder();
		string done = null;
		Application.LogCallback listen = (message, stack, type) =>
		{
			if (message.StartsWith("TOSAKANA-CHASE")) log.AppendLine(message);
			if (message.StartsWith("TOSAKANA-CHASE DONE")) done = message;
		};
		Application.logMessageReceived += listen;

		SceneManager.LoadScene("Main");
		yield return null;
		yield return null;

		Type runner = Type.GetType("PoliceChaseRunner, Assembly-CSharp");
		new GameObject("PoliceChaseRunner").AddComponent(runner);

		float timeout = Time.realtimeSinceStartup + 1500;
		while (done == null && Time.realtimeSinceStartup < timeout)
			yield return null;

		Application.logMessageReceived -= listen;
		Debug.Log("TOSAKANA-CHASE-RESULTS\n" + log);
		Assert.IsNotNull(done, "Runner did not finish");
		StringAssert.Contains("ALL CAME", done);
	}
}
