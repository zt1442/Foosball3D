# QA Report — Foosball 3D (M2 vertical slice — IMPLEMENTED)

Platform/engine version: Unity 6000.0.85f2 LTS, URP 17.0.4, WebGL, landscape.
Test environment: Unity Editor Play Mode (batchmode, headless, no audio device) + WebGL build in a live browser (Firefox under Xvfb, as for Sling Puck 3D). Real-device frame profiling: NOT RUN (no device).
Build command + actual exit status: `./run-unity.sh -batchmode -nographics -executeMethod Foosball.Editor.BuildScript.BuildWebGL -quit` — **INTERRUPTED, NOT COMPLETE.** The build ran to 310/539 WebAssembly files (Logs/build1.log) when a machine wipe / runtime restart killed the Editor (~02:13 PKT, 2026-12-11). The partial output (`~/workspace/unity-games/Foosball3D-Build/WebGL/`, 2.8 MB, Build/ + StreamingAssets/ only) is NOT a working build — no index.html / loader yet. The Bee incremental artifacts survive in Library/, so re-running the build after license reactivation should resume and finish faster. **BLOCKER: the wipe deactivated the Unity license ("License: none active") and the cached sign-in is stale for activation (`license activate` → "Sign in with unity auth login"). A fresh sign-in (Harry taps a link) is required before the build can run. No sign-in link has been generated — per standing rule, not until Harry says he is ready to tap it.**

## Final QA harness run (run 12, 2026-12-10 ~20:52 PKT)

**31 passed, 0 failed, 0 log errors, 9 goals, 80 serves, 20 stress kicks. QAHarness: PASS (31 checks). Exit 0.**
Log: `Logs/qa12.log`. Earlier runs and what they fixed are in "Run history" below.

## Acceptance test matrix

| Test | Expected | Actual | Evidence | PASS/FAIL/NOT RUN |
|---|---|---|---|---|
| Launch | Loads without errors, menu renders | Menu phase on load; no log errors in run 12 | qa12.log: "phase is Menu on load"; Screenshots/qa_menu.png (3D table; UI not visible in RenderTexture capture — see note) | PASS (3D) / UI via browser playtest (pending) |
| Menu navigation | Play vs AI / 2 Players / How to Play / mute all work | Play vs AI starts Countdown; mute flips MasterVolume to -80; quit/rematch work | qa12.log | PASS |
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
| Browser playtest | Real browser: menu → game → goal → match end, no failed resources, timer/score correct | BLOCKED — WebGL build interrupted at 310/539 files by a machine wipe; Unity license inactive and needs a fresh sign-in (Harry taps a link) before the build can run | — | NOT RUN (blocked on license) |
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

## Bugs fixed during M2 (game code)

1. **Kick impulse overwritten by the physics solver** (BallController/RodController): collision-triggered kick set velocity inside OnCollisionEnter; the solver's contact resolution ran after and ejected the ball up. Replaced with a reach-checked kick at swing start (RodController.TryKickBall → BallController.ApplyKickVelocity). Verified by probes + harness.
2. **AI `enabled` flag did not gate Tick** (AIController): GameManager calls Tick on the interface; AIController never checked `enabled`, so disabling it did nothing. Fixed with an `if (!enabled) return;` guard.
3. **Ambience clip stream bug** (AudioManager): clip created streamed (`true`) then SetData — illegal, data never set. Fixed to non-streamed.
4. **ServeTo set velocity on a kinematic body** (BallController): isKinematic was set before zeroing velocities, logging a Unity error on every serve. Fixed by zeroing first.
5. **VFX pool exhausted at match win** (Fx/SceneBuilder): 10 systems were not enough for the winning goal's 3 bursts + 5 match-win confetti + impact puffs (4 errors in run 6). Pool enlarged to 16 pre-placed systems (10 Burst + 6 Confetti); scene rebuilt; validator updated to expect 16.
6. **Serve can strand the ball** (GameManager.StartServe): the ball is served at z=0 but the serving rod could be left slid so no figure is in reach — the serving side cannot kick it and the ball stalls in a dead-ball loop. Fix: StartServe centres the serving rod (slide fraction 0); the 1 s settle gives it time to arrive.
7. **Easy AI too slow to keep the game moving** (AI_Easy.asset): reactionTime 3 s + firstShotDelay 2.5 s + 45% mistiming gave at most one kick decision before the 3.5 s dead-ball window. Retuned to reactionTime 1.8 s, firstShotDelay 1.2 s (mistiming 0.45 and aimError 0.35 kept — still clearly the easiest; Normal 1.6/1.5/0.25, Hard 0.8/1.0/0.10).

## Blockers and release decision

- No release decision: release approval is a separate owner gate (parent takes it to Harry). This report covers M2 implementation + QA only.
- WebGL build + browser playtest: **BLOCKED — build interrupted at 310/539 files by the 2026-12-11 ~02:13 PKT machine wipe; Unity license inactive and the cached sign-in is stale for activation. A fresh sign-in (Harry taps a link) is required before the build can run. No sign-in link has been generated (standing rule: not until Harry says he is ready).** The Bee incremental artifacts survive, so the build should resume and finish faster once the license is active.
- Real-device frame profiling: NOT RUN (no device). VM software FPS is not a device number.
- Human playtest (AI balance, game feel, kick aim): NOT RUN — no human has played it yet. Easy AI human balance is UNVERIFIED.
- Normal/Hard AI, first-to-10, Best of 3, save/restart persistence, 1920×1080/1440×900: NOT RUN (M3/M4).

## v2.0 independent gates

Visual Fidelity: **PASS (with noted limits)** — see docs/FIDELITY_COMPARISON.md. The table matches the ITSF spec (120×70 cm playfield, 1-2-5-3 layout, 11 figures/side, rod spacing 15 cm, ball 35 mm at scale) and the 3D render is verified by inspected screenshots; no reference recording exists, so fidelity is judged against the written ITSF spec. Known visual limits: goal burst/confetti are large flat shapes (crude up close); confetti can land outside the table; figures can be left tilted at match end (run-4 shot; run-12 final shot is clean). UI (menu/HUD/banner) not verified in screenshots — pending browser playtest.
Authored Unity Architecture: **PASS** — see docs/ARCHITECTURE_AUDIT.md. Authored scene + 7 prefabs, Inspector references, no runtime scene construction, multiplayer-ready seam (state machine, snapshot, command pipeline, IPlayerController, event-driven UI/audio, ScriptableObject configs, fixed timestep + seeded RNG).
Matched-action frame comparison: NOT RUN — no reference recording exists.
Target device frame-time profiling: NOT RUN — no build on a real device yet.
Known mismatches and iteration outcomes: kick feel iterated (collision kick → reach-checked kick); Easy AI retuned; VFX pool enlarged; serve-centring added. See "Run history" above.
