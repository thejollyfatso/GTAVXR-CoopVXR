using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;

public class CoopSession
{
	public const byte Protocol = 116;

	private const ushort Magic = 22083;

	private const int TimeoutMs = 8000;

	private const int HelloEveryMs = 1000;

	private const int SIO_UDP_CONNRESET = -1744830452;

	public string LocalName = "Player";

	public Action<string> Log = delegate
	{
	};

	private UdpClient udp;

	private IPEndPoint peer;

	private int lastHeard;

	private int lastHello;

	public const int MaxPacket = 1100;

	public const int MaxModels = 96;

	public bool IsHost { get; private set; }

	public bool Active => udp != null;

	public bool Connected { get; private set; }

	public string PeerName { get; private set; }

	public string StartHost(int port)
	{
		Stop();
		try
		{
			udp = new UdpClient(new IPEndPoint(IPAddress.Any, port));
			NoConnReset();
			IsHost = true;
			Log("hosting on port " + port);
			return null;
		}
		catch (Exception ex)
		{
			udp = null;
			return "Couldn't host on port " + port + ": " + ex.Message;
		}
	}

	public string StartJoin(string ip, int port, int now)
	{
		Stop();
		if (string.IsNullOrEmpty(ip) || !IPAddress.TryParse(ip.Trim(), out var address))
		{
			return "Set HostIP in the ini first.";
		}
		try
		{
			udp = new UdpClient(new IPEndPoint(IPAddress.Any, 0));
			NoConnReset();
			IsHost = false;
			peer = new IPEndPoint(address, port);
			lastHello = now - 1000;
			Log("joining " + peer);
			return null;
		}
		catch (Exception ex)
		{
			udp = null;
			return "Couldn't open a connection: " + ex.Message;
		}
	}

	private void NoConnReset()
	{
		try
		{
			udp.Client.IOControl(-1744830452, new byte[4], null);
		}
		catch (Exception)
		{
		}
	}

	public void Stop()
	{
		if (udp != null)
		{
			if (Connected)
			{
				Send(Packet(MsgType.Bye));
			}
			try
			{
				udp.Close();
			}
			catch (Exception)
			{
			}
			udp = null;
			Connected = false;
			peer = null;
			PeerName = null;
		}
	}

	public List<Msg> Poll(int now)
	{
		List<Msg> list = new List<Msg>();
		if (udp == null)
		{
			return list;
		}
		for (int i = 0; i < 512; i++)
		{
			int available;
			try
			{
				available = udp.Available;
			}
			catch (Exception)
			{
				break;
			}
			if (available <= 0)
			{
				break;
			}
			IPEndPoint remoteEP = null;
			byte[] data;
			try
			{
				data = udp.Receive(ref remoteEP);
			}
			catch (Exception)
			{
				continue;
			}
			Msg msg = Parse(data);
			if (msg != null)
			{
				Handle(msg, remoteEP, now, list);
			}
		}
		if (Connected && now - lastHeard > 8000)
		{
			Log("timed out");
			Connected = false;
			PeerName = null;
			if (IsHost)
			{
				peer = null;
			}
			list.Add(new Msg
			{
				Type = MsgType.Bye,
				Text = "timeout"
			});
		}
		if (!IsHost && !Connected && peer != null && now - lastHello >= 1000)
		{
			lastHello = now;
			Send(Hello());
		}
		return list;
	}

	private void Handle(Msg m, IPEndPoint from, int now, List<Msg> list)
	{
		if (IsHost)
		{
			if (m.Type == MsgType.Hello)
			{
				if (Connected && !from.Equals(peer))
				{
					SendTo(Reject("Session is full."), from);
					return;
				}
				if (m.Amount != 116)
				{
					SendTo(Reject("Different mod version (" + m.Amount + " vs " + (byte)116 + ")."), from);
					return;
				}
				bool flag = !Connected;
				peer = from;
				Connected = true;
				PeerName = m.Text;
				lastHeard = now;
				Send(Welcome());
				if (flag)
				{
					Log("player joined: " + m.Text + " from " + from);
					list.Add(new Msg
					{
						Type = MsgType.Welcome,
						Text = m.Text
					});
				}
				return;
			}
			if (!Connected || !from.Equals(peer))
			{
				return;
			}
		}
		else
		{
			if (peer == null || !from.Address.Equals(peer.Address) || from.Port != peer.Port)
			{
				return;
			}
			if (m.Type == MsgType.Welcome)
			{
				lastHeard = now;
				if (!Connected)
				{
					Connected = true;
					PeerName = m.Text;
					Log("joined host: " + m.Text);
					list.Add(m);
				}
				return;
			}
			if (m.Type == MsgType.Reject)
			{
				Log("rejected: " + m.Text);
				list.Add(m);
				Stop();
				return;
			}
			if (!Connected)
			{
				return;
			}
		}
		lastHeard = now;
		if (m.Type == MsgType.Bye)
		{
			Log("peer left");
			Connected = false;
			PeerName = null;
			if (IsHost)
			{
				peer = null;
			}
			list.Add(m);
		}
		else if ((int)m.Type >= 4 && m.Type != MsgType.Bye)
		{
			list.Add(m);
		}
	}

	public void Send(byte[] data)
	{
		if (udp != null && peer != null)
		{
			SendTo(data, peer);
		}
	}

	private void SendTo(byte[] data, IPEndPoint to)
	{
		try
		{
			udp.Send(data, data.Length, to);
		}
		catch (Exception)
		{
		}
	}

	private static BinaryWriter Begin(MsgType t, out MemoryStream ms)
	{
		ms = new MemoryStream();
		BinaryWriter binaryWriter = new BinaryWriter(ms);
		binaryWriter.Write((ushort)22083);
		binaryWriter.Write((byte)t);
		return binaryWriter;
	}

	private static byte[] Packet(MsgType t)
	{
		Begin(t, out var ms);
		return ms.ToArray();
	}

	private byte[] Hello()
	{
		MemoryStream ms;
		BinaryWriter binaryWriter = Begin(MsgType.Hello, out ms);
		binaryWriter.Write((short)116);
		binaryWriter.Write(LocalName ?? string.Empty);
		return ms.ToArray();
	}

	private byte[] Welcome()
	{
		MemoryStream ms;
		BinaryWriter binaryWriter = Begin(MsgType.Welcome, out ms);
		binaryWriter.Write(LocalName ?? string.Empty);
		return ms.ToArray();
	}

	private static byte[] Reject(string reason)
	{
		MemoryStream ms;
		BinaryWriter binaryWriter = Begin(MsgType.Reject, out ms);
		binaryWriter.Write(reason);
		return ms.ToArray();
	}

	public static byte[] StatePacket(PlayerState s)
	{
		MemoryStream ms;
		BinaryWriter w = Begin(MsgType.State, out ms);
		s.Write(w);
		return ms.ToArray();
	}

	public static byte[] ShotPacket(uint weapon, float x, float y, float z)
	{
		MemoryStream ms;
		BinaryWriter binaryWriter = Begin(MsgType.Shot, out ms);
		binaryWriter.Write(weapon);
		binaryWriter.Write(x);
		binaryWriter.Write(y);
		binaryWriter.Write(z);
		return ms.ToArray();
	}

	public static List<byte[]> EntityPackets(List<PedRec> peds, List<VehRec> vehs)
	{
		List<byte[]> list = new List<byte[]>();
		int num = 0;
		int num2 = 0;
		while (num < peds.Count || num2 < vehs.Count || list.Count == 0)
		{
			int num3 = 1095;
			int num4 = 0;
			int num5 = 0;
			while (num2 + num5 < vehs.Count && num3 >= 62)
			{
				num5++;
				num3 -= 62;
			}
			while (num + num4 < peds.Count && num3 >= 82)
			{
				num4++;
				num3 -= 82;
			}
			MemoryStream ms;
			BinaryWriter binaryWriter = Begin(MsgType.Entities, out ms);
			binaryWriter.Write((byte)num4);
			binaryWriter.Write((byte)num5);
			for (int i = 0; i < num4; i++)
			{
				peds[num + i].Write(binaryWriter);
			}
			for (int j = 0; j < num5; j++)
			{
				vehs[num2 + j].Write(binaryWriter);
			}
			num += num4;
			num2 += num5;
			list.Add(ms.ToArray());
			if (num4 == 0 && num5 == 0)
			{
				break;
			}
		}
		return list;
	}

	public static byte[] EntityShotPacket(int id, uint weapon, float x, float y, float z)
	{
		MemoryStream ms;
		BinaryWriter binaryWriter = Begin(MsgType.EntityShot, out ms);
		binaryWriter.Write(id);
		binaryWriter.Write(weapon);
		binaryWriter.Write(x);
		binaryWriter.Write(y);
		binaryWriter.Write(z);
		return ms.ToArray();
	}

	public static byte[] MoneyPacket(int amount)
	{
		MemoryStream ms;
		BinaryWriter binaryWriter = Begin(MsgType.Money, out ms);
		binaryWriter.Write(amount);
		return ms.ToArray();
	}

	public static byte[] RelayPacket(string channel, byte[] data)
	{
		MemoryStream ms;
		BinaryWriter binaryWriter = Begin(MsgType.Relay, out ms);
		binaryWriter.Write(channel);
		binaryWriter.Write((ushort)data.Length);
		binaryWriter.Write(data);
		return ms.ToArray();
	}

	public static byte[] DamagePacket(int id, short amount, int bone, uint weapon, float dx, float dy, float dz)
	{
		MemoryStream ms;
		BinaryWriter binaryWriter = Begin(MsgType.Damage, out ms);
		binaryWriter.Write(id);
		binaryWriter.Write(amount);
		binaryWriter.Write(bone);
		binaryWriter.Write(weapon);
		binaryWriter.Write(dx);
		binaryWriter.Write(dy);
		binaryWriter.Write(dz);
		return ms.ToArray();
	}

	public static byte[] HandoverPacket(int id, PedRec rec, int maxHealth, int armour)
	{
		MemoryStream ms;
		BinaryWriter binaryWriter = Begin(MsgType.Handover, out ms);
		binaryWriter.Write(id);
		binaryWriter.Write((short)Math.Min(maxHealth, 32767));
		binaryWriter.Write((short)Math.Min(armour, 32767));
		rec.Write(binaryWriter);
		return ms.ToArray();
	}

	public static byte[] AdoptedPacket(int id, int newId)
	{
		MemoryStream ms;
		BinaryWriter binaryWriter = Begin(MsgType.Adopted, out ms);
		binaryWriter.Write(id);
		binaryWriter.Write(newId);
		return ms.ToArray();
	}

	public static byte[] ResyncPacket()
	{
		Begin(MsgType.Resync, out var ms);
		return ms.ToArray();
	}

	public static byte[] ModelsPacket(List<int> models)
	{
		MemoryStream ms;
		BinaryWriter binaryWriter = Begin(MsgType.Models, out ms);
		int num = Math.Min(models.Count, 96);
		binaryWriter.Write((byte)num);
		for (int i = 0; i < num; i++)
		{
			binaryWriter.Write(models[i]);
		}
		return ms.ToArray();
	}

	public static byte[] ClockPacket(int hour, int minute, int second, uint weather1, uint weather2, float mix)
	{
		MemoryStream ms;
		BinaryWriter binaryWriter = Begin(MsgType.Clock, out ms);
		binaryWriter.Write((byte)hour);
		binaryWriter.Write((byte)minute);
		binaryWriter.Write((byte)second);
		binaryWriter.Write(weather1);
		binaryWriter.Write(weather2);
		binaryWriter.Write(mix);
		return ms.ToArray();
	}

	public static Msg Parse(byte[] data)
	{
		try
		{
			BinaryReader binaryReader = new BinaryReader(new MemoryStream(data));
			if (binaryReader.ReadUInt16() != 22083)
			{
				return null;
			}
			Msg msg = new Msg();
			msg.Type = (MsgType)binaryReader.ReadByte();
			Msg msg2 = msg;
			switch (msg2.Type)
			{
			case MsgType.Hello:
				msg2.Amount = binaryReader.ReadInt16();
				msg2.Text = binaryReader.ReadString();
				break;
			case MsgType.Welcome:
				msg2.Text = binaryReader.ReadString();
				break;
			case MsgType.Reject:
				msg2.Text = binaryReader.ReadString();
				break;
			case MsgType.State:
				msg2.State = PlayerState.Read(binaryReader);
				break;
			case MsgType.Shot:
				msg2.Weapon = binaryReader.ReadUInt32();
				msg2.X = binaryReader.ReadSingle();
				msg2.Y = binaryReader.ReadSingle();
				msg2.Z = binaryReader.ReadSingle();
				break;
			case MsgType.Entities:
			{
				int num3 = binaryReader.ReadByte();
				int num4 = binaryReader.ReadByte();
				msg2.Peds = new List<PedRec>(num3);
				msg2.Vehs = new List<VehRec>(num4);
				for (int j = 0; j < num3; j++)
				{
					msg2.Peds.Add(PedRec.Read(binaryReader));
				}
				for (int k = 0; k < num4; k++)
				{
					msg2.Vehs.Add(VehRec.Read(binaryReader));
				}
				break;
			}
			case MsgType.EntityShot:
				msg2.Id = binaryReader.ReadInt32();
				msg2.Weapon = binaryReader.ReadUInt32();
				msg2.X = binaryReader.ReadSingle();
				msg2.Y = binaryReader.ReadSingle();
				msg2.Z = binaryReader.ReadSingle();
				break;
			case MsgType.Money:
				msg2.Cash = binaryReader.ReadInt32();
				break;
			case MsgType.Relay:
			{
				msg2.Channel = binaryReader.ReadString();
				int num2 = binaryReader.ReadUInt16();
				msg2.Data = binaryReader.ReadBytes(num2);
				if (msg2.Data.Length != num2)
				{
					return null;
				}
				break;
			}
			case MsgType.Damage:
				msg2.Id = binaryReader.ReadInt32();
				msg2.Amount = binaryReader.ReadInt16();
				msg2.Bone = binaryReader.ReadInt32();
				msg2.Weapon = binaryReader.ReadUInt32();
				msg2.X = binaryReader.ReadSingle();
				msg2.Y = binaryReader.ReadSingle();
				msg2.Z = binaryReader.ReadSingle();
				break;
			case MsgType.Handover:
				msg2.Id = binaryReader.ReadInt32();
				msg2.Amount = binaryReader.ReadInt16();
				msg2.Armour = binaryReader.ReadInt16();
				msg2.Peds = new List<PedRec> { PedRec.Read(binaryReader) };
				break;
			case MsgType.Adopted:
				msg2.Id = binaryReader.ReadInt32();
				msg2.NewId = binaryReader.ReadInt32();
				break;
			case MsgType.Models:
			{
				int num = binaryReader.ReadByte();
				msg2.Models = new List<int>(num);
				for (int i = 0; i < num; i++)
				{
					msg2.Models.Add(binaryReader.ReadInt32());
				}
				break;
			}
			case MsgType.Clock:
				msg2.Hour = binaryReader.ReadByte();
				msg2.Minute = binaryReader.ReadByte();
				msg2.Second = binaryReader.ReadByte();
				msg2.Weather1 = binaryReader.ReadUInt32();
				msg2.Weather2 = binaryReader.ReadUInt32();
				msg2.WeatherMix = binaryReader.ReadSingle();
				break;
			default:
				return null;
			case MsgType.Bye:
			case MsgType.Resync:
				break;
			}
			return msg2;
		}
		catch (Exception)
		{
			return null;
		}
	}
}
