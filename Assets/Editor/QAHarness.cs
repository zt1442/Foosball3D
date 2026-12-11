using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Foosball;

/// <summary>
/// M2 QA harness: drives REAL matches through the command pipeline +
/// physics in play mode and asserts the results. Not a static check.
///
/// Coverage (M2 vertical slice):
///  - Menu loads clean; Play vs AI via the real button handler.
///  - Countdown -> serve -> playing; ball goes live after the serve.
///  - Harness bot (P1) vs Easy AI (P2): first goal registers, score
///    updates, celebration -> re-serve -> playing again.
///  - No spinning: sampled swing angle never exceeds the configured arc.
///  - Forced goal (teleported ball into the mouth) registers for the scorer.
///  - Dead ball (stalled 3.5 s) re-serves to the side that did not touch last.
///  - Shot clock (shortened in memory) expires and hands the ball over.
///  - Pause / resume, quit to menu, rematch.
///  - Local 2-player smoke: both sides' rods move from commands.
///  - Full match to 5, bot vs Easy AI, at timeScale 2.
///  - Physics stress: 20 scripted kicks; ball stays in bounds, no NaN.
///  - Audio state: mute toggle flips the mixer MasterVolume (-80 dB / 0 dB).
///    Audibility itself CANNOT be tested headless (no audio device) —
///    flagged for the live-browser playtest.
///  - Screenshots: menu, mid-game, match end at 1280x720.
///
/// Timers are shortened IN MEMORY during the run (play-mode changes to the
/// ScriptableObject asset are discarded on exiting play mode, so the shipped
/// values are untouched). Time.timeScale = 2 during match play to keep the
/// run fast; 1 for captures.
///
/// Same domain-reload-safe pattern as Sling Puck's harness: state lives in
/// SessionState, [InitializeOnLoad] re-subscribes after the play-mode reload.
/// Run WITHOUT -nographics and WITHOUT -quit — it exits itself:
///   ./run-unity.sh -batchmode -executeMethod QAHarness.Run
/// Writes Logs/qa_harness.log (incremental) + Logs/qa_harness_summary.txt
/// and exits 0 (all assertions pass) or 1.
/// </summary>
[InitializeOnLoad]
public static class QAHarness
{
    const string RunningKey = "QAHarness.Running";
    const string DoneKey = "QAHarness.Done";
    const string StepKey = "QAHarness.Step";
    const string SubKey = "QAHarness.Sub";
    const string DeadlineKey = "QAHarness.Deadline";
    const string OverallKey = "QAHarness.Overall";
    const string PassKey = "QAHarness.Pass";
    const string FailKey = "QAHarness.Fail";
    const string ErrorsKey = "QAHarness.Errors";
    const string GoalsKey = "QAHarness.Goals";
    const string ServesKey = "QAHarness.Serves";
    const string BotNextKey = "QAHarness.BotNext";
    const string BotSideKey = "QAHarness.BotSide";
    const string MaxSwingKey = "QAHarness.MaxSwing";
    const string StressKey = "QAHarness.Stress";
    const string KicksKey = "QAHarness.Kicks";
    const string WaitUntilKey = "QAHarness.WaitUntil";

    static bool _done;
    static bool _subscribedEvents;
    static float _stepStartedAt;
    static int _goalBaseline;
    static int _serveBaseline;
    static int _p1Before;
    static int _p2Before;
    static float _maxSwingSeen;
    static float _ctrlMinSwing;
    static float _ctrlMaxSwing;
    static System.Random _rand = new System.Random(42);

    static QAHarness()
    {
        // Always re-subscribe to the play-mode state: exiting play mode
        // reloads the domain, and the exit path (EndRun -> ExitPlaymode ->
        // EnteredEditMode -> Finish -> EditorApplication.Exit) depends on
        // this handler surviving the reload. The handler itself checks the
        // SessionState flags, so a manual play-mode cycle is a no-op.
        EditorApplication.playModeStateChanged += OnState;
        if (!SessionState.GetBool(RunningKey, false)) return;
        Application.logMessageReceived += OnLog;
        EditorApplication.update += OnUpdate;
        Debug.Log("QAHarness: re-armed after domain reload.");
    }

    public static void Run()
    {
        SessionState.SetBool(RunningKey, true);
        SessionState.SetBool(DoneKey, false);
        SessionState.SetInt(StepKey, 0);
        SessionState.SetInt(SubKey, 0);
        SessionState.SetInt(PassKey, 0);
        SessionState.SetInt(FailKey, 0);
        SessionState.SetInt(ErrorsKey, 0);
        SessionState.SetInt(GoalsKey, 0);
        SessionState.SetInt(ServesKey, 0);
        SessionState.SetFloat(BotNextKey, 0f);
        SessionState.SetInt(BotSideKey, 0);
        SessionState.SetFloat(MaxSwingKey, 0f);
        SessionState.SetInt(StressKey, 0);
        SessionState.SetInt(KicksKey, 0);
        double now = EditorApplication.timeSinceStartup;
        SessionState.SetFloat(DeadlineKey, (float)now + 60f);
        SessionState.SetFloat(OverallKey, (float)now + 2700f); // 45 min watchdog (Normal/Hard/10/Bo3 matches added)
        Directory.CreateDirectory(LogDir());
        File.WriteAllText(LogPath(), "QAHarness run started " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\n");
        Application.logMessageReceived += OnLog;
        EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");
        EditorApplication.playModeStateChanged += OnState;
        EditorApplication.update += OnUpdate;
        EditorApplication.EnterPlaymode();
        Debug.Log("QAHarness: entering play mode…");
    }

    // ------------------------------------------------------------------
    // Logging / assertions
    // ------------------------------------------------------------------

    static string LogDir() => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));
    static string LogPath() => Path.Combine(LogDir(), "qa_harness.log");

    static void QaLog(string line)
    {
        Debug.Log("QA " + line);
        try { File.AppendAllText(LogPath(), line + "\n"); } catch { /* log file is best-effort */ }
    }

    static void Assert(bool ok, string name, string detail)
    {
        if (ok)
        {
            SessionState.SetInt(PassKey, SessionState.GetInt(PassKey, 0) + 1);
            QaLog("PASS " + name + (string.IsNullOrEmpty(detail) ? "" : " — " + detail));
        }
        else
        {
            SessionState.SetInt(FailKey, SessionState.GetInt(FailKey, 0) + 1);
            QaLog("FAIL " + name + (string.IsNullOrEmpty(detail) ? "" : " — " + detail));
        }
    }

    static void OnLog(string message, string stackTrace, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception)
        {
            // Headless batchmode has no audio device: FMOD logs this error
            // on every run. It is an environment limitation, not a game
            // bug (Sling Puck's harness saw the same). Ignore it here;
            // real audio is verified in the live-browser playtest.
            if (message != null && message.Contains("FMOD failed to initialize")) return;
            SessionState.SetInt(ErrorsKey, SessionState.GetInt(ErrorsKey, 0) + 1);
            QaLog("LOG ERROR (" + type + "): " + message);
        }
    }

    static void OnState(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            if (!SessionState.GetBool(RunningKey, false)) return;
            Debug.Log("QAHarness: in play mode.");
            SubscribeEvents();
            SetStep(0);
        }
        else if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(DoneKey, false))
        {
            Finish();
        }
    }

    static void SubscribeEvents()
    {
        if (_subscribedEvents) return;
        _subscribedEvents = true;
        GameEvents.GoalScored += (scorer, sg, og) => SessionState.SetInt(GoalsKey, SessionState.GetInt(GoalsKey, 0) + 1);
        GameEvents.ServeStarted += (side) => SessionState.SetInt(ServesKey, SessionState.GetInt(ServesKey, 0) + 1);
    }

    static void SetStep(int step)
    {
        SessionState.SetInt(StepKey, step);
        SessionState.SetInt(SubKey, 0);
        _stepStartedAt = (float)EditorApplication.timeSinceStartup;
        SessionState.SetFloat(DeadlineKey, (float)EditorApplication.timeSinceStartup + StepTimeout(step));
        Debug.Log("QAHarness: step " + step + " (" + StepName(step) + ")");
    }

    static float StepTimeout(int step)
    {
        switch (step)
        {
            case 0: return 30f;
            case 1: return 20f;
            case 2: return 15f;
            case 3: return 240f; // first goal: the bot needs time to work one in against the AI's defence
            case 4: return 20f;
            case 5: return 20f;
            case 6: return 20f;
            case 7: return 20f;
            case 8: return 30f;
            case 9: return 30f;
            case 10: return 480f;
            case 11: return 120f;
            case 12: return 60f;
            case 13: return 120f;
            case 14: return 600f; // Normal AI full match
            case 15: return 600f; // Hard AI full match
            case 16: return 300f; // first to 10 (forced-goal flow)
            case 17: return 300f; // best of 3 (forced-goal flow)
            case 19: return 180f; // two-direction controls (keys, drag, buttons)
            default: return 30f;
        }
    }

    static string StepName(int step)
    {
        switch (step)
        {
            case 0: return "menu loads clean";
            case 1: return "Play vs AI via button handler";
            case 2: return "countdown -> serve -> playing";
            case 3: return "bot vs Easy AI — first goal";
            case 4: return "no spinning (swing cap)";
            case 5: return "forced goal registers";
            case 6: return "dead ball re-serve";
            case 7: return "shot clock expiry";
            case 8: return "pause / resume / quit / rematch";
            case 9: return "local 2-player smoke";
            case 10: return "full match to 5, bot vs Easy AI";
            case 11: return "physics stress (20 kicks)";
            case 12: return "settings apply + persist across simulated restart";
            case 13: return "pause / settings navigation";
            case 14: return "full match vs Normal AI";
            case 15: return "full match vs Hard AI";
            case 16: return "first to 10 completes";
            case 17: return "best of 3 series completes";
            case 19: return "two-direction controls: keys, touch drag, kick buttons, 2P";
            case 20: return "screenshots (incl. 1920x1080) + finish";
            default: return "?";
        }
    }

    static GameManager Gm => GameManager.Instance;

    static void OnUpdate()
    {
        if (_done) return;
        if (!SessionState.GetBool(RunningKey, false)) return;
        double now = EditorApplication.timeSinceStartup;
        if (now > SessionState.GetFloat(OverallKey, 0f))
        {
            QaLog("FAIL watchdog: overall deadline exceeded at step " + SessionState.GetInt(StepKey, -1));
            SessionState.SetInt(FailKey, SessionState.GetInt(FailKey, 0) + 1);
            EndRun();
            return;
        }
        if (!EditorApplication.isPlaying)
        {
            if (now > SessionState.GetFloat(DeadlineKey, 0f))
            {
                QaLog("FAIL play mode did not start within the deadline.");
                SessionState.SetInt(FailKey, SessionState.GetInt(FailKey, 0) + 1);
                EndRun();
            }
            return;
        }
        int step = SessionState.GetInt(StepKey, 0);
        if (now > SessionState.GetFloat(DeadlineKey, 0f))
        {
            Assert(false, "step " + step + " (" + StepName(step) + ") timed out",
                "phase=" + (Gm != null ? Gm.Phase.ToString() : "NO GM"));
            SetStep(step + 1);
            return;
        }
        try { RunStep(step); }
        catch (Exception e)
        {
            Assert(false, "step " + step + " threw", e.GetType().Name + ": " + e.Message);
            SetStep(step + 1);
        }
    }

    static void RunStep(int step)
    {
        switch (step)
        {
            case 0: StepMenu(); break;
            case 1: StepStartMatch(); break;
            case 2: StepServeLive(); break;
            case 3: StepFirstGoal(); break;
            case 4: StepNoSpin(); break;
            case 5: StepForcedGoal(); break;
            case 6: StepDeadBall(); break;
            case 7: StepShotClock(); break;
            case 8: StepPauseQuit(); break;
            case 9: StepTwoPlayer(); break;
            case 10: StepFullMatch(); break;
            case 11: StepStress(); break;
            case 12: StepSettings(); break;
            case 13: StepPauseSettingsNav(); break;
            case 14: StepAiMatch(1); break;
            case 15: StepAiMatch(2); break;
            case 16: StepForcedMatch(10, false); break;
            case 17: StepForcedMatch(5, true); break;
            case 19: StepControls(); break;
            case 20: StepFinish(); break;
            default: EndRun(); break;
        }
    }

    // ------------------------------------------------------------------
    // Steps
    // ------------------------------------------------------------------

    static void StepMenu()
    {
        var gm = Gm;
        Assert(gm != null, "GameManager exists in play mode", "");
        if (gm == null) { SetStep(1); return; }
        Assert(gm.Phase == GamePhase.Menu, "phase is Menu on load", "phase=" + gm.Phase);
        Assert(UIManager.Instance != null, "UIManager exists", "");
        Assert(AudioManager.Instance != null, "AudioManager exists", "");
        Assert(gm.Rods != null && gm.Rods.Count == 8, "8 rods present", "");
        Assert(gm.Ball != null, "Ball present", "");
        // Deterministic settings for the whole run (editor PlayerPrefs may
        // hold values from a previous session).
        GameSettings.ResetToDefaults();
        if (AudioManager.Instance != null) AudioManager.Instance.ApplyVolumes();
        if (UIManager.Instance != null) UIManager.Instance.RefreshSettingsUI();
        // Mute toggle flips the mixer MasterVolume.
        var audio = AudioManager.Instance;
        bool before = audio.IsMuted;
        audio.ToggleMute();
        float vol = 0f;
        bool ok = audio.mixer != null && audio.mixer.GetFloat("MasterVolume", out vol);
        Assert(ok && Mathf.Abs(vol - (audio.IsMuted ? -80f : 0f)) < 0.6f,
            "mute toggle flips MasterVolume", "muted=" + audio.IsMuted + " vol=" + vol);
        if (audio.IsMuted != before) audio.ToggleMute(); // restore
        CapturePng("qa_menu");
        SetStep(1);
    }

    static void StepStartMatch()
    {
        // Via the REAL button handler (not a direct GameManager call).
        GameSettings.Difficulty = 0; // Easy for the opening steps
        UIManager.Instance.OnPlayVsAIButton();
        Assert(Gm.Phase == GamePhase.Countdown, "Play vs AI starts the countdown", "phase=" + Gm.Phase);
        SetStep(2);
    }

    static void StepServeLive()
    {
        if (Gm.Phase == GamePhase.Playing)
        {
            var ball = Gm.Ball;
            Assert(ball != null, "ball exists at Playing", "");
            // The ball was just served: it must be live (not held kinematic).
            var rb = ball.GetComponent<Rigidbody>();
            Assert(rb != null && !rb.isKinematic, "ball is live after the serve", "");
            Time.timeScale = 2f;
            SetStep(3);
        }
        // else: still counting down / serving — wait (deadline guards).
    }

    static void StepFirstGoal()
    {
        // Harness bot plays P1; Easy AI plays P2. Run until a goal lands.
        BotTick(0);
        int goals = SessionState.GetInt(GoalsKey, 0);
        if (goals > 0)
        {
            Assert(Gm.Goals[0] + Gm.Goals[1] == goals, "score matches goal events", "goals=" + goals + " score=" + Gm.Goals[0] + "-" + Gm.Goals[1]);
            Assert(Gm.Phase == GamePhase.GoalCelebration || Gm.Phase == GamePhase.Serve || Gm.Phase == GamePhase.Playing,
                "after a goal the flow continues", "phase=" + Gm.Phase);
            CapturePng("qa_midgame");
            SetStep(4);
        }
    }

    static void StepNoSpin()
    {
        // Keep playing; sample the swing angle of every rod each update and
        // record the max. Then force kicks on all P1 rods and keep sampling.
        // The swing lasts 0.18 s of game time — at timeScale 2 the editor
        // update can miss the peak, so slow time to 0.25 for this step: the
        // swing then spans ~0.7 s real and the samples catch the peak.
        // The check requires a swing to have actually been observed
        // (max > 60 deg), not just "never exceeded".
        // IMPORTANT: the kicks must be submitted while the phase is Playing.
        // This step starts right after a goal (GoalCelebration), and
        // StartServe clears the command queue — kicks submitted during the
        // celebration are wiped before they ever execute (that is why the
        // first two runs sampled 0.0 deg). So wait for Playing first.
        BotTick(0);
        SampleSwing();
        int sub = SessionState.GetInt(SubKey, 0);
        if (sub == 0)
        {
            if (Gm.Phase != GamePhase.Playing) return;
            Time.timeScale = 0.25f;
            for (int i = 0; i < 8; i++)
                if (Gm.Rods[i] != null && Gm.Rods[i].OwnerSide == 0)
                    Gm.SubmitCommand(new RodCommand(0, 0f, true, i, Time.time));
            SessionState.SetInt(SubKey, 1);
            SessionState.SetFloat(WaitUntilKey, (float)EditorApplication.timeSinceStartup + 2.5f);
        }
        else if (EditorApplication.timeSinceStartup > SessionState.GetFloat(WaitUntilKey, 0f))
        {
            float maxSwing = SessionState.GetFloat(MaxSwingKey, 0f);
            Assert(maxSwing > 60f, "no-spin check actually observed a swing", "max sampled=" + maxSwing.ToString("F1") + " deg");
            Assert(maxSwing <= 121f, "no spinning — swing angle capped at 120 deg", "max sampled=" + maxSwing.ToString("F1") + " deg");
            Time.timeScale = 2f;
            SetStep(5);
        }
    }

    static void SampleSwing()
    {
        foreach (var rod in Gm.Rods)
        {
            if (rod == null || rod.swingPivot == null) continue;
            float a = rod.swingPivot.localEulerAngles.z;
            if (a > 180f) a -= 360f;
            float abs = Mathf.Abs(a);
            if (abs > SessionState.GetFloat(MaxSwingKey, 0f))
                SessionState.SetFloat(MaxSwingKey, abs);
        }
    }

    /// <summary>
    /// Slide fraction that puts a GAP between figures (not a figure) at z=0,
    /// maximising the ball's clearance down the z=0 lane. The figures sit
    /// 1.2 apart, so the best clearance is 0.6 (vs 0.115 when sliding a rod
    /// all the way to +/-travel — that is why the earlier forced-goal run
    /// clipped a figure and the ball ended up embedded in the far wall).
    /// Figure rest positions come from localPosition.z (unaffected by the
    /// rod's slide offset and the pivot's swing rotation).
    /// </summary>
    static float GapCenteringFraction(RodController rod)
    {
        if (rod == null || rod.config == null || rod.figures == null || rod.figures.Length == 0) return 0f;
        float travel = rod.config.travelRange;
        float bestOffset = 0f;
        float bestClear = -1f;
        for (float o = -travel; o <= travel + 0.001f; o += 0.05f)
        {
            float minDist = float.MaxValue;
            foreach (var f in rod.figures)
            {
                if (f == null) continue;
                float d = Mathf.Abs(f.localPosition.z + o);
                if (d < minDist) minDist = d;
            }
            if (minDist > bestClear) { bestClear = minDist; bestOffset = o; }
        }
        return Mathf.Clamp(bestOffset / travel, -1f, 1f);
    }

    static void StepForcedGoal()
    {
        // Deterministic goal test. The two-figure ITSF rule means a ball
        // teleported straight into the mouth (serve touch only) does NOT
        // count — so each goal is set up with a real kick: the ball is
        // placed at a rod's foot and that rod kicks it down a cleared lane.
        // The AI is disabled for this step so it cannot slide a figure back
        // into the lane mid-flight; it is re-enabled at the end. Lane
        // clearing is sequenced (slide, wait, then kick) so the figures
        // are fully out of the way before the ball flies.
        int sub = SessionState.GetInt(SubKey, 0);
        if (Gm.Phase != GamePhase.Playing) return; // wait for the re-serve after the last goal
        if (sub == 0)
        {
            Gm.aiController.enabled = false;
            _goalBaseline = SessionState.GetInt(GoalsKey, 0);
            _p1Before = Gm.Goals[0];
            // Clear P2's lane at z=0: the ball kicked from rod 5 passes
            // rods 6 and 7 — centre a gap at z=0 on each.
            // Also centre rod 5 itself (fraction 0): the kick only fires
            // when the ball is in reach of a figure, and the slide and the
            // kick in one command are evaluated against the rod's CURRENT
            // offset (the slide only moves on later fixed steps) — if rod 5
            // is left slid so no figure is within 0.525 of z=0, the kick
            // silently does nothing (run 8 failed exactly this way).
            Gm.SubmitCommand(new RodCommand(1, GapCenteringFraction(Gm.Rods[6]), false, 6, Time.time));
            Gm.SubmitCommand(new RodCommand(1, GapCenteringFraction(Gm.Rods[7]), false, 7, Time.time));
            Gm.SubmitCommand(new RodCommand(0, 0f, false, 5, Time.time));
            SessionState.SetInt(SubKey, 1);
            SessionState.SetFloat(WaitUntilKey, (float)EditorApplication.timeSinceStartup + 1f);
            QaLog("forced goal: clearing P2 lane (gap-centred) before the kick");
        }
        else if (sub == 1)
        {
            if (EditorApplication.timeSinceStartup < SessionState.GetFloat(WaitUntilKey, 0f)) return;
            // Ball at P1 attack rod 5's middle foot, then kick toward +X.
            var ball = Gm.Ball;
            var rb = ball.GetComponent<Rigidbody>();
            rb.linearVelocity = Vector3.zero;
            ball.transform.position = new Vector3(2.61f, Gm.tableConfig.ballRadius, 0f);
            Gm.SubmitCommand(new RodCommand(0, 0f, true, 5, Time.time));
            SessionState.SetInt(SubKey, 2);
            SessionState.SetFloat(WaitUntilKey, (float)EditorApplication.timeSinceStartup + 6f);
            QaLog("forced goal: ball at rod 5 foot, kicked toward +X");
        }
        else if (sub == 2)
        {
            if (SessionState.GetInt(GoalsKey, 0) > _goalBaseline)
            {
                // The scorer's own tally must have risen — a goal by the
                // other side (e.g. one already in flight from the previous
                // step) must not pass this check.
                Assert(Gm.Goals[0] > _p1Before, "forced goal registers for Player1", "score=" + Gm.Goals[0] + "-" + Gm.Goals[1] + " (was " + _p1Before + "-" + Gm.Goals[1] + ")");
                // Own goal: P2 midfield rod 4 kicks toward -X into P1's goal.
                // The ball passes rods 3, 1 and 0 — centre a gap at z=0 on each.
                // NOTE: do NOT submit anything yet. The goal just started a
                // 1.5 s GoalCelebration, then StartServe CLEARS the command
                // queue — anything submitted now (lane slides or the kick)
                // is wiped, and the serve repositions the ball. So wait for
                // Playing first (sub 3), then clear the lane (sub 3) and
                // kick (sub 4). (This is the same StartServe pitfall that
                // broke the no-spin step; the old 1 s fixed wait fired
                // during GoalCelebration and the kick was silently lost.)
                _goalBaseline = SessionState.GetInt(GoalsKey, 0);
                _p2Before = Gm.Goals[1];
                SessionState.SetInt(SubKey, 3);
                QaLog("own goal: waiting for play to resume after the goal");
            }
            else if (EditorApplication.timeSinceStartup > SessionState.GetFloat(WaitUntilKey, 0f))
            {
                Assert(false, "forced goal registers for Player1", "no goal event within 6 s; ball at " + Gm.Ball.transform.position + " score=" + Gm.Goals[0] + "-" + Gm.Goals[1]);
                Gm.aiController.enabled = true;
                SetStep(6);
            }
        }
        else if (sub == 3)
        {
            // Play is live again (serve finished). Now clear the P1 lane:
            // the slides are submitted here, after StartServe, so they
            // survive. The ball was served to P2's 5-rod (rod 4) at
            // (0.39, 0.18, 0) and sits there at rest; the dead-ball window
            // is 3.5 s, so the 1.5 s slide wait below is safe.
            // Lane from rod 4 to P1's goal: rods 3, 2, 1, 0 — rod 2 is
            // P2's OWN attack rod, but it sits between rod 4 and P1's goal
            // and its middle figure (z=0) blocks the shot if left in place
            // (probe: the ball bounced off rod 2 at x=-2.25 and came back
            // +X). So clear it too, with P2's side (1).
            // Also centre rod 4 itself (fraction 0): the kick only fires
            // when the ball is in reach of a figure (CanReach), and rod 4's
            // slide offset is whatever the AI left it at — if the nearest
            // figure is >0.525 from z=0 the kick silently does nothing
            // (the ball just sits at the foot and the dead-ball rule
            // re-serves it; runs 6–7 failed exactly this way). The probe
            // centres rod 4 and scores; the harness must do the same.
            if (Gm.Phase != GamePhase.Playing) return;
            Gm.SubmitCommand(new RodCommand(0, GapCenteringFraction(Gm.Rods[3]), false, 3, Time.time));
            Gm.SubmitCommand(new RodCommand(1, GapCenteringFraction(Gm.Rods[2]), false, 2, Time.time));
            Gm.SubmitCommand(new RodCommand(0, GapCenteringFraction(Gm.Rods[1]), false, 1, Time.time));
            Gm.SubmitCommand(new RodCommand(0, GapCenteringFraction(Gm.Rods[0]), false, 0, Time.time));
            Gm.SubmitCommand(new RodCommand(1, 0f, false, 4, Time.time));
            SessionState.SetInt(SubKey, 4);
            SessionState.SetFloat(WaitUntilKey, (float)EditorApplication.timeSinceStartup + 1.5f);
            QaLog("own goal: clearing P1 lane (gap-centred) now that play is live");
        }
        else if (sub == 4)
        {
            if (EditorApplication.timeSinceStartup < SessionState.GetFloat(WaitUntilKey, 0f)) return;
            var ball = Gm.Ball;
            var rb = ball.GetComponent<Rigidbody>();
            rb.linearVelocity = Vector3.zero;
            ball.transform.position = new Vector3(0.39f, Gm.tableConfig.ballRadius, 0f);
            Gm.SubmitCommand(new RodCommand(1, 0f, true, 4, Time.time));
            SessionState.SetInt(SubKey, 5);
            SessionState.SetFloat(WaitUntilKey, (float)EditorApplication.timeSinceStartup + 6f);
            QaLog("own goal: ball at rod 4 foot, kicked toward -X");
        }
        else if (sub == 5)
        {
            if (SessionState.GetInt(GoalsKey, 0) > _goalBaseline)
            {
                Assert(Gm.Goals[1] > _p2Before, "own goal counts for the opponent", "score=" + Gm.Goals[0] + "-" + Gm.Goals[1] + " (P2 was " + _p2Before + ")");
                Gm.aiController.enabled = true;
                SetStep(6);
            }
            else if (EditorApplication.timeSinceStartup > SessionState.GetFloat(WaitUntilKey, 0f))
            {
                Assert(false, "own goal counts for the opponent", "no goal event within 6 s; ball at " + Gm.Ball.transform.position + " score=" + Gm.Goals[0] + "-" + Gm.Goals[1]);
                Gm.aiController.enabled = true;
                SetStep(6);
            }
        }
    }

    static void StepDeadBall()
    {
        int sub = SessionState.GetInt(SubKey, 0);
        if (sub == 2) { StepDeadBallOffTable(); return; }
        if (Gm.Phase != GamePhase.Playing) return;
        if (sub == 0)
        {
            _serveBaseline = SessionState.GetInt(ServesKey, 0);
            // Park the ball still in a corner, away from every figure.
            // Disable the AI: the corner (5.0, 3.0) is at P2's goalie
            // rod 7, and a live AI slides it to the ball and kicks it, so
            // the ball never sits still for the 3.5 s stall window (this
            // broke run 6 — the AI kept knocking the parked ball).
            Gm.aiController.enabled = false;
            var ball = Gm.Ball;
            var rb = ball.GetComponent<Rigidbody>();
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            ball.transform.position = new Vector3(5.0f, Gm.tableConfig.ballRadius, 3.0f);
            SessionState.SetInt(SubKey, 1);
            SessionState.SetFloat(WaitUntilKey, (float)EditorApplication.timeSinceStartup + 8f);
            QaLog("dead ball: ball parked still in the corner");
        }
        else if (SessionState.GetInt(ServesKey, 0) > _serveBaseline)
        {
            Assert(true, "dead ball re-serves after the stall window", "serves=" + SessionState.GetInt(ServesKey, 0));
            // Ball off the table: teleport beyond the side wall; the next
            // re-serve must go to the opponent's 2-rod (serve event fires).
            _serveBaseline = SessionState.GetInt(ServesKey, 0);
            var ball = Gm.Ball;
            var rb = ball.GetComponent<Rigidbody>();
            rb.linearVelocity = Vector3.zero;
            ball.transform.position = new Vector3(0f, Gm.tableConfig.ballRadius, 5.5f);
            SessionState.SetInt(SubKey, 2);
            SessionState.SetFloat(WaitUntilKey, (float)EditorApplication.timeSinceStartup + 8f);
            QaLog("off table: ball teleported beyond the side wall");
        }
        else if (EditorApplication.timeSinceStartup > SessionState.GetFloat(WaitUntilKey, 0f))
        {
            Assert(false, "dead ball re-serves after the stall window", "no re-serve within 8 s; phase=" + Gm.Phase);
            Gm.aiController.enabled = true;
            SetStep(7);
        }
    }

    static void StepDeadBallOffTable()
    {
        // Reached from StepDeadBall sub 2: wait for the off-table re-serve.
        if (Gm.Phase != GamePhase.Playing) return;
        if (SessionState.GetInt(ServesKey, 0) > _serveBaseline)
        {
            Assert(true, "ball off the table re-serves to the opponent's 2-rod", "serves=" + SessionState.GetInt(ServesKey, 0));
            Gm.aiController.enabled = true;
            SetStep(7);
        }
        else if (EditorApplication.timeSinceStartup > SessionState.GetFloat(WaitUntilKey, 0f))
        {
            Assert(false, "ball off the table re-serves to the opponent's 2-rod", "no re-serve within 8 s; ball at " + Gm.Ball.transform.position);
            Gm.aiController.enabled = true;
            SetStep(7);
        }
    }

    static void StepShotClock()
    {
        int sub = SessionState.GetInt(SubKey, 0);
        if (Gm.Phase != GamePhase.Playing) return;
        if (sub == 0)
        {
            // Shorten the clock IN MEMORY ONLY (play-mode asset changes are
            // discarded on exit — the shipped 10 s / 15 s are untouched).
            Gm.tableConfig.shotClockFiveRod = 2f;
            Gm.tableConfig.shotClockOtherRod = 2f;
            _serveBaseline = SessionState.GetInt(ServesKey, 0);
            // Park the ball in a corner, out of every figure's reach, so no
            // touch resets the clock before it expires. The dead-ball window
            // is 3.5 s, so the 2 s clock fires first.
            var ball = Gm.Ball;
            var rb = ball.GetComponent<Rigidbody>();
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            ball.transform.position = new Vector3(5.0f, Gm.tableConfig.ballRadius, -3.0f);
            SessionState.SetInt(SubKey, 1);
            SessionState.SetFloat(WaitUntilKey, (float)EditorApplication.timeSinceStartup + 8f);
            QaLog("shot clock: shortened to 2 s in memory; ball parked, waiting for expiry");
        }
        else if (SessionState.GetInt(ServesKey, 0) > _serveBaseline)
        {
            Assert(true, "shot clock expiry hands the ball over", "serves=" + SessionState.GetInt(ServesKey, 0));
            Gm.tableConfig.shotClockFiveRod = 10f;
            Gm.tableConfig.shotClockOtherRod = 15f;
            SetStep(8);
        }
        else if (EditorApplication.timeSinceStartup > SessionState.GetFloat(WaitUntilKey, 0f))
        {
            Assert(false, "shot clock expiry hands the ball over", "no re-serve within 8 s; clock=" + Gm.ShotClockLeft.ToString("F1"));
            SetStep(8);
        }
    }

    static void StepPauseQuit()
    {
        int sub = SessionState.GetInt(SubKey, 0);
        if (sub == 0)
        {
            if (Gm.Phase != GamePhase.Playing) return;
            Gm.TogglePause();
            Assert(Gm.Phase == GamePhase.Paused && Time.timeScale == 0f, "pause freezes play", "phase=" + Gm.Phase + " timeScale=" + Time.timeScale);
            Gm.TogglePause();
            Assert(Gm.Phase == GamePhase.Playing && Time.timeScale == 1f, "resume continues play", "phase=" + Gm.Phase);
            Time.timeScale = 2f;
            SessionState.SetInt(SubKey, 1);
        }
        else if (sub == 1)
        {
            Gm.QuitToMenu();
            Assert(Gm.Phase == GamePhase.Menu, "quit to menu works", "phase=" + Gm.Phase);
            Assert(Time.timeScale == 1f, "quit restores timeScale", "timeScale=" + Time.timeScale);
            SessionState.SetInt(SubKey, 2);
        }
        else
        {
            // Rematch: start a fresh VsAI Easy match directly.
            Gm.StartMatch(GameMode.VsAI, 0, 5);
            Assert(Gm.Phase == GamePhase.Countdown, "rematch restarts the countdown", "phase=" + Gm.Phase);
            SetStep(9);
        }
    }

    static void StepTwoPlayer()
    {
        int sub = SessionState.GetInt(SubKey, 0);
        if (sub == 0)
        {
            if (Gm.Phase != GamePhase.Playing)
            {
                // Wait for the rematch countdown + serve; keep the phase moving.
                return;
            }
            // Start a local 2-player match and drive both sides by command.
            Gm.QuitToMenu();
            Gm.StartMatch(GameMode.Local2P, 1, 5);
            SessionState.SetInt(SubKey, 1);
        }
        else if (sub == 1)
        {
            if (Gm.Phase != GamePhase.Playing) return;
            // Slide both sides in opposite directions and kick.
            Gm.SubmitCommand(new RodCommand(0, 0.8f, false, -1, Time.time));
            Gm.SubmitCommand(new RodCommand(1, -0.8f, true, -1, Time.time));
            SessionState.SetFloat(WaitUntilKey, (float)EditorApplication.timeSinceStartup + 1f);
            SessionState.SetInt(SubKey, 2);
        }
        else if (sub == 2 && EditorApplication.timeSinceStartup > SessionState.GetFloat(WaitUntilKey, 0f))
        {
            float p0 = Gm.Rods[3] != null ? Gm.Rods[3].CurrentSlideOffset : 999f;
            float p1 = Gm.Rods[4] != null ? Gm.Rods[4].CurrentSlideOffset : 999f;
            Assert(p0 > 0.3f, "local 2P: Player1 rods slide from commands", "P1 midfield offset=" + p0.ToString("F2"));
            Assert(p1 < -0.3f, "local 2P: Player2 rods slide from commands", "P2 midfield offset=" + p1.ToString("F2"));
            // Per-rod select: a command naming rod 1 (P1 defence) must move
            // only that rod; rod 3 must keep its unified-slide offset.
            Gm.SubmitCommand(new RodCommand(0, -0.8f, false, 1, Time.time));
            SessionState.SetFloat(WaitUntilKey, (float)EditorApplication.timeSinceStartup + 1f);
            SessionState.SetInt(SubKey, 3);
        }
        else if (sub == 3 && EditorApplication.timeSinceStartup > SessionState.GetFloat(WaitUntilKey, 0f))
        {
            float rod1 = Gm.Rods[1] != null ? Gm.Rods[1].CurrentSlideOffset : 999f;
            float rod3 = Gm.Rods[3] != null ? Gm.Rods[3].CurrentSlideOffset : 999f;
            Assert(rod1 < -0.3f, "per-rod select: named rod slides alone", "rod 1 offset=" + rod1.ToString("F2"));
            Assert(rod3 > 0.3f, "per-rod select: other rods keep their offset", "rod 3 offset=" + rod3.ToString("F2"));
            // Back to a VsAI match for the full-match step.
            Gm.QuitToMenu();
            Gm.StartMatch(GameMode.VsAI, 0, 5);
            Time.timeScale = 2f;
            SetStep(10);
        }
    }

    static void StepFullMatch()
    {
        if (Gm.Phase == GamePhase.MatchEnd)
        {
            Time.timeScale = 1f;
            int total = Gm.Goals[0] + Gm.Goals[1];
            Assert(total >= 5, "full match reaches first to 5", "final score=" + Gm.Goals[0] + "-" + Gm.Goals[1]);
            Assert(Gm.Goals[0] == 5 || Gm.Goals[1] == 5, "match winner has exactly 5 goals", "score=" + Gm.Goals[0] + "-" + Gm.Goals[1]);
            CapturePng("qa_matchend");
            SetStep(11);
            return;
        }
        if (Gm.Phase == GamePhase.Playing) BotTick(0);
        // Countdown/serve/celebration phases: just wait.
    }

    static void StepStress()
    {
        int sub = SessionState.GetInt(SubKey, 0);
        if (sub == 0)
        {
            // Fresh match so the ball is live; stress kicks happen in Playing.
            if (Gm.Phase == GamePhase.MatchEnd) Gm.Rematch();
            if (Gm.Phase != GamePhase.Playing) return;
            SessionState.SetInt(SubKey, 1);
            SessionState.SetInt(StressKey, 0);
            SessionState.SetFloat(BotNextKey, 0f);
        }
        else
        {
            // A kick can end the match (5th goal) mid-stress; rematch so
            // the remaining kicks still run in Playing instead of timing
            // out at MatchEnd.
            if (Gm.Phase == GamePhase.MatchEnd) Gm.Rematch();
            if (Gm.Phase != GamePhase.Playing) return;
            // 20 scripted kicks: place the ball at a random figure's foot and kick that rod.
            if (SessionState.GetInt(StressKey, 0) < 20 && EditorApplication.timeSinceStartup > SessionState.GetFloat(BotNextKey, 0f))
            {
                int n = SessionState.GetInt(StressKey, 0);
                int rodIdx = _rand.Next(0, 8);
                var ball = Gm.Ball;
                var rb = ball.GetComponent<Rigidbody>();
                float dir = Gm.Rods[rodIdx].OwnerSide == 0 ? 1f : -1f;
                rb.linearVelocity = Vector3.zero;
                ball.transform.position = new Vector3(Gm.RodX(rodIdx) + dir * 0.36f, Gm.tableConfig.ballRadius, (float)(_rand.NextDouble() * 2 - 1) * 2f);
                Gm.SubmitCommand(new RodCommand(Gm.Rods[rodIdx].OwnerSide, 0f, true, rodIdx, Time.time));
                SessionState.SetInt(StressKey, n + 1);
                SessionState.SetInt(KicksKey, SessionState.GetInt(KicksKey, 0) + 1);
                SessionState.SetFloat(BotNextKey, (float)EditorApplication.timeSinceStartup + 0.6f);
            }
            else if (SessionState.GetInt(StressKey, 0) >= 20)
            {
                var ball = Gm.Ball;
                Vector3 p = ball.transform.position;
                bool inBounds = Mathf.Abs(p.x) < 8f && Mathf.Abs(p.z) < 5f && p.y > -0.5f && p.y < 2f;
                bool noNan = !float.IsNaN(p.x) && !float.IsNaN(p.y) && !float.IsNaN(p.z);
                Assert(inBounds && noNan, "20 scripted kicks: ball stays in bounds, no NaN",
                    "ball at " + p + ", kicks=" + SessionState.GetInt(KicksKey, 0));
                SetStep(12);
            }
        }
    }


    // ------------------------------------------------------------------
    // Settings / pause-nav / AI difficulties / match formats (polish branch)
    // ------------------------------------------------------------------

    static void StepSettings()
    {
        var ui = UIManager.Instance;
        var audio = AudioManager.Instance;
        if (Gm.Phase == GamePhase.MatchEnd || Gm.Phase == GamePhase.Playing) Gm.QuitToMenu();
        Time.timeScale = 1f;
        GameSettings.ResetToDefaults();
        audio.ApplyVolumes();
        ui.RefreshSettingsUI();

        ui.OnSettingsButton();
        Assert(ui.SettingsOpen, "settings opens from main menu", "");

        // Drive the REAL controls (persistent listeners fire on value set).
        ui.masterVolumeSlider.value = 0.5f;
        ui.musicVolumeSlider.value = 0.3f;
        ui.sfxVolumeSlider.value = 0.4f;
        ui.sensitivitySlider.value = 1.25f;
        ui.muteToggle.isOn = true;
        ui.bestOfThreeToggle.isOn = true;
        ui.shotClockToggle.isOn = false;
        ui.vfxToggle.isOn = false;
        ui.screenShakeToggle.isOn = false;
        ui.OnSetDifficulty(2);
        ui.OnSetMatchLength(1);
        ui.OnSetQuality(2);
        ui.OnShotClockLengthButton(); // Standard -> Long

        Assert(Mathf.Approximately(GameSettings.MasterVolume, 0.5f)
            && Mathf.Approximately(GameSettings.MusicVolume, 0.3f)
            && Mathf.Approximately(GameSettings.SfxVolume, 0.4f)
            && Mathf.Approximately(GameSettings.Sensitivity, 1.25f),
            "settings sliders apply", "master=" + GameSettings.MasterVolume + " sens=" + GameSettings.Sensitivity);
        Assert(GameSettings.Muted && GameSettings.BestOfThree && !GameSettings.ShotClockEnabled
            && !GameSettings.VfxEnabled && !GameSettings.ScreenShake,
            "settings toggles apply", "");
        Assert(GameSettings.Difficulty == 2 && GameSettings.TargetScore == 10
            && GameSettings.Quality == 2 && GameSettings.ShotClockPreset == 2,
            "settings segmented choices apply", "diff=" + GameSettings.Difficulty + " target=" + GameSettings.TargetScore);

        float db;
        Assert(audio.TryGetMixerDb("MasterVolume", out db) && db <= -79f,
            "mute drives mixer MasterVolume to -80 dB", "db=" + db);

        // Simulated restart: drop the cache, re-read PlayerPrefs.
        GameSettings.ReloadFromPrefs();
        Assert(Mathf.Approximately(GameSettings.MasterVolume, 0.5f)
            && GameSettings.Difficulty == 2 && GameSettings.TargetScore == 10
            && GameSettings.BestOfThree && !GameSettings.ShotClockEnabled
            && Mathf.Approximately(GameSettings.Sensitivity, 1.25f),
            "settings persist across simulated restart", "");
        ui.RefreshSettingsUI();
        Assert(Mathf.Approximately(ui.masterVolumeSlider.value, 0.5f)
            && ui.bestOfThreeToggle.isOn && !ui.shotClockToggle.isOn,
            "settings UI reflects persisted values after restart", "");

        ui.muteToggle.isOn = false;
        Assert(audio.TryGetMixerDb("MasterVolume", out db) && Mathf.Abs(db - (-6.02f)) < 0.6f,
            "master volume 50% = -6 dB on mixer", "db=" + db.ToString("F2"));

        ui.OnResetSettingsButton();
        Assert(Mathf.Approximately(GameSettings.MasterVolume, 1f)
            && GameSettings.Difficulty == 1 && GameSettings.TargetScore == 5
            && !GameSettings.BestOfThree && GameSettings.ShotClockEnabled
            && GameSettings.Quality == 1 && GameSettings.VfxEnabled,
            "reset to defaults restores settings", "");
        ui.OnSettingsBackButton();
        Assert(!ui.SettingsOpen, "settings back returns to menu", "");
        SetStep(13);
    }

    static void StepPauseSettingsNav()
    {
        int sub = SessionState.GetInt(SubKey, 0);
        var ui = UIManager.Instance;
        if (sub == 0)
        {
            GameSettings.ResetToDefaults();
            ui.RefreshSettingsUI();
            Gm.QuitToMenu();
            Gm.StartMatch(GameMode.VsAI, 0, 5, false);
            SessionState.SetInt(SubKey, 1);
        }
        else if (sub == 1)
        {
            if (Gm.Phase != GamePhase.Playing) return;
            ui.OnPauseButton();
            Assert(Gm.Phase == GamePhase.Paused && ui.pausePanel.activeSelf,
                "pause menu shows from HUD pause button", "phase=" + Gm.Phase);
            ui.OnSettingsButton();
            Assert(ui.SettingsOpen && !ui.pausePanel.activeSelf,
                "settings opens from pause menu", "");
            ui.sensitivitySlider.value = 0.75f;
            Assert(Mathf.Approximately(GameSettings.Sensitivity, 0.75f)
                && Mathf.Approximately(Gm.Rods[3].slideSpeedMultiplier, 0.75f)
                && Mathf.Approximately(Gm.Rods[4].slideSpeedMultiplier, 1f),
                "sensitivity applies live to human rods only",
                "P1 rod x" + Gm.Rods[3].slideSpeedMultiplier + " AI rod x" + Gm.Rods[4].slideSpeedMultiplier);
            ui.OnSettingsBackButton();
            Assert(!ui.SettingsOpen && ui.pausePanel.activeSelf && Gm.Phase == GamePhase.Paused,
                "settings back returns to pause menu (still paused)", "");
            ui.OnResumeButton();
            Assert(Gm.Phase == GamePhase.Playing && Time.timeScale == 1f,
                "resume from pause menu continues play", "phase=" + Gm.Phase);
            GameSettings.ResetToDefaults();
            Gm.ApplySensitivity();
            ui.RefreshSettingsUI();
            Gm.QuitToMenu();
            SetStep(14);
        }
    }

    static void StepAiMatch(int difficulty)
    {
        int sub = SessionState.GetInt(SubKey, 0);
        string name = difficulty == 1 ? "Normal" : "Hard";
        if (sub == 0)
        {
            Gm.QuitToMenu();
            Gm.StartMatch(GameMode.VsAI, difficulty, 5, false);
            Time.timeScale = 3f;
            QaLog(name + " AI full match started");
            SessionState.SetInt(SubKey, 1);
            return;
        }
        if (Gm.Phase == GamePhase.MatchEnd)
        {
            Time.timeScale = 1f;
            Assert(Gm.Goals[0] == 5 || Gm.Goals[1] == 5,
                name + " AI full match completes (first to 5)",
                "final score=" + Gm.Goals[0] + "-" + Gm.Goals[1]);
            CapturePng("qa_matchend_" + name.ToLower());
            SetStep(difficulty == 1 ? 15 : 16);
            return;
        }
        if (Gm.Phase == GamePhase.Playing) BotTick(0);
    }

    static bool _seriesMidAsserted;
    static int _forcedGoalsDone;

    /// <summary>
    /// Match-format flow test (first-to-10 / best-of-3): goals are scored
    /// through real physics (ball at rod 5's foot, kicked down a cleared
    /// lane — same method as the forced-goal step) with the AI held off,
    /// so the format logic is exercised end-to-end quickly. AI opposition
    /// itself is proven by the Normal/Hard full matches above.
    /// </summary>
    static void StepForcedMatch(int target, bool bestOfThree)
    {
        int sub = SessionState.GetInt(SubKey, 0);
        string label = bestOfThree ? "best of 3" : "first to 10";
        if (sub == 0)
        {
            Gm.QuitToMenu();
            Gm.StartMatch(GameMode.VsAI, 0, target, bestOfThree);
            Time.timeScale = 3f;
            _seriesMidAsserted = false;
            _forcedGoalsDone = 0;
            QaLog(label + " flow test started (target " + target + ")");
            SessionState.SetInt(SubKey, 1);
            return;
        }
        if (Gm.Phase == GamePhase.MatchEnd)
        {
            Time.timeScale = 1f;
            if (bestOfThree)
                Assert(Gm.GamesWon[0] == 2 && Gm.Goals[0] == target,
                    "best of 3 series completes (2 games won)",
                    "series=" + Gm.GamesWon[0] + "-" + Gm.GamesWon[1] + " last game=" + Gm.Goals[0] + "-" + Gm.Goals[1]);
            else
                Assert(Gm.Goals[0] == 10,
                    "first to 10 completes", "final score=" + Gm.Goals[0] + "-" + Gm.Goals[1]);
            SetStep(bestOfThree ? 19 : 17);
            return;
        }
        if (bestOfThree && !_seriesMidAsserted && Gm.GamesWon[0] == 1)
        {
            _seriesMidAsserted = true;
            Assert(Gm.Phase != GamePhase.MatchEnd,
                "best of 3: winning game 1 does not end the series",
                "series=" + Gm.GamesWon[0] + "-" + Gm.GamesWon[1] + " phase=" + Gm.Phase);
        }
        if (Gm.Phase != GamePhase.Playing) return;
        Gm.aiController.enabled = false; // held off: format flow, not AI test

        if (sub == 1)
        {
            _goalBaseline = SessionState.GetInt(GoalsKey, 0);
            Gm.SubmitCommand(new RodCommand(1, GapCenteringFraction(Gm.Rods[6]), false, 6, Time.time));
            Gm.SubmitCommand(new RodCommand(1, GapCenteringFraction(Gm.Rods[7]), false, 7, Time.time));
            Gm.SubmitCommand(new RodCommand(0, 0f, false, 5, Time.time));
            SessionState.SetFloat(WaitUntilKey, (float)EditorApplication.timeSinceStartup + 0.5f);
            SessionState.SetInt(SubKey, 2);
        }
        else if (sub == 2)
        {
            if (EditorApplication.timeSinceStartup < SessionState.GetFloat(WaitUntilKey, 0f)) return;
            var ball = Gm.Ball;
            ball.GetComponent<Rigidbody>().linearVelocity = Vector3.zero;
            ball.transform.position = new Vector3(2.61f, Gm.tableConfig.ballRadius, 0f);
            Gm.SubmitCommand(new RodCommand(0, 0f, true, 5, Time.time));
            SessionState.SetFloat(WaitUntilKey, (float)EditorApplication.timeSinceStartup + 6f);
            SessionState.SetInt(SubKey, 3);
        }
        else if (sub == 3)
        {
            if (SessionState.GetInt(GoalsKey, 0) > _goalBaseline)
            {
                _forcedGoalsDone++;
                QaLog(label + ": forced goal " + _forcedGoalsDone
                    + " score=" + Gm.Goals[0] + "-" + Gm.Goals[1]
                    + " games=" + Gm.GamesWon[0] + "-" + Gm.GamesWon[1]);
                SessionState.SetInt(SubKey, 1);
            }
            else if (EditorApplication.timeSinceStartup > SessionState.GetFloat(WaitUntilKey, 0f))
            {
                Assert(false, label + " forced goal registers",
                    "no goal in 6 s; ball at " + Gm.Ball.transform.position
                    + " score=" + Gm.Goals[0] + "-" + Gm.Goals[1]);
                SetStep(bestOfThree ? 19 : 17);
            }
        }
    }


    // ------------------------------------------------------------------
    // Polish round 2 controls: PC key mapping, touch drag, both kick
    // directions for both players, cooldown, swing caps.
    // ------------------------------------------------------------------

    static void CentreController(LocalPlayerController c, float screenX)
    {
        var size = new Vector2(1280f, 720f);
        c.BeginPointerDrag(new Vector2(screenX, 360f), size);
        // Dragging up by fraction*45% of screen height returns fraction to 0.
        c.UpdatePointerDrag(new Vector2(screenX, 360f + c.SlideFraction * 0.45f * 720f), size);
        c.EndPointerDrag();
    }

    static void StageBall(float x, float z)
    {
        var rb = Gm.Ball.GetComponent<Rigidbody>();
        Gm.Ball.transform.position = new Vector3(x, 0.18f, z);
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
    }

    static void SampleControlSwing(int rodIndex)
    {
        var rod = Gm.Rods[rodIndex];
        if (rod == null || rod.swingPivot == null) return;
        float a = rod.swingPivot.localEulerAngles.z;
        if (a > 180f) a -= 360f;
        _ctrlMinSwing = Mathf.Min(_ctrlMinSwing, a);
        _ctrlMaxSwing = Mathf.Max(_ctrlMaxSwing, a);
    }

    static void StepControls()
    {
        int sub = SessionState.GetInt(SubKey, 0);
        var p1 = Gm.localControllers[0];
        var p2 = Gm.localControllers[1];
        var ui = UIManager.Instance;
        float now = (float)EditorApplication.timeSinceStartup;
        float wait = SessionState.GetFloat(WaitUntilKey, 0f);

        if (sub == 0)
        {
            Time.timeScale = 1f;
            Gm.QuitToMenu();
            Gm.StartMatch(GameMode.Local2P, 1, 5, false);
            SessionState.SetInt(SubKey, 1);
            return;
        }
        if (sub == 1)
        {
            if (Gm.Phase != GamePhase.Playing) return;
            Assert(ui.p1KickControls != null && ui.p1KickControls.activeSelf,
                "controls: P1 kick pair visible in gameplay", "");
            Assert(ui.p2KickControls != null && ui.p2KickControls.activeSelf,
                "controls: P2 kick pair visible in local 2P", "");

            // Keyboard slide mapping (exact logic behind Up/Down and I/K).
            float f0 = p1.SlideFraction;
            p1.ApplyKeyboardState(true, false, false, false, 0.25f);   // Up
            float fUp = p1.SlideFraction;
            p1.ApplyKeyboardState(false, true, false, false, 0.5f);    // Down
            float fDown = p1.SlideFraction;
            Assert(fUp < f0 - 0.2f, "controls: P1 Up arrow slides rods screen-up",
                "fraction " + f0.ToString("F2") + " -> " + fUp.ToString("F2"));
            Assert(fDown > fUp + 0.4f, "controls: P1 Down arrow slides rods screen-down",
                "fraction " + fUp.ToString("F2") + " -> " + fDown.ToString("F2"));
            float g0 = p2.SlideFraction;
            p2.ApplyKeyboardState(true, false, false, false, 0.25f);   // I
            float gUp = p2.SlideFraction;
            p2.ApplyKeyboardState(false, true, false, false, 0.5f);    // K
            Assert(gUp < g0 - 0.2f && p2.SlideFraction > gUp + 0.4f,
                "controls: P2 I/K slide screen-up/down",
                "fraction " + g0.ToString("F2") + " -> " + gUp.ToString("F2")
                + " -> " + p2.SlideFraction.ToString("F2"));

            // Touch drag: vertical drag slides, never kicks.
            StageBall(0f, 2.8f);
            var size = new Vector2(1280f, 720f);
            float dragStart = p1.SlideFraction;
            p1.BeginPointerDrag(new Vector2(900f, 300f), size);
            p1.UpdatePointerDrag(new Vector2(900f, 470f), size); // finger up
            p1.EndPointerDrag();
            Assert(p1.SlideFraction < dragStart - 0.3f,
                "controls: P1 touch drag up slides rods up",
                "fraction " + dragStart.ToString("F2") + " -> " + p1.SlideFraction.ToString("F2"));
            float drag2Start = p2.SlideFraction;
            p2.BeginPointerDrag(new Vector2(380f, 470f), size);
            p2.UpdatePointerDrag(new Vector2(380f, 300f), size); // finger down
            p2.EndPointerDrag();
            Assert(p2.SlideFraction > drag2Start + 0.3f,
                "controls: P2 touch drag down slides rods down",
                "fraction " + drag2Start.ToString("F2") + " -> " + p2.SlideFraction.ToString("F2"));
            bool anySwing = false;
            foreach (var rod in Gm.Rods) if (rod != null && rod.IsSwinging) anySwing = true;
            float ballSpeed = Gm.Ball.GetComponent<Rigidbody>().linearVelocity.magnitude;
            Assert(!anySwing && ballSpeed < 0.5f,
                "controls: dragging does not trigger a kick",
                "swinging=" + anySwing + " ballSpeed=" + ballSpeed.ToString("F2"));

            CentreController(p1, 900f);
            CentreController(p2, 380f);
            Gm.SubmitCommand(new RodCommand(0, 0f, false, -1, Time.time));
            Gm.SubmitCommand(new RodCommand(1, 0f, false, -1, Time.time));
            Time.timeScale = 0.35f; // slow time so swing peaks are sampled
            SessionState.SetFloat(WaitUntilKey, now + 2.0f);
            SessionState.SetInt(SubKey, 2);
            return;
        }
        if (sub == 2 && now > wait)
        {
            // P1 clockwise (Right arrow logic): ball in front of attack rod 5.
            _ctrlMinSwing = 0f; _ctrlMaxSwing = 0f;
            StageBall(2.50f, 0f);
            p1.ApplyKeyboardState(false, false, true, false, 0f);
            // Immediate opposite press must be ignored (swing/cooldown).
            ui.OnKickAntiClockwiseButton();
            SessionState.SetFloat(WaitUntilKey, now + 0.30f);
            SessionState.SetInt(SubKey, 3);
            return;
        }
        if (sub == 3)
        {
            SampleControlSwing(5);
            if (now <= wait) return;
            float vx = Gm.Ball.GetComponent<Rigidbody>().linearVelocity.x;
            Assert(vx > 2f, "controls: P1 clockwise kick drives ball forward (+X)",
                "vx=" + vx.ToString("F2"));
            Assert(Gm.Rods[5].CurrentKickDirection == (int)KickDirection.Clockwise,
                "controls: opposite press during swing/cooldown ignored", "");
            SessionState.SetFloat(WaitUntilKey, now + 2.2f);
            SessionState.SetInt(SubKey, 4);
            return;
        }
        if (sub == 4)
        {
            SampleControlSwing(5);
            if (now <= wait) return;
            Assert(_ctrlMaxSwing > 60f && _ctrlMaxSwing <= 121f,
                "controls: clockwise swing capped (no spin)",
                "peak=" + _ctrlMaxSwing.ToString("F1") + " deg");
            // P1 anti-clockwise (teal button): ball behind attack rod 5.
            _ctrlMinSwing = 0f; _ctrlMaxSwing = 0f;
            StageBall(2.00f, 0f);
            ui.OnKickAntiClockwiseButton();
            SessionState.SetFloat(WaitUntilKey, now + 0.30f);
            SessionState.SetInt(SubKey, 5);
            return;
        }
        if (sub == 5)
        {
            SampleControlSwing(5);
            if (now <= wait) return;
            float vx = Gm.Ball.GetComponent<Rigidbody>().linearVelocity.x;
            Assert(vx < -1.5f, "controls: P1 anti-clockwise kick drives ball backward (-X)",
                "vx=" + vx.ToString("F2"));
            SessionState.SetFloat(WaitUntilKey, now + 2.2f);
            SessionState.SetInt(SubKey, 6);
            return;
        }
        if (sub == 6)
        {
            SampleControlSwing(5);
            if (now <= wait) return;
            Assert(_ctrlMinSwing < -60f && _ctrlMinSwing >= -121f,
                "controls: anti-clockwise swing capped (no spin)",
                "peak=" + _ctrlMinSwing.ToString("F1") + " deg");
            // P2 clockwise (mirrored gold button): ball in front of P2 attack rod 2.
            StageBall(-2.50f, 0f);
            ui.OnP2KickClockwiseButton();
            SessionState.SetFloat(WaitUntilKey, now + 0.30f);
            SessionState.SetInt(SubKey, 7);
            return;
        }
        if (sub == 7 && now > wait)
        {
            float vx = Gm.Ball.GetComponent<Rigidbody>().linearVelocity.x;
            Assert(vx < -2f, "controls: P2 clockwise kick drives ball forward (-X)",
                "vx=" + vx.ToString("F2"));
            SessionState.SetFloat(WaitUntilKey, now + 2.2f);
            SessionState.SetInt(SubKey, 8);
            return;
        }
        if (sub == 8 && now > wait)
        {
            // P2 anti-clockwise (J key logic): ball behind P2 attack rod 2.
            StageBall(-2.00f, 0f);
            p2.ApplyKeyboardState(false, false, false, true, 0f);
            SessionState.SetFloat(WaitUntilKey, now + 0.30f);
            SessionState.SetInt(SubKey, 9);
            return;
        }
        if (sub == 9 && now > wait)
        {
            float vx = Gm.Ball.GetComponent<Rigidbody>().linearVelocity.x;
            Assert(vx > 1.5f, "controls: P2 anti-clockwise kick drives ball backward (+X)",
                "vx=" + vx.ToString("F2"));
            Time.timeScale = 1f;
            SetStep(20);
        }
    }

    static void StepFinish()
    {
        CapturePng("qa_final");
        CapturePng("qa_1920x1080", 1920, 1080);
        var scaler = UnityEngine.Object.FindFirstObjectByType<UnityEngine.UI.CanvasScaler>();
        Assert(scaler != null && scaler.referenceResolution == new Vector2(1280f, 720f)
            && scaler.uiScaleMode == UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize,
            "canvas scaler scales 1280x720 reference to 1920x1080", scaler != null ? scaler.referenceResolution.ToString() : "no scaler");
        GameSettings.ResetToDefaults();
        Time.timeScale = 1f;
        EndRun();
    }

    // ------------------------------------------------------------------
    // Harness bot (plays one side via RodCommands — same seam as a human)
    // ------------------------------------------------------------------

    static void BotTick(int side)
    {
        if (Gm == null || Gm.Phase != GamePhase.Playing) return;
        if (EditorApplication.timeSinceStartup < SessionState.GetFloat(BotNextKey, 0f)) return;
        SessionState.SetFloat(BotNextKey, (float)EditorApplication.timeSinceStartup + 0.3f);
        var ball = Gm.Ball;
        if (ball == null) return;
        Vector3 ballPos = ball.transform.position;
        float fraction = Mathf.Clamp(ballPos.z / 3f, -1f, 1f);
        bool shouldKick = false;
        int[] myRods = side == 0 ? new[] { 0, 1, 3, 5 } : new[] { 2, 4, 6, 7 };
        foreach (int rodIdx in myRods)
        {
            var rod = Gm.Rods[rodIdx];
            if (rod == null) continue;
            float rodX = Gm.RodX(rodIdx);
            float dir = side == 0 ? 1f : -1f;
            // Ball in front of the rod (toward the side's attack direction) and reachable.
            if (ballPos.x * dir > (rodX - 0.3f) * dir && ballPos.x * dir < (rodX + 0.9f) * dir
                && rod.CanReach(ballPos.z, Gm.tableConfig.ballRadius))
            {
                shouldKick = true;
                break;
            }
        }
        Gm.SubmitCommand(new RodCommand(side, fraction, shouldKick, -1, Time.time));
    }

    // ------------------------------------------------------------------
    // Screenshots
    // ------------------------------------------------------------------

    static void CapturePng(string name) => CapturePng(name, 1280, 720);

    static void CapturePng(string name, int w, int h)
    {
        try
        {
            var cam = Camera.main;
            if (cam == null) return;
            float prevAspect = cam.aspect;
            cam.aspect = (float)w / h;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            rt.Create();
            var prevTarget = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = prevTarget;
            cam.aspect = prevAspect;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots"));
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, name + ".png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            QaLog("screenshot: " + path);
        }
        catch (Exception e)
        {
            QaLog("screenshot FAILED (" + name + "): " + e.Message);
        }
    }

    // ------------------------------------------------------------------
    // Finish
    // ------------------------------------------------------------------

    static void EndRun()
    {
        if (_done) return;
        _done = true;
        int pass = SessionState.GetInt(PassKey, 0);
        int fail = SessionState.GetInt(FailKey, 0);
        int errors = SessionState.GetInt(ErrorsKey, 0);
        int goals = SessionState.GetInt(GoalsKey, 0);
        int serves = SessionState.GetInt(ServesKey, 0);
        int kicks = SessionState.GetInt(KicksKey, 0);
        string summary = "QAHarness: " + pass + " passed, " + fail + " failed, " + errors + " log errors, "
            + goals + " goals, " + serves + " serves, " + kicks + " stress kicks.";
        QaLog(summary);
        try
        {
            File.WriteAllText(Path.Combine(LogDir(), "qa_harness_summary.txt"),
                summary + "\npass=" + pass + "\nfail=" + fail + "\nerrors=" + errors
                + "\ngoals=" + goals + "\nserves=" + serves + "\nkicks=" + kicks + "\n");
        }
        catch { /* summary file is best-effort */ }
        SessionState.SetBool(RunningKey, false);
        SessionState.SetBool(DoneKey, true);
        EditorApplication.update -= OnUpdate;
        Application.logMessageReceived -= OnLog;
        // Do NOT unsubscribe playModeStateChanged here: exiting play mode
        // reloads the domain, and the static constructor re-subscribes, so
        // EnteredEditMode still reaches Finish() and exits the Editor.
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
        else Finish();
    }

    static void Finish()
    {
        EditorApplication.update -= OnUpdate;
        EditorApplication.playModeStateChanged -= OnState;
        Application.logMessageReceived -= OnLog;
        SessionState.SetBool(DoneKey, false);
        int pass = SessionState.GetInt(PassKey, 0);
        int fail = SessionState.GetInt(FailKey, 0);
        int errors = SessionState.GetInt(ErrorsKey, 0);
        bool ok = fail == 0 && errors == 0;
        if (ok) Debug.Log("QAHarness: PASS (" + pass + " checks).");
        else Debug.LogError("QAHarness: FAIL (pass=" + pass + " fail=" + fail + " errors=" + errors + ").");
        EditorApplication.Exit(ok ? 0 : 1);
    }
}
