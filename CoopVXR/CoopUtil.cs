using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using GTA.Math;
using GTA.Native;
using GTA.UI;

public static class CoopUtil
{
	public static readonly HashSet<int> Puppets = new HashSet<int>();

	private static int peerGroup;

	private const int NearbyMax = 64;

	public static void FollowVehicle(int veh, Vector3 pos, Vector3 rot, Vector3 vel)
	{
		Vector3 vector = pos - Pos(veh);
		if (vector.Length() > 6f)
		{
			Function.Call(Hash.SET_ENTITY_COORDS_NO_OFFSET, veh, pos.X, pos.Y, pos.Z, false, false, false);
			Function.Call(Hash.SET_ENTITY_ROTATION, veh, rot.X, rot.Y, rot.Z, 2, true);
			return;
		}
		Vector3 vector2 = vel + vector * 3f;
		Function.Call(Hash.SET_ENTITY_VELOCITY, veh, vector2.X, vector2.Y, vector2.Z);
		Vector3 vector3 = Function.Call<Vector3>(Hash.GET_ENTITY_ROTATION, veh, 2);
		Function.Call(Hash.SET_ENTITY_ROTATION, veh, Lerp(vector3.X, rot.X, 0.5f), Lerp(vector3.Y, rot.Y, 0.5f), Lerp(vector3.Z, rot.Z, 0.5f), 2, true);
	}

	private static float Lerp(float a, float b, float k)
	{
		float num = ((b - a) % 360f + 540f) % 360f - 180f;
		return a + num * k;
	}

	public static void ShowShot(int ped, uint weapon, Vector3 target)
	{
		Function.Call(Hash.REQUEST_WEAPON_ASSET, weapon, 31, 0);
		Vector3 vector = Function.Call<Vector3>(Hash.GET_PED_BONE_COORDS, ped, 57005, 0f, 0f, 0f);
		int num = Function.Call<int>(Hash.GET_CURRENT_PED_WEAPON_ENTITY_INDEX, ped, 0);
		if (num != 0)
		{
			int num2 = Function.Call<int>(Hash.GET_ENTITY_BONE_INDEX_BY_NAME, num, "gun_muzzle");
			if (num2 != -1)
			{
				vector = Function.Call<Vector3>(Hash.GET_WORLD_POSITION_OF_ENTITY_BONE, num, num2);
			}
		}
		Function.Call(Hash.SHOOT_SINGLE_BULLET_BETWEEN_COORDS, vector.X, vector.Y, vector.Z, target.X, target.Y, target.Z, 0, true, weapon, ped, true, false, -1f);
	}

	public static void Log(string s)
	{
		if (!CoopSettings.LogOn || CoopSettings.LogPath == null)
		{
			return;
		}
		try
		{
			FileInfo fileInfo = new FileInfo(CoopSettings.LogPath);
			if (fileInfo.Exists && fileInfo.Length > 524288)
			{
				File.Delete(CoopSettings.LogPath);
			}
			File.AppendAllText(CoopSettings.LogPath, DateTime.Now.ToString("HH:mm:ss") + " " + s + "\r\n");
		}
		catch (Exception)
		{
		}
	}

	public static void Msg(string sender, string subject, string text)
	{
		try
		{
			Notification.Show(NotificationIcon.Default, sender, subject, text);
		}
		catch (Exception)
		{
		}
	}

	public static bool Exists(int h)
	{
		if (h != 0)
		{
			return Function.Call<bool>(Hash.DOES_ENTITY_EXIST, h);
		}
		return false;
	}

	public static bool Dead(int h)
	{
		return Function.Call<bool>(Hash.IS_ENTITY_DEAD, h, false);
	}

	public static Vector3 Pos(int h)
	{
		return Function.Call<Vector3>(Hash.GET_ENTITY_COORDS, h, true);
	}

	public static string Fmt(Vector3 v)
	{
		return "(" + v.X.ToString("0") + ", " + v.Y.ToString("0") + ", " + v.Z.ToString("0") + ")";
	}

	public static int SeatOf(int veh, int ped)
	{
		int num = Function.Call<int>(Hash.GET_VEHICLE_MAX_NUMBER_OF_PASSENGERS, veh);
		for (int i = -1; i < num; i++)
		{
			if (Function.Call<int>(Hash.GET_PED_IN_VEHICLE_SEAT, veh, i, false) == ped)
			{
				return i;
			}
		}
		return -1;
	}

	public static int PeerGroup()
	{
		if (peerGroup != 0)
		{
			return peerGroup;
		}
		OutputArgument outputArgument = new OutputArgument();
		Function.Call(Hash.ADD_RELATIONSHIP_GROUP, "COOP_PEER", outputArgument);
		peerGroup = outputArgument.GetResult<int>();
		int num = Joaat("PLAYER");
		Function.Call(Hash.SET_RELATIONSHIP_BETWEEN_GROUPS, 1, peerGroup, num);
		Function.Call(Hash.SET_RELATIONSHIP_BETWEEN_GROUPS, 1, num, peerGroup);
		return peerGroup;
	}

	public static int Joaat(string s)
	{
		uint num = 0u;
		string text = s.ToLowerInvariant();
		for (int i = 0; i < text.Length; i++)
		{
			num += text[i];
			num += num << 10;
			num ^= num >> 6;
		}
		num += num << 3;
		num ^= num >> 11;
		return (int)(num + (num << 15));
	}

	public static void DeleteEntity(int h)
	{
		if (Exists(h))
		{
			Function.Call(Hash.FREEZE_ENTITY_POSITION, h, false);
			Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, h, true, true);
			Function.Call(Hash.DELETE_ENTITY, new OutputArgument(h));
		}
	}

	public static void Release(int h)
	{
		if (Exists(h))
		{
			Function.Call(Hash.SET_ENTITY_AS_NO_LONGER_NEEDED, new OutputArgument(h));
		}
	}

	public static void NameBlip(int blip, string text)
	{
		Function.Call(Hash.BEGIN_TEXT_COMMAND_SET_BLIP_NAME, "STRING");
		Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, text);
		Function.Call(Hash.END_TEXT_COMMAND_SET_BLIP_NAME, blip);
	}

	public static void RemoveBlip(ref int blip)
	{
		if (blip != 0 && Function.Call<bool>(Hash.DOES_BLIP_EXIST, blip))
		{
			Function.Call(Hash.REMOVE_BLIP, new OutputArgument(blip));
		}
		blip = 0;
	}

	public static List<int> NearbyPeds(int ped)
	{
		return Nearby(ped, peds: true);
	}

	public static List<int> NearbyVehicles(int ped)
	{
		return Nearby(ped, peds: false);
	}

	private static List<int> Nearby(int ped, bool peds)
	{
		List<int> list = new List<int>();
		IntPtr intPtr = Marshal.AllocHGlobal(520);
		try
		{
			for (int i = 0; i <= 64; i++)
			{
				Marshal.WriteInt64(intPtr, i * 8, 0L);
			}
			Marshal.WriteInt64(intPtr, 0, 64L);
			int num = (peds ? Function.Call<int>(Hash.GET_PED_NEARBY_PEDS, ped, intPtr, -1) : Function.Call<int>(Hash.GET_PED_NEARBY_VEHICLES, ped, intPtr));
			if (num < 0)
			{
				num = 0;
			}
			if (num > 64)
			{
				num = 64;
			}
			for (int j = 0; j < num; j++)
			{
				int num2 = Marshal.ReadInt32(intPtr, (j + 1) * 8);
				if (num2 != 0 && !list.Contains(num2))
				{
					list.Add(num2);
				}
			}
			return list;
		}
		finally
		{
			Marshal.FreeHGlobal(intPtr);
		}
	}
}
