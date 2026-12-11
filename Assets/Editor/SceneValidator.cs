using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Foosball;

/// <summary>
/// Edit-mode validation of the scene wiring contract (docs/TDD.md):
/// every pre-placed object and Inspector reference the fail-fast Awake
/// checks require, plus landscape settings (canvas 1280x720, camera
/// framing from TableConfig). Run:
///   ./run-unity.sh -batchmode -nographics -executeMethod SceneValidator.ValidateRefs -quit
/// Logs "SceneValidator: PASS (N checks)" or one LogError per failure.
/// </summary>
public static class SceneValidator
{
    static int _checks;
    static readonly List<string> _failures = new List<string>();

    static readonly int[] RodOwner = { 0, 0, 1, 0, 1, 0, 1, 1 };
    static readonly int[] RodFigures = { 1, 2, 3, 5, 5, 3, 2, 1 };

    public static void ValidateRefs()
    {
        _checks = 0;
        _failures.Clear();
        EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");

        var gm = Object.FindFirstObjectByType<GameManager>();
        var ball = Object.FindFirstObjectByType<BallController>();
        var fx = Object.FindFirstObjectByType<Fx>();
        var audio = Object.FindFirstObjectByType<AudioManager>();
        var ui = Object.FindFirstObjectByType<UIManager>();
        var cam = Camera.main;
        var rig = cam != null ? cam.GetComponent<CameraRig>() : null;
        var canvas = Object.FindFirstObjectByType<Canvas>();

        Check(gm != null, "GameManager present");
        Check(ball != null, "BallController present");
        Check(fx != null, "Fx present");
        Check(audio != null, "AudioManager present");
        Check(ui != null, "UIManager present");
        Check(cam != null, "Main Camera present");
        Check(rig != null, "CameraRig on Main Camera");
        Check(canvas != null, "Canvas present");
        if (gm == null || ball == null || fx == null || audio == null || ui == null || cam == null) { Report(); return; }

        // GameManager refs.
        Check(gm.tableConfig != null, "GameManager.tableConfig wired");
        Check(gm.ballConfig != null, "GameManager.ballConfig wired");
        Check(gm.matchConfig != null, "GameManager.matchConfig wired");
        Check(gm.aiDifficulties != null && gm.aiDifficulties.Length == 3, "GameManager.aiDifficulties has 3 entries");
        if (gm.aiDifficulties != null)
            for (int i = 0; i < gm.aiDifficulties.Length; i++)
                Check(gm.aiDifficulties[i] != null, "GameManager.aiDifficulties[" + i + "] wired");
        Check(gm.rods != null && gm.rods.Length == 8, "GameManager.rods has 8 entries");
        if (gm.rods != null)
            for (int i = 0; i < gm.rods.Length; i++)
            {
                var rod = gm.rods[i];
                Check(rod != null, "GameManager.rods[" + i + "] wired");
                if (rod == null) continue;
                Check(rod.rodIndex == i, "Rod[" + i + "].rodIndex == " + i + " (is " + rod.rodIndex + ")");
                Check(rod.ownerSide == RodOwner[i], "Rod[" + i + "].ownerSide == " + RodOwner[i] + " (is " + rod.ownerSide + ")");
                Check(rod.config != null, "Rod[" + i + "].config wired");
                if (rod.config != null)
                    Check(rod.config.figureCount == RodFigures[i], "Rod[" + i + "] config has " + RodFigures[i] + " figures (is " + rod.config.figureCount + ")");
                Check(rod.swingPivot != null, "Rod[" + i + "].swingPivot wired");
                Check(rod.figures != null && rod.figures.Length == RodFigures[i], "Rod[" + i + "].figures has " + RodFigures[i] + " entries");
                if (rod.figures != null)
                    for (int j = 0; j < rod.figures.Length; j++)
                    {
                        Check(rod.figures[j] != null, "Rod[" + i + "].figures[" + j + "] wired");
                        if (rod.figures[j] != null)
                        {
                            var fm = rod.figures[j].GetComponent<Foosman>();
                            Check(fm != null, "Rod[" + i + "].figures[" + j + "] has a Foosman");
                            if (fm != null)
                            {
                                Check(fm.rod == rod, "Foosman[" + i + "," + j + "].rod is its rod");
                                Check(fm.figureIndex == j, "Foosman[" + i + "," + j + "].figureIndex == " + j);
                            }
                        }
                    }
                Check(Mathf.Approximately(rod.transform.position.x, -5.25f + i * 1.5f),
                    "Rod[" + i + "] at X=" + (-5.25f + i * 1.5f) + " (is " + rod.transform.position.x + ")");
            }
        Check(gm.ball == ball, "GameManager.ball is the scene Ball");
        Check(gm.goals != null && gm.goals.Length == 2, "GameManager.goals has 2 entries");
        if (gm.goals != null)
            for (int i = 0; i < gm.goals.Length; i++)
            {
                Check(gm.goals[i] != null, "GameManager.goals[" + i + "] wired");
                if (gm.goals[i] != null)
                    Check(gm.goals[i].scoredUponSide == i, "GoalTrigger[" + i + "].scoredUponSide == " + i);
            }
        Check(gm.localControllers != null && gm.localControllers.Length == 2, "GameManager.localControllers has 2 entries");
        if (gm.localControllers != null)
            for (int i = 0; i < gm.localControllers.Length; i++)
            {
                Check(gm.localControllers[i] != null, "GameManager.localControllers[" + i + "] wired");
                if (gm.localControllers[i] != null)
                    Check(gm.localControllers[i].playerIndex == i, "LocalPlayerController[" + i + "].playerIndex == " + i);
            }
        Check(gm.aiController != null, "GameManager.aiController wired");
        if (gm.aiController != null) Check(!gm.aiController.enabled, "AIController disabled in scene (enabled only in VsAI mode)");
        if (gm.localControllers != null && gm.localControllers.Length == 2 && gm.localControllers[1] != null)
            Check(!gm.localControllers[1].enabled, "LocalPlayerController[1] disabled in scene (enabled only in 2-player mode)");
        Check(gm.ui == ui, "GameManager.ui is the scene UIManager");
        Check(gm.audioManager == audio, "GameManager.audioManager is the scene AudioManager");
        Check(gm.fx == fx, "GameManager.fx is the scene Fx");
        Check(gm.cameraRig == rig, "GameManager.cameraRig is the Main Camera rig");
        Check(!HasSerializedProperty(gm, "puckPrefab"), "GameManager has no stale puckPrefab field");

        // Ball refs.
        var ballRb = ball.GetComponent<Rigidbody>();
        Check(ballRb != null, "Ball has a Rigidbody");
        if (ballRb != null)
        {
            Check(ballRb.collisionDetectionMode == CollisionDetectionMode.Continuous, "Ball uses Continuous collision detection");
            Check(ballRb.constraints == RigidbodyConstraints.FreezeRotation, "Ball rotation frozen");
        }
        Check(ball.GetComponent<SphereCollider>() != null, "Ball has a SphereCollider");
        Check(ball.GetComponent<TrailRenderer>() != null, "Ball has a TrailRenderer");

        // Fx pool: 6 Burst + 4 Confetti.
        Check(fx.burstSystems != null && fx.burstSystems.Length == 16, "Fx.burstSystems has 16 entries");
        if (fx.burstSystems != null)
            for (int i = 0; i < fx.burstSystems.Length; i++)
            {
                Check(fx.burstSystems[i] != null, "Fx.burstSystems[" + i + "] wired");
                if (fx.burstSystems[i] != null)
                    Check(fx.burstSystems[i].transform.parent == fx.poolParent,
                        "Fx.burstSystems[" + i + "] is a child of FxPool");
            }
        Check(fx.poolParent != null && fx.poolParent.name == "FxPool", "Fx.poolParent is the FxPool transform");

        // AudioManager: 9 pre-placed sources (8 SFX pool + 1 dedicated music source), mixer + groups.
        var sources = audio.GetComponents<AudioSource>();
        Check(sources.Length == 9, "AudioManager has exactly 9 AudioSources (8 SFX + 1 music; has " + sources.Length + ")");
        Check(audio.musicSource != null, "AudioManager.musicSource wired (dedicated pre-placed source)");
        if (audio.musicSource != null)
            Check(System.Array.IndexOf(sources, audio.musicSource) >= 0, "AudioManager.musicSource is one of the 9 pre-placed sources");
        Check(audio.mixer != null, "AudioManager.mixer wired");
        Check(audio.musicGroup != null, "AudioManager.musicGroup wired");
        Check(audio.sfxGroup != null, "AudioManager.sfxGroup wired");
        Check(audio.uiGroup != null, "AudioManager.uiGroup wired");

        // UIManager: every public reference field must be wired.
        foreach (var f in typeof(UIManager).GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            if (f.FieldType == typeof(GameObject) || typeof(Object).IsAssignableFrom(f.FieldType))
                Check(f.GetValue(ui) != null, "UIManager." + f.Name + " wired");
        }

        // Settings UI: segmented-choice image arrays wired.
        Check(ui.difficultyButtonImages != null && ui.difficultyButtonImages.Length == 3, "UIManager.difficultyButtonImages has 3 entries");
        Check(ui.matchLengthButtonImages != null && ui.matchLengthButtonImages.Length == 2, "UIManager.matchLengthButtonImages has 2 entries");
        Check(ui.qualityButtonImages != null && ui.qualityButtonImages.Length == 3, "UIManager.qualityButtonImages has 3 entries");
        foreach (var arr in new[] { ui.difficultyButtonImages, ui.matchLengthButtonImages, ui.qualityButtonImages })
            if (arr != null)
                foreach (var img in arr) Check(img != null, "settings segmented button image wired");

        // EVERY button/slider/toggle in the scene must carry at least one
        // PERSISTENT listener (serialized m_Calls) — runtime-only listeners
        // do not survive a scene reload and left all buttons dead in the
        // build (bug 9). This is the regression check for that bug class.
        foreach (var btn in Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Check(PersistentCallCount(btn, "m_OnClick") >= 1,
                "Button '" + btn.gameObject.name + "' has a persistent onClick listener");
        foreach (var slider in Object.FindObjectsByType<Slider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Check(PersistentCallCount(slider, "m_OnValueChanged") >= 1,
                "Slider '" + slider.gameObject.name + "' has a persistent onValueChanged listener");
        foreach (var toggle in Object.FindObjectsByType<Toggle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            // Toggle's serialized event field is "onValueChanged" (no m_ prefix,
            // unlike Slider's m_OnValueChanged) — verified in Game.unity YAML.
            Check(PersistentCallCount(toggle, "onValueChanged") >= 1,
                "Toggle '" + toggle.gameObject.name + "' has a persistent onValueChanged listener");

        // AI difficulty assets: Easy unchanged, Normal/Hard smarter.
        if (gm.aiDifficulties != null && gm.aiDifficulties.Length == 3
            && gm.aiDifficulties[0] != null && gm.aiDifficulties[1] != null && gm.aiDifficulties[2] != null)
        {
            var easy = gm.aiDifficulties[0];
            var normal = gm.aiDifficulties[1];
            var hard = gm.aiDifficulties[2];
            Check(Mathf.Approximately(easy.reactionTime, 1.8f) && Mathf.Approximately(easy.kickMistiming, 0.45f),
                "AI_Easy tuning unchanged (reaction 1.8, mistiming 0.45)");
            Check(normal.reactionTime < easy.reactionTime && hard.reactionTime < normal.reactionTime,
                "AI reaction time decreases Easy>Normal>Hard");
            Check(normal.kickMistiming < easy.kickMistiming && hard.kickMistiming < normal.kickMistiming,
                "AI mistiming decreases Easy>Normal>Hard");
            Check(normal.perRodControl && hard.perRodControl && !easy.perRodControl,
                "Normal/Hard use per-rod control, Easy unified");
            Check(hard.anticipation > normal.anticipation && normal.anticipation > 0f,
                "AI anticipation increases Normal<Hard");
        }

        // Shot-clock label must not overlap the bar (bar right edge x=110
        // in reference units; label rect must start at/after x=115).
        if (ui.shotClockText != null)
        {
            var rt = ui.shotClockText.GetComponent<RectTransform>();
            float labelLeft = rt.anchoredPosition.x - rt.sizeDelta.x * 0.5f;
            Check(labelLeft >= 115f, "Shot-clock label clear of bar end (label left=" + labelLeft + ")");
        }

        // Landscape settings.
        var scaler = canvas.GetComponent<CanvasScaler>();
        Check(scaler != null, "CanvasScaler present");
        if (scaler != null)
        {
            Check(scaler.referenceResolution == new Vector2(1280f, 720f),
                "CanvasScaler reference is 1280x720 (is " + scaler.referenceResolution + ")");
            Check(scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize, "CanvasScaler is ScaleWithScreenSize");
        }
        var cfg = gm.tableConfig;
        if (cfg != null)
        {
            Check(Mathf.Approximately(cam.fieldOfView, cfg.cameraFieldOfView),
                "Camera FOV matches TableConfig (" + cam.fieldOfView + " vs " + cfg.cameraFieldOfView + ")");
            Check(Vector3.Distance(cam.transform.position, cfg.cameraPosition) < 0.01f,
                "Camera position matches TableConfig (" + cam.transform.position + " vs " + cfg.cameraPosition + ")");
            Vector3 lookDir = (cfg.cameraLookTarget - cam.transform.position).normalized;
            Check(Vector3.Dot(cam.transform.forward, lookDir) > 0.999f,
                "Camera looks at TableConfig.cameraLookTarget");
        }

        // ProjectSettings: landscape orientation (LandscapeLeft = 3).
        var ps = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
        var orient = ps.FindProperty("defaultScreenOrientation");
        Check(orient != null && orient.intValue == 3, "ProjectSettings defaultScreenOrientation is LandscapeLeft (3)");

        Report();
    }

    static int PersistentCallCount(Object obj, string eventProperty)
    {
        var so = new SerializedObject(obj);
        var calls = so.FindProperty(eventProperty + ".m_PersistentCalls.m_Calls");
        return calls != null && calls.isArray ? calls.arraySize : 0;
    }

    static bool HasSerializedProperty(Object obj, string name)
    {
        var so = new SerializedObject(obj);
        return so.FindProperty(name) != null;
    }

    static void Check(bool ok, string label)
    {
        _checks++;
        if (!ok)
        {
            _failures.Add(label);
            Debug.LogError("SceneValidator: FAIL — " + label);
        }
    }

    static void Report()
    {
        if (_failures.Count == 0)
            Debug.Log("SceneValidator: PASS (" + _checks + " checks, 0 failures).");
        else
            Debug.LogError("SceneValidator: FAIL (" + _failures.Count + " of " + _checks + " checks failed).");
    }
}
