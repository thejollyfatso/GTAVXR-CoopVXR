using System;
using System.Collections.Generic;
using GTA;
using GTA.Math;
using GTA.Native;

public class WorldSync
{
	public class VehPuppet
	{
		public VehRec Rec;

		public int Seen;

		public int Handle;

		private int model;

		private bool exploded;

		public void Update()
		{
			VehRec rec = Rec;
			if (Handle != 0 && (!CoopUtil.Exists(Handle) || model != rec.Model))
			{
				Delete();
			}
			Vector3 pos = new Vector3(rec.Px, rec.Py, rec.Pz);
			Vector3 rot = new Vector3(rec.Rx, rec.Ry, rec.Rz);
			Vector3 vel = new Vector3(rec.Vx, rec.Vy, rec.Vz);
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
			if (Function.Call<int>(Hash.GET_PED_IN_VEHICLE_SEAT, Handle, -1, false) != handle)
			{
				CoopUtil.FollowVehicle(Handle, pos, rot, vel);
				bool flag = (rec.Flags & 2) != 0;
				if (flag != Function.Call<bool>(Hash.GET_IS_VEHICLE_ENGINE_RUNNING, Handle))
				{
					Function.Call(Hash.SET_VEHICLE_ENGINE_ON, Handle, flag, true, true);
				}
				bool flag2 = (rec.Flags & 4) != 0;
				if (flag2 != Function.Call<bool>(Hash.IS_VEHICLE_SIREN_ON, Handle))
				{
					Function.Call(Hash.SET_VEHICLE_SIREN, Handle, flag2);
				}
			}
		}

		public void Delete()
		{
			if (Handle != 0)
			{
				CoopUtil.Puppets.Remove(Handle);
				int handle = Game.Player.Character.Handle;
				if (CoopUtil.Exists(Handle) && Function.Call<bool>(Hash.IS_PED_IN_VEHICLE, handle, Handle, false))
				{
					CoopUtil.Release(Handle);
				}
				else
				{
					CoopUtil.DeleteEntity(Handle);
				}
				Handle = 0;
			}
		}
	}

	public class NpcPuppet
	{
		public PedRec Rec;

		public int Seen;

		public int Handle;

		private int model;

		private int taskAt;

		private bool deadShown;

		private bool moving;

		private uint weapon;

		private string look = "";

		public void Update(int id, WorldSync world, Remote remote, CoopSession session)
		{
			PedRec rec = Rec;
			if (Handle != 0 && (!CoopUtil.Exists(Handle) || model != rec.Model))
			{
				Delete();
			}
			Vector3 vector = new Vector3(rec.Px, rec.Py, rec.Pz);
			Vector3 vector2 = new Vector3(rec.Vx, rec.Vy, rec.Vz);
			bool flag = (rec.Flags & 1) != 0;
			if (Handle == 0)
			{
				if (flag || !Function.Call<bool>(Hash.IS_MODEL_IN_CDIMAGE, rec.Model))
				{
					return;
				}
				Function.Call(Hash.REQUEST_MODEL, rec.Model);
				if (!Function.Call<bool>(Hash.HAS_MODEL_LOADED, rec.Model))
				{
					return;
				}
				Handle = Function.Call<int>(Hash.CREATE_PED, 4, rec.Model, vector.X, vector.Y, vector.Z, rec.Heading, false, true);
				Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, rec.Model);
				if (Handle == 0)
				{
					return;
				}
				model = rec.Model;
				deadShown = false;
				weapon = 0u;
				look = "";
				CoopUtil.Puppets.Add(Handle);
				Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, Handle, true, true);
				Function.Call(Hash.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, Handle, true);
				Function.Call(Hash.SET_PED_FLEE_ATTRIBUTES, Handle, 0, false);
				Function.Call(Hash.SET_PED_CAN_RAGDOLL, Handle, false);
				Function.Call(Hash.SET_PED_SUFFERS_CRITICAL_HITS, Handle, false);
				Function.Call(Hash.SET_PED_DIES_WHEN_INJURED, Handle, false);
				Function.Call(Hash.SET_PED_KEEP_TASK, Handle, true);
				Function.Call(Hash.SET_ENTITY_MAX_HEALTH, Handle, 5000);
				Function.Call(Hash.SET_ENTITY_HEALTH, Handle, 5000, 0, 0);
				Function.Call(Hash.SET_PED_RELATIONSHIP_GROUP_HASH, Handle, CoopUtil.PeerGroup());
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
			string text = "";
			for (int i = 0; i < 12; i++)
			{
				text = text + rec.Draw[i] + "." + rec.Tex[i] + ",";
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
			CheckHits(id, session);
			if ((rec.Flags & 2) != 0)
			{
				int num = world.VehicleFor(rec, remote);
				if (num != 0 && CoopUtil.Exists(num))
				{
					if (Function.Call<int>(Hash.GET_PED_IN_VEHICLE_SEAT, num, (int)rec.Seat, false) != Handle && Function.Call<bool>(Hash.IS_VEHICLE_SEAT_FREE, num, (int)rec.Seat, false))
					{
						Function.Call(Hash.SET_PED_INTO_VEHICLE, Handle, num, (int)rec.Seat);
					}
					return;
				}
			}
			if (Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, Handle, false))
			{
				Function.Call(Hash.TASK_LEAVE_ANY_VEHICLE, Handle, 0, 16);
			}
			Vector3 vector3 = CoopUtil.Pos(Handle);
			Vector3 vector4 = vector - vector3;
			if (vector4.Length() > 6f)
			{
				Function.Call(Hash.SET_ENTITY_COORDS_NO_OFFSET, Handle, vector.X, vector.Y, vector.Z, false, false, false);
				Function.Call(Hash.SET_ENTITY_HEADING, Handle, rec.Heading);
				return;
			}
			float num2 = new Vector2(vector2.X, vector2.Y).Length();
			bool flag2 = num2 > 0.3f;
			int gameTime = Game.GameTime;
			if (flag2 && (gameTime >= taskAt || !moving))
			{
				Vector3 vector5 = vector + new Vector3(vector2.X, vector2.Y, 0f);
				float num3 = ((num2 < 2.5f) ? 1f : ((num2 < 5.5f) ? 2f : 3f));
				Function.Call(Hash.TASK_GO_STRAIGHT_TO_COORD, Handle, vector5.X, vector5.Y, vector5.Z, num3, -1, rec.Heading, 0f);
				taskAt = gameTime + 300;
			}
			else if (!flag2 && moving)
			{
				Function.Call(Hash.CLEAR_PED_TASKS, Handle);
			}
			moving = flag2;
			if (flag2 || vector4.Length() > 0.5f)
			{
				float z = Function.Call<Vector3>(Hash.GET_ENTITY_VELOCITY, Handle).Z;
				Function.Call(Hash.SET_ENTITY_VELOCITY, Handle, vector2.X + vector4.X * 2f, vector2.Y + vector4.Y * 2f, z);
			}
			else
			{
				Function.Call(Hash.SET_ENTITY_HEADING, Handle, rec.Heading);
			}
		}

		private void CheckHits(int id, CoopSession session)
		{
			int num = Function.Call<int>(Hash.GET_ENTITY_HEALTH, Handle);
			if (num < 5000)
			{
				int handle = Game.Player.Character.Handle;
				int num2 = Math.Min(5000 - num, 400);
				if (Function.Call<bool>(Hash.HAS_ENTITY_BEEN_DAMAGED_BY_ENTITY, Handle, handle, true) && !Function.Call<bool>(Hash.HAS_ENTITY_BEEN_DAMAGED_BY_ANY_VEHICLE, Handle))
				{
					uint num3 = (uint)Function.Call<int>(Hash.GET_SELECTED_PED_WEAPON, handle);
					session.Send(CoopSession.EntityDamagePacket(id, (short)num2, num3));
				}
				Function.Call(Hash.CLEAR_ENTITY_LAST_DAMAGE_ENTITY, Handle);
				Function.Call(Hash.SET_ENTITY_HEALTH, Handle, 5000, 0, 0);
			}
		}

		public void Shoot(uint w, Vector3 target)
		{
			if (Handle != 0 && CoopUtil.Exists(Handle))
			{
				CoopUtil.ShowShot(Handle, w, target);
			}
		}

		public void Delete()
		{
			if (Handle != 0)
			{
				CoopUtil.Puppets.Remove(Handle);
				CoopUtil.DeleteEntity(Handle);
				Handle = 0;
			}
		}
	}

	private const int SendEveryMs = 100;

	private const int StaleMs = 1500;

	private const int SuppressEveryMs = 500;

	private const int HealthBuffer = 5000;

	private static readonly uint Unarmed = 2725352035u;

	private readonly Dictionary<int, NpcPuppet> peds = new Dictionary<int, NpcPuppet>();

	private readonly Dictionary<int, VehPuppet> vehs = new Dictionary<int, VehPuppet>();

	private readonly List<int> sentPeds = new List<int>();

	private int nextSend;

	private int nextSuppress;

	private bool shared;

	private bool dispatchOff;

	private readonly List<int> kept = new List<int>();

	public const byte FYourVehicle = 8;

	private float Radius => CoopSettings.Num("WorldRadius", 150f);

	public int Count => peds.Count + vehs.Count;

	public void Send(int now, CoopSession session, Remote remote, bool isHost)
	{
		PlayerState playerState = remote?.Latest;
		int handle = Game.Player.Character.Handle;
		if (playerState == null)
		{
			shared = false;
			return;
		}
		Vector3 vector = new Vector3(playerState.Px, playerState.Py, playerState.Pz);
		float num = CoopUtil.Pos(handle).DistanceTo(vector);
		shared = (shared ? (num <= Radius + 20f) : (num <= Radius));
		for (int i = 0; i < sentPeds.Count; i++)
		{
			int num2 = sentPeds[i];
			if (CoopUtil.Exists(num2) && Function.Call<bool>(Hash.IS_PED_SHOOTING, num2))
			{
				OutputArgument outputArgument = new OutputArgument();
				Vector3 vector2 = ((!Function.Call<bool>(Hash.GET_PED_LAST_WEAPON_IMPACT_COORD, num2, outputArgument)) ? (CoopUtil.Pos(num2) + Function.Call<Vector3>(Hash.GET_ENTITY_FORWARD_VECTOR, num2) * 30f) : outputArgument.GetResult<Vector3>());
				uint weapon = (uint)Function.Call<int>(Hash.GET_SELECTED_PED_WEAPON, num2);
				session.Send(CoopSession.EntityShotPacket(num2, weapon, vector2.X, vector2.Y, vector2.Z));
			}
		}
		if (now < nextSend)
		{
			return;
		}
		nextSend = now + 100;
		sentPeds.Clear();
		if (!shared)
		{
			return;
		}
		int num3 = (Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, handle, false) ? Function.Call<int>(Hash.GET_VEHICLE_PED_IS_IN, handle, false) : 0);
		int max = (int)CoopSettings.Num("MaxPeds", 40f);
		int max2 = (int)CoopSettings.Num("MaxVehicles", 30f);
		List<int> list = new List<int>();
		List<int> list2 = new List<int>();
		int[] array = new int[2] { handle, remote.PedHandle };
		foreach (int num4 in array)
		{
			if (!CoopUtil.Exists(num4))
			{
				continue;
			}
			foreach (int item in CoopUtil.NearbyVehicles(num4))
			{
				if (!list.Contains(item))
				{
					list.Add(item);
				}
			}
			foreach (int item2 in CoopUtil.NearbyPeds(num4))
			{
				if (!list2.Contains(item2))
				{
					list2.Add(item2);
				}
			}
		}
		List<VehRec> list3 = new List<VehRec>();
		HashSet<int> hashSet = new HashSet<int>();
		foreach (int item3 in Nearest(list, vector, max2))
		{
			if (item3 == num3 || CoopUtil.Puppets.Contains(item3) || (!isHost && !JoinerOwnsVehicle(item3)))
			{
				continue;
			}
			list3.Add(VehRecord(item3));
			hashSet.Add(item3);
			int num5 = Function.Call<int>(Hash.GET_VEHICLE_MAX_NUMBER_OF_PASSENGERS, item3);
			for (int k = -1; k < num5; k++)
			{
				int num6 = Function.Call<int>(Hash.GET_PED_IN_VEHICLE_SEAT, item3, k, false);
				if (num6 != 0 && !list2.Contains(num6))
				{
					list2.Add(num6);
				}
			}
		}
		List<PedRec> list4 = new List<PedRec>();
		foreach (int item4 in Nearest(list2, vector, max))
		{
			if (item4 != handle && !CoopUtil.Puppets.Contains(item4) && !Function.Call<bool>(Hash.IS_PED_A_PLAYER, item4) && (isHost || JoinerOwnsPed(item4)))
			{
				PedRec pedRec = PedRecord(item4, num3, remote, hashSet);
				if (pedRec != null)
				{
					list4.Add(pedRec);
					sentPeds.Add(item4);
				}
			}
		}
		foreach (byte[] item5 in CoopSession.EntityPackets(list4, list3))
		{
			session.Send(item5);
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
		if (num != 6 && num != 27)
		{
			return num == 29;
		}
		return true;
	}

	private static bool JoinerOwnsPed(int h)
	{
		if (!Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, h))
		{
			return IsLaw(h);
		}
		return true;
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
		if (num != 0)
		{
			return IsLaw(num);
		}
		return false;
	}

	private static VehRec VehRecord(int h)
	{
		VehRec obj = new VehRec
		{
			Id = h,
			Model = Function.Call<int>(Hash.GET_ENTITY_MODEL, h)
		};
		Vector3 vector = CoopUtil.Pos(h);
		Vector3 vector2 = Function.Call<Vector3>(Hash.GET_ENTITY_ROTATION, h, 2);
		Vector3 vector3 = Function.Call<Vector3>(Hash.GET_ENTITY_VELOCITY, h);
		obj.Px = vector.X;
		obj.Py = vector.Y;
		obj.Pz = vector.Z;
		obj.Rx = vector2.X;
		obj.Ry = vector2.Y;
		obj.Rz = vector2.Z;
		obj.Vx = vector3.X;
		obj.Vy = vector3.Y;
		obj.Vz = vector3.Z;
		OutputArgument outputArgument = new OutputArgument();
		OutputArgument outputArgument2 = new OutputArgument();
		Function.Call(Hash.GET_VEHICLE_COLOURS, h, outputArgument, outputArgument2);
		obj.Prim = (byte)outputArgument.GetResult<int>();
		obj.Sec = (byte)outputArgument2.GetResult<int>();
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
		obj.Flags = b;
		return obj;
	}

	private static PedRec PedRecord(int h, int myVeh, Remote remote, HashSet<int> sentVehs)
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
		if (Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, h, false))
		{
			int num = Function.Call<int>(Hash.GET_VEHICLE_PED_IS_IN, h, false);
			if (num != 0)
			{
				if (remote != null && num == remote.VehicleHandle && remote.VehicleId != 0)
				{
					b |= 0xA;
					pedRec.VehId = remote.VehicleId;
				}
				else if (num == myVeh || sentVehs.Contains(num))
				{
					b |= 2;
					pedRec.VehId = num;
				}
				pedRec.Seat = (sbyte)CoopUtil.SeatOf(num, h);
			}
		}
		for (int i = 0; i < 12; i++)
		{
			pedRec.Draw[i] = (byte)Math.Min(255, Function.Call<int>(Hash.GET_PED_DRAWABLE_VARIATION, h, i));
			pedRec.Tex[i] = (byte)Math.Min(255, Function.Call<int>(Hash.GET_PED_TEXTURE_VARIATION, h, i));
		}
		pedRec.Flags = b;
		return pedRec;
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
			if (!peds.TryGetValue(ped.Id, out var value2))
			{
				value2 = new NpcPuppet();
				peds[ped.Id] = value2;
			}
			value2.Rec = ped;
			value2.Seen = now;
		}
	}

	public void Update(int now, CoopSession session, Remote remote)
	{
		List<int> list = new List<int>();
		foreach (KeyValuePair<int, VehPuppet> veh in vehs)
		{
			if (now - veh.Value.Seen > 1500)
			{
				veh.Value.Delete();
				list.Add(veh.Key);
				continue;
			}
			try
			{
				veh.Value.Update();
			}
			catch (Exception ex)
			{
				CoopUtil.Log("vehicle puppet error: " + ex.Message);
			}
		}
		foreach (int item in list)
		{
			vehs.Remove(item);
		}
		list.Clear();
		foreach (KeyValuePair<int, NpcPuppet> ped in peds)
		{
			if (now - ped.Value.Seen > 1500)
			{
				ped.Value.Delete();
				list.Add(ped.Key);
				continue;
			}
			try
			{
				ped.Value.Update(ped.Key, this, remote, session);
			}
			catch (Exception ex2)
			{
				CoopUtil.Log("ped puppet error: " + ex2.Message);
			}
		}
		foreach (int item2 in list)
		{
			peds.Remove(item2);
		}
	}

	public int VehicleFor(PedRec r, Remote remote)
	{
		if ((r.Flags & 8) != 0)
		{
			return r.VehId;
		}
		if (vehs.TryGetValue(r.VehId, out var value))
		{
			return value.Handle;
		}
		if (remote != null && remote.VehicleId == r.VehId)
		{
			return remote.VehicleHandle;
		}
		return 0;
	}

	public void Shot(Msg m)
	{
		if (peds.TryGetValue(m.Id, out var value))
		{
			value.Shoot(m.Weapon, new Vector3(m.X, m.Y, m.Z));
		}
	}

	public static void ApplyDamage(Msg m)
	{
		int id = m.Id;
		if (CoopUtil.Exists(id) && !CoopUtil.Puppets.Contains(id) && Function.Call<bool>(Hash.IS_ENTITY_A_PED, id) && !Function.Call<bool>(Hash.IS_PED_A_PLAYER, id) && !CoopUtil.Dead(id))
		{
			Function.Call(Hash.APPLY_DAMAGE_TO_PED, id, (int)m.Amount, false, 0, m.Weapon);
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
			CoopUtil.Log(flag ? "shared area: own traffic and pedestrians off" : "shared area left: own traffic and pedestrians back");
		}
	}

	private void ClearAmbient()
	{
		int handle = Game.Player.Character.Handle;
		int num = (Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, handle, false) ? Function.Call<int>(Hash.GET_VEHICLE_PED_IS_IN, handle, false) : 0);
		foreach (int item in CoopUtil.NearbyPeds(handle))
		{
			if (item != handle && !CoopUtil.Puppets.Contains(item) && !Function.Call<bool>(Hash.IS_PED_A_PLAYER, item) && !JoinerOwnsPed(item) && (num == 0 || !Function.Call<bool>(Hash.IS_PED_IN_VEHICLE, item, num, false)))
			{
				CoopUtil.DeleteEntity(item);
			}
		}
		foreach (int item2 in CoopUtil.NearbyVehicles(handle))
		{
			if (item2 == num || CoopUtil.Puppets.Contains(item2) || JoinerOwnsVehicle(item2) || kept.Contains(item2))
			{
				continue;
			}
			if (!Function.Call<bool>(Hash.IS_VEHICLE_SEAT_FREE, item2, -1, false))
			{
				int num2 = Function.Call<int>(Hash.GET_PED_IN_VEHICLE_SEAT, item2, -1, false);
				if (num2 != 0 && (Function.Call<bool>(Hash.IS_PED_A_PLAYER, num2) || CoopUtil.Puppets.Contains(num2)))
				{
					continue;
				}
				if (num2 != 0)
				{
					CoopUtil.DeleteEntity(num2);
				}
			}
			CoopUtil.DeleteEntity(item2);
		}
	}

	public void Clear()
	{
		foreach (VehPuppet value in vehs.Values)
		{
			value.Delete();
		}
		foreach (NpcPuppet value2 in peds.Values)
		{
			value2.Delete();
		}
		vehs.Clear();
		peds.Clear();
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
