using System;
using System.Collections.Generic;
using GTA.Math;
using GTA.Native;

public class Throws
{
	private class Live
	{
		public int Model;

		public Vector3 Last;
	}

	private class Spot
	{
		public Vector3 At;

		public int Until;
	}

	private static readonly string[] WeaponNames = new string[14]
	{
		"WEAPON_GRENADE", "WEAPON_STICKYBOMB", "WEAPON_SMOKEGRENADE", "WEAPON_BZGAS", "WEAPON_MOLOTOV", "WEAPON_PIPEBOMB", "WEAPON_PROXMINE", "WEAPON_FLARE", "WEAPON_RPG", "WEAPON_GRENADELAUNCHER",
		"WEAPON_GRENADELAUNCHER_SMOKE", "WEAPON_HOMINGLAUNCHER", "WEAPON_FIREWORK", "WEAPON_COMPACTLAUNCHER"
	};

	private static readonly int[] Weapons = Hashes();

	private const float SearchMetres = 500f;

	private const float BoomMetres = 6f;

	private const int MaxExplosionType = 82;

	private const int LookForBoomMs = 500;

	private const int BoomKeepMs = 1000;

	private readonly Dictionary<int, Live> live = new Dictionary<int, Live>();

	private readonly List<Spot> spots = new List<Spot>();

	private readonly List<BoomRec> booms = new List<BoomRec>();

	private readonly List<int> boomUntil = new List<int>();

	private ushort nextBoom = (ushort)(Environment.TickCount & 0x7FFF);

	private static int[] Hashes()
	{
		int[] array = new int[WeaponNames.Length];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = CoopUtil.Joaat(WeaponNames[i]);
		}
		return array;
	}

	public static bool IsProjectileWeapon(uint weapon)
	{
		int[] weapons = Weapons;
		foreach (int num in weapons)
		{
			if (num == (int)weapon)
			{
				return true;
			}
		}
		return false;
	}

	public void Update(int me, int now)
	{
		int[] weapons = Weapons;
		foreach (int num in weapons)
		{
			OutputArgument outputArgument = new OutputArgument();
			OutputArgument outputArgument2 = new OutputArgument();
			if (Function.Call<bool>(Hash.GET_PROJECTILE_OF_PROJECTILE_TYPE_WITHIN_DISTANCE, me, num, 500f, outputArgument, outputArgument2, false))
			{
				int result = outputArgument2.GetResult<int>();
				if (result != 0 && !live.ContainsKey(result) && CoopUtil.Exists(result))
				{
					live[result] = new Live
					{
						Model = Function.Call<int>(Hash.GET_ENTITY_MODEL, result),
						Last = CoopUtil.Pos(result)
					};
				}
			}
		}
		foreach (int item in new List<int>(live.Keys))
		{
			if (CoopUtil.Exists(item) && Function.Call<int>(Hash.GET_ENTITY_MODEL, item) == live[item].Model)
			{
				live[item].Last = CoopUtil.Pos(item);
				continue;
			}
			spots.Add(new Spot
			{
				At = live[item].Last,
				Until = now + 500
			});
			live.Remove(item);
		}
		for (int num2 = spots.Count - 1; num2 >= 0; num2--)
		{
			Spot spot = spots[num2];
			int num3 = ExplosionAt(spot.At);
			if (num3 >= 0 || now >= spot.Until)
			{
				spots.RemoveAt(num2);
				if (num3 >= 0)
				{
					booms.Add(new BoomRec
					{
						Id = nextBoom++,
						Type = (byte)num3,
						X = spot.At.X,
						Y = spot.At.Y,
						Z = spot.At.Z
					});
					boomUntil.Add(now + 1000);
					CoopUtil.Log("our explosion: type " + num3 + " at " + CoopUtil.Fmt(spot.At));
				}
			}
		}
		for (int num4 = booms.Count - 1; num4 >= 0; num4--)
		{
			if (now >= boomUntil[num4])
			{
				booms.RemoveAt(num4);
				boomUntil.RemoveAt(num4);
			}
		}
	}

	private static int ExplosionAt(Vector3 p)
	{
		for (int i = 0; i <= 82; i++)
		{
			if (Function.Call<bool>(Hash.IS_EXPLOSION_IN_SPHERE, i, p.X, p.Y, p.Z, 6f))
			{
				return i;
			}
		}
		return -1;
	}

	public void Fill(PlayerState s, int now)
	{
		foreach (KeyValuePair<int, Live> item in live)
		{
			if (s.Projs.Count >= 12)
			{
				break;
			}
			int key = item.Key;
			Vector3 last = item.Value.Last;
			Vector3 vector = Function.Call<Vector3>(Hash.GET_ENTITY_ROTATION, key, 2);
			Vector3 vector2 = Function.Call<Vector3>(Hash.GET_ENTITY_VELOCITY, key);
			s.Projs.Add(new ProjRec
			{
				Id = key,
				Model = item.Value.Model,
				Px = last.X,
				Py = last.Y,
				Pz = last.Z,
				Rx = vector.X,
				Ry = vector.Y,
				Rz = vector.Z,
				Vx = vector2.X,
				Vy = vector2.Y,
				Vz = vector2.Z
			});
		}
		s.Booms.AddRange(booms);
	}
}
