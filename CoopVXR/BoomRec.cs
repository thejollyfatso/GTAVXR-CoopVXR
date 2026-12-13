using System.IO;

public class BoomRec
{
	public ushort Id;

	public byte Type;

	public float X;

	public float Y;

	public float Z;

	public const int Size = 15;

	public void Write(BinaryWriter w)
	{
		w.Write(Id);
		w.Write(Type);
		w.Write(X);
		w.Write(Y);
		w.Write(Z);
	}

	public static BoomRec Read(BinaryReader r)
	{
		BoomRec boomRec = new BoomRec();
		boomRec.Id = r.ReadUInt16();
		boomRec.Type = r.ReadByte();
		boomRec.X = r.ReadSingle();
		boomRec.Y = r.ReadSingle();
		boomRec.Z = r.ReadSingle();
		return boomRec;
	}
}
