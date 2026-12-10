using UnityEngine;

namespace Foosball
{
    /// <summary>
    /// AI opponent. Difficulty = reaction time + aim error + kick mistiming.
    /// Uses the seeded RNG (SeededRandom) — no UnityEngine.Random in core
    /// logic — so a match is reproducible from its seed. The AI only ever
    /// issues RodCommands, exactly like a human or (later) a network player.
    ///
    /// Easy (M2): slow reactions, large aim error, often mistimes kicks —
    /// beatable by a new player. Strategy: track the ball's Z with the rods
    /// and kick when a figure can reach the ball.
    /// </summary>
    public class AIController : MonoBehaviour, IPlayerController
    {
        public AIDifficulty difficulty;

        public int PlayerIndex => 1;
        public PlayerSide Side => PlayerSide.Player2;
        public bool IsHuman => false;

        GameManager _gm;
        SeededRandom _rng;
        float _cooldown;
        float _slideFraction;
        bool _initialized;

        // AI rods (Player2): attack 2, midfield 4, defence 6, goalie 7.
        static readonly int[] AiRods = { 2, 4, 6, 7 };

        public void Initialize(GameManager gameManager, int seed)
        {
            _gm = gameManager;
            _rng = new SeededRandom(seed);
            _initialized = true;
        }

        public void Tick(float deltaTime)
        {
            // The component's enabled flag IS the gate: GameManager calls
            // Tick on the IPlayerController interface regardless of it, so
            // a disabled AI (Local2P mode, or a test holding it off) must
            // stay silent here. (LocalPlayerController already checks this.)
            if (!enabled) return;
            if (!_initialized || _gm.Phase != GamePhase.Playing) return;
            if (difficulty == null) return;
            _cooldown -= deltaTime;
            if (_cooldown > 0f) return;

            var ball = _gm.Ball;
            if (ball == null) { _cooldown = 0.3f; return; }

            Vector3 ballPos = ball.transform.position;

            // 1) Slide: align a figure with the ball's Z (with aim error).
            float err = ((float)_rng.NextDouble() * 2f - 1f) * difficulty.aimError
                + ((float)_rng.NextDouble() * 2f - 1f) * difficulty.maxSlideError * 0.3f;
            float targetFraction = Mathf.Clamp(ballPos.z / 3f + err, -1f, 1f);
            _slideFraction = targetFraction;

            // 2) Kick: if any AI rod can reach the ball and the ball is in
            // front of that rod (between the rod and the P1 goal), swing.
            bool shouldKick = false;
            foreach (int rodIdx in AiRods)
            {
                var rod = _gm.Rods[rodIdx];
                if (rod == null) continue;
                float rodX = _gm.RodX(rodIdx);
                // Ball in front of the rod (toward -X, the direction P2 attacks)
                // and within reach of a figure on it.
                if (ballPos.x < rodX + 0.35f && ballPos.x > rodX - 0.9f && rod.CanReach(ballPos.z, _gm.tableConfig.ballRadius))
                {
                    shouldKick = true;
                    break;
                }
            }
            if (shouldKick && (float)_rng.NextDouble() < difficulty.kickMistiming)
                shouldKick = false; // mistimed kick — the AI hesitates

            _gm.SubmitCommand(new RodCommand(1, _slideFraction, shouldKick, -1, Time.time));
            _cooldown = difficulty.reactionTime * (0.85f + (float)_rng.NextDouble() * 0.3f);
        }

        public void OnServeStarted(int servingSide)
        {
            _slideFraction = 0f;
            _cooldown = difficulty != null ? difficulty.firstShotDelay : 2.5f;
        }

        public void OnMatchEnded() { }
    }
}
