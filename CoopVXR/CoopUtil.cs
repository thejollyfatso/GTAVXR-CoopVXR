using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;

public static class CoopUtil
{
	public static readonly HashSet<int> Puppets = new HashSet<int>();

	private static readonly Dictionary<int, int> vehCopies = new Dictionary<int, int>();

	public static int RemoteDrivenVeh;

	public const int HeadBone = 31086;

	private const int KnockMinMs = 1000;

	private const int KnockMaxMs = 2000;

	private const float KnockSpeed = 3f;

	private static string lastLine;

	private static int lastLineAt;

	private static int repeats;

	private static readonly int[] CashStat = new int[3]
	{
		Joaat("sp0_total_cash"),
		Joaat("sp1_total_cash"),
		Joaat("sp2_total_cash")
	};

	private static readonly int[] CharModel = new int[3]
	{
		Joaat("player_zero"),
		Joaat("player_one"),
		Joaat("player_two")
	};

	private static readonly int HornHeld = Joaat("HELDDOWN");

	public const float PedalOn = 0.2f;

	private const int GasAction = 23;

	private const int BrakeAction = 27;

	private const int PedalMs = 500;

	private const int PedalRefreshMs = 300;

	public const int FadeMs = 600;

	private static readonly string[] SeatBones = new string[9] { "seat_pside_f", "seat_dside_r", "seat_pside_r", "seat_dside_r1", "seat_pside_r1", "seat_dside_r2", "seat_pside_r2", "seat_dside_r3", "seat_pside_r3" };

	private static int peerGroup;

	private static readonly int[] StandingGroups = Groups("COP", "ARMY", "SECURITY_GUARD", "PRIVATE_SECURITY", "PRISONER", "HATES_PLAYER", "DEALER", "AGGRESSIVE_INVESTIGATE", "AMBIENT_GANG_LOST", "AMBIENT_GANG_MEXICAN", "AMBIENT_GANG_FAMILY", "AMBIENT_GANG_BALLAS", "AMBIENT_GANG_MARABUNTE", "AMBIENT_GANG_CULT", "AMBIENT_GANG_SALVA", "AMBIENT_GANG_WEICHENG", "AMBIENT_GANG_HILLBILLY");

	private static readonly int CopGroup = Joaat("COP");

	private const int Hate = 5;

	private static readonly int RunOver = Joaat("WEAPON_RUN_OVER_BY_CAR");

	private static readonly int Rammed = Joaat("WEAPON_RAMMED_BY_CAR");

	private static readonly int[] TyreIds = new int[8] { 0, 1, 2, 3, 4, 5, 45, 47 };

	private static readonly Dictionary<int, Vector3[]> dentPoints = new Dictionary<int, Vector3[]>();

	private const int NearbyMax = 64;

	public static int CopyOf(int ownerId)
	{
		if (!vehCopies.TryGetValue(ownerId, out var value))
		{
			return 0;
		}
		if (Exists(value))
		{
			return value;
		}
		vehCopies.Remove(ownerId);
		return 0;
	}

	public static int OwnerOf(int handle)
	{
		if (handle == 0)
		{
			return 0;
		}
		foreach (KeyValuePair<int, int> vehCopy in vehCopies)
		{
			if (vehCopy.Value == handle)
			{
				return vehCopy.Key;
			}
		}
		return 0;
	}

	public static void SetCopy(int ownerId, int handle)
	{
		vehCopies[ownerId] = handle;
	}

	public static void ForgetCopy(int handle)
	{
		int num = OwnerOf(handle);
		if (num != 0)
		{
			vehCopies.Remove(num);
		}
	}

	public static void ClearCopies()
	{
		foreach (int item in new List<int>(vehCopies.Values))
		{
			Puppets.Remove(item);
			try
			{
				DeleteEntity(item);
			}
			catch (Exception)
			{
			}
		}
		vehCopies.Clear();
		RemoteDrivenVeh = 0;
	}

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

	public static void ApplyHit(int ped, int damage, uint weapon, bool head)
	{
		if (damage <= 0 || !Exists(ped) || Dead(ped))
		{
			return;
		}
		if (head && !Function.Call<bool>(Hash.IS_PED_A_PLAYER, ped))
		{
			Function.Call(Hash.SET_ENTITY_HEALTH, ped, 0, 0, 0);
			return;
		}
		int num = Function.Call<int>(Hash.GET_ENTITY_HEALTH, ped);
		Function.Call(Hash.APPLY_DAMAGE_TO_PED, ped, damage, false, 0, weapon);
		if (Function.Call<int>(Hash.GET_ENTITY_HEALTH, ped) >= num)
		{
			Function.Call(Hash.SET_ENTITY_HEALTH, ped, Math.Max(0, num - damage), 0, 0);
		}
	}

	public static int LastHitBone(int ped)
	{
		OutputArgument outputArgument = new OutputArgument();
		int result = (Function.Call<bool>(Hash.GET_PED_LAST_DAMAGE_BONE, ped, outputArgument) ? outputArgument.GetResult<int>() : 0);
		Function.Call(Hash.CLEAR_PED_LAST_DAMAGE_BONE, ped);
		return result;
	}

	public static void Knock(int ped, int bone, Vector3 dir)
	{
		Function.Call(Hash.SET_PED_TO_RAGDOLL, ped, 1000, 2000, 0, false, false, false);
		if (!(dir.Length() < 0.01f))
		{
			dir.Normalize();
			Vector3 vector = Function.Call<Vector3>(Hash.GET_PED_BONE_COORDS, ped, bone, 0f, 0f, 0f);
			Vector3 vector2 = Function.Call<Vector3>(Hash.GET_OFFSET_FROM_ENTITY_GIVEN_WORLD_COORDS, ped, vector.X, vector.Y, vector.Z);
			Function.Call(Hash.APPLY_FORCE_TO_ENTITY, ped, 1, dir.X * 3f, dir.Y * 3f, dir.Z * 3f, vector2.X, vector2.Y, vector2.Z, 0, false, true, true, false, true);
		}
	}

	public static void Log(string s)
	{
		if (!CoopSettings.LogOn || CoopSettings.LogPath == null)
		{
			return;
		}
		int tickCount = Environment.TickCount;
		if (s == lastLine && tickCount - lastLineAt < 10000)
		{
			repeats++;
			return;
		}
		if (repeats > 0)
		{
			string s2 = "  (previous line repeated " + repeats + " more times)";
			repeats = 0;
			Write(s2);
		}
		lastLine = s;
		lastLineAt = tickCount;
		Write(s);
	}

	private static void Write(string s)
	{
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

	private static int CashStatOf()
	{
		int num = Function.Call<int>(Hash.GET_ENTITY_MODEL, Game.Player.Character.Handle);
		for (int i = 0; i < 3; i++)
		{
			if (num == CharModel[i])
			{
				return CashStat[i];
			}
		}
		return 0;
	}

	public static int Cash()
	{
		int num = CashStatOf();
		if (num == 0)
		{
			return -1;
		}
		OutputArgument outputArgument = new OutputArgument();
		Function.Call<bool>(Hash.STAT_GET_INT, num, outputArgument, -1);
		return outputArgument.GetResult<int>();
	}

	public static void SetCash(int amount)
	{
		int num = CashStatOf();
		if (num != 0)
		{
			Function.Call(Hash.STAT_SET_INT, num, Math.Max(0, amount), true);
		}
	}

	public static bool Exists(int h)
	{
		return h != 0 && Function.Call<bool>(Hash.DOES_ENTITY_EXIST, h);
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

	public static void Horn(int veh, bool on)
	{
		if (on && !Function.Call<bool>(Hash.IS_HORN_ACTIVE, veh))
		{
			Function.Call(Hash.START_VEHICLE_HORN, veh, 250, HornHeld, false);
		}
	}

	public static void Pedals(int driver, int veh, byte vflags, ref int at, ref int action)
	{
		bool flag = (vflags & 8) != 0;
		bool flag2 = (vflags & 0x10) != 0;
		int num = (flag2 ? 27 : (flag ? 23 : 0));
		Function.Call(Hash.SET_VEHICLE_BRAKE_LIGHTS, veh, flag2);
		if (num == 0 || Occupant(veh, -1) != driver)
		{
			action = 0;
			return;
		}
		int gameTime = Game.GameTime;
		if (num != action || gameTime - at >= 300)
		{
			Function.Call(Hash.TASK_VEHICLE_TEMP_ACTION, driver, veh, num, 500);
			action = num;
			at = gameTime;
		}
	}

	public static bool FadeIn(int h, int since, int now)
	{
		int num = (now - since) * 255 / 600;
		if (num >= 255)
		{
			Function.Call(Hash.RESET_ENTITY_ALPHA, h);
			return false;
		}
		Function.Call(Hash.SET_ENTITY_ALPHA, h, Math.Max(0, num), false);
		return true;
	}

	public static bool OnScreen(Vector3 p, float r)
	{
		return Function.Call<bool>(Hash.IS_SPHERE_VISIBLE, p.X, p.Y, p.Z, r);
	}

	public static int FreeSeat(int veh, bool orDriver)
	{
		int num = Function.Call<int>(Hash.GET_VEHICLE_MAX_NUMBER_OF_PASSENGERS, veh);
		Vector3 position = Pos(Game.Player.Character.Handle);
		int num2 = -2;
		float num3 = float.MaxValue;
		for (int i = 0; i < num; i++)
		{
			if (Function.Call<bool>(Hash.IS_VEHICLE_SEAT_FREE, veh, i, false))
			{
				float num4 = SeatPos(veh, i).DistanceTo(position);
				if (num4 < num3)
				{
					num3 = num4;
					num2 = i;
				}
			}
		}
		if (num2 == -2 && orDriver && Function.Call<bool>(Hash.IS_VEHICLE_SEAT_FREE, veh, -1, false))
		{
			num2 = -1;
		}
		return num2;
	}

	private static Vector3 SeatPos(int veh, int seat)
	{
		if (seat >= 0 && seat < SeatBones.Length)
		{
			int num = Function.Call<int>(Hash.GET_ENTITY_BONE_INDEX_BY_NAME, veh, SeatBones[seat]);
			if (num != -1)
			{
				return Function.Call<Vector3>(Hash.GET_WORLD_POSITION_OF_ENTITY_BONE, veh, num);
			}
		}
		return Pos(veh);
	}

	public static int Occupant(int veh, int seat)
	{
		if (Function.Call<bool>(Hash.IS_VEHICLE_SEAT_FREE, veh, seat, false))
		{
			return 0;
		}
		return Function.Call<int>(Hash.GET_PED_IN_VEHICLE_SEAT, veh, seat, false);
	}

	public static int SeatOf(int veh, int ped)
	{
		int num = Function.Call<int>(Hash.GET_VEHICLE_MAX_NUMBER_OF_PASSENGERS, veh);
		for (int i = -1; i < num; i++)
		{
			if (Occupant(veh, i) == ped)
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
		Function.Call(Hash.SET_RELATIONSHIP_BETWEEN_GROUPS, 3, peerGroup, num);
		Function.Call(Hash.SET_RELATIONSHIP_BETWEEN_GROUPS, 3, num, peerGroup);
		return peerGroup;
	}

	private static int[] Groups(params string[] names)
	{
		int[] array = new int[names.Length];
		for (int i = 0; i < names.Length; i++)
		{
			array[i] = Joaat(names[i]);
		}
		return array;
	}

	public static void MirrorRelations(bool theyAreWanted)
	{
		int num = PeerGroup();
		int num2 = Joaat("PLAYER");
		int[] standingGroups = StandingGroups;
		foreach (int num3 in standingGroups)
		{
			int num4 = Function.Call<int>(Hash.GET_RELATIONSHIP_BETWEEN_GROUPS, num3, num2);
			int num5 = Function.Call<int>(Hash.GET_RELATIONSHIP_BETWEEN_GROUPS, num2, num3);
			if (num3 == CopGroup && theyAreWanted)
			{
				num4 = 5;
				num5 = 5;
			}
			Function.Call(Hash.SET_RELATIONSHIP_BETWEEN_GROUPS, num4, num3, num);
			Function.Call(Hash.SET_RELATIONSHIP_BETWEEN_GROUPS, num5, num, num3);
		}
	}

	public static void Repair(int veh)
	{
		Function.Call(Hash.SET_VEHICLE_FIXED, veh);
		Function.Call(Hash.SET_VEHICLE_DEFORMATION_FIXED, veh);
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

	private static void CallWithHandlePtr(Hash native, int handle)
	{
		IntPtr intPtr = Marshal.AllocHGlobal(8);
		try
		{
			Marshal.WriteInt64(intPtr, 0, handle);
			Function.Call(native, intPtr);
		}
		finally
		{
			Marshal.FreeHGlobal(intPtr);
		}
	}

	public static void DeleteEntity(int h)
	{
		if (Exists(h))
		{
			Puppets.Remove(h);
			Function.Call(Hash.FREEZE_ENTITY_POSITION, h, false);
			Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, h, false, true);
			CallWithHandlePtr(Hash.DELETE_ENTITY, h);
			if (Exists(h))
			{
				Function.Call(Hash.SET_ENTITY_VISIBLE, h, false, false);
				Function.Call(Hash.SET_ENTITY_COLLISION, h, false, false);
				CallWithHandlePtr(Hash.SET_ENTITY_AS_NO_LONGER_NEEDED, h);
			}
		}
	}

	public static void Release(int h)
	{
		if (Exists(h))
		{
			CallWithHandlePtr(Hash.SET_ENTITY_AS_NO_LONGER_NEEDED, h);
		}
	}

	public static bool HitByVehicle(int ped)
	{
		return Function.Call<bool>(Hash.HAS_ENTITY_BEEN_DAMAGED_BY_WEAPON, ped, RunOver, 0) || Function.Call<bool>(Hash.HAS_ENTITY_BEEN_DAMAGED_BY_WEAPON, ped, Rammed, 0);
	}

	public static void ClearHits(int ped)
	{
		Function.Call(Hash.CLEAR_ENTITY_LAST_DAMAGE_ENTITY, ped);
		Function.Call(Hash.CLEAR_ENTITY_LAST_WEAPON_DAMAGE, ped);
	}

	private static Vector3[] DentPoints(int veh)
	{
		int num = Function.Call<int>(Hash.GET_ENTITY_MODEL, veh);
		if (dentPoints.TryGetValue(num, out var value))
		{
			return value;
		}
		OutputArgument outputArgument = new OutputArgument();
		OutputArgument outputArgument2 = new OutputArgument();
		Function.Call(Hash.GET_MODEL_DIMENSIONS, num, outputArgument, outputArgument2);
		Vector3 result = outputArgument.GetResult<Vector3>();
		Vector3 result2 = outputArgument2.GetResult<Vector3>();
		float x = result.X * 0.9f;
		float x2 = result2.X * 0.9f;
		float y = result.Y * 0.9f;
		float y2 = result2.Y * 0.9f;
		float z = (result.Z + result2.Z) * 0.5f;
		value = new Vector3[8]
		{
			new Vector3(0f, y2, z),
			new Vector3(0f, y, z),
			new Vector3(x, 0f, z),
			new Vector3(x2, 0f, z),
			new Vector3(x, y2, z),
			new Vector3(x2, y2, z),
			new Vector3(x, y, z),
			new Vector3(x2, y, z)
		};
		dentPoints[num] = value;
		return value;
	}

	private static int DentCm(int veh, Vector3 p)
	{
		return Math.Min(255, (int)(Function.Call<Vector3>(Hash.GET_VEHICLE_DEFORMATION_AT_POS, veh, p.X, p.Y, p.Z).Length() * 100f));
	}

	public static VehDamage ReadDamage(int veh)
	{
		VehDamage vehDamage = new VehDamage();
		vehDamage.Engine = (short)Math.Max(-4000f, Math.Min(1000f, Function.Call<float>(Hash.GET_VEHICLE_ENGINE_HEALTH, veh)));
		vehDamage.Body = (short)Math.Max(0f, Math.Min(1000f, Function.Call<float>(Hash.GET_VEHICLE_BODY_HEALTH, veh)));
		for (int i = 0; i < 8; i++)
		{
			if (Function.Call<bool>(Hash.IS_VEHICLE_TYRE_BURST, veh, TyreIds[i], false))
			{
				vehDamage.Tyres |= (byte)(1 << i);
			}
			if (!Function.Call<bool>(Hash.IS_VEHICLE_WINDOW_INTACT, veh, i))
			{
				vehDamage.Windows |= (byte)(1 << i);
			}
			if (Function.Call<bool>(Hash.IS_VEHICLE_DOOR_DAMAGED, veh, i))
			{
				vehDamage.Doors |= (byte)(1 << i);
			}
		}
		Vector3[] array = DentPoints(veh);
		for (int j = 0; j < 8; j++)
		{
			vehDamage.Dents[j] = (byte)DentCm(veh, array[j]);
		}
		return vehDamage;
	}

	public static void ApplyDamage(int veh, VehDamage d, ref int dentAt)
	{
		if (d == null || veh == 0)
		{
			return;
		}
		int gameTime = Game.GameTime;
		if (gameTime < dentAt)
		{
			return;
		}
		dentAt = gameTime + 300;
		float num = Function.Call<float>(Hash.GET_VEHICLE_ENGINE_HEALTH, veh);
		float num2 = Function.Call<float>(Hash.GET_VEHICLE_BODY_HEALTH, veh);
		if (d.Engine >= 1000 && d.Body >= 1000 && d.Tyres == 0 && d.Windows == 0 && d.Doors == 0 && (num < 990f || num2 < 990f))
		{
			Function.Call(Hash.SET_VEHICLE_FIXED, veh);
			return;
		}
		if ((float)d.Engine < num - 5f)
		{
			Function.Call(Hash.SET_VEHICLE_ENGINE_HEALTH, veh, (float)d.Engine);
		}
		if ((float)d.Body < num2 - 5f)
		{
			Function.Call(Hash.SET_VEHICLE_BODY_HEALTH, veh, (float)d.Body);
		}
		for (int i = 0; i < 8; i++)
		{
			if ((d.Tyres & (1 << i)) != 0 && !Function.Call<bool>(Hash.IS_VEHICLE_TYRE_BURST, veh, TyreIds[i], false))
			{
				Function.Call(Hash.SET_VEHICLE_TYRE_BURST, veh, TyreIds[i], true, 1000f);
			}
			if ((d.Windows & (1 << i)) != 0 && Function.Call<bool>(Hash.IS_VEHICLE_WINDOW_INTACT, veh, i))
			{
				Function.Call(Hash.SMASH_VEHICLE_WINDOW, veh, i);
			}
			if ((d.Doors & (1 << i)) != 0 && !Function.Call<bool>(Hash.IS_VEHICLE_DOOR_DAMAGED, veh, i))
			{
				Function.Call(Hash.SET_VEHICLE_DOOR_BROKEN, veh, i, true);
			}
		}
		Vector3[] array = DentPoints(veh);
		for (int j = 0; j < 8; j++)
		{
			int num3 = d.Dents[j] - DentCm(veh, array[j]);
			if (num3 >= 5)
			{
				Function.Call(Hash.SET_VEHICLE_DAMAGE, veh, array[j].X, array[j].Y, array[j].Z, Math.Min(1000f, (float)num3 * 10f), 0.6f, true);
			}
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
		int num = blip;
		blip = 0;
		if (num != 0 && Function.Call<bool>(Hash.DOES_BLIP_EXIST, num))
		{
			CallWithHandlePtr(Hash.REMOVE_BLIP, num);
		}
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
			int num = ((!peds) ? Function.Call<int>(Hash.GET_PED_NEARBY_VEHICLES, ped, intPtr) : Function.Call<int>(Hash.GET_PED_NEARBY_PEDS, ped, intPtr, -1));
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
