# Atomic Asset Inventory — Foosball 3D

Status: DESIGN PHASE. No scene, prefab or script file exists yet beyond the scaffold (folders, Packages, ProjectSettings, URP Settings assets). Every item below is PLANNED, not built. Editor verification: UNVERIFIED — the Unity license is inactive after the 2026-12-10 ~21:34 PKT machine wipe, so no Editor inspection has been possible.

## v2.0 Unity authoring inventory

### Scene files (.unity) and paths
| ID | Scene | Path | Status |
|---|---|---|---|
| SC-01 | Game (main — menu + gameplay in one scene, panels toggled) | Assets/Scenes/Game.unity | PLANNED — create in Editor after license reactivation |

### Prefab files (.prefab) and paths
| ID | Prefab | Path | Contents | Status |
|---|---|---|---|---|
| PF-01 | Table | Assets/Prefabs/Gameplay/Table.prefab | Cabinet, pitch, white lines, side/back walls, corner ramps, goal mouths | PLANNED |
| PF-02 | Rod | Assets/Prefabs/Gameplay/Rod.prefab | Steel rod, handle, bumpers, Foosman children (count per RodConfig: 1/2/5/3) | PLANNED |
| PF-03 | Foosman | Assets/Prefabs/Gameplay/Foosman.prefab | Single player figure (body, foot, team-colour material variant) | PLANNED |
| PF-04 | Ball | Assets/Prefabs/Gameplay/Ball.prefab | 35 mm sphere, Rigidbody, TrailRenderer | PLANNED |
| PF-05 | GoalBox | Assets/Prefabs/Gameplay/GoalBox.prefab | Goal frame, net, goal trigger | PLANNED |
| PF-06 | Burst | Assets/Prefabs/VFX/Burst.prefab | ParticleSystem goal burst (≤40 particles) | PLANNED |
| PF-07 | Confetti | Assets/Prefabs/VFX/Confetti.prefab | ParticleSystem match-win confetti (≤60 particles) | PLANNED |

### VFX prefab, material and shader library
| ID | Asset | Path | Status |
|---|---|---|---|
| MT-01 | Wood cabinet material | Assets/Materials/WoodCabinet.mat | PLANNED |
| MT-02 | Green pitch material | Assets/Materials/Pitch.mat | PLANNED |
| MT-03 | Chrome rod material | Assets/Materials/ChromeRod.mat | PLANNED |
| MT-04 | Team Red figure material | Assets/Materials/TeamRed.mat | PLANNED |
| MT-05 | Team Blue figure material | Assets/Materials/TeamBlue.mat | PLANNED |
| MT-06 | White ball material | Assets/Materials/Ball.mat | PLANNED |
| MT-07 | Goal net material (transparent) | Assets/Materials/GoalNet.mat | PLANNED |
| MT-08 | White line material | Assets/Materials/PitchLines.mat | PLANNED |
| Existing | URP pipeline assets (Mobile/PC RPAsset + Renderers, GlobalSettings, VolumeProfile) | Assets/Settings/ | PRESENT (copied from Sling Puck 3D scaffold) |

### Audio library and mixer
| ID | Asset | Path | Status |
|---|---|---|---|
| AU-01 | FoosballMixer (Master, SFX, Music buses) | Assets/Audio/FoosballMixer.mixer | PLANNED |
| AU-02 | Kick "thock" SFX | Assets/Audio/SFX/Kick.wav | PLANNED (original/synthesized) |
| AU-03 | Wall bounce SFX | Assets/Audio/SFX/Bounce.wav | PLANNED |
| AU-04 | Goal whistle + cheer SFX | Assets/Audio/SFX/Goal.wav | PLANNED |
| AU-05 | Rod slide SFX | Assets/Audio/SFX/Slide.wav | PLANNED |
| AU-06 | UI click SFX | Assets/Audio/SFX/Click.wav | PLANNED |
| AU-07 | Crowd ambience loop | Assets/Audio/Music/Ambience.wav | PLANNED |

### ScriptableObject configs (Data/)
| ID | Asset | Path | Status |
|---|---|---|---|
| SO-01 | TableConfig (dimensions, goal size, wall bounciness, stall time) | Assets/ScriptableObjects/TableConfig.asset | PLANNED |
| SO-02 | BallConfig (mass, drag, max speed, bounce retention) | Assets/ScriptableObjects/BallConfig.asset | PLANNED |
| SO-03 | RodConfig ×4 (figures per rod, travel range, swing arc, reset time) | Assets/ScriptableObjects/RodConfig_*.asset | PLANNED |
| SO-04 | AI_Easy / AI_Normal / AI_Hard (reaction, aim error, kick mistiming) | Assets/ScriptableObjects/AI_*.asset | PLANNED |
| SO-05 | MatchConfig (target scores 5/10, best-of-3 flag) | Assets/ScriptableObjects/MatchConfig.asset | PLANNED |

### Scripts (planned, ~14 files)
Scripts/Core: GameManager.cs, GameStateSnapshot.cs, RodCommand.cs, IPlayerController.cs, RulesEngine.cs, Events.cs. Scripts/Gameplay: RodController.cs, BallController.cs, GoalTrigger.cs, ServeManager.cs, ShotClock.cs. Scripts/AI: AIController.cs. Scripts/UI: UIManager.cs, HUDController.cs. Scripts/Audio: AudioManager.cs. Scripts/Utils: (as needed).

### UI screens and atomic components
| Screen | Components (independently editable) |
|---|---|
| Menu | Title logo text, Play vs AI button, 2 Players button, How to Play button, mute button, version text |
| Mode select | Difficulty buttons (Easy/Normal/Hard), match-length buttons (5 / 10 / Best of 3), back button |
| How to Play | Controls diagram image, slide instruction text, kick instruction text, rules summary text, close button |
| HUD | Score P1 text, score P2 text, target text, shot-clock bar, pause button, mute button, KICK button (touch) |
| Pause | Resume button, Restart button, Quit to Menu button, mute toggle |
| Goal banner | Scorer text, current score text |
| Match End | Winner text, final score text, Rematch button, Main Menu button |

Dynamic text must remain editable (TextMeshPro, no baked-in-text images). All UI is scene-authored Canvas, not runtime-constructed.

### Serialized reference ownership
GameManager → rods[8], ball, goals[2], HUD, audio, configs. RodController → figures[], RodConfig. AIController → GameManager (read-only), own rods. UIManager → panels, HUD texts. AudioManager → mixer, sources. No `Find` calls in normal execution.

### Unity Editor existence/reference verification
UNVERIFIED — no scene or prefab exists yet; the Unity license is inactive (machine wipe 2026-12-10 ~21:34 PKT). Verification plan: open Game.unity in the Editor after license reactivation; inspect hierarchy; open each prefab in Prefab Mode; confirm components/materials/references; run Play Mode and confirm the authored hierarchy survives; record evidence in docs/ARCHITECTURE_AUDIT.md.

### Licensing
All art original/procedural; no licensed or copied assets. No brand wordmarks. Sounds original/synthesized or licensed-free (to be recorded with source at implementation).
