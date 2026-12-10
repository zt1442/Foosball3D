# Unity architecture audit — Foosball 3D (M2 IMPLEMENTED)

Unity version, render pipeline and build target: Unity 6000.0.85f2 LTS, URP 17.0.4, WebGL, landscape.
Status: IMPLEMENTED — M2 vertical slice. Scene, prefabs and scripts exist and are verified by the Editor (SceneValidator PASS 260/260, QA harness PASS 31/31, 0 log errors). Evidence below is from real runs on 2026-12-10.

## Authored scenes (.unity) with paths
| Scene | Path | Status |
|---|---|---|
| Game (main) | Assets/Scenes/Game.unity | EXISTS — authored by SceneBuilder (RebuildScene), 368 KB. Verified by SceneValidator. |

## Reusable prefabs (.prefab) with paths
| Prefab | Path | Status |
|---|---|---|
| Table | Assets/Prefabs/Gameplay/Table.prefab | EXISTS |
| Rod | Assets/Prefabs/Gameplay/Rod.prefab | EXISTS |
| Foosman | Assets/Prefabs/Gameplay/Foosman.prefab | EXISTS |
| Ball | Assets/Prefabs/Gameplay/Ball.prefab | EXISTS |
| GoalBox | Assets/Prefabs/Gameplay/GoalBox.prefab | EXISTS |
| Burst | Assets/Prefabs/VFX/Burst.prefab | EXISTS |
| Confetti | Assets/Prefabs/VFX/Confetti.prefab | EXISTS |

Full inventory: docs/ASSET_INVENTORY.md. All 7 prefabs + 11 ScriptableObject configs (Table/Ball/Rod ×4/AI ×3/Match) exist under Assets/.

## Inspector reference verification
PASS — SceneValidator (260 checks, 0 failures, Logs/validator3.log) confirms GameManager → rods[8], ball, goals[2], HUD, audio, configs; RodController → figures[] + RodConfig; AIController → GameManager (read-only) + own rods; UIManager → panels + HUD texts; AudioManager → mixer + sources; Fx → 16 pre-placed burst systems + poolParent. No missing-script / missing-reference errors on Editor open (clean compile, 0 CS errors).

## UI hierarchy exists before Play Mode (evidence)
PASS — Menu, ModeSelect, HowToPlay, HUD, Pause, GoalBanner and MatchEnd panels are all pre-placed in Game.unity and toggled by UIManager (legacy UnityEngine.UI.Text + legacy Input — see "Documented deviations"). The harness asserts UIManager exists, Play vs AI starts the Countdown, mute flips MasterVolume, pause/quit/rematch work (qa12.log, 31/31 PASS). Note: the harness's RenderTexture screenshots do NOT capture the Screen Space – Overlay Canvas, so the UI is verified by assertions, not by screenshot — see the browser playtest (pending) for a visual check.

## VFX and Audio libraries
EXISTS: Burst/Confetti prefabs under Assets/Prefabs/VFX/ (16 pre-placed ParticleSystems under FxPool: 10 Burst + 6 Confetti); FoosballMixer + SFX/Music under Assets/Audio/ (FoosballMixer.mixer, 4,803 bytes; Master/Music/SFX/UI buses + MasterVolume). Procedural runtime-generated audio clips (AudioManager); ambience clip bug fixed (was created streamed then SetData — now non-streamed).

## Design patterns and responsibilities
- State machine: GameManager phases (Menu, ModeSelect, Countdown, Serve, Playing, GoalCelebration, MatchEnd, Paused), single SetPhase path. Verified by harness phase assertions.
- Command pipeline: all gameplay input flows through RodCommand (rod id, slide target, kick flag, timestamp) — the multiplayer seam. Verified: harness bot, AI and LocalPlayerController all submit RodCommands; GameManager drains the single queue on the fixed step.
- Player abstraction: IPlayerController (Local / AI now, Network later). No networking is built.
- Event-driven decoupling: C# events (PhaseChanged, ScoreChanged, GoalScored, ServeStarted, BallDead, BallOffTable, ShotClockExpired, KickPerformed, MatchWon); UI and audio subscribe only. Verified by harness (score/goal/serve events drive asserts).
- Single source of truth: GameStateSnapshot (serializable: scores, phase, ball state, rod states, shot clock, RNG seed).
- Deterministic sim: fixed timestep 0.02 s, seeded RNG — practical determinism for a future network layer.
- Data-driven tuning: ScriptableObjects (TableConfig, BallConfig, RodConfig ×4, AI_Easy/Normal/Hard, MatchConfig). Easy retuned during M2 (see QA_REPORT.md).
- Explicitly rejected: one-script bootstrap / monolithic controller; runtime scene construction; `Find` calls in normal execution; singleton chains. (GameManager.Instance is the single documented accessor for the scene root.)

## Runtime creation audit (allowed gameplay spawning vs forbidden scene construction)
PASS — grep of `Assets/Scripts/` (2026-12-10):
- 0 hits for `new GameObject|AddComponent|Resources.Load`.
- 0 `Instantiate` in runtime scripts.
- Editor scripts use only `PrefabUtility.InstantiatePrefab` (authoring-time, allowed).
- `UnityEngine.Random` in Core/AI only in comments.
- `Random.Range` only in `Fx.cs` (cosmetic burst scatter — documented deviation, see below).
- The ball is a single authored instance, repositioned on serve (never destroyed/recreated).
- VFX: pooled ParticleSystems only (pre-placed, ObjectPool; capacity 16 after the run-6 exhaustion fix).

## Documented deviations (from the TDD)

1. **Legacy UI Text + legacy Input instead of TextMeshPro + Input System.** The TDD proposed TextMeshPro + the new Input System; the implementation uses legacy `UnityEngine.UI.Text` and legacy `Input` (same as Sling Puck 3D, for consistency and to avoid the Input System package). Functionally verified by the harness (menu, HUD, pause, per-rod keys 1–4, W/S + arrows). M3/M4 may migrate; not required for M2.
2. **Fx `Random.Range` for cosmetic burst scatter.** Burst/confetti positions use `Random.Range` (not the seeded RNG). Cosmetic only — it does not affect gameplay state, scores or ball physics. Acceptable; the seeded RNG governs gameplay.
3. **Kick is a reach-checked impulse, not a collision impulse.** The TDD said "when a figure collider hits the ball WHILE its rod is swinging, an explicit impulse is applied." The collision is still the touch detector (OnCollisionEnter credits touches and resets the shot clock), but the impulse itself is applied at swing start by RodController.TryKickBall when the ball is in reach. Reason (verified by probe): a collision callback runs inside the physics step and the solver's contact resolution overwrites any velocity set there — the swinging foot overlaps the resting ball and ejects it UP instead of forward. The reach check preserves the design intent ("only figures with ball in reach make contact") while making the kick deterministic. Stationary figures still block the ball by physics collision.
4. **Controller `enabled` flag now genuinely gates Tick.** Fixed during M2: AIController.Tick previously ignored `enabled` (GameManager calls Tick on the interface), so disabling the AI did nothing. Now guarded. LocalPlayerController already checked it.
5. **StartServe clears the command queue.** Any RodCommand submitted during GoalCelebration/Serve is wiped when the next serve starts. Harness steps were re-sequenced to wait for Playing before submitting commands (this pitfall broke the no-spin, forced-goal and own-goal steps in early runs).
6. **StartServe centres the serving rod.** Added during M2 (see QA_REPORT.md bug 6): the ball is served at z=0 but a slid serving rod could leave no figure in reach, stranding the ball in a dead-ball loop. The serving rod is centred on serve (slide fraction 0).

## Missing script/GUID/reference check
PASS — console clean of missing-script/reference errors on Editor open; all .meta files present; clean compile (0 CS errors). SceneValidator 260/260.

## Play Mode and build tests with logs
- Play Mode: QA harness run 12 — 31 passed, 0 failed, 0 log errors (Logs/qa12.log). Full match to 5 completes (5-0, bot vs Easy AI). 20 scripted kicks: ball stays in bounds, no NaN.
- WebGL build: **INTERRUPTED at 310/539 WebAssembly files by the 2026-12-11 ~02:13 PKT machine wipe (Logs/build1.log). Partial output is not a working build. BLOCKED on the Unity license: inactive after the wipe, cached sign-in stale for activation — a fresh sign-in (Harry taps a link) is required. No sign-in link generated (standing rule).** Bee incremental artifacts survive in Library/, so the build should resume and finish faster once the license is active. Browser playtest to be added here when the build finishes.
- Screenshot watch: none running for Foosball (the Sling Puck 5-minute watch is a separate goal).

## Decision: PASS
The authored architecture passes: authored scene + prefabs, Inspector references, no runtime scene construction, multiplayer-ready seam, event-driven UI/audio, ScriptableObject configs, fixed timestep + seeded RNG. The two v2.0 gates are recorded in docs/QA_REPORT.md (Visual Fidelity PASS with noted limits; Authored Architecture PASS). Anything not yet verified (browser playtest, real-device frame profiling, Normal/Hard AI, human balance) is marked NOT RUN / UNVERIFIED in QA_REPORT.md, never as passed.
