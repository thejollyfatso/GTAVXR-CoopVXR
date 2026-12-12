using System.IO;

public class VehRec
{
	public const byte FDead = 1;

	public const byte FEngine = 2;

	public const byte FSiren = 4;

	public const byte FHorn = 8;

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
		VehRec vehRec = new VehRec();
		vehRec.Id = r.ReadInt32();
		vehRec.Model = r.ReadInt32();
		vehRec.Px = r.ReadSingle();
		vehRec.Py = r.ReadSingle();
		vehRec.Pz = r.ReadSingle();
		vehRec.Rx = r.ReadSingle();
		vehRec.Ry = r.ReadSingle();
		vehRec.Rz = r.ReadSingle();
		vehRec.Vx = r.ReadSingle();
		vehRec.Vy = r.ReadSingle();
		vehRec.Vz = r.ReadSingle();
		vehRec.Prim = r.ReadByte();
		vehRec.Sec = r.ReadByte();
		vehRec.Flags = r.ReadByte();
		vehRec.Dmg = VehDamage.Read(r);
		return vehRec;
	}
}
