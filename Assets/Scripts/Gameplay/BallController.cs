using UnityEngine;

namespace Foosball
{
    /// <summary>
    /// The ball: a sphere with real 3D physics (Rigidbody + low-friction
    /// Physics Material, continuous collision detection so it never tunnels
    /// through a figure or wall at max speed). Reports figure touches and
    /// impacts to the core via GameManager / GameEvents; the ball itself
    /// never decides scores or wins.
    ///
    /// Kick impulse: when a figure collider hits the ball WHILE its rod is
    /// swinging, an explicit impulse is applied — direction from the swing,
    /// lateral component from the contact offset on the foot. Physics
    /// collisions alone handle bounces off stationary figures and walls.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class BallController : MonoBehaviour
    {
        public int TouchesSinceServe { get; private set; }
        public int LastTouchedBy { get; private set; } = -1;
        public int LastTouchedRod { get; private set; } = -1;
        public Vector3 Velocity => _rb != null ? _rb.linearVelocity : Vector3.zero;
        public bool IsStill => _rb != null && _rb.linearVelocity.magnitude < GameManager.Instance.ballConfig.restVelocity;

        Rigidbody _rb;
        TrailRenderer _trail;
        bool _held;

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _trail = GetComponent<TrailRenderer>();
        }

        void EnsureRefs()
        {
            // Awake does not run for objects placed in edit mode (screenshot
            // staging), so fetch lazily.
            if (_rb == null) _rb = GetComponent<Rigidbody>();
            if (_trail == null) _trail = GetComponent<TrailRenderer>();
        }

        void FixedUpdate()
        {
            if (_rb == null) return;
            // Speed cap.
            var cfg = GameManager.Instance.ballConfig;
            if (_rb.linearVelocity.magnitude > cfg.maxSpeed)
                _rb.linearVelocity = _rb.linearVelocity.normalized * cfg.maxSpeed;
            // Ball-pop cap: the solver can eject the ball upward in a
            // pile-up; real foosballs stay on the pitch. Cap the rise just
            // above rest so overlaps can still separate.
            // Cap upward velocity so a foot graze cannot lob the ball in a
            // big arc — kicks stay low and on the pitch.
            var vel = _rb.linearVelocity;
            if (vel.y > 1.0f) { vel.y = 1.0f; _rb.linearVelocity = vel; }
            float maxY = GameManager.Instance.tableConfig.ballRadius + 0.18f;
            if (transform.position.y > maxY)
            {
                var p = transform.position;
                p.y = maxY;
                transform.position = p;
                var v = _rb.linearVelocity;
                if (v.y > 0f) { v.y = 0f; _rb.linearVelocity = v; }
            }
            if (_trail != null) _trail.emitting = _rb.linearVelocity.magnitude > 1.5f;
        }

        void OnCollisionEnter(Collision collision)
        {
            var foosman = collision.collider.GetComponent<Foosman>();
            if (foosman != null && foosman.rod != null)
            {
                // Figure contact: credit the touch, reset the shot clock.
                // (The kick itself is NOT applied here: see RodController —
                // a collision callback runs inside the physics step and the
                // solver's ejection overwrites any velocity set there. The
                // kick is a reach-checked impulse applied when the swing
                // starts, so the ball is already moving before the foot
                // sweeps through its rest position.)
                TouchesSinceServe++;
                LastTouchedBy = foosman.rod.ownerSide;
                LastTouchedRod = foosman.rod.rodIndex;
                GameManager.Instance.NotifyBallTouched(LastTouchedBy, LastTouchedRod);
            }

            float strength = collision.relativeVelocity.magnitude;
            if (strength > GameManager.Instance.ballConfig.impactSoundThreshold)
            {
                Vector3 pos = collision.contacts.Length > 0 ? collision.contacts[0].point : transform.position;
                GameEvents.RaiseBallImpacted(pos, Mathf.Clamp01(strength / 10f));
            }
        }

        /// <summary>
        /// Apply a kick velocity (called by RodController when a swing
        /// starts and the ball is in reach). Sets the velocity directly —
        /// the caller runs in the fixed-step command pipeline, before the
        /// physics step, so the solver cannot overwrite it, and the ball is
        /// already moving before the foot sweeps through its rest position.
        /// </summary>
        public void ApplyKickVelocity(Vector3 velocity)
        {
            EnsureRefs();
            if (_rb == null) return;
            _rb.linearVelocity = velocity;
            GameEvents.RaiseBallKicked(transform.position);
        }

        /// <summary>Place the ball for a serve and hold it kinematic until ReleaseServe.</summary>
        public void ServeTo(Vector3 pos)
        {
            EnsureRefs();
            _held = true;
            // Zero the velocities BEFORE making the body kinematic:
            // setting linear/angular velocity on a kinematic Rigidbody logs
            // a Unity error ("Setting ... velocity of a kinematic body is
            // not supported") on every serve.
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            _rb.isKinematic = true;
            transform.position = pos;
            transform.rotation = Quaternion.identity;
            TouchesSinceServe = 0;
            SetTrail(false);
        }

        /// <summary>The serve placement counts as the first of the two ITSF figure touches.</summary>
        public void RegisterServeTouch(int side, int rodIndex)
        {
            TouchesSinceServe = 1;
            LastTouchedBy = side;
            LastTouchedRod = rodIndex;
        }

        public void ReleaseServe()
        {
            EnsureRefs();
            _held = false;
            _rb.isKinematic = false;
            _rb.linearVelocity = Vector3.zero;
            SetTrail(true);
        }

        /// <summary>Park the ball at centre for the menu backdrop.</summary>
        public void ResetToCentre()
        {
            EnsureRefs();
            _held = false;
            _rb.isKinematic = false;
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            transform.position = new Vector3(0f, GameManager.Instance.tableConfig.ballRadius, 0f);
            transform.rotation = Quaternion.identity;
            TouchesSinceServe = 0;
            LastTouchedBy = -1;
            LastTouchedRod = -1;
            SetTrail(false);
        }

        void SetTrail(bool on)
        {
            if (_trail != null) { _trail.enabled = on; _trail.Clear(); }
        }

        public BallSnapshot CaptureSnapshot()
        {
            return new BallSnapshot
            {
                position = transform.position,
                velocity = Velocity,
                lastTouchedBy = LastTouchedBy,
                lastTouchedRod = LastTouchedRod,
                touchesSinceServe = TouchesSinceServe
            };
        }
    }
}
