# Unity architecture audit — Foosball 3D (DESIGN-TIME)

Unity version, render pipeline and build target: Unity 6000.0.85f2 LTS, URP 17.0.4, WebGL, landscape.
Status: DESIGN PHASE — no scene, prefab or script exists yet. This document records the PROPOSED architecture and the audit plan to run once code exists. Nothing below is verified; the decision is UNVERIFIED by design at this stage.

## Authored scenes (.unity) with paths
| Scene | Path | Status |
|---|---|---|
| Game (main) | Assets/Scenes/Game.unity | PLANNED — to be authored in the Editor after license reactivation. No scene exists yet. |

## Reusable prefabs (.prefab) with paths
| Prefab | Path | Status |
|---|---|---|
| Table | Assets/Prefabs/Gameplay/Table.prefab | PLANNED |
| Rod | Assets/Prefabs/Gameplay/Rod.prefab | PLANNED |
| Foosman | Assets/Prefabs/Gameplay/Foosman.prefab | PLANNED |
| Ball | Assets/Prefabs/Gameplay/Ball.prefab | PLANNED |
| GoalBox | Assets/Prefabs/Gameplay/GoalBox.prefab | PLANNED |
| Burst | Assets/Prefabs/VFX/Burst.prefab | PLANNED |
| Confetti | Assets/Prefabs/VFX/Confetti.prefab | PLANNED |

Full inventory: docs/ASSET_INVENTORY.md.

## Inspector reference verification
NOT RUN — no assets exist yet. Plan: open Game.unity in the Editor; confirm GameManager → rods[8], ball, goals[2], HUD, audio, configs; RodController → figures[] + RodConfig; AIController → GameManager (read-only) + own rods; UIManager → panels + HUD texts; AudioManager → mixer + sources. Record any missing reference as FAIL and fix before QA.

## UI hierarchy exists before Play Mode (evidence)
NOT RUN — no Canvas exists yet. Plan: the Menu, ModeSelect, HowToPlay, HUD, Pause, GoalBanner and MatchEnd panels are all pre-placed in Game.unity and toggled by UIManager; screenshot the hierarchy as evidence at implementation.

## VFX and Audio libraries
PLANNED: Burst/Confetti prefabs under Assets/Prefabs/VFX/; FoosballMixer + SFX/Music under Assets/Audio/. No library exists yet.

## Design patterns and responsibilities
- State machine: GameManager phases (Menu, ModeSelect, Countdown, Serve, Playing, GoalCelebration, MatchEnd, Paused), single SetPhase path.
- Command pipeline: all gameplay input flows through RodCommand (rod id, slide target, kick flag, timestamp) — the multiplayer seam.
- Player abstraction: IPlayerController (Local / AI now, Network later). No networking is built in this project.
- Event-driven decoupling: C# events (PhaseChanged, ScoreChanged, GoalScored, ServeStarted, BallDead, BallOffTable, ShotClockExpired, KickPerformed, MatchWon); UI and audio subscribe only.
- Single source of truth: GameStateSnapshot (serializable: scores, phase, ball state, rod states, shot clock, RNG seed).
- Deterministic sim: fixed timestep 0.02 s, seeded RNG — practical determinism for a future network layer.
- Data-driven tuning: ScriptableObjects (TableConfig, BallConfig, RodConfig ×4, AI_Easy/Normal/Hard, MatchConfig).
- Explicitly rejected: one-script bootstrap / monolithic controller; runtime scene construction; `Find` calls in normal execution; singleton chains.

## Runtime creation audit (allowed gameplay spawning vs forbidden scene construction)
Plan at implementation — grep `Assets/Scripts/` for `Instantiate|Destroy|AddComponent|new GameObject|Resources.Load`:
- FORBIDDEN: any construction of the scene, Canvas, UI, cameras, audio graph or prefab authoring artifacts at runtime.
- ALLOWED: VFX pool instantiation from pre-authored Burst/Confetti prefabs at startup only; the ball is a single authored instance, repositioned on serve (never destroyed/recreated).
- Expected result at audit: 0 hits for `new GameObject|AddComponent|Resources.Load`; `Instantiate` only in the VFX pool. (Sling Puck 3D achieved 0 hits across the board; Foosball allows the narrow VFX-pool exception, documented here.)

## Missing script/GUID/reference check
NOT RUN — no scripts exist yet. Plan: console clean of missing-script/reference errors on first Editor open; all .meta files present (Unity generates them on import; verify none are missing after the first open).

## Play Mode and build tests with logs
NOT RUN — blocked by the inactive Unity license (machine wipe 2026-12-10 ~21:34 PKT). Plan: Play Mode run + stop with hierarchy-survival check; WebGL build via run-unity.sh; Brotli verification of the build payloads; live browser playtest. Logs to be recorded here at implementation.

## Decision: UNVERIFIED
No architecture exists yet to pass or fail. This audit becomes PASS/FAIL only after implementation, with Editor evidence. The design above is the proposal for the owner to approve.
