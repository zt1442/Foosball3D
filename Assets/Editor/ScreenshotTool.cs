using System;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Progress screenshots (landscape 1280x720).
///
///   ~/workspace/unity-games/Foosball3D/run-unity.sh -batchmode -executeMethod ScreenshotTool.CaptureProgress -quit
///
/// Opens the main game scene if none is open, renders the main camera at
/// 1280x720 via Camera -&gt; RenderTexture (works headless in batchmode, no
/// visible window needed), and saves to
///   &lt;project&gt;/Screenshots/progress_yyyyMMdd_HHmmss.png
///
/// Deliberately quiet when there is nothing to shoot yet: if the scene or
/// the camera does not exist it logs and exits 0. It never saves the scene
/// and never holds the Editor open.
/// NOTE: global namespace on purpose — callers invoke it unqualified.
/// </summary>
public static class ScreenshotTool
{
    const string ScenePath = "Assets/Scenes/Game.unity";

    public static void CaptureProgress() => Capture("progress_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png", null);

    /// <summary>Polish round 2: gameplay HUD state (menu hidden, P1 kick pair shown).</summary>
    public static void CapturePolishGameplay() => Capture("polish2_gameplay_editor.png", () =>
    {
        SetActive("MenuPanel", false);
        SetActive("ModeSelectPanel", false);
        SetActive("HowToPanel", false);
        SetActive("MatchEndPanel", false);
        SetActive("GoalBannerPanel", false);
        SetActive("HUDPanel", true);
        SetActive("P1KickControls", true);
        SetActive("P2KickControls", false);
        SetActive("SettingsPanel", false);
        SetActive("PausePanel", false);
    });

    /// <summary>Polish round 2: board close-up with the canvas hidden.</summary>
    public static void CapturePolishBoard() => Capture("polish2_board_closeup.png", () =>
    {
        var canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
        if (canvas != null) canvas.gameObject.SetActive(false);
        var cam = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
        if (cam != null)
        {
            cam.transform.position = new Vector3(4.6f, 5.4f, 6.4f);
            cam.transform.LookAt(new Vector3(1.4f, 0f, 0f));
        }
    });

    static void SetActive(string name, bool active)
    {
        foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name == name) { t.gameObject.SetActive(active); return; }
    }

    static void Capture(string fileName, Action setup)
    {
        try
        {
            string sceneFullPath = Path.GetFullPath(Path.Combine(Application.dataPath, "Scenes", "Game.unity"));
            if (!File.Exists(sceneFullPath))
            {
                Debug.Log("ScreenshotTool: no scene yet (" + sceneFullPath + " missing) — skipping.");
                return;
            }

            var active = SceneManager.GetActiveScene();
            if (!active.isLoaded || active.path != ScenePath)
            {
                EditorSceneManager.OpenScene(ScenePath);
            }

            var cam = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
            if (cam == null)
            {
                Debug.LogWarning("ScreenshotTool: no camera in scene — skipping.");
                return;
            }
            setup?.Invoke();
            var canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            if (canvas != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1f;
            }

            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots"));
            Directory.CreateDirectory(outDir);
            string path = Path.Combine(outDir, fileName);

            int w = 1280, h = 720;
            float prevAspect = cam.aspect;
            cam.aspect = (float)w / h;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            rt.Create();
            var prevTarget = cam.targetTexture;
            cam.targetTexture = rt;
            // Warm-up render: in batchmode the first Camera.Render() in a
            // session can bind wrong textures; a throwaway render first
            // makes the capture correct.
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
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("ScreenshotTool: wrote " + path);
        }
        catch (Exception e)
        {
            Debug.LogError("ScreenshotTool: failed — " + e);
        }
    }
}
