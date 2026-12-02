using System.IO;

public class VehRec
{
	public const byte FDead = 1;

	public const byte FEngine = 2;

	public const byte FSiren = 4;

	public int Id;

	public int Model;

	public float Px;

	public float Py;

	public float Pz;

	public float Rx;

	public float Ry;

	public float Rz;

	public float Vx;

	public float Vy;

	public float Vz;

	public byte Prim;

	public byte Sec;

	public byte Flags;

	public VehDamage Dmg = new VehDamage();

	public const int Size = 62;

	public void Write(BinaryWriter w)
	{
		w.Write(Id);
		w.Write(Model);
		w.Write(Px);
		w.Write(Py);
		w.Write(Pz);
		w.Write(Rx);
		w.Write(Ry);
		w.Write(Rz);
		w.Write(Vx);
		w.Write(Vy);
		w.Write(Vz);
		w.Write(Prim);
		w.Write(Sec);
		w.Write(Flags);
		Dmg.Write(w);
	}

	public static VehRec Read(BinaryReader r)
	{
		return new VehRec
		{
			Id = r.ReadInt32(),
			Model = r.ReadInt32(),
			Px = r.ReadSingle(),
			Py = r.ReadSingle(),
			Pz = r.ReadSingle(),
			Rx = r.ReadSingle(),
			Ry = r.ReadSingle(),
			Rz = r.ReadSingle(),
			Vx = r.ReadSingle(),
			Vy = r.ReadSingle(),
			Vz = r.ReadSingle(),
			Prim = r.ReadByte(),
			Sec = r.ReadByte(),
			Flags = r.ReadByte(),
			Dmg = VehDamage.Read(r)
		};
	}
}
