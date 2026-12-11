using System;
using UnityEngine;

namespace Foosball
{
    /// <summary>
    /// Game phases — the GameManager finite state machine. Paused remembers
    /// the previous phase so resume returns to it.
    /// </summary>
    public enum GamePhase
    {
        Menu,
        ModeSelect,
        Countdown,
        Serve,
        Playing,
        GoalCelebration,
        MatchEnd,
        Paused
    }

    /// <summary>Which end of the table a player owns. Player1 (red) defends the -X goal, Player2 (blue) the +X goal.</summary>
    public enum PlayerSide
    {
        Player1 = 0,
        Player2 = 1
    }

    /// <summary>One rod's state, snapshot-friendly (plain data, no MonoBehaviour refs).</summary>
    [Serializable]
    public struct RodSnapshot
    {
        public int rodIndex;
        public float slideOffset; // Z offset from the rod's rest position
        public float swingAngle;  // current kick swing angle in degrees
        public bool swinging;
    }

    /// <summary>Ball state, snapshot-friendly.</summary>
    [Serializable]
    public struct BallSnapshot
    {
        public Vector3 position;
        public Vector3 velocity;
        public int lastTouchedBy; // player index, -1 = none yet
        public int lastTouchedRod; // rod index, -1 = none yet
        public int touchesSinceServe;
    }

    /// <summary>
    /// Single source of truth for the whole match, held by GameManager.
    /// Serializable / snapshot-friendly so a future network transport can
    /// sync it (server-authoritative: state snapshots + RodCommands).
    /// </summary>
    [Serializable]
    public class GameStateSnapshot
    {
        public GamePhase phase;
        public int[] goals = new int[2];
        public int[] gamesWon = new int[2];
        public float shotClockLeft;
        public int shotClockRod = -1;
        public RodSnapshot[] rods = new RodSnapshot[0];
        public BallSnapshot ball;
        public int servingSide;
        public int rngSeed;
    }

    /// <summary>
    /// Central event bus (C# events). The core publishes state changes; UI,
    /// audio and effects only listen — they never drive the game. A future
    /// network layer subscribes to these same events to replicate state.
    /// </summary>
    public static class GameEvents
    {
        public static event Action<GamePhase> PhaseChanged;
        public static event Action<int, int> ScoreChanged; // side, goals
        public static event Action<PlayerSide, int, int> GoalScored; // scorer, scorer goals, other goals
        public static event Action<PlayerSide> MatchWon;
        public static event Action<PlayerSide, int, int> GameWon; // game winner, games won P1, games won P2 (best-of-3)
        public static event Action<int> CountdownChanged; // 3, 2, 1, 0 = GO
        public static event Action<int> ServeStarted; // serving side
        public static event Action<Vector3, float> BallImpacted; // pos, impact strength 0..1
        public static event Action<Vector3> BallKicked; // pos of kick contact
        public static event Action<PlayerSide> BallDead; // side that did NOT touch last (re-serve to them)
        public static event Action<PlayerSide> BallOffTable; // side the ball goes to (opponent 2-rod)
        public static event Action<float, float> ShotClockChanged; // seconds left, fraction 0..1
        public static event Action ShotClockExpired;
        public static event Action<int, float> RodMoved; // side, slide fraction
        public static event Action<int> KickPerformed; // side
        public static event Action<bool> PausedChanged; // true = paused

        public static void RaisePhaseChanged(GamePhase p) => PhaseChanged?.Invoke(p);
        public static void RaiseScoreChanged(int side, int goals) => ScoreChanged?.Invoke(side, goals);
        public static void RaiseGoalScored(PlayerSide scorer, int scorerGoals, int otherGoals) => GoalScored?.Invoke(scorer, scorerGoals, otherGoals);
        public static void RaiseMatchWon(PlayerSide s) => MatchWon?.Invoke(s);
        public static void RaiseGameWon(PlayerSide s, int g0, int g1) => GameWon?.Invoke(s, g0, g1);
        public static void RaiseCountdownChanged(int v) => CountdownChanged?.Invoke(v);
        public static void RaiseServeStarted(int side) => ServeStarted?.Invoke(side);
        public static void RaiseBallImpacted(Vector3 pos, float strength) => BallImpacted?.Invoke(pos, strength);
        public static void RaiseBallKicked(Vector3 pos) => BallKicked?.Invoke(pos);
        public static void RaiseBallDead(PlayerSide toSide) => BallDead?.Invoke(toSide);
        public static void RaiseBallOffTable(PlayerSide toSide) => BallOffTable?.Invoke(toSide);
        public static void RaiseShotClockChanged(float left, float frac) => ShotClockChanged?.Invoke(left, frac);
        public static void RaiseShotClockExpired() => ShotClockExpired?.Invoke();
        public static void RaiseRodMoved(int side, float frac) => RodMoved?.Invoke(side, frac);
        public static void RaiseKickPerformed(int side) => KickPerformed?.Invoke(side);
        public static void RaisePausedChanged(bool paused) => PausedChanged?.Invoke(paused);

        public static void Clear()
        {
            PhaseChanged = null;
            ScoreChanged = null;
            GoalScored = null;
            MatchWon = null;
            GameWon = null;
            CountdownChanged = null;
            ServeStarted = null;
            BallImpacted = null;
            BallKicked = null;
            BallDead = null;
            BallOffTable = null;
            ShotClockChanged = null;
            ShotClockExpired = null;
            RodMoved = null;
            KickPerformed = null;
            PausedChanged = null;
        }
    }
}
