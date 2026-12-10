using UnityEngine;

namespace Foosball
{
    /// <summary>
    /// Goal mouth trigger: a box inside the goal box behind the line.
    /// Reports to GameManager only when the ball's CENTRE has fully crossed
    /// the goal line (OnTriggerStay checks every physics step, so a ball
    /// that enters the trigger before its centre crosses is not counted
    /// early). Bounce-out goals count: the goal is registered the moment
    /// the centre crosses, even if the ball bounces back out.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class GoalTrigger : MonoBehaviour
    {
        [Tooltip("Which side is scored UPON when the ball enters this goal (0 = Player1's goal at -X, 1 = Player2's goal at +X).")]
        public int scoredUponSide;

        void OnTriggerStay(Collider other)
        {
            var ball = other.GetComponent<BallController>();
            if (ball == null) return;
            var gm = GameManager.Instance;
            if (gm == null || gm.tableConfig == null) return;
            float halfLength = gm.tableConfig.playfieldLength * 0.5f;
            float x = ball.transform.position.x;
            bool fullyCrossed = scoredUponSide == 1 ? x > halfLength : x < -halfLength;
            if (fullyCrossed) gm.NotifyGoalEntered((PlayerSide)scoredUponSide);
        }
    }
}
