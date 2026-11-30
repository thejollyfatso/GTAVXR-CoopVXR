using System.IO;

public class PedRec
{
	public const byte FDead = 1;

	public const byte FInVehicle = 2;

	public const byte FShooting = 4;

	public int Id;

	public int Model;

	public int VehId;

	public float Px;

	public float Py;

	public float Pz;

	public float Vx;

	public float Vy;

	public float Vz;

	public float Heading;

	public short Health;

	public byte Flags;

	public sbyte Seat;

	public uint Weapon;

	public byte[] Draw = new byte[12];

	public byte[] Tex = new byte[12];

	public const int Size = 72;

	public void Write(BinaryWriter w)
	{
		w.Write(Id);
		w.Write(Model);
		w.Write(Px);
		w.Write(Py);
		w.Write(Pz);
		w.Write(Vx);
		w.Write(Vy);
		w.Write(Vz);
		w.Write(Heading);
		w.Write(Health);
		w.Write(Flags);
		w.Write(VehId);
		w.Write(Seat);
		w.Write(Weapon);
		w.Write(Draw);
		w.Write(Tex);
	}

	public static PedRec Read(BinaryReader r)
	{
		return new PedRec
		{
			Id = r.ReadInt32(),
			Model = r.ReadInt32(),
			Px = r.ReadSingle(),
			Py = r.ReadSingle(),
			Pz = r.ReadSingle(),
			Vx = r.ReadSingle(),
			Vy = r.ReadSingle(),
			Vz = r.ReadSingle(),
			Heading = r.ReadSingle(),
			Health = r.ReadInt16(),
			Flags = r.ReadByte(),
			VehId = r.ReadInt32(),
			Seat = r.ReadSByte(),
			Weapon = r.ReadUInt32(),
			Draw = r.ReadBytes(12),
			Tex = r.ReadBytes(12)
		};
	}
}
