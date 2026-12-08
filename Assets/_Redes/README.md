# Arena Duel — 2-player online shooter (Unity + Photon Fusion 2)

Host-Client topology. Main Menu -> Lobby -> Match -> Result (win / lose) -> back to the Main Menu or rematch.

## Architecture

```
Scripts/
  Core/                 Constants, enums, logger (RedesLog), required console messages, event bus.
  Photon/               EVERYTHING that talks to Photon Fusion.
    Session/            HostNetworkService (runners, lobby, host/join), INetworkService, PlayerSpawner.
    Input/              LocalInputReader (keyboard + mouse), NetworkInputData.
    Match/              MatchNetworkController (referee: win/lose RPC, rematch, back-to-menu).
  MVC/                  Presentation layer. No Fusion code except reading networked values.
    Models/             Plain C# state (GameStateModel, PlayerModel, TerrainModel).
    Views/              Menu/ (main menu, lobby, result, loading) | Hud/ | World/ (terrain, animation, VFX) | Common/
    Controllers/        GameFlowController, MatchController, HudController, EntityDisplayController, ...
  Gameplay/             Networked game rules (NetworkBehaviours).
    Player/             NetworkPlayer, PlayerMovement, PlayerShooting, PlayerHealth, AmmoSystem, PlayerCrouch, PlayerTeleport.
    Combat/             Projectile, IDamageable, destructible bomb obstacle, hit feedback.
  Testing/              AutoPlayBot (command line play-through), offline test harness.
Editor/                 RedesBuild (command line build), RedesAssetAudit.
```

Rules: Views never decide anything, Controllers wire Models/Views to the network service through `INetworkService`,
and only `Photon/` and `Gameplay/` use Fusion APIs.

## Scene (`Scenes/Game.unity`)

`_Managers` (NetworkManager, MatchManager, GameLogic, VfxSfxManager) · `_Cameras` · `_Environment` (Ground, Lights, Props, Walls, SpawnPoints, Buildings, Obstacles) · `_UI` (EventSystem, Canvas_Main, Canvas_Loading).

## Mechanics

Move (WASD), shoot (left click), **reload** (R), **crouch** (Ctrl), **teleport** (Space).

## Match flow

The host drives a networked phase machine (`MatchNetworkController`): `WaitingForPlayers` -> `Countdown` (3 s) -> `Playing` (60 s) -> `Finished`.
Every peer publishes the replicated phase to `MatchRules`, so movement, shooting, damage and bullets only work while `Playing`;
the world freezes the instant the match ends. A match ends on a death, on time-up (higher health wins, equal health is a draw) or when the opponent leaves.
`MatchTimerView` is the radial donut timer; it fills up as the phase runs out.

## Feedback and destructibles

Damage spawns blood, a ground splat, hit sparks, a screen flash and camera shake on the victim; kills spray more blood.
Buildings and crates are `DestructibleProp`s: the host counts hits and broadcasts one RPC so every peer breaks the same prop
(ids are deterministic from the hierarchy path, see `DestructibleRegistry`).

## Build and test

* Build: `Build.bat` (Unity 6000.6.2f1) -> `Builds/RedesGame_Win64/RedesGame.exe`.
* Play with two windows: `Builds/Play2Instances.bat`.
* Automated check with logs: run the exe twice with `-autoplay host -rematch -redeslog host.log -peer A` and
  `-autoplay join -rematch -redeslog client.log -peer B` (optional `-shots <folder>` saves screenshots).
