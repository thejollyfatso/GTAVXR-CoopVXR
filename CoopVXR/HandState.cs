using System.IO;

public class HandState
{
	public const byte FDead = 1;

	public short Health;

	public short MaxHealth;

	public short Armour;

	public int Group;

	public float Px;

	public float Py;

	public float Pz;

	public float Vx;

	public float Vy;

	public float Vz;

	public float Heading;

	public byte Flags;

	public void Write(BinaryWriter w)
	{
		w.Write(Health);
		w.Write(MaxHealth);
		w.Write(Armour);
		w.Write(Group);
		w.Write(Px);
		w.Write(Py);
		w.Write(Pz);
		w.Write(Vx);
		w.Write(Vy);
		w.Write(Vz);
		w.Write(Heading);
		w.Write(Flags);
	}

	public static HandState Read(BinaryReader r)
	{
		HandState handState = new HandState();
		handState.Health = r.ReadInt16();
		handState.MaxHealth = r.ReadInt16();
		handState.Armour = r.ReadInt16();
		handState.Group = r.ReadInt32();
		handState.Px = r.ReadSingle();
		handState.Py = r.ReadSingle();
		handState.Pz = r.ReadSingle();
		handState.Vx = r.ReadSingle();
		handState.Vy = r.ReadSingle();
		handState.Vz = r.ReadSingle();
		handState.Heading = r.ReadSingle();
		handState.Flags = r.ReadByte();
		return handState;
	}
}
