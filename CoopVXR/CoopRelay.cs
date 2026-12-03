using System;
using System.Collections.Generic;

public static class CoopRelay
{
	public const int ApiVersion = 2;

	public const int MaxData = 1000;

	private const int MaxChannel = 32;

	private const int MaxQueued = 64;

	private static readonly object gate = new object();

	private static readonly List<string> outChannels = new List<string>();

	private static readonly List<byte[]> outData = new List<byte[]>();

	private static readonly Dictionary<string, List<byte[]>> inbox = new Dictionary<string, List<byte[]>>();

	private static bool connected;

	private static string peerName;

	private static float[] peerPos;

	private static int peerPed;

	public static Action<string> Log = delegate
	{
	};

	public static bool IsConnected()
	{
		lock (gate)
		{
			return connected;
		}
	}

	public static string PeerName()
	{
		lock (gate)
		{
			return (!connected) ? null : peerName;
		}
	}

	public static float[] PeerPosition()
	{
		lock (gate)
		{
			if (!connected || peerPos == null)
			{
				return null;
			}
			return new float[3]
			{
				peerPos[0],
				peerPos[1],
				peerPos[2]
			};
		}
	}

	public static int PeerPed()
	{
		lock (gate)
		{
			return connected ? peerPed : 0;
		}
	}

	public static bool Send(string channel, byte[] data)
	{
		if (string.IsNullOrEmpty(channel) || channel.Length > 32 || data == null || data.Length > 1000)
		{
			return false;
		}
		lock (gate)
		{
			if (!connected)
			{
				return false;
			}
			if (outData.Count >= 64)
			{
				outChannels.RemoveAt(0);
				outData.RemoveAt(0);
			}
			outChannels.Add(channel);
			outData.Add((byte[])data.Clone());
		}
		return true;
	}

	public static byte[][] Take(string channel)
	{
		if (string.IsNullOrEmpty(channel))
		{
			return new byte[0][];
		}
		lock (gate)
		{
			if (!inbox.TryGetValue(channel, out var value) || value.Count == 0)
			{
				return new byte[0][];
			}
			byte[][] result = value.ToArray();
			value.Clear();
			return result;
		}
	}

	public static void SetState(bool isConnected, string name, float[] pos)
	{
		lock (gate)
		{
			if (connected && !isConnected && outData.Count > 0)
			{
				Log("relay: " + outData.Count + " unsent message(s) dropped (not connected)");
				outChannels.Clear();
				outData.Clear();
			}
			connected = isConnected;
			peerName = ((!isConnected) ? null : name);
			peerPos = ((!isConnected) ? null : pos);
			if (!isConnected)
			{
				peerPed = 0;
			}
		}
	}

	public static void SetPeerPed(int handle)
	{
		lock (gate)
		{
			peerPed = (connected ? handle : 0);
		}
	}

	public static int Drain(List<string> channels, List<byte[]> data)
	{
		lock (gate)
		{
			int count = outData.Count;
			channels.AddRange(outChannels);
			data.AddRange(outData);
			outChannels.Clear();
			outData.Clear();
			return count;
		}
	}

	public static void Deliver(string channel, byte[] data)
	{
		if (string.IsNullOrEmpty(channel) || data == null)
		{
			return;
		}
		lock (gate)
		{
			if (!inbox.TryGetValue(channel, out var value))
			{
				value = new List<byte[]>();
				inbox[channel] = value;
			}
			if (value.Count >= 64)
			{
				value.RemoveAt(0);
			}
			value.Add(data);
		}
	}
}
