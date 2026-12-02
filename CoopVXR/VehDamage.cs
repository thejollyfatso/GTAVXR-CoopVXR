using System.IO;

public class VehDamage
{
	public short Engine = 1000;

	public short Body = 1000;

	public byte Tyres;

	public byte Windows;

	public byte Doors;

	public byte[] Dents = new byte[8];

	public const int Size = 15;

	public void Write(BinaryWriter w)
	{
		w.Write(Engine);
		w.Write(Body);
		w.Write(Tyres);
		w.Write(Windows);
		w.Write(Doors);
		w.Write(Dents, 0, 8);
	}

	public static VehDamage Read(BinaryReader r)
	{
		return new VehDamage
		{
			Engine = r.ReadInt16(),
			Body = r.ReadInt16(),
			Tyres = r.ReadByte(),
			Windows = r.ReadByte(),
			Doors = r.ReadByte(),
			Dents = r.ReadBytes(8)
		};
	}
}
