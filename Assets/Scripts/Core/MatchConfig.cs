using UnityEngine;

namespace Foosball
{
    /// <summary>Match setup chosen on the mode-select screen.</summary>
    [CreateAssetMenu(fileName = "MatchConfig", menuName = "Foosball/Match Config")]
    public class MatchConfig : ScriptableObject
    {
        public int targetScore = 5;   // first to this many goals wins the game
        public bool bestOfThree = false; // M3 — not implemented in the M2 vertical slice
    }
}
