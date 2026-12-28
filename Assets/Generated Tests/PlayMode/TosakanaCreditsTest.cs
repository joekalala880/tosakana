using System;
using NUnit.Framework;

// Runs CreditsChecks (in the game's own assembly)
public class TosakanaCreditsTest
{
	[Test] public void TheCreditsAreComplete()
	{
		Type t = Type.GetType("CreditsChecks, Assembly-CSharp");
		Assert.IsNotNull(t, "CreditsChecks not found");
		string bad = (string)t.GetMethod("Run").Invoke(null, null);
		Assert.IsTrue(bad.Length == 0, bad);
	}
}
