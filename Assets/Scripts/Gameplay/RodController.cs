using UnityEngine;

namespace Foosball
{
    /// <summary>
    /// One foosball rod: a kinematic Rigidbody that slides along the table
    /// width (Z) and swings its figures through a capped arc to kick.
    /// Slide and kick are applied ONLY through RodCommands (GameManager
    /// pipeline) — this component never reads input. Figures are compound
    /// BoxColliders of this rod's Rigidbody, so physics pushes the ball
    /// when a swinging figure sweeps it; BallController adds the explicit
    /// kick impulse on contact.
    ///
    /// Structure (built by SceneBuilder): Rod root (this component +
    /// Rigidbody, positioned at the rod's X) → RodMesh (visual cylinder +
    /// handles) + SwingPivot (rotates about Z at the rod axis height) →
    /// Foosman children (visual + BoxCollider each).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class RodController : MonoBehaviour
    {
        [Header("Identity (set by SceneBuilder)")]
        public int rodIndex;   // 0..7 (X order: -5.25 .. +5.25)
        public int ownerSide;  // 0 = Player1 (red), 1 = Player2 (blue)
        public RodConfig config;

        [Header("Scene refs (wired by SceneBuilder)")]
        public Transform swingPivot; // rotates about Z; figures hang from it
        public Transform[] figures = new Transform[0];

        public int OwnerSide => ownerSide;
        /// <summary>Human control sensitivity multiplier (settings); 1 for AI rods. Set by GameManager.</summary>
        public float slideSpeedMultiplier = 1f;
        public bool IsSwinging => _swingState == SwingState.Swinging;
        /// <summary>Last accepted kick direction: +1 clockwise/forward, -1 anti-clockwise/reverse.</summary>
        public int CurrentKickDirection { get; private set; } = (int)KickDirection.Clockwise;
        public bool IsKickCoolingDown => _cooldownTimer > 0f;
        public float SlideFraction { get; private set; }
        public float CurrentSlideOffset => _slideOffset;

        /// <summary>+1 = this rod's figures swing toward +X (Player1 attacks +X), -1 toward -X.</summary>
        public int AttackDirection => ownerSide == 0 ? 1 : -1;

        enum SwingState { Idle, Swinging, Resetting }

        Rigidbody _rb;
        SwingState _swingState = SwingState.Idle;
        float _swingTimer;
        float _cooldownTimer;
        float _slideOffset;       // current Z offset from rest
        float _targetSlideOffset; // desired Z offset

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.isKinematic = true;
            _rb.useGravity = false;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        }

        void FixedUpdate()
        {
            // Slide: move toward the target offset at the capped speed.
            if (config != null)
            {
                float maxStep = config.maxSlideSpeed * Mathf.Max(0.1f, slideSpeedMultiplier) * Time.fixedDeltaTime;
                float next = Mathf.MoveTowards(_slideOffset, _targetSlideOffset, maxStep);
                if (!Mathf.Approximately(next, _slideOffset))
                {
                    _slideOffset = next;
                    Vector3 p = _rb.position;
                    p.z = _slideOffset; // root rest Z is 0; offset IS the Z
                    _rb.MovePosition(p);
                }
            }

            if (_cooldownTimer > 0f)
                _cooldownTimer = Mathf.Max(0f, _cooldownTimer - Time.fixedDeltaTime);

            // Kick swing state machine (explicit rotation update — gameplay
            // state stays separate from any render tween). Clockwise is the
            // owner's attacking swing; anti-clockwise reverses the signed
            // arc. Both are capped well below a full turn.
            if (_swingState == SwingState.Idle || config == null) return;
            _swingTimer += Time.fixedDeltaTime;
            float arcDegrees = CurrentKickDirection < 0
                ? config.reverseSwingArcDegrees
                : config.swingArcDegrees;
            float arc = arcDegrees * AttackDirection * CurrentKickDirection;
            if (_swingState == SwingState.Swinging)
            {
                float swingSeconds = CurrentKickDirection < 0
                    ? config.reverseSwingSeconds
                    : config.swingSeconds;
                float t = Mathf.Clamp01(_swingTimer / Mathf.Max(0.01f, swingSeconds));
                // Fast out (ease-out quad) to the full arc.
                float eased = 1f - (1f - t) * (1f - t);
                SetSwingAngle(arc * eased);
                if (t >= 1f)
                {
                    _swingState = SwingState.Resetting;
                    _swingTimer = 0f;
                }
            }
            else // Resetting — springy return to rest.
            {
                float t = Mathf.Clamp01(_swingTimer / config.resetSeconds);
                float eased = t * t * (3f - 2f * t); // smoothstep
                SetSwingAngle(arc * (1f - eased));
                if (t >= 1f)
                {
                    _swingState = SwingState.Idle;
                    _cooldownTimer = Mathf.Max(0f, config.kickCooldownSeconds);
                    SetSwingAngle(0f);
                }
            }
        }

        void SetSwingAngle(float degrees)
        {
            if (swingPivot == null) return;
            swingPivot.localRotation = Quaternion.Euler(0f, 0f, degrees);
        }

        /// <summary>Slide target as a fraction of travel (-1..1). Applied on the fixed step.</summary>
        public void ApplySlideFraction(float fraction)
        {
            if (config == null) return;
            SlideFraction = Mathf.Clamp(fraction, -1f, 1f);
            _targetSlideOffset = SlideFraction * config.travelRange;
        }

        /// <summary>
        /// Start a kick swing in the requested direction (ignored while
        /// swinging, resetting, or in the short recovery cooldown).
        /// +1 = clockwise/forward for this rod's owner; -1 =
        /// anti-clockwise/reverse.
        /// </summary>
        public void Kick(int kickDirection = (int)KickDirection.Clockwise)
        {
            if (_swingState != SwingState.Idle || _cooldownTimer > 0f) return;
            CurrentKickDirection = kickDirection < 0
                ? (int)KickDirection.AntiClockwise
                : (int)KickDirection.Clockwise;
            _swingState = SwingState.Swinging;
            _swingTimer = 0f;
            // Kick impulse: if the ball is in reach of a figure on this rod,
            // the swing strikes it NOW, at swing start. (Not in
            // OnCollisionEnter: a callback runs inside the physics step and
            // the solver's ejection overwrites any velocity set there — the
            // swinging foot overlaps the resting ball and pops it UP instead
            // of forward. Applying here, while the foot is still at rest and
            // the ball is clear of it, lets the ball outrun the foot: the
            // ball is 0.36 ahead and moving 6.5 u/s, the foot gains only
            // ~0.13 over the whole 0.18 s swing, so it never catches it.
            // Stationary figures still block the ball by physics collision.)
            TryKickBall(CurrentKickDirection);
        }

        /// <summary>Z position of the figure nearest to a given Z (for AI alignment).</summary>
        public float ClosestFigureZ(float z)
        {
            if (figures == null || figures.Length == 0) return 0f;
            float best = figures[0].position.z;
            float bestDist = Mathf.Abs(best - z);
            for (int i = 1; i < figures.Length; i++)
            {
                if (figures[i] == null) continue;
                float d = Mathf.Abs(figures[i].position.z - z);
                if (d < bestDist) { bestDist = d; best = figures[i].position.z; }
            }
            return best;
        }

        /// <summary>Can any figure on this rod reach the ball's Z (within one figure width + ball radius)?</summary>
        public bool CanReach(float ballZ, float ballRadius)
        {
            if (figures == null) return false;
            foreach (var f in figures)
            {
                if (f == null) continue;
                if (Mathf.Abs(f.position.z - ballZ) < 0.35f + ballRadius) return true;
            }
            return false;
        }

        /// <summary>
        /// Strike the ball if it is on the striking side of this rod and
        /// within reach of a figure. The impulse follows the foot's swing
        /// direction: clockwise strikes toward the opponent goal;
        /// anti-clockwise strikes backward at a softer pass/trap speed.
        /// Lateral aim comes from the ball's offset against the nearest
        /// figure's foot and mirrors with the striking face.
        /// </summary>
        void TryKickBall(int kickDirection)
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Ball == null || gm.ballConfig == null || gm.tableConfig == null) return;
            Vector3 bp = gm.Ball.transform.position;
            float strikeDir = AttackDirection * (kickDirection < 0 ? -1f : 1f);
            // Ball must be in front of the swinging foot, whichever way the
            // foot is travelling, within reach along the pitch.
            float relX = (bp.x - transform.position.x) * strikeDir;
            if (relX < -0.2f || relX > 0.6f) return;
            // ...and within reach of a figure along the rod (z).
            if (!CanReach(bp.z, gm.tableConfig.ballRadius)) return;
            float nearestZ = ClosestFigureZ(bp.z);
            float lateral = Mathf.Clamp((bp.z - nearestZ) / 0.22f, -1f, 1f) * (kickDirection < 0 ? -1f : 1f);
            var cfg = gm.ballConfig;
            float speed = cfg.kickBaseSpeed * (kickDirection < 0
                ? Mathf.Clamp(cfg.reverseKickSpeedFactor, 0.1f, 1f)
                : 1f);
            gm.Ball.ApplyKickVelocity(new Vector3(
                strikeDir * speed, cfg.kickUpBias, lateral * cfg.kickLateralFactor));
        }

        public RodSnapshot CaptureSnapshot()
        {
            return new RodSnapshot
            {
                rodIndex = rodIndex,
                slideOffset = _slideOffset,
                swingAngle = swingPivot != null ? swingPivot.localEulerAngles.z : 0f,
                swinging = _swingState != SwingState.Idle
            };
        }

        /// <summary>
        /// Come to rest smoothly: slide target back to centre and let any
        /// swing finish its reset, ending upright (match end / quit).
        /// FixedUpdate keeps running outside Playing, so rods settle.
        /// </summary>
        public void ComeToRest()
        {
            SlideFraction = 0f;
            _targetSlideOffset = 0f;
            if (_swingState == SwingState.Swinging)
            {
                _swingState = SwingState.Resetting;
                _swingTimer = 0f;
            }
            else if (_swingState == SwingState.Idle)
            {
                SetSwingAngle(0f);
            }
        }

        /// <summary>Reset to rest (used when staging the scene for screenshots).</summary>
        public void ResetToRest()
        {
            _slideOffset = 0f;
            _targetSlideOffset = 0f;
            SlideFraction = 0f;
            _swingState = SwingState.Idle;
            _cooldownTimer = 0f;
            CurrentKickDirection = (int)KickDirection.Clockwise;
            SetSwingAngle(0f);
            var p = transform.position;
            p.z = 0f;
            transform.position = p;
        }
    }
}
