# Reference Analysis — Foosball 3D

## ⚠️ No reference media was supplied — read this first

**No reference photo, video, store link or gameplay recording was supplied by the owner for this game.** This is different from Sling Puck 3D, where the owner supplied a photo of the physical moopok board. Therefore:

- There is **no frame-by-frame motion analysis** to perform and no recording to build an event timeline from. The MOTION_VFX_SPEC.md event timings are **estimates** derived from the ITSF rules and from published digital-foosball control descriptions, explicitly marked ESTIMATED.
- There is **no visual target to match** pixel-for-pixel. The visual reference is the standard ITSF table as documented in the research report (proportions, rod layout, colours), not a specific photographed table.
- Motion feel (ball speed, kick power, rod slide speed, AI reaction) **cannot be verified against a reference** and must be tuned by live playtest after the vertical slice, then approved by the owner.
- Nothing in this document pretends a recording was examined. Every behaviour below is labelled OBSERVED (from written rules/sources), INFERRED (reasonable digital adaptation), or UNKNOWN.

## Source table

| Source | Access status | Observed behavior | Evidence timestamp/file | Confidence | Unknowns |
|---|---|---|---|---|---|
| ITSF Rules short version (s3.tablesoccer.org PDF, quoted in search results 2026-12-10) | Text retrieved via search | Toss, 5-rod kick-off with "Ready?" protocol, two-figure touch rule, no spinning, no jarring, 10 s / 15 s possession limits, goal from any rod, ball off table → opponent 2-rod, 2×30 s timeouts, sides switch after each set | docs/RESEARCH_REPORT.md evidence table | High | Full rulebook detail (v2.0 Dec 2023) not fetched |
| ITSF spec dimensions via playheemskerk.com | Text retrieved via search | Playfield 110–120 × 64–70 cm; cabinet ~140 × 76 × 90 cm; rod Ø 15.9 mm | docs/RESEARCH_REPORT.md | High | Goal mouth size (conflicts across sources) |
| Secondary rules guides (workouthq.org, packeroo.com, bestgameroomtables.com, playkeep.app, fb.casperj.dk) | Text retrieved via search | First to 5 (tournament) / 10 (casual); best of 3 or 5 games; dead-ball re-serve; scored-upon team serves next | docs/RESEARCH_REPORT.md | High | Deuce rule is tournament-specific, not universal |
| Digital foosball games (mockflow, gamenightcentral, moddb FOOSBALL, dev-tools, arthis, Stinger) | Text descriptions retrieved via search | Slide-together rods + tap/click/Space kick; per-rod keys; AI difficulty tiers; top-down camera; corner ramps; kick power from swing timing | docs/RESEARCH_REPORT.md | High for control conventions; Medium for feel values | No gameplay video frame-analyzed; no exact speeds/timings |
| Owner-supplied reference photo/video | **NONE SUPPLIED** | — | — | — | Table theme, colours, branding, camera angle, motion timing, audio |

## Gameplay rules (OBSERVED from ITSF sources)

- 8 rods, 4 per side, formation 1 (goalie) – 2 (defence) – 5 (midfield) – 3 (attack); 11 figures per side.
- Serve from the middle figure of the serving side's 5-rod after a "Ready?" exchange; the ball must touch two figures before it advances to another rod.
- One point per goal, from any rod, even if the ball bounces back out of the goal. Own goals count for the opponent.
- First to 5 wins a game (tournament standard); casual games also commonly first to 10. Matches are best of 3 or 5 games.
- Spinning a rod more than 360° is a foul; jarring the table is a foul. Possession limits: 10 s on the 5-rod, 15 s on other rods.
- A dead ball (stopped, unreachable) is re-served. A ball knocked off the table goes to the opponent's 2-rod. The team scored upon serves next.
- Two 30-second timeouts per set. Sides switch after each set.

## Controls (INFERRED — digital adaptation of physical rods)

Physical foosball has no touch analogue, so controls are an adaptation, following the dominant digital convention (OBSERVED in 4+ published digital games):

- **Slide:** drag (touch/mouse) or W/S / ↑/↓ keys slide all of your rods together along the table width. Rods move as one unit, matching the pointer position.
- **Kick:** tap / click / Space / on-screen KICK button swings your figures through a short controlled arc (no spinning — the swing is capped well under 360°). Only figures with the ball in reach make contact.
- **Aim:** contact point on the figure decides the angle — centre of the foot shoots straight, edge contact angles the shot; sliding the rod while kicking adds angle (pull shot).
- **Per-rod control (desktop, proposed):** number keys 1–4 select a single rod to slide alone; Space kicks all owned rods at once. Touch players use the unified slide + kick.
- **Kick timing matters:** a swing with nothing in reach lifts the row briefly (a real risk — the ball can roll through a lifted row); each rod has a short reset after a swing before it can swing again. Kick power grows with ball speed up to a cap (moving ball comes off a figure faster than a still one).
- **Goalie:** in single-player the goalie rod is player-controlled like the others; an auto-track option is NOT proposed (published games that tried auto-helpers report they make the game feel less like the player's hands — see moddb FOOSBALL notes).

## Timing (ESTIMATED — no reference recording exists)

- Kick swing duration: ~0.15–0.25 s from trigger to contact, with a ~0.3 s reset. ESTIMATED from digital-game descriptions ("a tap flicks the men up and they swing back down on their own").
- Ball speeds: rolling ball retains ~85% of speed off each wall bounce (per arthis.space description); top ball speed capped in code. ESTIMATED — to be tuned by playtest.
- Serve: ball placed at the middle figure of the serving 5-rod, 1 s settle, then live. ESTIMATED.
- Goal celebration: ~1.5 s freeze/celebration before re-serve. ESTIMATED.
- AI reaction: Easy ~0.8 s, Normal ~0.4 s, Hard ~0.15 s (PROPOSED values, to be tuned against a human).

## Collisions (INFERRED)

- Ball vs figures: the ball is a Rigidbody sphere; figures are kinematic colliders on sliding/rotating rods. Contact imparts velocity along the figure's swing direction plus a lateral component from the contact offset.
- Ball vs walls/goal mouth: walls are static colliders; the goal mouth is a trigger that registers a goal only when the ball fully crosses the line.
- Ball vs ball: n/a (single ball).
- Corner ramps (INFERRED from moddb FOOSBALL): sloped corners so a ball cannot die in a corner; a stalled ball is re-served after ~3.5 s.

## Game states (PROPOSED)

Menu → Mode select (vs AI / local 2-player) → Difficulty / match-length select → Countdown → Playing → Goal (celebration) → Playing … → Match End (win/lose panel) → Rematch / Menu. Pause overlay available during play. Serve state after each goal and at match start.

## Feedback, UI, sound (PROPOSED — no reference to match)

- HUD: score (large, both ends), match target (first to 5/10), shot-clock bar on the rod in possession, pause button, mute button.
- Feedback: goal burst + confetti at the scoring end, camera shake on hard shots, ball trail, kick "thock" sound, goal whistle/cheer, rod slide sound, UI clicks. Sounds are original/synthesized or licensed-free — no copied assets.
- Visual style: faithful ITSF table — wood cabinet, green pitch with white lines, chrome rods, red vs blue figures — with enhanced presentation polish (lighting, materials, shadows). Team colours PROPOSED red vs blue, owner call.

## Deviations from the physical game (PROPOSED, need owner approval)

1. Touch/mouse/keyboard controls replace hands on rod handles.
2. One unified slide moves all four rods together (physical play moves each rod independently); per-rod keys are the desktop compromise.
3. Possession time limits shown as a visible shot clock; the two-figure passing rule applies at serve only (not enforced mid-rally).
4. Dead-ball and off-table handling is automatic (no hands in the table).
5. No spinning is possible by construction — the kick swing is capped.
6. Match flow adds menus, difficulty levels, AI opponent, rematch — digital additions.

## v2.0 mandatory attachments

- RESEARCH_REPORT.md — attached (see docs/RESEARCH_REPORT.md).
- MOTION_VFX_SPEC.md — attached (see docs/MOTION_VFX_SPEC.md). Every effect timing is ESTIMATED, not frame-measured, because no reference recording exists. This is stated in that document.
- No recorded FPS vs engine FPS comparison is possible — no recording exists.

## Open questions for the owner

1. Landscape orientation confirmed? (Proposed: yes — the table is wide.)
2. Match length default: first to 5 single game, or best of 3? (Proposed: first to 5 single game, options for 10 and best-of-3.)
3. Enforce the 10 s / 15 s possession limits as a shot clock, or drop them for casual play? (Proposed: enforce, visible clock.)
4. Team colours / table theme: classic wood + green, or a branded look?
5. Local 2-player on one device: shared table with half-screen touch zones (proposed) — acceptable?
