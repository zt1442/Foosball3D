using UnityEngine;

namespace Foosball
{
    /// <summary>
    /// Pure rules logic — no MonoBehaviour, no Unity state, unit-testable.
    /// GameManager owns the state; RulesEngine answers the questions.
    /// All geometry uses table units (1 unit = 10 cm; pitch top Y = 0).
    /// </summary>
    public static class RulesEngine
    {
        /// <summary>
        /// Has the ball fully crossed a goal line? Returns the side that was
        /// scored UPON (i.e. the goal the ball entered), or null.
        /// The ball can only reach the goal box through the mouth, so a
        /// centre inside the box means a goal — including bounce-out goals,
        /// which are registered the moment the centre crosses.
        /// </summary>
        public static PlayerSide? GoalEntered(Vector3 ballPos, TableConfig cfg)
        {
            float halfLength = cfg.playfieldLength * 0.5f;
            float halfGoal = cfg.goalWidth * 0.5f;
            if (ballPos.x > halfLength && Mathf.Abs(ballPos.z) < halfGoal && ballPos.y < cfg.goalHeight)
                return PlayerSide.Player2; // ball entered the +X goal: scored upon Player2
            if (ballPos.x < -halfLength && Mathf.Abs(ballPos.z) < halfGoal && ballPos.y < cfg.goalHeight)
                return PlayerSide.Player1;
            return null;
        }

        /// <summary>Is the ball off the table entirely (knocked over the walls)?</summary>
        public static bool IsOffTable(Vector3 ballPos, TableConfig cfg)
        {
            float halfLength = cfg.playfieldLength * 0.5f;
            float halfWidth = cfg.playfieldWidth * 0.5f;
            return ballPos.y < -1f
                || Mathf.Abs(ballPos.x) > halfLength + 1.5f
                || Mathf.Abs(ballPos.z) > halfWidth + 1.5f;
        }

        /// <summary>Is the ball dead (stalled below rest velocity for the stall window)?</summary>
        public static bool IsDeadBall(float stillSeconds, TableConfig cfg) =>
            stillSeconds >= cfg.deadBallSeconds;

        /// <summary>Shot-clock limit for the rod that last touched the ball.</summary>
        public static float ShotClockLimit(int lastTouchedRod, TableConfig cfg)
        {
            // Rods 3 and 4 are the 5-rods (midfields).
            return (lastTouchedRod == 3 || lastTouchedRod == 4) ? cfg.shotClockFiveRod : cfg.shotClockOtherRod;
        }

        /// <summary>
        /// Which side serves next, and from which rod? After a goal the team
        /// scored upon serves from its 5-rod. After a dead/off-table ball the
        /// side that did NOT touch it last serves from its 2-rod (defence).
        /// Returns (servingSide, servingRodIndex).
        /// </summary>
        public static (int side, int rod) ServeAfterGoal(PlayerSide scoredUpon)
        {
            int side = (int)scoredUpon;
            return (side, side == 0 ? 3 : 4); // 5-rod of the scored-upon side
        }

        public static (int side, int rod) ServeAfterDeadBall(int lastTouchedBy)
        {
            int side = lastTouchedBy == 0 ? 1 : 0; // the side that did NOT touch last
            return (side, side == 0 ? 1 : 6); // 2-rod (defence) of that side
        }

        /// <summary>Rod index that owns a given X position's rod slot (nearest of the 8).</summary>
        public static int NearestRodIndex(float x, float rodSpacing)
        {
            // Rod X positions: -5.25, -3.75, -2.25, -0.75, 0.75, 2.25, 3.75, 5.25
            int idx = Mathf.RoundToInt((x + 5.25f) / rodSpacing);
            return Mathf.Clamp(idx, 0, 7);
        }
    }
}
