using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Foosball
{
    public enum GameMode { VsAI, Local2P }

    /// <summary>
    /// The game core: finite state machine (Menu / ModeSelect / Countdown /
    /// Serve / Playing / GoalCelebration / MatchEnd / Paused) and the single
    /// source of truth for match state. It owns the RodCommand queue and
    /// applies commands on the fixed physics step. It never reads input
    /// devices or UI — controllers feed it commands, and it publishes state
    /// changes through GameEvents.
    ///
    /// M2: zero runtime object creation. All 8 rods, the ball, goal boxes,
    /// VFX pool, controllers, audio and UI are pre-placed in the scene and
    /// wired in the Inspector. The ball is reset to its serve spot per
    /// serve, never created or removed.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Config")]
        public TableConfig tableConfig;
        public BallConfig ballConfig;
        public MatchConfig matchConfig;
        public AIDifficulty[] aiDifficulties;

        [Header("Scene refs (wired in the Inspector)")]
        public RodController[] rods = new RodController[8];
        public BallController ball;
        public GoalTrigger[] goals = new GoalTrigger[2];
        [Tooltip("Two pre-attached LocalPlayerControllers on this object: [0] Player1, [1] Player2.")]
        public LocalPlayerController[] localControllers = new LocalPlayerController[2];
        [Tooltip("Pre-attached AIController on this object. Enabled only in VsAI mode.")]
        public AIController aiController;
        public UIManager ui;
        public AudioManager audioManager;
        public Fx fx;
        public CameraRig cameraRig;

        public GameMode Mode { get; private set; } = GameMode.VsAI;
        public int DifficultyIndex { get; private set; } = 1;
        public GamePhase Phase { get; private set; } = GamePhase.Menu;
        public int[] Goals { get; private set; } = new int[2];
        public int[] GamesWon { get; private set; } = new int[2];
        public int TargetScore => matchConfig != null ? matchConfig.targetScore : 5;
        /// <summary>Best-of-3 series (first to win 2 games), snapshotted from settings at match start.</summary>
        public bool BestOfThree { get; private set; }
        /// <summary>Shot clock on/off + preset, snapshotted from settings at match start.</summary>
        public bool ShotClockEnabled { get; private set; } = true;
        public int ShotClockPreset { get; private set; } = 1;
        public int ServingSide { get; private set; } = 0;
        public int ServingRod { get; private set; } = 3;
        public float ShotClockLeft { get; private set; }
        public float ShotClockFraction { get; private set; } = 1f;

        /// <summary>Match RNG (seeded once per match from wall-clock time at the menu edge). Core logic and AI draw from this, never from UnityEngine.Random.</summary>
        public SeededRandom MatchRng { get; private set; }

        public IReadOnlyList<RodController> Rods => _rods;
        public BallController Ball => ball;
        public IPlayerController ControllerFor(int playerIndex) => _controllers[playerIndex];

        readonly RodController[] _rods = new RodController[8];
        readonly CommandQueue _commands = new CommandQueue();
        readonly IPlayerController[] _controllers = new IPlayerController[2];
        GamePhase _phaseBeforePause = GamePhase.Menu;
        int _matchSeed = 12345;
        int _lastTouchedBy = -1;
        int _lastTouchedRod = -1;
        float _stillSeconds;
        float _lastShotClockSecond = -1;
        Coroutine _flowCoroutine;
        int _nextGameServeSide = 0;

        // Rod X positions (table units): -5.25, -3.75, -2.25, -0.75, 0.75, 2.25, 3.75, 5.25
        public float RodX(int rodIndex) => -5.25f + rodIndex * 1.5f;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogError("GameManager: duplicate instance on " + name + " — disabling. Exactly one GameManager must be placed in the scene.");
                enabled = false;
                return;
            }
            Instance = this;
            GameSettings.ApplyQuality();
            MatchRng = new SeededRandom(_matchSeed);
            ValidateRefs();
            EnsureRodList();
        }

        void ValidateRefs()
        {
            if (tableConfig == null) Debug.LogError("GameManager: tableConfig is not wired in the Inspector.");
            if (ballConfig == null) Debug.LogError("GameManager: ballConfig is not wired in the Inspector.");
            if (matchConfig == null) Debug.LogError("GameManager: matchConfig is not wired in the Inspector.");
            if (aiDifficulties == null || aiDifficulties.Length == 0) Debug.LogError("GameManager: aiDifficulties is empty — wire the difficulty assets in the Inspector.");
            if (rods == null || rods.Length != 8) Debug.LogError("GameManager: rods must hold exactly 8 RodControllers.");
            else for (int i = 0; i < rods.Length; i++)
                if (rods[i] == null) Debug.LogError("GameManager: rods[" + i + "] is not wired in the Inspector.");
            if (ball == null) Debug.LogError("GameManager: ball is not wired in the Inspector.");
            if (goals == null || goals.Length != 2) Debug.LogError("GameManager: goals must hold exactly 2 GoalTriggers.");
            if (localControllers == null || localControllers.Length != 2) Debug.LogError("GameManager: localControllers must hold 2 LocalPlayerControllers.");
            if (aiController == null) Debug.LogError("GameManager: aiController is not wired in the Inspector.");
            if (ui == null) Debug.LogError("GameManager: ui is not wired in the Inspector.");
            if (audioManager == null) Debug.LogError("GameManager: audioManager is not wired in the Inspector.");
            if (fx == null) Debug.LogError("GameManager: fx is not wired in the Inspector.");
            if (cameraRig == null) Debug.LogError("GameManager: cameraRig is not wired in the Inspector.");
        }

        void EnsureRodList()
        {
            for (int i = 0; i < 8; i++) _rods[i] = rods != null && i < rods.Length ? rods[i] : null;
        }

        void Update()
        {
            if (Phase != GamePhase.Playing) return;
            for (int i = 0; i < 2; i++) _controllers[i]?.Tick(Time.deltaTime);
        }

        void FixedUpdate()
        {
            if (Phase != GamePhase.Playing) return;

            // Drain the single command pipeline on the fixed step.
            while (_commands.TryDequeue(out RodCommand cmd)) ApplyCommand(cmd);

            if (ball == null) return;

            // Off-table ball: re-serve to the opponent's 2-rod.
            if (RulesEngine.IsOffTable(ball.transform.position, tableConfig))
            {
                Debug.Log("GameManager: ball off the table — re-serving to the opponent's 2-rod.");
                var serve = RulesEngine.ServeAfterDeadBall(_lastTouchedBy);
                GameEvents.RaiseBallOffTable((PlayerSide)serve.side);
                StartServe(serve.side, serve.rod);
                return;
            }

            // Dead ball: stalled below rest velocity for the stall window.
            if (ball.IsStill)
            {
                _stillSeconds += Time.fixedDeltaTime;
                if (RulesEngine.IsDeadBall(_stillSeconds, tableConfig))
                {
                    Debug.Log("GameManager: dead ball — re-serving to the side that did not touch it last.");
                    var serve = RulesEngine.ServeAfterDeadBall(_lastTouchedBy);
                    GameEvents.RaiseBallDead((PlayerSide)serve.side);
                    StartServe(serve.side, serve.rod);
                    return;
                }
            }
            else _stillSeconds = 0f;

            // Shot clock: counts down from the limit for the rod that last
            // touched the ball; expiry hands the ball to the opponent.
            if (ShotClockEnabled && _lastTouchedRod >= 0)
            {
                ShotClockLeft -= Time.fixedDeltaTime;
                float limit = ShotClockLimitFor(_lastTouchedRod);
                ShotClockFraction = Mathf.Clamp01(ShotClockLeft / limit);
                float whole = Mathf.Ceil(ShotClockLeft);
                if (whole != _lastShotClockSecond)
                {
                    _lastShotClockSecond = whole;
                    GameEvents.RaiseShotClockChanged(Mathf.Max(0f, ShotClockLeft), ShotClockFraction);
                }
                if (ShotClockLeft <= 0f)
                {
                    Debug.Log("GameManager: shot clock expired — ball to the opponent.");
                    GameEvents.RaiseShotClockExpired();
                    var serve = RulesEngine.ServeAfterDeadBall(_lastTouchedBy);
                    StartServe(serve.side, serve.rod);
                }
            }
        }

        // ------------------------------------------------------------------
        // Match flow
        // ------------------------------------------------------------------

        public void StartMatch(GameMode mode, int difficultyIndex, int targetScore)
        {
            StartMatch(mode, difficultyIndex, targetScore, GameSettings.BestOfThree);
        }

        public void StartMatch(GameMode mode, int difficultyIndex, int targetScore, bool bestOfThree)
        {
            Mode = mode;
            DifficultyIndex = Mathf.Clamp(difficultyIndex, 0, aiDifficulties.Length - 1);
            if (matchConfig != null)
            {
                matchConfig.targetScore = targetScore;
                matchConfig.bestOfThree = bestOfThree;
            }
            BestOfThree = bestOfThree;
            // Match options snapshot: settings changed mid-match (pause
            // menu) apply to the next match, never retroactively.
            ShotClockEnabled = GameSettings.ShotClockEnabled;
            ShotClockPreset = GameSettings.ShotClockPreset;
            Goals[0] = Goals[1] = 0;
            GamesWon[0] = GamesWon[1] = 0;
            _nextGameServeSide = 0;
            _lastTouchedBy = -1;
            _lastTouchedRod = -1;
            _stillSeconds = 0f;
            // Per-match seed: wall-clock time taken once at the menu edge,
            // folded through the seeded RNG (never UnityEngine.Random).
            MatchRng = SeededRandom.FromWallClock();
            _matchSeed = MatchRng.Range(1000, 999999);
            BuildControllers();
            ApplySensitivity();
            PublishScores();
            SetPhase(GamePhase.Countdown);
            if (_flowCoroutine != null) StopCoroutine(_flowCoroutine);
            _flowCoroutine = StartCoroutine(CountdownRoutine());
        }

        void BuildControllers()
        {
            if (localControllers == null || localControllers.Length < 2 || localControllers[0] == null || localControllers[1] == null)
            {
                Debug.LogError("GameManager: localControllers are not wired — cannot build controllers.");
                return;
            }
            localControllers[0].enabled = true;
            _controllers[0] = localControllers[0];
            _controllers[0].Initialize(this, _matchSeed);

            if (Mode == GameMode.VsAI)
            {
                localControllers[1].enabled = false;
                if (aiController == null)
                {
                    Debug.LogError("GameManager: aiController is not wired — VsAI mode has no opponent.");
                    return;
                }
                aiController.enabled = true;
                aiController.difficulty = aiDifficulties[DifficultyIndex];
                _controllers[1] = aiController;
                _controllers[1].Initialize(this, _matchSeed + 777);
            }
            else
            {
                if (aiController != null) aiController.enabled = false;
                localControllers[1].enabled = true;
                _controllers[1] = localControllers[1];
                _controllers[1].Initialize(this, _matchSeed);
            }
        }

        IEnumerator CountdownRoutine()
        {
            int count = Mathf.CeilToInt(tableConfig.countdownSeconds);
            while (count > 0)
            {
                GameEvents.RaiseCountdownChanged(count);
                yield return new WaitForSeconds(1f);
                count--;
            }
            GameEvents.RaiseCountdownChanged(0); // GO
            // First serve: Player1's 5-rod in game 1; in later best-of-3
            // games the side that lost the previous game serves first.
            int side = _nextGameServeSide;
            StartServe(side, side == 0 ? 3 : 4);
        }

        /// <summary>Begin a serve: place the ball at the serving rod's middle figure, hold 1 s, then play.</summary>
        public void StartServe(int side, int rodIndex)
        {
            if (_flowCoroutine != null) StopCoroutine(_flowCoroutine);
            ServingSide = side;
            ServingRod = rodIndex;
            _lastTouchedBy = side;
            _lastTouchedRod = rodIndex;
            _stillSeconds = 0f;
            ResetShotClock();
            _commands.Clear();
            SetPhase(GamePhase.Serve);
            GameEvents.RaiseServeStarted(side);
            foreach (var c in _controllers) c?.OnServeStarted(side);
            if (ball != null) ball.ServeTo(ServePosition(side, rodIndex));
            // Centre the serving rod so its middle figure is at z=0 where
            // the ball was just placed. Without this the serve can strand
            // the ball: if the rod was left slid, no figure is within
            // reach (CanReach) of the ball at z=0, so the serving side
            // cannot kick it, the ball stalls, and the dead-ball rule
            // re-serves it — in a loop (QA run 9: 119 dead-ball re-serves
            // and 0 goals in the 8-minute full match). The serve settle
            // is 1 s and the rod slides at 6 u/s, so it is centred well
            // before play resumes.
            EnsureRodList();
            if (rodIndex >= 0 && rodIndex < 8 && _rods[rodIndex] != null)
                _rods[rodIndex].ApplySlideFraction(0f);
            _flowCoroutine = StartCoroutine(ServeRoutine());
        }

        IEnumerator ServeRoutine()
        {
            yield return new WaitForSeconds(tableConfig.serveSettleSeconds);
            if (ball != null) ball.ReleaseServe();
            // The serve placement counts as the first of the two figure
            // touches the ITSF rule requires before a goal can count.
            if (ball != null) ball.RegisterServeTouch(ServingSide, ServingRod);
            ResetShotClock();
            SetPhase(GamePhase.Playing);
        }

        Vector3 ServePosition(int side, int rodIndex)
        {
            // Ball at the middle figure's foot, just in front of it (toward
            // the opponent goal) so it does not overlap the figure collider.
            float dir = side == 0 ? 1f : -1f;
            return new Vector3(RodX(rodIndex) + dir * 0.36f, tableConfig.ballRadius, 0f);
        }

        /// <summary>Called by GoalTrigger when the ball fully crosses a goal line.</summary>
        public void NotifyGoalEntered(PlayerSide scoredUpon)
        {
            if (Phase != GamePhase.Playing) return;
            if (ball != null && ball.TouchesSinceServe < 2)
            {
                // ITSF: the ball must touch two figures before a goal counts.
                // No goal — re-serve to the defending side's 2-rod.
                Debug.Log("GameManager: goal entered with only " + ball.TouchesSinceServe + " figure touch(es) — no goal, re-serving.");
                var serve = RulesEngine.ServeAfterDeadBall(ball.LastTouchedBy);
                StartServe(serve.side, serve.rod);
                return;
            }

            PlayerSide scorer = scoredUpon == PlayerSide.Player1 ? PlayerSide.Player2 : PlayerSide.Player1;
            Goals[(int)scorer]++;
            PublishScores();
            GameEvents.RaiseGoalScored(scorer, Goals[(int)scorer], Goals[(int)scoredUpon]);
            if (cameraRig != null) cameraRig.Shake(0.5f);
            if (Goals[(int)scorer] >= TargetScore)
            {
                GamesWon[(int)scorer]++;
                if (BestOfThree && GamesWon[(int)scorer] < 2)
                {
                    // Game won, series continues: banner, reset goals,
                    // countdown, loser of the game serves first next game.
                    GameEvents.RaiseGameWon(scorer, GamesWon[0], GamesWon[1]);
                    _nextGameServeSide = (int)scoredUpon;
                    SetPhase(GamePhase.GoalCelebration);
                    if (_flowCoroutine != null) StopCoroutine(_flowCoroutine);
                    _flowCoroutine = StartCoroutine(NextGameRoutine());
                    return;
                }
                EndMatch(scorer);
                return;
            }
            SetPhase(GamePhase.GoalCelebration);
            if (_flowCoroutine != null) StopCoroutine(_flowCoroutine);
            _flowCoroutine = StartCoroutine(GoalCelebrationRoutine(scoredUpon));
        }

        IEnumerator GoalCelebrationRoutine(PlayerSide scoredUpon)
        {
            yield return new WaitForSeconds(tableConfig.goalCelebrationSeconds);
            var serve = RulesEngine.ServeAfterGoal(scoredUpon);
            StartServe(serve.side, serve.rod);
        }

        IEnumerator NextGameRoutine()
        {
            yield return new WaitForSeconds(tableConfig.goalCelebrationSeconds + 0.6f);
            Goals[0] = Goals[1] = 0;
            _lastTouchedBy = -1;
            _lastTouchedRod = -1;
            PublishScores();
            foreach (var r in _rods) r?.ComeToRest();
            SetPhase(GamePhase.Countdown);
            _flowCoroutine = StartCoroutine(CountdownRoutine());
        }

        void EndMatch(PlayerSide winner)
        {
            SetPhase(GamePhase.MatchEnd);
            // GamesWon was already incremented by NotifyGoalEntered.
            foreach (var r in _rods) r?.ComeToRest();
            foreach (var c in _controllers) c?.OnMatchEnded();
            GameEvents.RaiseMatchWon(winner);
            // Persist the win/loss record per difficulty (VsAI only).
            if (Mode == GameMode.VsAI)
            {
                string key = "Foosball_Wins_" + DifficultyIndex;
                string loseKey = "Foosball_Losses_" + DifficultyIndex;
                int wins = PlayerPrefs.GetInt(key, 0);
                int losses = PlayerPrefs.GetInt(loseKey, 0);
                if (winner == PlayerSide.Player1) PlayerPrefs.SetInt(key, wins + 1);
                else PlayerPrefs.SetInt(loseKey, losses + 1);
                PlayerPrefs.Save();
            }
        }

        public void Rematch()
        {
            StartMatch(Mode, DifficultyIndex, TargetScore, BestOfThree);
        }

        /// <summary>Apply control sensitivity live: human rods get the settings multiplier, AI rods stay at 1.</summary>
        public void ApplySensitivity()
        {
            EnsureRodList();
            foreach (var rod in _rods)
            {
                if (rod == null) continue;
                bool human = rod.OwnerSide == 0 || Mode == GameMode.Local2P;
                rod.slideSpeedMultiplier = human ? GameSettings.Sensitivity : 1f;
            }
        }

        public void TogglePause()
        {
            if (Phase == GamePhase.Paused)
            {
                Time.timeScale = 1f;
                SetPhase(_phaseBeforePause);
                GameEvents.RaisePausedChanged(false);
            }
            else if (Phase == GamePhase.Playing || Phase == GamePhase.Countdown || Phase == GamePhase.Serve || Phase == GamePhase.GoalCelebration)
            {
                _phaseBeforePause = Phase;
                Time.timeScale = 0f;
                SetPhase(GamePhase.Paused);
                GameEvents.RaisePausedChanged(true);
            }
        }

        public void QuitToMenu()
        {
            Time.timeScale = 1f;
            if (_flowCoroutine != null) StopCoroutine(_flowCoroutine);
            _commands.Clear();
            Goals[0] = Goals[1] = 0;
            GamesWon[0] = GamesWon[1] = 0;
            PublishScores();
            foreach (var r in _rods) r?.ComeToRest();
            if (ball != null) ball.ResetToCentre();
            SetPhase(GamePhase.Menu);
        }

        /// <summary>Menu-only phase switch from UI buttons (Menu &lt;-&gt; ModeSelect). Gameplay phases never go through here.</summary>
        public void SetMenuPhase(GamePhase phase)
        {
            if (phase != GamePhase.Menu && phase != GamePhase.ModeSelect) return;
            SetPhase(phase);
        }

        // ------------------------------------------------------------------
        // Command pipeline — the only way rods move or kick
        // ------------------------------------------------------------------

        public void SubmitCommand(RodCommand cmd) => _commands.Enqueue(cmd);

        void ApplyCommand(RodCommand cmd)
        {
            if (Phase != GamePhase.Playing) return;
            if (cmd.side < 0 || cmd.side > 1) return;
            EnsureRodList();
            if (cmd.rodIndex >= 0)
            {
                // Single-rod command: only that rod, and only if it belongs
                // to the commanding side.
                if (cmd.rodIndex < 0 || cmd.rodIndex >= 8) return;
                var rod = _rods[cmd.rodIndex];
                if (rod == null || rod.OwnerSide != cmd.side) return;
                rod.ApplySlideFraction(cmd.slideFraction);
                if (cmd.kick) rod.Kick(cmd.kickDirection);
            }
            else
            {
                // Unified slide: all four rods of the side move together.
                for (int i = 0; i < 8; i++)
                {
                    var rod = _rods[i];
                    if (rod == null || rod.OwnerSide != cmd.side) continue;
                    rod.ApplySlideFraction(cmd.slideFraction);
                    if (cmd.kick) rod.Kick(cmd.kickDirection);
                }
            }
            if (cmd.kick) GameEvents.RaiseKickPerformed(cmd.side);
        }

        /// <summary>Called by BallController whenever the ball touches a figure.</summary>
        public void NotifyBallTouched(int side, int rodIndex)
        {
            _lastTouchedBy = side;
            _lastTouchedRod = rodIndex;
            ResetShotClock();
        }

        float ShotClockLimitFor(int rodIndex)
        {
            // Preset seconds (settings snapshot); TableConfig values are the
            // Standard preset and remain the design reference.
            bool fiveRod = rodIndex == 3 || rodIndex == 4;
            switch (ShotClockPreset)
            {
                case 0: return fiveRod ? 5f : 8f;
                case 2: return fiveRod ? 15f : 25f;
                default: return RulesEngine.ShotClockLimit(rodIndex, tableConfig);
            }
        }

        void ResetShotClock()
        {
            if (!ShotClockEnabled)
            {
                ShotClockLeft = 0f;
                ShotClockFraction = 0f;
                _lastShotClockSecond = -1;
                GameEvents.RaiseShotClockChanged(-1f, 0f); // -1 = clock off (UI hides it)
                return;
            }
            ShotClockLeft = _lastTouchedRod < 0
                ? ShotClockLimitFor(-1)
                : ShotClockLimitFor(_lastTouchedRod);
            ShotClockFraction = 1f;
            _lastShotClockSecond = -1;
            GameEvents.RaiseShotClockChanged(ShotClockLeft, 1f);
        }

        void PublishScores()
        {
            GameEvents.RaiseScoreChanged(0, Goals[0]);
            GameEvents.RaiseScoreChanged(1, Goals[1]);
        }

        void SetPhase(GamePhase p)
        {
            Phase = p;
            GameEvents.RaisePhaseChanged(p);
        }

        // ------------------------------------------------------------------
        // Snapshot — single source of truth, serializable (network seam)
        // ------------------------------------------------------------------

        public GameStateSnapshot CaptureSnapshot()
        {
            var snap = new GameStateSnapshot
            {
                phase = Phase,
                goals = (int[])Goals.Clone(),
                gamesWon = (int[])GamesWon.Clone(),
                shotClockLeft = ShotClockLeft,
                shotClockRod = _lastTouchedRod,
                servingSide = ServingSide,
                rngSeed = _matchSeed,
                rods = new RodSnapshot[8],
                ball = ball != null ? ball.CaptureSnapshot() : new BallSnapshot()
            };
            for (int i = 0; i < 8; i++)
            {
                var r = _rods[i];
                snap.rods[i] = r != null ? r.CaptureSnapshot() : new RodSnapshot { rodIndex = i };
            }
            return snap;
        }

        // ------------------------------------------------------------------
        // Editor / screenshot staging (edit mode: Awake has not run)
        // ------------------------------------------------------------------

        /// <summary>Stage the table for a menu screenshot (edit mode).</summary>
        public void StageDemo()
        {
            Instance = this;
            if (MatchRng == null) MatchRng = new SeededRandom(_matchSeed);
            EnsureRodList();
            if (ball != null) ball.ResetToCentre();
        }
    }
}
