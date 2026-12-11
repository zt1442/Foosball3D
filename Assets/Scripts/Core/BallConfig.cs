using UnityEngine;

namespace Foosball
{
    /// <summary>Ball physics tuning. One asset, edited in the Inspector.</summary>
    [CreateAssetMenu(fileName = "BallConfig", menuName = "Foosball/Ball Config")]
    public class BallConfig : ScriptableObject
    {
        [Header("Rigidbody")]
        public float mass = 1f;
        public float drag = 0.12f;
        public float angularDrag = 0.5f;
        public float bounciness = 0.55f;
        public float wallFriction = 0.05f;

        [Header("Speeds (units/sec)")]
        public float maxSpeed = 14f;
        public float restVelocity = 0.15f; // below this the ball counts as still

        [Header("Kick (explicit impulse on figure contact during a swing)")]
        public float kickBaseSpeed = 6.5f;   // straight centre-foot contact
        public float kickLateralFactor = 3.5f; // extra sideways speed from contact offset on the foot
        public float kickUpBias = 0.08f;     // small upward component so the ball lifts off the foot cleanly
        public float reverseKickSpeedFactor = 0.72f; // backward pass/trap strike is deliberately softer than a shot
        public float impactSoundThreshold = 2.5f; // relative velocity that counts as a hard impact
    }
}
