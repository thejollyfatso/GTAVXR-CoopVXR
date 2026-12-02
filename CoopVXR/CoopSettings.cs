using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

public static class CoopSettings
{
	public static string Dir;

	public static string LogPath;

	private static readonly Dictionary<string, string> values = new Dictionary<string, string>();

	private const string Defaults = "; Co-op settings. Edit and restart the game to apply.\r\n[Settings]\r\n; your name, shown to the other player\r\nPlayerName=Player\r\n; the host's ZeroTier IP. Only the player who joins needs this.\r\nHostIP=\r\n; UDP port; must be the same on both PCs\r\nPort=4620\r\n; phone contacts (call Host or Join to start; call either again to leave; Teleport takes you to the other player)\r\nHostContactName=Host Co-op\r\nHostContactIndex=1\r\nJoinContactName=Join Co-op\r\nJoinContactIndex=2\r\nTeleportContactName=Co-op Teleport\r\nTeleportContactIndex=0\r\n; Co-op Pay: call it, pick an amount at the bottom of your contacts (a digit, then its zeros), call it again to send\r\nPayContactName=Co-op Pay\r\nPayContactIndex=3\r\n; slot of the top amount contact; the nine take this slot and the eight after it (higher = further down the list)\r\nPayAmountIndex=90\r\n; shared wanted level when the two of you are this close (metres)\r\nHeatRadius=20\r\n; traffic, pedestrians and cops are shared within this distance of the other player (metres)\r\nWorldRadius=150\r\n; most peds and vehicles sent to the other player at once\r\nMaxPeds=40\r\nMaxVehicles=30\r\n; write events to CoopVXR.log in this folder\r\nLog=true\r\n";

	private const string PayLines = "; Co-op Pay: call it, pick an amount at the bottom of your contacts (a digit, then its zeros), call it again to send\r\nPayContactName=Co-op Pay\r\nPayContactIndex=3\r\n; slot of the top amount contact; the nine take this slot and the eight after it (higher = further down the list)\r\nPayAmountIndex=90\r\n";

	private const string V0Additions = "\r\n; ----- added by v0 -----\r\nTeleportContactName=Co-op Teleport\r\nTeleportContactIndex=0\r\n; shared wanted level when the two of you are this close (metres)\r\nHeatRadius=20\r\n; traffic, pedestrians and cops are shared within this distance of the other player (metres)\r\nWorldRadius=150\r\n; most peds and vehicles sent to the other player at once\r\nMaxPeds=40\r\nMaxVehicles=30\r\n";

	public static bool LogOn
	{
		get
		{
			string text = Str("Log", "true").ToLowerInvariant();
			return text != "false" && text != "0";
		}
	}

	public static void Load()
	{
		try
		{
			Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "GTAVXR Mods");
			Directory.CreateDirectory(Dir);
			LogPath = Path.Combine(Dir, "CoopVXR.log");
			string path = Path.Combine(Dir, "CoopVXR.ini");
			if (!File.Exists(path))
			{
				File.WriteAllText(path, "; Co-op settings. Edit and restart the game to apply.\r\n[Settings]\r\n; your name, shown to the other player\r\nPlayerName=Player\r\n; the host's ZeroTier IP. Only the player who joins needs this.\r\nHostIP=\r\n; UDP port; must be the same on both PCs\r\nPort=4620\r\n; phone contacts (call Host or Join to start; call either again to leave; Teleport takes you to the other player)\r\nHostContactName=Host Co-op\r\nHostContactIndex=1\r\nJoinContactName=Join Co-op\r\nJoinContactIndex=2\r\nTeleportContactName=Co-op Teleport\r\nTeleportContactIndex=0\r\n; Co-op Pay: call it, pick an amount at the bottom of your contacts (a digit, then its zeros), call it again to send\r\nPayContactName=Co-op Pay\r\nPayContactIndex=3\r\n; slot of the top amount contact; the nine take this slot and the eight after it (higher = further down the list)\r\nPayAmountIndex=90\r\n; shared wanted level when the two of you are this close (metres)\r\nHeatRadius=20\r\n; traffic, pedestrians and cops are shared within this distance of the other player (metres)\r\nWorldRadius=150\r\n; most peds and vehicles sent to the other player at once\r\nMaxPeds=40\r\nMaxVehicles=30\r\n; write events to CoopVXR.log in this folder\r\nLog=true\r\n");
			}
			else if (File.ReadAllText(path).IndexOf("WorldRadius", StringComparison.OrdinalIgnoreCase) < 0)
			{
				File.AppendAllText(path, "\r\n; ----- added by v0 -----\r\nTeleportContactName=Co-op Teleport\r\nTeleportContactIndex=0\r\n; shared wanted level when the two of you are this close (metres)\r\nHeatRadius=20\r\n; traffic, pedestrians and cops are shared within this distance of the other player (metres)\r\nWorldRadius=150\r\n; most peds and vehicles sent to the other player at once\r\nMaxPeds=40\r\nMaxVehicles=30\r\n");
			}
			if (File.ReadAllText(path).IndexOf("PayContactName", StringComparison.OrdinalIgnoreCase) < 0)
			{
				File.AppendAllText(path, "\r\n; ----- added by v0.9 -----\r\n; Co-op Pay: call it, pick an amount at the bottom of your contacts (a digit, then its zeros), call it again to send\r\nPayContactName=Co-op Pay\r\nPayContactIndex=3\r\n; slot of the top amount contact; the nine take this slot and the eight after it (higher = further down the list)\r\nPayAmountIndex=90\r\n");
			}
			string[] array = File.ReadAllLines(path);
			foreach (string text in array)
			{
				string text2 = text.Trim();
				if (text2.Length != 0 && text2[0] != ';' && text2[0] != '[')
				{
					int num = text2.IndexOf('=');
					if (num > 0)
					{
						values[text2.Substring(0, num).Trim().ToLowerInvariant()] = text2.Substring(num + 1).Trim();
					}
				}
			}
		}
		catch (Exception)
		{
		}
	}

	public static string Str(string key, string d)
	{
		string value;
		return (!values.TryGetValue(key.ToLowerInvariant(), out value) || value.Length <= 0) ? d : value;
	}

	public static float Num(string key, float d)
	{
		float result;
		return (!float.TryParse(Str(key, string.Empty), NumberStyles.Float, CultureInfo.InvariantCulture, out result)) ? d : result;
	}
}
