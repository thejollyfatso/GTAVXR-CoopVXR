using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;

public class CoopModSync : Script
{
	public const string Version = "v2";

	private const string Channel = "CoopModSync";

	private const byte Format = 2;

	private const byte KindGive = 1;

	private const byte KindGiveBack = 2;

	private const byte KindHolding = 3;

	private const byte KindNotHolding = 4;

	private const int RelayApi = 2;

	private const int Dial420Api = 2;

	private const string ModDial420 = "dial420";

	private const string ItemJoint = "joint";

	private int giveIndex = 4;

	private float giveMetres = 5f;

	private string dir;

	private string logPath;

	private bool logOn = true;

	private MethodInfo relayConnected;

	private MethodInfo relayPeerName;

	private MethodInfo relayPeerPos;

	private MethodInfo relaySend;

	private MethodInfo relayTake;

	private MethodInfo relayPeerPed;

	private MethodInfo dialHeld;

	private MethodInfo dialTake;

	private MethodInfo dialGive;

	private MethodInfo dialHeldModel;

	private MethodInfo dialHeldBone;

	private MethodInfo dialHeldAttach;

	private bool relayOk;

	private bool dialOk;

	private bool relayFinal;

	private bool dialFinal;

	private int nextBind;

	private int bindUntil = -1;

	private bool warnedFormat;

	private const int ResendMs = 5000;

	private const int PollMs = 200;

	private int heldModel;

	private int heldBone;

	private float[] heldAt;

	private bool wasConnected;

	private int nextPoll;

	private int nextResend;

	private int wantModel;

	private int wantBone;

	private float[] wantAt;

	private int prop;

	private int propPed;

	private int loadModel;

	private int loadUntil;

	private int failedModel;

	private static readonly int HashFlashhand = Joaat("cellphone_flashhand");

	private static readonly int HashAppContacts = Joaat("appcontacts");

	private const int CONTROL_PHONE_SELECT = 176;

	private const string GiveName = "Give Joint";

	private int movieModel;

	private int movieHandle;

	private bool selectWasDown;

	private int selectQuery = -1;

	private int dialSound = -1;

	private int answerAt = -1;

	private int closeAt = -1;

	private int hideNoteAt = -1;

	private int callScaleform;

	private bool shown;

	private readonly HashSet<string> logged = new HashSet<string>();

	public CoopModSync()
	{
		base.Interval = 0;
		Load();
		base.Tick += OnTick;
		base.Aborted += OnAborted;
		Log("loaded v2, give contact at slot " + giveIndex + ", within " + Num(giveMetres) + " m");
	}

	private void Bind(int now)
	{
		if (relayFinal && dialFinal)
		{
			return;
		}
		if (bindUntil < 0)
		{
			bindUntil = now + 30000;
		}
		if (now < nextBind)
		{
			return;
		}
		nextBind = now + 2000;
		bool flag = now >= bindUntil;
		if (!relayFinal)
		{
			Type t = FindType("CoopRelay");
			string text = Check(t, 2);
			if (text == null)
			{
				relayConnected = Method(t, "IsConnected");
				relayPeerName = Method(t, "PeerName");
				relayPeerPos = Method(t, "PeerPosition");
				relaySend = Method(t, "Send");
				relayTake = Method(t, "Take");
				relayPeerPed = Method(t, "PeerPed");
				relayOk = relayConnected != null && relayPeerName != null && relayPeerPos != null && relaySend != null && relayTake != null && relayPeerPed != null;
				if (!relayOk)
				{
					text = "a method is missing";
				}
			}
			if (relayOk)
			{
				relayFinal = true;
				Log("CoopVXR relay API " + 2 + " found");
			}
			else if (flag)
			{
				relayFinal = true;
				Log("CoopVXR relay off: " + text + " (needs CoopVXR v0.9b)");
			}
		}
		if (dialFinal)
		{
			return;
		}
		Type t2 = FindType("Dial420Api");
		string text2 = Check(t2, 2);
		if (text2 == null)
		{
			dialHeld = Method(t2, "Held");
			dialTake = Method(t2, "Take");
			dialGive = Method(t2, "Give");
			dialHeldModel = Method(t2, "HeldModel");
			dialHeldBone = Method(t2, "HeldBone");
			dialHeldAttach = Method(t2, "HeldAttach");
			dialOk = dialHeld != null && dialTake != null && dialGive != null && dialHeldModel != null && dialHeldBone != null && dialHeldAttach != null;
			if (!dialOk)
			{
				text2 = "a method is missing";
			}
		}
		if (dialOk)
		{
			dialFinal = true;
			Log("Dial420 API " + 2 + " found");
		}
		else if (flag)
		{
			dialFinal = true;
			Log("Dial420 part off: " + text2 + " (needs Dial420 v4.9)");
		}
	}

	private static Type FindType(string name)
	{
		Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
		foreach (Assembly assembly in assemblies)
		{
			Type type = null;
			try
			{
				type = assembly.GetType(name, throwOnError: false);
			}
			catch (Exception)
			{
			}
			if (type != null)
			{
				return type;
			}
		}
		return null;
	}

	private static string Check(Type t, int want)
	{
		if (t == null)
		{
			return "not loaded";
		}
		FieldInfo field = t.GetField("ApiVersion", BindingFlags.Static | BindingFlags.Public);
		if (field == null)
		{
			return "no API version";
		}
		object value = field.GetValue(null);
		if (!(value is int))
		{
			return "no API version";
		}
		if ((int)value != want)
		{
			return "API version " + (int)value + ", this CoopModSync needs " + want;
		}
		return null;
	}

	private static MethodInfo Method(Type t, string name)
	{
		return t.GetMethod(name, BindingFlags.Static | BindingFlags.Public);
	}

	private object Call(MethodInfo m, params object[] args)
	{
		try
		{
			return m.Invoke(null, args);
		}
		catch (Exception ex)
		{
			Exception ex2 = ex.InnerException ?? ex;
			Log("call to " + m.DeclaringType.Name + "." + m.Name + " failed: " + ex2.GetType().Name + ": " + ex2.Message + " (that part is off now)");
			if (m.DeclaringType.Name == "CoopRelay")
			{
				relayOk = false;
			}
			else
			{
				dialOk = false;
			}
			return null;
		}
	}

	private bool Connected()
	{
		return relayOk && Call(relayConnected) as bool? == true;
	}

	private string PeerName()
	{
		string text = ((!relayOk) ? null : (Call(relayPeerName) as string));
		return (!string.IsNullOrEmpty(text)) ? text : "The other player";
	}

	private void OnTick(object sender, EventArgs e)
	{
		int gameTime = Game.GameTime;
		try
		{
			Bind(gameTime);
		}
		catch (Exception ex)
		{
			LogOnce("bind error: " + ex.GetType().Name + ": " + ex.Message);
		}
		try
		{
			PhoneUpdate();
		}
		catch (Exception ex2)
		{
			LogOnce("phone error: " + ex2.GetType().Name + ": " + ex2.Message);
		}
		try
		{
			Receive();
		}
		catch (Exception ex3)
		{
			LogOnce("receive error: " + ex3.GetType().Name + ": " + ex3.Message);
		}
		try
		{
			SendHeld(gameTime);
		}
		catch (Exception ex4)
		{
			LogOnce("held prop send error: " + ex4.GetType().Name + ": " + ex4.Message);
		}
		try
		{
			PuppetProp(gameTime);
		}
		catch (Exception ex5)
		{
			LogOnce("puppet prop error: " + ex5.GetType().Name + ": " + ex5.Message);
		}
	}

	private void OnAborted(object sender, EventArgs e)
	{
		try
		{
			StopDial();
		}
		catch (Exception)
		{
		}
		try
		{
			RemovePuppetProp();
		}
		catch (Exception)
		{
		}
	}

	private bool CanGive()
	{
		if (!dialOk || !Connected())
		{
			return false;
		}
		if (Call(dialHeld) as string != "joint")
		{
			return false;
		}
		return PeerDistance() <= giveMetres;
	}

	private float PeerDistance()
	{
		float[] array = ((!relayOk) ? null : (Call(relayPeerPos) as float[]));
		if (array == null || array.Length < 3)
		{
			return float.MaxValue;
		}
		Vector3 vector = Function.Call<Vector3>(Hash.GET_ENTITY_COORDS, Game.Player.Character.Handle, true);
		float num = vector.X - array[0];
		float num2 = vector.Y - array[1];
		float num3 = vector.Z - array[2];
		return (float)Math.Sqrt(num * num + num2 * num2 + num3 * num3);
	}

	private void Give()
	{
		if (!dialOk)
		{
			Text("Give", "Dial420 v4.9 isn't running.");
		}
		else if (!Connected())
		{
			Text("Give", "Not connected to anyone.");
		}
		else if (Call(dialHeld) as string != "joint")
		{
			Text("Give", "You're not holding a joint.");
		}
		else if (PeerDistance() > giveMetres)
		{
			Text("Give", "Get closer to " + PeerName() + ".");
		}
		else if (Call(dialTake) as bool? != true)
		{
			Text("Give", "You're not holding a joint.");
		}
		else if (!Send(1, "dial420", "joint"))
		{
			Call(dialGive, "joint");
			Text("Give", "Couldn't reach " + PeerName() + ".");
			Log("give: joint not sent (relay refused), put back");
		}
		else
		{
			Text("Give", "Gave the joint to " + PeerName() + ".");
			Log("give: joint sent");
		}
	}

	private bool Send(byte kind, string mod, string item)
	{
		if (!relayOk)
		{
			return false;
		}
		MemoryStream memoryStream = new MemoryStream();
		BinaryWriter binaryWriter = new BinaryWriter(memoryStream);
		binaryWriter.Write((byte)2);
		binaryWriter.Write(kind);
		binaryWriter.Write(mod);
		binaryWriter.Write(item);
		return Call(relaySend, "CoopModSync", memoryStream.ToArray()) as bool? == true;
	}

	private void Receive()
	{
		if (relayOk && Call(relayTake, "CoopModSync") is byte[][] array)
		{
			for (int i = 0; i < array.Length; i++)
			{
				Handle(array[i]);
			}
		}
	}

	private void Handle(byte[] data)
	{
		try
		{
			BinaryReader binaryReader = new BinaryReader(new MemoryStream(data));
			byte b = binaryReader.ReadByte();
			if (b != 2)
			{
				Log("received format " + b + ", this CoopModSync is format " + (byte)2 + ": ignored");
				if (!warnedFormat)
				{
					warnedFormat = true;
					Text("Co-op", PeerName() + " has a different CoopModSync version.");
				}
				return;
			}
			byte b2 = binaryReader.ReadByte();
			string text = binaryReader.ReadString();
			switch (b2)
			{
			case 3:
			{
				int model = binaryReader.ReadInt32();
				int bone = binaryReader.ReadInt32();
				float[] array = new float[6];
				for (int i = 0; i < 6; i++)
				{
					array[i] = binaryReader.ReadSingle();
				}
				GotHolding(text, model, bone, array);
				return;
			}
			case 4:
				GotHolding(text, 0, 0, null);
				return;
			}
			string text2 = binaryReader.ReadString();
			if (text != "dial420" || text2 != "joint")
			{
				Log("received '" + text + "/" + text2 + "': not something this version knows; lost");
				return;
			}
			switch (b2)
			{
			case 1:
				GotJoint();
				break;
			case 2:
				GotJointBack();
				break;
			}
		}
		catch (Exception)
		{
			Log("received a broken packet: ignored");
		}
	}

	private void GotJoint()
	{
		string text = PeerName();
		if (dialOk && Call(dialGive, "joint") as bool? == true)
		{
			Text("Give", text + " gave you a joint.");
			Log("got a joint from " + text);
			return;
		}
		string text2 = (dialOk ? "can't take it right now (already holding one, dead or loading)" : "Dial420 v4.9 isn't running");
		Log("got a joint from " + text + " but " + text2 + ": sending it back");
		if (!Send(2, "dial420", "joint"))
		{
			Log("couldn't send it back: lost");
		}
	}

	private void GotJointBack()
	{
		string text = PeerName();
		if (dialOk && Call(dialGive, "joint") as bool? == true)
		{
			Text("Give", text + " couldn't take the joint. It's back in your hand.");
			Log("joint came back from " + text);
		}
		else
		{
			Text("Give", text + " couldn't take the joint, and it couldn't go back in your hand. It's lost.");
			Log("joint came back from " + text + " but couldn't be put in your hand: lost");
		}
	}

	private void SendHeld(int now)
	{
		if (!Connected())
		{
			wasConnected = false;
		}
		else
		{
			if (!dialOk || now < nextPoll)
			{
				return;
			}
			nextPoll = now + 200;
			int? num = Call(dialHeldModel) as int?;
			int num2 = (num.HasValue ? num.Value : 0);
			int num3 = 0;
			float[] array = null;
			if (num2 != 0)
			{
				int? num4 = Call(dialHeldBone) as int?;
				num3 = (num4.HasValue ? num4.Value : 0);
				array = Call(dialHeldAttach) as float[];
				if (num3 == 0 || array == null || array.Length < 6)
				{
					num2 = 0;
					num3 = 0;
					array = null;
				}
			}
			if (!dialOk)
			{
				return;
			}
			bool flag = num2 != heldModel || num3 != heldBone || !Same(array, heldAt);
			if ((flag || !wasConnected || now >= nextResend) && ((num2 == 0) ? SendNotHolding("dial420") : SendHolding("dial420", num2, num3, array)))
			{
				if (flag || !wasConnected)
				{
					Log((num2 == 0) ? "sent: not holding anything" : "sent: holding the joint");
				}
				heldModel = num2;
				heldBone = num3;
				heldAt = array;
				wasConnected = true;
				nextResend = now + 5000;
			}
		}
	}

	private static bool Same(float[] a, float[] b)
	{
		if (a == null || b == null)
		{
			return a == b;
		}
		if (a.Length != b.Length)
		{
			return false;
		}
		for (int i = 0; i < a.Length; i++)
		{
			if (a[i] != b[i])
			{
				return false;
			}
		}
		return true;
	}

	private bool SendHolding(string mod, int model, int bone, float[] at)
	{
		if (!relayOk)
		{
			return false;
		}
		MemoryStream memoryStream = new MemoryStream();
		BinaryWriter binaryWriter = new BinaryWriter(memoryStream);
		binaryWriter.Write((byte)2);
		binaryWriter.Write((byte)3);
		binaryWriter.Write(mod);
		binaryWriter.Write(model);
		binaryWriter.Write(bone);
		for (int i = 0; i < 6; i++)
		{
			binaryWriter.Write(at[i]);
		}
		return Call(relaySend, "CoopModSync", memoryStream.ToArray()) as bool? == true;
	}

	private bool SendNotHolding(string mod)
	{
		if (!relayOk)
		{
			return false;
		}
		MemoryStream memoryStream = new MemoryStream();
		BinaryWriter binaryWriter = new BinaryWriter(memoryStream);
		binaryWriter.Write((byte)2);
		binaryWriter.Write((byte)4);
		binaryWriter.Write(mod);
		return Call(relaySend, "CoopModSync", memoryStream.ToArray()) as bool? == true;
	}

	private void GotHolding(string mod, int model, int bone, float[] at)
	{
		if (mod != "dial420")
		{
			Log("received a held prop from '" + mod + "': not something this version knows; ignored");
		}
		else if (model != wantModel || bone != wantBone || !Same(at, wantAt))
		{
			Log((model == 0) ? "the other player isn't holding anything" : "the other player is holding a joint");
			wantModel = model;
			wantBone = bone;
			wantAt = at;
			failedModel = 0;
			RemovePuppetProp();
		}
	}

	private void PuppetProp(int now)
	{
		if (!Connected())
		{
			if (wantModel != 0 || prop != 0)
			{
				Log("not connected: puppet prop removed");
			}
			wantModel = 0;
			wantBone = 0;
			wantAt = null;
			RemovePuppetProp();
			return;
		}
		if (wantModel == 0)
		{
			if (prop != 0)
			{
				RemovePuppetProp();
			}
			return;
		}
		int? num = Call(relayPeerPed) as int?;
		int num2 = (num.HasValue ? num.Value : 0);
		if (num2 == 0 || !Function.Call<bool>(Hash.DOES_ENTITY_EXIST, num2))
		{
			if (prop != 0)
			{
				RemovePuppetProp();
			}
			return;
		}
		if (prop != 0 && (propPed != num2 || !Function.Call<bool>(Hash.DOES_ENTITY_EXIST, prop) || !Function.Call<bool>(Hash.IS_ENTITY_ATTACHED_TO_ENTITY, prop, num2)))
		{
			RemovePuppetProp();
		}
		if (prop == 0)
		{
			if (wantModel == failedModel || !ModelReady(wantModel, now))
			{
				return;
			}
			Vector3 vector = Function.Call<Vector3>(Hash.GET_ENTITY_COORDS, num2, true);
			int num3 = Function.Call<int>(Hash.CREATE_OBJECT, wantModel, vector.X, vector.Y, vector.Z + 0.5f, false, false, false);
			Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, wantModel);
			loadModel = 0;
			if (num3 == 0)
			{
				failedModel = wantModel;
				Log("puppet prop didn't spawn");
				return;
			}
			Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, num3, true, true);
			Function.Call(Hash.SET_ENTITY_COLLISION, num3, false, false);
			int num4 = Function.Call<int>(Hash.GET_PED_BONE_INDEX, num2, wantBone);
			Function.Call(Hash.ATTACH_ENTITY_TO_ENTITY, num3, num2, num4, wantAt[0], wantAt[1], wantAt[2], wantAt[3], wantAt[4], wantAt[5], true, true, false, true, 2, true, false);
			prop = num3;
			propPed = num2;
			Log("puppet prop attached");
		}
		bool flag = Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, num2, false);
		Function.Call(Hash.SET_ENTITY_VISIBLE, prop, !flag, false);
	}

	private bool ModelReady(int model, int now)
	{
		if (!Function.Call<bool>(Hash.IS_MODEL_IN_CDIMAGE, model))
		{
			failedModel = model;
			Log("puppet prop model isn't in the game files");
			return false;
		}
		if (Function.Call<bool>(Hash.HAS_MODEL_LOADED, model))
		{
			return true;
		}
		if (loadModel != model)
		{
			loadModel = model;
			loadUntil = now + 5000;
		}
		if (now > loadUntil)
		{
			failedModel = model;
			loadModel = 0;
			Log("puppet prop model didn't load");
			return false;
		}
		Function.Call(Hash.REQUEST_MODEL, model);
		return false;
	}

	private void RemovePuppetProp()
	{
		if (prop != 0)
		{
			DeleteEntity(prop);
		}
		prop = 0;
		propPed = 0;
	}

	private static void DeleteEntity(int h)
	{
		if (h == 0 || !Function.Call<bool>(Hash.DOES_ENTITY_EXIST, h))
		{
			return;
		}
		try
		{
			Function.Call(Hash.DETACH_ENTITY, h, true, true);
			Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, h, true, true);
			IntPtr intPtr = Marshal.AllocHGlobal(8);
			try
			{
				Marshal.WriteInt64(intPtr, 0, h);
				Function.Call(Hash.DELETE_ENTITY, intPtr);
			}
			finally
			{
				Marshal.FreeHGlobal(intPtr);
			}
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
		if (num == Joaat("player_one"))
		{
			text = "cellphone_badger";
		}
		else if (num == Joaat("player_two"))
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
			DisplayCallUI(callScaleform, "Give Joint", "CELL_219");
			Give();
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
			shown = false;
			return;
		}
		int num = PhoneMovie();
		if (num == 0 || !Function.Call<bool>(Hash.HAS_SCALEFORM_MOVIE_LOADED, num))
		{
			movieHandle = 0;
			return;
		}
		if (Function.Call<int>(Hash.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, HashAppContacts) <= 0)
		{
			shown = false;
		}
		else
		{
			shown = CanGive();
			if (shown)
			{
				DrawContact(num, giveIndex, "Give Joint");
			}
			bool flag = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 176);
			if (flag && !selectWasDown && selectQuery < 0 && answerAt < 0)
			{
				Function.Call(Hash.BEGIN_SCALEFORM_MOVIE_METHOD, num, "GET_CURRENT_SELECTION");
				selectQuery = Function.Call<int>(Hash.END_SCALEFORM_MOVIE_METHOD_RETURN_VALUE);
			}
			selectWasDown = flag;
		}
		if (selectQuery >= 0 && Function.Call<bool>(Hash.IS_SCALEFORM_MOVIE_METHOD_RETURN_VALUE_READY, selectQuery))
		{
			int num2 = Function.Call<int>(Hash.GET_SCALEFORM_MOVIE_METHOD_RETURN_VALUE_INT, selectQuery);
			selectQuery = -1;
			if (num2 == giveIndex && shown)
			{
				StartCall(num);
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

	private void StartCall(int h)
	{
		Function.Call(Hash.TERMINATE_ALL_SCRIPTS_WITH_THIS_NAME, "appcontacts");
		Function.Call(Hash.TASK_USE_MOBILE_PHONE, Game.Player.Character.Handle, true, 1);
		callScaleform = h;
		DisplayCallUI(h, "Give Joint", "CELL_211");
		dialSound = Function.Call<int>(Hash.GET_SOUND_ID);
		Function.Call(Hash.PLAY_SOUND_FRONTEND, dialSound, "Dial_and_Remote_Ring", "Phone_SoundSet_Default", true);
		answerAt = Game.GameTime + 1500;
		hideNoteAt = Game.GameTime + 50;
		Log("contact called: Give Joint");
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

	private void Text(string subject, string s)
	{
		try
		{
			Notification.Show(NotificationIcon.Default, "Co-op", subject, s);
		}
		catch (Exception)
		{
		}
		Log("text: " + s);
	}

	private static int Joaat(string s)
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

	private void LogOnce(string s)
	{
		if (logged.Count <= 100 && logged.Add(s))
		{
			Log(s);
		}
	}

	private void Log(string s)
	{
		if (!logOn || logPath == null)
		{
			return;
		}
		try
		{
			FileInfo fileInfo = new FileInfo(logPath);
			if (fileInfo.Exists && fileInfo.Length > 524288)
			{
				File.Delete(logPath);
			}
			File.AppendAllText(logPath, DateTime.Now.ToString("HH:mm:ss") + " " + s + "\r\n");
		}
		catch (Exception)
		{
		}
	}

	private string BuildIni()
	{
		return "; CoopModSync settings. Edit and restart the game to apply.\r\n[Settings]\r\n; phone contact slot for handing things to the other co-op player (4 = right under Co-op Pay)\r\nGiveContactIndex=" + giveIndex + "\r\n; how close to the other player you have to be for the give contact to show (metres)\r\nGiveMetres=" + Num(giveMetres) + "\r\n; write events to CoopModSync.log in this folder\r\nLog=" + ((!logOn) ? "false" : "true") + "\r\n";
	}

	private void Load()
	{
		try
		{
			dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "GTAVXR Mods");
			Directory.CreateDirectory(dir);
			logPath = Path.Combine(dir, "CoopModSync.log");
			string path = Path.Combine(dir, "CoopModSync.ini");
			Dictionary<string, string> dictionary = new Dictionary<string, string>();
			if (File.Exists(path))
			{
				string[] array = File.ReadAllLines(path);
				foreach (string text in array)
				{
					string text2 = text.Trim();
					if (text2.Length != 0 && text2[0] != ';' && text2[0] != '[')
					{
						int num = text2.IndexOf('=');
						if (num > 0)
						{
							dictionary[text2.Substring(0, num).Trim().ToLowerInvariant()] = text2.Substring(num + 1).Trim();
						}
					}
				}
			}
			giveIndex = Math.Max(0, (int)Num(dictionary, "givecontactindex", giveIndex));
			giveMetres = Math.Max(1f, Num(dictionary, "givemetres", giveMetres));
			string text3 = Str(dictionary, "log", "true").ToLowerInvariant();
			logOn = text3 != "false" && text3 != "0";
			if (dictionary.Count == 0)
			{
				File.WriteAllText(path, BuildIni());
			}
		}
		catch (Exception ex)
		{
			Log("load error: " + ex.Message);
		}
	}

	private static string Str(Dictionary<string, string> v, string k, string d)
	{
		string value;
		return (!v.TryGetValue(k, out value) || value.Length <= 0) ? d : value;
	}

	private static float Num(Dictionary<string, string> v, string k, float d)
	{
		float result;
		return (!float.TryParse(Str(v, k, string.Empty).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out result)) ? d : result;
	}

	private static string Num(float f)
	{
		return f.ToString("0.##", CultureInfo.InvariantCulture);
	}
}
