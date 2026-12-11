using UnityEngine;

namespace Foosball
{
    /// <summary>
    /// AI difficulty tuning (ScriptableObject — no hard-coded AI numbers).
    /// Easy tracks the ball's current Z with all rods together and often
    /// mistimes kicks. Normal/Hard anticipate the ball's trajectory,
    /// position each rod independently (goalie/defence guard the goal,
    /// midfield/attack press), react faster and aim tighter.
    /// </summary>
    [CreateAssetMenu(fileName = "AIDifficulty", menuName = "Foosball/AI Difficulty")]
    public class AIDifficulty : ScriptableObject
    {
        public string displayName = "Easy";
        public float reactionTime = 1.8f;    // seconds between AI decisions
        public float aimError = 0.35f;       // slide-target error, fraction of travel (0..1)
        public float kickMistiming = 0.45f;  // probability the AI skips a kick it should take
        public float firstShotDelay = 1.2f;  // delay before the AI acts after a serve
        public float maxSlideError = 0.5f;   // max Z error when aligning a figure to the ball

        [Header("Smarter play (Normal/Hard)")]
        [Tooltip("0 = track current ball Z only; 1 = fully lead the ball's predicted Z at each rod.")]
        [Range(0f, 1f)] public float anticipation = 0f;
        [Tooltip("Position each rod independently (defence guards, attack presses) instead of sliding all rods together.")]
        public bool perRodControl = false;
        [Tooltip("How strongly goalie/defence shadow the predicted ball line when the ball threatens (0..1).")]
        [Range(0f, 1f)] public float defensiveBias = 0f;
        [Tooltip("Extra forward reach (units) when deciding a kick is on.")]
        public float kickReachBonus = 0f;
    }
}
