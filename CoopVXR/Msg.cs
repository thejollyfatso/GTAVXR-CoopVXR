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

	public bool Head;

	public int Id;

	public int NewId;

	public int Cash;

	public string Channel;

	public byte[] Data;

	public List<PedRec> Peds;

	public List<VehRec> Vehs;
}
