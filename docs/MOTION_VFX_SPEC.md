# Motion and VFX specification — Foosball 3D

Reference filename, resolution, timebase, encoded FPS: **NONE — no reference recording was supplied by the owner.** There is no video to analyze. Every duration, speed and easing value below is ESTIMATED from the ITSF rules and published digital-foosball descriptions, and must be tuned by live playtest after the vertical slice. Do not present these numbers as measured.
Target engine/version/pipeline/device: Unity 6000.0.85f2 LTS, URP 17.0.4, WebGL, landscape desktop + mobile browsers.

## Event inventory

| ID | Action | Start/end frame/time | Object | Path | Duration | Easing | Trail | Particles | Flash | Audio | Confidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| EV-01 | Rod slide | Input drag → rod reaches pointer | Rod (all 4 of one side, or 1 selected rod) | Linear along table width, clamped to travel range | Follows pointer (EST. max slide speed ~1.5 m/s in table units) | Linear, no easing (direct control) | None | None | None | Soft slide sound while moving | ESTIMATED |
| EV-02 | Kick swing | Tap/click/Space → contact → reset | Rod figures | Rotation arc ~120° forward, then return to rest | Swing ~0.15–0.25 s; reset ~0.3 s (ESTIMATED) | Fast out, springy return | None | None | None | "Thock" on contact | ESTIMATED |
| EV-03 | Ball roll | Continuous while in play | Ball | Straight lines + wall bounces; retains ~85% speed per bounce (ESTIMATED) | Continuous | n/a (physics) | TrailRenderer, short fading trail | None | None | Rolling hum (very low) / bounce click | ESTIMATED |
| EV-04 | Ball kicked | Figure contact | Ball | Direction = swing direction + lateral offset from contact point on foot | Instant velocity change | n/a (physics impulse) | Trail brightens briefly | None | None | "Thock" (same as EV-02 contact) | ESTIMATED |
| EV-05 | Goal | Ball fully crosses goal line | Ball + goal | Ball enters net, decelerates in net | ~0.5 s ball settle | Ease-out in net | Trail ends | Burst (≤40 particles) + confetti at scoring end | Goal flash on scoring side | Whistle + cheer | ESTIMATED |
| EV-06 | Goal celebration | After EV-05 | Whole table | Camera slight push-in on scoring end | ~1.5 s freeze/celebration, then re-serve | Ease in/out | None | Confetti continues | None | Cheer loop fades | ESTIMATED |
| EV-07 | Serve | After goal / match start | Ball | Placed at middle figure of serving 5-rod, 1 s settle, then live | ~1 s settle | n/a | None | None | Serve indicator pulse | Soft whistle | ESTIMATED |
| EV-08 | Dead-ball re-serve | Ball stalled >3.5 s | Ball | Ball fades/lifts to serving rod | ~0.5 s | Ease in/out | None | Small puff | None | Soft click | ESTIMATED |
| EV-09 | Camera shake | Hard shot / goal | CameraRig | Small positional shake, decaying | ~0.3 s | Decay | None | None | None | (synced to EV-04/EV-05 audio) | ESTIMATED |
| EV-10 | Match win | Final goal | Whole table | Confetti rain over the table | ~3 s | n/a | None | Confetti (≤60 particles) | Winner panel slide-in | Cheer + win jingle | ESTIMATED |

## Event implementation decisions

| ID | Candidate techniques | Chosen Unity component/package | Why | Prefab path | Inspector settings | Trigger/reset | Risks |
|---|---|---|---|---|---|---|---|
| EV-01 | Transform lerp; Rigidbody MovePosition; direct transform set | Kinematic Rigidbody + MovePosition in FixedUpdate | Physics-safe (ball collides with moving figures correctly); no per-frame position override | Assets/Prefabs/Gameplay/Rod.prefab | Slide speed cap, travel clamp from RodConfig | Input event; stops on release | Too-fast slide can tunnel the ball — cap speed, use continuous collision on ball |
| EV-02 | Animator; AnimationCurve; explicit rotation update | Explicit rotation update in FixedUpdate (driven by RodController state machine) | Gameplay state must stay separate from render tween; swing timing is a rules value | Assets/Prefabs/Gameplay/Rod.prefab | Swing arc ~120°, swing time, reset time from RodConfig | Kick command; auto-return; locked during reset | Swing that is too slow feels unresponsive; too fast looks like spinning — tune by playtest |
| EV-03 | TrailRenderer; LineRenderer | TrailRenderer on Ball prefab | Continuous world-space trail behind a moving tip | Assets/Prefabs/Gameplay/Ball.prefab | Trail time ~0.25 s, width taper | Always on while ball speed > threshold | Trail can look messy at high speed — cap width |
| EV-04 | Physics impulse; scripted velocity set | Rigidbody.AddForce impulse at contact (figure collider callback) | Realistic deflection; keeps physics authoritative | (Ball Rigidbody; Rod colliders) | Impulse scale + lateral factor from BallConfig | Figure–ball collision during swing | Contact offset math must be verified by playtest |
| EV-05 | ParticleSystem; VFX Graph | ParticleSystem (Burst.prefab) | Simple/mobile-friendly; VFX Graph overkill for WebGL | Assets/Prefabs/VFX/Burst.prefab | ≤40 particles, 0.6 s lifetime, team colour | Goal trigger; pooled, reset on return | Oversized bursts can obscure the table (Sling Puck lesson: probe-measure the cloud) |
| EV-06 | ParticleSystem confetti | ParticleSystem (Confetti.prefab) | Same as EV-05 | Assets/Prefabs/VFX/Confetti.prefab | ≤60 particles, gravity, 2 s lifetime | Match win; pooled | Confetti over the UI — spawn in world space behind the panel |
| EV-07 | Scripted reposition; fade | Reposition + 1 s settle (ball held by serve figure) | Serve is a rules state, not an effect | (Ball; ServeManager) | Settle time 1 s | Serve state entry | Ball must not be kickable during settle |
| EV-08 | Fade out/in; lift | Fade + reposition to serving rod | Clear, non-jarring reset | (Ball; ServeManager) | Stall threshold 3.5 s | Stall timer expiry | False positives if the ball is merely slow — threshold is a tuning value |
| EV-09 | Cinemachine Impulse; scripted shake | Scripted CameraRig shake (no Cinemachine — not installed) | No extra package; full control of magnitude | (CameraRig in Game.unity) | Amplitude by shot power, decay 0.3 s | Hard shot / goal | Shake must not cause motion sickness — small amplitude, short duration |
| EV-10 | ParticleSystem; UI animation | ParticleSystem confetti + UI panel slide (Animator) | Matches EV-06; panel is scene-authored UI | Assets/Prefabs/VFX/Confetti.prefab | As EV-06, longer emission | MatchEnd phase entry | Keep confetti behind the panel |

## Unknowns and assumptions

- No reference recording exists: all durations/speeds are ESTIMATED and are tuning values, not measured facts.
- Ball top speed, kick impulse scale, slide speed cap, swing arc and reset time are all placeholders pending the vertical-slice playtest.
- Goal burst/confetti visual size must be probe-measured after implementation (Sling Puck lesson: runtime particle size follows the effect call, not just the prefab YAML).
- Audio is original/synthesized; no reference audio exists to match.
- Camera angle is PROPOSED top-down with a slight tilt (digital-foosball convention) — owner call; a lower 3D angle is possible but risks the ball disappearing behind rods.

## Acceptance tolerances (PROPOSED, not agreed — owner to approve)

- Kick must feel responsive: input-to-contact latency under ~100 ms on desktop browsers (to be measured, not assumed).
- Ball must never tunnel through a figure or wall at max speed (continuous collision detection on the ball).
- Goal must register exactly when the ball fully crosses the line, including bounce-out goals.
- No effect may obscure the ball or the rods for more than ~0.5 s.
- Frame-time budget: 60 FPS desktop / 30 FPS mobile minimum, measured on a real device — UNVERIFIED until a browser playtest.
