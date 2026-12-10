using UnityEngine;

namespace Foosball
{
    /// <summary>AI difficulty: reaction time + aim error + kick mistiming.</summary>
    [CreateAssetMenu(fileName = "AIDifficulty", menuName = "Foosball/AI Difficulty")]
    public class AIDifficulty : ScriptableObject
    {
        public string displayName = "Easy";
        public float reactionTime = 3f;      // seconds between AI decisions
        public float aimError = 0.35f;       // slide-target error, fraction of travel (0..1)
        public float kickMistiming = 0.45f;  // probability the AI skips a kick it should take
        public float firstShotDelay = 2.5f;  // delay before the AI acts after a serve
        public float maxSlideError = 0.5f;   // max Z error when aligning a figure to the ball
    }
}
