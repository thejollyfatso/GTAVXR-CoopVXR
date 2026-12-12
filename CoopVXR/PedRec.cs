using System.IO;

public class PedRec
{
	public const byte FDead = 1;

	public const byte FInVehicle = 2;

	public const byte FRagdoll = 16;

	public int Id;

	public int Model;

	public int VehId;

	public int Group;

	public const byte CombatNone = 0;

	public const byte CombatGuns = 1;

	public const byte CombatFists = 2;

	public const byte TargetNone = 0;

	public const byte TargetSenderPlayer = 1;

	public const byte TargetReceiverPlayer = 2;

	public const byte TargetReceiverPed = 3;

	public const byte TargetSenderPed = 4;

	public byte Combat;

	public byte TargetKind;

	public int Target;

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

	public const int Size = 82;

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
		w.Write(Group);
		w.Write(Combat);
		w.Write(TargetKind);
		w.Write(Target);
		w.Write(Draw);
		w.Write(Tex);
	}

	public static PedRec Read(BinaryReader r)
	{
		PedRec pedRec = new PedRec();
		pedRec.Id = r.ReadInt32();
		pedRec.Model = r.ReadInt32();
		pedRec.Px = r.ReadSingle();
		pedRec.Py = r.ReadSingle();
		pedRec.Pz = r.ReadSingle();
		pedRec.Vx = r.ReadSingle();
		pedRec.Vy = r.ReadSingle();
		pedRec.Vz = r.ReadSingle();
		pedRec.Heading = r.ReadSingle();
		pedRec.Health = r.ReadInt16();
		pedRec.Flags = r.ReadByte();
		pedRec.VehId = r.ReadInt32();
		pedRec.Seat = r.ReadSByte();
		pedRec.Weapon = r.ReadUInt32();
		pedRec.Group = r.ReadInt32();
		pedRec.Combat = r.ReadByte();
		pedRec.TargetKind = r.ReadByte();
		pedRec.Target = r.ReadInt32();
		pedRec.Draw = r.ReadBytes(12);
		pedRec.Tex = r.ReadBytes(12);
		if (pedRec.Tex.Length < 12)
		{
			throw new EndOfStreamException();
		}
		return pedRec;
	}
}
