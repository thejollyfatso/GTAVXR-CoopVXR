using System.Collections.Generic;

public class Msg
{
	public MsgType Type;

	public PlayerState State;

	public string Text;

	public uint Weapon;

	public float X;

	public float Y;

	public float Z;

	public short Amount;

	public short Armour;

	public int Bone;

	public int Id;

	public int NewId;

	public byte Hour;

	public byte Minute;

	public byte Second;

	public uint Weather1;

	public uint Weather2;

	public float WeatherMix;

	public int Cash;

	public string Channel;

	public byte[] Data;

	public List<PedRec> Peds;

	public List<VehRec> Vehs;

	public List<int> Models;
}
