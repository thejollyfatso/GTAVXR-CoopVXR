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
	public const string Version = "v4";

	private const string Channel = "CoopModSync";

	private const byte Format = 3;

	private const byte KindGive = 1;

	private const byte KindGiveBack = 2;

	private const byte KindHolding = 3;

	private const byte KindNotHolding = 4;

	private const int RelayApi = 2;

	private const int HandoffApi = 2;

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

	private bool relayOk;

	private bool relayFinal;

	private readonly List<Handoff> handoffs = new List<Handoff>();

	private readonly HashSet<string> handoffTypes = new HashSet<string>();

	private bool handoffFinal;

	private int nextBind;

	private int bindUntil = -1;

	private bool warnedFormat;

	private bool canGive;

	private const int ResendMs = 5000;

	private const int PollMs = 200;

	private bool wasConnected;

	private int nextPoll;

	private readonly Dictionary<string, Handoff> remoteOnly = new Dictionary<string, Handoff>();

	private readonly HashSet<string> logged = new HashSet<string>();

	public CoopModSync()
	{
		base.Interval = 0;
		Load();
		base.Tick += OnTick;
		base.Aborted += OnAborted;
		Log("loaded v4, give by holding interact within " + Num(giveMetres) + " m");
	}

	private void Bind(int now)
	{
		if (relayFinal && handoffFinal)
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
			string text = Check(t, "ApiVersion", 2);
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
		if (handoffFinal)
		{
			return;
		}
		FindHandoffs();
		if (!flag)
		{
			return;
		}
		handoffFinal = true;
		List<string> list = new List<string>();
		foreach (Handoff handoff in handoffs)
		{
			list.Add(handoff.Mod);
		}
		Log("handoff mods: " + ((list.Count != 0) ? string.Join(", ", list.ToArray()) : "none"));
	}

	private void FindHandoffs()
	{
		Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
		foreach (Assembly assembly in assemblies)
		{
			string name = assembly.GetName().Name;
			if (name == "mscorlib" || name == "System" || name.StartsWith("System.") || name.StartsWith("ScriptHookVDotNet"))
			{
				continue;
			}
			Type[] types;
			try
			{
				types = assembly.GetTypes();
			}
			catch (ReflectionTypeLoadException ex)
			{
				types = ex.Types;
			}
			catch (Exception)
			{
				continue;
			}
			Type[] array = types;
			foreach (Type type in array)
			{
				if (!(type == null) && type.IsPublic && type.IsAbstract && type.IsSealed)
				{
					string item = name + "/" + type.FullName;
					if (!handoffTypes.Contains(item) && type.GetField("HandoffApiVersion", BindingFlags.Static | BindingFlags.Public) != null)
					{
						handoffTypes.Add(item);
						AddHandoff(type);
					}
				}
			}
		}
	}

	private void AddHandoff(Type t)
	{
		string text = Check(t, "HandoffApiVersion", 2);
		string text2 = null;
		if (text == null)
		{
			FieldInfo field = t.GetField("HandoffMod", BindingFlags.Static | BindingFlags.Public);
			text2 = ((!(field == null)) ? (field.GetValue(null) as string) : null);
			if (string.IsNullOrEmpty(text2))
			{
				text = "no HandoffMod name";
			}
		}
		Handoff handoff = new Handoff();
		if (text == null)
		{
			handoff.Mod = text2;
			handoff.Held = Method(t, "Held");
			handoff.HeldName = Method(t, "HeldName");
			handoff.Take = Method(t, "Take");
			handoff.Give = Method(t, "Give");
			handoff.HeldModel = Method(t, "HeldModel");
			handoff.HeldBone = Method(t, "HeldBone");
			handoff.HeldAttach = Method(t, "HeldAttach");
			handoff.HeldRotationOrder = Method(t, "HeldRotationOrder");
			handoff.SetCanGive = Method(t, "SetCanGive");
			handoff.TakeGiveRequest = Method(t, "TakeGiveRequest");
			if (handoff.Held == null || handoff.HeldName == null || handoff.Take == null || handoff.Give == null || handoff.HeldModel == null || handoff.HeldBone == null || handoff.HeldAttach == null || handoff.HeldRotationOrder == null || handoff.SetCanGive == null || handoff.TakeGiveRequest == null)
			{
				text = "a method is missing";
			}
		}
		if (text == null && FindMod(text2) != null)
		{
			text = "another mod already uses the name '" + text2 + "'";
		}
		if (text != null)
		{
			Log("handoff API in " + t.FullName + " off: " + text);
			return;
		}
		handoffs.Add(handoff);
		Log("handoff API " + 2 + " found: " + text2 + " (" + t.FullName + ")");
	}

	private Handoff FindMod(string mod)
	{
		foreach (Handoff handoff in handoffs)
		{
			if (handoff.Mod == mod)
			{
				return handoff;
			}
		}
		return null;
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

	private static string Check(Type t, string field, int want)
	{
		if (t == null)
		{
			return "not loaded";
		}
		FieldInfo field2 = t.GetField(field, BindingFlags.Static | BindingFlags.Public);
		if (field2 == null)
		{
			return "no API version";
		}
		object value = field2.GetValue(null);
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

	private object Call(Handoff h, MethodInfo m, params object[] args)
	{
		if (h != null && !h.Ok)
		{
			return null;
		}
		try
		{
			return m.Invoke(null, args);
		}
		catch (Exception ex)
		{
			Exception ex2 = ex.InnerException ?? ex;
			Log("call to " + m.DeclaringType.Name + "." + m.Name + " failed: " + ex2.GetType().Name + ": " + ex2.Message + " (that part is off now)");
			if (h != null)
			{
				h.Ok = false;
			}
			else
			{
				relayOk = false;
			}
			return null;
		}
	}

	private object Relay(MethodInfo m, params object[] args)
	{
		return (!relayOk) ? null : Call(null, m, args);
	}

	private bool Connected()
	{
		return relayOk && Relay(relayConnected) as bool? == true;
	}

	private string PeerName()
	{
		string text = Relay(relayPeerName) as string;
		return (!string.IsNullOrEmpty(text)) ? text : "The other player";
	}

	private string HeldItem(Handoff h)
	{
		return (!h.Ok) ? null : (Call(h, h.Held) as string);
	}

	private string HeldName(Handoff h, string item)
	{
		string text = Call(h, h.HeldName) as string;
		return (!string.IsNullOrEmpty(text)) ? text : item;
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
			GiveUpdate();
		}
		catch (Exception ex2)
		{
			LogOnce("give error: " + ex2.GetType().Name + ": " + ex2.Message);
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
			PuppetProps(gameTime);
		}
		catch (Exception ex5)
		{
			LogOnce("puppet prop error: " + ex5.GetType().Name + ": " + ex5.Message);
		}
	}

	private void OnAborted(object sender, EventArgs e)
	{
		foreach (Handoff handoff in handoffs)
		{
			try
			{
				RemovePuppetProp(handoff);
			}
			catch (Exception)
			{
			}
		}
	}

	private void GiveUpdate()
	{
		canGive = Connected() && PeerDistance() <= giveMetres;
		foreach (Handoff handoff in handoffs)
		{
			if (handoff.Ok)
			{
				Call(handoff, handoff.SetCanGive, canGive);
				if (handoff.Ok && Call(handoff, handoff.TakeGiveRequest) as bool? == true)
				{
					Give(handoff);
				}
			}
		}
	}

	private float PeerDistance()
	{
		if (!(Relay(relayPeerPos) is float[] array) || array.Length < 3)
		{
			return float.MaxValue;
		}
		Vector3 vector = Function.Call<Vector3>(Hash.GET_ENTITY_COORDS, Game.Player.Character.Handle, true);
		float num = vector.X - array[0];
		float num2 = vector.Y - array[1];
		float num3 = vector.Z - array[2];
		return (float)Math.Sqrt(num * num + num2 * num2 + num3 * num3);
	}

	private void Give(Handoff h)
	{
		if (h == null || !h.Ok)
		{
			Text("Give", "That mod isn't running.");
			return;
		}
		if (!Connected())
		{
			Text("Give", "Not connected to anyone.");
			return;
		}
		string text = HeldItem(h);
		if (string.IsNullOrEmpty(text))
		{
			Text("Give", "You're not holding anything to give.");
			return;
		}
		string text2 = HeldName(h, text);
		if (PeerDistance() > giveMetres)
		{
			Text("Give", "Get closer to " + PeerName() + ".");
		}
		else if (Call(h, h.Take) as bool? != true)
		{
			Text("Give", "You're not holding anything to give.");
		}
		else if (!SendItem(1, h.Mod, text, text2))
		{
			Call(h, h.Give, text);
			Text("Give", "Couldn't reach " + PeerName() + ".");
			Log("give: " + h.Mod + "/" + text + " not sent (relay refused), put back");
		}
		else
		{
			Text("Give", "Gave the " + text2 + " to " + PeerName() + ".");
			Log("give: " + h.Mod + "/" + text + " sent");
		}
	}

	private bool SendItem(byte kind, string mod, string item, string name)
	{
		if (!relayOk)
		{
			return false;
		}
		MemoryStream memoryStream = new MemoryStream();
		BinaryWriter binaryWriter = new BinaryWriter(memoryStream);
		binaryWriter.Write((byte)3);
		binaryWriter.Write(kind);
		binaryWriter.Write(mod);
		binaryWriter.Write(item);
		binaryWriter.Write(name);
		return Relay(relaySend, "CoopModSync", memoryStream.ToArray()) as bool? == true;
	}

	private void Receive()
	{
		if (relayOk && Relay(relayTake, "CoopModSync") is byte[][] array)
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
			if (b != 3)
			{
				Log("received format " + b + ", this CoopModSync is format " + (byte)3 + ": ignored");
				if (!warnedFormat)
				{
					warnedFormat = true;
					Text("Co-op", PeerName() + " has a different CoopModSync version.");
				}
				return;
			}
			byte b2 = binaryReader.ReadByte();
			string mod = binaryReader.ReadString();
			Handoff h = FindMod(mod);
			switch (b2)
			{
			case 3:
			{
				int model = binaryReader.ReadInt32();
				int bone = binaryReader.ReadInt32();
				int order = binaryReader.ReadByte();
				float[] array = new float[6];
				for (int i = 0; i < 6; i++)
				{
					array[i] = binaryReader.ReadSingle();
				}
				GotHolding(h, mod, model, bone, order, array);
				return;
			}
			case 4:
				GotHolding(h, mod, 0, 0, 0, null);
				return;
			}
			string item = binaryReader.ReadString();
			string name = binaryReader.ReadString();
			switch (b2)
			{
			case 1:
				GotItem(h, mod, item, name);
				break;
			case 2:
				GotItemBack(h, mod, item, name);
				break;
			}
		}
		catch (Exception)
		{
			Log("received a broken packet: ignored");
		}
	}

	private void GotItem(Handoff h, string mod, string item, string name)
	{
		string text = PeerName();
		if (h != null && h.Ok && Call(h, h.Give, item) as bool? == true)
		{
			Text("Give", text + " gave you " + A(name) + ".");
			Log("got " + mod + "/" + item + " from " + text);
			return;
		}
		string text2 = ((h != null && h.Ok) ? "can't take it right now" : ("the '" + mod + "' mod isn't running here"));
		Log("got " + mod + "/" + item + " from " + text + " but " + text2 + ": sending it back");
		if (!SendItem(2, mod, item, name))
		{
			Log("couldn't send it back: lost");
		}
	}

	private void GotItemBack(Handoff h, string mod, string item, string name)
	{
		string text = PeerName();
		if (h != null && h.Ok && Call(h, h.Give, item) as bool? == true)
		{
			Text("Give", text + " couldn't take the " + name + ". It's back in your hand.");
			Log(mod + "/" + item + " came back from " + text);
		}
		else
		{
			Text("Give", text + " couldn't take the " + name + ", and it couldn't go back in your hand. It's lost.");
			Log(mod + "/" + item + " came back from " + text + " but couldn't be put in your hand: lost");
		}
	}

	private static string A(string name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return "something";
		}
		return (("aeiou".IndexOf(char.ToLowerInvariant(name[0])) < 0) ? "a " : "an ") + name;
	}

	private void SendHeld(int now)
	{
		if (!Connected())
		{
			if (wasConnected)
			{
				foreach (Handoff handoff in handoffs)
				{
					handoff.SentOnce = false;
				}
			}
			wasConnected = false;
			return;
		}
		wasConnected = true;
		if (now < nextPoll)
		{
			return;
		}
		nextPoll = now + 200;
		foreach (Handoff handoff2 in handoffs)
		{
			if (!handoff2.Ok)
			{
				continue;
			}
			int? num = Call(handoff2, handoff2.HeldModel) as int?;
			int num2 = (num.HasValue ? num.Value : 0);
			int num3 = 0;
			int num4 = 0;
			float[] array = null;
			if (num2 != 0)
			{
				int? num5 = Call(handoff2, handoff2.HeldBone) as int?;
				num3 = (num5.HasValue ? num5.Value : 0);
				array = Call(handoff2, handoff2.HeldAttach) as float[];
				int? num6 = Call(handoff2, handoff2.HeldRotationOrder) as int?;
				num4 = (num6.HasValue ? num6.Value : 0);
				if (num3 == 0 || array == null || array.Length < 6)
				{
					num2 = 0;
					num3 = 0;
					num4 = 0;
					array = null;
				}
			}
			if (!handoff2.Ok)
			{
				continue;
			}
			bool flag = num2 != handoff2.SentModel || num3 != handoff2.SentBone || num4 != handoff2.SentOrder || !Same(array, handoff2.SentAt);
			if ((flag || !handoff2.SentOnce || now >= handoff2.NextResend) && ((num2 == 0) ? SendNotHolding(handoff2.Mod) : SendHolding(handoff2.Mod, num2, num3, num4, array)))
			{
				if (flag || !handoff2.SentOnce)
				{
					Log("sent: " + handoff2.Mod + ((num2 == 0) ? " nothing in hand" : " prop in hand"));
				}
				handoff2.SentModel = num2;
				handoff2.SentBone = num3;
				handoff2.SentOrder = num4;
				handoff2.SentAt = array;
				handoff2.SentOnce = true;
				handoff2.NextResend = now + 5000;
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

	private bool SendHolding(string mod, int model, int bone, int order, float[] at)
	{
		if (!relayOk)
		{
			return false;
		}
		MemoryStream memoryStream = new MemoryStream();
		BinaryWriter binaryWriter = new BinaryWriter(memoryStream);
		binaryWriter.Write((byte)3);
		binaryWriter.Write((byte)3);
		binaryWriter.Write(mod);
		binaryWriter.Write(model);
		binaryWriter.Write(bone);
		binaryWriter.Write((byte)order);
		for (int i = 0; i < 6; i++)
		{
			binaryWriter.Write(at[i]);
		}
		return Relay(relaySend, "CoopModSync", memoryStream.ToArray()) as bool? == true;
	}

	private bool SendNotHolding(string mod)
	{
		if (!relayOk)
		{
			return false;
		}
		MemoryStream memoryStream = new MemoryStream();
		BinaryWriter binaryWriter = new BinaryWriter(memoryStream);
		binaryWriter.Write((byte)3);
		binaryWriter.Write((byte)4);
		binaryWriter.Write(mod);
		return Relay(relaySend, "CoopModSync", memoryStream.ToArray()) as bool? == true;
	}

	private Handoff Slot(Handoff h, string mod)
	{
		if (h != null)
		{
			return h;
		}
		if (!remoteOnly.TryGetValue(mod, out var value))
		{
			value = new Handoff();
			value.Mod = mod;
			remoteOnly[mod] = value;
		}
		return value;
	}

	private void GotHolding(Handoff h, string mod, int model, int bone, int order, float[] at)
	{
		Handoff handoff = Slot(h, mod);
		if (model != handoff.WantModel || bone != handoff.WantBone || order != handoff.WantOrder || !Same(at, handoff.WantAt))
		{
			Log((model == 0) ? ("the other player holds nothing from " + mod) : ("the other player holds a " + mod + " prop"));
			handoff.WantModel = model;
			handoff.WantBone = bone;
			handoff.WantOrder = order;
			handoff.WantAt = at;
			handoff.FailedModel = 0;
			RemovePuppetProp(handoff);
		}
	}

	private void PuppetProps(int now)
	{
		bool flag = Connected();
		int num2;
		if (flag)
		{
			int? num = Relay(relayPeerPed) as int?;
			num2 = (num.HasValue ? num.Value : 0);
		}
		else
		{
			num2 = 0;
		}
		int ped = num2;
		foreach (Handoff handoff in handoffs)
		{
			PuppetProp(handoff, flag, ped, now);
		}
		foreach (Handoff value in remoteOnly.Values)
		{
			PuppetProp(value, flag, ped, now);
		}
	}

	private void PuppetProp(Handoff s, bool conn, int ped, int now)
	{
		if (!conn)
		{
			if (s.WantModel != 0 || s.Prop != 0)
			{
				Log("not connected: " + s.Mod + " puppet prop removed");
			}
			s.WantModel = 0;
			s.WantBone = 0;
			s.WantOrder = 0;
			s.WantAt = null;
			RemovePuppetProp(s);
			return;
		}
		if (s.WantModel == 0)
		{
			if (s.Prop != 0)
			{
				RemovePuppetProp(s);
			}
			return;
		}
		if (ped == 0 || !Function.Call<bool>(Hash.DOES_ENTITY_EXIST, ped))
		{
			if (s.Prop != 0)
			{
				RemovePuppetProp(s);
			}
			return;
		}
		if (s.Prop != 0 && (s.PropPed != ped || !Function.Call<bool>(Hash.DOES_ENTITY_EXIST, s.Prop) || !Function.Call<bool>(Hash.IS_ENTITY_ATTACHED_TO_ENTITY, s.Prop, ped)))
		{
			RemovePuppetProp(s);
		}
		if (s.Prop == 0)
		{
			if (s.WantModel == s.FailedModel || !ModelReady(s, now))
			{
				return;
			}
			Vector3 vector = Function.Call<Vector3>(Hash.GET_ENTITY_COORDS, ped, true);
			int num = Function.Call<int>(Hash.CREATE_OBJECT, s.WantModel, vector.X, vector.Y, vector.Z + 0.5f, false, false, false);
			Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, s.WantModel);
			s.LoadModel = 0;
			if (num == 0)
			{
				s.FailedModel = s.WantModel;
				Log(s.Mod + " puppet prop didn't spawn");
				return;
			}
			Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, num, true, true);
			Function.Call(Hash.SET_ENTITY_COLLISION, num, false, false);
			int num2 = Function.Call<int>(Hash.GET_PED_BONE_INDEX, ped, s.WantBone);
			float[] wantAt = s.WantAt;
			Function.Call(Hash.ATTACH_ENTITY_TO_ENTITY, num, ped, num2, wantAt[0], wantAt[1], wantAt[2], wantAt[3], wantAt[4], wantAt[5], true, true, false, true, s.WantOrder, true, false);
			s.Prop = num;
			s.PropPed = ped;
			Log(s.Mod + " puppet prop attached");
		}
		bool flag = Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, ped, false);
		Function.Call(Hash.SET_ENTITY_VISIBLE, s.Prop, !flag, false);
	}

	private bool ModelReady(Handoff s, int now)
	{
		int wantModel = s.WantModel;
		if (!Function.Call<bool>(Hash.IS_MODEL_IN_CDIMAGE, wantModel))
		{
			s.FailedModel = wantModel;
			Log(s.Mod + " puppet prop model isn't in the game files");
			return false;
		}
		if (Function.Call<bool>(Hash.HAS_MODEL_LOADED, wantModel))
		{
			return true;
		}
		if (s.LoadModel != wantModel)
		{
			s.LoadModel = wantModel;
			s.LoadUntil = now + 5000;
		}
		if (now > s.LoadUntil)
		{
			s.FailedModel = wantModel;
			s.LoadModel = 0;
			Log(s.Mod + " puppet prop model didn't load");
			return false;
		}
		Function.Call(Hash.REQUEST_MODEL, wantModel);
		return false;
	}

	private void RemovePuppetProp(Handoff s)
	{
		if (s.Prop != 0)
		{
			DeleteEntity(s.Prop);
		}
		s.Prop = 0;
		s.PropPed = 0;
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
		return "; CoopModSync settings. Edit and restart the game to apply.\r\n[Settings]\r\n; how close to the other player you have to be to give by holding interact (metres)\r\nGiveMetres=" + Num(giveMetres) + "\r\n; write events to CoopModSync.log in this folder\r\nLog=" + ((!logOn) ? "false" : "true") + "\r\n";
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
			giveMetres = Math.Max(1f, Num(dictionary, "givemetres", giveMetres));
			string text3 = Str(dictionary, "log", "true").ToLowerInvariant();
			logOn = text3 != "false" && text3 != "0";
			if (dictionary.Count == 0 || dictionary.ContainsKey("givecontactindex"))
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
