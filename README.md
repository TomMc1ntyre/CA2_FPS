# Facility Lockdown

A first-person shooter made in Unity for CA2 (Game Development). Break into a locked-down facility, fight through three zones of enemy waves and destroy the reactor core.

## How to play

| Action | Control |
| --- | --- |
| Move | W A S D |
| Look | Mouse |
| Sprint | Left Shift |
| Jump | Space |
| Shoot | Left mouse button (hold for automatic fire) |
| Reload | R (also reloads automatically when empty) |
| Pause | Esc |

### Objective
1. **Yard:** walk into the facility grounds. The gate locks behind you and enemies attack.
2. **Warehouse:** clear each wave to open the next door.
3. **Reactor room:** defeat the final wave to drop the core's shield, then shoot the reactor core until it explodes.

Health and ammo pickups are placed around the level. Ammo in the reactor room respawns so you can never get stuck.

## Running the game
- **Windows build:** download the zip from the latest GitHub release, unzip it and run `FacilityLockdown.exe`.
- **Unity project:** open the folder in Unity 6 (6000.3.x) and open `Assets/Scenes/CA2_Main.unity`, then press Play.

## Features
- First-person controller using a CharacterController (mouse look, walk, sprint, jump, gravity)
- Hitscan gun using `Physics.Raycast` with fire rate, magazine, reserve ammo, reload, recoil, screen shake and impact effects
- Enemy AI as a finite state machine (Patrol, Chase, Attack, Dead) using a NavMeshAgent, with detection by range and line of sight
- Two enemy types (Drone and Hunter) built as Prefabs
- Damage system through an `IDamageable` interface shared by enemies and the reactor core
- Trigger zones that lock doors, spawn enemy waves and open the next area when cleared
- Game manager singleton with game states: Start, Help, Playing, Paused, Game Over and Mission Complete
- HUD with health bar, ammo, score and objective text
- Cartoon visuals: custom toon shader with outlines, rounded meshes and post processing (bloom, colour grading, vignette)
- Sound effects for shooting, reloading, hits, pickups, doors and menus, plus an ambient loop

## Project structure
```
Assets/
  Scenes/CA2_Main.unity          the game (one scene, menus are UI panels)
  Scripts/CA2_FPS/               all gameplay code
    GameManager.cs               game states, health, score, HUD and menus
    FPSPlayerController.cs       movement and mouse look
    Gun.cs                       raycast shooting, ammo and reload
    EnemyAI.cs                   enemy state machine
    IDamageable.cs               interface for anything that can be shot
    EnemySpawnTrigger.cs         locks doors and spawns enemy waves
    Door.cs, ReactorCore.cs, Pickup.cs, ObjectiveZone.cs
    Visual/                      small effects (hover, spin, pulse, weapon sway, camera shake)
    Editor/                      editor tools: level builder, rounded mesh generator, Windows build
  _Project/                      materials, meshes, prefabs, shaders, audio and post processing profile
Tools/make_sfx.py                script used to generate the sound effects
```

## Built with
- Unity 6 (Built-in Render Pipeline)
- Input System package
- AI Navigation package (NavMesh)
- Post Processing package
- TextMesh Pro

## Author
Tom McIntyre, BSc Creative Computing, IADT
