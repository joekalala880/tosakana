using System.Collections.Generic;
using System.Globalization;
using System.Text;

// A small JSON reader for the OpenStreetMap data (objects become Dictionary, arrays become List).
public static class MiniJson
{
	public static object Parse(string json)
	{
		int i = 0;
		return Value(json, ref i);
	}

	static void Skip(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

	static object Value(string s, ref int i)
	{
		Skip(s, ref i);
		char c = s[i];
		if (c == '{') return Obj(s, ref i);
		if (c == '[') return Arr(s, ref i);
		if (c == '"') return Str(s, ref i);
		if (c == 't') { i += 4; return true; }
		if (c == 'f') { i += 5; return false; }
		if (c == 'n') { i += 4; return null; }
		return Num(s, ref i);
	}

	static Dictionary<string, object> Obj(string s, ref int i)
	{
		var d = new Dictionary<string, object>();
		i++;
		while (true)
		{
			Skip(s, ref i);
			if (s[i] == '}') { i++; return d; }
			string key = Str(s, ref i);
			Skip(s, ref i);
			i++;   // :
			d[key] = Value(s, ref i);
			Skip(s, ref i);
			if (s[i] == ',') i++;
		}
	}

	static List<object> Arr(string s, ref int i)
	{
		var l = new List<object>();
		i++;
		while (true)
		{
			Skip(s, ref i);
			if (s[i] == ']') { i++; return l; }
			l.Add(Value(s, ref i));
			Skip(s, ref i);
			if (s[i] == ',') i++;
		}
	}

	static string Str(string s, ref int i)
	{
		var sb = new StringBuilder();
		i++;
		while (s[i] != '"')
		{
			if (s[i] == '\\')
			{
				i++;
				char e = s[i];
				if (e == 'u') { sb.Append((char)int.Parse(s.Substring(i + 1, 4), NumberStyles.HexNumber)); i += 4; }
				else if (e == 'n') sb.Append('\n');
				else if (e == 't') sb.Append('\t');
				else sb.Append(e);
			}
			else sb.Append(s[i]);
			i++;
		}
		i++;
		return sb.ToString();
	}

	static double Num(string s, ref int i)
	{
		int start = i;
		while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
		return double.Parse(s.Substring(start, i - start), CultureInfo.InvariantCulture);
	}
}
