# QA Report — Foosball 3D (ACCEPTANCE TEST PLAN — design phase)

Platform/engine version: Unity 6000.0.85f2 LTS, URP 17.0.4, WebGL, landscape.
Test environment: NOT SET — no build exists. Plan: Unity Editor Play Mode + WebGL build in a live browser (Firefox under Xvfb, as for Sling Puck 3D) + real-device frame profiling.
Build command + actual exit status: [NOT RUN]

## Acceptance test matrix (all NOT RUN — this is the design phase; nothing is implemented)

| Test | Expected | Actual | Evidence | PASS/FAIL/NOT RUN |
|---|---|---|---|---|
| Launch | Loads without errors, menu renders | — | — | NOT RUN |
| Menu navigation | Play vs AI / 2 Players / How to Play / mute all work | — | — | NOT RUN |
| Mode select | Difficulty (Easy/Normal/Hard) + match length (5 / 10 / Best of 3) selectable | — | — | NOT RUN |
| Countdown → serve | 3-2-1 countdown, ball served from middle figure of serving 5-rod | — | — | NOT RUN |
| Rod slide | Drag/keyboard slides all owned rods together, clamped to travel range | — | — | NOT RUN |
| Per-rod select (desktop) | Keys 1–4 slide a single rod alone | — | — | NOT RUN |
| Kick | Tap/click/Space swings figures; only figures with ball in reach make contact | — | — | NOT RUN |
| Kick aim | Centre-foot contact shoots straight; edge contact angles the shot; slide-while-kicking adds angle | — | — | NOT RUN |
| No spinning | Kick swing is capped; a 360° rod rotation is impossible | — | — | NOT RUN |
| Goal scored | Ball fully crossing the line scores, including bounce-out goals; score updates; celebration plays | — | — | NOT RUN |
| Own goal | Ball entering own goal counts for the opponent | — | — | NOT RUN |
| Serve after goal | Team scored upon serves next, from its 5-rod | — | — | NOT RUN |
| Dead ball | Ball stalled >3.5 s is re-served to the side that did not touch it last | — | — | NOT RUN |
| Ball off table | Ball knocked off goes to opponent's 2-rod | — | — | NOT RUN |
| Shot clock | 10 s on 5-rod / 15 s on other rods; expiry hands the ball to the opponent | — | — | NOT RUN |
| Game win (first to 5) | Reaching 5 ends the game; Match End panel shows winner + score | — | — | NOT RUN |
| Game win (first to 10) | Same at target 10 | — | — | NOT RUN |
| Best of 3 | Match ends when a side wins 2 games; sides switch between games | — | — | NOT RUN |
| Rematch | Rematch restarts a fresh game with scores reset | — | — | NOT RUN |
| Quit to menu | Quit returns to menu without errors or softlock | — | — | NOT RUN |
| Pause / resume | Pause freezes play; resume continues correctly; pause mid-kick is safe | — | — | NOT RUN |
| Local 2-player | Both sides controllable simultaneously; no input crosstalk; scores independent | — | — | NOT RUN |
| AI Easy | Noticeably slower reactions, frequent mistimed kicks — beatable by a new player | — | — | NOT RUN |
| AI Normal | Competitive for a casual player | — | — | NOT RUN |
| AI Hard | Fast reactions, accurate corners — hard for a casual player | — | — | NOT RUN |
| Save / restart | Volume, difficulty, match-length preference and win/loss record persist across sessions | — | — | NOT RUN |
| Mute | Mute silences SFX + music and persists | — | — | NOT RUN |
| Resolutions | 1280×720, 1920×1080, 1440×900 landscape render correctly; HUD never clipped or overlapping | — | — | NOT RUN |
| No runtime generation | Grep: 0 hits for `new GameObject|AddComponent|Resources.Load`; `Instantiate` only in VFX pool | — | — | NOT RUN |
| Scene/prefab audit | Game.unity + all 7 prefabs exist, open in Editor, references resolve | — | — | NOT RUN |
| Browser playtest | Real browser: menu → game → goal → match end, no failed resources, timer/score correct | — | — | NOT RUN |
| Frame profiling | Median/p95/p99 frame times on a real device; 60 FPS desktop / 30 FPS mobile minimum | — | — | NOT RUN |

## Blockers and release decision
- BLOCKER: Unity license inactive after the 2026-12-10 ~21:34 PKT machine wipe — no Editor work, scene creation, build or playtest is possible until the owner signs in again.
- BLOCKER: design approval pending — implementation must not start until the owner approves the GDD/TDD.
- No release decision can be made until the matrix above is executed with evidence.

## v2.0 independent gates
Visual Fidelity: UNVERIFIED (evidence path: none yet — see docs/FIDELITY_COMPARISON.md; no reference recording exists, fidelity is judged against the ITSF spec + owner playtest).
Authored Unity Architecture: UNVERIFIED (evidence path: none yet — see docs/ARCHITECTURE_AUDIT.md; no scene/prefab/script exists yet).
Matched-action frame comparison: NOT RUN — no reference recording exists.
Target device frame-time profiling: NOT RUN — no build exists.
Known mismatches and iteration outcomes: NONE YET — nothing implemented.
