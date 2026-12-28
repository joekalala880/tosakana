using System;
using NUnit.Framework;

// Runs VoiceCastChecks (in the game's own assembly)
public class TosakanaVoiceCastTest
{
	[Test] public void EveryoneGetsTheRightVoice()
	{
		Type t = Type.GetType("VoiceCastChecks, Assembly-CSharp");
		Assert.IsNotNull(t, "VoiceCastChecks not found");
		string bad = (string)t.GetMethod("Run").Invoke(null, null);
		Assert.IsTrue(bad.Length == 0, bad);
	}
}
