using System;
using System.Collections.Generic;
using GTA;
using GTA.Math;
using GTA.Native;

public class Remote
{
	private class Snap
	{
		public int At;

		public PlayerState S;
	}

	private const int RenderDelayMs = 100;

	private const int MaxExtrapolateMs = 300;

	private const int HealthBuffer = 5000;

	private const float SnapFoot = 8f;

	private readonly List<Snap> snaps = new List<Snap>();

	private readonly string name;

	private int ped;

	private int pedModel;

	private int blip;

	private int dentAt;

	private int pedalAt;

	private int pedalAction;

	private int veh;

	private int vehModel;

	private bool entryGuided;

	private bool deadShown;

	private bool jumpWas;

	private bool skyOn;

	private int skyAt;

	private int taskMode;

	private int taskAt;

	private uint weaponGiven;

	private string appearance = string.Empty;

	private int targetL;

	private int targetR;

	private bool handsLogged;

	private bool targetsLogged;

	private readonly float[] handL = new float[7];

	private readonly float[] handR = new float[7];

	private readonly float[] head = new float[7];

	private bool hasHead;

	private int headFwd = -1;

	private int spawnedAt;

	private float headSign = 1f;

	private const int IkHead = 1;

	private const float LookMetres = 2f;

	private readonly Dictionary<int, int> projs = new Dictionary<int, int>();

	private readonly HashSet<ushort> boomsSeen = new HashSet<ushort>();

	private readonly Queue<ushort> boomsOrder = new Queue<ushort>();

	private bool vehExploded;

	private int waypoint;

	private float wpX;

	private float wpY;

	private PlayerState appearanceFrom;

	private const float SkyShot = 60f;

	public int PedHandle => ped;

	public int VehicleId { get; private set; }

	public int SeatedVehicle
	{
		get
		{
			if (ped == 0 || !CoopUtil.Exists(ped) || !Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, ped, false))
			{
				return 0;
			}
			return Function.Call<int>(Hash.GET_VEHICLE_PED_IS_IN, ped, false);
		}
	}

	public PlayerState Latest => (snaps.Count != 0) ? snaps[snaps.Count - 1].S : null;

	public Remote(string name)
	{
		this.name = ((!string.IsNullOrEmpty(name)) ? name : "Co-op player");
	}

	public void Push(PlayerState s, int now)
	{
		snaps.Add(new Snap
		{
			At = now,
			S = s
		});
		while (snaps.Count > 30)
		{
			snaps.RemoveAt(0);
		}
		foreach (BoomRec boom in s.Booms)
		{
			Boom(boom);
		}
	}

	private void Boom(BoomRec b)
	{
		if (!boomsSeen.Contains(b.Id))
		{
			boomsSeen.Add(b.Id);
			boomsOrder.Enqueue(b.Id);
			while (boomsOrder.Count > 64)
			{
				boomsSeen.Remove(boomsOrder.Dequeue());
			}
			Function.Call(Hash.ADD_EXPLOSION, b.X, b.Y, b.Z, (int)b.Type, 1f, true, false, 0f, true);
			CoopUtil.Log("their explosion: type " + b.Type + " at " + CoopUtil.Fmt(new Vector3(b.X, b.Y, b.Z)));
		}
	}

	private void UpdateProjectiles(int now)
	{
		Snap snap = snaps[snaps.Count - 1];
		float num = (float)Math.Min(Math.Max(now - snap.At, 0), 300) / 1000f;
		HashSet<int> hashSet = new HashSet<int>();
		foreach (ProjRec proj in snap.S.Projs)
		{
			hashSet.Add(proj.Id);
			if (!projs.TryGetValue(proj.Id, out var value) || !CoopUtil.Exists(value))
			{
				value = MakeProjectile(proj);
				if (value == 0)
				{
					continue;
				}
				projs[proj.Id] = value;
			}
			Vector3 vector = new Vector3(proj.Px, proj.Py, proj.Pz) + new Vector3(proj.Vx, proj.Vy, proj.Vz) * num;
			Function.Call(Hash.SET_ENTITY_COORDS_NO_OFFSET, value, vector.X, vector.Y, vector.Z, false, false, false);
			Function.Call(Hash.SET_ENTITY_ROTATION, value, proj.Rx, proj.Ry, proj.Rz, 2, true);
		}
		foreach (int item in new List<int>(projs.Keys))
		{
			if (!hashSet.Contains(item))
			{
				CoopUtil.DeleteEntity(projs[item]);
				projs.Remove(item);
			}
		}
	}

	private static int MakeProjectile(ProjRec p)
	{
		if (!Function.Call<bool>(Hash.IS_MODEL_IN_CDIMAGE, p.Model))
		{
			return 0;
		}
		Function.Call(Hash.REQUEST_MODEL, p.Model);
		if (!Function.Call<bool>(Hash.HAS_MODEL_LOADED, p.Model))
		{
			return 0;
		}
		int num = Function.Call<int>(Hash.CREATE_OBJECT, p.Model, p.Px, p.Py, p.Pz, false, false, false);
		Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, p.Model);
		if (num == 0)
		{
			return 0;
		}
		CoopUtil.Puppets.Add(num);
		Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, num, true, true);
		Function.Call(Hash.SET_ENTITY_COLLISION, num, false, false);
		Function.Call(Hash.FREEZE_ENTITY_POSITION, num, true);
		return num;
	}

	private void ClearProjectiles()
	{
		foreach (int value in projs.Values)
		{
			CoopUtil.Puppets.Remove(value);
			CoopUtil.DeleteEntity(value);
		}
		projs.Clear();
	}

	private void Sample(int t, out Vector3 pos, out Vector3 vel, out float heading, out Vector3 vpos, out Vector3 vrot, out Vector3 vvel)
	{
		Snap snap = snaps[snaps.Count - 1];
		Snap snap2 = null;
		for (int num = snaps.Count - 1; num >= 1; num--)
		{
			if (snaps[num - 1].At <= t)
			{
				snap = snaps[num - 1];
				snap2 = snaps[num];
				break;
			}
		}
		if (snap2 == null || t >= snap2.At)
		{
			Snap snap3 = snaps[snaps.Count - 1];
			float num2 = (float)Math.Min(Math.Max(t - snap3.At, 0), 300) / 1000f;
			pos = P(snap3.S) + V(snap3.S) * num2;
			vel = V(snap3.S);
			heading = snap3.S.Heading;
			vpos = VP(snap3.S) + VV(snap3.S) * num2;
			vrot = VR(snap3.S);
			vvel = VV(snap3.S);
		}
		else
		{
			float num3 = ((snap2.At != snap.At) ? ((float)(t - snap.At) / (float)(snap2.At - snap.At)) : 1f);
			pos = Vector3.Lerp(P(snap.S), P(snap2.S), num3);
			vel = Vector3.Lerp(V(snap.S), V(snap2.S), num3);
			heading = LerpAngle(snap.S.Heading, snap2.S.Heading, num3);
			vpos = Vector3.Lerp(VP(snap.S), VP(snap2.S), num3);
			vrot = new Vector3(LerpAngle(snap.S.VRx, snap2.S.VRx, num3), LerpAngle(snap.S.VRy, snap2.S.VRy, num3), LerpAngle(snap.S.VRz, snap2.S.VRz, num3));
			vvel = Vector3.Lerp(VV(snap.S), VV(snap2.S), num3);
		}
	}

	private bool SampleHands(int t)
	{
		Snap snap = null;
		Snap snap2 = null;
		for (int num = snaps.Count - 1; num >= 0; num--)
		{
			if (snaps[num].S.Hands)
			{
				if (snaps[num].At <= t)
				{
					snap = snaps[num];
					break;
				}
				snap2 = snaps[num];
			}
		}
		if (snap == null)
		{
			snap = snap2;
		}
		if (snap == null)
		{
			return false;
		}
		if (snap2 == null || snap2.At == snap.At)
		{
			Array.Copy(snap.S.HandL, handL, 7);
			Array.Copy(snap.S.HandR, handR, 7);
			Array.Copy(snap.S.Head, head, 7);
			hasHead = snap.S.Head[6] != 0f || snap.S.Head[3] != 0f;
			return true;
		}
		float k = Math.Max(0f, Math.Min(1f, (float)(t - snap.At) / (float)(snap2.At - snap.At)));
		Hands.Blend(snap.S.HandL, snap2.S.HandL, k, handL);
		Hands.Blend(snap.S.HandR, snap2.S.HandR, k, handR);
		Hands.Blend(snap.S.Head, snap2.S.Head, k, head);
		hasHead = snap.S.Head[6] != 0f || snap.S.Head[3] != 0f;
		return true;
	}

	private PlayerState ShownAt(int t)
	{
		for (int num = snaps.Count - 1; num >= 0; num--)
		{
			if (snaps[num].At <= t)
			{
				return snaps[num].S;
			}
		}
		return snaps[0].S;
	}

	private static Vector3 P(PlayerState s)
	{
		return new Vector3(s.Px, s.Py, s.Pz);
	}

	private static Vector3 V(PlayerState s)
	{
		return new Vector3(s.Vx, s.Vy, s.Vz);
	}

	private static Vector3 VP(PlayerState s)
	{
		return new Vector3(s.VPx, s.VPy, s.VPz);
	}

	private static Vector3 VR(PlayerState s)
	{
		return new Vector3(s.VRx, s.VRy, s.VRz);
	}

	private static Vector3 VV(PlayerState s)
	{
		return new Vector3(s.VVx, s.VVy, s.VVz);
	}

	private static float LerpAngle(float a, float b, float k)
	{
		float num = ((b - a) % 360f + 540f) % 360f - 180f;
		return a + num * k;
	}

	public void Update(int now, CoopSession session)
	{
		PlayerState latest = Latest;
		if (latest == null)
		{
			return;
		}
		try
		{
			UpdateProjectiles(now);
		}
		catch (Exception ex)
		{
			CoopUtil.Log("projectiles error: " + ex.GetType().Name + ": " + ex.Message);
		}
		Sample(now - 100, out var pos, out var vel, out var heading, out var vpos, out var vrot, out var vvel);
		if (ped != 0 && (!CoopUtil.Exists(ped) || pedModel != latest.Model))
		{
			DeletePed();
		}
		if (latest.Has(1))
		{
			if (ped != 0 && !deadShown)
			{
				EndSkydive();
				if (Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, ped, false))
				{
					Function.Call(Hash.TASK_LEAVE_ANY_VEHICLE, ped, 0, 16);
				}
				Function.Call(Hash.SET_ENTITY_HEALTH, ped, 0, 0, 0);
				deadShown = true;
			}
			return;
		}
		if (deadShown)
		{
			DeletePed();
			deadShown = false;
		}
		UpdateWaypoint(latest);
		if (ped == 0 && !SpawnPed(latest.Model, pos, heading))
		{
			return;
		}
		ApplyAppearance(latest);
		ApplyWeapon(latest.Weapon);
		CheckHits(session, now);
		try
		{
			GuideEntry();
		}
		catch (Exception ex2)
		{
			CoopUtil.Log("entry guide error: " + ex2.GetType().Name + ": " + ex2.Message);
		}
		try
		{
			UpdateHands(now, pos);
		}
		catch (Exception ex3)
		{
			CoopUtil.Log("puppet hands error: " + ex3.GetType().Name + ": " + ex3.Message);
		}
		bool flag = !latest.Has(16) && ShownAt(now - 100).Freefall;
		if (!flag)
		{
			EndSkydive();
		}
		if ((!latest.Has(16) || latest.Has(32)) && veh != 0)
		{
			ReleaseVehicle();
		}
		if (latest.Has(16))
		{
			if (latest.Has(32))
			{
				RideInLocal(latest, vpos, vrot, vvel);
			}
			else
			{
				DriveVehicle(latest, vpos, vrot, vvel);
			}
			return;
		}
		if (Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, ped, false))
		{
			Function.Call(Hash.TASK_LEAVE_ANY_VEHICLE, ped, 0, 16);
			taskMode = 0;
		}
		if (flag)
		{
			Skydive(pos, vel, heading, now);
		}
		else
		{
			MoveOnFoot(latest, pos, vel, heading, now);
		}
	}

	private void GuideEntry()
	{
		int handle = Game.Player.Character.Handle;
		int num = Function.Call<int>(Hash.GET_VEHICLE_PED_IS_TRYING_TO_ENTER, handle);
		if (num == 0 || CoopUtil.Occupant(num, -1) != ped)
		{
			entryGuided = false;
		}
		else if (!entryGuided && Function.Call<int>(Hash.GET_SEAT_PED_IS_TRYING_TO_ENTER, handle) == -1)
		{
			int num2 = CoopUtil.FreeSeat(num, orDriver: false);
			if (num2 != -2)
			{
				entryGuided = true;
				Function.Call(Hash.TASK_ENTER_VEHICLE, handle, num, 10000, num2, 1f, 1, 0);
				CoopUtil.Log("getting in with the other player: seat " + num2);
			}
		}
	}

	private void UpdateHands(int now, Vector3 near)
	{
		if (SampleHands(now - 100))
		{
			if (targetL == 0 || targetR == 0)
			{
				MakeTargets(near);
			}
			Vector3 vector = Hands.Lag(ped);
			HandFrame f = Hands.FromBody(ped, handL);
			HandFrame f2 = Hands.FromBody(ped, handR);
			f.O += vector;
			f2.O += vector;
			Hands.Reach(ped, 3, targetL, f);
			Hands.Reach(ped, 4, targetR, f2);
			if (!handsLogged)
			{
				handsLogged = true;
				CoopUtil.Log("puppet hands: following the other player's controllers");
			}
			if (hasHead)
			{
				UpdateHead(now, vector);
			}
		}
	}

	private void UpdateHead(int now, Vector3 lag)
	{
		if (headFwd < 0)
		{
			if (now - spawnedAt < 500)
			{
				return;
			}
			HandFrame f = Hands.BoneFrame(ped, 31086);
			Vector3 right = Function.Call<Vector3>(Hash.GET_ENTITY_FORWARD_VECTOR, ped);
			float num = -1f;
			for (int i = 0; i < 3; i++)
			{
				float num2 = Vector3.Dot(Axis(f, i), right);
				if (Math.Abs(num2) > num)
				{
					num = Math.Abs(num2);
					headFwd = i;
					headSign = ((!(num2 < 0f)) ? 1f : (-1f));
				}
			}
			CoopUtil.Log("puppet head: forward axis " + ((!(headSign < 0f)) ? "+" : "-") + "xyz"[headFwd]);
		}
		HandFrame f2 = HandFrame.FromQuaternion(head[3], head[4], head[5], head[6]);
		Vector3 vector = new Vector3(head[0], head[1], head[2]) + Axis(f2, headFwd) * headSign * 2f;
		Vector3 vector2 = Function.Call<Vector3>(Hash.GET_OFFSET_FROM_ENTITY_IN_WORLD_COORDS, ped, vector.X, vector.Y, vector.Z) + lag;
		Function.Call(Hash.SET_IK_TARGET, ped, 1, 0, -1, vector2.X, vector2.Y, vector2.Z, 0, 0, 200);
	}

	private static Vector3 Axis(HandFrame f, int i)
	{
		return i switch
		{
			0 => f.X, 
			1 => f.Y, 
			_ => f.Z, 
		};
	}

	private void MakeTargets(Vector3 at)
	{
		if (targetL == 0)
		{
			targetL = Hands.MakeTarget(at);
		}
		if (targetR == 0)
		{
			targetR = Hands.MakeTarget(at);
		}
		if (targetL != 0 && targetR != 0 && !targetsLogged)
		{
			targetsLogged = true;
			CoopUtil.Log("puppet hands: target objects created");
		}
	}

	private void DeleteTargets()
	{
		CoopUtil.DeleteEntity(targetL);
		CoopUtil.DeleteEntity(targetR);
		targetL = (targetR = 0);
	}

	private void Skydive(Vector3 pos, Vector3 vel, float heading, int now)
	{
		if (!skyOn)
		{
			skyOn = true;
			skyAt = now + 500;
			Function.Call(Hash.SET_ENTITY_HAS_GRAVITY, ped, false);
			Function.Call(Hash.SET_PED_CAN_RAGDOLL, ped, false);
			Function.Call(Hash.TASK_SKY_DIVE, ped, true);
			taskMode = 0;
			CoopUtil.Log("puppet skydiving");
		}
		else if (now >= skyAt)
		{
			skyAt = now + 500;
			if (!Function.Call<bool>(Hash.IS_PED_IN_PARACHUTE_FREE_FALL, ped))
			{
				Function.Call(Hash.TASK_SKY_DIVE, ped, true);
				CoopUtil.Log("puppet skydive restarted");
			}
		}
		Function.Call(Hash.SET_ENTITY_COORDS_NO_OFFSET, ped, pos.X, pos.Y, pos.Z, false, false, false);
		Function.Call(Hash.SET_ENTITY_HEADING, ped, heading);
		Function.Call(Hash.SET_ENTITY_VELOCITY, ped, vel.X, vel.Y, vel.Z);
	}

	private void EndSkydive()
	{
		if (skyOn)
		{
			skyOn = false;
			Function.Call(Hash.SET_ENTITY_HAS_GRAVITY, ped, true);
			Function.Call(Hash.CLEAR_PED_TASKS_IMMEDIATELY, ped);
			taskMode = 0;
			CoopUtil.Log("puppet out of freefall");
		}
	}

	private bool SpawnPed(int model, Vector3 at, float heading)
	{
		if (!Function.Call<bool>(Hash.IS_MODEL_IN_CDIMAGE, model))
		{
			return false;
		}
		Function.Call(Hash.REQUEST_MODEL, model);
		if (!Function.Call<bool>(Hash.HAS_MODEL_LOADED, model))
		{
			return false;
		}
		ped = Function.Call<int>(Hash.CREATE_PED, 4, model, at.X, at.Y, at.Z, heading, false, true);
		Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, model);
		if (ped == 0)
		{
			return false;
		}
		CoopUtil.Puppets.Add(ped);
		pedModel = model;
		appearance = string.Empty;
		appearanceFrom = null;
		weaponGiven = 0u;
		taskMode = 0;
		skyOn = false;
		Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, ped, true, true);
		Function.Call(Hash.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, ped, true);
		Function.Call(Hash.SET_PED_FLEE_ATTRIBUTES, ped, 0, false);
		Function.Call(Hash.SET_PED_CAN_RAGDOLL, ped, false);
		Function.Call(Hash.SET_PED_SUFFERS_CRITICAL_HITS, ped, false);
		Function.Call(Hash.SET_PED_DIES_WHEN_INJURED, ped, false);
		Function.Call(Hash.SET_PED_CAN_BE_DRAGGED_OUT, ped, false);
		Function.Call(Hash.SET_PED_KEEP_TASK, ped, true);
		Function.Call(Hash.SET_ENTITY_MAX_HEALTH, ped, 5000);
		Function.Call(Hash.SET_ENTITY_HEALTH, ped, 5000, 0, 0);
		Function.Call(Hash.SET_PED_CAN_ARM_IK, ped, true);
		Function.Call(Hash.SET_PED_CAN_HEAD_IK, ped, true);
		headFwd = -1;
		spawnedAt = Game.GameTime;
		Function.Call(Hash.SET_PED_CAN_BE_TARGETTED_BY_PLAYER, ped, Game.Player.Handle, false);
		Function.Call(Hash.SET_PED_RELATIONSHIP_GROUP_HASH, ped, CoopUtil.PeerGroup());
		blip = Function.Call<int>(Hash.ADD_BLIP_FOR_ENTITY, ped);
		Function.Call(Hash.SET_BLIP_COLOUR, blip, 3);
		Function.Call(Hash.SHOW_HEADING_INDICATOR_ON_BLIP, blip, true);
		CoopUtil.NameBlip(blip, name);
		CoopUtil.Log("puppet created at " + CoopUtil.Fmt(at));
		return true;
	}

	private void ApplyAppearance(PlayerState s)
	{
		if (s == appearanceFrom)
		{
			return;
		}
		appearanceFrom = s;
		string text = string.Empty;
		for (int i = 0; i < 12; i++)
		{
			string text2 = text;
			text = text2 + s.Draw[i] + "." + s.Tex[i] + ",";
		}
		for (int j = 0; j < 3; j++)
		{
			string text2 = text;
			text = text2 + s.PropIdx[j] + "." + s.PropTex[j] + ",";
		}
		if (text == appearance)
		{
			return;
		}
		appearance = text;
		for (int k = 0; k < 12; k++)
		{
			Function.Call(Hash.SET_PED_COMPONENT_VARIATION, ped, k, (int)s.Draw[k], (int)s.Tex[k], 0);
		}
		for (int l = 0; l < 3; l++)
		{
			if (s.PropIdx[l] < 0)
			{
				Function.Call(Hash.CLEAR_PED_PROP, ped, l, 0);
			}
			else
			{
				Function.Call(Hash.SET_PED_PROP_INDEX, ped, l, (int)s.PropIdx[l], (int)s.PropTex[l], true, 0);
			}
		}
	}

	private void ApplyWeapon(uint weapon)
	{
		if (weapon != weaponGiven)
		{
			weaponGiven = weapon;
			Function.Call(Hash.REQUEST_WEAPON_ASSET, weapon, 31, 0);
			Function.Call(Hash.GIVE_WEAPON_TO_PED, ped, weapon, 9999, false, true);
			Function.Call(Hash.SET_CURRENT_PED_WEAPON, ped, weapon, true);
			taskMode = 0;
		}
	}

	private void CheckHits(CoopSession session, int now)
	{
		int num = Function.Call<int>(Hash.GET_ENTITY_HEALTH, ped);
		if (num < 5000)
		{
			int handle = Game.Player.Character.Handle;
			if (Function.Call<bool>(Hash.HAS_ENTITY_BEEN_DAMAGED_BY_ENTITY, ped, handle, true) && !CoopUtil.HitByVehicle(ped))
			{
				int num2 = CoopUtil.LastHitBone(ped);
				uint weapon = (uint)Function.Call<int>(Hash.GET_SELECTED_PED_WEAPON, handle);
				session.Send(CoopSession.DamagePacket(0, (short)Math.Min(5000 - num, 32767), num2, weapon, 0f, 0f, 0f));
				CoopUtil.Log("hit the other player: " + (5000 - num) + ((num2 != 31086) ? string.Empty : " (head)"));
			}
			CoopUtil.ClearHits(ped);
			Function.Call(Hash.SET_ENTITY_HEALTH, ped, 5000, 0, 0);
		}
	}

	private void UpdateWaypoint(PlayerState s)
	{
		if (!s.Has(128))
		{
			CoopUtil.RemoveBlip(ref waypoint);
		}
		else if (waypoint == 0 || !(Math.Abs(wpX - s.Wx) < 1f) || !(Math.Abs(wpY - s.Wy) < 1f))
		{
			CoopUtil.RemoveBlip(ref waypoint);
			wpX = s.Wx;
			wpY = s.Wy;
			waypoint = Function.Call<int>(Hash.ADD_BLIP_FOR_COORD, wpX, wpY, 0f);
			Function.Call(Hash.SET_BLIP_COLOUR, waypoint, 3);
			CoopUtil.NameBlip(waypoint, name + "'s waypoint");
		}
	}

	public void Shoot(uint weapon, Vector3 target)
	{
		if (ped != 0 && CoopUtil.Exists(ped))
		{
			ApplyWeapon(weapon);
			Vector3 vector = CoopUtil.Pos(ped) + new Vector3(0f, 0f, 60f);
			Function.Call(Hash.SET_PED_SHOOTS_AT_COORD, ped, vector.X, vector.Y, vector.Z, true);
			CoopUtil.ShowShot(ped, weapon, target);
		}
	}

	public void Resync()
	{
		appearanceFrom = null;
		appearance = string.Empty;
		weaponGiven = 0u;
		dentAt = 0;
		if (veh != 0 && CoopUtil.Exists(veh))
		{
			if (Function.Call<bool>(Hash.IS_PED_IN_VEHICLE, Game.Player.Character.Handle, veh, false))
			{
				CoopUtil.Repair(veh);
				return;
			}
			int num = veh;
			ReleaseVehicle();
			CoopUtil.ForgetCopy(num);
			CoopUtil.DeleteEntity(num);
		}
	}

	private void MoveOnFoot(PlayerState s, Vector3 pos, Vector3 vel, float heading, int now)
	{
		Vector3 vector = CoopUtil.Pos(ped);
		Vector3 vector2 = pos - vector;
		if (vector2.Length() > 8f)
		{
			Function.Call(Hash.SET_ENTITY_COORDS_NO_OFFSET, ped, pos.X, pos.Y, pos.Z, false, false, false);
			Function.Call(Hash.SET_ENTITY_HEADING, ped, heading);
			taskMode = 0;
			return;
		}
		if (s.Has(2))
		{
			Function.Call(Hash.SET_PED_CAN_RAGDOLL, ped, true);
			if (!Function.Call<bool>(Hash.IS_PED_RAGDOLL, ped))
			{
				Function.Call(Hash.SET_PED_TO_RAGDOLL, ped, 1000, 1000, 0, false, false, false);
			}
			Function.Call(Hash.RESET_PED_RAGDOLL_TIMER, ped);
			taskMode = 0;
			return;
		}
		Function.Call(Hash.SET_PED_CAN_RAGDOLL, ped, false);
		bool flag = s.Has(4);
		if (flag && !jumpWas)
		{
			Function.Call(Hash.TASK_JUMP, ped, true, false, false);
			taskMode = 0;
			taskAt = now + 600;
		}
		jumpWas = flag;
		if (now < taskAt && taskMode == 0)
		{
			return;
		}
		float num = new Vector2(vel.X, vel.Y).Length();
		bool flag2 = num > 0.3f;
		Vector3 vector3 = new Vector3(s.Ax, s.Ay, s.Az);
		Vector3 vector4 = pos + new Vector3(vel.X, vel.Y, 0f) * 1f;
		float num2 = ((num < 2.5f) ? 1f : ((!(num < 5.5f)) ? 3f : 2f));
		int num3 = (s.Has(8) ? ((!flag2) ? 3 : 4) : ((!flag2) ? 1 : 2));
		if (num3 != taskMode || now >= taskAt)
		{
			taskMode = num3;
			taskAt = now + ((num3 != 1) ? 300 : 1000);
			switch (num3)
			{
			case 1:
				Function.Call(Hash.CLEAR_PED_TASKS, ped);
				break;
			case 2:
				Function.Call(Hash.TASK_GO_STRAIGHT_TO_COORD, ped, vector4.X, vector4.Y, vector4.Z, num2, -1, heading, 0f);
				break;
			case 3:
				Function.Call(Hash.TASK_AIM_GUN_AT_COORD, ped, vector3.X, vector3.Y, vector3.Z, -1, false, false);
				break;
			case 4:
				Function.Call(Hash.TASK_GO_TO_COORD_WHILE_AIMING_AT_COORD, ped, vector4.X, vector4.Y, vector4.Z, vector3.X, vector3.Y, vector3.Z, num2, false, 0.5f, 4f, true, 0, false, CoopUtil.Joaat("FIRING_PATTERN_FULL_AUTO"));
				break;
			}
		}
		if (flag2 || vector2.Length() > 0.5f)
		{
			Vector3 vector5 = new Vector3(vel.X + vector2.X * 2f, vel.Y + vector2.Y * 2f, Function.Call<Vector3>(Hash.GET_ENTITY_VELOCITY, ped).Z);
			Function.Call(Hash.SET_ENTITY_VELOCITY, ped, vector5.X, vector5.Y, vector5.Z);
		}
		if (num3 == 1)
		{
			float a = Function.Call<float>(Hash.GET_ENTITY_HEADING, ped);
			Function.Call(Hash.SET_ENTITY_HEADING, ped, LerpAngle(a, heading, 0.2f));
		}
	}

	private void DriveVehicle(PlayerState s, Vector3 vpos, Vector3 vrot, Vector3 vvel)
	{
		if (veh != 0 && (!CoopUtil.Exists(veh) || VehicleId != s.VehId || vehModel != s.VehModel))
		{
			ReleaseVehicle();
		}
		if (veh == 0)
		{
			int num = CoopUtil.CopyOf(s.VehId);
			if (num != 0 && Function.Call<int>(Hash.GET_ENTITY_MODEL, num) == s.VehModel)
			{
				veh = num;
				vehModel = s.VehModel;
				VehicleId = s.VehId;
			}
		}
		if (veh == 0)
		{
			if (!Function.Call<bool>(Hash.IS_MODEL_IN_CDIMAGE, s.VehModel))
			{
				return;
			}
			Function.Call(Hash.REQUEST_MODEL, s.VehModel);
			if (!Function.Call<bool>(Hash.HAS_MODEL_LOADED, s.VehModel))
			{
				return;
			}
			veh = Function.Call<int>(Hash.CREATE_VEHICLE, s.VehModel, vpos.X, vpos.Y, vpos.Z, vrot.Z, false, true, false);
			Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, s.VehModel);
			if (veh == 0)
			{
				return;
			}
			CoopUtil.Puppets.Add(veh);
			CoopUtil.SetCopy(s.VehId, veh);
			vehModel = s.VehModel;
			VehicleId = s.VehId;
			Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, veh, true, true);
			Function.Call(Hash.SET_VEHICLE_COLOURS, veh, (int)s.Prim, (int)s.Sec);
			Function.Call(Hash.SET_VEHICLE_DOORS_LOCKED, veh, 1);
			Function.Call(Hash.SET_VEHICLE_HAS_BEEN_OWNED_BY_PLAYER, veh, true);
			CoopUtil.Log("vehicle copy created: model " + s.VehModel);
		}
		int num2 = s.Seat;
		if (CoopUtil.Occupant(veh, num2) != ped && Function.Call<bool>(Hash.IS_VEHICLE_SEAT_FREE, veh, num2, false))
		{
			Function.Call(Hash.SET_PED_INTO_VEHICLE, ped, veh, num2);
			taskMode = 0;
		}
		CoopUtil.RemoteDrivenVeh = veh;
		bool flag = (s.VFlags & 0x20) != 0;
		if (flag && !vehExploded && !CoopUtil.Dead(veh))
		{
			Function.Call(Hash.EXPLODE_VEHICLE, veh, true, false);
		}
		vehExploded = flag;
		if (CoopUtil.Occupant(veh, -1) != Game.Player.Character.Handle)
		{
			CoopUtil.FollowVehicle(veh, vpos, vrot, vvel);
			CoopUtil.ApplyDamage(veh, s.Dmg, ref dentAt);
			bool flag2 = (s.VFlags & 1) != 0;
			if (flag2 != Function.Call<bool>(Hash.GET_IS_VEHICLE_ENGINE_RUNNING, veh))
			{
				Function.Call(Hash.SET_VEHICLE_ENGINE_ON, veh, flag2, true, true);
			}
			bool flag3 = (s.VFlags & 2) != 0;
			if (flag3 != Function.Call<bool>(Hash.IS_VEHICLE_SIREN_ON, veh))
			{
				Function.Call(Hash.SET_VEHICLE_SIREN, veh, flag3);
			}
			CoopUtil.Horn(veh, (s.VFlags & 4) != 0);
			if (s.Seat == -1)
			{
				CoopUtil.Pedals(ped, veh, s.VFlags, ref pedalAt, ref pedalAction);
			}
		}
	}

	private void RideInLocal(PlayerState s, Vector3 vpos, Vector3 vrot, Vector3 vvel)
	{
		int vehId = s.VehId;
		if (!CoopUtil.Exists(vehId) || !Function.Call<bool>(Hash.IS_ENTITY_A_VEHICLE, vehId))
		{
			return;
		}
		if (CoopUtil.Occupant(vehId, s.Seat) != ped)
		{
			if (!Function.Call<bool>(Hash.IS_VEHICLE_SEAT_FREE, vehId, (int)s.Seat, false))
			{
				return;
			}
			Function.Call(Hash.SET_PED_INTO_VEHICLE, ped, vehId, (int)s.Seat);
			taskMode = 0;
		}
		if (s.Has(64))
		{
			int handle = Game.Player.Character.Handle;
			if (CoopUtil.Occupant(vehId, -1) != handle)
			{
				CoopUtil.FollowVehicle(vehId, vpos, vrot, vvel);
				CoopUtil.ApplyDamage(vehId, s.Dmg, ref dentAt);
				CoopUtil.Horn(vehId, (s.VFlags & 4) != 0);
				CoopUtil.Pedals(ped, vehId, s.VFlags, ref pedalAt, ref pedalAction);
			}
		}
	}

	private void ReleaseVehicle()
	{
		if (CoopUtil.RemoteDrivenVeh == veh)
		{
			CoopUtil.RemoteDrivenVeh = 0;
		}
		veh = 0;
		VehicleId = 0;
	}

	private void DeletePed()
	{
		int num = ped;
		ped = 0;
		CoopUtil.Puppets.Remove(num);
		try
		{
			CoopUtil.RemoveBlip(ref blip);
		}
		catch (Exception)
		{
			blip = 0;
		}
		try
		{
			DeleteTargets();
		}
		catch (Exception)
		{
			targetL = (targetR = 0);
		}
		CoopUtil.DeleteEntity(num);
		ped = 0;
		taskMode = 0;
		skyOn = false;
	}

	public void Delete()
	{
		DeletePed();
		ClearProjectiles();
		CoopUtil.RemoveBlip(ref waypoint);
		veh = 0;
		VehicleId = 0;
		CoopUtil.ClearCopies();
		veh = 0;
		VehicleId = 0;
	}
}
