// Version 18: switches for controlled performance comparisons in the SAME build.
//   -perfLegacy        every optimization below off (the "before" of a before/after test)
//   -perfOff <names>   only some off, comma separated (e.g. -perfOff gombesleep,pool)
public static class PerfFlags
{
	static string[] args;
	static bool Has(string a) { if (args == null) args = System.Environment.GetCommandLineArgs(); return System.Array.IndexOf(args, a) >= 0; }
	static string Value(string a) { if (args == null) args = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(args, a); return i >= 0 && i + 1 < args.Length ? args[i + 1] : ""; }
	public static bool On(string name) { return !Has("-perfLegacy") && System.Array.IndexOf(Value("-perfOff").Split(','), name) < 0; }
	public static string Describe() { return Has("-perfLegacy") ? "legacy (optimizations off)" : Value("-perfOff") == "" ? "all optimizations on" : "off: " + Value("-perfOff"); }
}
