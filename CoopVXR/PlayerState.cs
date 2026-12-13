using System;
using System.Collections.Generic;
using System.IO;

public class PlayerState
{
	public const byte FDead = 1;

	public const byte FRagdoll = 2;

	public const byte FJumping = 4;

	public const byte FAiming = 8;

	public const byte FInVehicle = 16;

	public const byte FPeerVehicle = 32;

	public const byte FDriver = 64;

	public const byte FWaypoint = 128;

	public const byte VEngine = 1;

	public const byte VSiren = 2;

	public const byte VHorn = 4;

	public const byte VGas = 8;

	public const byte VBrake = 16;

	public const byte VDead = 32;

	public int Time;

	public float Px;

	public float Py;

	public float Pz;

	public float Vx;

	public float Vy;

	public float Vz;

	public float Heading;

	public int Model;

	public short Health;

	public short Armor;

	public byte Flags;

	public uint Weapon;

	public float Ax;

	public float Ay;

	public float Az;

	public short[] Draw = new short[12];

	public byte[] Tex = new byte[12];

	public short[] PropIdx = new short[3];

	public byte[] PropTex = new byte[3];

	public int VehId;

	public int VehModel;

	public sbyte Seat;

	public float VPx;

	public float VPy;

	public float VPz;

	public float VRx;

	public float VRy;

	public float VRz;

	public float VVx;

	public float VVy;

	public float VVz;

	public byte Prim;

	public byte Sec;

	public byte VFlags;

	public VehDamage Dmg = new VehDamage();

	public byte Wanted;

	public float Wx;

	public float Wy;

	public bool Freefall;

	public bool Hands;

	public float[] HandL = new float[7];

	public float[] HandR = new float[7];

	public float[] Head = new float[7];

	public List<ProjRec> Projs = new List<ProjRec>();

	public List<BoomRec> Booms = new List<BoomRec>();

	public const int MaxProjs = 12;

	public const int MaxBooms = 8;

	public bool Has(byte f)
	{
		return (Flags & f) != 0;
	}

	public void Write(BinaryWriter w)
	{
		w.Write(Time);
		w.Write(Px);
		w.Write(Py);
		w.Write(Pz);
		w.Write(Vx);
		w.Write(Vy);
		w.Write(Vz);
		w.Write(Heading);
		w.Write(Model);
		w.Write(Health);
		w.Write(Armor);
		w.Write(Flags);
		w.Write(Weapon);
		w.Write(Ax);
		w.Write(Ay);
		w.Write(Az);
		for (int i = 0; i < 12; i++)
		{
			w.Write(Draw[i]);
			w.Write(Tex[i]);
		}
		for (int j = 0; j < 3; j++)
		{
			w.Write(PropIdx[j]);
			w.Write(PropTex[j]);
		}
		w.Write(Wanted);
		w.Write(Freefall);
		w.Write(Hands);
		if (Hands)
		{
			for (int k = 0; k < 7; k++)
			{
				w.Write(HandL[k]);
			}
			for (int l = 0; l < 7; l++)
			{
				w.Write(HandR[l]);
			}
			for (int m = 0; m < 7; m++)
			{
				w.Write(Head[m]);
			}
		}
		int num = Math.Min(Projs.Count, 12);
		int num2 = Math.Min(Booms.Count, 8);
		w.Write((byte)num);
		for (int n = 0; n < num; n++)
		{
			Projs[n].Write(w);
		}
		w.Write((byte)num2);
		for (int num3 = 0; num3 < num2; num3++)
		{
			Booms[num3].Write(w);
		}
		if (Has(128))
		{
			w.Write(Wx);
			w.Write(Wy);
		}
		if (Has(16))
		{
			w.Write(VehId);
			w.Write(Seat);
			if (!Has(32) || Has(64))
			{
				w.Write(VehModel);
				w.Write(VPx);
				w.Write(VPy);
				w.Write(VPz);
				w.Write(VRx);
				w.Write(VRy);
				w.Write(VRz);
				w.Write(VVx);
				w.Write(VVy);
				w.Write(VVz);
				w.Write(Prim);
				w.Write(Sec);
				w.Write(VFlags);
				Dmg.Write(w);
			}
		}
	}

	public static PlayerState Read(BinaryReader r)
	{
		PlayerState playerState = new PlayerState();
		playerState.Time = r.ReadInt32();
		playerState.Px = r.ReadSingle();
		playerState.Py = r.ReadSingle();
		playerState.Pz = r.ReadSingle();
		playerState.Vx = r.ReadSingle();
		playerState.Vy = r.ReadSingle();
		playerState.Vz = r.ReadSingle();
		playerState.Heading = r.ReadSingle();
		playerState.Model = r.ReadInt32();
		playerState.Health = r.ReadInt16();
		playerState.Armor = r.ReadInt16();
		playerState.Flags = r.ReadByte();
		playerState.Weapon = r.ReadUInt32();
		playerState.Ax = r.ReadSingle();
		playerState.Ay = r.ReadSingle();
		playerState.Az = r.ReadSingle();
		for (int i = 0; i < 12; i++)
		{
			playerState.Draw[i] = r.ReadInt16();
			playerState.Tex[i] = r.ReadByte();
		}
		for (int j = 0; j < 3; j++)
		{
			playerState.PropIdx[j] = r.ReadInt16();
			playerState.PropTex[j] = r.ReadByte();
		}
		playerState.Wanted = r.ReadByte();
		playerState.Freefall = r.ReadBoolean();
		playerState.Hands = r.ReadBoolean();
		if (playerState.Hands)
		{
			for (int k = 0; k < 7; k++)
			{
				playerState.HandL[k] = r.ReadSingle();
			}
			for (int l = 0; l < 7; l++)
			{
				playerState.HandR[l] = r.ReadSingle();
			}
			for (int m = 0; m < 7; m++)
			{
				playerState.Head[m] = r.ReadSingle();
			}
		}
		int num = r.ReadByte();
		for (int n = 0; n < num; n++)
		{
			playerState.Projs.Add(ProjRec.Read(r));
		}
		int num2 = r.ReadByte();
		for (int num3 = 0; num3 < num2; num3++)
		{
			playerState.Booms.Add(BoomRec.Read(r));
		}
		if (playerState.Has(128))
		{
			playerState.Wx = r.ReadSingle();
			playerState.Wy = r.ReadSingle();
		}
		if (!playerState.Has(16))
		{
			return playerState;
		}
		playerState.VehId = r.ReadInt32();
		playerState.Seat = r.ReadSByte();
		if (playerState.Has(32) && !playerState.Has(64))
		{
			return playerState;
		}
		playerState.VehModel = r.ReadInt32();
		playerState.VPx = r.ReadSingle();
		playerState.VPy = r.ReadSingle();
		playerState.VPz = r.ReadSingle();
		playerState.VRx = r.ReadSingle();
		playerState.VRy = r.ReadSingle();
		playerState.VRz = r.ReadSingle();
		playerState.VVx = r.ReadSingle();
		playerState.VVy = r.ReadSingle();
		playerState.VVz = r.ReadSingle();
		playerState.Prim = r.ReadByte();
		playerState.Sec = r.ReadByte();
		playerState.VFlags = r.ReadByte();
		playerState.Dmg = VehDamage.Read(r);
		return playerState;
	}
}
