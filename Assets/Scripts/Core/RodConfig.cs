using UnityEngine;

namespace Foosball
{
    /// <summary>One rod type's tuning (goalie / defence / midfield / attack).</summary>
    [CreateAssetMenu(fileName = "RodConfig", menuName = "Foosball/Rod Config")]
    public class RodConfig : ScriptableObject
    {
        [Header("Rod type")]
        public string rodName = "Midfield";
        public int figureCount = 5;

        [Header("Slide")]
        public float travelRange = 0.9f; // max |Z offset| from rest (figures stay inside the walls)
        public float maxSlideSpeed = 6f; // units/sec — cap so the ball cannot tunnel

        [Header("Kick")]
        public float swingArcDegrees = 120f; // capped arc — a 360 deg spin is impossible by construction
        public float reverseSwingArcDegrees = 105f; // anti-clockwise/backward swing, also capped
        public float swingSeconds = 0.18f;   // clockwise/forward swing duration
        public float reverseSwingSeconds = 0.16f; // anti-clockwise/backward swing duration
        public float resetSeconds = 0.3f;    // return to rest
        public float kickCooldownSeconds = 0.10f; // extra recovery after reset; mashing is not optimal
    }
}
