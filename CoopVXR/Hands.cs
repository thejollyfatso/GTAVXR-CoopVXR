using System;
using GTA.Math;
using GTA.Native;

public static class Hands
{
	public const int BoneL = 18905;

	public const int BoneR = 57005;

	public const int IkArmLeft = 3;

	public const int IkArmRight = 4;

	private const int IkFlags = 64;

	private const int IkBlendIn = 0;

	private const int IkBlendOut = 200;

	private const string TargetModel = "prop_ecola_can";

	public static Vector3 Lag(int ped)
	{
		return Function.Call<Vector3>(Hash.GET_ENTITY_VELOCITY, ped) * Function.Call<float>(Hash.GET_FRAME_TIME);
	}

	public static void Read(int ped, int bone, float[] dst)
	{
		HandFrame handFrame = BoneFrame(ped, bone);
		handFrame.O += Lag(ped);
		Vector3 vector = Function.Call<Vector3>(Hash.GET_OFFSET_FROM_ENTITY_GIVEN_WORLD_COORDS, ped, handFrame.O.X, handFrame.O.Y, handFrame.O.Z);
		Vector3 x = Function.Call<Vector3>(Hash.GET_OFFSET_FROM_ENTITY_GIVEN_WORLD_COORDS, ped, handFrame.O.X + handFrame.X.X, handFrame.O.Y + handFrame.X.Y, handFrame.O.Z + handFrame.X.Z) - vector;
		Vector3 y = Function.Call<Vector3>(Hash.GET_OFFSET_FROM_ENTITY_GIVEN_WORLD_COORDS, ped, handFrame.O.X + handFrame.Y.X, handFrame.O.Y + handFrame.Y.Y, handFrame.O.Z + handFrame.Y.Z) - vector;
		Vector3 z = Function.Call<Vector3>(Hash.GET_OFFSET_FROM_ENTITY_GIVEN_WORLD_COORDS, ped, handFrame.O.X + handFrame.Z.X, handFrame.O.Y + handFrame.Z.Y, handFrame.O.Z + handFrame.Z.Z) - vector;
		HandFrame.Make(Vector3.Zero, x, y, z).Quaternion(out var qx, out var qy, out var qz, out var qw);
		dst[0] = vector.X;
		dst[1] = vector.Y;
		dst[2] = vector.Z;
		dst[3] = qx;
		dst[4] = qy;
		dst[5] = qz;
		dst[6] = qw;
	}

	public static HandFrame FromBody(int ped, float[] h)
	{
		Vector3 vector = new Vector3(h[0], h[1], h[2]);
		HandFrame handFrame = HandFrame.FromQuaternion(h[3], h[4], h[5], h[6]);
		Vector3 vector2 = Function.Call<Vector3>(Hash.GET_OFFSET_FROM_ENTITY_IN_WORLD_COORDS, ped, vector.X, vector.Y, vector.Z);
		Vector3 vector3 = vector + handFrame.X;
		Vector3 vector4 = vector + handFrame.Y;
		Vector3 vector5 = vector + handFrame.Z;
		Vector3 x = Function.Call<Vector3>(Hash.GET_OFFSET_FROM_ENTITY_IN_WORLD_COORDS, ped, vector3.X, vector3.Y, vector3.Z) - vector2;
		Vector3 y = Function.Call<Vector3>(Hash.GET_OFFSET_FROM_ENTITY_IN_WORLD_COORDS, ped, vector4.X, vector4.Y, vector4.Z) - vector2;
		Vector3 z = Function.Call<Vector3>(Hash.GET_OFFSET_FROM_ENTITY_IN_WORLD_COORDS, ped, vector5.X, vector5.Y, vector5.Z) - vector2;
		return HandFrame.Make(vector2, x, y, z);
	}

	public static void Reach(int ped, int arm, int obj, HandFrame f)
	{
		if (obj != 0 && CoopUtil.Exists(obj))
		{
			Function.Call(Hash.SET_ENTITY_COORDS_NO_OFFSET, obj, f.O.X, f.O.Y, f.O.Z, false, false, false);
			f.Quaternion(out var qx, out var qy, out var qz, out var qw);
			Function.Call(Hash.SET_ENTITY_QUATERNION, obj, qx, qy, qz, qw);
			Function.Call(Hash.SET_IK_TARGET, ped, arm, obj, -1, 0f, 0f, 0f, 64, 0, 200);
		}
		else
		{
			Function.Call(Hash.SET_IK_TARGET, ped, arm, 0, -1, f.O.X, f.O.Y, f.O.Z, 64, 0, 200);
		}
	}

	public static int MakeTarget(Vector3 at)
	{
		int num = CoopUtil.Joaat("prop_ecola_can");
		if (!Function.Call<bool>(Hash.IS_MODEL_IN_CDIMAGE, num))
		{
			return 0;
		}
		Function.Call(Hash.REQUEST_MODEL, num);
		if (!Function.Call<bool>(Hash.HAS_MODEL_LOADED, num))
		{
			return 0;
		}
		int num2 = Function.Call<int>(Hash.CREATE_OBJECT, num, at.X, at.Y, at.Z + 1f, false, false, false);
		Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, num);
		if (num2 == 0)
		{
			return 0;
		}
		CoopUtil.Puppets.Add(num2);
		Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, num2, true, true);
		Function.Call(Hash.SET_ENTITY_VISIBLE, num2, false, false);
		Function.Call(Hash.SET_ENTITY_COLLISION, num2, false, false);
		Function.Call(Hash.FREEZE_ENTITY_POSITION, num2, true);
		return num2;
	}

	public static void Blend(float[] a, float[] b, float k, float[] dst)
	{
		for (int i = 0; i < 3; i++)
		{
			dst[i] = a[i] + (b[i] - a[i]) * k;
		}
		float num = a[3] * b[3] + a[4] * b[4] + a[5] * b[5] + a[6] * b[6];
		float num2 = ((!(num < 0f)) ? 1f : (-1f));
		float num3 = 0f;
		for (int j = 3; j < 7; j++)
		{
			dst[j] = a[j] + (b[j] * num2 - a[j]) * k;
			num3 += dst[j] * dst[j];
		}
		num3 = (float)Math.Sqrt(num3);
		if (num3 < 1E-06f)
		{
			Array.Copy(a, 3, dst, 3, 4);
			return;
		}
		for (int l = 3; l < 7; l++)
		{
			dst[l] /= num3;
		}
	}

	public static HandFrame BoneFrame(int ped, int bone)
	{
		Vector3 vector = Function.Call<Vector3>(Hash.GET_PED_BONE_COORDS, ped, bone, 0f, 0f, 0f);
		Vector3 x = Function.Call<Vector3>(Hash.GET_PED_BONE_COORDS, ped, bone, 0.1f, 0f, 0f) - vector;
		Vector3 y = Function.Call<Vector3>(Hash.GET_PED_BONE_COORDS, ped, bone, 0f, 0.1f, 0f) - vector;
		Vector3 z = Function.Call<Vector3>(Hash.GET_PED_BONE_COORDS, ped, bone, 0f, 0f, 0.1f) - vector;
		return HandFrame.Make(vector, x, y, z);
	}

	public static string Fmt(float[] h)
	{
		return "(" + h[0].ToString("0.00") + ", " + h[1].ToString("0.00") + ", " + h[2].ToString("0.00") + ")";
	}
}
