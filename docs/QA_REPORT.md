# QA Report — Foosball 3D (M2 vertical slice — IMPLEMENTED)

Platform/engine version: Unity 6000.0.85f2 LTS, URP 17.0.4, WebGL, landscape.
Test environment: Unity Editor Play Mode (batchmode, headless, no audio device) + WebGL build in a live browser (Firefox under Xvfb, as for Sling Puck 3D). Real-device frame profiling: NOT RUN (no device).
Build command + actual exit status: `./run-unity.sh -batchmode -nographics -executeMethod Foosball.Editor.BuildScript.BuildWebGL -quit` — **SUCCEEDED (build 4, 2026-12-11 ~06:09 PKT): exit 0, "Succeeded (14 MB, 821.0s)", output 15,104,323 bytes, index.html present. Brotli verified by decompression: data 5,137,819 → 15,969,385 bytes, header `UnityWebData1.0`; wasm 9,748,776 → 56,551,363 bytes, header `\0asm`; framework 79,403 → 479,403 bytes, valid JS (`var unityFramework`). ZIP `~/workspace/unity-games/Foosball3D-WebGL.zip` (14,796,944 bytes). Upload to Muse storage NOT completed — the upload approval card timed out before the upload ran (nothing was uploaded); a fresh approval from Harry is needed to retry the upload. Build 4 includes the landscape fix (bug 8) and the dead-buttons fix (bug 9) below; build 3 (landscape only) succeeded first ("Succeeded (14 MB, 83.7s)") and its browser playtest exposed bug 9.**

## Final QA harness run (run 13, 2026-12-11 ~05:55 PKT — after the button-wiring fix)

**31 passed, 0 failed, 0 log errors, 11 goals, 139 serves, 20 stress kicks. QAHarness: PASS (31 checks). Exit 0.**
Log: `Logs/qa13.log`. Full match 5-2 (bot vs Easy AI). Note: run 13's first attempt died immediately after "entering play mode" — the harness was invoked with `-quit`, which quits the Editor before play mode starts; the harness quits itself via `EditorApplication.Exit` in `Finish()`, so it must be run WITHOUT `-quit` (as run 12 was). Re-run without `-quit` passed.

## Browser playtest (run 2, 2026-12-11 ~06:41 PKT, build 4, Firefox 162 under Xvfb, software WebGL)

**Verdict: LOADED_AND_PLAYABLE.** Page loads, Unity loads, **0 failed resources, 0 console errors**, canvas 1280×720 (landscape fix confirmed in the built output). Menu → PLAY VS AI click works (countdown "2" visible 1.5 s after the click) → gameplay → slide + 4 kicks → ball in play → **AI scored a goal (0–1 visible in `playtest_late.png`)** → shot clock counts down (15s → 13s → 10s across screenshots). FPS (software llvmpipe, NOT a device number): menu 5.2, game 5.6, late 5.9. Screenshots inspected: `Screenshots/playtest_menu.png` (landscape menu, table fills frame), `playtest_modeselect.png` (countdown 2, HUD 0–0, KICK button), `playtest_game.png` (live play, ball left, shot clock 15s), `playtest_late.png` (score 0–1, shot clock 13s), `playtest_final.png` (score 0–1, shot clock 10s, ball moving with trail). **Match end (first to 5) NOT observed in the browser** — the script's ~85 s window is too short for a full match at software-rendered speed; the full match is proven by the Editor harness (5-2). Log: `Logs/playtest_browser.json`.

## Final QA harness run (run 12, 2026-12-10 ~20:52 PKT)

**31 passed, 0 failed, 0 log errors, 9 goals, 80 serves, 20 stress kicks. QAHarness: PASS (31 checks). Exit 0.**
Log: `Logs/qa12.log`. Earlier runs and what they fixed are in "Run history" below.

## Acceptance test matrix

| Test | Expected | Actual | Evidence | PASS/FAIL/NOT RUN |
|---|---|---|---|---|
| Launch | Loads without errors, menu renders | Menu phase on load; no log errors in run 12 | qa12.log: "phase is Menu on load"; Screenshots/qa_menu.png (3D table; UI not visible in RenderTexture capture — see note) | PASS (3D) / UI via browser playtest (pending) |
| Menu navigation | Play vs AI / 2 Players / How to Play / mute all work | Play vs AI starts Countdown; mute flips MasterVolume to -80; quit/rematch work | qa12.log | PASS |
| Menu navigation (real browser clicks) | Clicking PLAY VS AI in the built game starts the match | **Bug 9 (below): clicks did nothing in builds 2–3 — every Button.onClick had zero listeners.** Fixed with persistent listeners; browser playtest run 2: PLAY VS AI click → countdown "2" → gameplay | playtest_browser.json; Screenshots/playtest_modeselect.png | PASS (after fix) |
| Mode select | Difficulty (Easy/Normal/Hard) + match length (5 / 10 / Best of 3) selectable | ModeSelect UI exists in scene; difficulty/target wired via UIManager. Normal/Hard AI and first-to-10 / Best of 3 NOT exercised by the harness | SceneValidator 260/260; qa12.log (Easy only) | PARTIAL — Easy PASS; Normal/Hard, 10, Best of 3 NOT RUN |
| Countdown → serve | 3-2-1 countdown, ball served from middle figure of serving 5-rod | Countdown phase; ball live after serve at the serving rod's foot | qa12.log | PASS |
| Rod slide | Drag/keyboard slides all owned rods together, clamped to travel range | P1/P2 midfield slide from commands (offset 0.72); travel ranges verified by probe | qa12.log | PASS |
| Per-rod select (desktop) | Keys 1–4 slide a single rod alone | Rod 1 slides alone (offset -2.16); rod 3 keeps its offset (0.72) | qa12.log | PASS |
| Kick | Tap/click/Space swings figures; only figures with ball in reach make contact | Reach-checked kick: ball at rod foot flies at 6.5 u/s and scores (GoalProbe + OwnGoalProbe traces); swing reaches exactly 120.0° | Logs/goalprobe5.log, owngoalprobe6.log, qa12.log | PASS |
| Kick aim | Centre-foot contact shoots straight; edge contact angles the shot; slide-while-kicking adds angle | Centre-foot: ball flies straight (z=0, vel y≈0 in OwnGoalProbe run 6). Edge/slide aim NOT separately asserted | owngoalprobe6.log | PARTIAL — straight PASS; edge/slide aim NOT RUN |
| No spinning | Kick swing is capped; a 360° rod rotation is impossible | Max sampled swing 120.0° (cap); no-spin assert observed a real swing | qa12.log | PASS |
| Goal scored | Ball fully crossing the line scores, including bounce-out goals; score updates; celebration plays | Forced goal 2-0; goal → GoalCelebration phase; score matches goal events; burst/confetti fire (screenshots) | qa12.log; Screenshots/qa_midgame.png | PASS (bounce-out goals NOT separately asserted) |
| Own goal | Ball entering own goal counts for the opponent | P2 kicks into P1's goal → score 2-1 (P2 was 0) | qa12.log | PASS |
| Serve after goal | Team scored upon serves next, from its 5-rod | Serve goes to scored-upon side's 5-rod (probe: ball at rod 4 foot (0.39) after P1 goal) | owngoalprobe6.log; qa12.log | PASS |
| Dead ball | Ball stalled >3.5 s is re-served to the side that did not touch it last | Re-serve after stall window; serves=40 | qa12.log | PASS |
| Ball off table | Ball knocked off goes to opponent's 2-rod | Re-serve to opponent's 2-rod; serves=41 | qa12.log | PASS |
| Shot clock | 10 s on 5-rod / 15 s on other rods; expiry hands the ball to the opponent | Expiry hands the ball over | qa12.log | PASS |
| Game win (first to 5) | Reaching 5 ends the game; Match End panel shows winner + score | Full match 5-0; winner has exactly 5 | qa12.log | PASS |
| Game win (first to 10) | Same at target 10 | Not exercised | — | NOT RUN |
| Best of 3 | Match ends when a side wins 2 games; sides switch between games | Not exercised | — | NOT RUN |
| Rematch | Rematch restarts a fresh game with scores reset | Rematch restarts the countdown | qa12.log | PASS |
| Quit to menu | Quit returns to menu without errors or softlock | Quit → Menu; timeScale restored to 1 | qa12.log | PASS |
| Pause / resume | Pause freezes play; resume continues correctly; pause mid-kick is safe | Pause freezes (phase=Paused, timeScale=0); resume continues (Playing) | qa12.log | PASS |
| Local 2-player | Both sides controllable simultaneously; no input crosstalk; scores independent | P1 and P2 rods slide from commands independently | qa12.log | PASS |
| AI Easy | Noticeably slower reactions, frequent mistimed kicks — beatable by a new player | Easy retuned (reaction 1.8 s, firstShotDelay 1.2 s, mistiming 45%): bot beats it 5-0 in the full match; still slow/mistimed by design. Human balance UNVERIFIED (no human playtest) | qa12.log; AI_Easy.asset | PASS (harness) / human balance UNVERIFIED |
| AI Normal | Competitive for a casual player | Asset exists (reaction 1.6, mistiming 0.25); never exercised | — | NOT RUN |
| AI Hard | Fast reactions, accurate corners — hard for a casual player | Asset exists (reaction 0.8, mistiming 0.10); never exercised | — | NOT RUN |
| Save / restart | Volume, difficulty, match-length preference and win/loss record persist across sessions | PlayerPrefs win/loss persist (EndMatch writes Foosball_Wins_/Losses_); volume/difficulty persistence NOT asserted by the harness | GameManager.EndMatch | PARTIAL — NOT RUN by harness |
| Mute | Mute silences SFX + music and persists | Mute flips MasterVolume to -80 | qa12.log | PASS (persistence across sessions NOT asserted) |
| Resolutions | 1280×720, 1920×1080, 1440×900 landscape render correctly; HUD never clipped or overlapping | 1280×720 screenshots verified (table renders, HUD not captured — see note). 1920×1080 / 1440×900 NOT RUN | Screenshots/*.png | PARTIAL — 1280×720 3D PASS; HUD + other resolutions NOT RUN |
| No runtime generation | Grep: 0 hits for `new GameObject|AddComponent|Resources.Load`; `Instantiate` only in VFX pool | 0 hits in Assets/Scripts/ for `new GameObject|AddComponent|Resources.Load`; 0 `Instantiate` in runtime scripts; Editor scripts use only `PrefabUtility.InstantiatePrefab` (authoring-time). `Random.Range` only in Fx.cs (cosmetic burst scatter) | grep audit (see ARCHITECTURE_AUDIT.md) | PASS |
| Scene/prefab audit | Game.unity + all 7 prefabs exist, open in Editor, references resolve | SceneValidator PASS (260 checks, 0 failures) after the 16-system pool rebuild | Logs/validator3.log | PASS |
| Browser playtest | Real browser: menu → game → goal → match end, no failed resources, timer/score correct | Run 2 (build 4): menu → PLAY VS AI click → countdown → gameplay → AI goal (0–1) → shot clock 15s→13s→10s; 0 failed resources, 0 console errors. Match end NOT observed in the ~85 s browser window (full match proven by harness 5-2). Run 1 (build 2) found the portrait-canvas bug + dead buttons (bugs 8–9) | Logs/playtest_browser.json; Screenshots/playtest_*.png | PARTIAL PASS — gameplay + goal verified in browser; match end in browser NOT RUN |
| Frame profiling | Median/p95/p99 frame times on a real device; 60 FPS desktop / 30 FPS mobile minimum | No real device available; VM software-rendered FPS is not a device number | — | NOT RUN |

Note on screenshots: the harness captures via a camera RenderTexture, which does NOT include the Screen Space – Overlay uGUI Canvas. So the four QA screenshots verify the 3D table (cabinet, pitch, lines, rods, figures, goals, ramps, ball, VFX) but NOT the menu/HUD/banner UI. UI is verified by the harness's UI assertions and must be seen in the browser playtest.

## Run history (what each run found and fixed)

- Run 1: 30 passed, 0 failed, 1 log error (FMOD no-audio-device, environmental). Forced-goal assert was a false pass (counted P2's in-flight goal). No-spin sampled max 0.0° (kicks submitted during GoalCelebration were wiped by StartServe).
- Run 2: 28 passed, 2 failed (no-spin, forced goal). Full match 5-1.
- Run 3: 29 passed, 1 failed (forced goal). Found + fixed: AI `enabled` flag did not gate Tick; ambience clip created streamed then SetData (illegal) — fixed to non-streamed.
- Run 4: 29 passed, 1 failed (forced goal), 0 log errors (ambience fix verified). No-spin passed at 120.0°. Full match 5-3.
- GoalProbe (runs 2–5): root-caused the forced-goal failure — the swinging foot's collider overlaps the resting ball and the physics solver ejects it UP (vel 4.92) instead of forward; the reset then knocks it back. Deferred-kick (FixedUpdate) alone did NOT fix it (identical trajectory — the solver still ejects the overlapping ball on the next step). Fix: reach-checked kick — RodController.TryKickBall applies the impulse at swing start when the ball is in reach, before the foot sweeps; the ball (0.36 ahead, 6.5 u/s) outruns the foot. Verified by GoalProbe run 5: ball flies +X and scores 1-0 in 0.8 s. OwnGoalProbe run 6: ball flies −X at full 6.5 u/s and scores 0-1 in 1.1 s.
- Run 5: 30 passed, 1 failed (own goal), 0 log errors. Forced goal now passes.
- Run 6: 28 passed, 2 failed (own goal, dead ball), 4 log errors (ObjectPool exhausted ×4 at match win). Own-goal cause: harness submitted lane slides + kick during GoalCelebration; StartServe cleared the queue. Dead-ball cause: live AI slid the goalie rod to the parked ball and kicked it. Pool cause: match-win celebration (5 confetti + winning goal's 3 bursts + impact puffs) exceeded the 10-system pool.
- Run 7: 30 passed, 1 failed (own goal), 0 log errors. Own-goal cause (OwnGoalProbe): the lane-clearing omitted rod 2 — P2's own attack rod sits between rod 4 and P1's goal and its middle figure blocked the shot (ball bounced back +X at x=−2.25).
- Run 8: 29 passed, 1 failed (forced goal), 0 log errors. Forced-goal cause: rod 5 was left slid so no figure was within CanReach of z=0; the slide+kick in one command is evaluated against the rod's pre-slide offset, so the kick silently did nothing.
- Run 9: 29 passed, 1 failed (full match timed out), 0 log errors. Full-match cause: Easy AI (reactionTime 3 s, firstShotDelay 2.5 s, mistiming 45%) got at most one decision before the 3.5 s dead-ball window, so P2's serves stalled in a loop — 119 dead-ball re-serves, 0 goals in the 8-minute match. Fix: centre the serving rod in StartServe + retune Easy (reactionTime 1.8 s, firstShotDelay 1.2 s; mistiming/aim kept — still clearly the easiest).
- Run 10: 28 passed, 2 failed (full match timed out again; stress timed out at MatchEnd), 0 log errors. Full match still stalled (143 dead balls in step 10) — the serve-centring alone was not enough; the AI retune landed in run 11. Stress timeout was a harness sequencing gap (a kick ending the match left the step waiting at MatchEnd).
- Run 11: 29 passed, 1 failed (step 3 first-goal timed out), 0 log errors. Full match PASSED 5-0; stress PASSED 20/20 (after the rematch fix). Step 3 timeout: the bot needed more than its 120 s budget for the first goal against the faster AI.
- Run 12: **31 passed, 0 failed, 0 log errors. PASS.** (Step 3 timeout raised 120 → 240 s.)
- Run 13 (2026-12-11, after the button-wiring fix): **31 passed, 0 failed, 0 log errors, 11 goals, 139 serves, 20 stress kicks. PASS.** Full match 5-2. First attempt died right after "entering play mode" — it was invoked with `-quit`, which quits the Editor before play mode starts; the harness quits itself in `Finish()`, so it must run WITHOUT `-quit` (as run 12 did).

## Bugs fixed during M2 (game code)

1. **Kick impulse overwritten by the physics solver** (BallController/RodController): collision-triggered kick set velocity inside OnCollisionEnter; the solver's contact resolution ran after and ejected the ball up. Replaced with a reach-checked kick at swing start (RodController.TryKickBall → BallController.ApplyKickVelocity). Verified by probes + harness.
2. **AI `enabled` flag did not gate Tick** (AIController): GameManager calls Tick on the interface; AIController never checked `enabled`, so disabling it did nothing. Fixed with an `if (!enabled) return;` guard.
3. **Ambience clip stream bug** (AudioManager): clip created streamed (`true`) then SetData — illegal, data never set. Fixed to non-streamed.
4. **ServeTo set velocity on a kinematic body** (BallController): isKinematic was set before zeroing velocities, logging a Unity error on every serve. Fixed by zeroing first.
5. **VFX pool exhausted at match win** (Fx/SceneBuilder): 10 systems were not enough for the winning goal's 3 bursts + 5 match-win confetti + impact puffs (4 errors in run 6). Pool enlarged to 16 pre-placed systems (10 Burst + 6 Confetti); scene rebuilt; validator updated to expect 16.
6. **Serve can strand the ball** (GameManager.StartServe): the ball is served at z=0 but the serving rod could be left slid so no figure is in reach — the serving side cannot kick it and the ball stalls in a dead-ball loop. Fix: StartServe centres the serving rod (slide fraction 0); the 1 s settle gives it time to arrive.
7. **Easy AI too slow to keep the game moving** (AI_Easy.asset): reactionTime 3 s + firstShotDelay 2.5 s + 45% mistiming gave at most one kick decision before the 3.5 s dead-ball window. Retuned to reactionTime 1.8 s, firstShotDelay 1.2 s (mistiming 0.45 and aimError 0.35 kept — still clearly the easiest; Normal 1.6/1.5/0.25, Hard 0.8/1.0/0.10).
8. **WebGL canvas rendered portrait (540×960)** (ProjectSettings.asset): `defaultScreenWidthWeb/HeightWeb` were 540×960, so this landscape game rendered in a narrow portrait strip centred in the browser window (build 2 playtest run 1: menu visible but squeezed, table cropped). Fixed to 1280×720; verified in build 3 output (`index.html`: canvas width=1280 height=720) and in browser screenshots (menu/table fill the frame).
9. **Every UI button dead in the built game — clicks did nothing** (SceneBuilder/UIManager/Game.unity): `SceneBuilder.MakeButton` wired buttons with `btn.onClick.AddListener(lambda)` — a runtime-only listener that Unity does NOT serialize. All 17 buttons had empty `m_Calls: []` in the saved scene, so on a fresh scene load (every build) the buttons had zero listeners. The QA harness never caught it because it calls `UIManager` methods directly instead of simulating clicks. Browser playtests (runs 1–2) proved it: all screenshots byte-identical, stuck on the menu despite clicks landing dead-centre on PLAY VS AI. Fix: `MakeButton` now uses `UnityEventTools.AddPersistentListener` with plain `UIManager` method groups (lambdas/closures cannot be persistent listeners — their target is not a `UnityEngine.Object`), the click sound moved into the `UIManager` button methods (`PlayClick()` helper, same 14 buttons as before; Mute/Kick unchanged), the scene was rebuilt via `SceneBuilder.RebuildScene`, and the saved scene now shows all 17 `m_OnClick` blocks with one persistent call each targeting the UIManager. Re-verified: SceneValidator PASS 260/260 (`Logs/validator4.log`), harness run 13 PASS 31/31 (`Logs/qa13.log`), browser playtest run 2: PLAY VS AI click → countdown → gameplay → AI goal 0–1.

## Blockers and release decision

- No release decision: release approval is a separate owner gate (parent takes it to Harry). This report covers M2 implementation + QA only.
- **Upload pending Harry's approval:** the build-4 ZIP is ready (`~/workspace/unity-games/Foosball3D-WebGL.zip`, 14,796,944 bytes) but the Muse-storage upload was NOT performed — its approval card timed out before the upload ran. A fresh approval is needed to retry the upload and get the download link + expiry.
- Machine wipes: builds 1 and 3 were killed by wipes (#4 ~02:13 PKT, #9 ~10:12 PKT); each needed a fresh Unity sign-in from Harry. License is active as of build 4.
- Real-device frame profiling: NOT RUN (no device). VM software FPS (menu 5.2, game 5.6, late 5.9) is not a device number.
- Human playtest (AI balance, game feel, kick aim): NOT RUN — no human has played it yet. Easy AI human balance is UNVERIFIED.
- Match end in the browser: NOT RUN — the playtest window (~85 s) is too short for a first-to-5 match at software-rendered speed; the full match is proven by the Editor harness (run 13: 5-2).
- Normal/Hard AI, first-to-10, Best of 3, save/restart persistence, 1920×1080/1440×900: NOT RUN (M3/M4).

## v2.0 independent gates

Visual Fidelity: **PASS (with noted limits)** — see docs/FIDELITY_COMPARISON.md. The table matches the ITSF spec (120×70 cm playfield, 1-2-5-3 layout, 11 figures/side, rod spacing 15 cm, ball 35 mm at scale) and the 3D render is verified by inspected screenshots; no reference recording exists, so fidelity is judged against the written ITSF spec. UI (menu/HUD/banner) is now verified in the browser playtest (run 2, build 4): landscape menu fills the frame, HUD scores/target/shot-clock bar render, countdown "2" shows, KICK and pause buttons visible, ball and rods render in play. Known visual limits: goal burst/confetti are large flat shapes (crude up close); confetti can land outside the table; figures can be left tilted at match end (run-4 shot; run-12 final shot is clean).
Authored Unity Architecture: **PASS** — see docs/ARCHITECTURE_AUDIT.md. Authored scene + 7 prefabs, Inspector references, no runtime scene construction, multiplayer-ready seam (state machine, snapshot, command pipeline, IPlayerController, event-driven UI/audio, ScriptableObject configs, fixed timestep + seeded RNG).
Matched-action frame comparison: NOT RUN — no reference recording exists.
Target device frame-time profiling: NOT RUN — no build on a real device yet.
Known mismatches and iteration outcomes: kick feel iterated (collision kick → reach-checked kick); Easy AI retuned; VFX pool enlarged; serve-centring added. See "Run history" above.
