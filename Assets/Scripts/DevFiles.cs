using System;
using System.IO;
using UnityEngine;

// V20: where the game writes its notes and reports (missing voice lines, the ad report).
// Never Downloads, Documents or Desktop: macOS asks the player for permission there and the game waits (V20p froze).
// The game's own data folder (on a Mac: ~/Library/Application Support/<company>/Tosakana), or TOSAKANA_OUT when a test sets it.
public static class DevFiles
{
	public static string Folder()
	{
		string f = Environment.GetEnvironmentVariable("TOSAKANA_OUT");
		if (string.IsNullOrEmpty(f)) f = Application.persistentDataPath;
		Directory.CreateDirectory(f);
		return f;
	}
}
