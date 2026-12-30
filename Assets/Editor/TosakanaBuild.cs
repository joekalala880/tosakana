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
		// V20: the build says which version it is (its folder: ~/Tosakana_Builds/V19d/Tosakana.app -> "V19d"), shown on screen, so a
		// player can always tell which build they are playing (V19c still showed "Version 17 benchmark" from an old saved scene)
		string ver = System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path)));
		if (string.IsNullOrEmpty(ver) || ver == "Mac") ver = "dev";
		PlayerSettings.bundleVersion = ver + " (" + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ")";
		PlayerSettings.enableFrameTimingStats = true;   // CPU / GPU time per frame for the benchmarks (FrameTimingManager)
		BuildReport r = BuildPipeline.BuildPlayer(o);
		Debug.Log("TOSAKANA-BUILD " + r.summary.result + ", " + scenes.Count + " scenes, " + (r.summary.totalSize / (1024 * 1024)) + " MB, " + r.summary.totalTime + " -> " + path);
	}

	// V20 step 10: the same game for 64-bit Windows (Direct3D 11, Mono), built on this Mac.
	// Batch: -executeMethod TosakanaBuild.BuildWindows  (TOSAKANA_BUILD = the .exe path; its folder holds the rest)
	[MenuItem("Tools/Tosakana/Build for Windows (Gombe)")]
	public static void BuildWindows()
	{
		List<string> scenes = new List<string> { "Assets/Scenes/Gombe.unity" };
		foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
			if (s.enabled && !scenes.Contains(s.path)) scenes.Add(s.path);
		string path = System.Environment.GetEnvironmentVariable("TOSAKANA_BUILD");
		if (string.IsNullOrEmpty(path)) path = "Builds/Windows/Tosakana.exe";
		string ver = System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path)));
		if (string.IsNullOrEmpty(ver) || ver == "Windows") ver = "dev";
		PlayerSettings.bundleVersion = ver + " (" + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ")";
		PlayerSettings.enableFrameTimingStats = true;
		PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, true);
		BuildPlayerOptions o = new BuildPlayerOptions { scenes = scenes.ToArray(), locationPathName = path, target = BuildTarget.StandaloneWindows64,
			targetGroup = BuildTargetGroup.Standalone, options = BuildOptions.None };
		BuildReport r = BuildPipeline.BuildPlayer(o);
		Debug.Log("TOSAKANA-BUILD Windows " + r.summary.result + ", " + scenes.Count + " scenes, " + (r.summary.totalSize / (1024 * 1024)) + " MB, " + r.summary.totalErrors + " errors, " + r.summary.totalTime + " -> " + path);
	}
}
