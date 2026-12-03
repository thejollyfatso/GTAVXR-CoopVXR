using System;
using GTA.Math;

public struct HandFrame
{
	public Vector3 O;

	public Vector3 X;

	public Vector3 Y;

	public Vector3 Z;

	public static HandFrame Make(Vector3 o, Vector3 x, Vector3 y, Vector3 z)
	{
		HandFrame result = default(HandFrame);
		result.O = o;
		result.X = Unit(x);
		result.Y = Unit(y - result.X * Vector3.Dot(y, result.X));
		result.Z = Vector3.Cross(result.X, result.Y);
		if (Vector3.Dot(result.Z, z) < 0f)
		{
			result.Z = -result.Z;
		}
		return result;
	}

	private static Vector3 Unit(Vector3 v)
	{
		float num = v.Length();
		return (!(num > 1E-06f)) ? new Vector3(1f, 0f, 0f) : (v * (1f / num));
	}

	public void Quaternion(out float qx, out float qy, out float qz, out float qw)
	{
		float x = X.X;
		float x2 = Y.X;
		float x3 = Z.X;
		float y = X.Y;
		float y2 = Y.Y;
		float y3 = Z.Y;
		float z = X.Z;
		float z2 = Y.Z;
		float z3 = Z.Z;
		float num = x + y2 + z3;
		if (num > 0f)
		{
			float num2 = (float)Math.Sqrt(num + 1f) * 2f;
			qw = 0.25f * num2;
			qx = (z2 - y3) / num2;
			qy = (x3 - z) / num2;
			qz = (y - x2) / num2;
		}
		else if (x > y2 && x > z3)
		{
			float num3 = (float)Math.Sqrt(1f + x - y2 - z3) * 2f;
			qw = (z2 - y3) / num3;
			qx = 0.25f * num3;
			qy = (x2 + y) / num3;
			qz = (x3 + z) / num3;
		}
		else if (y2 > z3)
		{
			float num4 = (float)Math.Sqrt(1f + y2 - x - z3) * 2f;
			qw = (x3 - z) / num4;
			qx = (x2 + y) / num4;
			qy = 0.25f * num4;
			qz = (y3 + z2) / num4;
		}
		else
		{
			float num5 = (float)Math.Sqrt(1f + z3 - x - y2) * 2f;
			qw = (y - x2) / num5;
			qx = (x3 + z) / num5;
			qy = (y3 + z2) / num5;
			qz = 0.25f * num5;
		}
	}

	public static HandFrame FromQuaternion(float x, float y, float z, float w)
	{
		return new HandFrame
		{
			O = Vector3.Zero,
			X = new Vector3(1f - 2f * (y * y + z * z), 2f * (x * y + z * w), 2f * (x * z - y * w)),
			Y = new Vector3(2f * (x * y - z * w), 1f - 2f * (x * x + z * z), 2f * (y * z + x * w)),
			Z = new Vector3(2f * (x * z + y * w), 2f * (y * z - x * w), 1f - 2f * (x * x + y * y))
		};
	}
}
