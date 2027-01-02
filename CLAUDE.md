# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

For full architectural details, see **[docs/architecture.md](docs/architecture.md)** (Spanish).
For documentation index, see **[docs/README.md](docs/README.md)**.

## Project Overview

**ZombieBox** is an online top-down shooter with several game modes on a shared base, built with Godot 4.x (C#/.NET) and server-authoritative dedicated servers. Planned order: Deathmatch (2-8 players) first, then co-op Zombies (2-4). Deathmatch and Last Standing (rounds, closing box, gadgets, round cards) and team matches are playable; Zombies is being built.

**Tech Stack:** Godot 4.x Mono, C# / .NET 8.0+, ENet (UDP), GdUnit4 for testing.

## Essential Commands

```bash
# Build
dotnet build

# Run as client (GUI)
godot --path .

# Run as dedicated server (headless). Raffles mode and map each match; --mode deathmatch|last-standing|zombies
# and --map warehouse|market|offices|street|station|patio|corridors|crossing fix them, --bots 4 fills the room
godot --headless --path . -- --server --port 7777

# Run client connecting directly (add --bot to let it play by itself)
godot --path . -- --connect 127.0.0.1 --port 7777

# Run single player directly
godot --path . -- --single-player

# Play against bots on this machine: tools/play.sh [latency ms] [bots]
tools/play.sh 100

# Unit tests (GdUnit4)
tools/test.sh

# Capture the flag, Domination and Kill Confirmed with bots, all at once (~70 s)
tools/objectives.sh

# How many medals of each kind bots win in four modes: seconds, folder for pictures (~70 s)
tools/medals.sh 50

# Accounts and rooms end to end, with a throwaway backend (needs Docker and ../ZombieBox-backend, ~70 s)
tools/online.sh

# Measure netcode under simulated latency and loss (~40 s)
tools/netcode-bench.sh

# Measure maps for team play: what each cell sees, lanes, routes between bases, first contact, balance. --draw saves a plan (~20 s)
tools/map_report.py [--draw folder] [scenes/modes/CalleMayor.tscn]

# Save a picture of every screen, and the audio (~30 s)
tools/screens.sh [folder]

# Change the keys from the settings screen with simulated mouse and keyboard, play with them, and save pictures (~20 s)
tools/keys.sh [folder]

# Pictures of the smoke (aiming, flight, outside, inside) and of the keys notice (~20 s). PROBE=screens-flash does the flash
tools/smoke.sh [folder]

# Pictures of the team marks and the message wheel, with simulated keyboard (~20 s)
tools/marks.sh [folder]

# How many gadgets bots throw and how much smoke there is in each mode: players, matches, modes (~1 min)
tools/gadgets-measure.sh 8 2

# Clients that lie about how late they see rivals, next to a clean one, with the server trusting them and bounding them (~80 s)
tools/delay-cheat.sh

# Same as the bench, with two bots shoving each other (add --bot-push through EXTRA)
EXTRA="--bot-push" tools/netcode-bench.sh

# Last-standing match with 8 clients
tools/rounds8.sh

# Full match with 8 clients on a bad network (~5 min; first argument: seconds)
tools/match8.sh 60

# 8 clients on Last Standing with 100 ms and 2 % loss (~90 s)
tools/rounds8.sh

# Team match with 8 clients on a bad network: also fails if anyone receives what their team cannot see (~60 s)
tools/teams8.sh

# Zombies with 4 clients on a bad network, from a given wave (~50 s). POINTS=4000 to test buying,
# EVENT=potato|zone|magnet|dark to force an event, EVENT=pack|move|fireworks a theme
tools/zombies4.sh 21

# Chain of explosions and musical doll among 40 zombies: what they cost per tick (~25 s)
tools/chain.sh
# How long each weapon takes to kill by distance, and bot duels between every pair of mains (~1 min; argument: duels per pair)
tools/weapons-measure.sh
# Always aiming against never aiming, per weapon and distance (~2 min)
AIM=1 tools/weapons-measure.sh

# Wheel and trackpad gestures, zoom and the three cameras (fixed, follows the mouse, manual), aiming with each, with simulated mouse: checks, pictures and videos (~2 min)
tools/camera.sh [folder] [map]

# Aiming in 3D with simulated mouse: guide against cursor while the camera leads, rifle hits with the mouse on head, chest and feet, pictures (~1 min)
tools/aim3d.sh folder

# How far bots get in Zombies and what each wave is like, to compare before and after a change: players, matches (~1 min)
tools/zombies-measure.sh 2 3

# Pictures of the "how they saw you" replay in 3D. MODE=teams shows staged ones without waiting to fall (~60 s)
MODE=teams tools/replay.sh folder market

# Integration: Zombies, single player and a 4-bot Deathmatch on a bad network, headless (~60 s)
tools/integration.sh
```

## Core Architecture Rules

**1. Server-Authoritative**: The server is the ONLY source of truth. Clients propose actions; server validates and executes.

**2. Communication direction**:

| Direction | Mechanism |
|-----------|-----------|
| System → System | `GetNode()` direct reference |
| System → Entity | Direct method call |
| Entity → System | **Signals only** |
| Entity → Entity | **NEVER** (always through a system) |

**3. Layered structure**: Bootstrap (Master.cs) → Systems (scripts/Systems/) → Entities (scripts/Entities/) → Components (scripts/Components/) → Infrastructure (scripts/Core/)

## Key Files

| File | Purpose |
|------|---------|
| scripts/Core/Master.cs | Bootstrap: CLI parsing, scene switching |
| scripts/Core/NetworkSystem.cs | Autoload singleton: connections |
| scripts/Core/GameStateManager.cs | Game state (WaitingToStart/Playing/GameOver) |
| scripts/Systems/SessionSystem.cs | Session orchestrator |
| scripts/Systems/SpawnSystem.cs | Entity instantiation (server-authoritative) |
| scripts/Entities/Player.cs | Player entity: health, state, signals |
| scripts/Components/PlayerInput.cs | Turns controls into a per-tick command |
| scripts/Components/PlayerController.cs | Applies a command: movement (server and prediction), firing (server only) |
| scripts/Netcode/NetcodeSystem.cs | Tick clock, commands, snapshots, prediction and interpolation |
| scripts/Netcode/ProjectileSystem.cs | All bullets: simulation, lag compensation and drawing |
| scripts/Modes/ | Rules of each game mode |
| scripts/Zombies/, scripts/Systems/EnemySystem.cs | Zombies: enemy kinds, waves, wave events, path finding, shop, perks and reviving; how enemies move and attack |
| scripts/Online/ | Account, friends, room, signed tickets, and `GameHost` (server that takes matches from the backend) |
| scripts/Progress/ | Achievements, bullet trails and the local profile; the server decides who earns what |
| scripts/Progress/Medal.cs, MedalJudge.cs | Good-play medals of the multiplayer: conditions as data, and the server's counting. Only the winner is told until the match ends |
| scripts/Weapons/, resources/weapons/ | Weapon logic and values |
| scripts/Input/ | Keyboard/mouse (`ControlSources.cs`) and bot controls. `KeyMap.cs`: every key of the game, as data |
| scripts/Core/Steadiness.cs, scripts/Input/AimGesture.cs | Aiming: slower and steadier, computed the same by server and owner; the gesture |
| scripts/Components/PlayerCamera.cs, scripts/Core/CameraRules.cs, scripts/Input/WheelGesture.cs | The player's camera: zoom, fixed/follow/manual, leading when aiming, mouse confinement; wheel and trackpad gestures. View3D and, in 2D, Camera2D only draw it |
| scripts/View3D/Silhouette.cs | With the mouse over someone in sight, the point aimed at is them, at any height. Not aim assist: nothing changes outside the drawing |
| scripts/Core/Sight.cs | The only answer to "what can A know about B": walls, gaze, range, smoke and blindness. Used for network filtering, noises, bullets, bots, drawing and the clients' leak check |
| scripts/Core/VisibilityMap.cs | Line of sight through walls |
| scripts/Moments/ | What the player feels when something happens: kills, streaks, objectives, rounds, the end. Only from what the server already confirmed to this client. Films: `tools/moments.sh` |
| scripts/UI/ | Menu, lobby and HUD, built in code. Shared style in `Ui.cs`. Flow in docs/ui-flow.md |
| scripts/Systems/EffectsSystem.cs | Muzzle flashes, impacts, corpses, names. Never reveals hidden players |
| scripts/Systems/SoundSystem.cs, tools/make_sounds.py | Positional audio and the script that generates it |
| scripts/Core/Gaze.cs | Field of view: sharp ahead, fading at the sides, nothing behind (client and bots) |
| scripts/Core/Gadgets.cs, Smoke.cs, Flash.cs, scripts/Systems/GadgetSystem.cs, FlashSystem.cs | Gadgets: slots, throwing rules, smoke and flash. Each mode lists its own in `GameMode.Gadgets` |
| scripts/Core/GadgetRecharge.cs | When each gadget comes back: times per gadget, and how a slot keeps its wait through death, changes and reconnection |
| scripts/Core/SpyCamera.cs, scripts/Systems/CameraSystem.cs, scripts/Netcode/NetcodeSystem.Cameras.cs | Camera gadget: rules, what to draw and warn about, and who is told what |
| scripts/Core/Marks.cs, scripts/Netcode/NetcodeMarks.cs, scripts/Systems/MarkSystem.cs | Team marks (pings): rules, who receives them, and what to draw. The server decides what was pointed at |
| scripts/Systems/BarrelSystem.cs | Explosive barrels placed by the map (`X`) |
| scripts/Zombies/Chains.cs, scripts/Systems/DollSystem.cs | Chained explosions (staggered, owned by whoever started them) and the musical doll, a Zombies-only gadget |
| scripts/Tuning/ | Live tuning (`tuning.json`) and match summaries (`playtests/`), both git-ignored |
| resources/game_settings.tres | Speed, respawn time, camera zoom |

## Development Quick Reference

### Adding a New Entity
1. Scene in `scenes/entities/` → Script in `scripts/Entities/`
2. Add signal declarations (Died, HealthChanged, etc.)
3. Configure MultiplayerSynchronizer → Register with MultiplayerSpawner
4. Entities must be NETWORK-AGNOSTIC (no RPC, no multiplayer logic)

### Adding a System
1. Script in `scripts/Systems/` → Child of GameSession scene
2. Connect to entity signals in `_Ready()`
3. Systems orchestrate; entities hold state

### Client-Server Split
```csharp
if (Multiplayer.IsServer()) { /* validate, calculate, apply */ }
if (IsMultiplayerAuthority()) { /* capture input only */ }
```

## Critical Patterns

**[Export] over GetNode strings**: Use `[Export] private PlayerInput _input;` instead of `GetNode<PlayerInput>("PlayerInput")`.

**_EnterTree vs _Ready**: Only set own properties in _EnterTree (e.g. SetMultiplayerAuthority). Access children in _Ready.

**Per-tick logic**: goes through `NetcodeSystem` inside `_PhysicsProcess`. Movement code must be identical on server and client.

**RPC CallLocal + server guard**: Always add `if (!NetworkUtils.IsServer()) return;` inside `[Rpc(CallLocal = true)]` methods.

## Common Pitfalls

1. Don't make entities call systems directly (use signals)
2. Don't put game logic in clients (server-authoritative only)
3. Don't use hardcoded node paths (use [Export])
4. Don't ignore MultiplayerAuthority checks (causes desync)
5. Don't duplicate state (one source of truth + replication)

## Physics Layers

1. World, 2. Player, 3. Enemy, 4. Projectiles

## Input Actions

Defined in `KeyMap.All` (`scripts/Input/KeyMap.cs`), not in `project.godot`: to add a key, add a line there. The player can move and change them, so never write a key in a text: use `KeyMap.Hint("interact")` or `KeyMap.Label(...)`. Fixed: `toggle_debug` (F1) and Esc, the pause menu. F2 opens the live tuning panel when the server runs with `--tuning`

## Versions

`application/config/version` in `project.godot`. Client and server must match exactly, checked before joining (`NetworkSystem`). Bump it whenever a build is shared. `.github/workflows/builds.yml` exports Windows and macOS and plays a match on each.

## Current Status

See **[docs/roadmap.md](docs/roadmap.md)** for milestones. Task status lives in GitHub issues.

Work autonomously towards the MVP following the workflow, merge rules and stop conditions in the roadmap.
