# Reference fidelity comparison — Foosball 3D (M2 IMPLEMENTED)

## No reference recording exists — fidelity is judged against the written ITSF spec

No photo, video or gameplay recording was supplied by the owner, so there are no reference events to match against. Fidelity is therefore judged against the WRITTEN specification (ITSF table dimensions, layout and rules + the dominant digital-foosball control convention), not a video. The matched-event table below records the generated-side evidence (probe traces + harness + inspected screenshots) for each event; the reference column stays empty until the owner supplies a recording.

Reference and generated clip paths: NONE (no reference clip). Generated evidence: Editor probe traces (Logs/goalprobe5.log, owngoalprobe6.log), QA harness log (Logs/qa12.log), inspected screenshots (Screenshots/qa_menu.png, qa_midgame.png, qa_matchend.png, qa_final.png — 1280×720, run 12).
Capture settings: 1280×720 landscape, Editor Play Mode (batchmode, headless). Browser playtest (Firefox under Xvfb) pending — WebGL build running.
Alignment method and matching events: matched-event comparison per references/video-motion-analysis.md — align equivalent actions by trigger time, compare trajectories at normalized times 0/.25/.5/.75/1, event durations, velocity, effect onset/decay. NOT POSSIBLE against a reference until one exists; the generated-side timings below are the baseline for that future comparison.

## Matched events (generated side verified; reference side empty)

| Event | Reference timestamp | Generated timestamp | Duration delta | Trajectory/easing | Trail/VFX delta | Evidence | Status |
|---|---|---|---|---|---|---|---|
| Rod slide to track ball | — | slide at 6 u/s to target; midfield offset 0.72 from commands | — | linear MoveTowards at capped speed | — | qa12.log | PASS (generated) |
| Kick swing + ball strike | — | swing 0→120° in 0.18 s; ball leaves at 6.5 u/s (centre-foot, no lateral) and scores in 0.8–1.1 s | — | ball flies flat (vel y≈0) on a clean centre-foot strike; a foot graze can add lift (vel y up to ~3.5) and cost ~30% forward speed — still scores | burst at goal mouth + confetti | goalprobe5.log, owngoalprobe6.log | PASS (generated) |
| Ball wall bounce | — | ball bounces off figures/walls and stays in bounds (20 scripted kicks, no NaN, in bounds) | — | bounce retains velocity (bounciness 0.55) | impact puff on hard hits (strength > 0.55, throttled 0.2 s) | qa12.log | PASS (generated) |
| Goal + celebration | — | goal at ~0.8–1.1 s after kick; GoalCelebration 1.5 s; burst + 2 confetti at the goal, 5 confetti on match win | — | ball continues into the net, then celebration | burst/confetti are large flat shapes (crude up close — M3/M4 polish) | qa12.log; qa_midgame.png | PASS (generated) |
| Serve | — | serve settles 1 s, ball held at serving rod's middle figure (z=0), serving rod centred on serve | — | ball placed at rod foot +0.36 toward attack | — | qa12.log; owngoalprobe6.log | PASS (generated) |
| Dead-ball re-serve | — | stall >3.5 s re-serves to the side that did not touch last (serves=40 in run 12) | — | — | — | qa12.log | PASS (generated) |

## What fidelity means for this project (no video target)

1. Table proportions match the ITSF spec — VERIFIED from the authored scene: playfield 12×7 units (120×70 cm at 1 unit = 10 cm), rod spacing 1.5 units (15 cm), 1-2-5-3 layout, 11 figures/side, ball radius 0.175 (35 mm at scale), goal width 2.1, wall height 0.55. Screenshots confirm the proportions read as a foosball table (wood cabinet, green pitch with lines, chrome rods, red vs blue figures, white ball, corner ramps, goal boxes with nets).
2. Rules match the ITSF short rules — VERIFIED by the harness: serve from the 5-rod, scoring (including own goals counting for the opponent), spinning ban by construction (swing capped at 120°), possession limits (shot clock 10 s on 5-rods / 15 s otherwise), dead ball (3.5 s stall → re-serve to the side that did not touch last), off-table handling (opponent's 2-rod), two-figure rule (serve touch counts as the first of two required touches before a goal counts).
3. Controls match the dominant digital-foosball convention (slide-together + kick) — VERIFIED: drag/keyboard slides all owned rods together, tap/click/Space kicks, keys 1–4 select a single rod, W/S + arrows on desktop.
4. Game feel (ball speed, kick power, AI reaction) is tuned by live playtest and approved by the owner — NOT YET: no human has played it. The harness bot beats Easy AI 5-0, which confirms Easy is beatable by a scripted player, not by a human. Owner playtest verdict is pending.

## Frame-time profiling evidence (median/p95/p99, GC)
NONE — no build on a real device. Plan: profile in a real browser on a real device after the WebGL build; encoded recording FPS alone is not proof of engine performance. VM software-rendered FPS is not a device number and is not recorded here.

## Top 3 mismatches and root-cause hypotheses
1. **Goal burst / confetti are large flat shapes** (yellow starburst, blue cloud, white squares) that read as "celebration" but look crude up close and can land outside the table. Root cause: the Burst/Confetti prefabs use flat quads with a single burst of 26/24 particles. M3/M4 polish: smaller, rounder particles, tighter spread, confetti confined to the table.
2. **Kicked ball can arc (foot graze adds lift).** On some kicks the swinging foot grazes the ball's rear, adding upward velocity (up to ~3.5) and costing ~30% forward speed. The ball still flies forward and scores, but the arc is visible. Root cause: the ball is 0.36 ahead of the rod and the foot's toe sweeps through that space during the swing. M3/M4: tighten the kick window / foot geometry so the graze is smaller.
3. **Figures can be left tilted at match end** (seen in a run-4 screenshot: blue midfield figures frozen mid-swing). Root cause: the swing reset is not forced when the match ends. Run-12 final shot is clean, so it is intermittent. M3/M4: force all rods to rest on match end.

## Iteration changes and retest evidence
- Kick: collision-triggered impulse → reach-checked impulse at swing start (solver was ejecting the ball up). Retested: GoalProbe run 5 (scores 1-0 in 0.8 s), OwnGoalProbe run 6 (scores 0-1 in 1.1 s), harness run 12 (forced + own goal PASS).
- Serve: serving rod is now centred on serve (was strandable when left slid). Retested: harness run 12 full match completes 5-0 (runs 9–10 had timed out on serve-stall loops).
- Easy AI: reactionTime 3.0 → 1.8 s, firstShotDelay 2.5 → 1.2 s (mistiming/aim kept). Retested: harness run 12 full match 5-0; bot still beats it.
- VFX pool: 10 → 16 pre-placed systems (match-win celebration had exhausted it). Retested: run 12, 0 log errors; validator 260/260.
- Screenshots inspected (run 12): qa_menu (table, no UI — capture limitation), qa_midgame (goal burst + confetti over the left half), qa_matchend (celebration), qa_final (clean rest state, ball at centre, figures upright).

## Unverified aspects
- All motion timings against a reference recording (none exists).
- UI visual check (menu/HUD/banner) — not visible in RenderTexture screenshots; pending browser playtest.
- Frame-time performance (no build on a real device).
- AI human balance (no human playtest yet).
- Visual match to a specific table (no reference photo — the target is a generic ITSF-style table).
- Normal/Hard AI feel, first-to-10, Best of 3 (M3/M4).

## Decision: PASS (with noted limits)
Fidelity passes against the written ITSF specification and the inspected 3D render. It cannot be scored against a video reference because none exists. The three mismatches above are recorded as M3/M4 polish items, not M2 blockers. The gate stays PASS only for the spec-based comparison; a future owner-supplied reference could change it.
