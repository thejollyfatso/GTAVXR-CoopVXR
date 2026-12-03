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

	public ushort Seq;

	public short Amount;

	public int Id;

	public bool Yours;

	public byte Reason;

	public byte Result;

	public HandState Hand;

	public short HitDamage;

	public bool Head;

	public int Cash;

	public string Channel;

	public byte[] Data;

	public List<PedRec> Peds;

	public List<VehRec> Vehs;
}
