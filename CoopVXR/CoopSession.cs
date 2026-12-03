using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;

public class CoopSession
{
	public const byte Protocol = 111;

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
				if (m.Amount != 111)
				{
					SendTo(Reject("Different mod version (" + m.Amount + " vs " + (byte)111 + ")."), from);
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
		binaryWriter.Write((short)111);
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

	public static byte[] ShotPacket(ushort seq, uint weapon, float x, float y, float z)
	{
		MemoryStream ms;
		BinaryWriter binaryWriter = Begin(MsgType.Shot, out ms);
		binaryWriter.Write(seq);
		binaryWriter.Write(weapon);
		binaryWriter.Write(x);
		binaryWriter.Write(y);
		binaryWriter.Write(z);
		return ms.ToArray();
	}

	public static byte[] DamagePacket(short amount, uint weapon)
	{
		MemoryStream ms;
		BinaryWriter binaryWriter = Begin(MsgType.Damage, out ms);
		binaryWriter.Write(amount);
		binaryWriter.Write(weapon);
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
			while (num + num4 < peds.Count && num3 >= 72)
			{
				num4++;
				num3 -= 72;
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

	public static byte[] EntityShotPacket(int id, bool yours, uint weapon, float x, float y, float z)
	{
		MemoryStream ms;
		BinaryWriter binaryWriter = Begin(MsgType.EntityShot, out ms);
		binaryWriter.Write(id);
		binaryWriter.Write(yours);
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

	public static byte[] EntityDamagePacket(int id, short amount, uint weapon)
	{
		MemoryStream ms;
		BinaryWriter binaryWriter = Begin(MsgType.EntityDamage, out ms);
		binaryWriter.Write(id);
		binaryWriter.Write(amount);
		binaryWriter.Write(weapon);
		return ms.ToArray();
	}

	public static byte[] ClaimPacket(int key, byte reason, ushort seq, uint weapon, float x, float y, float z, short damage, bool head, bool yours)
	{
		MemoryStream ms;
		BinaryWriter binaryWriter = Begin(MsgType.Claim, out ms);
		binaryWriter.Write(key);
		binaryWriter.Write(reason);
		binaryWriter.Write(seq);
		binaryWriter.Write(weapon);
		binaryWriter.Write(x);
		binaryWriter.Write(y);
		binaryWriter.Write(z);
		binaryWriter.Write(damage);
		binaryWriter.Write(head);
		binaryWriter.Write(yours);
		return ms.ToArray();
	}

	public static byte[] HitPacket(ushort seq, uint weapon, float x, float y, float z, short damage, bool head)
	{
		MemoryStream ms;
		BinaryWriter binaryWriter = Begin(MsgType.Hit, out ms);
		binaryWriter.Write(seq);
		binaryWriter.Write(weapon);
		binaryWriter.Write(x);
		binaryWriter.Write(y);
		binaryWriter.Write(z);
		binaryWriter.Write(damage);
		binaryWriter.Write(head);
		return ms.ToArray();
	}

	public static byte[] HandoverPacket(int key, byte result, HandState s)
	{
		MemoryStream ms;
		BinaryWriter binaryWriter = Begin(MsgType.Handover, out ms);
		binaryWriter.Write(key);
		binaryWriter.Write(result);
		if (result != 0)
		{
			(s ?? new HandState()).Write(binaryWriter);
		}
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
				msg2.Seq = binaryReader.ReadUInt16();
				msg2.Weapon = binaryReader.ReadUInt32();
				msg2.X = binaryReader.ReadSingle();
				msg2.Y = binaryReader.ReadSingle();
				msg2.Z = binaryReader.ReadSingle();
				break;
			case MsgType.Damage:
				msg2.Amount = binaryReader.ReadInt16();
				msg2.Weapon = binaryReader.ReadUInt32();
				break;
			case MsgType.Entities:
			{
				int num2 = binaryReader.ReadByte();
				int num3 = binaryReader.ReadByte();
				msg2.Peds = new List<PedRec>(num2);
				msg2.Vehs = new List<VehRec>(num3);
				for (int i = 0; i < num2; i++)
				{
					msg2.Peds.Add(PedRec.Read(binaryReader));
				}
				for (int j = 0; j < num3; j++)
				{
					msg2.Vehs.Add(VehRec.Read(binaryReader));
				}
				break;
			}
			case MsgType.EntityShot:
				msg2.Id = binaryReader.ReadInt32();
				msg2.Yours = binaryReader.ReadBoolean();
				msg2.Weapon = binaryReader.ReadUInt32();
				msg2.X = binaryReader.ReadSingle();
				msg2.Y = binaryReader.ReadSingle();
				msg2.Z = binaryReader.ReadSingle();
				break;
			case MsgType.EntityDamage:
				msg2.Id = binaryReader.ReadInt32();
				msg2.Amount = binaryReader.ReadInt16();
				msg2.Weapon = binaryReader.ReadUInt32();
				break;
			case MsgType.Money:
				msg2.Cash = binaryReader.ReadInt32();
				break;
			case MsgType.Relay:
			{
				msg2.Channel = binaryReader.ReadString();
				int num = binaryReader.ReadUInt16();
				msg2.Data = binaryReader.ReadBytes(num);
				if (msg2.Data.Length != num)
				{
					return null;
				}
				break;
			}
			case MsgType.Claim:
				msg2.Id = binaryReader.ReadInt32();
				msg2.Reason = binaryReader.ReadByte();
				msg2.Seq = binaryReader.ReadUInt16();
				msg2.Weapon = binaryReader.ReadUInt32();
				msg2.X = binaryReader.ReadSingle();
				msg2.Y = binaryReader.ReadSingle();
				msg2.Z = binaryReader.ReadSingle();
				msg2.HitDamage = binaryReader.ReadInt16();
				msg2.Head = binaryReader.ReadBoolean();
				msg2.Yours = binaryReader.ReadBoolean();
				break;
			case MsgType.Hit:
				msg2.Seq = binaryReader.ReadUInt16();
				msg2.Weapon = binaryReader.ReadUInt32();
				msg2.X = binaryReader.ReadSingle();
				msg2.Y = binaryReader.ReadSingle();
				msg2.Z = binaryReader.ReadSingle();
				msg2.HitDamage = binaryReader.ReadInt16();
				msg2.Head = binaryReader.ReadBoolean();
				break;
			case MsgType.Handover:
				msg2.Id = binaryReader.ReadInt32();
				msg2.Result = binaryReader.ReadByte();
				if (msg2.Result != 0)
				{
					msg2.Hand = HandState.Read(binaryReader);
				}
				break;
			default:
				return null;
			case MsgType.Bye:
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
