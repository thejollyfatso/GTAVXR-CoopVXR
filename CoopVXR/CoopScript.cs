using System;
using System.Collections.Generic;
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

	public const string Version = "v0.6";

	private const int SendEveryMs = 50;

	private readonly CoopSession session = new CoopSession();

	private readonly WorldSync world = new WorldSync();

	private Remote remote;

	private int nextSend;

	private int nextHeat;

	private bool wasShooting;

	private bool tethered;

	private bool teleportPending;

	private int lastRemoteWanted;

	private readonly List<Contact> contacts = new List<Contact>();

	private static readonly int HashFlashhand = CoopUtil.Joaat("cellphone_flashhand");

	private static readonly int HashAppContacts = CoopUtil.Joaat("appcontacts");

	private const int CONTROL_PHONE_SELECT = 176;

	private int movieModel;

	private int movieHandle;

	private bool selectWasDown;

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
		base.Tick += OnTick;
		base.Aborted += OnAborted;
		string text = "";
		for (int i = 0; i < contacts.Count; i++)
		{
			text = text + ((i > 0) ? ", " : "") + "'" + contacts[i].Name + "' at " + contacts[i].Slot;
		}
		CoopUtil.Log("loaded v0.6, contacts " + text);
	}

	private string Request(int kind)
	{
		if (kind == 2)
		{
			if (!session.Connected || remote == null || remote.Latest == null)
			{
				return "Not connected to anyone.";
			}
			teleportPending = true;
			return "Teleporting to " + (session.PeerName ?? "the other player") + "...";
		}
		bool flag = kind == 0;
		if (session.Active)
		{
			string text = (session.IsHost ? "hosting" : "the session");
			EndSession();
			return "Left " + text + ".";
		}
		int port = (int)CoopSettings.Num("Port", 4620f);
		if (flag)
		{
			return session.StartHost(port) ?? "Hosting. Waiting for the other player to join...";
		}
		string text2 = CoopSettings.Str("HostIP", "");
		return session.StartJoin(text2, port, Game.GameTime) ?? ("Joining " + text2 + "...");
	}

	private void EndSession()
	{
		session.Stop();
		DropRemote();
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
			return;
		}
		try
		{
			SendLocal(gameTime);
		}
		catch (Exception ex3)
		{
			CoopUtil.Log("send error: " + ex3.GetType().Name + ": " + ex3.Message);
		}
		try
		{
			if (remote != null)
			{
				remote.Update(gameTime, session);
			}
		}
		catch (Exception ex4)
		{
			CoopUtil.Log("puppet error: " + ex4.GetType().Name + ": " + ex4.Message);
		}
		try
		{
			world.Send(gameTime, session, remote, session.IsHost);
		}
		catch (Exception ex5)
		{
			CoopUtil.Log("world send error: " + ex5.GetType().Name + ": " + ex5.Message);
		}
		try
		{
			world.Suppress(gameTime, session.IsHost);
		}
		catch (Exception ex6)
		{
			CoopUtil.Log("world suppress error: " + ex6.GetType().Name + ": " + ex6.Message);
		}
		try
		{
			world.Update(gameTime, session, remote);
		}
		catch (Exception ex7)
		{
			CoopUtil.Log("world error: " + ex7.GetType().Name + ": " + ex7.Message);
		}
		try
		{
			Heat(gameTime);
		}
		catch (Exception ex8)
		{
			CoopUtil.Log("heat error: " + ex8.GetType().Name + ": " + ex8.Message);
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
		catch (Exception ex9)
		{
			CoopUtil.Log("teleport error: " + ex9.GetType().Name + ": " + ex9.Message);
		}
	}

	private void Heat(int now)
	{
		if (now < nextHeat)
		{
			return;
		}
		nextHeat = now + 200;
		PlayerState playerState = ((remote == null) ? null : remote.Latest);
		int handle = Game.Player.Character.Handle;
		int handle2 = Game.Player.Handle;
		if (playerState == null)
		{
			tethered = false;
			return;
		}
		bool flag = CoopUtil.Pos(handle).DistanceTo(new Vector3(playerState.Px, playerState.Py, playerState.Pz)) <= CoopSettings.Num("HeatRadius", 20f) && !CoopUtil.Dead(handle) && !playerState.Has(1) && !Function.Call<bool>(Hash.IS_PLAYER_BEING_ARRESTED, handle2, true);
		int num = Function.Call<int>(Hash.GET_PLAYER_WANTED_LEVEL, handle2);
		int wanted = playerState.Wanted;
		bool num2 = flag && wanted > num && (!tethered || wanted > lastRemoteWanted);
		if (flag != tethered)
		{
			CoopUtil.Log(flag ? "heat tethered" : "heat untethered");
		}
		tethered = flag;
		lastRemoteWanted = wanted;
		if (num2)
		{
			Function.Call(Hash.SET_PLAYER_WANTED_LEVEL, handle2, wanted, false);
			Function.Call(Hash.SET_PLAYER_WANTED_LEVEL_NOW, handle2, false);
			CoopUtil.Log("heat: wanted level raised to " + wanted + " (shared)");
		}
	}

	private void Teleport()
	{
		PlayerState playerState = ((remote == null) ? null : remote.Latest);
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
		int vehicleHandle = remote.VehicleHandle;
		bool flag = false;
		if (remote.InOwnVehicle && CoopUtil.Exists(vehicleHandle))
		{
			int num2 = Function.Call<int>(Hash.GET_VEHICLE_MAX_NUMBER_OF_PASSENGERS, vehicleHandle);
			for (int i = 0; i < num2; i++)
			{
				if (flag)
				{
					break;
				}
				if (Function.Call<bool>(Hash.IS_VEHICLE_SEAT_FREE, vehicleHandle, i, false))
				{
					Function.Call(Hash.SET_PED_INTO_VEHICLE, handle, vehicleHandle, i);
					flag = true;
				}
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
		CoopUtil.Log("teleported to the other player" + (flag ? " (into their vehicle)" : (" at " + CoopUtil.Fmt(new Vector3(playerState.Px, playerState.Py, playerState.Pz)))));
	}

	private void Receive(int now)
	{
		foreach (Msg item in session.Poll(now))
		{
			switch (item.Type)
			{
			case MsgType.Welcome:
				CoopUtil.Msg("Co-op", "Connected", session.IsHost ? (item.Text + " joined.") : ("Joined " + item.Text + "."));
				break;
			case MsgType.Reject:
				CoopUtil.Msg("Co-op", "Couldn't join", item.Text);
				break;
			case MsgType.Bye:
				DropRemote();
				if (item.Text == "timeout")
				{
					CoopUtil.Msg("Co-op", "Connection lost", session.IsHost ? "Waiting for the other player to rejoin..." : "Trying to reconnect...");
				}
				else
				{
					CoopUtil.Msg("Co-op", "Disconnected", session.IsHost ? "The other player left. Still hosting." : "The host ended the session.");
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
			case MsgType.Damage:
				ApplyDamage(item.Amount, item.Weapon);
				break;
			case MsgType.Entities:
				world.Receive(item, now);
				break;
			case MsgType.EntityShot:
				world.Shot(item);
				break;
			case MsgType.EntityDamage:
				WorldSync.ApplyDamage(item);
				break;
			}
		}
	}

	private static void ApplyDamage(short amount, uint weapon)
	{
		int handle = Game.Player.Character.Handle;
		if (amount > 0 && !CoopUtil.Dead(handle))
		{
			Function.Call(Hash.APPLY_DAMAGE_TO_PED, handle, (int)amount, false, 0, weapon);
			CoopUtil.Log("took " + amount + " damage from the other player (weapon " + weapon + ")");
		}
	}

	private void SendLocal(int now)
	{
		int handle = Game.Player.Character.Handle;
		bool flag = Function.Call<bool>(Hash.IS_PED_SHOOTING, handle);
		if (flag)
		{
			OutputArgument outputArgument = new OutputArgument();
			Vector3 position = (Function.Call<bool>(Hash.GET_PED_LAST_WEAPON_IMPACT_COORD, handle, outputArgument) ? outputArgument.GetResult<Vector3>() : AimPoint());
			uint weapon = (uint)Function.Call<int>(Hash.GET_SELECTED_PED_WEAPON, handle);
			session.Send(CoopSession.ShotPacket(weapon, position.X, position.Y, position.Z));
			foreach (int puppet in CoopUtil.Puppets)
			{
				if (Function.Call<bool>(Hash.IS_ENTITY_A_PED, puppet))
				{
					float num = CoopUtil.Pos(puppet).DistanceTo(position);
					if (!(num > 1.5f))
					{
						CoopUtil.Log("shot landed " + num.ToString("0.0") + " m from a shared ped (its health here " + Function.Call<int>(Hash.GET_ENTITY_HEALTH, puppet) + ")");
						break;
					}
				}
			}
		}
		wasShooting = flag;
		if (now >= nextSend)
		{
			nextSend = now + 50;
			session.Send(CoopSession.StatePacket(Capture(handle, now)));
		}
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
					playerState.VFlags = b2;
					playerState.Dmg = CoopUtil.ReadDamage(num2);
				}
			}
		}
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
			selectQuery = -1;
			return;
		}
		int num = PhoneMovie();
		if (num == 0 || !Function.Call<bool>(Hash.HAS_SCALEFORM_MOVIE_LOADED, num))
		{
			movieHandle = 0;
			return;
		}
		if (Function.Call<int>(Hash.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, HashAppContacts) > 0)
		{
			for (int i = 0; i < contacts.Count; i++)
			{
				DrawContact(num, contacts[i].Slot, contacts[i].Name);
			}
			bool flag = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 176);
			if (flag && !selectWasDown && selectQuery < 0 && answerAt < 0)
			{
				Function.Call(Hash.BEGIN_SCALEFORM_MOVIE_METHOD, num, "GET_CURRENT_SELECTION");
				selectQuery = Function.Call<int>(Hash.END_SCALEFORM_MOVIE_METHOD_RETURN_VALUE);
			}
			selectWasDown = flag;
		}
		if (selectQuery < 0 || !Function.Call<bool>(Hash.IS_SCALEFORM_MOVIE_METHOD_RETURN_VALUE_READY, selectQuery))
		{
			return;
		}
		int num2 = Function.Call<int>(Hash.GET_SCALEFORM_MOVIE_METHOD_RETURN_VALUE_INT, selectQuery);
		selectQuery = -1;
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
		Function.Call(Hash.TASK_USE_MOBILE_PHONE, Game.Player.Character.Handle, true);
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
		string text = (Function.Call<bool>(Hash.DOES_TEXT_LABEL_EXIST, statusLabel) ? Function.Call<string>(Hash.GET_FILENAME_FOR_AUDIO_CONVERSATION, statusLabel) : "");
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
			int num = Notification.Show("");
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
		Function.Call(Hash.TASK_USE_MOBILE_PHONE, Game.Player.Character.Handle, false);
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
