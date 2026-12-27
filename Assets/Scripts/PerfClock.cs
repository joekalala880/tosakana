using System.Collections.Generic;
using System.Diagnostics;

// V20p: where the frame time goes. Systems add their milliseconds; the drive test reads and clears them every 30 s.
public static class PerfClock
{
	static readonly Dictionary<string, double> sums = new Dictionary<string, double>();
	static readonly Dictionary<string, double> peaks = new Dictionary<string, double>();
	public static Stopwatch Start() { return Stopwatch.StartNew(); }
	public static void Add(string name, Stopwatch w)
	{
		double ms = w.Elapsed.TotalMilliseconds, s, p;
		sums.TryGetValue(name, out s); sums[name] = s + ms;
		peaks.TryGetValue(name, out p); if (ms > p) peaks[name] = ms;
	}
	// "traffic 2.10 ms/frame (peak 6.0), world 0.80 (peak 12.3)" over these frames, then cleared
	public static string Report(int frames)
	{
		var b = new System.Text.StringBuilder();
		foreach (var kv in sums)
		{
			if (b.Length > 0) b.Append(", ");
			b.Append(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0} {1:0.00} ms/frame (peak {2:0.0})", kv.Key, kv.Value / System.Math.Max(1, frames), peaks[kv.Key]));
		}
		sums.Clear(); peaks.Clear();
		return b.ToString();
	}
}
