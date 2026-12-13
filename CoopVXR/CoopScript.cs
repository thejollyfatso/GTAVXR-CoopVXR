using System;
using System.Collections.Generic;
using System.Globalization;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;

public class CoopScript : Script
{
	private class Contact
	{
		public string Name;

		public int Slot;

		public int Kind;
	}

	public const string Version = "v2.5.1";

	private const int SendEveryMs = 50;

	private readonly CoopSession session = new CoopSession();

	private readonly WorldSync world = new WorldSync();

	private Remote remote;

	private int nextSend;

	private int nextHeat;

	private int nextRelations;

	private int nextClock;

	private bool wasShooting;

	private bool tethered;

	private bool teleportPending;

	private int lastRemoteWanted;

	private int lastClip = -1;

	private uint clipWeapon;

	private bool handsLogged;

	private int payStage;

	private int payDigit;

	private long payAmount;

	private int payBase;

	private readonly List<string> relayChannels = new List<string>();

	private readonly List<byte[]> relayData = new List<byte[]>();

	private bool clockLogged;

	private const int BarrelFlags = 287;

	private readonly Throws throws = new Throws();

	private readonly List<Contact> contacts = new List<Contact>();

	private static readonly int HashFlashhand = CoopUtil.Joaat("cellphone_flashhand");

	private static readonly int HashAppContacts = CoopUtil.Joaat("appcontacts");

	private const int CONTROL_PHONE_SELECT = 176;

	private int movieModel;

	private int movieHandle;

	private bool selectWasDown;

	private bool contactsWasOpen;

	private int selectQuery = -1;

	private int dialSound = -1;

	private int answerAt = -1;

	private int closeAt = -1;

	private int hideNoteAt = -1;

	private int callScaleform;

	private Contact calling;

	public CoopScript()
	{
		base.Interval = 0;
		CoopSettings.Load();
		session.LocalName = CoopSettings.Str("PlayerName", "Player");
		session.Log = CoopUtil.Log;
		CoopRelay.Log = CoopUtil.Log;
		contacts.Add(new Contact
		{
			Name = CoopSettings.Str("TeleportContactName", "Co-op Teleport"),
			Slot = (int)CoopSettings.Num("TeleportContactIndex", 0f),
			Kind = 2
		});
		contacts.Add(new Contact
		{
			Name = CoopSettings.Str("HostContactName", "Host Co-op"),
			Slot = (int)CoopSettings.Num("HostContactIndex", 1f),
			Kind = 0
		});
		contacts.Add(new Contact
		{
			Name = CoopSettings.Str("JoinContactName", "Join Co-op"),
			Slot = (int)CoopSettings.Num("JoinContactIndex", 2f),
			Kind = 1
		});
		contacts.Add(new Contact
		{
			Name = CoopSettings.Str("PayContactName", "BuckMe"),
			Slot = (int)CoopSettings.Num("PayContactIndex", 3f),
			Kind = 3
		});
		contacts.Add(new Contact
		{
			Name = CoopSettings.Str("ResyncContactName", "Co-op Resync"),
			Slot = (int)CoopSettings.Num("ResyncContactIndex", 4f),
			Kind = 4
		});
		payBase = (int)CoopSettings.Num("PayAmountIndex", 90f);
		base.Tick += OnTick;
		base.Aborted += OnAborted;
		string text = string.Empty;
		for (int i = 0; i < contacts.Count; i++)
		{
			string text2 = text;
			text = text2 + ((i <= 0) ? string.Empty : ", ") + "'" + contacts[i].Name + "' at " + contacts[i].Slot;
		}
		CoopUtil.Log("loaded v2.5.1, contacts " + text + ", amounts at " + payBase + "-" + (payBase + 8) + ", relay API " + 2);
	}

	private string Request(int kind)
	{
		switch (kind)
		{
		case 3:
			return Pay();
		case 4:
			if (!session.Connected)
			{
				return "Not connected to anyone.";
			}
			Resync("you asked");
			session.Send(CoopSession.ResyncPacket());
			return "Resynced: every copy is being made again, on both sides.";
		case 2:
			if (!session.Connected || remote == null || remote.Latest == null)
			{
				return "Not connected to anyone.";
			}
			teleportPending = true;
			return "Teleporting to " + (session.PeerName ?? "the other player") + "...";
		default:
		{
			bool flag = kind == 0;
			if (session.Active)
			{
				string text = ((!session.IsHost) ? "the session" : "hosting");
				EndSession();
				return "Left " + text + ".";
			}
			int port = (int)CoopSettings.Num("Port", 4620f);
			if (flag)
			{
				string text2 = session.StartHost(port);
				return text2 ?? "Hosting. Waiting for the other player to join...";
			}
			string text3 = CoopSettings.Str("HostIP", string.Empty);
			string text4 = session.StartJoin(text3, port, Game.GameTime);
			return text4 ?? ("Joining " + text3 + "...");
		}
		}
	}

	private string Pay()
	{
		if (payStage == 0)
		{
			if (!session.Connected)
			{
				return "Not connected to anyone.";
			}
			payStage = 1;
			payDigit = 0;
			payAmount = 0L;
			CoopUtil.Log("pay: amounts shown");
			return "Pick an amount at the bottom of your contacts.";
		}
		long num = payAmount;
		payStage = 0;
		payDigit = 0;
		payAmount = 0L;
		if (num <= 0)
		{
			CoopUtil.Log("pay: nothing picked");
			return "No amount picked.";
		}
		if (!session.Connected)
		{
			CoopUtil.Log("pay: not connected");
			return "Not connected to anyone.";
		}
		int num2 = CoopUtil.Cash();
		if (num2 < 0 || num > num2)
		{
			CoopUtil.Log("pay: $" + num + " refused, cash " + num2);
			return "Not enough cash.";
		}
		CoopUtil.SetCash(num2 - (int)num);
		session.Send(CoopSession.MoneyPacket((int)num));
		CoopUtil.Log("pay: sent $" + num + " (cash " + num2 + " -> " + (num2 - (int)num) + ")");
		return "Sent " + Money(num) + " to " + (session.PeerName ?? "the other player") + ".";
	}

	private void Paid(int amount)
	{
		string text = session.PeerName ?? "The other player";
		int num = CoopUtil.Cash();
		if (num < 0 || amount <= 0)
		{
			CoopUtil.Log("pay: received $" + amount + " but this character has no cash stat (model not Michael/Franklin/Trevor)");
			return;
		}
		int num2 = (int)Math.Min(2147483647L, (long)num + (long)amount);
		CoopUtil.SetCash(num2);
		CoopUtil.Log("pay: received $" + amount + " (cash " + num + " -> " + num2 + ")");
		CoopUtil.Msg("Co-op", "Money", text + " sent you " + Money(amount) + ".");
	}

	private static string Money(long amount)
	{
		return "$" + amount.ToString("N0", CultureInfo.InvariantCulture);
	}

	private int PayNumber(int slot)
	{
		int num = payBase + 9 - slot;
		return (num >= 1 && num <= 9) ? num : 0;
	}

	private long PayValue(int n)
	{
		if (payStage == 1)
		{
			return n;
		}
		long num = payDigit;
		for (int i = 0; i < n; i++)
		{
			num *= 10;
		}
		return num;
	}

	private void DrawPay(int h)
	{
		for (int i = 1; i <= 9; i++)
		{
			DrawContact(h, payBase + 9 - i, Money(PayValue(i)));
		}
	}

	private void PickPay(int h, int slot, int n)
	{
		if (payStage == 1)
		{
			payDigit = n;
			payAmount = n;
			payStage = 2;
		}
		else
		{
			payAmount = PayValue(n);
		}
		CoopUtil.Log("pay: picked " + Money(payAmount));
		hideNoteAt = Game.GameTime + 50;
		DrawPay(h);
		Function.Call(Hash.BEGIN_SCALEFORM_MOVIE_METHOD, h, "DISPLAY_VIEW");
		Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 2);
		Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, slot);
		Function.Call(Hash.END_SCALEFORM_MOVIE_METHOD);
	}

	private void Relay()
	{
		PlayerState playerState = ((remote != null) ? remote.Latest : null);
		float[] pos = ((playerState == null) ? null : new float[3] { playerState.Px, playerState.Py, playerState.Pz });
		CoopRelay.SetState(isConnected: true, session.PeerName, pos);
		CoopRelay.SetPeerPed((remote != null) ? remote.PedHandle : 0);
		relayChannels.Clear();
		relayData.Clear();
		if (CoopRelay.Drain(relayChannels, relayData) != 0)
		{
			for (int i = 0; i < relayData.Count; i++)
			{
				session.Send(CoopSession.RelayPacket(relayChannels[i], relayData[i]));
				CoopUtil.Log("relay: sent " + relayData[i].Length + " bytes on '" + relayChannels[i] + "'");
			}
		}
	}

	private void EndSession()
	{
		session.Stop();
		DropRemote();
		CoopRelay.SetState(isConnected: false, null, null);
	}

	private void DropRemote()
	{
		try
		{
			if (remote != null)
			{
				remote.Delete();
			}
		}
		catch (Exception ex)
		{
			CoopUtil.Log("remove puppet error: " + ex.Message);
		}
		remote = null;
		try
		{
			world.Clear();
		}
		catch (Exception ex2)
		{
			CoopUtil.Log("world clear error: " + ex2.Message);
		}
		tethered = false;
	}

	private void OnTick(object sender, EventArgs e)
	{
		try
		{
			PhoneUpdate();
		}
		catch (Exception ex)
		{
			CoopUtil.Log("phone error: " + ex.GetType().Name + ": " + ex.Message);
		}
		if (!session.Active)
		{
			CoopRelay.SetState(isConnected: false, null, null);
			return;
		}
		int gameTime = Game.GameTime;
		try
		{
			Receive(gameTime);
		}
		catch (Exception ex2)
		{
			CoopUtil.Log("receive error: " + ex2.GetType().Name + ": " + ex2.Message);
		}
		if (!session.Connected)
		{
			CoopRelay.SetState(isConnected: false, null, null);
			return;
		}
		try
		{
			Relay();
		}
		catch (Exception ex3)
		{
			CoopUtil.Log("relay error: " + ex3.GetType().Name + ": " + ex3.Message);
		}
		try
		{
			SendLocal(gameTime);
		}
		catch (Exception ex4)
		{
			CoopUtil.Log("send error: " + ex4.GetType().Name + ": " + ex4.Message);
		}
		try
		{
			if (remote != null)
			{
				remote.Update(gameTime, session);
			}
		}
		catch (Exception ex5)
		{
			CoopUtil.Log("puppet error: " + ex5.GetType().Name + ": " + ex5.Message);
		}
		try
		{
			world.Send(gameTime, session, remote);
		}
		catch (Exception ex6)
		{
			CoopUtil.Log("world send error: " + ex6.GetType().Name + ": " + ex6.Message);
		}
		try
		{
			world.Density();
		}
		catch (Exception ex7)
		{
			CoopUtil.Log("world density error: " + ex7.GetType().Name + ": " + ex7.Message);
		}
		try
		{
			world.Update(gameTime, session, remote);
		}
		catch (Exception ex8)
		{
			CoopUtil.Log("world error: " + ex8.GetType().Name + ": " + ex8.Message);
		}
		try
		{
			Heat(gameTime);
		}
		catch (Exception ex9)
		{
			CoopUtil.Log("heat error: " + ex9.GetType().Name + ": " + ex9.Message);
		}
		try
		{
			Relations(gameTime);
		}
		catch (Exception ex10)
		{
			CoopUtil.Log("relations error: " + ex10.GetType().Name + ": " + ex10.Message);
		}
		try
		{
			SendClock(gameTime);
		}
		catch (Exception ex11)
		{
			CoopUtil.Log("clock error: " + ex11.GetType().Name + ": " + ex11.Message);
		}
		if (!teleportPending || closeAt >= 0 || answerAt >= 0)
		{
			return;
		}
		teleportPending = false;
		try
		{
			Teleport();
		}
		catch (Exception ex12)
		{
			CoopUtil.Log("teleport error: " + ex12.GetType().Name + ": " + ex12.Message);
		}
	}

	private void Heat(int now)
	{
		if (now < nextHeat)
		{
			return;
		}
		nextHeat = now + 200;
		PlayerState playerState = ((remote != null) ? remote.Latest : null);
		int handle = Game.Player.Character.Handle;
		int handle2 = Game.Player.Handle;
		if (playerState == null)
		{
			tethered = false;
			return;
		}
		float num = CoopUtil.Pos(handle).DistanceTo(new Vector3(playerState.Px, playerState.Py, playerState.Pz));
		bool flag = num <= CoopSettings.Num("HeatRadius", 20f) && !CoopUtil.Dead(handle) && !playerState.Has(1) && !Function.Call<bool>(Hash.IS_PLAYER_BEING_ARRESTED, handle2, true);
		int num2 = Function.Call<int>(Hash.GET_PLAYER_WANTED_LEVEL, handle2);
		int wanted = playerState.Wanted;
		bool flag2 = flag && wanted > num2 && (!tethered || wanted > lastRemoteWanted);
		if (flag != tethered)
		{
			CoopUtil.Log((!flag) ? "heat untethered" : "heat tethered");
		}
		tethered = flag;
		lastRemoteWanted = wanted;
		if (flag2)
		{
			Function.Call(Hash.SET_PLAYER_WANTED_LEVEL, handle2, wanted, false);
			Function.Call(Hash.SET_PLAYER_WANTED_LEVEL_NOW, handle2, false);
			CoopUtil.Log("heat: wanted level raised to " + wanted + " (shared)");
		}
	}

	private void Teleport()
	{
		PlayerState playerState = ((remote != null) ? remote.Latest : null);
		if (playerState == null)
		{
			return;
		}
		int handle = Game.Player.Character.Handle;
		Function.Call(Hash.DO_SCREEN_FADE_OUT, 400);
		int num = Game.GameTime + 1000;
		while (!Function.Call<bool>(Hash.IS_SCREEN_FADED_OUT) && Game.GameTime < num)
		{
			Script.Wait(0);
		}
		int seatedVehicle = remote.SeatedVehicle;
		bool flag = false;
		if (seatedVehicle != 0)
		{
			int num2 = CoopUtil.FreeSeat(seatedVehicle, orDriver: true);
			if (num2 != -2)
			{
				Function.Call(Hash.SET_PED_INTO_VEHICLE, handle, seatedVehicle, num2);
				flag = true;
			}
		}
		if (!flag)
		{
			float num3 = playerState.Heading * (float)Math.PI / 180f;
			Vector3 vector = new Vector3(playerState.Px + (float)Math.Sin(num3) * 1.5f, playerState.Py - (float)Math.Cos(num3) * 1.5f, playerState.Pz);
			Function.Call(Hash.REQUEST_COLLISION_AT_COORD, vector.X, vector.Y, vector.Z);
			Function.Call(Hash.SET_ENTITY_COORDS, handle, vector.X, vector.Y, vector.Z, false, false, false, false);
			Function.Call(Hash.FREEZE_ENTITY_POSITION, handle, true);
			num = Game.GameTime + 5000;
			while (!Function.Call<bool>(Hash.HAS_COLLISION_LOADED_AROUND_ENTITY, handle) && Game.GameTime < num)
			{
				Function.Call(Hash.REQUEST_COLLISION_AT_COORD, vector.X, vector.Y, vector.Z);
				Script.Wait(0);
			}
			Function.Call(Hash.FREEZE_ENTITY_POSITION, handle, false);
			Function.Call(Hash.SET_ENTITY_HEADING, handle, playerState.Heading);
		}
		Function.Call(Hash.DO_SCREEN_FADE_IN, 400);
		CoopUtil.Log("teleported to the other player" + ((!flag) ? (" at " + CoopUtil.Fmt(new Vector3(playerState.Px, playerState.Py, playerState.Pz))) : " (into their vehicle)"));
	}

	private void Receive(int now)
	{
		foreach (Msg item in session.Poll(now))
		{
			switch (item.Type)
			{
			case MsgType.Welcome:
				CoopUtil.Msg("Co-op", "Connected", (!session.IsHost) ? ("Joined " + item.Text + ".") : (item.Text + " joined."));
				break;
			case MsgType.Reject:
				CoopUtil.Msg("Co-op", "Couldn't join", item.Text);
				break;
			case MsgType.Bye:
				DropRemote();
				if (item.Text == "timeout")
				{
					CoopUtil.Msg("Co-op", "Connection lost", (!session.IsHost) ? "Trying to reconnect..." : "Waiting for the other player to rejoin...");
				}
				else
				{
					CoopUtil.Msg("Co-op", "Disconnected", (!session.IsHost) ? "The host ended the session." : "The other player left. Still hosting.");
				}
				if (!session.IsHost && item.Text != "timeout")
				{
					session.Stop();
				}
				break;
			case MsgType.State:
				if (remote == null)
				{
					remote = new Remote(session.PeerName);
				}
				remote.Push(item.State, now);
				break;
			case MsgType.Shot:
				if (remote != null)
				{
					remote.Shoot(item.Weapon, new Vector3(item.X, item.Y, item.Z));
				}
				break;
			case MsgType.Entities:
				world.Receive(item, now);
				break;
			case MsgType.EntityShot:
				world.Shot(item);
				break;
			case MsgType.Money:
				Paid(item.Cash);
				break;
			case MsgType.Relay:
				CoopRelay.Deliver(item.Channel, item.Data);
				CoopUtil.Log("relay: received " + item.Data.Length + " bytes on '" + item.Channel + "'");
				break;
			case MsgType.Damage:
				if (item.Id == 0)
				{
					TakeHit(item);
				}
				else
				{
					world.OnDamage(item);
				}
				break;
			case MsgType.Handover:
				world.OnHandover(item, session);
				break;
			case MsgType.Adopted:
				world.OnAdopted(item);
				break;
			case MsgType.Resync:
				Resync("the other player asked");
				CoopUtil.Msg("Co-op", "Resync", (session.PeerName ?? "The other player") + " resynced. Every copy is being made again.");
				break;
			case MsgType.Clock:
				if (!session.IsHost)
				{
					ApplyClock(item);
				}
				break;
			case MsgType.Models:
				world.OnModels(item, now);
				break;
			}
		}
	}

	private void Resync(string why)
	{
		world.Resync();
		if (remote != null)
		{
			remote.Resync();
		}
		CoopUtil.Log("resync (" + why + "): copies made again from the owners' records");
	}

	private void Relations(int now)
	{
		if (now >= nextRelations)
		{
			nextRelations = now + 1000;
			PlayerState playerState = ((remote != null) ? remote.Latest : null);
			CoopUtil.MirrorRelations(playerState != null && playerState.Wanted > 0);
		}
	}

	private void SendClock(int now)
	{
		if (session.IsHost && now >= nextClock)
		{
			nextClock = now + 2000;
			OutputArgument outputArgument = new OutputArgument();
			OutputArgument outputArgument2 = new OutputArgument();
			OutputArgument outputArgument3 = new OutputArgument();
			Function.Call(Hash.GET_CURR_WEATHER_STATE, outputArgument, outputArgument2, outputArgument3);
			session.Send(CoopSession.ClockPacket(Function.Call<int>(Hash.GET_CLOCK_HOURS), Function.Call<int>(Hash.GET_CLOCK_MINUTES), Function.Call<int>(Hash.GET_CLOCK_SECONDS), outputArgument.GetResult<uint>(), outputArgument2.GetResult<uint>(), outputArgument3.GetResult<float>()));
		}
	}

	private void ApplyClock(Msg m)
	{
		int num = Function.Call<int>(Hash.GET_CLOCK_HOURS) * 60 + Function.Call<int>(Hash.GET_CLOCK_MINUTES);
		int num2 = m.Hour * 60 + m.Minute;
		int num3 = Math.Abs(num - num2);
		if (Math.Min(num3, 1440 - num3) > 1)
		{
			Function.Call(Hash.SET_CLOCK_TIME, (int)m.Hour, (int)m.Minute, (int)m.Second);
		}
		Function.Call(Hash.SET_CURR_WEATHER_STATE, m.Weather1, m.Weather2, Math.Max(0f, Math.Min(1f, m.WeatherMix)));
		if (!clockLogged)
		{
			clockLogged = true;
			CoopUtil.Log("time and weather follow the host");
		}
	}

	private void TakeHit(Msg m)
	{
		int handle = Game.Player.Character.Handle;
		if (!CoopUtil.Dead(handle))
		{
			int num = Function.Call<int>(Hash.GET_ENTITY_HEALTH, handle);
			bool flag = m.Bone == 31086;
			CoopUtil.ApplyHit(handle, m.Amount, m.Weapon, flag);
			CoopUtil.Log("hit on the other side: " + m.Amount + ((!flag) ? string.Empty : " (head)") + ", health " + num + " -> " + Function.Call<int>(Hash.GET_ENTITY_HEALTH, handle));
		}
	}

	private void SendLocal(int now)
	{
		int handle = Game.Player.Character.Handle;
		bool flag = Function.Call<bool>(Hash.IS_PED_SHOOTING, handle);
		uint num = (uint)Function.Call<int>(Hash.GET_SELECTED_PED_WEAPON, handle);
		OutputArgument outputArgument = new OutputArgument();
		int num2 = ((!Function.Call<bool>(Hash.GET_AMMO_IN_CLIP, handle, num, outputArgument)) ? (-1) : outputArgument.GetResult<int>());
		if (!flag && num == clipWeapon && num2 >= 0 && lastClip >= 0 && num2 < lastClip && !Function.Call<bool>(Hash.IS_PED_RELOADING, handle))
		{
			flag = true;
		}
		lastClip = num2;
		clipWeapon = num;
		throws.Update(handle, now);
		if (flag && !Throws.IsProjectileWeapon(num))
		{
			if (!Barrel(handle, out var at))
			{
				OutputArgument outputArgument2 = new OutputArgument();
				at = ((!Function.Call<bool>(Hash.GET_PED_LAST_WEAPON_IMPACT_COORD, handle, outputArgument2)) ? AimPoint() : outputArgument2.GetResult<Vector3>());
			}
			session.Send(CoopSession.ShotPacket(num, at.X, at.Y, at.Z));
		}
		wasShooting = flag;
		if (now >= nextSend)
		{
			nextSend = now + 50;
			session.Send(CoopSession.StatePacket(Capture(handle, now)));
		}
	}

	private static bool Barrel(int me, out Vector3 at)
	{
		at = Vector3.Zero;
		int num = Function.Call<int>(Hash.GET_CURRENT_PED_WEAPON_ENTITY_INDEX, me, false);
		if (num == 0 || !CoopUtil.Exists(num))
		{
			return false;
		}
		int num2 = Function.Call<int>(Hash.GET_ENTITY_BONE_INDEX_BY_NAME, num, "gun_muzzle");
		if (num2 == -1)
		{
			return false;
		}
		Vector3 vector = Function.Call<Vector3>(Hash.GET_WORLD_POSITION_OF_ENTITY_BONE, num, num2);
		Vector3 vector2 = Function.Call<Vector3>(Hash.GET_OFFSET_FROM_ENTITY_GIVEN_WORLD_COORDS, num, vector.X, vector.Y, vector.Z);
		float num3 = Math.Abs(vector2.X);
		float num4 = Math.Abs(vector2.Y);
		float num5 = Math.Abs(vector2.Z);
		Vector3 vector3 = ((num3 >= num4 && num3 >= num5) ? new Vector3(Math.Sign(vector2.X), 0f, 0f) : ((!(num4 >= num5)) ? new Vector3(0f, 0f, Math.Sign(vector2.Z)) : new Vector3(0f, Math.Sign(vector2.Y), 0f)));
		Vector3 vector4 = Function.Call<Vector3>(Hash.GET_OFFSET_FROM_ENTITY_IN_WORLD_COORDS, num, 0f, 0f, 0f);
		Vector3 vector5 = Function.Call<Vector3>(Hash.GET_OFFSET_FROM_ENTITY_IN_WORLD_COORDS, num, vector3.X, vector3.Y, vector3.Z);
		Vector3 vector6 = vector5 - vector4;
		float num6 = vector6.Length();
		if (num6 < 0.0001f)
		{
			return false;
		}
		vector6 *= 1f / num6;
		Vector3 vector7 = vector + vector6 * 0.05f;
		Vector3 vector8 = vector + vector6 * 200f;
		int num7 = Function.Call<int>(Hash.START_EXPENSIVE_SYNCHRONOUS_SHAPE_TEST_LOS_PROBE, vector7.X, vector7.Y, vector7.Z, vector8.X, vector8.Y, vector8.Z, 287, me, 7);
		OutputArgument outputArgument = new OutputArgument();
		OutputArgument outputArgument2 = new OutputArgument();
		OutputArgument outputArgument3 = new OutputArgument();
		OutputArgument outputArgument4 = new OutputArgument();
		Function.Call<int>(Hash.GET_SHAPE_TEST_RESULT, num7, outputArgument, outputArgument2, outputArgument3, outputArgument4);
		at = ((!outputArgument.GetResult<bool>()) ? vector8 : outputArgument2.GetResult<Vector3>());
		return true;
	}

	private static Vector3 AimPoint()
	{
		Vector3 vector = Function.Call<Vector3>(Hash.GET_GAMEPLAY_CAM_COORD);
		Vector3 vector2 = Function.Call<Vector3>(Hash.GET_GAMEPLAY_CAM_ROT, 2);
		double num = (double)vector2.X * Math.PI / 180.0;
		double num2 = (double)vector2.Z * Math.PI / 180.0;
		Vector3 vector3 = new Vector3((float)((0.0 - Math.Sin(num2)) * Math.Cos(num)), (float)(Math.Cos(num2) * Math.Cos(num)), (float)Math.Sin(num));
		return vector + vector3 * 30f;
	}

	private PlayerState Capture(int me, int now)
	{
		PlayerState playerState = new PlayerState();
		playerState.Time = now;
		Vector3 vector = CoopUtil.Pos(me);
		Vector3 vector2 = Function.Call<Vector3>(Hash.GET_ENTITY_VELOCITY, me);
		playerState.Px = vector.X;
		playerState.Py = vector.Y;
		playerState.Pz = vector.Z;
		playerState.Vx = vector2.X;
		playerState.Vy = vector2.Y;
		playerState.Vz = vector2.Z;
		playerState.Heading = Function.Call<float>(Hash.GET_ENTITY_HEADING, me);
		playerState.Model = Function.Call<int>(Hash.GET_ENTITY_MODEL, me);
		playerState.Health = (short)Function.Call<int>(Hash.GET_ENTITY_HEALTH, me);
		playerState.Armor = (short)Function.Call<int>(Hash.GET_PED_ARMOUR, me);
		playerState.Weapon = (uint)Function.Call<int>(Hash.GET_SELECTED_PED_WEAPON, me);
		byte b = 0;
		if (CoopUtil.Dead(me))
		{
			b |= 1;
		}
		if (Function.Call<bool>(Hash.IS_PED_RAGDOLL, me))
		{
			b |= 2;
		}
		if (Function.Call<bool>(Hash.IS_PED_JUMPING, me))
		{
			b |= 4;
		}
		if (Function.Call<bool>(Hash.IS_PLAYER_FREE_AIMING, Game.Player.Handle) || wasShooting)
		{
			b |= 8;
		}
		Vector3 vector3 = AimPoint();
		playerState.Ax = vector3.X;
		playerState.Ay = vector3.Y;
		playerState.Az = vector3.Z;
		playerState.Wanted = (byte)Function.Call<int>(Hash.GET_PLAYER_WANTED_LEVEL, Game.Player.Handle);
		if (Function.Call<bool>(Hash.IS_WAYPOINT_ACTIVE))
		{
			int num = Function.Call<int>(Hash.GET_FIRST_BLIP_INFO_ID, 8);
			if (num != 0)
			{
				Vector3 vector4 = Function.Call<Vector3>(Hash.GET_BLIP_INFO_ID_COORD, num);
				playerState.Wx = vector4.X;
				playerState.Wy = vector4.Y;
				b |= 0x80;
			}
		}
		for (int i = 0; i < 12; i++)
		{
			playerState.Draw[i] = (short)Function.Call<int>(Hash.GET_PED_DRAWABLE_VARIATION, me, i);
			playerState.Tex[i] = (byte)Function.Call<int>(Hash.GET_PED_TEXTURE_VARIATION, me, i);
		}
		for (int j = 0; j < 3; j++)
		{
			playerState.PropIdx[j] = (short)Function.Call<int>(Hash.GET_PED_PROP_INDEX, me, j, 0);
			playerState.PropTex[j] = (byte)Math.Max(0, Function.Call<int>(Hash.GET_PED_PROP_TEXTURE_INDEX, me, j));
		}
		if (Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, me, false))
		{
			int num2 = Function.Call<int>(Hash.GET_VEHICLE_PED_IS_IN, me, false);
			if (num2 != 0)
			{
				b |= 0x10;
				playerState.Seat = (sbyte)CoopUtil.SeatOf(num2, me);
				if (playerState.Seat == -1)
				{
					b |= 0x40;
				}
				int num3 = CoopUtil.OwnerOf(num2);
				if (num3 != 0)
				{
					b |= 0x20;
					playerState.VehId = num3;
				}
				if (num3 == 0 || playerState.Seat == -1)
				{
					if (num3 == 0)
					{
						playerState.VehId = num2;
					}
					playerState.VehModel = Function.Call<int>(Hash.GET_ENTITY_MODEL, num2);
					Vector3 vector5 = CoopUtil.Pos(num2);
					Vector3 vector6 = Function.Call<Vector3>(Hash.GET_ENTITY_ROTATION, num2, 2);
					Vector3 vector7 = Function.Call<Vector3>(Hash.GET_ENTITY_VELOCITY, num2);
					playerState.VPx = vector5.X;
					playerState.VPy = vector5.Y;
					playerState.VPz = vector5.Z;
					playerState.VRx = vector6.X;
					playerState.VRy = vector6.Y;
					playerState.VRz = vector6.Z;
					playerState.VVx = vector7.X;
					playerState.VVy = vector7.Y;
					playerState.VVz = vector7.Z;
					OutputArgument outputArgument = new OutputArgument();
					OutputArgument outputArgument2 = new OutputArgument();
					Function.Call(Hash.GET_VEHICLE_COLOURS, num2, outputArgument, outputArgument2);
					playerState.Prim = (byte)outputArgument.GetResult<int>();
					playerState.Sec = (byte)outputArgument2.GetResult<int>();
					byte b2 = 0;
					if (Function.Call<bool>(Hash.GET_IS_VEHICLE_ENGINE_RUNNING, num2))
					{
						b2 |= 1;
					}
					if (Function.Call<bool>(Hash.IS_VEHICLE_SIREN_ON, num2))
					{
						b2 |= 2;
					}
					if (Function.Call<bool>(Hash.IS_HORN_ACTIVE, num2))
					{
						b2 |= 4;
					}
					if (CoopUtil.Dead(num2))
					{
						b2 |= 0x20;
					}
					if (playerState.Seat == -1)
					{
						if (Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 71) > 0.2f)
						{
							b2 |= 8;
						}
						if (Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 72) > 0.2f)
						{
							b2 |= 0x10;
						}
					}
					playerState.VFlags = b2;
					playerState.Dmg = CoopUtil.ReadDamage(num2);
				}
			}
		}
		playerState.Freefall = (b & 0x10) == 0 && Function.Call<bool>(Hash.IS_PED_IN_PARACHUTE_FREE_FALL, me);
		if (!CoopUtil.Dead(me))
		{
			Hands.Read(me, 18905, playerState.HandL);
			Hands.Read(me, 57005, playerState.HandR);
			Hands.Read(me, 31086, playerState.Head);
			playerState.Hands = true;
			if (!handsLogged)
			{
				handsLogged = true;
				CoopUtil.Log("hands: sending yours (left " + Hands.Fmt(playerState.HandL) + ", right " + Hands.Fmt(playerState.HandR) + ")");
			}
		}
		throws.Fill(playerState, now);
		playerState.Flags = b;
		return playerState;
	}

	private void OnAborted(object sender, EventArgs e)
	{
		CoopUtil.Log("script stopping (game closing or scripts reloading)");
		try
		{
			EndSession();
		}
		catch (Exception ex)
		{
			CoopUtil.Log("end session error: " + ex);
		}
		try
		{
			Function.Call(Hash.DO_SCREEN_FADE_IN, 0);
		}
		catch (Exception)
		{
		}
	}

	private int PhoneMovie()
	{
		int num = Function.Call<int>(Hash.GET_ENTITY_MODEL, Game.Player.Character.Handle);
		if (num == movieModel && movieHandle != 0)
		{
			return movieHandle;
		}
		string text = "cellphone_ifruit";
		if (num == CoopUtil.Joaat("player_one"))
		{
			text = "cellphone_badger";
		}
		else if (num == CoopUtil.Joaat("player_two"))
		{
			text = "cellphone_facade";
		}
		movieHandle = Function.Call<int>(Hash.REQUEST_SCALEFORM_MOVIE, text);
		movieModel = num;
		return movieHandle;
	}

	private void PhoneUpdate()
	{
		int gameTime = Game.GameTime;
		if (hideNoteAt >= 0 && gameTime >= hideNoteAt)
		{
			hideNoteAt = -1;
			RemoveActiveNotification();
		}
		if (answerAt >= 0 && gameTime >= answerAt)
		{
			answerAt = -1;
			StopDial();
			DisplayCallUI(callScaleform, calling.Name, "CELL_219");
			string text = Request(calling.Kind);
			if (text != null)
			{
				CoopUtil.Msg("Co-op", calling.Name, text);
			}
			closeAt = gameTime + 1500;
		}
		if (closeAt >= 0 && gameTime >= closeAt)
		{
			closeAt = -1;
			ClosePhone();
			return;
		}
		if (Function.Call<int>(Hash.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, HashFlashhand) == 0)
		{
			selectWasDown = false;
			contactsWasOpen = false;
			selectQuery = -1;
			return;
		}
		int num = PhoneMovie();
		if (num == 0 || !Function.Call<bool>(Hash.HAS_SCALEFORM_MOVIE_LOADED, num))
		{
			movieHandle = 0;
			return;
		}
		bool flag = Function.Call<int>(Hash.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, HashAppContacts) > 0;
		bool flag2 = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 176);
		if (flag)
		{
			for (int i = 0; i < contacts.Count; i++)
			{
				DrawContact(num, contacts[i].Slot, contacts[i].Name);
			}
			if (payStage > 0)
			{
				DrawPay(num);
			}
			if (flag2 && !selectWasDown && contactsWasOpen && selectQuery < 0 && answerAt < 0)
			{
				Function.Call(Hash.BEGIN_SCALEFORM_MOVIE_METHOD, num, "GET_CURRENT_SELECTION");
				selectQuery = Function.Call<int>(Hash.END_SCALEFORM_MOVIE_METHOD_RETURN_VALUE);
			}
		}
		selectWasDown = flag2;
		contactsWasOpen = flag;
		if (selectQuery < 0 || !Function.Call<bool>(Hash.IS_SCALEFORM_MOVIE_METHOD_RETURN_VALUE_READY, selectQuery))
		{
			return;
		}
		int num2 = Function.Call<int>(Hash.GET_SCALEFORM_MOVIE_METHOD_RETURN_VALUE_INT, selectQuery);
		selectQuery = -1;
		int num3 = ((payStage > 0) ? PayNumber(num2) : 0);
		if (num3 > 0)
		{
			PickPay(num, num2, num3);
			return;
		}
		for (int j = 0; j < contacts.Count; j++)
		{
			if (num2 == contacts[j].Slot)
			{
				StartCall(num, contacts[j]);
				break;
			}
		}
	}

	private static void DrawContact(int h, int slot, string name)
	{
		Function.Call(Hash.BEGIN_SCALEFORM_MOVIE_METHOD, h, "SET_DATA_SLOT");
		Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 2);
		Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, slot);
		Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 0);
		Function.Call(Hash.BEGIN_TEXT_COMMAND_SCALEFORM_STRING, "STRING");
		Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, name);
		Function.Call(Hash.END_TEXT_COMMAND_SCALEFORM_STRING);
		Function.Call(Hash.BEGIN_TEXT_COMMAND_SCALEFORM_STRING, "CELL_999");
		Function.Call(Hash.END_TEXT_COMMAND_SCALEFORM_STRING);
		Function.Call(Hash.BEGIN_TEXT_COMMAND_SCALEFORM_STRING, "CELL_2000");
		Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, "CHAR_DEFAULT");
		Function.Call(Hash.END_TEXT_COMMAND_SCALEFORM_STRING);
		Function.Call(Hash.END_SCALEFORM_MOVIE_METHOD);
	}

	private void StartCall(int h, Contact c)
	{
		Function.Call(Hash.TERMINATE_ALL_SCRIPTS_WITH_THIS_NAME, "appcontacts");
		Function.Call(Hash.TASK_USE_MOBILE_PHONE, Game.Player.Character.Handle, true, 1);
		callScaleform = h;
		calling = c;
		DisplayCallUI(h, c.Name, "CELL_211");
		dialSound = Function.Call<int>(Hash.GET_SOUND_ID);
		Function.Call(Hash.PLAY_SOUND_FRONTEND, dialSound, "Dial_and_Remote_Ring", "Phone_SoundSet_Default", true);
		answerAt = Game.GameTime + 1500;
		hideNoteAt = Game.GameTime + 50;
		CoopUtil.Log("contact called: " + c.Name);
	}

	private void StopDial()
	{
		if (dialSound >= 0)
		{
			Function.Call(Hash.STOP_SOUND, dialSound);
			Function.Call(Hash.RELEASE_SOUND_ID, dialSound);
			dialSound = -1;
		}
	}

	private static void DisplayCallUI(int h, string name, string statusLabel)
	{
		string text = ((!Function.Call<bool>(Hash.DOES_TEXT_LABEL_EXIST, statusLabel)) ? string.Empty : Function.Call<string>(Hash.GET_FILENAME_FOR_AUDIO_CONVERSATION, statusLabel));
		Function.Call(Hash.BEGIN_SCALEFORM_MOVIE_METHOD, h, "SET_DATA_SLOT");
		Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 4);
		Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 0);
		Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 3);
		Function.Call(Hash.BEGIN_TEXT_COMMAND_SCALEFORM_STRING, "STRING");
		Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PHONE_NUMBER, name, -1);
		Function.Call(Hash.END_TEXT_COMMAND_SCALEFORM_STRING);
		Function.Call(Hash.BEGIN_TEXT_COMMAND_SCALEFORM_STRING, "CELL_2000");
		Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, "CHAR_DEFAULT");
		Function.Call(Hash.END_TEXT_COMMAND_SCALEFORM_STRING);
		Function.Call(Hash.BEGIN_TEXT_COMMAND_SCALEFORM_STRING, "STRING");
		Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PHONE_NUMBER, text, -1);
		Function.Call(Hash.END_TEXT_COMMAND_SCALEFORM_STRING);
		Function.Call(Hash.END_SCALEFORM_MOVIE_METHOD);
		Function.Call(Hash.BEGIN_SCALEFORM_MOVIE_METHOD, h, "DISPLAY_VIEW");
		Function.Call(Hash.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 4);
		Function.Call(Hash.END_SCALEFORM_MOVIE_METHOD);
	}

	private static void RemoveActiveNotification()
	{
		try
		{
			int num = Notification.Show(string.Empty);
			Notification.Hide(num);
			Notification.Hide(num - 1);
		}
		catch (Exception)
		{
		}
	}

	private void ClosePhone()
	{
		StopDial();
		Function.Call(Hash.TASK_USE_MOBILE_PHONE, Game.Player.Character.Handle, false, 1);
		if (Function.Call<int>(Hash.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, HashFlashhand) != 0)
		{
			int num = PhoneMovie();
			Function.Call(Hash.BEGIN_SCALEFORM_MOVIE_METHOD, num, "SHUTDOWN_MOVIE");
			Function.Call(Hash.END_SCALEFORM_MOVIE_METHOD);
			Script.Wait(0);
			Function.Call(Hash.DESTROY_MOBILE_PHONE);
			Function.Call(Hash.TERMINATE_ALL_SCRIPTS_WITH_THIS_NAME, "cellphone_flashhand");
			Function.Call(Hash.TERMINATE_ALL_SCRIPTS_WITH_THIS_NAME, "cellphone_controller");
			Script.Wait(0);
			StartGameScript("cellphone_flashhand");
			StartGameScript("cellphone_controller");
			movieHandle = 0;
		}
	}

	private static void StartGameScript(string name)
	{
		Function.Call(Hash.REQUEST_SCRIPT, name);
		int num = Game.GameTime + 5000;
		while (!Function.Call<bool>(Hash.HAS_SCRIPT_LOADED, name))
		{
			if (Game.GameTime > num)
			{
				return;
			}
			Function.Call(Hash.REQUEST_SCRIPT, name);
			Script.Wait(0);
		}
		Function.Call(Hash.START_NEW_SCRIPT, name, 1424);
		Function.Call(Hash.SET_SCRIPT_AS_NO_LONGER_NEEDED, name);
	}
}
