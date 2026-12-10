using UnityEngine;

namespace Foosball
{
    /// <summary>
    /// Table / match tuning. One asset, edited in the Inspector, no magic
    /// numbers in code. Units: 1 unit = 10 cm (playfield 12 x 7 = 120 x 70 cm
    /// ITSF spec). X = table length (goals at ±X), Z = table width (rods
    /// slide along Z), Y = up. Pitch top is Y = 0.
    /// </summary>
    [CreateAssetMenu(fileName = "TableConfig", menuName = "Foosball/Table Config")]
    public class TableConfig : ScriptableObject
    {
        [Header("Playfield (ITSF 120 x 70 cm, 1 unit = 10 cm)")]
        public float playfieldLength = 12f; // X axis
        public float playfieldWidth = 7f;   // Z axis
        public float wallHeight = 0.55f;
        public float wallThickness = 0.3f;
        public float cabinetHeight = 0.9f; // cabinet side below the pitch

        [Header("Goals (ITSF goal mouth ~21 x 8 cm; sources conflict — see GDD)")]
        public float goalWidth = 2.1f;  // along Z
        public float goalHeight = 0.8f; // along Y
        public float goalDepth = 0.7f;  // box behind the line

        [Header("Rods (8 rods, 1-2-5-3 layout, 11 figures per side)")]
        public float rodSpacing = 1.5f;
        public float rodAxisHeight = 0.62f; // Y of the rod centre above the pitch
        public float rodRadius = 0.08f;
        public float figureSpacing = 1.2f; // Z distance between figures on one rod
        public float figureWidth = 0.22f;  // Z thickness of a figure
        public float figureDepth = 0.28f;  // X thickness of a figure
        public float figureHeight = 0.62f; // Y, rod axis down to the foot

        [Header("Ball")]
        public float ballRadius = 0.175f; // 35 mm diameter

        [Header("Serve / dead ball")]
        public float serveSettleSeconds = 1f;
        public float deadBallSeconds = 3.5f; // stalled ball is re-served
        public float goalCelebrationSeconds = 1.5f;

        [Header("Shot clock (ITSF: 10 s on the 5-rod, 15 s on other rods)")]
        public float shotClockFiveRod = 10f;
        public float shotClockOtherRod = 15f;

        [Header("Match")]
        public int defaultTargetScore = 5;
        public float countdownSeconds = 3f;

        [Header("Landscape camera (framing is data)")]
        public Vector3 cameraPosition = new Vector3(0f, 9.8f, 6.8f);
        public Vector3 cameraLookTarget = new Vector3(0f, 0f, -0.3f);
        public float cameraFieldOfView = 50f;
    }
}
