# CoopVXR

Two-player co-op for **GTAVXR** (GTA V in VR). Two players share one free-roam session: each sees the other, they ride together, fight together, share the traffic and pedestrians around them, and share wanted levels when they're close. Hosting runs inside the mod, over the players' own private ZeroTier network. There's no server program and no port forwarding.

This repo holds two mods:

- **CoopVXR**: the co-op mod itself.
- **CoopModSync**: an add-on that passes items between the two players (food, drinks, med kits) and shows what each player is holding in their character's hand on the other player's screen.

Both are ScriptHookVDotNet 3 scripts for GTAVXR's built-in Script Host. They use game natives only.

## Status

Work in progress and experimental. Hand tracking on the other player's character has been confirmed working in game. Many later features haven't been confirmed in a two-player session yet. When something goes wrong, `CoopVXR.log` and `CoopModSync.log` are how it gets traced.

## What CoopVXR does

- **The other player:** shown as a character that follows them on foot, in vehicles, skydiving and flying (works with the Flight mod). Their hands follow their VR controllers.
- **Shared world:** traffic, pedestrians and cops are shared within 150 m of the other player. The host's game spawns the shared population. A pedestrian you're closer to, touch or shoot becomes yours and runs in your game with the game's own reactions. Vehicles belong to the host.
- **Combat:** your shots are traced along your VR gun's barrel and applied in whichever game owns the target, including the other player.
- **Vehicles:** ride in each other's cars, drive the other side's cars, and see each other's vehicle damage.
- **Heat sync:** within 20 m of each other, the higher wanted level applies to both. Death or arrest counts as leaving the radius. Apart, each player's wanted level is their own.
- **Teleport:** a phone contact that takes you to the other player. You get a free seat in their vehicle if they're driving, otherwise you land just behind them.
- **Waypoints:** the other player's map waypoint shows on your map as a separate marker.
- **BuckMe:** send money to the other player by phone.

## Requirements

- GTAVXR (the Suite with its built-in Script Host).
- [ZeroTier One](https://www.zerotier.com/) on both PCs.
- One ZeroTier Central account, used to create a private network and authorize both PCs.
- Both players on the **same CoopVXR version**. Different versions refuse to connect ("Different mod version").

## Install

1. Add the CoopVXR build zip to your GTAVXR Suite profile. The zip contains `scripts/CoopVXR.dll`. Only one CoopVXR version can be enabled in a profile.
2. Start the game once. The mod creates `Documents\GTAVXR Mods\CoopVXR.ini`.
3. Set up ZeroTier:
   - Create a network in ZeroTier Central.
   - Both players install ZeroTier One and join that network.
   - Authorize both PCs in ZeroTier Central.
   - Each PC now has a fixed ZeroTier IP. Use the ZeroTier IP, not your public IP.
4. Edit `CoopVXR.ini` on both PCs:
   - `PlayerName`: the name the other player sees.
   - `HostIP`: the joining player sets this to the host's ZeroTier IP. The host leaves it empty.
   - `Port`: UDP port, default 4620. It must be the same on both PCs.
5. On the host PC, allow the port through Windows Firewall, limited to the other player's ZeroTier IP. Run this in an admin command prompt:
   ```
   netsh advfirewall firewall add rule name="CoopVXR" dir=in action=allow protocol=UDP localport=4620 remoteip=<other player's ZeroTier IP>
   ```

## Playing

All controls are phone contacts:

| Contact | Slot | What it does |
|---|---|---|
| Co-op Teleport | 0 | Teleport to the other player |
| Host Co-op | 1 | Start hosting. Call again to stop |
| Join Co-op | 2 | Join the host in `HostIP`. Call again to leave |
| BuckMe | 3 | Send money (see below) |

To start, the host calls **Host Co-op** and the other player calls **Join Co-op**. If the connection drops, the host keeps hosting and the joining player keeps trying to reconnect.

**Sending money (BuckMe):**

1. Call BuckMe. Nine amount contacts appear at the bottom of your contacts list.
2. Pick a digit ($1–$9).
3. Optionally pick again to add zeros (×10 up to ×10⁹).
4. Call BuckMe again to send.

Money transfers aren't tracked: a lost packet or a save reload can lose or duplicate money.

## Settings (CoopVXR.ini)

Contact names and slots are all settable. Other settings:

| Setting | Default | Meaning |
|---|---|---|
| HeatRadius | 20 | Metres within which wanted levels are shared |
| WorldRadius | 150 | Metres around the other player within which traffic and pedestrians are shared |
| MaxPeds / MaxVehicles | 40 / 30 | Most pedestrians and vehicles sent at once |
| PayAmountIndex | 90 | First slot of BuckMe's nine amount contacts (uses 90–98) |
| Log | true | Write `CoopVXR.log` |

## CoopModSync

Install it on both PCs alongside CoopVXR. Its zip contains `scripts/CoopModSync.dll`.

- **Giving:** when you're within 5 m of the other player and holding something a supported mod gave you, tap interact to use it, or hold interact to give it. If they can't take it, it comes back to you.
- **Held items:** what you hold shows in your character's hand on the other player's screen, hidden while you're in a vehicle.
- **Supported mods:** Hunger (food) and Dynasty 8 Rentals (whiskey, joint, med kit), found automatically. Any mod can join by exposing the handoff API described at the top of `CoopModSync.cs`. CoopModSync never needs to change for that.
- **Settings:** `Documents\GTAVXR Mods\CoopModSync.ini` has `GiveMetres` (default 5) and `Log`.

Both players need the same CoopModSync version.

## Files

Everything goes in `Documents\GTAVXR Mods\`: `CoopVXR.ini`, `CoopVXR.log`, `CoopModSync.ini`, `CoopModSync.log`.

## Building from source

Compile against an **unsigned** ScriptHookVDotNet3.dll 3.6.0 (GTAVXR's Script Host refuses mods built against the signed one) and the .NET Framework 4.8 reference assemblies:

```
mcs -target:library -optimize+ -nostdlib -r:<4.8-api>/mscorlib.dll -r:<4.8-api>/System.dll -r:<4.8-api>/System.Core.dll -r:ScriptHookVDotNet3.dll -out:CoopVXR.dll Coop.cs World.cs Net.cs Relay.cs
```

CoopModSync builds the same way from `CoopModSync.cs`.

## Credits

The phone contact code is adapted from [iFruitAddon2](https://github.com/Bob74/iFruitAddon2) by Bob74 (MIT License).
