# Game research report — Foosball 3D

Game name/version/platform: Foosball 3D / new project, no released version / Unity 6000.0.85f2 LTS, URP 17.0.4, WebGL target.
Provided links/videos: NONE. No reference photo, video, store link or gameplay recording was supplied by the owner. (Unlike Sling Puck 3D, which had a board photo.)
Research performed: 2026-12-10, browser search (4 query rounds + 1 targeted ITSF query). No live-browser visits; sources quoted from search results.
Official sources: ITSF (International Table Soccer Federation) — "ITSF Rules" short version, hosted at s3.tablesoccer.org (quoted in search results; full Standard Matchplay Rules v2.0, Dec 2023, cited by secondary sources but the PDF itself was not fetched).
Additional gameplay evidence: secondary rules guides (workouthq.org, packeroo.com, bestgameroomtables.com, playkeep.app, fb.casperj.dk), dimension guides (buzzle.com, libertygames.co.uk, upgradedhome.com, mancaveinsider.com, sportsos.co.in), and digital foosball games (mockflow.com, gamenightcentral.net, moddb.com FOOSBALL web game, dev-tools.co.in, arthis.space, Stinger Foosball League).
Unavailable/blocked sources: owner-supplied reference media (none exists); ITSF full rulebook PDF (URL known via search text, not fetched); ITSF official table-spec sheet (not retrieved directly — dimensions corroborated across secondary sources instead); no gameplay video of any specific digital foosball title was frame-analyzed.

## Evidence table (claim | source | timestamp/page | status | confidence)

| Claim | Source | Status | Confidence |
|---|---|---|---|
| ITSF founded 2002, world governing body for table soccer | playkeep.app; buzzle.com | OBSERVED | High |
| ITSF short rules: coin toss, winner picks kick-off or side | s3.tablesoccer.org ITSF Rules short version (PDF, quoted in search) | OBSERVED | High |
| Kick-off from middle figure of the 5-rod; server asks "Ready?"; ball passed via a second figure | s3.tablesoccer.org; packeroo.com; bestgameroomtables.com | OBSERVED | High |
| After every restart the ball must touch at least two figures before advancing to another rod | s3.tablesoccer.org; bestgameroomtables.com | OBSERVED | High |
| Spinning (rod rotating >360° before/after contact) is illegal; opponent restarts from 5-rod | s3.tablesoccer.org; workouthq.org; packeroo.com | OBSERVED | High |
| Jarring (slamming/shaking the table) is illegal | workouthq.org; playkeep.app | OBSERVED | High |
| Possession limits: 10 s on the 5-rod, 15 s on other rods (goalie + 2-rod count as one) | s3.tablesoccer.org; workouthq.org; playkeep.app | OBSERVED | High |
| Goal counts from any rod/figure; a ball that enters the goal and bounces out still counts | s3.tablesoccer.org; packeroo.com; workouthq.org | OBSERVED | High |
| Team scored upon serves next; ball off the table goes to opponent's 2-rod | s3.tablesoccer.org; workouthq.org; packeroo.com | OBSERVED | High |
| Two 30-second timeouts per set; only the player in possession may call one while ball is in play | s3.tablesoccer.org; foosball-elosystem GAME_RULES.md (GitHub) | OBSERVED | High |
| Dead ball (stops, unreachable by any figure) is re-served, generally by the team that last served / nearest defender | workouthq.org; fb.casperj.dk; foosball-elosystem GAME_RULES.md | OBSERVED | High |
| Playing field 110–120 cm long × 64–70 cm wide (ITSF spec, ±2 mm) | playheemskerk.com (ITSF spec table) | OBSERVED | High |
| Typical full-size playfield ~120 × 70 cm; Garlando 120 × 70.5 cm, Bonzini 111 × 68 cm | libertygames.co.uk; mancaveinsider.com | OBSERVED | High |
| Cabinet ~142 cm long × 76 cm wide × ~90 cm high; rod spacing ~15 cm | libertygames.co.uk; playheemskerk.com | OBSERVED | High |
| 8 rods, 4 per side; formation 1 goalie – 2 defence – 5 midfield – 3 attack; 11 figures per side, 22 total | workouthq.org; playkeep.app; mancaveinsider.com; libertygames.co.uk | OBSERVED | High |
| Rod diameter 15.9 mm (±0.1 mm) ITSF spec; ~16 mm hollow chromed steel | playheemskerk.com; mancaveinsider.com | OBSERVED | High |
| Ball 34–36 mm diameter, ~18.5–22 g depending on brand/material | playkeep.app; mancaveinsider.com; argmac.com | OBSERVED | High |
| Standard game: first to 5 goals; casual play also first to 10; match usually best of 3 or best of 5 games | packeroo.com; fb.casperj.dk; workouthq.org; playkeep.app | OBSERVED | High |
| Deuce: at 4–4 the game continues until one team leads by 2 | foosball-elosystem GAME_RULES.md (GitHub) | OBSERVED | Medium (tournament-specific) |
| ITSF Standard Matchplay Rules current version is v2.0, Dec 2023 | packeroo.com | OBSERVED | Medium (single source) |
| ITSF Classic Matchplay variant (Dec 2025): kick-offs from goalie rod, 10 s limit on all rods | bestgameroomtables.com | OBSERVED | Low–Medium (single source, very new variant; NOT adopted in this design) |
| Goal mouth dimensions | CONFLICT — see below | UNKNOWN | Low |
| Digital foosball common controls: all your rods slide together following pointer/drag; kick via tap/click/Space/swipe-up | mockflow.com; gamenightcentral.net; dev-tools.co.in; moddb.com | OBSERVED | High |
| Digital foosball per-rod selection via keys (1–4 / 7–0) or tapping a rod | gamenightcentral.net | OBSERVED | Medium |
| Digital foosball: single-slider variant where all rods share one control | arthis.space | OBSERVED | Medium (noted as a deviation, not proposed) |
| Digital foosball: AI difficulty tiers (Easy/Medium/Hard/Extreme); bot predicts ball crossing point | dev-tools.co.in; villagegamer.net (Stinger) | OBSERVED | High |
| Digital foosball: top-down camera; corner ramps so dead-corner balls roll back into play | moddb.com (FOOSBALL web game) | OBSERVED | Medium |
| Digital foosball: kick power from swing-arc timing; mistimed contact halves ball speed | arthis.space; moddb.com | OBSERVED | Medium |
| Digital foosball: first to 3 or 5 in casual digital games | gamenightcentral.net (first to 3); dev-tools.co.in (first to 5) | OBSERVED | High |

## Conflicting versions

- **Goal mouth size:** buzzle.com gives 8.375 × 3 in (~21.3 × 7.6 cm); sportsos.co.in gives 18 × 12 cm; a regulation-size guide (storage.googleapis.com) gives 4⅛ × 1¾ in (~10.5 × 4.4 cm). These cannot all describe the same table style. Resolution adopted for design: goal mouth ~21 cm wide × 8 cm high at the 120 × 70 cm playfield scale, flagged as an estimate to confirm by playtest feel, not by authority. Marked UNKNOWN.
- **Ball off the table:** ITSF short rules say the ball goes to the opponent at the 2-rod; packeroo's comparison table says the team that did not play it off restarts from its goalie rod. Both agree the offending side loses the ball; the restart rod differs. Digital adaptation: re-serve to the non-offending side's defence (2-rod) — the ITSF short-version wording. Flagged in GDD.
- **Match format:** no single ITSF-mandated format — the Standard Matchplay Rules leave game/match length to each tournament. First to 5 per game and best of 3 games is the common tournament shape; casual play is first to 5 or 10 in a single game. The design proposes first to 5 (single game) as default with first-to-10 and best-of-3 as options, for owner approval.
- **Kick-off rod:** standard rules use the 5-rod; the Dec 2025 Classic Matchplay variant moves kick-offs to the goalie rod. Design follows the standard 5-rod serve.

## Reference priority and constraints

1. ITSF short rules (official) are the authority for rules, fouls, serve and time limits.
2. ITSF spec dimensions (110–120 × 64–70 cm playfield) are the authority for table proportions; the design scales them to a 120 × 70 cm reference table.
3. Digital-game conventions (slide-together + kick) are the authority for controls — the physical game has no touch analogue, so controls are an adaptation, not a copy.
4. No owner-supplied reference exists, so there is no visual target to match pixel-for-pixel; the visual target is "a standard ITSF-style table, faithfully proportioned, with enhanced presentation polish" (see GDD, fidelity mode — PROPOSED).

## Open questions

1. Goal mouth exact size (conflict above) — owner/playtest call.
2. Should the digital game enforce the 10 s / 15 s possession limits and the two-figure passing rule, or simplify them away? (Proposed: enforce possession timer as a visible shot clock; two-figure rule simplified to serve-only. Owner call.)
3. Local 2-player on one device: split-screen halves vs shared table with two control zones? (Proposed: shared table, each player's touch zone is their own half. Owner call.)
4. Team colours / table theme (classic wood + green pitch vs branded look)? Owner call.
