using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

// The credits page: every required name is there, all of it fits, it stops the game and gives it back. "" = all fine.
// With TOSAKANA_OUT set it also saves a picture of the page.
public static class CreditsChecks
{
	public static string Run()
	{
		StringBuilder bad = new StringBuilder();
		Time.timeScale = 1f; CreditsPanel.Show(); CreditsPanel p = CreditsPanel.Instance;
		if (!p.IsOpen || Time.timeScale != 0f) bad.AppendLine("open: the game must stop");
		string all = ""; foreach (Text t in p.GetComponentsInChildren<Text>()) all += t.text + "\n";
		foreach (string need in new[] { "© OpenStreetMap contributors", "ODbL", "© DLR e.V. 2010-2014", "Airbus Defence and Space GmbH", "© ESA WorldCover project 2021", "CC BY 4.0", "Quaternius", "Poly Haven", "Epic Games", "Switchboard Studios", "Melange Studio" })
			if (!all.Contains(need)) bad.AppendLine("missing: " + need);
		if (p.LowestLine < -300f) bad.AppendLine("the text is too long for the page: " + p.LowestLine);

		string dir = System.Environment.GetEnvironmentVariable("TOSAKANA_OUT");
		if (!string.IsNullOrEmpty(dir))
		{
			Camera cam = new GameObject("credits camera").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.gray;
			RenderTexture rt = new RenderTexture(1920, 1080, 24); cam.targetTexture = rt;
			Canvas c = p.GetComponentInChildren<Canvas>(); c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = 1f;
			Canvas.ForceUpdateCanvases(); cam.Render();
			RenderTexture.active = rt; Texture2D t = new Texture2D(1920, 1080, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); t.Apply(); RenderTexture.active = null;
			Directory.CreateDirectory(dir); File.WriteAllBytes(Path.Combine(dir, "credits.png"), t.EncodeToPNG());
			cam.targetTexture = null; Object.Destroy(cam.gameObject); Object.Destroy(t); Object.Destroy(rt);
		}
		p.Close();
		if (p.IsOpen || Time.timeScale != 1f) bad.AppendLine("close: the game must go on");
		Object.Destroy(p.gameObject);
		return bad.ToString();
	}
}
