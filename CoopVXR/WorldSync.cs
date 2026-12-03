using System;
using System.Collections.Generic;
using GTA;
using GTA.Math;
using GTA.Native;

public class WorldSync
{
	private class Borrowed
	{
		public int Local;

		public int DeadSince;
	}

	private class Pending
	{
		public int Key;

		public int At;
	}

	public class VehPuppet
	{
		public VehRec Rec;

		public int Seen;

		public int Handle;

		private int model;

		private bool exploded;

		private int dentAt;

		private bool entering;

		public void Update(int now)
		{
			VehRec rec = Rec;
			if (Handle != 0 && (!CoopUtil.Exists(Handle) || model != rec.Model))
			{
				Delete();
			}
			Vector3 rot = new Vector3(rec.Rx, rec.Ry, rec.Rz);
			Vector3 vector = new Vector3(rec.Vx, rec.Vy, rec.Vz);
			float num = (float)Math.Min(Math.Max(now - Seen, 0), 300) / 1000f;
			Vector3 pos = new Vector3(rec.Px, rec.Py, rec.Pz) + vector * num;
			if (Handle == 0)
			{
				int num2 = CoopUtil.CopyOf(rec.Id);
				if (num2 != 0 && Function.Call<int>(Hash.GET_ENTITY_MODEL, num2) == rec.Model)
				{
					Handle = num2;
					model = rec.Model;
					exploded = false;
				}
			}
			if (Handle == 0)
			{
				if (!Function.Call<bool>(Hash.IS_MODEL_IN_CDIMAGE, rec.Model))
				{
					return;
				}
				Function.Call(Hash.REQUEST_MODEL, rec.Model);
				if (!Function.Call<bool>(Hash.HAS_MODEL_LOADED, rec.Model))
				{
					return;
				}
				Handle = Function.Call<int>(Hash.CREATE_VEHICLE, rec.Model, pos.X, pos.Y, pos.Z, rot.Z, false, true, false);
				Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, rec.Model);
				if (Handle == 0)
				{
					return;
				}
				model = rec.Model;
				exploded = false;
				CoopUtil.Puppets.Add(Handle);
				CoopUtil.SetCopy(rec.Id, Handle);
				Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, Handle, true, true);
				Function.Call(Hash.SET_VEHICLE_COLOURS, Handle, (int)rec.Prim, (int)rec.Sec);
				Function.Call(Hash.SET_ENTITY_ROTATION, Handle, rot.X, rot.Y, rot.Z, 2, true);
			}
			if ((rec.Flags & 1) != 0)
			{
				if (!exploded)
				{
					exploded = true;
					Function.Call(Hash.EXPLODE_VEHICLE, Handle, true, false);
				}
				return;
			}
			int handle = Game.Player.Character.Handle;
			if (Function.Call<int>(Hash.GET_PED_IN_VEHICLE_SEAT, Handle, -1, false) == handle || Handle == CoopUtil.RemoteDrivenVeh)
			{
				return;
			}
			bool flag = Function.Call<int>(Hash.GET_VEHICLE_PED_IS_TRYING_TO_ENTER, handle) == Handle;
			if (flag != entering)
			{
				entering = flag;
				CoopUtil.Log((!flag) ? "vehicle copy entry over" : "getting into a vehicle copy: sync paused");
			}
			if (!flag)
			{
				CoopUtil.FollowVehicle(Handle, pos, rot, vector);
				CoopUtil.ApplyDamage(Handle, rec.Dmg, ref dentAt);
				bool flag2 = (rec.Flags & 2) != 0;
				if (flag2 != Function.Call<bool>(Hash.GET_IS_VEHICLE_ENGINE_RUNNING, Handle))
				{
					Function.Call(Hash.SET_VEHICLE_ENGINE_ON, Handle, flag2, true, true);
				}
				bool flag3 = (rec.Flags & 4) != 0;
				if (flag3 != Function.Call<bool>(Hash.IS_VEHICLE_SIREN_ON, Handle))
				{
					Function.Call(Hash.SET_VEHICLE_SIREN, Handle, flag3);
				}
			}
		}

		public void Delete()
		{
			if (Handle != 0)
			{
				int handle = Handle;
				Handle = 0;
				int handle2 = Game.Player.Character.Handle;
				if (handle != CoopUtil.RemoteDrivenVeh && (!CoopUtil.Exists(handle) || !Function.Call<bool>(Hash.IS_PED_IN_VEHICLE, handle2, handle, false)))
				{
					CoopUtil.ForgetCopy(handle);
					CoopUtil.Puppets.Remove(handle);
					CoopUtil.DeleteEntity(handle);
				}
			}
		}
	}

	public class NpcPuppet
	{
		public PedRec Rec;

		public int Seen;

		public int Handle;

		public HandState LentState;

		private int model;

		private int taskAt;

		private bool deadShown;

		private bool moving;

		private bool ragdollShown;

		private uint weapon;

		private string look = string.Empty;

		public void Adopt(int handle, PedRec rec, int now)
		{
			Handle = handle;
			Rec = rec;
			Seen = now;
			model = rec.Model;
			deadShown = false;
			weapon = 0u;
			look = string.Empty;
		}

		public void Update(int id, WorldSync world, Remote remote, CoopSession session, int now)
		{
			PedRec rec = Rec;
			if (Handle != 0 && (!CoopUtil.Exists(Handle) || model != rec.Model))
			{
				Delete();
			}
			Vector3 vector = new Vector3(rec.Vx, rec.Vy, rec.Vz);
			float num = (float)Math.Min(Math.Max(now - Seen, 0), 300) / 1000f;
			Vector3 vector2 = new Vector3(rec.Px, rec.Py, rec.Pz) + vector * num;
			bool flag = (rec.Flags & 1) != 0;
			bool flag2 = (rec.Flags & 2) != 0;
			int num2 = (flag2 ? world.VehicleFor(rec, remote) : 0);
			if (Handle == 0)
			{
				if (LentState != null || flag || (flag2 && (num2 == 0 || !Function.Call<bool>(Hash.IS_VEHICLE_SEAT_FREE, num2, (int)rec.Seat, false))) || !Function.Call<bool>(Hash.IS_MODEL_IN_CDIMAGE, rec.Model))
				{
					return;
				}
				Function.Call(Hash.REQUEST_MODEL, rec.Model);
				if (!Function.Call<bool>(Hash.HAS_MODEL_LOADED, rec.Model))
				{
					return;
				}
				Handle = ((!flag2) ? Function.Call<int>(Hash.CREATE_PED, 4, rec.Model, vector2.X, vector2.Y, vector2.Z, rec.Heading, false, true) : Function.Call<int>(Hash.CREATE_PED_INSIDE_VEHICLE, num2, 4, rec.Model, (int)rec.Seat, false, true));
				Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, rec.Model);
				if (Handle == 0)
				{
					return;
				}
				model = rec.Model;
				deadShown = false;
				weapon = 0u;
				look = string.Empty;
				MakePuppet(Handle);
			}
			if (flag)
			{
				if (!deadShown)
				{
					deadShown = true;
					Function.Call(Hash.SET_ENTITY_HEALTH, Handle, 0, 0, 0);
				}
				return;
			}
			string text = string.Empty;
			for (int i = 0; i < 12; i++)
			{
				string text2 = text;
				text = text2 + rec.Draw[i] + "." + rec.Tex[i] + ",";
			}
			if (text != look)
			{
				look = text;
				for (int j = 0; j < 12; j++)
				{
					Function.Call(Hash.SET_PED_COMPONENT_VARIATION, Handle, j, (int)rec.Draw[j], (int)rec.Tex[j], 0);
				}
			}
			if (rec.Weapon != weapon)
			{
				weapon = rec.Weapon;
				if (weapon != Unarmed)
				{
					Function.Call(Hash.REQUEST_WEAPON_ASSET, weapon, 31, 0);
					Function.Call(Hash.GIVE_WEAPON_TO_PED, Handle, weapon, 9999, false, true);
					Function.Call(Hash.SET_CURRENT_PED_WEAPON, Handle, weapon, true);
				}
			}
			CheckHits(id, world, session, now);
			if (flag2)
			{
				int num3 = num2;
				bool flag3 = num3 != 0 && Function.Call<int>(Hash.GET_PED_IN_VEHICLE_SEAT, num3, (int)rec.Seat, false) == Handle;
				if (!flag3 && num3 != 0 && Function.Call<bool>(Hash.IS_VEHICLE_SEAT_FREE, num3, (int)rec.Seat, false))
				{
					Function.Call(Hash.SET_PED_INTO_VEHICLE, Handle, num3, (int)rec.Seat);
					flag3 = true;
				}
				Function.Call(Hash.SET_ENTITY_VISIBLE, Handle, flag3, false);
				Function.Call(Hash.SET_ENTITY_COLLISION, Handle, flag3, true);
				return;
			}
			if (!Function.Call<bool>(Hash.IS_ENTITY_VISIBLE, Handle))
			{
				Function.Call(Hash.SET_ENTITY_VISIBLE, Handle, true, false);
				Function.Call(Hash.SET_ENTITY_COLLISION, Handle, true, true);
			}
			if (Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, Handle, false))
			{
				Function.Call(Hash.TASK_LEAVE_ANY_VEHICLE, Handle, 0, 16);
			}
			Vector3 vector3 = CoopUtil.Pos(Handle);
			Vector3 vector4 = vector2 - vector3;
			if (vector4.Length() > 6f)
			{
				Function.Call(Hash.SET_ENTITY_COORDS_NO_OFFSET, Handle, vector2.X, vector2.Y, vector2.Z, false, false, false);
				Function.Call(Hash.SET_ENTITY_HEADING, Handle, rec.Heading);
				return;
			}
			if ((rec.Flags & 0x10) != 0)
			{
				Function.Call(Hash.SET_PED_CAN_RAGDOLL, Handle, true);
				if (!Function.Call<bool>(Hash.IS_PED_RAGDOLL, Handle))
				{
					Function.Call(Hash.SET_PED_TO_RAGDOLL, Handle, 1000, 1000, 0, false, false, false);
				}
				Function.Call(Hash.RESET_PED_RAGDOLL_TIMER, Handle);
				ragdollShown = true;
				moving = false;
				return;
			}
			if (ragdollShown)
			{
				ragdollShown = false;
				Function.Call(Hash.SET_PED_CAN_RAGDOLL, Handle, false);
			}
			float num4 = new Vector2(vector.X, vector.Y).Length();
			bool flag4 = num4 > 0.3f;
			if (flag4 && (now >= taskAt || !moving))
			{
				Vector3 vector5 = vector2 + new Vector3(vector.X, vector.Y, 0f);
				float num5 = ((num4 < 2.5f) ? 1f : ((!(num4 < 5.5f)) ? 3f : 2f));
				Function.Call(Hash.TASK_GO_STRAIGHT_TO_COORD, Handle, vector5.X, vector5.Y, vector5.Z, num5, -1, rec.Heading, 0f);
				taskAt = now + 300;
			}
			else if (!flag4 && moving)
			{
				Function.Call(Hash.CLEAR_PED_TASKS, Handle);
			}
			moving = flag4;
			if (flag4 || vector4.Length() > 0.5f)
			{
				float z = Function.Call<Vector3>(Hash.GET_ENTITY_VELOCITY, Handle).Z;
				Function.Call(Hash.SET_ENTITY_VELOCITY, Handle, vector.X + vector4.X * 2f, vector.Y + vector4.Y * 2f, z);
			}
			else
			{
				Function.Call(Hash.SET_ENTITY_HEADING, Handle, rec.Heading);
			}
		}

		private void CheckHits(int id, WorldSync world, CoopSession session, int now)
		{
			int num = Function.Call<int>(Hash.GET_ENTITY_HEALTH, Handle);
			if (num < 5000)
			{
				if (CoopUtil.MeleeByLocal(Handle, now))
				{
					world.MeleeHit(session, now, id, 5000 - num, LentState == null);
				}
				CoopUtil.ClearHits(Handle);
				Function.Call(Hash.SET_ENTITY_HEALTH, Handle, 5000, 0, 0);
			}
		}

		public void Shoot(uint w, Vector3 target)
		{
			if (Handle != 0 && CoopUtil.Exists(Handle))
			{
				CoopUtil.ShowShot(Handle, w, target, withDamage: true);
			}
		}

		public void Delete()
		{
			if (Handle != 0)
			{
				int handle = Handle;
				Handle = 0;
				CoopUtil.Puppets.Remove(handle);
				CoopUtil.DeleteEntity(handle);
			}
		}
	}

	private const int SendEveryMs = 100;

	private const int StaleMs = 1500;

	private const int SuppressEveryMs = 500;

	private const int MaxCenters = 16;

	private const int HealthBuffer = 5000;

	private static readonly uint Unarmed = 2725352035u;

	private const int HeadBone = 31086;

	private const float Margin = 5f;

	private const float ContactRadius = 1.2f;

	private const float TouchRadius = 1.5f;

	private const int ClaimsPerTick = 4;

	private const int HandoverDelayMs = 150;

	private const int ClaimTimeoutMs = 1000;

	private const int CooldownMs = 3000;

	private const int TieMs = 500;

	private const int EngagedMs = 3000;

	private const int DeadReturnMs = 30000;

	private const int RefusedMs = 1000;

	private const float HeadRadius = 0.25f;

	private const int HeadshotDamage = 1000;

	private readonly Dictionary<int, NpcPuppet> peds = new Dictionary<int, NpcPuppet>();

	private readonly Dictionary<int, VehPuppet> vehs = new Dictionary<int, VehPuppet>();

	private readonly List<int> sentPeds = new List<int>();

	private int nextSend;

	private int nextSuppress;

	private bool shared;

	private bool dispatchOff;

	private bool isHost;

	private readonly List<int> kept = new List<int>();

	private readonly Dictionary<int, NpcPuppet> lent = new Dictionary<int, NpcPuppet>();

	private readonly Dictionary<int, Borrowed> borrowed = new Dictionary<int, Borrowed>();

	private readonly Dictionary<int, int> borrowedByLocal = new Dictionary<int, int>();

	private readonly Dictionary<int, int> touched = new Dictionary<int, int>();

	private readonly Dictionary<int, int> cooldown = new Dictionary<int, int>();

	private readonly Dictionary<int, int> claimsOut = new Dictionary<int, int>();

	private readonly Dictionary<int, int> refused = new Dictionary<int, int>();

	private int shotsTotal;

	private int shotsTheirPed;

	private int shotsPlayer;

	private int shotsOurs;

	private int nextShotLog;

	private float shotsNearest = -1f;

	private readonly List<Pending> pendingOut = new List<Pending>();

	public const byte FYourVehicle = 8;

	private float Radius => CoopSettings.Num("WorldRadius", 150f);

	public int Count => peds.Count + vehs.Count;

	public void Send(int now, CoopSession session, Remote remote, bool isHost)
	{
		this.isHost = isHost;
		PlayerState playerState = remote?.Latest;
		int handle = Game.Player.Character.Handle;
		if (playerState == null)
		{
			shared = false;
			return;
		}
		Vector3 vector = new Vector3(playerState.Px, playerState.Py, playerState.Pz);
		float num = CoopUtil.Pos(handle).DistanceTo(vector);
		bool flag = shared;
		shared = ((!shared) ? (num <= Radius) : (num <= Radius + 20f));
		if (flag && !shared && !isHost && borrowed.Count > 0)
		{
			ReturnAll(session, now, "apart");
		}
		for (int i = 0; i < sentPeds.Count; i++)
		{
			int num2 = sentPeds[i];
			if (CoopUtil.Exists(num2) && Function.Call<bool>(Hash.IS_PED_SHOOTING, num2))
			{
				OutputArgument outputArgument = new OutputArgument();
				Vector3 vector2 = ((!Function.Call<bool>(Hash.GET_PED_LAST_WEAPON_IMPACT_COORD, num2, outputArgument)) ? (CoopUtil.Pos(num2) + Function.Call<Vector3>(Hash.GET_ENTITY_FORWARD_VECTOR, num2) * 30f) : outputArgument.GetResult<Vector3>());
				uint weapon = (uint)Function.Call<int>(Hash.GET_SELECTED_PED_WEAPON, num2);
				int value;
				bool flag2 = borrowedByLocal.TryGetValue(num2, out value);
				session.Send(CoopSession.EntityShotPacket((!flag2) ? num2 : value, flag2, weapon, vector2.X, vector2.Y, vector2.Z));
			}
		}
		if (now < nextSend)
		{
			return;
		}
		nextSend = now + 100;
		List<int> list = new List<int>(sentPeds);
		sentPeds.Clear();
		if (!shared)
		{
			return;
		}
		int num3 = (Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, handle, false) ? Function.Call<int>(Hash.GET_VEHICLE_PED_IS_IN, handle, false) : 0);
		int num4 = (int)CoopSettings.Num("MaxPeds", 40f);
		int max = (int)CoopSettings.Num("MaxVehicles", 30f);
		try
		{
			Migrate(now, session, handle, num3, vector, list);
		}
		catch (Exception ex)
		{
			CoopUtil.Log("ownership error: " + ex.GetType().Name + ": " + ex.Message);
		}
		List<int> list2 = new List<int>();
		List<int> list3 = new List<int>();
		List<int> list4 = new List<int>();
		list4.Add(handle);
		list4.Add(remote.PedHandle);
		List<int> list5 = list4;
		float num5 = Radius * Radius;
		for (int j = 0; j < list5.Count && j < 16; j++)
		{
			int num6 = list5[j];
			if (!CoopUtil.Exists(num6))
			{
				continue;
			}
			foreach (int item in CoopUtil.NearbyVehicles(num6))
			{
				if (!list2.Contains(item))
				{
					list2.Add(item);
				}
			}
			foreach (int item2 in CoopUtil.NearbyPeds(num6))
			{
				if (!list3.Contains(item2))
				{
					list3.Add(item2);
					if (list5.Count < 16 && CoopUtil.Pos(item2).DistanceToSquared(vector) <= num5)
					{
						list5.Add(item2);
					}
				}
			}
		}
		foreach (int item3 in list)
		{
			if (!list3.Contains(item3))
			{
				list3.Add(item3);
			}
		}
		List<VehRec> list6 = new List<VehRec>();
		HashSet<int> hashSet = new HashSet<int>();
		foreach (int item4 in Nearest(list2, vector, max))
		{
			if (item4 == num3 || CoopUtil.Puppets.Contains(item4) || (!isHost && !JoinerOwnsVehicle(item4)))
			{
				continue;
			}
			int num7 = Function.Call<int>(Hash.GET_PED_IN_VEHICLE_SEAT, item4, -1, false);
			if (num7 != 0 && CoopUtil.Puppets.Contains(num7))
			{
				continue;
			}
			list6.Add(VehRecord(item4));
			hashSet.Add(item4);
			int num8 = Function.Call<int>(Hash.GET_VEHICLE_MAX_NUMBER_OF_PASSENGERS, item4);
			for (int k = -1; k < num8; k++)
			{
				int num9 = Function.Call<int>(Hash.GET_PED_IN_VEHICLE_SEAT, item4, k, false);
				if (num9 != 0 && !list3.Contains(num9))
				{
					list3.Add(num9);
				}
			}
		}
		List<PedRec> list7 = new List<PedRec>();
		foreach (KeyValuePair<int, Borrowed> item5 in borrowed)
		{
			if (list7.Count >= num4)
			{
				break;
			}
			int local = item5.Value.Local;
			if (CoopUtil.Exists(local))
			{
				PedRec pedRec = PedRecord(local, num3, remote, hashSet);
				if (pedRec != null)
				{
					pedRec.Id = item5.Key;
					pedRec.Flags |= 64;
					list7.Add(pedRec);
					sentPeds.Add(local);
				}
			}
		}
		foreach (int item6 in Nearest(list3, vector, num4))
		{
			if (list7.Count >= num4)
			{
				break;
			}
			if (item6 == handle || CoopUtil.Puppets.Contains(item6) || borrowedByLocal.ContainsKey(item6) || Function.Call<bool>(Hash.IS_PED_A_PLAYER, item6) || (!isHost && !JoinerOwnsPed(item6)))
			{
				continue;
			}
			PedRec pedRec2 = PedRecord(item6, num3, remote, hashSet);
			if (pedRec2 != null)
			{
				if (!isHost || JoinerOwnsPed(item6))
				{
					pedRec2.Flags |= 32;
				}
				list7.Add(pedRec2);
				sentPeds.Add(item6);
			}
		}
		foreach (byte[] item7 in CoopSession.EntityPackets(list7, list6))
		{
			session.Send(item7);
		}
	}

	private List<int> Nearest(List<int> all, Vector3 to, int max)
	{
		List<int> list = new List<int>();
		List<float> list2 = new List<float>();
		float num = Radius * Radius;
		foreach (int item in all)
		{
			if (!CoopUtil.Exists(item))
			{
				continue;
			}
			float num2 = CoopUtil.Pos(item).DistanceToSquared(to);
			if (!(num2 > num))
			{
				int i;
				for (i = 0; i < list2.Count && list2[i] <= num2; i++)
				{
				}
				list.Insert(i, item);
				list2.Insert(i, num2);
			}
		}
		if (list.Count > max)
		{
			list.RemoveRange(max, list.Count - max);
		}
		return list;
	}

	private static bool IsLaw(int ped)
	{
		int num = Function.Call<int>(Hash.GET_PED_TYPE, ped);
		return num == 6 || num == 27 || num == 29;
	}

	private static bool JoinerOwnsPed(int h)
	{
		return Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, h) || IsLaw(h);
	}

	private static bool JoinerOwnsVehicle(int h)
	{
		if (Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, h))
		{
			return true;
		}
		if (Function.Call<int>(Hash.GET_VEHICLE_CLASS, h) == 18)
		{
			return true;
		}
		int num = Function.Call<int>(Hash.GET_PED_IN_VEHICLE_SEAT, h, -1, false);
		return num != 0 && IsLaw(num);
	}

	private static VehRec VehRecord(int h)
	{
		VehRec vehRec = new VehRec();
		vehRec.Id = h;
		vehRec.Model = Function.Call<int>(Hash.GET_ENTITY_MODEL, h);
		Vector3 vector = CoopUtil.Pos(h);
		Vector3 vector2 = Function.Call<Vector3>(Hash.GET_ENTITY_ROTATION, h, 2);
		Vector3 vector3 = Function.Call<Vector3>(Hash.GET_ENTITY_VELOCITY, h);
		vehRec.Px = vector.X;
		vehRec.Py = vector.Y;
		vehRec.Pz = vector.Z;
		vehRec.Rx = vector2.X;
		vehRec.Ry = vector2.Y;
		vehRec.Rz = vector2.Z;
		vehRec.Vx = vector3.X;
		vehRec.Vy = vector3.Y;
		vehRec.Vz = vector3.Z;
		OutputArgument outputArgument = new OutputArgument();
		OutputArgument outputArgument2 = new OutputArgument();
		Function.Call(Hash.GET_VEHICLE_COLOURS, h, outputArgument, outputArgument2);
		vehRec.Prim = (byte)outputArgument.GetResult<int>();
		vehRec.Sec = (byte)outputArgument2.GetResult<int>();
		byte b = 0;
		if (CoopUtil.Dead(h))
		{
			b |= 1;
		}
		if (Function.Call<bool>(Hash.GET_IS_VEHICLE_ENGINE_RUNNING, h))
		{
			b |= 2;
		}
		if (Function.Call<bool>(Hash.IS_VEHICLE_SIREN_ON, h))
		{
			b |= 4;
		}
		vehRec.Flags = b;
		vehRec.Dmg = CoopUtil.ReadDamage(h);
		return vehRec;
	}

	private static PedRec PedRecord(int h, int myVeh, Remote remote, HashSet<int> sentVehs)
	{
		PedRec pedRec = BasicRecord(h);
		if (Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, h, false))
		{
			int num = Function.Call<int>(Hash.GET_VEHICLE_PED_IS_IN, h, false);
			if (num != 0)
			{
				int num2 = CoopUtil.OwnerOf(num);
				if (num2 != 0)
				{
					pedRec.Flags |= 10;
					pedRec.VehId = num2;
				}
				else
				{
					if (num != myVeh && !sentVehs.Contains(num))
					{
						return null;
					}
					pedRec.Flags |= 2;
					pedRec.VehId = num;
				}
				pedRec.Seat = (sbyte)CoopUtil.SeatOf(num, h);
			}
		}
		return pedRec;
	}

	private static PedRec BasicRecord(int h)
	{
		PedRec pedRec = new PedRec();
		pedRec.Id = h;
		pedRec.Model = Function.Call<int>(Hash.GET_ENTITY_MODEL, h);
		Vector3 vector = CoopUtil.Pos(h);
		Vector3 vector2 = Function.Call<Vector3>(Hash.GET_ENTITY_VELOCITY, h);
		pedRec.Px = vector.X;
		pedRec.Py = vector.Y;
		pedRec.Pz = vector.Z;
		pedRec.Vx = vector2.X;
		pedRec.Vy = vector2.Y;
		pedRec.Vz = vector2.Z;
		pedRec.Heading = Function.Call<float>(Hash.GET_ENTITY_HEADING, h);
		pedRec.Health = (short)Math.Min(Function.Call<int>(Hash.GET_ENTITY_HEALTH, h), 32767);
		pedRec.Weapon = (uint)Function.Call<int>(Hash.GET_SELECTED_PED_WEAPON, h);
		byte b = 0;
		if (CoopUtil.Dead(h))
		{
			b |= 1;
		}
		if (Function.Call<bool>(Hash.IS_PED_RAGDOLL, h))
		{
			b |= 0x10;
		}
		for (int i = 0; i < 12; i++)
		{
			pedRec.Draw[i] = (byte)Math.Min(255, Function.Call<int>(Hash.GET_PED_DRAWABLE_VARIATION, h, i));
			pedRec.Tex[i] = (byte)Math.Min(255, Function.Call<int>(Hash.GET_PED_TEXTURE_VARIATION, h, i));
		}
		pedRec.Flags = b;
		return pedRec;
	}

	private bool Recently(Dictionary<int, int> d, int key, int ms, int now)
	{
		int value;
		return d.TryGetValue(key, out value) && now - value < ms;
	}

	private bool Refused(int key, int now)
	{
		int value;
		return refused.TryGetValue(key, out value) && now < value;
	}

	private bool Cooling(int key, int now)
	{
		int value;
		return cooldown.TryGetValue(key, out value) && now < value;
	}

	private void Migrate(int now, CoopSession session, int me, int myVeh, Vector3 other, List<int> previous)
	{
		Vector3 mine = CoopUtil.Pos(me);
		int num = 0;
		if (isHost)
		{
			foreach (int previou in previous)
			{
				if (CoopUtil.Exists(previou) && !CoopUtil.Puppets.Contains(previou) && Touching(previou, mine, myVeh))
				{
					touched[previou] = now;
				}
			}
			{
				foreach (KeyValuePair<int, NpcPuppet> item in lent)
				{
					if (num >= 4)
					{
						break;
					}
					int key = item.Key;
					if (!claimsOut.ContainsKey(key) && !Refused(key, now) && CoopUtil.Exists(key) && !CoopUtil.Dead(key))
					{
						Vector3 position = CoopUtil.Pos(key);
						byte b = 0;
						if (Touching(key, mine, myVeh))
						{
							b = 3;
						}
						else if (mine.DistanceTo(position) + 5f < other.DistanceTo(position) && !Cooling(key, now))
						{
							b = 1;
						}
						if (b != 0)
						{
							SendClaim(session, now, key, b, 0, 0u, Vector3.Zero);
							num++;
						}
					}
				}
				return;
			}
		}
		foreach (int item2 in new List<int>(this.borrowed.Keys))
		{
			Borrowed borrowed = this.borrowed[item2];
			if (!CoopUtil.Exists(borrowed.Local))
			{
				this.borrowed.Remove(item2);
				borrowedByLocal.Remove(borrowed.Local);
				session.Send(CoopSession.HandoverPacket(item2, 2, new HandState()));
				CoopUtil.Log("ped " + item2 + " we took over is gone: told the host");
			}
			else if (CoopUtil.Dead(borrowed.Local))
			{
				if (borrowed.DeadSince == 0)
				{
					borrowed.DeadSince = now;
				}
				else if (now - borrowed.DeadSince > 30000)
				{
					this.borrowed.Remove(item2);
					borrowedByLocal.Remove(borrowed.Local);
					session.Send(CoopSession.HandoverPacket(item2, 2, ReadState(borrowed.Local)));
					CoopUtil.Release(borrowed.Local);
					CoopUtil.Log("ped " + item2 + " we took over is dead: body handed back");
				}
			}
			else if (Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, borrowed.Local, true))
			{
				Return(session, now, item2, keep: true, "it got into a vehicle (vehicles stay the host's)");
			}
			else if (Touching(borrowed.Local, mine, myVeh))
			{
				touched[item2] = now;
			}
		}
		foreach (KeyValuePair<int, NpcPuppet> ped in peds)
		{
			if (num >= 4)
			{
				break;
			}
			int key2 = ped.Key;
			NpcPuppet value = ped.Value;
			if (Migratable(value) && !claimsOut.ContainsKey(key2) && !Refused(key2, now))
			{
				Vector3 position2 = CoopUtil.Pos(value.Handle);
				byte b2 = 0;
				if (Touching(value.Handle, mine, myVeh))
				{
					b2 = 3;
				}
				else if (mine.DistanceTo(position2) + 5f < other.DistanceTo(position2) && !Cooling(key2, now))
				{
					b2 = 1;
				}
				if (b2 != 0)
				{
					SendClaim(session, now, key2, b2, 0, 0u, Vector3.Zero);
					num++;
				}
			}
		}
	}

	private static bool Shootable(NpcPuppet p)
	{
		return p.Handle != 0 && p.Rec != null && (p.Rec.Flags & 1) == 0 && CoopUtil.Exists(p.Handle);
	}

	private static bool Migratable(NpcPuppet p)
	{
		if (p.Handle == 0 || p.Rec == null || !CoopUtil.Exists(p.Handle))
		{
			return false;
		}
		return (p.Rec.Flags & 0x23) == 0;
	}

	private static bool Touching(int ped, Vector3 mine, int myVeh)
	{
		if (CoopUtil.Pos(ped).DistanceTo(mine) <= 1.2f)
		{
			return true;
		}
		return myVeh != 0 && Function.Call<bool>(Hash.IS_ENTITY_TOUCHING_ENTITY, myVeh, ped);
	}

	private void SendClaim(CoopSession session, int now, int key, byte reason, ushort seq, uint weapon, Vector3 at)
	{
		SendClaim(session, now, key, reason, seq, weapon, at, 0, head: false, !isHost);
	}

	private void SendClaim(CoopSession session, int now, int key, byte reason, ushort seq, uint weapon, Vector3 at, short damage, bool head, bool yours)
	{
		if (damage > 0 || !claimsOut.ContainsKey(key))
		{
			claimsOut[key] = now + 1000;
			touched[key] = now;
			session.Send(CoopSession.ClaimPacket(key, reason, seq, weapon, at.X, at.Y, at.Z, damage, head, yours));
			CoopUtil.Log("claim sent for ped " + key + " (" + ReasonText(reason) + ((damage <= 0) ? string.Empty : (", hit " + damage + ((!head) ? string.Empty : " head"))) + ")");
		}
	}

	public void MeleeHit(CoopSession session, int now, int key, int damage, bool yours)
	{
		if (shared && damage > 0)
		{
			SendClaim(session, now, key, 3, 0, Unarmed, CoopUtil.Pos(Game.Player.Character.Handle), (short)Math.Min(damage, 32767), head: false, yours);
		}
	}

	private static string ReasonText(byte reason)
	{
		return reason switch
		{
			1 => "nearer", 
			2 => "shot", 
			3 => "touched", 
			_ => "?", 
		};
	}

	public bool LocalShot(int now, CoopSession session, ushort seq, uint weapon, Vector3 at, Remote remote)
	{
		shotsTotal++;
		LogShots(now);
		if (!shared)
		{
			return false;
		}
		int num = 0;
		int ped = 0;
		bool yours = false;
		float num2 = 1.5f;
		float num3 = float.MaxValue;
		bool flag = false;
		if (isHost)
		{
			foreach (int sentPed in sentPeds)
			{
				if (CoopUtil.Exists(sentPed))
				{
					float num4 = CoopUtil.Pos(sentPed).DistanceTo(at);
					if (num4 < num3)
					{
						num3 = num4;
					}
					if (num4 <= 1.5f)
					{
						touched[sentPed] = now;
						flag = true;
					}
				}
			}
			foreach (KeyValuePair<int, NpcPuppet> item in lent)
			{
				if (CoopUtil.Exists(item.Key) && !CoopUtil.Dead(item.Key))
				{
					float num5 = Math.Min(CoopUtil.Pos(item.Key).DistanceTo(at), BoneDistance(item.Key, at));
					if (num5 < num3)
					{
						num3 = num5;
					}
					if (num5 <= num2)
					{
						num2 = num5;
						num = item.Key;
						ped = item.Key;
						yours = false;
					}
				}
			}
			foreach (KeyValuePair<int, NpcPuppet> ped2 in peds)
			{
				if (Shootable(ped2.Value))
				{
					float num6 = Math.Min(CoopUtil.Pos(ped2.Value.Handle).DistanceTo(at), BoneDistance(ped2.Value.Handle, at));
					if (num6 < num3)
					{
						num3 = num6;
					}
					if (num6 <= num2)
					{
						num2 = num6;
						num = ped2.Key;
						ped = ped2.Value.Handle;
						yours = true;
					}
				}
			}
		}
		else
		{
			foreach (KeyValuePair<int, Borrowed> item2 in borrowed)
			{
				if (CoopUtil.Exists(item2.Value.Local))
				{
					float num7 = CoopUtil.Pos(item2.Value.Local).DistanceTo(at);
					if (num7 < num3)
					{
						num3 = num7;
					}
					if (num7 <= 1.5f)
					{
						touched[item2.Key] = now;
						flag = true;
					}
				}
			}
			foreach (KeyValuePair<int, NpcPuppet> ped3 in peds)
			{
				if (Shootable(ped3.Value))
				{
					float num8 = Math.Min(CoopUtil.Pos(ped3.Value.Handle).DistanceTo(at), BoneDistance(ped3.Value.Handle, at));
					if (num8 < num3)
					{
						num3 = num8;
					}
					if (num8 <= num2)
					{
						num2 = num8;
						num = ped3.Key;
						ped = ped3.Value.Handle;
						yours = true;
					}
				}
			}
		}
		if (num3 < float.MaxValue && (shotsNearest < 0f || num3 < shotsNearest))
		{
			shotsNearest = num3;
		}
		int num9 = remote?.PedHandle ?? 0;
		if (num9 != 0 && CoopUtil.Exists(num9))
		{
			float num10 = Math.Min(CoopUtil.Pos(num9).DistanceTo(at), BoneDistance(num9, at));
			if (num10 <= 1.5f && num10 < num2)
			{
				bool flag2 = IsHead(num9, at);
				short num11 = WeaponDamage(weapon);
				session.Send(CoopSession.HitPacket(seq, weapon, at.X, at.Y, at.Z, num11, flag2));
				shotsPlayer++;
				CoopUtil.Log("shot hit the other player (" + num11 + ((!flag2) ? string.Empty : ", head") + ")");
				return true;
			}
		}
		if (num == 0)
		{
			if (flag)
			{
				shotsOurs++;
			}
			return false;
		}
		bool flag3 = IsHead(ped, at);
		SendClaim(session, now, num, 2, seq, weapon, at, (short)((!flag3) ? WeaponDamage(weapon) : 1000), flag3, yours);
		shotsTheirPed++;
		return true;
	}

	private void LogShots(int now)
	{
		if (now >= nextShotLog)
		{
			if (nextShotLog != 0)
			{
				CoopUtil.Log("shots in the last 5 s: " + shotsTotal + " (on their peds " + shotsTheirPed + ", on the other player " + shotsPlayer + ", on our peds " + shotsOurs + ((!(shotsNearest >= 0f)) ? string.Empty : (", nearest ped " + shotsNearest.ToString("0.0") + " m")) + ((!shared) ? ", not in the shared area" : string.Empty) + ")");
			}
			nextShotLog = now + 5000;
			shotsTotal = (shotsTheirPed = (shotsPlayer = (shotsOurs = 0)));
			shotsNearest = -1f;
		}
	}

	private static short WeaponDamage(uint weapon)
	{
		int val = (int)Math.Round(Function.Call<float>(Hash.GET_WEAPON_DAMAGE, weapon, 0));
		return (short)Math.Max(1, Math.Min(32767, val));
	}

	private static bool IsHead(int ped, Vector3 at)
	{
		return Function.Call<Vector3>(Hash.GET_PED_BONE_COORDS, ped, 31086, 0f, 0f, 0f).DistanceTo(at) <= 0.25f;
	}

	private static float BoneDistance(int ped, Vector3 at)
	{
		float num = float.MaxValue;
		int[] array = new int[3] { 31086, 24818, 11816 };
		foreach (int num2 in array)
		{
			num = Math.Min(num, Function.Call<Vector3>(Hash.GET_PED_BONE_COORDS, ped, num2, 0f, 0f, 0f).DistanceTo(at));
		}
		return num;
	}

	public void OnClaim(Msg m, CoopSession session, Remote remote, int now)
	{
		int id = m.Id;
		if (m.HitDamage > 0 && (m.Seq == 0 || remote == null || remote.MarkShot(m.Seq)))
		{
			int num = ((isHost || m.Yours) ? id : 0);
			if (!isHost && !m.Yours && borrowed.TryGetValue(id, out var value))
			{
				num = value.Local;
			}
			if (m.Seq != 0)
			{
				remote?.ShowBullet(m.Weapon, new Vector3(m.X, m.Y, m.Z));
			}
			if (num != 0 && CoopUtil.Exists(num) && !CoopUtil.Puppets.Contains(num))
			{
				int num2 = Function.Call<int>(Hash.GET_ENTITY_HEALTH, num);
				CoopUtil.ApplyHit(num, m.HitDamage, m.Weapon, m.Reason == 3);
				CoopUtil.Log("their hit on ped " + id + " (" + ReasonText(m.Reason) + "): " + m.HitDamage + ((!m.Head) ? string.Empty : " head") + ", health " + num2 + " -> " + Function.Call<int>(Hash.GET_ENTITY_HEALTH, num));
			}
		}
		foreach (Pending item in pendingOut)
		{
			if (item.Key == id)
			{
				return;
			}
		}
		string text = null;
		if (isHost)
		{
			if (!CoopUtil.Exists(id))
			{
				text = "it's gone";
			}
			else if (lent.ContainsKey(id))
			{
				text = "it's already theirs";
			}
			else if (CoopUtil.Puppets.Contains(id))
			{
				text = "it's one of their puppets";
			}
			else if (CoopUtil.Dead(id))
			{
				text = "it's dead";
			}
			else if (Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, id, true))
			{
				text = "it's in a vehicle";
			}
			else if (Function.Call<bool>(Hash.IS_PED_A_PLAYER, id))
			{
				text = "it's a player";
			}
			else if (JoinerOwnsPed(id))
			{
				text = "it's a cop or a mission ped";
			}
			else if (Recently(touched, id, 500, now))
			{
				text = "we touched it too (the host keeps ties)";
			}
			else if (m.Reason == 1 && Recently(touched, id, 3000, now))
			{
				text = "we're using it";
			}
		}
		else if (m.Yours)
		{
			text = "it's ours and never changes owner (a cop or mission ped)";
		}
		else if (!borrowed.ContainsKey(id))
		{
			text = "we don't have it";
		}
		else if (m.Reason == 1 && Recently(touched, id, 3000, now))
		{
			text = "we're using it";
		}
		if (text != null)
		{
			session.Send(CoopSession.HandoverPacket(id, 0, null));
			CoopUtil.Log("claim for ped " + id + " (" + ReasonText(m.Reason) + ") refused: " + text);
		}
		else
		{
			pendingOut.Add(new Pending
			{
				Key = id,
				At = now + 150
			});
			CoopUtil.Log("claim for ped " + id + " (" + ReasonText(m.Reason) + ") accepted: handing over in " + 150 + " ms");
		}
	}

	public void OnHandover(Msg m, CoopSession session, int now)
	{
		int id = m.Id;
		claimsOut.Remove(id);
		if (m.Result == 0)
		{
			refused[id] = now + 1000;
			CoopUtil.Log("claim for ped " + id + " refused by the other player");
			return;
		}
		cooldown[id] = now + 3000;
		NpcPuppet value2;
		if (isHost)
		{
			if (!lent.TryGetValue(id, out var value))
			{
				CoopUtil.Log("ped " + id + " handed back but it isn't lent (ignored)");
				return;
			}
			lent.Remove(id);
			if (m.Result == 2 && (m.Hand.Flags & 1) == 0)
			{
				CoopUtil.Puppets.Remove(id);
				CoopUtil.DeleteEntity(id);
				CoopUtil.Log("ped " + id + " is gone on the joiner's side: removed here");
				return;
			}
			HandState hand = m.Hand;
			hand.MaxHealth = value.LentState.MaxHealth;
			hand.Group = value.LentState.Group;
			MakeReal(id, hand);
			CoopUtil.Release(id);
			touched[id] = now;
			CoopUtil.Log("ped " + id + " is ours again (health " + hand.Health + ((m.Result != 2) ? string.Empty : ", dead") + ")");
		}
		else if (!peds.TryGetValue(id, out value2) || value2.Handle == 0 || !CoopUtil.Exists(value2.Handle))
		{
			session.Send(CoopSession.HandoverPacket(id, 1, m.Hand));
			CoopUtil.Log("ped " + id + " handed over but it isn't here: handed straight back");
		}
		else
		{
			int handle = value2.Handle;
			peds.Remove(id);
			MakeReal(handle, m.Hand);
			borrowed[id] = new Borrowed
			{
				Local = handle
			};
			touched[id] = now;
			borrowedByLocal[handle] = id;
			CoopUtil.Log("took over host ped " + id + " (health " + m.Hand.Health + "/" + m.Hand.MaxHealth + ")");
		}
	}

	private void HandOver(CoopSession session, int now, int key)
	{
		if (!isHost)
		{
			Return(session, now, key, keep: true, "the host claimed it");
			return;
		}
		if (!CoopUtil.Exists(key) || CoopUtil.Dead(key) || lent.ContainsKey(key))
		{
			session.Send(CoopSession.HandoverPacket(key, 0, null));
			CoopUtil.Log("ped " + key + " can't be handed over any more (gone, dead or already theirs)");
			return;
		}
		HandState handState = ReadState(key);
		PedRec rec = BasicRecord(key);
		session.Send(CoopSession.HandoverPacket(key, 1, handState));
		MakePuppet(key);
		NpcPuppet npcPuppet = new NpcPuppet();
		npcPuppet.Adopt(key, rec, now);
		npcPuppet.LentState = handState;
		lent[key] = npcPuppet;
		cooldown[key] = now + 3000;
		CoopUtil.Log("ped " + key + " handed to the joiner (health " + handState.Health + "/" + handState.MaxHealth + ")");
	}

	private void Return(CoopSession session, int now, int key, bool keep, string why)
	{
		if (!borrowed.TryGetValue(key, out var value))
		{
			session.Send(CoopSession.HandoverPacket(key, 0, null));
			return;
		}
		borrowed.Remove(key);
		borrowedByLocal.Remove(value.Local);
		cooldown[key] = now + 3000;
		if (!CoopUtil.Exists(value.Local))
		{
			session.Send(CoopSession.HandoverPacket(key, 2, new HandState()));
			CoopUtil.Log("ped " + key + " is gone: told the host");
			return;
		}
		HandState handState = ReadState(value.Local);
		session.Send(CoopSession.HandoverPacket(key, 1, handState));
		if (keep)
		{
			PedRec pedRec = BasicRecord(value.Local);
			pedRec.Id = key;
			MakePuppet(value.Local);
			NpcPuppet npcPuppet = new NpcPuppet();
			npcPuppet.Adopt(value.Local, pedRec, now);
			peds[key] = npcPuppet;
		}
		else
		{
			CoopUtil.DeleteEntity(value.Local);
		}
		CoopUtil.Log("ped " + key + " handed back to the host (" + why + ", health " + handState.Health + ")");
	}

	private void ReturnAll(CoopSession session, int now, string why)
	{
		foreach (int item in new List<int>(borrowed.Keys))
		{
			Return(session, now, item, keep: false, why);
		}
	}

	private static HandState ReadState(int h)
	{
		HandState handState = new HandState();
		handState.Health = (short)Math.Max(0, Math.Min(32767, Function.Call<int>(Hash.GET_ENTITY_HEALTH, h)));
		handState.MaxHealth = (short)Math.Max(1, Math.Min(32767, Function.Call<int>(Hash.GET_ENTITY_MAX_HEALTH, h)));
		handState.Armour = (short)Math.Max(0, Math.Min(32767, Function.Call<int>(Hash.GET_PED_ARMOUR, h)));
		handState.Group = Function.Call<int>(Hash.GET_PED_RELATIONSHIP_GROUP_HASH, h);
		Vector3 vector = CoopUtil.Pos(h);
		Vector3 vector2 = Function.Call<Vector3>(Hash.GET_ENTITY_VELOCITY, h);
		handState.Px = vector.X;
		handState.Py = vector.Y;
		handState.Pz = vector.Z;
		handState.Vx = vector2.X;
		handState.Vy = vector2.Y;
		handState.Vz = vector2.Z;
		handState.Heading = Function.Call<float>(Hash.GET_ENTITY_HEADING, h);
		if (CoopUtil.Dead(h))
		{
			handState.Flags |= 1;
		}
		return handState;
	}

	public static void MakePuppet(int h)
	{
		Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, h, true, true);
		Function.Call(Hash.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, h, true);
		Function.Call(Hash.SET_PED_FLEE_ATTRIBUTES, h, 0, false);
		Function.Call(Hash.SET_PED_CAN_RAGDOLL, h, false);
		Function.Call(Hash.SET_PED_SUFFERS_CRITICAL_HITS, h, false);
		Function.Call(Hash.SET_PED_DIES_WHEN_INJURED, h, false);
		Function.Call(Hash.SET_PED_KEEP_TASK, h, true);
		Function.Call(Hash.SET_ENTITY_MAX_HEALTH, h, 5000);
		Function.Call(Hash.SET_ENTITY_HEALTH, h, 5000, 0, 0);
		Function.Call(Hash.SET_PED_RELATIONSHIP_GROUP_HASH, h, CoopUtil.PeerGroup());
		Function.Call(Hash.CLEAR_PED_TASKS, h);
		CoopUtil.Puppets.Add(h);
	}

	private static void MakeReal(int h, HandState s)
	{
		CoopUtil.Puppets.Remove(h);
		bool flag = (s.Flags & 1) != 0;
		Function.Call(Hash.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, h, false);
		Function.Call(Hash.SET_PED_KEEP_TASK, h, false);
		Function.Call(Hash.SET_PED_SUFFERS_CRITICAL_HITS, h, true);
		Function.Call(Hash.SET_PED_DIES_WHEN_INJURED, h, true);
		Function.Call(Hash.SET_PED_CAN_RAGDOLL, h, true);
		if (s.Group != 0)
		{
			Function.Call(Hash.SET_PED_RELATIONSHIP_GROUP_HASH, h, s.Group);
		}
		Function.Call(Hash.SET_ENTITY_MAX_HEALTH, h, Math.Max(1, (int)s.MaxHealth));
		Function.Call(Hash.SET_ENTITY_HEALTH, h, (!flag) ? Math.Max(1, (int)s.Health) : 0, 0, 0);
		Function.Call(Hash.SET_PED_ARMOUR, h, (int)s.Armour);
		Function.Call(Hash.SET_ENTITY_VISIBLE, h, true, false);
		Function.Call(Hash.SET_ENTITY_COLLISION, h, true, true);
		if (!flag)
		{
			Vector3 position = new Vector3(s.Px, s.Py, s.Pz);
			if (CoopUtil.Pos(h).DistanceTo(position) > 2f)
			{
				Function.Call(Hash.SET_ENTITY_COORDS_NO_OFFSET, h, position.X, position.Y, position.Z, false, false, false);
			}
			Function.Call(Hash.SET_ENTITY_HEADING, h, s.Heading);
			Function.Call(Hash.SET_ENTITY_VELOCITY, h, s.Vx, s.Vy, s.Vz);
			Function.Call(Hash.CLEAR_PED_TASKS, h);
			Function.Call(Hash.TASK_WANDER_STANDARD, h, 10f, 10);
		}
	}

	private static void TakeBack(int key, NpcPuppet p, string why)
	{
		if (!CoopUtil.Exists(key))
		{
			return;
		}
		HandState handState = ReadState(key);
		handState.MaxHealth = p.LentState.MaxHealth;
		handState.Group = p.LentState.Group;
		if (p.Rec != null)
		{
			handState.Health = p.Rec.Health;
			if ((p.Rec.Flags & 1) != 0)
			{
				handState.Flags |= 1;
			}
		}
		MakeReal(key, handState);
		CoopUtil.Release(key);
		CoopUtil.Log("lent ped " + key + " taken back (" + why + ")");
	}

	public void Receive(Msg m, int now)
	{
		foreach (VehRec veh in m.Vehs)
		{
			if (!vehs.TryGetValue(veh.Id, out var value))
			{
				value = new VehPuppet();
				vehs[veh.Id] = value;
			}
			value.Rec = veh;
			value.Seen = now;
		}
		foreach (PedRec ped in m.Peds)
		{
			if ((ped.Flags & 0x40) != 0)
			{
				if (lent.TryGetValue(ped.Id, out var value2))
				{
					value2.Rec = ped;
					value2.Seen = now;
				}
			}
			else if (!borrowed.ContainsKey(ped.Id))
			{
				if (!peds.TryGetValue(ped.Id, out var value3))
				{
					value3 = new NpcPuppet();
					peds[ped.Id] = value3;
				}
				value3.Rec = ped;
				value3.Seen = now;
			}
		}
	}

	public void Update(int now, CoopSession session, Remote remote)
	{
		for (int num = pendingOut.Count - 1; num >= 0; num--)
		{
			if (now >= pendingOut[num].At)
			{
				int key = pendingOut[num].Key;
				pendingOut.RemoveAt(num);
				try
				{
					HandOver(session, now, key);
				}
				catch (Exception ex)
				{
					CoopUtil.Log("handover error: " + ex);
				}
			}
		}
		if (claimsOut.Count > 0)
		{
			foreach (int item in new List<int>(claimsOut.Keys))
			{
				if (now > claimsOut[item])
				{
					claimsOut.Remove(item);
					CoopUtil.Log("claim for ped " + item + ": no answer");
				}
			}
		}
		List<int> list = new List<int>();
		foreach (KeyValuePair<int, VehPuppet> veh in vehs)
		{
			if (now - veh.Value.Seen > 1500)
			{
				list.Add(veh.Key);
				try
				{
					veh.Value.Delete();
				}
				catch (Exception ex2)
				{
					CoopUtil.Log("vehicle puppet delete error: " + ex2.Message);
				}
			}
			else
			{
				try
				{
					veh.Value.Update(now);
				}
				catch (Exception ex3)
				{
					CoopUtil.Log("vehicle puppet error: " + ex3);
				}
			}
		}
		foreach (int item2 in list)
		{
			vehs.Remove(item2);
		}
		list.Clear();
		foreach (KeyValuePair<int, NpcPuppet> ped in peds)
		{
			if (now - ped.Value.Seen > 1500)
			{
				list.Add(ped.Key);
				try
				{
					ped.Value.Delete();
				}
				catch (Exception ex4)
				{
					CoopUtil.Log("ped puppet delete error: " + ex4.Message);
				}
			}
			else
			{
				try
				{
					ped.Value.Update(ped.Key, this, remote, session, now);
				}
				catch (Exception ex5)
				{
					CoopUtil.Log("ped puppet error: " + ex5);
				}
			}
		}
		foreach (int item3 in list)
		{
			peds.Remove(item3);
		}
		list.Clear();
		foreach (KeyValuePair<int, NpcPuppet> item4 in lent)
		{
			if (!CoopUtil.Exists(item4.Key))
			{
				list.Add(item4.Key);
				CoopUtil.Puppets.Remove(item4.Key);
				CoopUtil.Log("lent ped " + item4.Key + " no longer exists here");
			}
			else if (now - item4.Value.Seen > 1500)
			{
				list.Add(item4.Key);
				try
				{
					TakeBack(item4.Key, item4.Value, "nothing from the joiner");
				}
				catch (Exception ex6)
				{
					CoopUtil.Log("take back error: " + ex6.Message);
				}
			}
			else
			{
				try
				{
					item4.Value.Update(item4.Key, this, remote, session, now);
				}
				catch (Exception ex7)
				{
					CoopUtil.Log("lent ped error: " + ex7);
				}
			}
		}
		foreach (int item5 in list)
		{
			lent.Remove(item5);
		}
	}

	public int VehicleFor(PedRec r, Remote remote)
	{
		if ((r.Flags & 8) != 0)
		{
			return r.VehId;
		}
		return CoopUtil.CopyOf(r.VehId);
	}

	public void Shot(Msg m)
	{
		if ((!m.Yours) ? peds.TryGetValue(m.Id, out var value) : lent.TryGetValue(m.Id, out value))
		{
			value.Shoot(m.Weapon, new Vector3(m.X, m.Y, m.Z));
		}
	}

	public void Suppress(int now, bool isHost)
	{
		int handle = Game.Player.Character.Handle;
		if (Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, handle, true))
		{
			int num = Function.Call<int>(Hash.GET_VEHICLE_PED_IS_IN, handle, true);
			if (num != 0 && !kept.Contains(num))
			{
				kept.Add(num);
				if (kept.Count > 5)
				{
					kept.RemoveAt(0);
				}
			}
		}
		bool flag = !isHost && shared;
		if (flag)
		{
			Function.Call(Hash.SET_PED_DENSITY_MULTIPLIER_THIS_FRAME, 0f);
			Function.Call(Hash.SET_SCENARIO_PED_DENSITY_MULTIPLIER_THIS_FRAME, 0f, 0f);
			Function.Call(Hash.SET_VEHICLE_DENSITY_MULTIPLIER_THIS_FRAME, 0f);
			Function.Call(Hash.SET_RANDOM_VEHICLE_DENSITY_MULTIPLIER_THIS_FRAME, 0f);
			Function.Call(Hash.SET_PARKED_VEHICLE_DENSITY_MULTIPLIER_THIS_FRAME, 0f);
			if (now >= nextSuppress)
			{
				nextSuppress = now + 500;
				ClearAmbient();
			}
		}
		if (flag != dispatchOff)
		{
			dispatchOff = flag;
			Function.Call(Hash.SET_CREATE_RANDOM_COPS, !flag);
			Function.Call(Hash.SET_CREATE_RANDOM_COPS_NOT_ON_SCENARIOS, !flag);
			Function.Call(Hash.SET_CREATE_RANDOM_COPS_ON_SCENARIOS, !flag);
			CoopUtil.Log((!flag) ? "shared area left: own traffic and pedestrians back" : "shared area: own traffic and pedestrians off");
		}
	}

	private void ClearAmbient()
	{
		int handle = Game.Player.Character.Handle;
		int num = (Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, handle, false) ? Function.Call<int>(Hash.GET_VEHICLE_PED_IS_IN, handle, false) : 0);
		List<int> list = new List<int>();
		list.Add(handle);
		List<int> list2 = list;
		foreach (NpcPuppet value in peds.Values)
		{
			if (list2.Count >= 16)
			{
				break;
			}
			if (value.Handle != 0)
			{
				list2.Add(value.Handle);
			}
		}
		List<int> list3 = new List<int>();
		List<int> list4 = new List<int>();
		foreach (int item in list2)
		{
			if (!CoopUtil.Exists(item))
			{
				continue;
			}
			foreach (int item2 in CoopUtil.NearbyPeds(item))
			{
				if (!list3.Contains(item2))
				{
					list3.Add(item2);
				}
			}
			foreach (int item3 in CoopUtil.NearbyVehicles(item))
			{
				if (!list4.Contains(item3))
				{
					list4.Add(item3);
				}
			}
		}
		foreach (int item4 in list3)
		{
			if (item4 != handle && !CoopUtil.Puppets.Contains(item4) && !Function.Call<bool>(Hash.IS_PED_A_PLAYER, item4) && !borrowedByLocal.ContainsKey(item4) && !JoinerOwnsPed(item4) && (num == 0 || !Function.Call<bool>(Hash.IS_PED_IN_VEHICLE, item4, num, false)))
			{
				CoopUtil.DeleteEntity(item4);
			}
		}
		foreach (int item5 in list4)
		{
			if (item5 == num || CoopUtil.Puppets.Contains(item5) || JoinerOwnsVehicle(item5) || kept.Contains(item5))
			{
				continue;
			}
			if (!Function.Call<bool>(Hash.IS_VEHICLE_SEAT_FREE, item5, -1, false))
			{
				int num2 = Function.Call<int>(Hash.GET_PED_IN_VEHICLE_SEAT, item5, -1, false);
				if (num2 != 0 && (Function.Call<bool>(Hash.IS_PED_A_PLAYER, num2) || CoopUtil.Puppets.Contains(num2)))
				{
					continue;
				}
				if (num2 != 0)
				{
					CoopUtil.DeleteEntity(num2);
				}
			}
			CoopUtil.DeleteEntity(item5);
		}
	}

	public void Clear()
	{
		foreach (VehPuppet value in vehs.Values)
		{
			try
			{
				value.Delete();
			}
			catch (Exception)
			{
			}
		}
		foreach (NpcPuppet value2 in peds.Values)
		{
			try
			{
				value2.Delete();
			}
			catch (Exception)
			{
			}
		}
		foreach (KeyValuePair<int, NpcPuppet> item in lent)
		{
			try
			{
				TakeBack(item.Key, item.Value, "session over");
			}
			catch (Exception)
			{
			}
		}
		foreach (Borrowed value3 in borrowed.Values)
		{
			try
			{
				CoopUtil.DeleteEntity(value3.Local);
			}
			catch (Exception)
			{
			}
		}
		vehs.Clear();
		peds.Clear();
		lent.Clear();
		borrowed.Clear();
		borrowedByLocal.Clear();
		touched.Clear();
		cooldown.Clear();
		claimsOut.Clear();
		refused.Clear();
		pendingOut.Clear();
		sentPeds.Clear();
		shared = false;
		if (dispatchOff)
		{
			dispatchOff = false;
			Function.Call(Hash.SET_CREATE_RANDOM_COPS, true);
			Function.Call(Hash.SET_CREATE_RANDOM_COPS_NOT_ON_SCENARIOS, true);
			Function.Call(Hash.SET_CREATE_RANDOM_COPS_ON_SCENARIOS, true);
		}
	}
}
