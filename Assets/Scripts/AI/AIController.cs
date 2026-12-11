using UnityEngine;

namespace Foosball
{
    /// <summary>
    /// AI opponent (Player2). All tuning lives in the AIDifficulty
    /// ScriptableObject; the AI only ever issues RodCommands, exactly like
    /// a human or (later) a network player, and draws randomness from the
    /// seeded RNG so a match is reproducible from its seed.
    ///
    /// Easy: slides all rods together toward the ball's current Z, slow
    /// reactions, large aim error, frequent mistimed kicks.
    /// Normal/Hard (perRodControl): each rod is positioned independently —
    /// goalie (7) and defence (6) shadow the ball's PREDICTED Z at their X
    /// (trajectory lead with wall reflection, weighted by anticipation and
    /// defensiveBias), midfield (4) tracks/presses, attack (2) lines up on
    /// the ball to shoot. Kicks are chosen per rod: the best-placed rod in
    /// reach swings, subject to the mistiming roll.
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
            Vector3 ballVel = ball.Velocity;

            if (difficulty.perRodControl)
                TickPerRod(ballPos, ballVel);
            else
                TickUnified(ballPos);

            _cooldown = difficulty.reactionTime * (0.85f + (float)_rng.NextDouble() * 0.3f);
        }

        // Easy: original unified slide toward the ball's current Z.
        void TickUnified(Vector3 ballPos)
        {
            float err = ((float)_rng.NextDouble() * 2f - 1f) * difficulty.aimError
                + ((float)_rng.NextDouble() * 2f - 1f) * difficulty.maxSlideError * 0.3f;
            _slideFraction = Mathf.Clamp(ballPos.z / 3f + err, -1f, 1f);

            bool shouldKick = false;
            foreach (int rodIdx in AiRods)
            {
                var rod = _gm.Rods[rodIdx];
                if (rod == null) continue;
                float rodX = _gm.RodX(rodIdx);
                if (ballPos.x < rodX + 0.35f && ballPos.x > rodX - 0.9f
                    && rod.CanReach(ballPos.z, _gm.tableConfig.ballRadius))
                {
                    shouldKick = true;
                    break;
                }
            }
            if (shouldKick && (float)_rng.NextDouble() < difficulty.kickMistiming)
                shouldKick = false; // mistimed kick — the AI hesitates

            _gm.SubmitCommand(new RodCommand(1, _slideFraction, shouldKick, -1, Time.time));
        }

        // Normal/Hard: independent rod positioning + trajectory anticipation.
        void TickPerRod(Vector3 ballPos, Vector3 ballVel)
        {
            float halfWidth = _gm.tableConfig.playfieldWidth * 0.5f - _gm.tableConfig.ballRadius;
            // Threat: ball on the AI half or moving toward the AI goal (+X).
            bool threatened = ballPos.x > 0f || ballVel.x > 0.5f;

            int kickRod = -1;
            float kickScore = float.MinValue;

            foreach (int rodIdx in AiRods)
            {
                var rod = _gm.Rods[rodIdx];
                if (rod == null || rod.config == null) continue;
                float rodX = _gm.RodX(rodIdx);
                bool defensive = rodIdx >= 6; // defence 6, goalie 7

                // Target Z: blend current Z with the predicted Z when the
                // ball reaches this rod's X. Defence leans harder on the
                // prediction while threatened; attack mostly tracks the ball.
                float predictedZ = PredictZAtX(ballPos, ballVel, rodX, halfWidth);
                float lead = difficulty.anticipation;
                if (defensive && threatened)
                    lead = Mathf.Clamp01(lead + difficulty.defensiveBias * 0.5f);
                if (rodIdx == 2) lead *= 0.5f; // attack: stay on the ball to shoot
                float targetZ = Mathf.Lerp(ballPos.z, predictedZ, lead);

                // When the ball is far on the human half and moving away,
                // defence recentres toward the goal mouth instead of
                // chasing a ball it cannot reach.
                if (defensive && !threatened)
                    targetZ = Mathf.Lerp(targetZ, 0f, difficulty.defensiveBias * 0.7f);

                float err = ((float)_rng.NextDouble() * 2f - 1f) * difficulty.aimError
                    + ((float)_rng.NextDouble() * 2f - 1f) * difficulty.maxSlideError * 0.3f;
                float fraction = FractionToAlign(rod, targetZ + err);

                // Kick candidate: ball in front of the rod (toward -X, the
                // direction P2 attacks), in reach of a figure. Prefer the
                // rod closest to the ball along X (cleanest strike).
                bool canKick = ballPos.x < rodX + 0.35f + difficulty.kickReachBonus
                    && ballPos.x > rodX - 0.9f - difficulty.kickReachBonus
                    && rod.CanReach(ballPos.z, _gm.tableConfig.ballRadius);
                if (canKick)
                {
                    float score = -Mathf.Abs(ballPos.x - (rodX - 0.36f));
                    if (score > kickScore) { kickScore = score; kickRod = rodIdx; }
                }

                _gm.SubmitCommand(new RodCommand(1, fraction, false, rodIdx, Time.time));
            }

            if (kickRod >= 0 && (float)_rng.NextDouble() >= difficulty.kickMistiming)
            {
                var rod = _gm.Rods[kickRod];
                float fraction = FractionToAlign(rod, ballPos.z);
                _gm.SubmitCommand(new RodCommand(1, fraction, true, kickRod, Time.time));
            }
        }

        /// <summary>
        /// Slide fraction that aligns the rod's nearest figure with targetZ.
        /// Figures sit at fixed local Z; choose the figure whose required
        /// offset is smallest and inside the travel range.
        /// </summary>
        static float FractionToAlign(RodController rod, float targetZ)
        {
            float travel = rod.config.travelRange;
            if (rod.figures == null || rod.figures.Length == 0)
                return Mathf.Clamp(targetZ / Mathf.Max(0.01f, travel), -1f, 1f);
            float bestOffset = 0f;
            float bestCost = float.MaxValue;
            foreach (var f in rod.figures)
            {
                if (f == null) continue;
                float offset = Mathf.Clamp(targetZ - f.localPosition.z, -travel, travel);
                float alignedZ = f.localPosition.z + offset;
                float cost = Mathf.Abs(alignedZ - targetZ) + Mathf.Abs(offset) * 0.01f;
                if (cost < bestCost) { bestCost = cost; bestOffset = offset; }
            }
            return Mathf.Clamp(bestOffset / travel, -1f, 1f);
        }

        /// <summary>
        /// Predict the ball's Z when it reaches x = targetX, reflecting off
        /// the side walls. If the ball is not travelling toward targetX,
        /// returns its current Z (no lead).
        /// </summary>
        static float PredictZAtX(Vector3 pos, Vector3 vel, float targetX, float halfWidth)
        {
            float dx = targetX - pos.x;
            if (Mathf.Abs(vel.x) < 0.05f || dx * vel.x <= 0f) return pos.z;
            float t = dx / vel.x;
            if (t > 2.5f) t = 2.5f; // don't lead absurdly far ahead
            float z = pos.z + vel.z * t;
            // Reflect into [-halfWidth, halfWidth] (triangle wave).
            float span = halfWidth * 2f;
            if (span <= 0f) return pos.z;
            float wrapped = Mathf.Repeat(z + halfWidth, span * 2f);
            if (wrapped > span) wrapped = span * 2f - wrapped;
            return wrapped - halfWidth;
        }

        public void OnServeStarted(int servingSide)
        {
            _slideFraction = 0f;
            _cooldown = difficulty != null ? difficulty.firstShotDelay : 1.2f;
        }

        public void OnMatchEnded() { }
    }
}
