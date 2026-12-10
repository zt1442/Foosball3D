# Reference fidelity comparison — Foosball 3D

## ⚠️ No reference recording exists — this comparison cannot be run yet

No photo, video or gameplay recording was supplied by the owner, so there are no reference events to match against. This document records the comparison PLAN: the events that will be compared once (a) the game is built and (b) the owner supplies or approves a reference — or, failing that, the fidelity target remains the ITSF table specification (dimensions, layout, rules) rather than a video.

Reference and generated clip paths: NONE (no reference clip; no generated clip — nothing is implemented yet).
Capture settings (resolution, timebase, FPS, device, speed): NOT SET — to be fixed at implementation (proposed: 1920×1080 landscape, 60 FPS recording, desktop browser).
Alignment method and matching events: matched-event comparison per references/video-motion-analysis.md — align equivalent actions by trigger time, compare trajectories at normalized times 0/.25/.5/.75/1, event durations, velocity, effect onset/decay. NOT POSSIBLE until a reference exists.

## Planned matched events (for when a reference exists or a playtest defines the target)

| Event | Reference timestamp | Generated timestamp | Duration delta | Trajectory/easing | Trail/VFX delta | Evidence | Status |
|---|---|---|---|---|---|---|---|
| Rod slide to track ball | — | — | — | — | — | — | NOT RUN |
| Kick swing + ball strike | — | — | — | — | — | — | NOT RUN |
| Ball wall bounce | — | — | — | — | — | — | NOT RUN |
| Goal + celebration | — | — | — | — | — | — | NOT RUN |
| Serve | — | — | — | — | — | — | NOT RUN |
| Dead-ball re-serve | — | — | — | — | — | — | NOT RUN |

## What fidelity means for this project (no video target)

Because there is no recording, fidelity is judged against the WRITTEN specification instead:
1. Table proportions match the ITSF spec (playfield 120 × 70 cm at scale; rod spacing ~15 cm; 1-2-5-3 layout; ball 35 mm at scale) — measurable from the authored scene.
2. Rules match the ITSF short rules (serve, scoring, spinning ban by construction, possession limits, dead ball, off-table handling).
3. Controls match the dominant digital-foosball convention (slide-together + kick) documented in docs/RESEARCH_REPORT.md.
4. Game feel (ball speed, kick power, AI reaction) is tuned by live human playtest and approved by the owner — there is no frame-measured target, and no numeric fidelity score will be invented.

## Frame-time profiling evidence (median/p95/p99, GC)
NONE — no build exists. Plan: profile in a real browser on a real device at implementation; encoded recording FPS alone is not proof of engine performance.

## Top 3 mismatches and root-cause hypotheses
NONE YET — nothing to compare. Known risks carried from the design: (1) kick feel (swing timing vs ball contact) will need iteration; (2) goal mouth size is unresolved in the sources and may need a playtest call; (3) ball speed/bounce retention values are estimates.

## Iteration changes and retest evidence
NONE YET.

## Unverified aspects
- All motion timings (no reference recording).
- All VFX sizes and durations (no implementation yet).
- Frame-time performance (no build, no device profiling).
- AI human balance (no human playtest yet).
- Visual match to a specific table (no reference photo — the target is a generic ITSF-style table).

## Decision: UNVERIFIED
There is nothing to pass or fail yet. This gate can only be judged after implementation, and only against the written ITSF specification plus owner playtest verdicts unless the owner supplies a reference recording.
