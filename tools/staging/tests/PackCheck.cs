using System.IO;
using UnityEditor;
using UnityEngine;
// Reads every tile of the pack with the game's runtime (Mono), compares it with the original file, and parses it with WorldTile.Read.
public static class PackCheck
{
	public static void Run()
	{
		string H = System.Environment.GetEnvironmentVariable("HOME");
		string src = H + "/Tosakana_Data/work/tiles/target4250", pak = H + "/Tosakana_Data/work/packs/target4250.pak";
		var sw = System.Diagnostics.Stopwatch.StartNew();
		var p = new TilePack(pak); int same = 0, parsed = 0, bad = 0; double worst = 0;
		foreach (string f in Directory.GetFiles(src, "t_*.bin"))
		{
			string[] s = Path.GetFileNameWithoutExtension(f).Split('_'); int ix = int.Parse(s[1]), iz = int.Parse(s[2]);
			var t = System.Diagnostics.Stopwatch.StartNew(); byte[] a = p.Read(ix, iz); worst = System.Math.Max(worst, t.Elapsed.TotalMilliseconds);
			byte[] b = File.ReadAllBytes(f);
			bool eq = a.Length == b.Length; for (int k = 0; eq && k < a.Length; k++) eq = a[k] == b[k];
			if (eq) same++; else bad++;
			var wt = WorldTile.Read(a); if (wt != null) parsed++;
		}
		Debug.Log($"PACKCHECK {p.Count} tiles in pack; {same} identical, {bad} different, {parsed} parsed by WorldTile.Read; slowest read {worst:0.00} ms; total {sw.Elapsed.TotalSeconds:0.0} s");
		EditorApplication.Exit(bad == 0 && same == p.Count ? 0 : 1);
	}
}
