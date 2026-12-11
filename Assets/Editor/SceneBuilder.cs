using System.IO;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Foosball;

/// <summary>
/// Builds the whole Foosball 3D game from code — no manual editor work:
/// ScriptableObject configs, procedural textures, materials, prefabs
/// (Table / Rod / Foosman / Ball / GoalBox / Burst / Confetti), the Game
/// scene (table, rods, ball, camera, lights, UI, managers), player
/// settings and build settings. Every asset it creates is a real
/// serialized asset saved to disk and verified by SceneValidator.
///
/// Run from the command line (use run-unity.sh — it uses the nochown shim):
///   ./run-unity.sh -batchmode -nographics -executeMethod SceneBuilder.BuildAll -quit
/// </summary>
public static class SceneBuilder
{
    static TableConfig _tableCfg;
    static BallConfig _ballCfg;
    static MatchConfig _matchCfg;
    static Material _woodMat, _pitchMat, _pitchLineMat, _chromeMat, _handleMat;
    static Material _redMat, _blueMat, _ballMat, _netMat, _groundMat, _whiteMat;
    static Material _woodDarkMat, _woodTrimMat, _skinMat, _hairMat;
    static Material _trimWhiteMat, _trimDarkMat, _goldTrimMat;
    static Material _burstMat, _trailMat;
    static PhysicsMaterial _ballPhys, _wallPhys, _figurePhys, _pitchPhys;
    static GameObject _tablePrefab, _rodPrefab, _foosmanPrefab, _ballPrefab, _goalBoxPrefab;
    static GameObject _burstPrefab, _confettiPrefab;

    static readonly Color PanelDark = new Color(0.10f, 0.11f, 0.16f, 0.92f);
    static readonly Color ButtonDark = new Color(0.20f, 0.22f, 0.30f);
    static readonly Color Gold = new Color(0.85f, 0.65f, 0.20f);
    static readonly Color Red = new Color(0.85f, 0.15f, 0.15f);
    static readonly Color Blue = new Color(0.15f, 0.35f, 0.90f);

    public static void BuildAll()
    {
        // Make sure the AssetDatabase has finished importing everything
        // (scripts, textures, audio) before we load assets — a stale load
        // can return an object the refresh then destroys.
        AssetDatabase.Refresh();
        EnsureFolders();
        BuildTextures();
        BuildConfigs();
        BuildMaterials();
        MixerBuilder.CreateMixer();
        BuildPrefabs();
        BuildScene();
        SetPlayerSettings();
        SetBuildSettings();
        AssetDatabase.SaveAssets();
        Debug.Log("Foosball: all built.");
    }

    /// <summary>Rebuild only the Game scene from the existing configs / materials / prefabs (fast iteration — does not recreate materials or prefabs).</summary>
    public static void RebuildScene()
    {
        AssetDatabase.Refresh();
        MixerBuilder.EnsureVolumeParams();
        BuildConfigs();
        _tableCfg = AssetDatabase.LoadAssetAtPath<TableConfig>("Assets/ScriptableObjects/TableConfig.asset");
        _ballCfg = AssetDatabase.LoadAssetAtPath<BallConfig>("Assets/ScriptableObjects/BallConfig.asset");
        _matchCfg = AssetDatabase.LoadAssetAtPath<MatchConfig>("Assets/ScriptableObjects/MatchConfig.asset");
        _tablePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Gameplay/Table.prefab");
        _rodPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Gameplay/Rod.prefab");
        _foosmanPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Gameplay/Foosman.prefab");
        _ballPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Gameplay/Ball.prefab");
        _goalBoxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Gameplay/GoalBox.prefab");
        _burstPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/VFX/Burst.prefab");
        _confettiPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/VFX/Confetti.prefab");
        _woodMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/WoodCabinet.mat");
        _pitchMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Pitch.mat");
        _pitchLineMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/PitchLines.mat");
        _chromeMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/ChromeRod.mat");
        _handleMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Handle.mat");
        _redMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/TeamRed.mat");
        _blueMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/TeamBlue.mat");
        _ballMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Ball.mat");
        _netMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/GoalNet.mat");
        _groundMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/GroundDark.mat");
        _whiteMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/White.mat");
        _woodDarkMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/WoodDark.mat");
        _woodTrimMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/WoodTrim.mat");
        _skinMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/FigureSkin.mat");
        _hairMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/FigureHair.mat");
        _trimWhiteMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/TrimWhite.mat");
        _trimDarkMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/TrimDark.mat");
        _goldTrimMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/GoldTrim.mat");
        _burstMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Burst.mat");
        _trailMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Trail.mat");
        if (_tableCfg == null || _ballCfg == null || _tablePrefab == null || _rodPrefab == null
            || _foosmanPrefab == null || _ballPrefab == null || _goalBoxPrefab == null
            || _burstPrefab == null || _confettiPrefab == null)
        {
            Debug.LogError("Foosball: RebuildScene needs the M2 assets — run SceneBuilder.BuildAll first.");
            return;
        }
        BuildScene();
        SetPlayerSettings();
        SetBuildSettings();
        AssetDatabase.SaveAssets();
        Debug.Log("Foosball: Game scene rebuilt (landscape).");
    }

    static void EnsureFolders()
    {
        foreach (var f in new[] { "Assets/Prefabs/Gameplay", "Assets/Prefabs/VFX", "Assets/ScriptableObjects",
            "Assets/Materials", "Assets/Scenes", "Assets/Textures", "Assets/Audio" })
        {
            if (AssetDatabase.IsValidFolder(f)) continue;
            string parent = f.Substring(0, f.LastIndexOf('/'));
            string leaf = f.Substring(f.LastIndexOf('/') + 1);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }

    // ------------------------------------------------------------------
    // Procedural textures (generated once, saved as PNG assets)
    // ------------------------------------------------------------------

    static void BuildTextures()
    {
        // 1x1 white pixel (for Filled Images / sprites).
        WritePng("Assets/Textures/white.png", 2, 2, (x, y) => Color.white);
        // Wood grain for the cabinet: warm brown with horizontal streaks.
        WritePng("Assets/Textures/wood.png", 256, 256, (x, y) =>
        {
            float streak = Mathf.Sin(y * 0.35f + Mathf.Sin(x * 0.05f) * 2f) * 0.5f + 0.5f;
            float grain = Mathf.Sin(x * 0.9f + y * 0.13f) * 0.5f + 0.5f;
            float v = 0.42f + streak * 0.10f + grain * 0.05f;
            return new Color(v, v * 0.62f, v * 0.34f);
        });
        // Pitch mottle: green with a subtle noise so the flat green is not dead.
        WritePng("Assets/Textures/pitch.png", 256, 256, (x, y) =>
        {
            float n = Mathf.Sin(x * 0.45f + y * 0.31f) * Mathf.Sin(x * 0.13f - y * 0.21f);
            float v = 0.16f + n * 0.02f;
            return new Color(v * 0.55f, v + 0.06f, v * 0.6f);
        });
        // Polish round 2 detail textures. Versioned filenames: WritePng
        // intentionally never overwrites an existing texture asset.
        WritePng("Assets/Textures/wood_detail.png", 512, 512, (x, y) =>
        {
            float plank = Mathf.Floor(y / 86f);
            float seam = (y % 86) < 3 ? 0.55f : 1f;
            float streak = Mathf.Sin(y * 0.15f + Mathf.Sin(x * 0.010f + plank * 2.7f) * 1.1f) * 0.5f + 0.5f;
            float grain = Mathf.Sin(x * 1.7f + y * 0.21f + Mathf.Sin(x * 0.045f) * 2f) * 0.5f + 0.5f;
            float knot = Mathf.Exp(-((x - 370f) * (x - 370f) + (y - 150f) * (y - 150f)) / 900f) * 0.16f;
            float v = (0.36f + streak * 0.09f + grain * 0.030f - knot) * seam;
            return new Color(v, v * 0.58f, v * 0.30f);
        });
        WritePng("Assets/Textures/pitch_detail.png", 512, 512, (x, y) =>
        {
            float stripe = (Mathf.Floor(x / 64f) % 2f) * 0.035f;
            float noise = Mathf.Sin(x * 0.83f + y * 0.37f) * Mathf.Sin(x * 0.11f - y * 0.53f) * 0.012f;
            float wear = Mathf.Exp(-((x - 256f) * (x - 256f) + (y - 256f) * (y - 256f)) / 18000f) * 0.018f;
            float g = 0.30f + stripe + noise + wear;
            return new Color(g * 0.34f, g, g * 0.38f);
        });
        WritePng("Assets/Textures/grip.png", 128, 128, (x, y) =>
        {
            float rib = (x % 16) < 5 ? 0.55f : 1f;
            float v = 0.16f * rib;
            return new Color(v, v, v * 1.08f);
        });
        WritePng("Assets/Textures/net.png", 128, 128, (x, y) =>
        {
            bool thread = (x % 16) < 2 || (y % 16) < 2 || ((x + y) % 32) < 2;
            return thread ? new Color(1f, 1f, 1f, 0.82f) : new Color(1f, 1f, 1f, 0.05f);
        });
        WritePng("Assets/Textures/ball_detail.png", 256, 128, (x, y) =>
        {
            float u = x / 256f, v = y / 128f;
            float d1 = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 5f)) + Mathf.Abs(Mathf.Sin(v * Mathf.PI * 3f));
            bool panel = d1 < 0.34f;
            return panel ? new Color(0.08f, 0.09f, 0.12f) : new Color(0.96f, 0.95f, 0.90f);
        });
        WritePng("Assets/Textures/floor_detail.png", 512, 512, (x, y) =>
        {
            float plank = Mathf.Floor(y / 64f);
            float seam = (y % 64) < 3 ? 0.72f : 1f;
            float grain = Mathf.Sin(x * 0.22f + plank * 4.1f) * 0.018f;
            float v = (0.13f + grain) * seam;
            return new Color(v, v * 0.82f, v * 0.68f);
        });
        WriteKickIcon("Assets/Textures/kick_clockwise.png", true);
        WriteKickIcon("Assets/Textures/kick_anticlockwise.png", false);
        // Soft round sprite for particles (default particle quad is a hard
        // square — the "large flat shapes" from the M2 playtest).
        WritePng("Assets/Textures/circle.png", 64, 64, (x, y) =>
        {
            float dx = (x - 31.5f) / 31.5f;
            float dy = (y - 31.5f) / 31.5f;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Mathf.Clamp01((1f - d) * 3f);
            return new Color(1f, 1f, 1f, a);
        });
        AssetDatabase.Refresh();
    }

    static void WritePng(string path, int w, int h, System.Func<int, int, Color> pixel)
    {
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) != null) return; // already generated
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                tex.SetPixel(x, y, pixel(x, y));
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    /// <summary>Circular-arrow kick icon with a clear arrowhead, drawn as a transparent sprite.</summary>
    static void WriteKickIcon(string path, bool clockwise)
    {
        WritePng(path, 160, 160, (x, y) =>
        {
            float nx = (x - 79.5f) / 79.5f;
            float ny = (y - 79.5f) / 79.5f;
            if (!clockwise) nx = -nx; // mirror the clockwise arrow
            float r = Mathf.Sqrt(nx * nx + ny * ny);
            float angle = Mathf.Atan2(ny, nx) * Mathf.Rad2Deg;
            if (angle < 0f) angle += 360f;
            // Arc with a gap at upper-right where the arrowhead sits.
            bool arc = r > 0.55f && r < 0.78f && !(angle > 28f && angle < 82f);
            // Arrowhead: triangle around angle 55 degrees, pointing in the
            // clockwise tangent direction (right and slightly down).
            Vector2 tip = new Vector2(0.86f, 0.34f);
            Vector2 backA = new Vector2(0.34f, 0.78f);
            Vector2 backB = new Vector2(0.48f, 0.18f);
            bool head = PointInTriangle(new Vector2(nx, ny), tip, backA, backB);
            return arc || head ? Color.white : new Color(1f, 1f, 1f, 0f);
        });
    }

    static bool PointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = Sign(p, a, b);
        float d2 = Sign(p, b, c);
        float d3 = Sign(p, c, a);
        bool neg = d1 < 0f || d2 < 0f || d3 < 0f;
        bool pos = d1 > 0f || d2 > 0f || d3 > 0f;
        return !(neg && pos);
    }

    static float Sign(Vector2 p1, Vector2 p2, Vector2 p3)
        => (p1.x - p3.x) * (p2.y - p3.y) - (p2.x - p3.x) * (p1.y - p3.y);

    // ------------------------------------------------------------------
    // Configs
    // ------------------------------------------------------------------

    static void BuildConfigs()
    {
        _tableCfg = CreateOrLoad<TableConfig>("Assets/ScriptableObjects/TableConfig.asset");
        _ballCfg = CreateOrLoad<BallConfig>("Assets/ScriptableObjects/BallConfig.asset");
        _matchCfg = CreateOrLoad<MatchConfig>("Assets/ScriptableObjects/MatchConfig.asset");
        // Slightly wider framing than round 1 so the board, score chips and
        // both kick buttons share the landscape frame without crowding.
        _tableCfg.cameraPosition = new Vector3(0f, 10.4f, 7.3f);
        _tableCfg.cameraLookTarget = new Vector3(0f, 0f, -0.2f);
        _tableCfg.cameraFieldOfView = 50f;
        EditorUtility.SetDirty(_tableCfg);
        EditorUtility.SetDirty(_ballCfg);
        EditorUtility.SetDirty(_matchCfg);

        SetRodConfig(CreateOrLoad<RodConfig>("Assets/ScriptableObjects/RodConfig_Goalie.asset"),
            "Goalie", 1, 3.3f, 6f, 120f, 0.18f, 0.3f);
        SetRodConfig(CreateOrLoad<RodConfig>("Assets/ScriptableObjects/RodConfig_Defence.asset"),
            "Defence", 2, 2.7f, 6f, 120f, 0.18f, 0.3f);
        SetRodConfig(CreateOrLoad<RodConfig>("Assets/ScriptableObjects/RodConfig_Midfield.asset"),
            "Midfield", 5, 0.9f, 6f, 120f, 0.18f, 0.3f);
        SetRodConfig(CreateOrLoad<RodConfig>("Assets/ScriptableObjects/RodConfig_Attack.asset"),
            "Attack", 3, 2.1f, 6f, 120f, 0.18f, 0.3f);

        // Easy unchanged from the M2 retune; Normal/Hard react faster,
        // mistime less, aim tighter and play per-rod with anticipation.
        SetAI(CreateOrLoad<AIDifficulty>("Assets/ScriptableObjects/AI_Easy.asset"),
            "Easy", 1.8f, 0.35f, 0.45f, 1.2f, 0.5f, 0f, false, 0f, 0f);
        SetAI(CreateOrLoad<AIDifficulty>("Assets/ScriptableObjects/AI_Normal.asset"),
            "Normal", 0.9f, 0.12f, 0.18f, 0.9f, 0.25f, 0.55f, true, 0.6f, 0.05f);
        SetAI(CreateOrLoad<AIDifficulty>("Assets/ScriptableObjects/AI_Hard.asset"),
            "Hard", 0.45f, 0.04f, 0.05f, 0.6f, 0.12f, 0.85f, true, 0.9f, 0.12f);
    }

    static void SetRodConfig(RodConfig cfg, string name, int figures, float travel, float slideSpeed,
        float arc, float swing, float reset)
    {
        if (cfg == null) return;
        cfg.rodName = name;
        cfg.figureCount = figures;
        cfg.travelRange = travel;
        cfg.maxSlideSpeed = slideSpeed;
        cfg.swingArcDegrees = arc;
        cfg.reverseSwingArcDegrees = 105f;
        cfg.swingSeconds = swing;
        cfg.reverseSwingSeconds = 0.16f;
        cfg.resetSeconds = reset;
        cfg.kickCooldownSeconds = 0.10f;
        EditorUtility.SetDirty(cfg);
    }

    static void SetAI(AIDifficulty diff, string name, float reaction, float aimErr, float mistiming,
        float firstDelay, float slideErr, float anticipation, bool perRod, float defensiveBias, float kickReachBonus)
    {
        if (diff == null) return;
        diff.displayName = name;
        diff.reactionTime = reaction;
        diff.aimError = aimErr;
        diff.kickMistiming = mistiming;
        diff.firstShotDelay = firstDelay;
        diff.maxSlideError = slideErr;
        diff.anticipation = anticipation;
        diff.perRodControl = perRod;
        diff.defensiveBias = defensiveBias;
        diff.kickReachBonus = kickReachBonus;
        EditorUtility.SetDirty(diff);
    }

    static T CreateOrLoad<T>(string path) where T : ScriptableObject
    {
        var existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing != null) return existing;
        var created = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(created, path);
        return created;
    }

    // ------------------------------------------------------------------
    // Materials
    // ------------------------------------------------------------------

    // Idempotent: loading an existing asset and retuning it, so BuildAll can
    // be re-run after the assets exist. Values are always (re)applied.
    static Material UrpLit(string name, string path, Color color, float smoothness, float metallic, Texture2D tex = null, Vector2? tiling = null)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.name = name;
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.color = color;
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", metallic);
        if (tex != null) mat.SetTexture("_BaseMap", tex);
        if (tiling.HasValue) mat.SetTextureScale("_BaseMap", tiling.Value);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material SpriteMat(string name, string path, Color color)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Sprites/Default"));
            mat.name = name;
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.color = color;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static PhysicsMaterial PhysMat(string name, string path, float dynFriction, float statFriction, float bounciness,
        PhysicsMaterialCombine frictionCombine, PhysicsMaterialCombine bounceCombine)
    {
        var pm = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
        if (pm == null)
        {
            pm = new PhysicsMaterial(name);
            AssetDatabase.CreateAsset(pm, path);
        }
        pm.dynamicFriction = dynFriction;
        pm.staticFriction = statFriction;
        pm.bounciness = bounciness;
        pm.frictionCombine = frictionCombine;
        pm.bounceCombine = bounceCombine;
        EditorUtility.SetDirty(pm);
        return pm;
    }

    static void BuildMaterials()
    {
        var woodTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/wood_detail.png");
        var pitchTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/pitch_detail.png");
        var gripTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/grip.png");
        var netTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/net.png");
        var ballTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/ball_detail.png");
        var floorTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/floor_detail.png");
        // Matte varnish throughout (smoothness 0.3–0.35, never glossy).
        _woodMat = UrpLit("WoodCabinet", "Assets/Materials/WoodCabinet.mat", Color.white, 0.35f, 0f, woodTex, new Vector2(2f, 1f));
        _woodDarkMat = UrpLit("WoodDark", "Assets/Materials/WoodDark.mat", new Color(0.42f, 0.30f, 0.22f), 0.32f, 0f, woodTex, new Vector2(2f, 1f));
        _woodTrimMat = UrpLit("WoodTrim", "Assets/Materials/WoodTrim.mat", new Color(1.15f, 0.92f, 0.72f), 0.38f, 0f, woodTex, new Vector2(3f, 1f));
        _pitchMat = UrpLit("Pitch", "Assets/Materials/Pitch.mat", Color.white, 0.3f, 0f, pitchTex);
        _pitchLineMat = UrpLit("PitchLines", "Assets/Materials/PitchLines.mat", new Color(0.96f, 0.97f, 0.92f), 0.3f, 0f);
        _chromeMat = UrpLit("ChromeRod", "Assets/Materials/ChromeRod.mat", new Color(0.78f, 0.80f, 0.84f), 0.45f, 0.9f);
        _handleMat = UrpLit("Handle", "Assets/Materials/Handle.mat", Color.white, 0.55f, 0f, gripTex, new Vector2(6f, 1f));
        _redMat = UrpLit("TeamRed", "Assets/Materials/TeamRed.mat", new Color(0.85f, 0.15f, 0.15f), 0.35f, 0.05f);
        _blueMat = UrpLit("TeamBlue", "Assets/Materials/TeamBlue.mat", new Color(0.15f, 0.35f, 0.90f), 0.35f, 0.05f);
        _skinMat = UrpLit("FigureSkin", "Assets/Materials/FigureSkin.mat", new Color(0.92f, 0.68f, 0.50f), 0.35f, 0f);
        _hairMat = UrpLit("FigureHair", "Assets/Materials/FigureHair.mat", new Color(0.10f, 0.08f, 0.07f), 0.4f, 0f);
        _trimWhiteMat = UrpLit("TrimWhite", "Assets/Materials/TrimWhite.mat", new Color(0.96f, 0.96f, 0.94f), 0.35f, 0f);
        _trimDarkMat = UrpLit("TrimDark", "Assets/Materials/TrimDark.mat", new Color(0.08f, 0.09f, 0.12f), 0.45f, 0f);
        _goldTrimMat = UrpLit("GoldTrim", "Assets/Materials/GoldTrim.mat", new Color(0.85f, 0.65f, 0.20f), 0.38f, 0.35f);
        _ballMat = UrpLit("Ball", "Assets/Materials/Ball.mat", Color.white, 0.25f, 0f, ballTex);
        _netMat = UrpLit("GoalNet", "Assets/Materials/GoalNet.mat", Color.white, 0.4f, 0f, netTex, new Vector2(4f, 3f));
        // Real URP transparency (setting _Surface alone left the nets as
        // opaque cream slabs in round 1 screenshots).
        _netMat.SetFloat("_Surface", 1f);
        _netMat.SetFloat("_Blend", 0f);
        _netMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        _netMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        _netMat.SetFloat("_ZWrite", 0f);
        _netMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        _netMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        EditorUtility.SetDirty(_netMat);
        _groundMat = UrpLit("GroundDark", "Assets/Materials/GroundDark.mat", new Color(0.62f, 0.62f, 0.66f), 0.4f, 0f, floorTex, new Vector2(5f, 5f));
        _whiteMat = UrpLit("White", "Assets/Materials/White.mat", Color.white, 0.3f, 0f);
        _trailMat = SpriteMat("Trail", "Assets/Materials/Trail.mat", Color.white);

        _ballPhys = PhysMat("BallPhysics", "Assets/Materials/BallPhysics.physicMaterial", 0.05f, 0.05f, 0.55f, PhysicsMaterialCombine.Minimum, PhysicsMaterialCombine.Maximum);
        _wallPhys = PhysMat("WallPhysics", "Assets/Materials/WallPhysics.physicMaterial", 0.02f, 0.02f, 0.6f, PhysicsMaterialCombine.Minimum, PhysicsMaterialCombine.Maximum);
        _figurePhys = PhysMat("FigurePhysics", "Assets/Materials/FigurePhysics.physicMaterial", 0.05f, 0.05f, 0.4f, PhysicsMaterialCombine.Minimum, PhysicsMaterialCombine.Maximum);
        _pitchPhys = PhysMat("PitchPhysics", "Assets/Materials/PitchPhysics.physicMaterial", 0.08f, 0.08f, 0.05f, PhysicsMaterialCombine.Minimum, PhysicsMaterialCombine.Average);
    }

    /// <summary>URP Particles/Unlit material for bursts, saved as an asset. Loads the shader from its package path — Shader.Find is unreliable in batchmode sessions.</summary>
    static Material BurstMaterial()
    {
        const string path = "Assets/Materials/Burst.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null && mat.shader != null && mat.GetTexture("_BaseMap") != null) return mat;
        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Packages/com.unity.render-pipelines.universal/Shaders/Particles/ParticlesUnlit.shader")
            ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null)
        {
            Debug.LogError("Foosball: URP Particles/Unlit shader not found — refusing to save a burst material with a null shader (that renders magenta).");
            return mat;
        }
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else mat.shader = shader;
        mat.color = Color.white;
        var circle = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/circle.png");
        if (circle != null)
        {
            mat.SetTexture("_BaseMap", circle);
            mat.SetFloat("_Surface", 1f); // transparent
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>1x1 white sprite (Assets/Textures/white.png) for Filled Images — a Filled Image with no sprite renders full whatever fillAmount says.</summary>
    static Sprite WhiteSprite() => SpriteAtPath("Assets/Textures/white.png");

    static Sprite SpriteAtPath(string path)
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (tex == null) { Debug.LogError("Foosball: texture missing at " + path); return null; }
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null && importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.SaveAndReimport();
        }
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null) Debug.LogError("Foosball: " + path + " did not import as a Sprite.");
        return sprite;
    }

    // ------------------------------------------------------------------
    // Prefabs
    // ------------------------------------------------------------------

    static void BuildPrefabs()
    {
        BuildFoosmanPrefab();
        BuildRodPrefab();
        BuildBallPrefab();
        BuildGoalBoxPrefab();
        BuildBurstPrefab();
        BuildConfettiPrefab();
        BuildTablePrefab();
    }

    static void BuildFoosmanPrefab()
    {
        // Single player figure: body + toe, team-colour material swapped per
        // instance in the scene (red/blue). BoxCollider on the root — it is
        // a compound collider of the rod's Rigidbody once parented.
        var go = new GameObject("Foosman");
        var col = go.AddComponent<BoxCollider>();
        col.size = new Vector3(0.28f, 0.62f, 0.22f);
        col.center = new Vector3(0f, -0.31f, 0f);
        col.material = _figurePhys;
        // Detailed figure (polish round 2): team shirt, white chest stripe,
        // dark shorts, skin head, hair cap, team toe with a white sole.
        // Only Body/Toe take the per-instance team material in the scene;
        // the trim materials are shared and stay put.
        DetailBox(go, "Body", new Vector3(0.28f, 0.58f, 0.22f), new Vector3(0f, -0.34f, 0f), _redMat);
        DetailBox(go, "ChestStripe", new Vector3(0.30f, 0.10f, 0.24f), new Vector3(0f, -0.31f, 0f), _trimWhiteMat);
        DetailBox(go, "Shorts", new Vector3(0.30f, 0.16f, 0.24f), new Vector3(0f, -0.52f, 0f), _trimDarkMat);
        DetailBox(go, "Toe", new Vector3(0.36f, 0.10f, 0.25f), new Vector3(0f, -0.60f, 0f), _redMat);
        DetailBox(go, "Sole", new Vector3(0.37f, 0.035f, 0.26f), new Vector3(0f, -0.645f, 0f), _trimWhiteMat);
        var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        head.name = "Head";
        head.transform.SetParent(go.transform);
        head.transform.localPosition = new Vector3(0f, -0.07f, 0f);
        head.transform.localScale = new Vector3(0.29f, 0.26f, 0.24f);
        head.GetComponent<Renderer>().material = _skinMat;
        Object.DestroyImmediate(head.GetComponent<Collider>());
        var hair = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        hair.name = "Hair";
        hair.transform.SetParent(go.transform);
        hair.transform.localPosition = new Vector3(0f, -0.015f, 0f);
        hair.transform.localScale = new Vector3(0.27f, 0.13f, 0.23f);
        hair.GetComponent<Renderer>().material = _hairMat;
        Object.DestroyImmediate(hair.GetComponent<Collider>());
        go.AddComponent<Foosball.Foosman>();
        _foosmanPrefab = PrefabUtility.SaveAsPrefabAsset(go, "Assets/Prefabs/Gameplay/Foosman.prefab");
        Object.DestroyImmediate(go);
    }

    /// <summary>Visual-only detail box (no collider) for prefab detailing.</summary>
    static GameObject DetailBox(GameObject parent, string name, Vector3 size, Vector3 pos, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent.transform);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().material = mat;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    /// <summary>Visual-only cylinder along Z (rod handles, collars, rails).</summary>
    static GameObject DetailCylinderZ(GameObject parent, string name, float radius, float length, Vector3 pos, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent.transform);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        go.transform.localScale = new Vector3(radius * 2f, length * 0.5f, radius * 2f);
        go.GetComponent<Renderer>().material = mat;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static void BuildRodPrefab()
    {
        // Rod root: kinematic Rigidbody + RodController. The steel bar is a
        // child (it never rotates); the SwingPivot child carries the figures
        // and rotates about Z to kick. Figure slots are added per instance
        // in the scene from the Foosman prefab (counts differ per rod type).
        var go = new GameObject("Rod");
        var rb = go.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        var rod = go.AddComponent<Foosball.RodController>();

        // Steel bar along Z at the rod-axis height (round 1 drew it at
        // pitch level, through the figures' feet).
        float axisY = _tableCfg.rodAxisHeight;
        DetailCylinderZ(go, "Bar", 0.075f, 8.9f, new Vector3(0f, axisY, 0f), _chromeMat);

        // Ribbed rubber handles outside the walls, with end caps, bumper
        // collars and a team-colour ring on the near handle.
        foreach (float hz in new[] { -4.18f, 4.18f })
        {
            DetailCylinderZ(go, hz < 0 ? "HandleFar" : "HandleNear",
                0.13f, 0.72f, new Vector3(0f, axisY, hz), _handleMat);
            var cap = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            cap.name = hz < 0 ? "EndCapFar" : "EndCapNear";
            cap.transform.SetParent(go.transform);
            cap.transform.localPosition = new Vector3(0f, axisY, hz + Mathf.Sign(hz) * 0.38f);
            cap.transform.localScale = new Vector3(0.27f, 0.27f, 0.18f);
            cap.GetComponent<Renderer>().material = _trimDarkMat;
            Object.DestroyImmediate(cap.GetComponent<Collider>());
            DetailCylinderZ(go, hz < 0 ? "BumperFar" : "BumperNear",
                0.16f, 0.14f, new Vector3(0f, axisY, hz - Mathf.Sign(hz) * 0.44f), _trimDarkMat);
        }
        DetailCylinderZ(go, "TeamRing", 0.165f, 0.12f, new Vector3(0f, axisY, 3.88f), _redMat);

        // Swing pivot at the rod axis height; figures hang from it.
        var pivot = new GameObject("SwingPivot");
        pivot.transform.SetParent(go.transform);
        pivot.transform.localPosition = new Vector3(0f, _tableCfg.rodAxisHeight, 0f);
        rod.swingPivot = pivot.transform;

        _rodPrefab = PrefabUtility.SaveAsPrefabAsset(go, "Assets/Prefabs/Gameplay/Rod.prefab");
        Object.DestroyImmediate(go);
    }

    static void BuildBallPrefab()
    {
        float r = _tableCfg.ballRadius;
        var go = new GameObject("Ball");
        var col = go.AddComponent<SphereCollider>();
        col.radius = r;
        col.material = _ballPhys;
        var rb = go.AddComponent<Rigidbody>();
        rb.mass = _ballCfg.mass;
        rb.linearDamping = _ballCfg.drag;
        rb.angularDamping = _ballCfg.angularDrag;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        rb.constraints = RigidbodyConstraints.FreezeRotation; // uniform sphere — spin is invisible
        var visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        visual.name = "Visual";
        visual.transform.SetParent(go.transform);
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localScale = new Vector3(r * 2f, r * 2f, r * 2f);
        visual.GetComponent<Renderer>().material = _ballMat;
        Object.DestroyImmediate(visual.GetComponent<Collider>());
        var trail = go.AddComponent<TrailRenderer>();
        trail.material = _trailMat;
        trail.time = 0.25f;
        trail.startWidth = 0.10f;
        trail.endWidth = 0.01f;
        trail.startColor = new Color(1f, 1f, 1f, 0.7f);
        trail.endColor = new Color(1f, 1f, 1f, 0f);
        trail.enabled = false;
        go.AddComponent<Foosball.BallController>();
        _ballPrefab = PrefabUtility.SaveAsPrefabAsset(go, "Assets/Prefabs/Gameplay/Ball.prefab");
        Object.DestroyImmediate(go);
    }

    static void BuildGoalBoxPrefab()
    {
        // Goal box behind the line: frame + net (transparent) + solid net
        // walls so the ball decelerates inside + a trigger that reports
        // when the ball's centre fully crosses the line. The trigger's
        // scoredUponSide is set per instance in the scene.
        float halfGoal = _tableCfg.goalWidth * 0.5f;
        float depth = _tableCfg.goalDepth;
        var go = new GameObject("GoalBox");
        // Frame: two posts + crossbar (chrome).
        Box(go, "PostLeft", new Vector3(0.09f, _tableCfg.goalHeight, 0.09f), new Vector3(0f, _tableCfg.goalHeight / 2f, -halfGoal), _chromeMat, _wallPhys);
        Box(go, "PostRight", new Vector3(0.09f, _tableCfg.goalHeight, 0.09f), new Vector3(0f, _tableCfg.goalHeight / 2f, halfGoal), _chromeMat, _wallPhys);
        Box(go, "Crossbar", new Vector3(0.09f, 0.09f, _tableCfg.goalWidth), new Vector3(0f, _tableCfg.goalHeight, 0f), _chromeMat, _wallPhys);
        // Net: back + sides + top, transparent so the ball stays visible.
        Box(go, "NetBack", new Vector3(0.04f, _tableCfg.goalHeight, _tableCfg.goalWidth), new Vector3(depth, _tableCfg.goalHeight / 2f, 0f), _netMat, _wallPhys);
        Box(go, "NetSideLeft", new Vector3(depth, _tableCfg.goalHeight, 0.04f), new Vector3(depth / 2f, _tableCfg.goalHeight / 2f, -halfGoal), _netMat, _wallPhys);
        Box(go, "NetSideRight", new Vector3(depth, _tableCfg.goalHeight, 0.04f), new Vector3(depth / 2f, _tableCfg.goalHeight / 2f, halfGoal), _netMat, _wallPhys);
        Box(go, "NetTop", new Vector3(depth, 0.04f, _tableCfg.goalWidth), new Vector3(depth / 2f, _tableCfg.goalHeight, 0f), _netMat, _wallPhys);
        // Detailing (polish round 2): collection tray, back cushion, wood
        // top cover, side cheeks and a team accent strip on the crossbar
        // (coloured per instance in the scene).
        DetailBox(go, "Tray", new Vector3(depth + 0.30f, 0.06f, _tableCfg.goalWidth + 0.55f),
            new Vector3(depth / 2f, -0.03f, 0f), _woodDarkMat);
        DetailBox(go, "BackCushion", new Vector3(0.07f, _tableCfg.goalHeight * 0.82f, _tableCfg.goalWidth * 0.92f),
            new Vector3(depth - 0.05f, _tableCfg.goalHeight * 0.44f, 0f), _trimDarkMat);
        DetailBox(go, "TopCover", new Vector3(depth + 0.24f, 0.10f, _tableCfg.goalWidth + 0.42f),
            new Vector3(depth / 2f, _tableCfg.goalHeight + 0.10f, 0f), _woodMat);
        DetailBox(go, "CheekLeft", new Vector3(depth + 0.18f, _tableCfg.goalHeight + 0.16f, 0.10f),
            new Vector3(depth / 2f, _tableCfg.goalHeight * 0.48f, -halfGoal - 0.10f), _woodMat);
        DetailBox(go, "CheekRight", new Vector3(depth + 0.18f, _tableCfg.goalHeight + 0.16f, 0.10f),
            new Vector3(depth / 2f, _tableCfg.goalHeight * 0.48f, halfGoal + 0.10f), _woodMat);
        DetailBox(go, "GoalAccent", new Vector3(0.05f, 0.13f, _tableCfg.goalWidth),
            new Vector3(-0.07f, _tableCfg.goalHeight, 0f), _goldTrimMat);
        // Trigger volume inside the box.
        var triggerGo = new GameObject("GoalTrigger");
        triggerGo.transform.SetParent(go.transform);
        triggerGo.transform.localPosition = new Vector3(depth / 2f, _tableCfg.goalHeight / 2f, 0f);
        var triggerCol = triggerGo.AddComponent<BoxCollider>();
        triggerCol.isTrigger = true;
        triggerCol.size = new Vector3(depth, _tableCfg.goalHeight, _tableCfg.goalWidth);
        triggerGo.AddComponent<Foosball.GoalTrigger>();
        _goalBoxPrefab = PrefabUtility.SaveAsPrefabAsset(go, "Assets/Prefabs/Gameplay/GoalBox.prefab");
        Object.DestroyImmediate(go);
    }

    static void BuildBurstPrefab()
    {
        var go = new GameObject("Burst");
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.duration = 0.5f;
        main.loop = false;
        main.startLifetime = 0.45f;
        main.startSpeed = 2.6f;
        main.startSize = 0.09f;
        main.gravityModifier = 0.8f;
        main.playOnAwake = false;
        var em = ps.emission;
        em.enabled = true;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 22) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.08f;
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.material = BurstMaterial();
        go.AddComponent<Foosball.ParticleReturner>();
        _burstPrefab = PrefabUtility.SaveAsPrefabAsset(go, "Assets/Prefabs/VFX/Burst.prefab");
        Object.DestroyImmediate(go);
    }

    static void BuildConfettiPrefab()
    {
        var go = new GameObject("Confetti");
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.duration = 1.6f;
        main.loop = false;
        main.startLifetime = 1.3f;
        main.startSpeed = 0.9f;
        main.startSize = 0.07f;
        main.gravityModifier = 0.7f;
        main.playOnAwake = false;
        var em = ps.emission;
        em.enabled = true;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 20) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(1.2f, 0.1f, 1.2f);
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.material = BurstMaterial();
        go.AddComponent<Foosball.ParticleReturner>();
        _confettiPrefab = PrefabUtility.SaveAsPrefabAsset(go, "Assets/Prefabs/VFX/Confetti.prefab");
        Object.DestroyImmediate(go);
    }

    static void BuildTablePrefab()
    {
        var cfg = _tableCfg;
        float L = cfg.playfieldLength, W = cfg.playfieldWidth;
        var root = new GameObject("Table");

        // Pitch slab (top face at Y = 0) with mowing stripes.
        Box(root, "Pitch", new Vector3(L, 0.06f, W), new Vector3(0f, -0.03f, 0f), _pitchMat, _pitchPhys);
        // Cabinet below the pitch.
        Box(root, "Cabinet", new Vector3(L + 0.6f, 0.9f, W + 0.6f), new Vector3(0f, -0.51f, 0f), _woodMat, null);

        // Cabinet detailing (polish round 2): plinth, aprons with gold
        // trim, legs with feet, and a centre name plate on the near apron.
        DetailBox(root, "BasePlinth", new Vector3(L + 1.0f, 0.28f, W + 1.0f), new Vector3(0f, -1.02f, 0f), _woodDarkMat);
        foreach (float zs in new[] { -1f, 1f })
        {
            DetailBox(root, zs > 0 ? "ApronNear" : "ApronFar",
                new Vector3(L + 0.8f, 0.55f, 0.18f), new Vector3(0f, -0.55f, zs * (W / 2f + 0.36f)), _woodMat);
            DetailBox(root, zs > 0 ? "ApronTrimNear" : "ApronTrimFar",
                new Vector3(L + 0.84f, 0.07f, 0.05f), new Vector3(0f, -0.28f, zs * (W / 2f + 0.47f)), _goldTrimMat);
        }
        foreach (float xs in new[] { -1f, 1f })
        {
            DetailBox(root, xs > 0 ? "ApronRight" : "ApronLeft",
                new Vector3(0.18f, 0.55f, W + 0.8f), new Vector3(xs * (L / 2f + 0.36f), -0.55f, 0f), _woodMat);
            DetailBox(root, xs > 0 ? "ApronTrimRight" : "ApronTrimLeft",
                new Vector3(0.05f, 0.07f, W + 0.84f), new Vector3(xs * (L / 2f + 0.47f), -0.28f, 0f), _goldTrimMat);
        }
        DetailBox(root, "NamePlate", new Vector3(2.3f, 0.30f, 0.05f), new Vector3(0f, -0.58f, W / 2f + 0.48f), _goldTrimMat);
        DetailBox(root, "NamePlateInset", new Vector3(2.05f, 0.19f, 0.03f), new Vector3(0f, -0.58f, W / 2f + 0.51f), _trimDarkMat);
        foreach (float xs in new[] { -1f, 1f })
            foreach (float zs in new[] { -1f, 1f })
            {
                DetailBox(root, "Leg", new Vector3(0.55f, 0.85f, 0.55f),
                    new Vector3(xs * (L / 2f - 0.45f), -1.38f, zs * (W / 2f - 0.35f)), _woodDarkMat);
                DetailBox(root, "Foot", new Vector3(0.78f, 0.12f, 0.78f),
                    new Vector3(xs * (L / 2f - 0.45f), -1.84f, zs * (W / 2f - 0.35f)), _trimDarkMat);
            }

        // Walls: long walls full length; end walls split around the goal mouth.
        float wh = cfg.wallHeight, wt = cfg.wallThickness;
        Box(root, "WallNear", new Vector3(L + wt * 2f, wh, wt), new Vector3(0f, wh / 2f, W / 2f + wt / 2f), _woodMat, _wallPhys);
        Box(root, "WallFar", new Vector3(L + wt * 2f, wh, wt), new Vector3(0f, wh / 2f, -W / 2f - wt / 2f), _woodMat, _wallPhys);
        float halfGoal = cfg.goalWidth / 2f;
        float segLen = (W / 2f + wt) - halfGoal; // end-wall segment from the goal edge to the corner
        float segZ = halfGoal + segLen / 2f;
        foreach (float xs in new[] { -1f, 1f })
        {
            Box(root, xs < 0 ? "WallLeftNorth" : "WallRightNorth", new Vector3(wt, wh, segLen), new Vector3(xs * (L / 2f + wt / 2f), wh / 2f, segZ), _woodMat, _wallPhys);
            Box(root, xs < 0 ? "WallLeftSouth" : "WallRightSouth", new Vector3(wt, wh, segLen), new Vector3(xs * (L / 2f + wt / 2f), wh / 2f, -segZ), _woodMat, _wallPhys);
        }

        // Rail caps, inner cushion strips and corner caps.
        foreach (float zs in new[] { -1f, 1f })
        {
            DetailBox(root, zs > 0 ? "RailCapNear" : "RailCapFar",
                new Vector3(L + 0.9f, 0.12f, 0.50f), new Vector3(0f, wh + 0.06f, zs * (W / 2f + wt / 2f)), _woodTrimMat);
            DetailBox(root, zs > 0 ? "CushionNear" : "CushionFar",
                new Vector3(L, 0.10f, 0.10f), new Vector3(0f, wh - 0.07f, zs * (W / 2f - 0.02f)), _trimDarkMat);
        }
        foreach (float xs in new[] { -1f, 1f })
            foreach (float zs in new[] { -1f, 1f })
            {
                DetailBox(root, "EndRailCap", new Vector3(0.50f, 0.12f, segLen),
                    new Vector3(xs * (L / 2f + wt / 2f), wh + 0.06f, zs * segZ), _woodTrimMat);
                var cap = DetailBox(root, "CornerCap", new Vector3(0.78f, 0.16f, 0.78f),
                    new Vector3(xs * (L / 2f + wt / 2f), wh + 0.10f, zs * (W / 2f + wt / 2f)), _woodDarkMat);
                cap.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            }

        // Rod bearing blocks where the rods pass through the long walls.
        for (int i = 0; i < 8; i++)
            foreach (float zs in new[] { -1f, 1f })
                DetailCylinderZ(root, "RodBearing", 0.17f, 0.42f,
                    new Vector3(-5.25f + i * 1.5f, cfg.rodAxisHeight, zs * (W / 2f + wt / 2f)), _trimDarkMat);

        // Score abacus on the far rail: five red beads, five blue beads.
        DetailBox(root, "AbacusBar", new Vector3(4.6f, 0.05f, 0.05f),
            new Vector3(0f, wh + 0.24f, -W / 2f - wt / 2f), _chromeMat);
        for (int i = 0; i < 5; i++)
        {
            foreach (float xs in new[] { -1f, 1f })
            {
                var bead = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bead.name = xs < 0 ? "AbacusBeadRed" : "AbacusBeadBlue";
                bead.transform.SetParent(root.transform);
                bead.transform.localPosition = new Vector3(
                    xs * (0.55f + i * 0.42f), wh + 0.24f, -W / 2f - wt / 2f);
                bead.transform.localScale = new Vector3(0.24f, 0.24f, 0.24f);
                bead.GetComponent<Renderer>().material = xs < 0 ? _redMat : _blueMat;
                Object.DestroyImmediate(bead.GetComponent<Collider>());
            }
        }

        // Corner ramps: diagonal blocks that keep the ball in play, with a
        // dark cap and gold stripe so they read as fitted corner pieces.
        foreach (float xs in new[] { -1f, 1f })
            foreach (float zs in new[] { -1f, 1f })
            {
                var ramp = Box(root, "CornerRamp", new Vector3(0.9f, 0.5f, 0.9f),
                    new Vector3(xs * (L / 2f - 0.35f), 0.25f, zs * (W / 2f - 0.35f)), _woodDarkMat, _wallPhys);
                ramp.transform.localRotation = Quaternion.Euler(0f, 45f * xs * zs, 0f);
                var rampCap = DetailBox(root, "CornerRampCap", new Vector3(0.95f, 0.08f, 0.60f),
                    new Vector3(xs * (L / 2f - 0.35f), 0.53f, zs * (W / 2f - 0.35f)), _woodTrimMat);
                rampCap.transform.localRotation = Quaternion.Euler(0f, 45f * xs * zs, 0f);
            }

        // Pitch markings (thin white boxes just above the pitch, y = 0.005).
        float ly = 0.005f;
        // Boundary inset.
        foreach (float zs in new[] { -1f, 1f })
            DetailBox(root, "LineBoundarySide", new Vector3(L - 0.36f, 0.012f, 0.07f),
                new Vector3(0f, ly, zs * (W / 2f - 0.18f)), _pitchLineMat);
        foreach (float xs in new[] { -1f, 1f })
            DetailBox(root, "LineBoundaryEnd", new Vector3(0.07f, 0.012f, W - 0.36f),
                new Vector3(xs * (L / 2f - 0.18f), ly, 0f), _pitchLineMat);
        DetailBox(root, "LineCentre", new Vector3(0.08f, 0.012f, W - 0.36f), new Vector3(0f, ly, 0f), _pitchLineMat);
        // Centre circle (segmented ring) + spot.
        for (int i = 0; i < 20; i++)
        {
            float a = i / 20f * Mathf.PI * 2f;
            var seg = DetailBox(root, "CentreCircleSeg", new Vector3(0.34f, 0.012f, 0.07f),
                new Vector3(Mathf.Cos(a) * 1.05f, ly, Mathf.Sin(a) * 1.05f), _pitchLineMat);
            seg.transform.localRotation = Quaternion.Euler(0f, -(a * Mathf.Rad2Deg + 90f), 0f);
        }
        var spot = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        spot.name = "CentreSpot";
        spot.transform.SetParent(root.transform);
        spot.transform.localPosition = new Vector3(0f, ly, 0f);
        spot.transform.localScale = new Vector3(0.22f, 0.012f, 0.22f);
        spot.GetComponent<Renderer>().material = _pitchLineMat;
        Object.DestroyImmediate(spot.GetComponent<Collider>());
        // Goal-area boxes, penalty arcs and spots at each end.
        foreach (float xs in new[] { -1f, 1f })
        {
            float gx = xs * (L / 2f - 0.6f);
            DetailBox(root, "GoalAreaTop", new Vector3(1.2f, 0.012f, 0.08f), new Vector3(gx, ly, 1.5f), _pitchLineMat);
            DetailBox(root, "GoalAreaBottom", new Vector3(1.2f, 0.012f, 0.08f), new Vector3(gx, ly, -1.5f), _pitchLineMat);
            DetailBox(root, "GoalAreaInner", new Vector3(0.08f, 0.012f, 3.0f), new Vector3(xs * (L / 2f - 1.2f), ly, 0f), _pitchLineMat);
            for (int i = 0; i < 9; i++)
            {
                float a = Mathf.Lerp(-1.15f, 1.15f, i / 8f);
                var seg = DetailBox(root, "PenaltyArcSeg", new Vector3(0.34f, 0.012f, 0.07f),
                    new Vector3(xs * (L / 2f - Mathf.Cos(a) * 1.75f), ly, Mathf.Sin(a) * 1.75f), _pitchLineMat);
                seg.transform.localRotation = Quaternion.Euler(0f, xs * a * Mathf.Rad2Deg - 90f, 0f);
            }
            var pSpot = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pSpot.name = "PenaltySpot";
            pSpot.transform.SetParent(root.transform);
            pSpot.transform.localPosition = new Vector3(xs * (L / 2f - 1.75f), ly, 0f);
            pSpot.transform.localScale = new Vector3(0.18f, 0.012f, 0.18f);
            pSpot.GetComponent<Renderer>().material = _pitchLineMat;
            Object.DestroyImmediate(pSpot.GetComponent<Collider>());
        }

        _tablePrefab = PrefabUtility.SaveAsPrefabAsset(root, "Assets/Prefabs/Gameplay/Table.prefab");
        Object.DestroyImmediate(root);
    }

    static GameObject Box(GameObject parent, string name, Vector3 size, Vector3 pos, Material mat, PhysicsMaterial phys)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent.transform);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().material = mat;
        if (phys != null) go.GetComponent<BoxCollider>().material = phys;
        else Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    // ------------------------------------------------------------------
    // Scene
    // ------------------------------------------------------------------

    // Rod index -> type (X order): 0 goalie, 1 defence, 2 attack, 3 midfield,
    // 4 midfield, 5 attack, 6 defence, 7 goalie. Rods 0,1,3,5 = Player1 (red);
    // rods 2,4,6,7 = Player2 (blue).
    static readonly int[] RodOwner = { 0, 0, 1, 0, 1, 0, 1, 1 };
    static readonly string[] RodType = { "Goalie", "Defence", "Attack", "Midfield", "Midfield", "Attack", "Defence", "Goalie" };

    static void BuildScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        // Camera: top-down with a slight tilt from the near (+Z) side, so the
        // 12x7 table fills a 16:9 landscape frame. Framing is data in
        // TableConfig; the authored transform matters in edit mode and for
        // screenshots (CameraRig only re-aims the shake offset in play).
        var cam = Camera.main;
        cam.name = "Main Camera";
        cam.transform.position = _tableCfg.cameraPosition;
        cam.transform.rotation = Quaternion.LookRotation((_tableCfg.cameraLookTarget - _tableCfg.cameraPosition).normalized, Vector3.up);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.10f, 0.07f, 0.05f);
        cam.fieldOfView = _tableCfg.cameraFieldOfView;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 100f;
        var rig = cam.gameObject.AddComponent<Foosball.CameraRig>();

        var light = Object.FindFirstObjectByType<Light>();
        light.name = "KeyLight";
        light.transform.rotation = Quaternion.Euler(55f, -25f, 0f);
        light.color = new Color(1f, 0.92f, 0.80f);
        light.intensity = 1.25f;
        light.shadows = LightShadows.Soft;
        light.shadowStrength = 0.75f;
        // Cool fill from the opposite side (no shadows) + warm overhead
        // point so figures and chrome read against the pitch.
        var fillGo = new GameObject("FillLight");
        var fill = fillGo.AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.transform.rotation = Quaternion.Euler(40f, 140f, 0f);
        fill.color = new Color(0.75f, 0.85f, 1f);
        fill.intensity = 0.35f;
        fill.shadows = LightShadows.None;
        var overheadGo = new GameObject("OverheadLight");
        overheadGo.transform.position = new Vector3(0f, 6.5f, 0f);
        var overhead = overheadGo.AddComponent<Light>();
        overhead.type = LightType.Point;
        overhead.color = new Color(1f, 0.88f, 0.72f);
        overhead.intensity = 18f;
        overhead.range = 16f;
        overhead.shadows = LightShadows.None;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.52f, 0.50f, 0.46f);
        RenderSettings.ambientEquatorColor = new Color(0.40f, 0.36f, 0.30f);
        RenderSettings.ambientGroundColor = new Color(0.20f, 0.16f, 0.12f);
        RenderSettings.fog = false;

        // Ground (dark plank floor under the table legs).
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.position = new Vector3(0f, -1.90f, 0f);
        ground.transform.localScale = new Vector3(7f, 1f, 7f);
        ground.GetComponent<Renderer>().material = _groundMat;
        Object.DestroyImmediate(ground.GetComponent<Collider>());

        // Table.
        var tableGo = (GameObject)PrefabUtility.InstantiatePrefab(_tablePrefab);
        tableGo.name = "Table";

        // Rods: 8 instances from the one Rod prefab; figures per instance
        // from the Foosman prefab (counts differ per rod type).
        var rodsParent = new GameObject("Rods").transform;
        var rods = new Foosball.RodController[8];
        for (int i = 0; i < 8; i++)
        {
            var rodGo = (GameObject)PrefabUtility.InstantiatePrefab(_rodPrefab, rodsParent);
            rodGo.name = "Rod_" + i + "_" + RodType[i] + "_P" + (RodOwner[i] + 1);
            rodGo.transform.position = new Vector3(-5.25f + i * 1.5f, 0f, 0f);
            var rod = rodGo.GetComponent<Foosball.RodController>();
            rod.rodIndex = i;
            rod.ownerSide = RodOwner[i];
            rod.config = AssetDatabase.LoadAssetAtPath<Foosball.RodConfig>("Assets/ScriptableObjects/RodConfig_" + RodType[i] + ".asset");
            int count = rod.config.figureCount;
            rod.figures = new Transform[count];
            var pivot = rod.swingPivot;
            var teamMat = RodOwner[i] == 0 ? _redMat : _blueMat;
            for (int j = 0; j < count; j++)
            {
                var figGo = (GameObject)PrefabUtility.InstantiatePrefab(_foosmanPrefab, pivot);
                figGo.name = "Foosman_" + j;
                // Figure root sits AT the pivot (the body hangs below it).
                figGo.transform.localPosition = new Vector3(0f, 0f, (j - (count - 1) / 2f) * _tableCfg.figureSpacing);
                figGo.transform.localRotation = Quaternion.identity;
                foreach (var rend in figGo.GetComponentsInChildren<MeshRenderer>())
                    if (rend.gameObject.name == "Body" || rend.gameObject.name == "Toe")
                        rend.sharedMaterial = teamMat;
                var foosman = figGo.GetComponent<Foosball.Foosman>();
                foosman.rod = rod;
                foosman.figureIndex = j;
                rod.figures[j] = figGo.transform;
            }
            var teamRing = rodGo.transform.Find("TeamRing");
            if (teamRing != null)
                teamRing.GetComponent<MeshRenderer>().sharedMaterial = teamMat;
            rods[i] = rod;
        }

        // Ball.
        var ballGo = (GameObject)PrefabUtility.InstantiatePrefab(_ballPrefab);
        ballGo.name = "Ball";
        ballGo.transform.position = new Vector3(0f, _tableCfg.ballRadius, 0f);
        var ball = ballGo.GetComponent<Foosball.BallController>();

        // Goal boxes: +X goal unrotated (net extends +X), -X goal rotated 180 deg.
        var goals = new Foosball.GoalTrigger[2];
        var goalPlus = (GameObject)PrefabUtility.InstantiatePrefab(_goalBoxPrefab);
        goalPlus.name = "GoalBox_P2";
        goalPlus.transform.position = new Vector3(6f, 0f, 0f);
        var trigPlus = goalPlus.GetComponentInChildren<Foosball.GoalTrigger>();
        trigPlus.scoredUponSide = 1;
        goals[1] = trigPlus;
        var accentPlus = goalPlus.transform.Find("GoalAccent");
        if (accentPlus != null) accentPlus.GetComponent<MeshRenderer>().sharedMaterial = _blueMat;
        var goalMinus = (GameObject)PrefabUtility.InstantiatePrefab(_goalBoxPrefab);
        goalMinus.name = "GoalBox_P1";
        goalMinus.transform.position = new Vector3(-6f, 0f, 0f);
        goalMinus.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        var trigMinus = goalMinus.GetComponentInChildren<Foosball.GoalTrigger>();
        trigMinus.scoredUponSide = 0;
        goals[0] = trigMinus;
        var accentMinus = goalMinus.transform.Find("GoalAccent");
        if (accentMinus != null) accentMinus.GetComponent<MeshRenderer>().sharedMaterial = _redMat;

        // Managers.
        var gmGo = new GameObject("GameManager");
        var gm = gmGo.AddComponent<Foosball.GameManager>();
        gm.tableConfig = _tableCfg;
        gm.ballConfig = _ballCfg;
        gm.matchConfig = _matchCfg;
        gm.aiDifficulties = new[]
        {
            AssetDatabase.LoadAssetAtPath<Foosball.AIDifficulty>("Assets/ScriptableObjects/AI_Easy.asset"),
            AssetDatabase.LoadAssetAtPath<Foosball.AIDifficulty>("Assets/ScriptableObjects/AI_Normal.asset"),
            AssetDatabase.LoadAssetAtPath<Foosball.AIDifficulty>("Assets/ScriptableObjects/AI_Hard.asset"),
        };
        gm.rods = rods;
        gm.ball = ball;
        gm.goals = goals;
        gm.cameraRig = rig;
        var local1 = gmGo.AddComponent<Foosball.LocalPlayerController>();
        local1.playerIndex = 0;
        var local2 = gmGo.AddComponent<Foosball.LocalPlayerController>();
        local2.playerIndex = 1;
        local2.enabled = false; // enabled by GameManager in 2-player mode
        gm.localControllers = new[] { local1, local2 };
        var ai = gmGo.AddComponent<Foosball.AIController>();
        ai.enabled = false; // enabled by GameManager in VsAI mode
        gm.aiController = ai;

        // Audio: 9 pre-placed AudioSources on the AudioManager object
        // (8 SFX pool + 1 dedicated music source).
        var audioGo = new GameObject("AudioManager");
        var audio = audioGo.AddComponent<Foosball.AudioManager>();
        AudioSource musicSrc = null;
        for (int i = 0; i < 9; i++)
        {
            var src = audioGo.AddComponent<AudioSource>();
            src.playOnAwake = false;
            if (i == 8) musicSrc = src;
        }
        if (musicSrc != null) musicSrc.loop = true;
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Audio/FoosballMixer.mixer");
        if (mixer != null)
        {
            audio.mixer = mixer;
            audio.musicGroup = FindMixerGroup(mixer, "Music");
            audio.sfxGroup = FindMixerGroup(mixer, "SFX");
            audio.uiGroup = FindMixerGroup(mixer, "UI");
            if (musicSrc != null) musicSrc.outputAudioMixerGroup = audio.musicGroup;
        }
        else Debug.LogWarning("Foosball: FoosballMixer.mixer not found — run MixerBuilder.CreateMixer, then re-run SceneBuilder.");
        audio.musicSource = musicSrc;
        gm.audioManager = audio;

        // Effects: 16 pre-placed systems under a pre-placed FxPool
        // transform (10 Burst + 6 Confetti — the pool hands out only these
        // instances, never creates any). Sized to the worst case: a match
        // win fires 5 confetti while the winning goal's 3 bursts are still
        // alive, plus up to 2 impact puffs, plus margin (10 was exhausted
        // in QA run 6: 4 pool-exhausted errors at the match win).
        var fxGo = new GameObject("Fx");
        var fx = fxGo.AddComponent<Foosball.Fx>();
        var poolGo = new GameObject("FxPool");
        poolGo.transform.SetParent(fxGo.transform);
        fx.poolParent = poolGo.transform;
        fx.burstSystems = new ParticleSystem[16];
        for (int i = 0; i < 16; i++)
        {
            var prefab = i < 10 ? _burstPrefab : _confettiPrefab;
            var burstGo = (GameObject)PrefabUtility.InstantiatePrefab(prefab, poolGo.transform);
            burstGo.name = (i < 10 ? "Burst_" : "Confetti_") + i;
            burstGo.SetActive(false);
            fx.burstSystems[i] = burstGo.GetComponent<ParticleSystem>();
        }
        gm.fx = fx;

        // Event system (required for uGUI buttons).
        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        // UI (wires gm.ui).
        BuildUI(gm);

        // Stage the table for the menu backdrop.
        gm.StageDemo();

        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Game.unity");
        Debug.Log("Foosball: Game scene saved.");
    }

    static AudioMixerGroup FindMixerGroup(AudioMixer mixer, string name)
    {
        foreach (var path in new[] { "Master/" + name, name })
        {
            var groups = mixer.FindMatchingGroups(path);
            if (groups != null && groups.Length > 0) return groups[0];
        }
        Debug.LogWarning("Foosball: mixer group '" + name + "' not found in FoosballMixer.");
        return null;
    }

    static void SetPlayerSettings()
    {
        PlayerSettings.companyName = "Giggle Galaxy";
        PlayerSettings.productName = "Foosball 3D";
        // Landscape: ScreenOrientation.LandscapeLeft = 3.
        var ps = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
        var orient = ps.FindProperty("defaultScreenOrientation");
        if (orient != null) { orient.intValue = 3; ps.ApplyModifiedProperties(); }
    }

    static void SetBuildSettings()
    {
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene("Assets/Scenes/Game.unity", true)
        };
    }

    // ------------------------------------------------------------------
    // UI (uGUI, built from code — landscape 1280x720 reference)
    // ------------------------------------------------------------------

    static Font _uiFont;
    static Font UiFont => _uiFont ?? (_uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
    static Foosball.UIManager _ui;

    static void BuildUI(Foosball.GameManager gm)
    {
        var canvasGo = new GameObject("Canvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        _ui = canvasGo.AddComponent<Foosball.UIManager>();
        gm.ui = _ui;

        // ---- Menu ----
        var menu = MakePanel(canvasGo, "MenuPanel", new Color(0.05f, 0.06f, 0.09f, 0.88f));
        MakeText(menu, "Title", "FOOSBALL 3D", 72, new Vector2(0f, 238f), new Vector2(900f, 100f), Gold, true, TextAnchor.MiddleCenter);
        MakeDecorImage(menu, "TitleAccent", new Vector2(0f, 196f), new Vector2(420f, 5f), Gold);
        MakeText(menu, "Subtitle", "Table football — drag, two-way kick, first to 5 wins", 26, new Vector2(0f, 168f), new Vector2(900f, 40f), Color.white, false, TextAnchor.MiddleCenter);
        MakeButton(menu, "PlayVsAIButton", "PLAY VS AI", 30, new Vector2(0f, 88f), new Vector2(340f, 66f), Gold,
            _ui.OnPlayVsAIButton);
        MakeButton(menu, "TwoPlayersButton", "2 PLAYERS", 30, new Vector2(0f, 8f), new Vector2(340f, 66f), ButtonDark,
            _ui.OnPlay2PButton);
        MakeButton(menu, "ModeSelectButton", "MATCH SETUP", 24, new Vector2(0f, -64f), new Vector2(340f, 56f), ButtonDark,
            _ui.OnModeSelectButton);
        MakeButton(menu, "SettingsButton", "SETTINGS", 24, new Vector2(0f, -132f), new Vector2(340f, 56f), ButtonDark,
            _ui.OnSettingsButton);
        MakeButton(menu, "HowToButton", "HOW TO PLAY", 24, new Vector2(0f, -200f), new Vector2(340f, 56f), ButtonDark,
            _ui.OnHowToButton);
        _ui.menuPanel = menu;
        _ui.winsText = MakeText(menu, "WinsText", "", 20, new Vector2(-430f, -330f), new Vector2(420f, 30f), new Color(0.8f, 0.8f, 0.8f), false, TextAnchor.MiddleLeft).GetComponent<Text>();
        _ui.versionText = MakeText(menu, "VersionText", "", 18, new Vector2(430f, -330f), new Vector2(420f, 30f), new Color(0.7f, 0.7f, 0.7f), false, TextAnchor.MiddleRight).GetComponent<Text>();
        _ui.muteButtonText = MakeText(menu, "MuteText", "SOUND: ON", 20, new Vector2(0f, -272f), new Vector2(300f, 30f), Color.white, false, TextAnchor.MiddleCenter).GetComponent<Text>();
        MakeButton(menu, "MuteButton", "", 20, new Vector2(0f, -272f), new Vector2(300f, 40f), new Color(0f, 0f, 0f, 0f),
            _ui.OnMuteButton);

        // ---- Mode select ----
        var mode = MakePanel(canvasGo, "ModeSelectPanel", new Color(0.05f, 0.06f, 0.09f, 0.92f));
        MakeText(mode, "Title", "MATCH SETUP", 48, new Vector2(0f, 252f), new Vector2(700f, 64f), Gold, true, TextAnchor.MiddleCenter);
        _ui.difficultyText = MakeText(mode, "DifficultyText", "Difficulty: Normal", 28, new Vector2(0f, 178f), new Vector2(600f, 40f), Color.white, false, TextAnchor.MiddleCenter).GetComponent<Text>();
        MakeButton(mode, "DifficultyButton", "CHANGE DIFFICULTY", 22, new Vector2(0f, 122f), new Vector2(340f, 52f), ButtonDark,
            _ui.OnDifficultyButton);
        _ui.matchLengthText = MakeText(mode, "MatchLengthText", "First to 5", 28, new Vector2(0f, 58f), new Vector2(600f, 40f), Color.white, false, TextAnchor.MiddleCenter).GetComponent<Text>();
        MakeButton(mode, "MatchLengthButton", "CHANGE LENGTH", 22, new Vector2(0f, 2f), new Vector2(340f, 52f), ButtonDark,
            _ui.OnMatchLengthButton);
        _ui.bestOfThreeText = MakeText(mode, "BestOfThreeText", "Best of 3: OFF", 28, new Vector2(0f, -62f), new Vector2(600f, 40f), Color.white, false, TextAnchor.MiddleCenter).GetComponent<Text>();
        MakeButton(mode, "BestOfThreeButton", "TOGGLE BEST OF 3", 22, new Vector2(0f, -118f), new Vector2(340f, 52f), ButtonDark,
            _ui.OnBestOfThreeButton);
        MakeButton(mode, "StartButton", "START MATCH", 28, new Vector2(-180f, -208f), new Vector2(320f, 62f), Gold,
            _ui.OnPlayVsAIButton);
        MakeButton(mode, "BackButton", "BACK", 22, new Vector2(180f, -208f), new Vector2(320f, 62f), ButtonDark,
            _ui.OnModeSelectBackButton);
        MakeText(mode, "Hint", "More options (volumes, shot clock, quality…) in SETTINGS", 19,
            new Vector2(0f, -282f), new Vector2(900f, 32f), new Color(0.75f, 0.75f, 0.75f), false, TextAnchor.MiddleCenter);
        _ui.modeSelectPanel = mode;

        // ---- Settings (reachable from menu AND pause) ----
        BuildSettingsPanel(canvasGo);

        // ---- How to play ----
        var howTo = MakePanel(canvasGo, "HowToPanel", new Color(0.05f, 0.06f, 0.09f, 0.95f));
        MakeText(howTo, "Title", "HOW TO PLAY", 44, new Vector2(0f, 220f), new Vector2(700f, 60f), Gold, true, TextAnchor.MiddleCenter);
        MakeText(howTo, "Body",
            "DRAG UP/DOWN on the table to slide your rods (finger or mouse).\n" +
            "GOLD button / RIGHT arrow: CLOCKWISE kick — forward, toward goal.\n" +
            "TEAL button / LEFT arrow: ANTI-CLOCKWISE kick — backward pass/trap.\n" +
            "PC P1: Up/Down or W/S slide, Space/F also clockwise, keys 1-4 rod.\n" +
            "PC P2 (2 players): I/K slide, L clockwise, J anti-clockwise, 7-0 rod.\n" +
            "Touch 2P: P2 drags/buttons on the left, P1 on the right.\n\n" +
            "First to 5 goals wins (or 10 / best of 3 — see Settings).\n" +
            "Serve from the middle figure of your 5-rod. The ball must touch\n" +
            "two figures before a goal counts. Shot clock expiry gives the\n" +
            "ball to the opponent. No spinning: both swings are capped.",
            21, new Vector2(0f, -24f), new Vector2(1080f, 400f), Color.white, false, TextAnchor.MiddleCenter);
        MakeButton(howTo, "CloseButton", "GOT IT", 26, new Vector2(0f, -270f), new Vector2(240f, 60f), Gold,
            _ui.OnHowToCloseButton);
        _ui.howToPanel = howTo;
        howTo.SetActive(false);

        // ---- HUD (polish round 2) ----
        // Score chips at the top corners, target + shot clock in a centred
        // panel, pause + drag hint bottom-centre, and two thumb-sized kick
        // buttons per player in the bottom corners. All decorative images
        // and texts are raycast-transparent so table drags pass through;
        // only real buttons capture touches.
        var hud = new GameObject("HUDPanel");
        hud.transform.SetParent(canvasGo.transform, false);
        hud.AddComponent<RectTransform>();
        Stretch(hud.GetComponent<RectTransform>());
        _ui.hudPanel = hud;

        var hudPanelColor = new Color(0.05f, 0.06f, 0.09f, 0.78f);
        MakeDecorImage(hud, "TopPanel", new Vector2(0f, 302f), new Vector2(620f, 96f), hudPanelColor);
        MakeDecorImage(hud, "TopPanelAccent", new Vector2(0f, 252f), new Vector2(620f, 4f), Gold);
        MakeDecorImage(hud, "ScoreChipP1", new Vector2(-505f, 302f), new Vector2(210f, 84f), hudPanelColor);
        MakeDecorImage(hud, "ScoreChipP1Accent", new Vector2(-604f, 302f), new Vector2(12f, 84f), Red);
        MakeDecorImage(hud, "ScoreChipP2", new Vector2(505f, 302f), new Vector2(210f, 84f), hudPanelColor);
        MakeDecorImage(hud, "ScoreChipP2Accent", new Vector2(604f, 302f), new Vector2(12f, 84f), Blue);
        _ui.scoreP1Label = MakeText(hud, "ScoreP1Label", "RED  \u2022  YOU", 18, new Vector2(-505f, 328f), new Vector2(190f, 28f), new Color(1f, 0.72f, 0.68f), true, TextAnchor.MiddleCenter).GetComponent<Text>();
        _ui.scoreP2Label = MakeText(hud, "ScoreP2Label", "BLUE  \u2022  CPU", 18, new Vector2(505f, 328f), new Vector2(190f, 28f), new Color(0.68f, 0.80f, 1f), true, TextAnchor.MiddleCenter).GetComponent<Text>();
        _ui.scoreP1Text = MakeText(hud, "ScoreP1", "0", 46, new Vector2(-505f, 290f), new Vector2(190f, 52f), Color.white, true, TextAnchor.MiddleCenter).GetComponent<Text>();
        _ui.scoreP2Text = MakeText(hud, "ScoreP2", "0", 46, new Vector2(505f, 290f), new Vector2(190f, 52f), Color.white, true, TextAnchor.MiddleCenter).GetComponent<Text>();
        _ui.targetText = MakeText(hud, "Target", "First to 5", 23, new Vector2(0f, 330f), new Vector2(520f, 34f), Color.white, true, TextAnchor.MiddleCenter).GetComponent<Text>();

        // Shot clock: bar centred in the top panel, seconds label clear of
        // the bar's right end (bar spans x -110..110; label starts x 120).
        var clockGroup = new GameObject("ShotClockGroup");
        clockGroup.transform.SetParent(hud.transform, false);
        clockGroup.AddComponent<RectTransform>();
        Stretch(clockGroup.GetComponent<RectTransform>());
        _ui.shotClockGroup = clockGroup;
        MakeDecorImage(clockGroup, "ShotClockBg", new Vector2(0f, 296f), new Vector2(224f, 20f), new Color(0f, 0f, 0f, 0.65f));
        var barGo = new GameObject("ShotClockBar");
        barGo.transform.SetParent(clockGroup.transform, false);
        var barImg = barGo.AddComponent<Image>();
        barImg.sprite = WhiteSprite();
        barImg.type = Image.Type.Filled;
        barImg.fillMethod = Image.FillMethod.Horizontal;
        barImg.fillAmount = 1f;
        barImg.color = new Color(1f, 0.85f, 0.25f);
        barImg.raycastTarget = false;
        var barRt = barGo.GetComponent<RectTransform>();
        barRt.anchorMin = barRt.anchorMax = new Vector2(0.5f, 0.5f);
        barRt.anchoredPosition = new Vector2(0f, 296f);
        barRt.sizeDelta = new Vector2(216f, 14f);
        _ui.shotClockBar = barImg;
        _ui.shotClockText = MakeText(clockGroup, "ShotClockText", "", 19, new Vector2(155f, 296f), new Vector2(70f, 30f), Color.white, true, TextAnchor.MiddleLeft).GetComponent<Text>();
        _ui.seriesText = MakeText(hud, "Series", "", 20, new Vector2(0f, 266f), new Vector2(420f, 30f), Gold, true, TextAnchor.MiddleCenter).GetComponent<Text>();
        _ui.seriesText.gameObject.SetActive(false);

        // Drag hint + pause, bottom-centre between the kick pairs.
        MakeDecorImage(hud, "ControlsHintPanel", new Vector2(0f, -252f), new Vector2(640f, 38f),
            new Color(0.05f, 0.06f, 0.09f, 0.62f));
        _ui.controlsHintText = MakeText(hud, "ControlsHint",
            "Drag up/down: rods  \u2022  gold = forward  \u2022  teal = backward",
            19, new Vector2(0f, -252f), new Vector2(640f, 34f), Color.white, true, TextAnchor.MiddleCenter).GetComponent<Text>();
        MakeButton(hud, "PauseButton", "II  PAUSE", 22, new Vector2(0f, -302f), new Vector2(132f, 56f), ButtonDark,
            _ui.OnPauseButton);

        // Two-direction kick buttons. Clockwise (gold, forward) sits at the
        // outer corner for each player; anti-clockwise (teal, backward)
        // toward the centre. P2's pair is mirrored and shown only in 2P.
        var p1Kicks = new GameObject("P1KickControls");
        p1Kicks.transform.SetParent(hud.transform, false);
        p1Kicks.AddComponent<RectTransform>();
        Stretch(p1Kicks.GetComponent<RectTransform>());
        _ui.p1KickControls = p1Kicks;
        MakeKickButton(p1Kicks, "KickAntiClockwiseButton", "ANTI", true,
            new Vector2(405f, -255f), Red, _ui.OnKickAntiClockwiseButton);
        MakeKickButton(p1Kicks, "KickClockwiseButton", "CLOCK", false,
            new Vector2(545f, -255f), Red, _ui.OnKickClockwiseButton);

        var p2Kicks = new GameObject("P2KickControls");
        p2Kicks.transform.SetParent(hud.transform, false);
        p2Kicks.AddComponent<RectTransform>();
        Stretch(p2Kicks.GetComponent<RectTransform>());
        _ui.p2KickControls = p2Kicks;
        MakeKickButton(p2Kicks, "P2KickClockwiseButton", "CLOCK", false,
            new Vector2(-545f, -255f), Blue, _ui.OnP2KickClockwiseButton);
        MakeKickButton(p2Kicks, "P2KickAntiClockwiseButton", "ANTI", true,
            new Vector2(-405f, -255f), Blue, _ui.OnP2KickAntiClockwiseButton);
        p2Kicks.SetActive(false);

        _ui.countdownText = MakeText(hud, "Countdown", "", 96, new Vector2(0f, 40f), new Vector2(400f, 140f), Gold, true, TextAnchor.MiddleCenter).GetComponent<Text>();
        _ui.countdownText.gameObject.SetActive(false);

        // ---- Goal banner ----
        var banner = new GameObject("GoalBannerPanel");
        banner.transform.SetParent(canvasGo.transform, false);
        banner.AddComponent<RectTransform>();
        Stretch(banner.GetComponent<RectTransform>());
        _ui.goalBannerPanel = banner;
        _ui.goalBannerText = MakeText(banner, "GoalBannerText", "", 54, new Vector2(0f, 60f), new Vector2(1100f, 150f), Gold, true, TextAnchor.MiddleCenter).GetComponent<Text>();
        banner.SetActive(false);

        // ---- Pause ----
        var pause = MakePanel(canvasGo, "PausePanel", new Color(0.05f, 0.06f, 0.09f, 0.9f));
        MakeText(pause, "Title", "PAUSED", 48, new Vector2(0f, 210f), new Vector2(600f, 70f), Gold, true, TextAnchor.MiddleCenter);
        MakeButton(pause, "ResumeButton", "RESUME", 28, new Vector2(0f, 112f), new Vector2(320f, 64f), Gold,
            _ui.OnResumeButton);
        MakeButton(pause, "PauseSettingsButton", "SETTINGS", 26, new Vector2(0f, 28f), new Vector2(320f, 64f), ButtonDark,
            _ui.OnSettingsButton);
        MakeButton(pause, "RestartButton", "RESTART", 26, new Vector2(0f, -56f), new Vector2(320f, 64f), ButtonDark,
            _ui.OnRestartButton);
        MakeButton(pause, "QuitButton", "QUIT TO MENU", 26, new Vector2(0f, -140f), new Vector2(320f, 64f), ButtonDark,
            _ui.OnQuitToMenuButton);
        _ui.pausePanel = pause;

        // ---- Match end ----
        var end = MakePanel(canvasGo, "MatchEndPanel", new Color(0.05f, 0.06f, 0.09f, 0.92f));
        _ui.matchEndText = MakeText(end, "MatchEndText", "", 52, new Vector2(0f, 130f), new Vector2(900f, 190f), Gold, true, TextAnchor.MiddleCenter).GetComponent<Text>();
        MakeButton(end, "RematchButton", "REMATCH", 28, new Vector2(0f, -60f), new Vector2(320f, 64f), Gold,
            _ui.OnRematchButton);
        MakeButton(end, "MainMenuButton", "MAIN MENU", 26, new Vector2(0f, -148f), new Vector2(320f, 64f), ButtonDark,
            _ui.OnMainMenuButton);
        _ui.matchEndPanel = end;

        // Initial state: menu visible, everything else hidden (UIManager.Start
        // also enforces this at runtime).
        mode.SetActive(false);
        hud.SetActive(false);
        pause.SetActive(false);
        end.SetActive(false);
    }

    static void BuildSettingsPanel(GameObject canvasGo)
    {
        var panel = MakePanel(canvasGo, "SettingsPanel", new Color(0.05f, 0.06f, 0.09f, 1f));
        _ui.settingsPanel = panel;
        MakeText(panel, "Title", "SETTINGS", 46, new Vector2(0f, 308f), new Vector2(700f, 60f), Gold, true, TextAnchor.MiddleCenter);

        // Left column: audio + controls.
        MakeText(panel, "AudioHeader", "AUDIO & CONTROLS", 22, new Vector2(-320f, 248f), new Vector2(560f, 34f), Gold, true, TextAnchor.MiddleCenter);
        _ui.masterVolumeSlider = MakeSliderRow(panel, "MasterVolume", "Master volume", 196f, 0f, 1f,
            Foosball.GameSettings.MasterVolume, _ui.OnMasterVolumeChanged, out _ui.masterVolumeValue);
        _ui.musicVolumeSlider = MakeSliderRow(panel, "MusicVolume", "Music volume", 140f, 0f, 1f,
            Foosball.GameSettings.MusicVolume, _ui.OnMusicVolumeChanged, out _ui.musicVolumeValue);
        _ui.sfxVolumeSlider = MakeSliderRow(panel, "SfxVolume", "SFX volume", 84f, 0f, 1f,
            Foosball.GameSettings.SfxVolume, _ui.OnSfxVolumeChanged, out _ui.sfxVolumeValue);
        _ui.sensitivitySlider = MakeSliderRow(panel, "Sensitivity", "Rod sensitivity", 28f, 0.5f, 1.5f,
            Foosball.GameSettings.Sensitivity, _ui.OnSensitivityChanged, out _ui.sensitivityValue);
        MakeText(panel, "MuteLabel", "Mute all sound", 22, new Vector2(-495f, -28f), new Vector2(230f, 36f), Color.white, false, TextAnchor.MiddleLeft);
        _ui.muteToggle = MakeToggle(panel, "MuteToggle", new Vector2(-345f, -28f),
            Foosball.GameSettings.Muted, _ui.OnMuteToggleChanged);
        MakeText(panel, "LeftHint", "Volumes, sensitivity, quality, VFX and\nshake apply immediately.",
            18, new Vector2(-320f, -110f), new Vector2(560f, 60f), new Color(0.75f, 0.75f, 0.75f), false, TextAnchor.MiddleCenter);

        // Right column: match + display.
        MakeText(panel, "MatchHeader", "MATCH & DISPLAY", 22, new Vector2(320f, 248f), new Vector2(560f, 34f), Gold, true, TextAnchor.MiddleCenter);

        MakeText(panel, "DifficultyLabel", "AI difficulty", 22, new Vector2(105f, 196f), new Vector2(190f, 36f), Color.white, false, TextAnchor.MiddleLeft);
        _ui.difficultyButtonImages = new[]
        {
            MakeIntButton(panel, "DifficultyEasy", "Easy", new Vector2(272f, 196f), new Vector2(108f, 46f), _ui.OnSetDifficulty, 0),
            MakeIntButton(panel, "DifficultyNormal", "Normal", new Vector2(388f, 196f), new Vector2(108f, 46f), _ui.OnSetDifficulty, 1),
            MakeIntButton(panel, "DifficultyHard", "Hard", new Vector2(504f, 196f), new Vector2(108f, 46f), _ui.OnSetDifficulty, 2),
        };

        MakeText(panel, "LengthLabel", "Match length", 22, new Vector2(105f, 140f), new Vector2(190f, 36f), Color.white, false, TextAnchor.MiddleLeft);
        _ui.matchLengthButtonImages = new[]
        {
            MakeIntButton(panel, "Length5", "First to 5", new Vector2(300f, 140f), new Vector2(164f, 46f), _ui.OnSetMatchLength, 0),
            MakeIntButton(panel, "Length10", "First to 10", new Vector2(476f, 140f), new Vector2(164f, 46f), _ui.OnSetMatchLength, 1),
        };

        MakeText(panel, "BestOfThreeLabel", "Best of 3", 22, new Vector2(105f, 84f), new Vector2(150f, 36f), Color.white, false, TextAnchor.MiddleLeft);
        _ui.bestOfThreeToggle = MakeToggle(panel, "BestOfThreeToggle", new Vector2(215f, 84f),
            Foosball.GameSettings.BestOfThree, _ui.OnBestOfThreeToggleChanged);
        MakeText(panel, "ShotClockLabel", "Shot clock", 22, new Vector2(330f, 84f), new Vector2(150f, 36f), Color.white, false, TextAnchor.MiddleLeft);
        _ui.shotClockToggle = MakeToggle(panel, "ShotClockToggle", new Vector2(445f, 84f),
            Foosball.GameSettings.ShotClockEnabled, _ui.OnShotClockToggleChanged);

        MakeText(panel, "ShotClockLengthLabel", "Clock length", 22, new Vector2(105f, 28f), new Vector2(190f, 36f), Color.white, false, TextAnchor.MiddleLeft);
        var clockBtn = MakeButton(panel, "ShotClockLengthButton", "", 21, new Vector2(388f, 28f), new Vector2(340f, 46f), ButtonDark,
            _ui.OnShotClockLengthButton);
        _ui.shotClockLengthText = MakeText(clockBtn.gameObject, "Label", "Standard (10s / 15s)", 21,
            Vector2.zero, new Vector2(340f, 46f), Color.white, true, TextAnchor.MiddleCenter).GetComponent<Text>();
        _ui.shotClockLengthText.raycastTarget = false;

        MakeText(panel, "QualityLabel", "Graphics", 22, new Vector2(105f, -28f), new Vector2(190f, 36f), Color.white, false, TextAnchor.MiddleLeft);
        _ui.qualityButtonImages = new[]
        {
            MakeIntButton(panel, "QualityLow", "Low", new Vector2(272f, -28f), new Vector2(108f, 46f), _ui.OnSetQuality, 0),
            MakeIntButton(panel, "QualityMedium", "Medium", new Vector2(388f, -28f), new Vector2(108f, 46f), _ui.OnSetQuality, 1),
            MakeIntButton(panel, "QualityHigh", "High", new Vector2(504f, -28f), new Vector2(108f, 46f), _ui.OnSetQuality, 2),
        };

        MakeText(panel, "VfxLabel", "VFX", 22, new Vector2(105f, -84f), new Vector2(90f, 36f), Color.white, false, TextAnchor.MiddleLeft);
        _ui.vfxToggle = MakeToggle(panel, "VfxToggle", new Vector2(180f, -84f),
            Foosball.GameSettings.VfxEnabled, _ui.OnVfxToggleChanged);
        MakeText(panel, "ShakeLabel", "Screen shake", 22, new Vector2(300f, -84f), new Vector2(190f, 36f), Color.white, false, TextAnchor.MiddleLeft);
        _ui.screenShakeToggle = MakeToggle(panel, "ScreenShakeToggle", new Vector2(430f, -84f),
            Foosball.GameSettings.ScreenShake, _ui.OnScreenShakeToggleChanged);

        MakeText(panel, "MatchHint", "Difficulty, length, best of 3 and shot clock\napply to the next match.",
            18, new Vector2(320f, -140f), new Vector2(560f, 56f), new Color(0.75f, 0.75f, 0.75f), false, TextAnchor.MiddleCenter);

        MakeButton(panel, "ResetSettingsButton", "RESET TO DEFAULTS", 23, new Vector2(-190f, -238f), new Vector2(340f, 58f), ButtonDark,
            _ui.OnResetSettingsButton);
        MakeButton(panel, "SettingsBackButton", "BACK", 25, new Vector2(190f, -238f), new Vector2(340f, 58f), Gold,
            _ui.OnSettingsBackButton);
        MakeText(panel, "SavedHint", "Settings save automatically and survive restart.", 18,
            new Vector2(0f, -300f), new Vector2(800f, 30f), new Color(0.75f, 0.75f, 0.75f), false, TextAnchor.MiddleCenter);

        panel.SetActive(false);
        _ui.RefreshSettingsUI();
    }

    /// <summary>Label + slider + value text row. Slider listener is PERSISTENT.</summary>
    static Slider MakeSliderRow(GameObject parent, string name, string label, float y,
        float min, float max, float value,
        UnityEngine.Events.UnityAction<float> onChanged, out Text valueText)
    {
        MakeText(parent, name + "Label", label, 22, new Vector2(-495f, y), new Vector2(230f, 36f), Color.white, false, TextAnchor.MiddleLeft);
        var go = new GameObject(name + "Slider");
        go.transform.SetParent(parent.transform, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(-215f, y);
        rt.sizeDelta = new Vector2(290f, 36f);

        var bg = MakeImage(go, "Background", Vector2.zero, new Vector2(290f, 14f), new Color(0.16f, 0.17f, 0.22f));
        bg.GetComponent<Image>().raycastTarget = true;
        var fillArea = new GameObject("Fill Area");
        fillArea.transform.SetParent(go.transform, false);
        var fillAreaRt = fillArea.AddComponent<RectTransform>();
        fillAreaRt.anchorMin = new Vector2(0f, 0.5f);
        fillAreaRt.anchorMax = new Vector2(1f, 0.5f);
        fillAreaRt.anchoredPosition = Vector2.zero;
        fillAreaRt.sizeDelta = new Vector2(-20f, 14f);
        var fill = MakeImage(fillArea, "Fill", Vector2.zero, new Vector2(10f, 14f), Gold);
        var fillRt = fill.GetComponent<RectTransform>();
        fillRt.anchorMin = new Vector2(0f, 0f);
        fillRt.anchorMax = new Vector2(1f, 1f);
        fillRt.anchoredPosition = Vector2.zero;
        fillRt.sizeDelta = Vector2.zero;
        var handleArea = new GameObject("Handle Slide Area");
        handleArea.transform.SetParent(go.transform, false);
        var handleAreaRt = handleArea.AddComponent<RectTransform>();
        handleAreaRt.anchorMin = Vector2.zero;
        handleAreaRt.anchorMax = Vector2.one;
        handleAreaRt.anchoredPosition = Vector2.zero;
        handleAreaRt.sizeDelta = new Vector2(-20f, 0f);
        // Handle height: Slider stretches handle anchors vertically (0..1),
        // so sizeDelta.y adds to the slide-area height — use a negative
        // inset for a ~30px handle instead of a 64px white block.
        var handle = MakeImage(handleArea, "Handle", Vector2.zero, new Vector2(24f, -6f), Color.white);

        var slider = go.AddComponent<Slider>();
        slider.minValue = min;
        slider.maxValue = max;
        slider.value = value;
        slider.fillRect = fillRt;
        slider.handleRect = handle.GetComponent<RectTransform>();
        slider.targetGraphic = handle.GetComponent<Image>();
        slider.direction = Slider.Direction.LeftToRight;
        // Persistent listener — AddListener would not serialize (bug 9 class).
        UnityEventTools.AddPersistentListener<float>(slider.onValueChanged, onChanged);

        valueText = MakeText(parent, name + "Value", "", 21, new Vector2(-28f, y), new Vector2(80f, 36f),
            Color.white, true, TextAnchor.MiddleLeft).GetComponent<Text>();
        return slider;
    }

    /// <summary>Checkbox toggle with gold checkmark. Listener is PERSISTENT.</summary>
    static Toggle MakeToggle(GameObject parent, string name, Vector2 pos, bool isOn,
        UnityEngine.Events.UnityAction<bool> onChanged)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(40f, 40f);
        var bg = MakeImage(go, "Background", Vector2.zero, new Vector2(40f, 40f), new Color(0.16f, 0.17f, 0.22f));
        var check = MakeImage(go, "Checkmark", Vector2.zero, new Vector2(26f, 26f), Gold);
        check.GetComponent<Image>().raycastTarget = false;
        var toggle = go.AddComponent<Toggle>();
        toggle.targetGraphic = bg.GetComponent<Image>();
        toggle.graphic = check.GetComponent<Image>();
        toggle.isOn = isOn;
        UnityEventTools.AddPersistentListener<bool>(toggle.onValueChanged, onChanged);
        return toggle;
    }

    /// <summary>Segmented-choice button carrying an int argument (persistent listener). Returns its background Image for selected-state colouring.</summary>
    static Image MakeIntButton(GameObject parent, string name, string label, Vector2 pos, Vector2 size,
        UnityEngine.Events.UnityAction<int> onClick, int argument)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        var img = go.AddComponent<Image>();
        img.sprite = WhiteSprite();
        img.color = ButtonDark;
        var btn = go.AddComponent<Button>();
        UnityEventTools.AddIntPersistentListener(btn.onClick, onClick, argument);
        var colors = btn.colors;
        colors.highlightedColor = new Color(0.34f, 0.36f, 0.44f);
        colors.pressedColor = new Color(0.15f, 0.16f, 0.22f);
        btn.colors = colors;
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var t = MakeText(go, "Label", label, 21, Vector2.zero, size, Color.white, true, TextAnchor.MiddleCenter);
        t.GetComponent<Text>().raycastTarget = false;
        return img;
    }

    /// <summary>Decorative HUD image: never captures touches meant for table drags.</summary>
    static GameObject MakeDecorImage(GameObject parent, string name, Vector2 pos, Vector2 size, Color color)
    {
        var go = MakeImage(parent, name, pos, size, color);
        go.GetComponent<Image>().raycastTarget = false;
        return go;
    }

    /// <summary>
    /// Thumb-sized kick button with a generated circular-arrow icon.
    /// Clockwise = gold/forward; anti-clockwise = teal/backward. The
    /// persistent listener is wired by MakeButton.
    /// </summary>
    static Button MakeKickButton(GameObject parent, string name, string label, bool antiClockwise,
        Vector2 pos, Color teamColor, UnityEngine.Events.UnityAction onClick)
    {
        var bg = antiClockwise ? new Color(0.05f, 0.45f, 0.50f, 0.94f) : new Color(0.85f, 0.65f, 0.20f, 0.96f);
        var btn = MakeButton(parent, name, label, 21, pos, new Vector2(128f, 128f), bg, onClick);
        var labelRt = btn.transform.Find("Label").GetComponent<RectTransform>();
        labelRt.anchoredPosition = new Vector2(0f, -40f);
        labelRt.sizeDelta = new Vector2(128f, 34f);
        var icon = new GameObject("Icon");
        icon.transform.SetParent(btn.transform, false);
        var iconImg = icon.AddComponent<Image>();
        iconImg.sprite = SpriteAtPath(antiClockwise
            ? "Assets/Textures/kick_anticlockwise.png"
            : "Assets/Textures/kick_clockwise.png");
        iconImg.color = Color.white;
        iconImg.raycastTarget = false;
        var iconRt = icon.GetComponent<RectTransform>();
        iconRt.anchorMin = iconRt.anchorMax = new Vector2(0.5f, 0.5f);
        iconRt.anchoredPosition = new Vector2(0f, 18f);
        iconRt.sizeDelta = new Vector2(68f, 68f);
        MakeDecorImage(btn.gameObject, "TeamStrip", new Vector2(0f, -59f), new Vector2(128f, 10f), teamColor);
        return btn;
    }

    static GameObject MakePanel(GameObject parent, string name, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        var img = go.AddComponent<Image>();
        img.color = color;
        Stretch(go.GetComponent<RectTransform>());
        return go;
    }

    static GameObject MakeImage(GameObject parent, string name, Vector2 pos, Vector2 size, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        var img = go.AddComponent<Image>();
        img.sprite = WhiteSprite();
        img.color = color;
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return go;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = Vector2.zero;
    }

    static GameObject MakeText(GameObject parent, string name, string text, int fontSize, Vector2 pos, Vector2 size, Color color, bool bold, TextAnchor anchor)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        var t = go.AddComponent<Text>();
        t.text = text;
        t.font = UiFont;
        t.fontSize = fontSize;
        t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        t.color = color;
        t.alignment = anchor;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.raycastTarget = false; // labels never block table drags or buttons
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return go;
    }

    static Button MakeButton(GameObject parent, string name, string label, int fontSize, Vector2 pos, Vector2 size, Color bg, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        var img = go.AddComponent<Image>();
        img.sprite = WhiteSprite();
        img.color = bg;
        var btn = go.AddComponent<Button>();
        // Persistent listener: AddListener is runtime-only and is NOT serialized,
        // so buttons wired that way were dead after a scene reload / in builds.
        // The onClick action must be a method on a UnityEngine.Object (here:
        // a UIManager method group) so it can be saved into the scene file.
        UnityEventTools.AddPersistentListener(btn.onClick, onClick);
        // Hover/press feedback: slightly lighter/darker.
        var colors = btn.colors;
        colors.highlightedColor = new Color(Mathf.Min(bg.r + 0.12f, 1f), Mathf.Min(bg.g + 0.12f, 1f), Mathf.Min(bg.b + 0.12f, 1f), bg.a);
        colors.pressedColor = new Color(bg.r * 0.75f, bg.g * 0.75f, bg.b * 0.75f, bg.a);
        btn.colors = colors;
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        if (!string.IsNullOrEmpty(label))
        {
            var t = MakeText(go, "Label", label, fontSize, Vector2.zero, size, Color.white, true, TextAnchor.MiddleCenter);
            // Label text must not block raycasts meant for the button.
            t.GetComponent<Text>().raycastTarget = false;
        }
        return btn;
    }
}
