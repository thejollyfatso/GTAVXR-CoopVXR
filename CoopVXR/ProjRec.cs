using System.IO;

public class ProjRec
{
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

	public const int Size = 44;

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
	}

	public static ProjRec Read(BinaryReader r)
	{
		ProjRec projRec = new ProjRec();
		projRec.Id = r.ReadInt32();
		projRec.Model = r.ReadInt32();
		projRec.Px = r.ReadSingle();
		projRec.Py = r.ReadSingle();
		projRec.Pz = r.ReadSingle();
		projRec.Rx = r.ReadSingle();
		projRec.Ry = r.ReadSingle();
		projRec.Rz = r.ReadSingle();
		projRec.Vx = r.ReadSingle();
		projRec.Vy = r.ReadSingle();
		projRec.Vz = r.ReadSingle();
		return projRec;
	}
}
