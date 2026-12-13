using System;
using System.Collections.Generic;
using GTA;
using GTA.Math;
using GTA.Native;

public class WorldSync
{
	private class PopStats
	{
		public int Vehs;

		public int Peds;

		public int Near;

		public int Mid;

		public int Far;

		public int Unseen;

		public int WaitSum;

		public int WaitN;

		public int WaitMax;

		public int Ahead;

		public void Report(int loaded)
		{
			if (Vehs + Peds + Ahead != 0)
			{
				CoopUtil.Log("copies (10 s): " + Vehs + " vehicles and " + Peds + " peds made; on foot or in a vehicle of their own, appeared on screen " + Near + " within 40 m, " + Mid + " at 40-80 m, " + Far + " farther; " + Unseen + " off screen. Model waits avg " + ((WaitN != 0) ? (WaitSum / WaitN) : 0) + " ms, max " + WaitMax + " ms. Models loaded ahead: " + Ahead + " new, " + loaded + " kept.");
				Vehs = (Peds = (Near = (Mid = (Far = (Unseen = (WaitSum = (WaitN = (WaitMax = (Ahead = 0)))))))));
			}
		}
	}

	public class VehPuppet
	{
		public VehRec Rec;

		public int Seen;

		public int Handle;

		private int wantAt;

		private int loadWait = -1;

		private int model;

		private int dentAt;

		private int fadeAt;

		private bool exploded;

		private bool entering;

		private bool twin;

		private VehRec twinChecked;

		public void Update(int now, WorldSync world)
		{
			VehRec rec = Rec;
			if (Handle != 0 && (!CoopUtil.Exists(Handle) || model != rec.Model))
			{
				Delete();
			}
			Vector3 rot = new Vector3(rec.Rx, rec.Ry, rec.Rz);
			Vector3 vector = new Vector3(rec.Vx, rec.Vy, rec.Vz);
			float num = (float)Math.Min(Math.Max(now - Seen, 0), 300) / 1000f;
			Vector3 vector2 = new Vector3(rec.Px, rec.Py, rec.Pz) + vector * num;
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
				if (rec != twinChecked)
				{
					twinChecked = rec;
					bool flag = twin;
					twin = world.HasTwin(rec.Model, vector2, vehicle: true);
					if (twin && !flag)
					{
						CoopUtil.Log("their vehicle " + rec.Id + " has a twin here: not copied");
					}
				}
				if (twin || !Function.Call<bool>(Hash.IS_MODEL_IN_CDIMAGE, rec.Model))
				{
					return;
				}
				if (wantAt == 0)
				{
					wantAt = now;
				}
				Function.Call(Hash.REQUEST_MODEL, rec.Model);
				if (!Function.Call<bool>(Hash.HAS_MODEL_LOADED, rec.Model))
				{
					return;
				}
				if (loadWait < 0)
				{
					loadWait = now - wantAt;
				}
				Handle = Function.Call<int>(Hash.CREATE_VEHICLE, rec.Model, vector2.X, vector2.Y, vector2.Z, rot.Z, false, true, false);
				world.ReleaseModel(rec.Model);
				if (Handle == 0)
				{
					return;
				}
				world.Created(vehicle: true, inCar: false, vector2, 3f, loadWait);
				wantAt = 0;
				loadWait = -1;
				model = rec.Model;
				exploded = false;
				CoopUtil.Puppets.Add(Handle);
				CoopUtil.SetCopy(rec.Id, Handle);
				Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, Handle, true, true);
				Function.Call(Hash.SET_VEHICLE_COLOURS, Handle, (int)rec.Prim, (int)rec.Sec);
				Function.Call(Hash.SET_ENTITY_ROTATION, Handle, rot.X, rot.Y, rot.Z, 2, true);
				fadeAt = now;
			}
			if (fadeAt != 0 && !CoopUtil.FadeIn(Handle, fadeAt, now))
			{
				fadeAt = 0;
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
			if (CoopUtil.Occupant(Handle, -1) == handle || Handle == CoopUtil.RemoteDrivenVeh)
			{
				return;
			}
			bool flag2 = Function.Call<int>(Hash.GET_VEHICLE_PED_IS_TRYING_TO_ENTER, handle) == Handle;
			if (flag2 != entering)
			{
				entering = flag2;
				CoopUtil.Log((!flag2) ? "vehicle copy entry over" : "getting into a vehicle copy: sync paused");
			}
			if (!flag2)
			{
				CoopUtil.FollowVehicle(Handle, vector2, rot, vector);
				CoopUtil.ApplyDamage(Handle, rec.Dmg, ref dentAt);
				bool flag3 = (rec.Flags & 2) != 0;
				if (flag3 != Function.Call<bool>(Hash.GET_IS_VEHICLE_ENGINE_RUNNING, Handle))
				{
					Function.Call(Hash.SET_VEHICLE_ENGINE_ON, Handle, flag3, true, true);
				}
				bool flag4 = (rec.Flags & 4) != 0;
				if (flag4 != Function.Call<bool>(Hash.IS_VEHICLE_SIREN_ON, Handle))
				{
					Function.Call(Hash.SET_VEHICLE_SIREN, Handle, flag4);
				}
				CoopUtil.Horn(Handle, (rec.Flags & 8) != 0);
			}
		}

		public void Rebuild()
		{
			if (Handle != 0 && CoopUtil.Exists(Handle) && InUse(Handle))
			{
				CoopUtil.Repair(Handle);
			}
			Delete();
		}

		private static bool InUse(int h)
		{
			return h == CoopUtil.RemoteDrivenVeh || Function.Call<bool>(Hash.IS_PED_IN_VEHICLE, Game.Player.Character.Handle, h, false);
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
					CoopUtil.DeleteEntity(handle);
				}
			}
		}
	}

	public class PedClone
	{
		public PedRec Rec;

		public int Seen;

		public int Handle;

		private int wantAt;

		private int loadWait = -1;

		private int model;

		private int taskAt;

		private bool deadShown;

		private bool moving;

		private int fightMode;

		private int fightTarget;

		private int fightAt;

		private int diedAt;

		private int fadeAt;

		private bool twin;

		private PedRec twinChecked;

		private string seatNote;

		private uint weapon;

		private PedRec shown;

		private readonly byte[] draw = new byte[12];

		private readonly byte[] tex = new byte[12];

		private bool lookSet;

		private static readonly int FullAuto = CoopUtil.Joaat("FIRING_PATTERN_FULL_AUTO");

		public void Adopt(int handle, PedRec rec, int now)
		{
			Handle = handle;
			Rec = rec;
			Seen = now;
			model = rec.Model;
			shown = null;
			lookSet = false;
			weapon = 0u;
		}

		public void Update(int id, WorldSync world, Remote remote, CoopSession session, int now)
		{
			PedRec rec = Rec;
			if (Handle != 0 && CoopUtil.Exists(Handle) && model != rec.Model)
			{
				CoopUtil.Log("their ped " + id + " changed model " + model + " -> " + rec.Model + (((rec.Flags & 2) == 0) ? string.Empty : (" in vehicle " + rec.VehId + " seat " + rec.Seat)) + ": copy replaced");
			}
			if (Handle != 0 && (!CoopUtil.Exists(Handle) || model != rec.Model))
			{
				Delete();
			}
			Vector3 vector = new Vector3(rec.Vx, rec.Vy, rec.Vz);
			float num = (float)Math.Min(Math.Max(now - Seen, 0), 300) / 1000f;
			Vector3 vector2 = new Vector3(rec.Px, rec.Py, rec.Pz) + vector * num;
			bool flag = (rec.Flags & 1) != 0;
			bool flag2 = (rec.Flags & 2) != 0;
			int num2 = (flag2 ? world.VehicleFor(rec) : 0);
			if (!flag2 && rec != twinChecked)
			{
				twinChecked = rec;
				bool flag3 = twin;
				twin = world.HasTwin(rec.Model, vector2, vehicle: false);
				if (twin && !flag3)
				{
					CoopUtil.Log("their ped " + id + " has a twin here: " + ((Handle == 0) ? "not copied" : "copy removed"));
				}
			}
			if (!flag2 && twin)
			{
				Delete();
				return;
			}
			if (Handle == 0)
			{
				if (flag || (flag2 && (num2 == 0 || !Function.Call<bool>(Hash.IS_VEHICLE_SEAT_FREE, num2, (int)rec.Seat, false))) || !Function.Call<bool>(Hash.IS_MODEL_IN_CDIMAGE, rec.Model))
				{
					return;
				}
				if (wantAt == 0)
				{
					wantAt = now;
				}
				Function.Call(Hash.REQUEST_MODEL, rec.Model);
				if (!Function.Call<bool>(Hash.HAS_MODEL_LOADED, rec.Model))
				{
					return;
				}
				if (loadWait < 0)
				{
					loadWait = now - wantAt;
				}
				Handle = ((!flag2) ? Function.Call<int>(Hash.CREATE_PED, 4, rec.Model, vector2.X, vector2.Y, vector2.Z, rec.Heading, false, true) : Function.Call<int>(Hash.CREATE_PED_INSIDE_VEHICLE, num2, 4, rec.Model, (int)rec.Seat, false, true));
				world.ReleaseModel(rec.Model);
				if (Handle == 0)
				{
					return;
				}
				world.Created(vehicle: false, flag2, vector2, 1f, loadWait);
				wantAt = 0;
				loadWait = -1;
				model = rec.Model;
				deadShown = false;
				diedAt = 0;
				weapon = 0u;
				shown = null;
				lookSet = false;
				MakeClone(Handle, rec.Group);
				fadeAt = now;
			}
			if (fadeAt != 0 && !CoopUtil.FadeIn(Handle, fadeAt, now))
			{
				fadeAt = 0;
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
			if (diedAt == 0)
			{
				TakeHits(id, session, now);
			}
			if (diedAt != 0)
			{
				if (now - diedAt >= 1000)
				{
					CoopUtil.Log("their ped " + id + " died here but lives on their side: replaced");
					Delete();
				}
				return;
			}
			if (rec != shown)
			{
				shown = rec;
				for (int i = 0; i < 12; i++)
				{
					if (!lookSet || draw[i] != rec.Draw[i] || tex[i] != rec.Tex[i])
					{
						draw[i] = rec.Draw[i];
						tex[i] = rec.Tex[i];
						Function.Call(Hash.SET_PED_COMPONENT_VARIATION, Handle, i, (int)rec.Draw[i], (int)rec.Tex[i], 0);
					}
				}
				lookSet = true;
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
			}
			if (flag2)
			{
				bool flag4 = num2 != 0 && CoopUtil.Occupant(num2, rec.Seat) == Handle;
				if (!flag4 && num2 != 0 && Function.Call<bool>(Hash.IS_VEHICLE_SEAT_FREE, num2, (int)rec.Seat, false))
				{
					Function.Call(Hash.SET_PED_INTO_VEHICLE, Handle, num2, (int)rec.Seat);
					flag4 = true;
				}
				string text = (flag4 ? null : ((num2 != 0) ? SeatTaken(num2, rec.Seat) : ("vehicle " + rec.VehId + " not here")));
				if (text != seatNote)
				{
					seatNote = text;
					if (text != null)
					{
						CoopUtil.Log("their ped " + id + " (model " + rec.Model + ") not seated: " + text);
					}
				}
				Function.Call(Hash.SET_ENTITY_VISIBLE, Handle, flag4, false);
				Function.Call(Hash.SET_ENTITY_COLLISION, Handle, flag4, true);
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
			Vector3 err = vector2 - CoopUtil.Pos(Handle);
			if (err.Length() > 6f)
			{
				Function.Call(Hash.SET_ENTITY_COORDS_NO_OFFSET, Handle, vector2.X, vector2.Y, vector2.Z, false, false, false);
				Function.Call(Hash.SET_ENTITY_HEADING, Handle, rec.Heading);
				return;
			}
			if ((rec.Flags & 0x10) != 0 && !Function.Call<bool>(Hash.IS_PED_RAGDOLL, Handle))
			{
				Function.Call(Hash.SET_PED_TO_RAGDOLL, Handle, 1000, 1000, 0, false, false, false);
			}
			if (Function.Call<bool>(Hash.IS_PED_RAGDOLL, Handle))
			{
				moving = false;
				fightMode = 0;
				return;
			}
			float num3 = new Vector2(vector.X, vector.Y).Length();
			if (!FightHere(rec, world.TargetHere(rec, remote), vector2, vector, num3, err, now))
			{
				bool flag5 = num3 > 0.3f;
				if (flag5 && (now >= taskAt || !moving))
				{
					Vector3 vector3 = vector2 + new Vector3(vector.X, vector.Y, 0f);
					float num4 = ((num3 < 2.5f) ? 1f : ((!(num3 < 5.5f)) ? 3f : 2f));
					Function.Call(Hash.TASK_GO_STRAIGHT_TO_COORD, Handle, vector3.X, vector3.Y, vector3.Z, num4, -1, rec.Heading, 0f);
					taskAt = now + 300;
				}
				else if (!flag5 && moving)
				{
					Function.Call(Hash.CLEAR_PED_TASKS, Handle);
				}
				moving = flag5;
				if (flag5 || err.Length() > 0.5f)
				{
					float z = Function.Call<Vector3>(Hash.GET_ENTITY_VELOCITY, Handle).Z;
					Function.Call(Hash.SET_ENTITY_VELOCITY, Handle, vector.X + err.X * 2f, vector.Y + err.Y * 2f, z);
				}
				else
				{
					Function.Call(Hash.SET_ENTITY_HEADING, Handle, rec.Heading);
				}
			}
		}

		private void TakeHits(int id, CoopSession session, int now)
		{
			bool flag = CoopUtil.Dead(Handle);
			int num = Function.Call<int>(Hash.GET_ENTITY_HEALTH, Handle);
			if (num < 5000 || flag)
			{
				int handle = Game.Player.Character.Handle;
				bool flag2 = Function.Call<bool>(Hash.HAS_ENTITY_BEEN_DAMAGED_BY_ENTITY, Handle, handle, true) && !CoopUtil.HitByVehicle(Handle);
				Vector3 vector = ((!flag2) ? Vector3.Zero : (CoopUtil.Pos(Handle) - CoopUtil.Pos(handle)));
				int num2 = CoopUtil.LastHitBone(Handle);
				bool flag3 = num2 == 31086;
				uint num3 = (uint)Function.Call<int>(Hash.GET_SELECTED_PED_WEAPON, handle);
				int num4 = ((!flag) ? (5000 - num) : ((int)Math.Round(Function.Call<float>(Hash.GET_WEAPON_DAMAGE, num3, 0))));
				if (flag2 && num4 > 0)
				{
					session.Send(CoopSession.DamagePacket(id, (short)Math.Min(num4, 32767), num2, num3, vector.X, vector.Y, vector.Z));
					CoopUtil.Log("hit their ped " + id + ": " + num4 + ((!flag3) ? string.Empty : " (head)"));
				}
				CoopUtil.ClearHits(Handle);
				if (flag)
				{
					diedAt = now;
					CoopUtil.Log("their ped " + id + " died here: waiting for their side");
				}
				else
				{
					Function.Call(Hash.SET_ENTITY_HEALTH, Handle, 5000, 0, 0);
				}
			}
		}

		private bool FightHere(PedRec r, int target, Vector3 pos, Vector3 vel, float speed, Vector3 err, int now)
		{
			switch ((r.Combat == 2 && target != 0) ? 2 : ((r.Combat == 1) ? 1 : 0))
			{
			case 0:
				if (fightMode != 0)
				{
					fightMode = 0;
					Function.Call(Hash.CLEAR_PED_TASKS, Handle);
				}
				return false;
			case 2:
				if (fightMode != 2 || fightTarget != target)
				{
					Function.Call(Hash.TASK_COMBAT_PED, Handle, target, 0, 16);
				}
				fightMode = 2;
				fightTarget = target;
				moving = false;
				return true;
			default:
			{
				bool flag = speed > 0.3f;
				if (fightMode != 1 || fightTarget != target || now >= fightAt)
				{
					fightAt = now + ((!flag) ? 1000 : 300);
					Vector3 vector = pos + new Vector3(vel.X, vel.Y, 0f);
					float num = ((speed < 2.5f) ? 1f : ((!(speed < 5.5f)) ? 3f : 2f));
					if (target != 0 && flag)
					{
						Function.Call(Hash.TASK_GO_TO_COORD_WHILE_AIMING_AT_ENTITY, Handle, vector.X, vector.Y, vector.Z, target, num, false, 0.5f, 4f, true, 0, false, FullAuto, -1);
					}
					else if (target != 0)
					{
						Function.Call(Hash.TASK_AIM_GUN_AT_ENTITY, Handle, target, -1, false);
					}
					else
					{
						Vector3 vector2 = Function.Call<Vector3>(Hash.GET_OFFSET_FROM_ENTITY_IN_WORLD_COORDS, Handle, 0f, 10f, 0.5f);
						Function.Call(Hash.TASK_AIM_GUN_AT_COORD, Handle, vector2.X, vector2.Y, vector2.Z, -1, false, false);
					}
				}
				fightMode = 1;
				fightTarget = target;
				moving = flag;
				if (flag || err.Length() > 0.5f)
				{
					float z = Function.Call<Vector3>(Hash.GET_ENTITY_VELOCITY, Handle).Z;
					Function.Call(Hash.SET_ENTITY_VELOCITY, Handle, vel.X + err.X * 2f, vel.Y + err.Y * 2f, z);
				}
				return true;
			}
			}
		}

		private static string SeatTaken(int veh, int seat)
		{
			int num = CoopUtil.Occupant(veh, seat);
			if (num == 0)
			{
				return "seat " + seat + " not free (no one in it)";
			}
			string text = ((num == Game.Player.Character.Handle) ? "you" : ((!CoopUtil.Puppets.Contains(num)) ? "a ped of ours" : "another copy"));
			return "seat " + seat + " taken by " + text + " (model " + Function.Call<int>(Hash.GET_ENTITY_MODEL, num) + ")";
		}

		public void Shoot(uint w, Vector3 target)
		{
			if (Handle != 0 && CoopUtil.Exists(Handle) && !CoopUtil.Dead(Handle))
			{
				if (w != weapon && w != Unarmed)
				{
					weapon = w;
					Function.Call(Hash.REQUEST_WEAPON_ASSET, w, 31, 0);
					Function.Call(Hash.GIVE_WEAPON_TO_PED, Handle, w, 9999, false, true);
					Function.Call(Hash.SET_CURRENT_PED_WEAPON, Handle, w, true);
				}
				Function.Call(Hash.SET_PED_SHOOTS_AT_COORD, Handle, target.X, target.Y, target.Z, true);
			}
		}

		public void Delete()
		{
			if (Handle != 0)
			{
				int handle = Handle;
				Handle = 0;
				CoopUtil.DeleteEntity(handle);
			}
		}
	}

	private const int SendEveryMs = 100;

	private const int StaleMs = 1500;

	private const int MaxCenters = 16;

	private const int CloneHealth = 5000;

	private const int DeathWaitMs = 1000;

	private const float SharedDensity = 0.5f;

	private const int PushEveryMs = 1000;

	private const float PushFar = 80f;

	private const float PushNear = 40f;

	private const int PushWaitMs = 2000;

	private static readonly uint Unarmed = 2725352035u;

	private const float VehRadius = 3f;

	private const float PedRadius = 1f;

	private const float StickyMetres = 30f;

	private const float ApartBuffer = 50f;

	private const int RampMs = 5000;

	private const int ModelsEveryMs = 1000;

	private const int ModelKeepMs = 10000;

	private const int MaxLoading = 96;

	private const int StatsEveryMs = 10000;

	private readonly Dictionary<int, PedClone> peds = new Dictionary<int, PedClone>();

	private readonly Dictionary<int, VehPuppet> vehs = new Dictionary<int, VehPuppet>();

	private readonly Dictionary<int, int> pushing = new Dictionary<int, int>();

	private readonly List<int> sentPeds = new List<int>();

	private readonly HashSet<int> lastVehs = new HashSet<int>();

	private int nextSend;

	private int nextPush;

	private int nextModels;

	private int nextRelease;

	private int nextStats;

	private float density = 1f;

	private bool shared;

	private const float TwinMetres = 2f;

	private List<int> ownPeds = new List<int>();

	private List<int> ownVehs = new List<int>();

	private const int MaxUsed = 8;

	private readonly List<int> used = new List<int>();

	public const byte FYourVehicle = 8;

	private readonly Dictionary<int, int> loading = new Dictionary<int, int>();

	private readonly PopStats stats = new PopStats();

	private float Radius => CoopSettings.Num("WorldRadius", 150f);

	public void Send(int now, CoopSession session, Remote remote)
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
		bool flag = shared;
		shared = ((!shared) ? (num <= Radius) : (num <= Radius + 50f));
		if (shared != flag)
		{
			CoopUtil.Log((!shared) ? ("apart (" + num.ToString("0") + " m): own population easing back to full") : ("together (" + num.ToString("0") + " m): copies shared, own population easing to half"));
		}
		foreach (int sentPed in sentPeds)
		{
			if (CoopUtil.Exists(sentPed) && Function.Call<bool>(Hash.IS_PED_SHOOTING, sentPed))
			{
				OutputArgument outputArgument = new OutputArgument();
				Vector3 vector2 = ((!Function.Call<bool>(Hash.GET_PED_LAST_WEAPON_IMPACT_COORD, sentPed, outputArgument)) ? (CoopUtil.Pos(sentPed) + Function.Call<Vector3>(Hash.GET_ENTITY_FORWARD_VECTOR, sentPed) * 30f) : outputArgument.GetResult<Vector3>());
				session.Send(CoopSession.EntityShotPacket(sentPed, (uint)Function.Call<int>(Hash.GET_SELECTED_PED_WEAPON, sentPed), vector2.X, vector2.Y, vector2.Z));
			}
		}
		if (now < nextSend)
		{
			return;
		}
		nextSend = now + 100;
		List<int> list = new List<int>(sentPeds);
		HashSet<int> hashSet = new HashSet<int>(lastVehs);
		sentPeds.Clear();
		lastVehs.Clear();
		if (!shared)
		{
			return;
		}
		int num2 = (Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, handle, false) ? Function.Call<int>(Hash.GET_VEHICLE_PED_IS_IN, handle, false) : 0);
		int max = (int)CoopSettings.Num("MaxPeds", 40f);
		int num3 = (int)CoopSettings.Num("MaxVehicles", 30f);
		List<int> list2 = new List<int>();
		List<int> list3 = new List<int>();
		List<int> list4 = new List<int>();
		list4.Add(handle);
		list4.Add(remote.PedHandle);
		List<int> list5 = list4;
		float num4 = Radius * Radius;
		for (int i = 0; i < list5.Count && i < 16; i++)
		{
			int num5 = list5[i];
			if (!CoopUtil.Exists(num5))
			{
				continue;
			}
			foreach (int item in CoopUtil.NearbyVehicles(num5))
			{
				if (!list2.Contains(item))
				{
					list2.Add(item);
				}
			}
			foreach (int item2 in CoopUtil.NearbyPeds(num5))
			{
				if (!list3.Contains(item2))
				{
					list3.Add(item2);
					if (list5.Count < 16 && CoopUtil.Pos(item2).DistanceToSquared(vector) <= num4)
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
		foreach (int item4 in hashSet)
		{
			if (!list2.Contains(item4))
			{
				list2.Add(item4);
			}
		}
		if (now >= nextModels)
		{
			nextModels = now + 1000;
			SendModels(session, handle, list2, list3);
		}
		ownPeds = new List<int>(list3);
		ownVehs = new List<int>(list2);
		if (num2 != 0)
		{
			Used(num2);
		}
		int seatedVehicle = remote.SeatedVehicle;
		if (seatedVehicle != 0)
		{
			Used(seatedVehicle);
		}
		List<int> list6 = new List<int>();
		foreach (int item5 in used)
		{
			if (CoopUtil.Exists(item5) && CoopUtil.Pos(item5).DistanceToSquared(vector) <= num4)
			{
				list6.Add(item5);
			}
		}
		foreach (int item6 in Nearest(list2, vector, num3, hashSet))
		{
			if (!list6.Contains(item6))
			{
				list6.Add(item6);
			}
		}
		List<VehRec> list7 = new List<VehRec>();
		HashSet<int> hashSet2 = new HashSet<int>();
		foreach (int item7 in list6)
		{
			if (list7.Count >= num3)
			{
				break;
			}
			if (item7 == num2 || CoopUtil.Puppets.Contains(item7) || Function.Call<int>(Hash.GET_VEHICLE_CLASS, item7) == 21)
			{
				continue;
			}
			int num6 = CoopUtil.Occupant(item7, -1);
			if (num6 != 0 && CoopUtil.Puppets.Contains(num6))
			{
				continue;
			}
			list7.Add(VehRecord(item7));
			hashSet2.Add(item7);
			lastVehs.Add(item7);
			int num7 = Function.Call<int>(Hash.GET_VEHICLE_MAX_NUMBER_OF_PASSENGERS, item7);
			for (int j = -1; j < num7; j++)
			{
				int num8 = CoopUtil.Occupant(item7, j);
				if (num8 != 0 && !list3.Contains(num8))
				{
					list3.Add(num8);
				}
			}
		}
		List<PedRec> list8 = new List<PedRec>();
		foreach (int item8 in Nearest(list3, vector, max, new HashSet<int>(list)))
		{
			if (item8 != handle && !CoopUtil.Puppets.Contains(item8) && !Function.Call<bool>(Hash.IS_PED_A_PLAYER, item8))
			{
				PedRec pedRec = PedRecord(item8, num2, hashSet2);
				if (pedRec != null)
				{
					Fight(pedRec, item8, handle, remote);
					list8.Add(pedRec);
					sentPeds.Add(item8);
				}
			}
		}
		foreach (byte[] item9 in CoopSession.EntityPackets(list8, list7))
		{
			session.Send(item9);
		}
		if (now >= nextPush)
		{
			nextPush = now + 1000;
			Push(now, session, handle, vector);
		}
	}

	private void SendModels(CoopSession session, int me, List<int> vehCand, List<int> pedCand)
	{
		List<int> list = new List<int>();
		foreach (int item3 in vehCand)
		{
			if (!CoopUtil.Puppets.Contains(item3) && CoopUtil.Exists(item3) && Function.Call<int>(Hash.GET_VEHICLE_CLASS, item3) != 21)
			{
				int item = Function.Call<int>(Hash.GET_ENTITY_MODEL, item3);
				if (!list.Contains(item))
				{
					list.Add(item);
				}
			}
		}
		foreach (int item4 in pedCand)
		{
			if (item4 != me && !CoopUtil.Puppets.Contains(item4) && CoopUtil.Exists(item4) && !Function.Call<bool>(Hash.IS_PED_A_PLAYER, item4))
			{
				int item2 = Function.Call<int>(Hash.GET_ENTITY_MODEL, item4);
				if (!list.Contains(item2))
				{
					list.Add(item2);
				}
			}
		}
		if (list.Count > 0)
		{
			session.Send(CoopSession.ModelsPacket(list));
		}
	}

	private void Push(int now, CoopSession session, int me, Vector3 other)
	{
		foreach (int item in new List<int>(pushing.Keys))
		{
			if (now > pushing[item])
			{
				pushing.Remove(item);
			}
		}
		Vector3 position = CoopUtil.Pos(me);
		foreach (int sentPed in sentPeds)
		{
			if (!pushing.ContainsKey(sentPed) && Movable(sentPed))
			{
				Vector3 vector = CoopUtil.Pos(sentPed);
				if (!(vector.DistanceTo(position) < 80f) && !(vector.DistanceTo(other) > 40f))
				{
					pushing[sentPed] = now + 2000;
					session.Send(CoopSession.HandoverPacket(sentPed, BasicRecord(sentPed), Function.Call<int>(Hash.GET_ENTITY_MAX_HEALTH, sentPed), Function.Call<int>(Hash.GET_PED_ARMOUR, sentPed)));
					CoopUtil.Log("ped " + sentPed + " handed to the other player (we're far, they're near)");
				}
			}
		}
	}

	private static bool Movable(int h)
	{
		if (!CoopUtil.Exists(h) || CoopUtil.Dead(h) || Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, h, true))
		{
			return false;
		}
		if (Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, h))
		{
			return false;
		}
		int num = Function.Call<int>(Hash.GET_PED_TYPE, h);
		return num != 6 && num != 27 && num != 29;
	}

	private void Fight(PedRec r, int h, int me, Remote remote)
	{
		bool flag = Function.Call<bool>(Hash.IS_PED_IN_MELEE_COMBAT, h);
		if (!flag && !Function.Call<bool>(Hash.IS_PED_IN_COMBAT, h, 0))
		{
			return;
		}
		r.Combat = (byte)((!flag && Function.Call<bool>(Hash.IS_PED_ARMED, h, 6)) ? 1 : 2);
		int num = Function.Call<int>(Hash.GET_PED_TARGET_FROM_COMBAT_PED, h, 0);
		if (num == 0 || !CoopUtil.Exists(num))
		{
			return;
		}
		if (num == me)
		{
			r.TargetKind = 1;
			return;
		}
		if (num == remote.PedHandle)
		{
			r.TargetKind = 2;
			return;
		}
		if (CoopUtil.Puppets.Contains(num))
		{
			foreach (KeyValuePair<int, PedClone> ped in peds)
			{
				if (ped.Value.Handle == num)
				{
					r.TargetKind = 3;
					r.Target = ped.Key;
					break;
				}
			}
			return;
		}
		r.TargetKind = 4;
		r.Target = num;
	}

	private int TargetHere(PedRec r, Remote remote)
	{
		PedClone value;
		return r.TargetKind switch
		{
			1 => remote?.PedHandle ?? 0, 
			2 => Game.Player.Character.Handle, 
			3 => (CoopUtil.Exists(r.Target) && !CoopUtil.Puppets.Contains(r.Target)) ? r.Target : 0, 
			4 => (peds.TryGetValue(r.Target, out value) && CoopUtil.Exists(value.Handle)) ? value.Handle : 0, 
			_ => 0, 
		};
	}

	public void Resync()
	{
		foreach (PedClone value in peds.Values)
		{
			try
			{
				value.Delete();
			}
			catch (Exception)
			{
			}
		}
		peds.Clear();
		pushing.Clear();
		foreach (VehPuppet value2 in vehs.Values)
		{
			try
			{
				value2.Rebuild();
			}
			catch (Exception)
			{
			}
		}
		vehs.Clear();
	}

	public bool HasTwin(int model, Vector3 at, bool vehicle)
	{
		foreach (int item in (!vehicle) ? ownPeds : ownVehs)
		{
			if (CoopUtil.Puppets.Contains(item) || !CoopUtil.Exists(item) || Function.Call<int>(Hash.GET_ENTITY_MODEL, item) != model || !(CoopUtil.Pos(item).DistanceTo(at) <= 2f))
			{
				continue;
			}
			return true;
		}
		return false;
	}

	private void Used(int veh)
	{
		if (!CoopUtil.Puppets.Contains(veh))
		{
			used.Remove(veh);
			used.Add(veh);
			if (used.Count > 8)
			{
				used.RemoveAt(0);
			}
		}
	}

	private List<int> Nearest(List<int> all, Vector3 to, int max, HashSet<int> sent)
	{
		List<int> list = new List<int>();
		List<float> list2 = new List<float>();
		foreach (int item in all)
		{
			if (list.Contains(item) || !CoopUtil.Exists(item))
			{
				continue;
			}
			float num = CoopUtil.Pos(item).DistanceTo(to);
			bool flag = sent.Contains(item);
			if (!(num > Radius + ((!flag) ? 0f : 30f)))
			{
				if (flag)
				{
					num = Math.Max(0f, num - 30f);
				}
				int i;
				for (i = 0; i < list2.Count && list2[i] <= num; i++)
				{
				}
				list.Insert(i, item);
				list2.Insert(i, num);
			}
		}
		if (list.Count > max)
		{
			list.RemoveRange(max, list.Count - max);
		}
		return list;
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
		if (Function.Call<bool>(Hash.IS_HORN_ACTIVE, h))
		{
			b |= 8;
		}
		vehRec.Flags = b;
		vehRec.Dmg = CoopUtil.ReadDamage(h);
		return vehRec;
	}

	private static PedRec PedRecord(int h, int myVeh, HashSet<int> sentVehs)
	{
		PedRec pedRec = BasicRecord(h);
		if (!Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, h, false))
		{
			return pedRec;
		}
		int num = Function.Call<int>(Hash.GET_VEHICLE_PED_IS_IN, h, false);
		if (num == 0)
		{
			return pedRec;
		}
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
		pedRec.Health = (short)Math.Max(0, Math.Min(Function.Call<int>(Hash.GET_ENTITY_HEALTH, h), 32767));
		pedRec.Weapon = (uint)Function.Call<int>(Hash.GET_SELECTED_PED_WEAPON, h);
		pedRec.Group = Function.Call<int>(Hash.GET_PED_RELATIONSHIP_GROUP_HASH, h);
		if (CoopUtil.Dead(h))
		{
			pedRec.Flags |= 1;
		}
		if (Function.Call<bool>(Hash.IS_PED_RAGDOLL, h))
		{
			pedRec.Flags |= 16;
		}
		for (int i = 0; i < 12; i++)
		{
			pedRec.Draw[i] = (byte)Math.Min(255, Function.Call<int>(Hash.GET_PED_DRAWABLE_VARIATION, h, i));
			pedRec.Tex[i] = (byte)Math.Min(255, Function.Call<int>(Hash.GET_PED_TEXTURE_VARIATION, h, i));
		}
		return pedRec;
	}

	public void Density()
	{
		float num = ((!shared) ? 1f : 0.5f);
		if (density != num)
		{
			float num2 = 0.5f * Function.Call<float>(Hash.GET_FRAME_TIME) * 1000f / 5000f;
			density = ((!(num < density)) ? Math.Min(num, density + num2) : Math.Max(num, density - num2));
		}
		if (!(density >= 1f))
		{
			Function.Call(Hash.SET_PED_DENSITY_MULTIPLIER_THIS_FRAME, density);
			Function.Call(Hash.SET_SCENARIO_PED_DENSITY_MULTIPLIER_THIS_FRAME, density, density);
			Function.Call(Hash.SET_VEHICLE_DENSITY_MULTIPLIER_THIS_FRAME, density);
			Function.Call(Hash.SET_RANDOM_VEHICLE_DENSITY_MULTIPLIER_THIS_FRAME, density);
			Function.Call(Hash.SET_PARKED_VEHICLE_DENSITY_MULTIPLIER_THIS_FRAME, density);
		}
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
				value2 = new PedClone();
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
				list.Add(veh.Key);
				veh.Value.Delete();
				continue;
			}
			try
			{
				veh.Value.Update(now, this);
			}
			catch (Exception ex)
			{
				CoopUtil.Log("vehicle copy error: " + ex.Message);
			}
		}
		foreach (int item in list)
		{
			vehs.Remove(item);
		}
		list.Clear();
		foreach (KeyValuePair<int, PedClone> ped in peds)
		{
			if (now - ped.Value.Seen > 1500)
			{
				list.Add(ped.Key);
				ped.Value.Delete();
				continue;
			}
			try
			{
				ped.Value.Update(ped.Key, this, remote, session, now);
			}
			catch (Exception ex2)
			{
				CoopUtil.Log("clone error: " + ex2.Message);
			}
		}
		foreach (int item2 in list)
		{
			peds.Remove(item2);
		}
		if (now >= nextRelease)
		{
			nextRelease = now + 1000;
			ReleaseOldModels(now);
		}
		if (now >= nextStats)
		{
			nextStats = now + 10000;
			stats.Report(loading.Count);
		}
	}

	public void Created(bool vehicle, bool inCar, Vector3 at, float r, int loadWait)
	{
		if (loadWait >= 0)
		{
			stats.WaitSum += loadWait;
			stats.WaitN++;
			if (loadWait > stats.WaitMax)
			{
				stats.WaitMax = loadWait;
			}
		}
		if (vehicle)
		{
			stats.Vehs++;
		}
		else
		{
			stats.Peds++;
		}
		if (!inCar)
		{
			float num = CoopUtil.Pos(Game.Player.Character.Handle).DistanceTo(at);
			if (!CoopUtil.OnScreen(at, r))
			{
				stats.Unseen++;
			}
			else if (num <= 40f)
			{
				stats.Near++;
			}
			else if (num <= 80f)
			{
				stats.Mid++;
			}
			else
			{
				stats.Far++;
			}
		}
	}

	public void OnModels(Msg m, int now)
	{
		foreach (int model in m.Models)
		{
			if (!loading.ContainsKey(model))
			{
				if (loading.Count >= 96 || !Function.Call<bool>(Hash.IS_MODEL_IN_CDIMAGE, model) || !Function.Call<bool>(Hash.IS_MODEL_VALID, model))
				{
					continue;
				}
				stats.Ahead++;
			}
			Function.Call(Hash.REQUEST_MODEL, model);
			loading[model] = now;
		}
	}

	public void ReleaseModel(int model)
	{
		if (!loading.ContainsKey(model))
		{
			Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, model);
		}
	}

	private void ReleaseOldModels(int now)
	{
		List<int> list = new List<int>();
		foreach (KeyValuePair<int, int> item in loading)
		{
			if (now - item.Value > 10000)
			{
				list.Add(item.Key);
			}
		}
		foreach (int item2 in list)
		{
			loading.Remove(item2);
			Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, item2);
		}
	}

	public int VehicleFor(PedRec r)
	{
		if ((r.Flags & 8) != 0)
		{
			return r.VehId;
		}
		return CoopUtil.CopyOf(r.VehId);
	}

	public void Shot(Msg m)
	{
		if (peds.TryGetValue(m.Id, out var value))
		{
			value.Shoot(m.Weapon, new Vector3(m.X, m.Y, m.Z));
		}
	}

	public void OnDamage(Msg m)
	{
		int id = m.Id;
		if (CoopUtil.Exists(id) && !CoopUtil.Puppets.Contains(id) && !CoopUtil.Dead(id))
		{
			int num = Function.Call<int>(Hash.GET_ENTITY_HEALTH, id);
			bool flag = m.Bone == 31086;
			CoopUtil.ApplyHit(id, m.Amount, m.Weapon, flag);
			if (!CoopUtil.Dead(id) && !Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, id, true))
			{
				CoopUtil.Knock(id, m.Bone, new Vector3(m.X, m.Y, m.Z));
			}
			CoopUtil.Log("ped " + id + " hit on the other side: " + m.Amount + ((!flag) ? string.Empty : " (head)") + ", health " + num + " -> " + Function.Call<int>(Hash.GET_ENTITY_HEALTH, id));
		}
	}

	public void OnHandover(Msg m, CoopSession session)
	{
		if (!peds.TryGetValue(m.Id, out var value) || value.Handle == 0 || !CoopUtil.Exists(value.Handle))
		{
			session.Send(CoopSession.AdoptedPacket(m.Id, 0));
			return;
		}
		int handle = value.Handle;
		peds.Remove(m.Id);
		MakeReal(handle, m.Peds[0], m.Amount, m.Armour);
		session.Send(CoopSession.AdoptedPacket(m.Id, handle));
		CoopUtil.Log("took over ped " + m.Id + " from the other player (now ours: " + handle + ")");
	}

	public void OnAdopted(Msg m)
	{
		int id = m.Id;
		pushing.Remove(id);
		if (m.NewId != 0 && CoopUtil.Exists(id))
		{
			if (peds.TryGetValue(m.NewId, out var value))
			{
				value.Delete();
			}
			PedRec pedRec = BasicRecord(id);
			pedRec.Id = m.NewId;
			MakeClone(id, pedRec.Group);
			PedClone pedClone = new PedClone();
			pedClone.Adopt(id, pedRec, Game.GameTime);
			peds[m.NewId] = pedClone;
			sentPeds.Remove(id);
			CoopUtil.Log("ped " + id + " is the other player's now (" + m.NewId + ")");
		}
	}

	public static void MakeClone(int h, int group)
	{
		Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, h, true, true);
		Function.Call(Hash.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, h, true);
		Function.Call(Hash.SET_PED_KEEP_TASK, h, true);
		Function.Call(Hash.SET_PED_SUFFERS_CRITICAL_HITS, h, false);
		Function.Call(Hash.SET_PED_DIES_WHEN_INJURED, h, false);
		Function.Call(Hash.SET_PED_CAN_RAGDOLL, h, true);
		Function.Call(Hash.SET_ENTITY_MAX_HEALTH, h, 5000);
		Function.Call(Hash.SET_ENTITY_HEALTH, h, 5000, 0, 0);
		if (group != 0)
		{
			Function.Call(Hash.SET_PED_RELATIONSHIP_GROUP_HASH, h, group);
		}
		Function.Call(Hash.CLEAR_PED_TASKS, h);
		CoopUtil.Puppets.Add(h);
	}

	private static void MakeReal(int h, PedRec r, int maxHealth, int armour)
	{
		CoopUtil.Puppets.Remove(h);
		Function.Call(Hash.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, h, false);
		Function.Call(Hash.SET_PED_KEEP_TASK, h, false);
		Function.Call(Hash.SET_PED_SUFFERS_CRITICAL_HITS, h, true);
		Function.Call(Hash.SET_PED_DIES_WHEN_INJURED, h, true);
		if (r.Group != 0)
		{
			Function.Call(Hash.SET_PED_RELATIONSHIP_GROUP_HASH, h, r.Group);
		}
		Function.Call(Hash.SET_ENTITY_MAX_HEALTH, h, Math.Max(1, maxHealth));
		Function.Call(Hash.SET_ENTITY_HEALTH, h, Math.Max(1, (int)r.Health), 0, 0);
		Function.Call(Hash.SET_PED_ARMOUR, h, armour);
		Function.Call(Hash.CLEAR_PED_TASKS, h);
		Function.Call(Hash.TASK_WANDER_STANDARD, h, 10f, 10);
		CoopUtil.Release(h);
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
		foreach (PedClone value2 in peds.Values)
		{
			try
			{
				value2.Delete();
			}
			catch (Exception)
			{
			}
		}
		vehs.Clear();
		peds.Clear();
		pushing.Clear();
		used.Clear();
		sentPeds.Clear();
		lastVehs.Clear();
		shared = false;
		density = 1f;
		foreach (int key in loading.Keys)
		{
			Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, key);
		}
		loading.Clear();
	}
}
