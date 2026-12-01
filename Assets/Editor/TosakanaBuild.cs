using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Version 17: builds the game for this Mac, starting in Gombe (for real speed tests: run it with -tosakanaFilm).
// Batch: -executeMethod TosakanaBuild.BuildMac  (TOSAKANA_BUILD = the .app path)
public static class TosakanaBuild
{
	[MenuItem("Tools/Tosakana/Build for Mac (Gombe)")]
	public static void BuildMac()
	{
		List<string> scenes = new List<string> { "Assets/Scenes/Gombe.unity" };
		foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
			if (s.enabled && !scenes.Contains(s.path)) scenes.Add(s.path);
		string path = System.Environment.GetEnvironmentVariable("TOSAKANA_BUILD");
		if (string.IsNullOrEmpty(path)) path = "Builds/Mac/Tosakana.app";
		BuildPlayerOptions o = new BuildPlayerOptions
		{
			scenes = scenes.ToArray(), locationPathName = path,
			target = BuildTarget.StandaloneOSX, options = System.Environment.GetEnvironmentVariable("TOSAKANA_DEV") == "1" ? BuildOptions.Development : BuildOptions.None,
		};
		PlayerSettings.enableFrameTimingStats = true;   // CPU / GPU time per frame for the benchmarks (FrameTimingManager)
		BuildReport r = BuildPipeline.BuildPlayer(o);
		Debug.Log("TOSAKANA-BUILD " + r.summary.result + ", " + scenes.Count + " scenes, " + (r.summary.totalSize / (1024 * 1024)) + " MB, " + r.summary.totalTime + " -> " + path);
	}
}
