using UnityEngine;

namespace Foosball
{
    /// <summary>
    /// Juice, all driven by GameEvents (never by gameplay code directly):
    /// pooled ParticleSystem bursts on goals / match wins / hard impacts.
    /// The bursts are pre-placed ParticleSystems under a pre-placed
    /// FxPool transform in the scene (wired in the Inspector) — nothing is
    /// created at runtime. Pool of 16: worst case is the winning goal's 3
    /// bursts + 5 confetti on a match win + 2 impact puffs alive at once,
    /// plus margin (10 was exhausted in QA run 6).
    /// Burst sizes are kept small on purpose (Sling Puck lesson: runtime
    /// particle size tracks the size argument 1:1 — oversized clouds
    /// obscure the table).
    /// </summary>
    public class Fx : MonoBehaviour
    {
        [Header("Scene refs (wired in the Inspector)")]
        [Tooltip("16 pre-placed Burst ParticleSystems, children of poolParent.")]
        public ParticleSystem[] burstSystems = new ParticleSystem[16];
        [Tooltip("Pre-placed empty Transform that parents the burst systems in the scene.")]
        public Transform poolParent;

        ParticlePool _pool;
        float _lastImpactBurstTime;

        void Awake()
        {
            if (burstSystems == null || burstSystems.Length == 0)
            {
                Debug.LogError("Fx: burstSystems is empty — wire the pre-placed Burst ParticleSystems in the Inspector.");
                return;
            }
            for (int i = 0; i < burstSystems.Length; i++)
                if (burstSystems[i] == null)
                    Debug.LogError("Fx: burstSystems[" + i + "] is not wired in the Inspector.");
            if (poolParent == null)
                Debug.LogError("Fx: poolParent is not wired in the Inspector (pre-placed FxPool transform).");
            _pool = new ParticlePool(burstSystems);
        }

        void OnEnable()
        {
            GameEvents.GoalScored += OnGoalScored;
            GameEvents.MatchWon += OnMatchWon;
            GameEvents.BallImpacted += OnBallImpacted;
        }

        void OnDisable()
        {
            GameEvents.GoalScored -= OnGoalScored;
            GameEvents.MatchWon -= OnMatchWon;
            GameEvents.BallImpacted -= OnBallImpacted;
        }

        void OnGoalScored(PlayerSide scorer, int scorerGoals, int otherGoals)
        {
            if (!GameSettings.VfxEnabled) return;
            // Burst at the goal mouth the ball entered (scorer's target goal).
            float x = scorer == PlayerSide.Player1 ? 6f : -6f;
            Burst(new Vector3(x * 0.92f, 0.4f, 0f), new Color(1f, 0.85f, 0.2f, 0.85f), 0.4f);
            // A little confetti over the scorer's half.
            float cx = scorer == PlayerSide.Player1 ? 3f : -3f;
            for (int i = 0; i < 2; i++)
                Burst(new Vector3(Mathf.Clamp(cx + Random.Range(-0.8f, 0.8f), -5f, 5f), 1.1f, Random.Range(-1.8f, 1.8f)),
                    i % 2 == 0 ? new Color(1f, 0.85f, 0.2f, 0.85f) : new Color(0.3f, 0.7f, 1f, 0.85f), 0.45f);
        }

        void OnMatchWon(PlayerSide winner)
        {
            if (!GameSettings.VfxEnabled) return;
            // Confetti rain over the winner's half.
            float x = winner == PlayerSide.Player1 ? 3f : -3f;
            for (int i = 0; i < 5; i++)
                Burst(new Vector3(Mathf.Clamp(x + Random.Range(-1.6f, 1.6f), -5f, 5f), 1.4f, Random.Range(-2.2f, 2.2f)),
                    i % 2 == 0 ? new Color(1f, 0.85f, 0.2f, 0.85f) : new Color(0.3f, 0.7f, 1f, 0.85f), 0.45f);
        }

        void OnBallImpacted(Vector3 pos, float strength)
        {
            if (!GameSettings.VfxEnabled) return;
            if (strength <= 0.55f) return;
            // Throttle: one hard shot into a cluster raises many impacts
            // within a few frames; a burst every 0.2 s reads as dust.
            if (Time.time - _lastImpactBurstTime < 0.2f) return;
            _lastImpactBurstTime = Time.time;
            Burst(pos + Vector3.up * 0.1f, new Color(0.9f, 0.85f, 0.75f, 0.7f), 0.28f);
        }

        void Burst(Vector3 pos, Color color, float size)
        {
            if (_pool == null) return;
            _pool.Burst(pos, color, size);
        }
    }
}
