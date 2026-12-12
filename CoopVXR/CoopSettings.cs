using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

public static class CoopSettings
{
	public static string Dir;

	public static string LogPath;

	private static readonly Dictionary<string, string> values = new Dictionary<string, string>();

	private const string Defaults = "; Co-op settings. Edit and restart the game to apply.\r\n[Settings]\r\n; your name, shown to the other player\r\nPlayerName=Player\r\n; the host's ZeroTier IP. Only the player who joins needs this.\r\nHostIP=\r\n; UDP port; must be the same on both PCs\r\nPort=4620\r\n; phone contacts (call Host or Join to start; call either again to leave; Teleport takes you to the other player)\r\nHostContactName=Host Co-op\r\nHostContactIndex=1\r\nJoinContactName=Join Co-op\r\nJoinContactIndex=2\r\nTeleportContactName=Co-op Teleport\r\nTeleportContactIndex=0\r\n; BuckMe: call it, pick an amount at the bottom of your contacts (a digit, then its zeros), call it again to send\r\nPayContactName=BuckMe\r\nPayContactIndex=3\r\n; slot of the top amount contact; the nine take this slot and the eight after it (higher = further down the list)\r\nPayAmountIndex=90\r\n; Co-op Resync: call it when things get out of step; both games make every copy again from its owner's game\r\nResyncContactName=Co-op Resync\r\nResyncContactIndex=4\r\n; shared wanted level when the two of you are this close (metres)\r\nHeatRadius=20\r\n; traffic, pedestrians and cops are shared within this distance of the other player (metres)\r\nWorldRadius=150\r\n; most peds and vehicles sent to the other player at once\r\nMaxPeds=40\r\nMaxVehicles=30\r\n; write events to CoopVXR.log in this folder\r\nLog=true\r\n";

	private const string PayLines = "; BuckMe: call it, pick an amount at the bottom of your contacts (a digit, then its zeros), call it again to send\r\nPayContactName=BuckMe\r\nPayContactIndex=3\r\n; slot of the top amount contact; the nine take this slot and the eight after it (higher = further down the list)\r\nPayAmountIndex=90\r\n";

	private const string ResyncLines = "; Co-op Resync: call it when things get out of step; both games make every copy again from its owner's game\r\nResyncContactName=Co-op Resync\r\nResyncContactIndex=4\r\n";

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
			string text = Path.Combine(Dir, "CoopVXR.ini");
			if (!File.Exists(text))
			{
				File.WriteAllText(text, "; Co-op settings. Edit and restart the game to apply.\r\n[Settings]\r\n; your name, shown to the other player\r\nPlayerName=Player\r\n; the host's ZeroTier IP. Only the player who joins needs this.\r\nHostIP=\r\n; UDP port; must be the same on both PCs\r\nPort=4620\r\n; phone contacts (call Host or Join to start; call either again to leave; Teleport takes you to the other player)\r\nHostContactName=Host Co-op\r\nHostContactIndex=1\r\nJoinContactName=Join Co-op\r\nJoinContactIndex=2\r\nTeleportContactName=Co-op Teleport\r\nTeleportContactIndex=0\r\n; BuckMe: call it, pick an amount at the bottom of your contacts (a digit, then its zeros), call it again to send\r\nPayContactName=BuckMe\r\nPayContactIndex=3\r\n; slot of the top amount contact; the nine take this slot and the eight after it (higher = further down the list)\r\nPayAmountIndex=90\r\n; Co-op Resync: call it when things get out of step; both games make every copy again from its owner's game\r\nResyncContactName=Co-op Resync\r\nResyncContactIndex=4\r\n; shared wanted level when the two of you are this close (metres)\r\nHeatRadius=20\r\n; traffic, pedestrians and cops are shared within this distance of the other player (metres)\r\nWorldRadius=150\r\n; most peds and vehicles sent to the other player at once\r\nMaxPeds=40\r\nMaxVehicles=30\r\n; write events to CoopVXR.log in this folder\r\nLog=true\r\n");
			}
			else if (File.ReadAllText(text).IndexOf("WorldRadius", StringComparison.OrdinalIgnoreCase) < 0)
			{
				File.AppendAllText(text, "\r\n; ----- added by v0 -----\r\nTeleportContactName=Co-op Teleport\r\nTeleportContactIndex=0\r\n; shared wanted level when the two of you are this close (metres)\r\nHeatRadius=20\r\n; traffic, pedestrians and cops are shared within this distance of the other player (metres)\r\nWorldRadius=150\r\n; most peds and vehicles sent to the other player at once\r\nMaxPeds=40\r\nMaxVehicles=30\r\n");
			}
			if (File.ReadAllText(text).IndexOf("PayContactName", StringComparison.OrdinalIgnoreCase) < 0)
			{
				File.AppendAllText(text, "\r\n; ----- added by v0.9 -----\r\n; BuckMe: call it, pick an amount at the bottom of your contacts (a digit, then its zeros), call it again to send\r\nPayContactName=BuckMe\r\nPayContactIndex=3\r\n; slot of the top amount contact; the nine take this slot and the eight after it (higher = further down the list)\r\nPayAmountIndex=90\r\n");
			}
			if (File.ReadAllText(text).IndexOf("ResyncContactName", StringComparison.OrdinalIgnoreCase) < 0)
			{
				File.AppendAllText(text, "\r\n; ----- added by v2.3 -----\r\n; Co-op Resync: call it when things get out of step; both games make every copy again from its owner's game\r\nResyncContactName=Co-op Resync\r\nResyncContactIndex=4\r\n");
			}
			RenamePay(text);
			string[] array = File.ReadAllLines(text);
			foreach (string text2 in array)
			{
				string text3 = text2.Trim();
				if (text3.Length != 0 && text3[0] != ';' && text3[0] != '[')
				{
					int num = text3.IndexOf('=');
					if (num > 0)
					{
						values[text3.Substring(0, num).Trim().ToLowerInvariant()] = text3.Substring(num + 1).Trim();
					}
				}
			}
		}
		catch (Exception)
		{
		}
	}

	private static void RenamePay(string ini)
	{
		string[] array = File.ReadAllLines(ini);
		bool flag = false;
		for (int i = 0; i < array.Length; i++)
		{
			string text = array[i].Trim();
			int num = text.IndexOf('=');
			if (num > 0 && text.Substring(0, num).Trim().Equals("PayContactName", StringComparison.OrdinalIgnoreCase) && text.Substring(num + 1).Trim() == "Co-op Pay")
			{
				array[i] = "PayContactName=BuckMe";
				flag = true;
			}
			else if (text.StartsWith("; Co-op Pay:", StringComparison.Ordinal))
			{
				array[i] = "; BuckMe:" + text.Substring("; Co-op Pay:".Length);
				flag = true;
			}
		}
		if (flag)
		{
			File.WriteAllLines(ini, array);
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
