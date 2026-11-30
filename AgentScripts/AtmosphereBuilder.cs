using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Builds polished atmospheric particle effects (floating embers, rising dust, slow drift wisps)
/// into both MainMenu and SampleScene, matching each scene's camera framing.
///
/// Run:  AtmosphereBuilder.BuildMainMenu()
///       AtmosphereBuilder.BuildGameScene()
///       AtmosphereBuilder.BuildBoth()
/// </summary>
public static class AtmosphereBuilder
{
    // ─── Material paths ────────────────────────────────────────────────────────
    private const string SparkMatPath = "Assets/Environment/Materials/MAT_ImpactSpark.mat";
    private const string TrailMatPath = "Assets/Environment/Materials/MAT_EnergyTrail.mat";

    // ─── Particle prefab folder ────────────────────────────────────────────────
    private const string PrefabFolder = "Assets/Environment/Prefabs";

    // ─────────────────────────────────────────────────────────────────────────
    public static string BuildBoth()
    {
        string a = BuildMainMenuInternal();
        string b = BuildGameSceneInternal();
        return a + "\n" + b;
    }

    public static string BuildMainMenu() => BuildMainMenuInternal();
    public static string BuildGameScene() => BuildGameSceneInternal();

    // ─── MAIN MENU ─────────────────────────────────────────────────────────────

    private static string BuildMainMenuInternal()
    {
        // Open the scene additively, work on it, save, close
        bool wasAlreadyOpen = false;
        UnityEngine.SceneManagement.Scene scene = default;

        foreach (var s in GetOpenScenes())
        {
            if (s.path == "Assets/Scenes/MainMenu.unity") { scene = s; wasAlreadyOpen = true; break; }
        }
        if (!wasAlreadyOpen)
            scene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity",
                        wasAlreadyOpen ? OpenSceneMode.Single : OpenSceneMode.Additive);

        EditorSceneManager.SetActiveScene(scene);

        // Remove old atmosphere GO if re-running
        RemoveAtmosphereGO(scene, "MainMenuAtmosphere");

        // Camera info: ortho=no, fov=60, pos=(0,1,-10), looking at z=0
        // Screen space: ~8×5 world units visible at z=0 from fov60 at z=-10
        var root = new GameObject("MainMenuAtmosphere");
        EditorSceneManager.MoveGameObjectToScene(root, scene);

        // 1. Floating ember drift – warm orange sparks slowly rising
        AddEmberSystem(root.transform,
            "Embers",
            pos: new Vector3(0f, 0f, 2f),
            spawnArea: new Vector3(14f, 8f, 2f),
            rate: 18f,
            color1: new Color(1.0f, 0.42f, 0.05f, 0.9f),
            color2: new Color(1.0f, 0.65f, 0.10f, 0.0f),
            sizeMin: 0.025f, sizeMax: 0.065f,
            lifeMin: 3.5f, lifeMax: 6.5f,
            speedMin: 0.08f, speedMax: 0.22f,
            gravityMod: -0.015f,
            turbulenceStrength: 0.18f,
            isMenu: true);

        // 2. Slow dust motes – tiny cool-white particles gently drifting
        AddDustSystem(root.transform,
            "DustMotes",
            pos: new Vector3(0f, 0f, 1f),
            spawnArea: new Vector3(16f, 10f, 3f),
            rate: 10f,
            color1: new Color(0.70f, 0.90f, 1.0f, 0.45f),
            color2: new Color(0.70f, 0.90f, 1.0f, 0.0f),
            sizeMin: 0.012f, sizeMax: 0.030f,
            lifeMin: 5.0f, lifeMax: 9.0f,
            speedMin: 0.02f, speedMax: 0.08f,
            isMenu: true);

        // 3. Cyan glow wisps – occasional slow drifting cyan streaks (trail render mode)
        AddWispSystem(root.transform,
            "CyanWisps",
            pos: new Vector3(0f, 0f, 3f),
            spawnArea: new Vector3(14f, 8f, 1f),
            rate: 1.8f,
            color1: new Color(0.15f, 0.88f, 1.0f, 0.60f),
            color2: new Color(0.15f, 0.88f, 1.0f, 0.0f),
            sizeMin: 0.08f, sizeMax: 0.14f,
            lifeMin: 4.0f, lifeMax: 8.0f,
            speedMin: 0.06f, speedMax: 0.18f,
            isMenu: true);

        EditorUtility.SetDirty(root);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        if (!wasAlreadyOpen) EditorSceneManager.CloseScene(scene, true);

        return "MainMenu atmosphere built and saved.";
    }

    // ─── GAME SCENE ────────────────────────────────────────────────────────────

    private static string BuildGameSceneInternal()
    {
        bool wasAlreadyOpen = false;
        UnityEngine.SceneManagement.Scene scene = default;

        foreach (var s in GetOpenScenes())
        {
            if (s.path == "Assets/Scenes/SampleScene.unity") { scene = s; wasAlreadyOpen = true; break; }
        }
        if (!wasAlreadyOpen)
            scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity",
                        wasAlreadyOpen ? OpenSceneMode.Single : OpenSceneMode.Additive);

        EditorSceneManager.SetActiveScene(scene);
        RemoveAtmosphereGO(scene, "ArenaAtmosphere");

        // Game scene camera: pos=(-0.08, 16.50, -14.58), rot=(47.76,0,0), looking at arena at y≈0
        // Arena roughly 10×10 at y=0, we want particles above and around it
        var root = new GameObject("ArenaAtmosphere");
        EditorSceneManager.MoveGameObjectToScene(root, scene);

        // 1. Rising embers from arena edges – warm orange/amber, rise upward
        AddEmberSystem(root.transform,
            "ArenaEmbers",
            pos: new Vector3(0f, 0.5f, 0f),
            spawnArea: new Vector3(10f, 0.5f, 10f),
            rate: 22f,
            color1: new Color(1.0f, 0.55f, 0.05f, 1.0f),
            color2: new Color(1.0f, 0.30f, 0.00f, 0.0f),
            sizeMin: 0.03f, sizeMax: 0.08f,
            lifeMin: 2.5f, lifeMax: 5.5f,
            speedMin: 0.12f, speedMax: 0.35f,
            gravityMod: -0.04f,
            turbulenceStrength: 0.25f,
            isMenu: false);

        // 2. Ground dust/smoke – very slow rising wisps at floor level
        AddDustSystem(root.transform,
            "ArenaDust",
            pos: new Vector3(0f, 0.2f, 0f),
            spawnArea: new Vector3(12f, 0.1f, 12f),
            rate: 8f,
            color1: new Color(0.65f, 0.80f, 0.90f, 0.25f),
            color2: new Color(0.65f, 0.80f, 0.90f, 0.0f),
            sizeMin: 0.08f, sizeMax: 0.22f,
            lifeMin: 4.0f, lifeMax: 8.0f,
            speedMin: 0.02f, speedMax: 0.06f,
            isMenu: false);

        // 3. Cyan energy wisps – slow drifting around pillars
        AddWispSystem(root.transform,
            "CyanArenaWisps",
            pos: new Vector3(0f, 1.5f, 0f),
            spawnArea: new Vector3(9f, 2.0f, 9f),
            rate: 2.5f,
            color1: new Color(0.10f, 0.85f, 1.0f, 0.70f),
            color2: new Color(0.10f, 0.85f, 1.0f, 0.0f),
            sizeMin: 0.06f, sizeMax: 0.12f,
            lifeMin: 3.0f, lifeMax: 6.0f,
            speedMin: 0.08f, speedMax: 0.22f,
            isMenu: false);

        // 4. Far background – large slow drifting particles in the dark space above
        AddBackgroundDriftSystem(root.transform,
            "BackgroundDrift",
            pos: new Vector3(0f, 12f, 0f),
            spawnArea: new Vector3(28f, 8f, 20f),
            rate: 4f,
            color1: new Color(0.4f, 0.5f, 0.65f, 0.18f),
            color2: new Color(0.4f, 0.5f, 0.65f, 0.0f),
            sizeMin: 0.15f, sizeMax: 0.40f,
            lifeMin: 7.0f, lifeMax: 14.0f,
            speedMin: 0.01f, speedMax: 0.05f);

        EditorUtility.SetDirty(root);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        if (!wasAlreadyOpen) EditorSceneManager.CloseScene(scene, true);

        return "GameScene atmosphere built and saved.";
    }

    // ─── PARTICLE SYSTEM BUILDERS ──────────────────────────────────────────────

    private static ParticleSystem AddEmberSystem(
        Transform parent, string name,
        Vector3 pos, Vector3 spawnArea,
        float rate,
        Color color1, Color color2,
        float sizeMin, float sizeMax,
        float lifeMin, float lifeMax,
        float speedMin, float speedMax,
        float gravityMod, float turbulenceStrength,
        bool isMenu)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;

        var ps = go.AddComponent<ParticleSystem>();
        var psr = go.GetComponent<ParticleSystemRenderer>();

        // Material
        var mat = AssetDatabase.LoadAssetAtPath<Material>(SparkMatPath);
        if (mat != null) { psr.material = mat; psr.sharedMaterial = mat; }
        psr.renderMode = ParticleSystemRenderMode.Billboard;
        psr.sortingLayerName = "Default";
        psr.sortingOrder = 10;

        using (var so = new SerializedObject(ps))
        {
            // Main module
            var main = so.FindProperty("InitialModule");
            SetProp(main, "startLifetime.state", (int)ParticleSystemCurveMode.TwoConstants);
            SetProp(main, "startLifetime.scalar", lifeMax);
            SetProp(main, "startLifetime.minScalar", lifeMin);
            SetProp(main, "startSpeed.state",    (int)ParticleSystemCurveMode.TwoConstants);
            SetProp(main, "startSpeed.scalar",   speedMax);
            SetProp(main, "startSpeed.minScalar",speedMin);
            SetProp(main, "startSize.state",     (int)ParticleSystemCurveMode.TwoConstants);
            SetProp(main, "startSize.scalar",    sizeMax);
            SetProp(main, "startSize.minScalar", sizeMin);
            SetProp(main, "startColor.state",    (int)ParticleSystemCurveMode.TwoConstants);
            SetColorProp(main, "startColor.minMaxState.maxColor", color1);
            SetColorProp(main, "startColor.minMaxState.minColor", color2);
            SetProp(main, "gravityModifier.scalar", gravityMod);
            SetProp(main, "maxNumParticles", Mathf.RoundToInt(rate * ((lifeMin + lifeMax) * 0.5f) * 1.4f));
            SetProp(main, "simulationSpace", (int)ParticleSystemSimulationSpace.World);
            SetProp(main, "duration", 5.0f);
            SetProp(main, "looping", true);

            // Emission
            var emit = so.FindProperty("EmissionModule");
            SetProp(emit, "enabled", true);
            SetProp(emit, "rateOverTime.scalar", rate);
            SetProp(emit, "rateOverTime.state",  (int)ParticleSystemCurveMode.Constant);

            // Shape – Box
            var shape = so.FindProperty("ShapeModule");
            SetProp(shape, "enabled", true);
            SetProp(shape, "shapeType", 5); // Box
            SetProp(shape, "boxX", spawnArea.x);
            SetProp(shape, "boxY", spawnArea.y);
            SetProp(shape, "boxZ", spawnArea.z);

            // Color over lifetime – fade out toward end
            var col = so.FindProperty("ColorModule");
            SetProp(col, "enabled", true);
            var colGrad = new Gradient();
            colGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.8f, 0.8f), new GradientAlphaKey(0f, 1f) }
            );
            SetGradientProp(col, "gradient", colGrad);

            // Size over lifetime – slight shrink
            var sizeOL = so.FindProperty("SizeModule");
            SetProp(sizeOL, "enabled", true);
            SetProp(sizeOL, "x.state",  (int)ParticleSystemCurveMode.Curve);

            // Velocity over lifetime – gentle horizontal drift + upward
            var vel = so.FindProperty("VelocityModule");
            SetProp(vel, "enabled", true);
            SetProp(vel, "x.state",   (int)ParticleSystemCurveMode.TwoConstants);
            SetProp(vel, "x.scalar",  0.12f);
            SetProp(vel, "x.minScalar", -0.12f);
            SetProp(vel, "y.scalar",  speedMax * 0.6f);
            SetProp(vel, "y.state",   (int)ParticleSystemCurveMode.Constant);
            SetProp(vel, "z.state",   (int)ParticleSystemCurveMode.TwoConstants);
            SetProp(vel, "z.scalar",  0.08f);
            SetProp(vel, "z.minScalar", -0.08f);
            SetProp(vel, "speedModifier.state", (int)ParticleSystemCurveMode.Constant);
            SetProp(vel, "speedModifier.scalar", 1f);
            SetProp(vel, "inWorldSpace", true);

            // Noise – turbulence
            var noise = so.FindProperty("NoiseModule");
            SetProp(noise, "enabled", true);
            SetProp(noise, "strength.scalar", turbulenceStrength);
            SetProp(noise, "strength.state",  (int)ParticleSystemCurveMode.Constant);
            SetProp(noise, "frequency",       0.4f);
            SetProp(noise, "scrollSpeed.scalar", 0.12f);
            SetProp(noise, "scrollSpeed.state",  (int)ParticleSystemCurveMode.Constant);
            SetProp(noise, "quality", 1);
            SetProp(noise, "damping", false);
            SetProp(noise, "separateAxes", false);

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        return ps;
    }

    private static ParticleSystem AddDustSystem(
        Transform parent, string name,
        Vector3 pos, Vector3 spawnArea,
        float rate,
        Color color1, Color color2,
        float sizeMin, float sizeMax,
        float lifeMin, float lifeMax,
        float speedMin, float speedMax,
        bool isMenu)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;

        var ps = go.AddComponent<ParticleSystem>();
        var psr = go.GetComponent<ParticleSystemRenderer>();

        var mat = AssetDatabase.LoadAssetAtPath<Material>(TrailMatPath);
        if (mat != null) { psr.material = mat; psr.sharedMaterial = mat; }
        psr.renderMode = ParticleSystemRenderMode.Billboard;
        psr.sortingOrder = 9;

        using (var so = new SerializedObject(ps))
        {
            var main = so.FindProperty("InitialModule");
            SetProp(main, "startLifetime.state",   (int)ParticleSystemCurveMode.TwoConstants);
            SetProp(main, "startLifetime.scalar",   lifeMax);
            SetProp(main, "startLifetime.minScalar",lifeMin);
            SetProp(main, "startSpeed.state",       (int)ParticleSystemCurveMode.TwoConstants);
            SetProp(main, "startSpeed.scalar",      speedMax);
            SetProp(main, "startSpeed.minScalar",   speedMin);
            SetProp(main, "startSize.state",        (int)ParticleSystemCurveMode.TwoConstants);
            SetProp(main, "startSize.scalar",       sizeMax);
            SetProp(main, "startSize.minScalar",    sizeMin);
            SetColorProp(main, "startColor.minMaxState.maxColor", color1);
            SetColorProp(main, "startColor.minMaxState.minColor",
                new Color(color1.r * 0.7f, color1.g * 0.7f, color1.b * 0.7f, color1.a * 0.5f));
            SetProp(main, "startColor.state",       0); // Color
            SetProp(main, "gravityModifier.scalar",  0f);
            SetProp(main, "maxNumParticles",        Mathf.RoundToInt(rate * ((lifeMin + lifeMax) * 0.5f) * 1.5f));
            SetProp(main, "simulationSpace",        (int)ParticleSystemSimulationSpace.World);
            SetProp(main, "duration",               5.0f);
            SetProp(main, "looping",                true);

            var emit = so.FindProperty("EmissionModule");
            SetProp(emit, "enabled",                true);
            SetProp(emit, "rateOverTime.scalar",    rate);
            SetProp(emit, "rateOverTime.state",     (int)ParticleSystemCurveMode.Constant);

            var shape = so.FindProperty("ShapeModule");
            SetProp(shape, "enabled",   true);
            SetProp(shape, "shapeType", 5);
            SetProp(shape, "boxX",      spawnArea.x);
            SetProp(shape, "boxY",      spawnArea.y);
            SetProp(shape, "boxZ",      spawnArea.z);

            // Color over lifetime – gentle fade
            var col = so.FindProperty("ColorModule");
            SetProp(col, "enabled", true);
            var colGrad = new Gradient();
            colGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.6f, 0.75f), new GradientAlphaKey(0f, 1f) }
            );
            SetGradientProp(col, "gradient", colGrad);

            // Very slow drift velocity
            var vel = so.FindProperty("VelocityModule");
            SetProp(vel, "enabled",           true);
            SetProp(vel, "x.state",           (int)ParticleSystemCurveMode.TwoConstants);
            SetProp(vel, "x.scalar",           0.06f);
            SetProp(vel, "x.minScalar",       -0.06f);
            SetProp(vel, "y.state",           (int)ParticleSystemCurveMode.TwoConstants);
            SetProp(vel, "y.scalar",           speedMax * 0.5f);
            SetProp(vel, "y.minScalar",        speedMin * 0.3f);
            SetProp(vel, "z.state",           (int)ParticleSystemCurveMode.TwoConstants);
            SetProp(vel, "z.scalar",           0.04f);
            SetProp(vel, "z.minScalar",       -0.04f);
            SetProp(vel, "speedModifier.state",(int)ParticleSystemCurveMode.Constant);
            SetProp(vel, "speedModifier.scalar",1f);
            SetProp(vel, "inWorldSpace",       true);

            // Soft noise
            var noise = so.FindProperty("NoiseModule");
            SetProp(noise, "enabled",           true);
            SetProp(noise, "strength.scalar",   0.08f);
            SetProp(noise, "strength.state",    (int)ParticleSystemCurveMode.Constant);
            SetProp(noise, "frequency",         0.25f);
            SetProp(noise, "scrollSpeed.scalar",0.06f);
            SetProp(noise, "scrollSpeed.state", (int)ParticleSystemCurveMode.Constant);
            SetProp(noise, "quality",           1);
            SetProp(noise, "damping",           true);

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        return ps;
    }

    private static ParticleSystem AddWispSystem(
        Transform parent, string name,
        Vector3 pos, Vector3 spawnArea,
        float rate,
        Color color1, Color color2,
        float sizeMin, float sizeMax,
        float lifeMin, float lifeMax,
        float speedMin, float speedMax,
        bool isMenu)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;

        var ps = go.AddComponent<ParticleSystem>();
        var psr = go.GetComponent<ParticleSystemRenderer>();

        var mat = AssetDatabase.LoadAssetAtPath<Material>(SparkMatPath);
        if (mat != null) { psr.material = mat; psr.sharedMaterial = mat; }
        psr.renderMode = ParticleSystemRenderMode.Stretch;
        psr.cameraVelocityScale = 0f;
        psr.velocityScale = 0.6f;
        psr.lengthScale = 1.2f;
        psr.sortingOrder = 11;

        using (var so = new SerializedObject(ps))
        {
            var main = so.FindProperty("InitialModule");
            SetProp(main, "startLifetime.state",    (int)ParticleSystemCurveMode.TwoConstants);
            SetProp(main, "startLifetime.scalar",    lifeMax);
            SetProp(main, "startLifetime.minScalar", lifeMin);
            SetProp(main, "startSpeed.state",        (int)ParticleSystemCurveMode.TwoConstants);
            SetProp(main, "startSpeed.scalar",       speedMax);
            SetProp(main, "startSpeed.minScalar",    speedMin);
            SetProp(main, "startSize.state",         (int)ParticleSystemCurveMode.TwoConstants);
            SetProp(main, "startSize.scalar",        sizeMax);
            SetProp(main, "startSize.minScalar",     sizeMin);
            SetColorProp(main, "startColor.minMaxState.maxColor", color1);
            SetColorProp(main, "startColor.minMaxState.minColor",
                new Color(color1.r, color1.g, color1.b, color1.a * 0.6f));
            SetProp(main, "startColor.state",        0);
            SetProp(main, "gravityModifier.scalar",  0f);
            SetProp(main, "maxNumParticles",         Mathf.RoundToInt(rate * ((lifeMin + lifeMax) * 0.5f) * 1.5f));
            SetProp(main, "simulationSpace",         (int)ParticleSystemSimulationSpace.World);
            SetProp(main, "duration",                5.0f);
            SetProp(main, "looping",                 true);
            SetProp(main, "startRotation3D",         false);

            var emit = so.FindProperty("EmissionModule");
            SetProp(emit, "enabled",             true);
            SetProp(emit, "rateOverTime.scalar",  rate);
            SetProp(emit, "rateOverTime.state",   (int)ParticleSystemCurveMode.Constant);

            var shape = so.FindProperty("ShapeModule");
            SetProp(shape, "enabled",   true);
            SetProp(shape, "shapeType", 5);
            SetProp(shape, "boxX",      spawnArea.x);
            SetProp(shape, "boxY",      spawnArea.y);
            SetProp(shape, "boxZ",      spawnArea.z);

            // Color over lifetime – fade in/out
            var col = so.FindProperty("ColorModule");
            SetProp(col, "enabled", true);
            var colGrad = new Gradient();
            colGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.7f, 0.7f), new GradientAlphaKey(0f, 1f) }
            );
            SetGradientProp(col, "gradient", colGrad);

            // Drift velocity
            var vel = so.FindProperty("VelocityModule");
            SetProp(vel, "enabled",             true);
            SetProp(vel, "x.state",             (int)ParticleSystemCurveMode.TwoConstants);
            SetProp(vel, "x.scalar",             0.15f);
            SetProp(vel, "x.minScalar",         -0.15f);
            SetProp(vel, "y.state",             (int)ParticleSystemCurveMode.TwoConstants);
            SetProp(vel, "y.scalar",             0.08f);
            SetProp(vel, "y.minScalar",         -0.04f);
            SetProp(vel, "z.state",             (int)ParticleSystemCurveMode.TwoConstants);
            SetProp(vel, "z.scalar",             0.12f);
            SetProp(vel, "z.minScalar",         -0.12f);
            SetProp(vel, "speedModifier.state",  (int)ParticleSystemCurveMode.Constant);
            SetProp(vel, "speedModifier.scalar", 1f);
            SetProp(vel, "inWorldSpace",         true);

            // Strong noise for organic movement
            var noise = so.FindProperty("NoiseModule");
            SetProp(noise, "enabled",            true);
            SetProp(noise, "strength.scalar",    0.22f);
            SetProp(noise, "strength.state",     (int)ParticleSystemCurveMode.Constant);
            SetProp(noise, "frequency",          0.35f);
            SetProp(noise, "scrollSpeed.scalar", 0.10f);
            SetProp(noise, "scrollSpeed.state",  (int)ParticleSystemCurveMode.Constant);
            SetProp(noise, "quality",            2);
            SetProp(noise, "damping",            false);

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        return ps;
    }

    private static ParticleSystem AddBackgroundDriftSystem(
        Transform parent, string name,
        Vector3 pos, Vector3 spawnArea,
        float rate,
        Color color1, Color color2,
        float sizeMin, float sizeMax,
        float lifeMin, float lifeMax,
        float speedMin, float speedMax)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;

        var ps = go.AddComponent<ParticleSystem>();
        var psr = go.GetComponent<ParticleSystemRenderer>();

        var mat = AssetDatabase.LoadAssetAtPath<Material>(TrailMatPath);
        if (mat != null) { psr.material = mat; psr.sharedMaterial = mat; }
        psr.renderMode = ParticleSystemRenderMode.Billboard;
        psr.sortingOrder = 8;

        using (var so = new SerializedObject(ps))
        {
            var main = so.FindProperty("InitialModule");
            SetProp(main, "startLifetime.state",    (int)ParticleSystemCurveMode.TwoConstants);
            SetProp(main, "startLifetime.scalar",    lifeMax);
            SetProp(main, "startLifetime.minScalar", lifeMin);
            SetProp(main, "startSpeed.state",        (int)ParticleSystemCurveMode.TwoConstants);
            SetProp(main, "startSpeed.scalar",       speedMax);
            SetProp(main, "startSpeed.minScalar",    speedMin);
            SetProp(main, "startSize.state",         (int)ParticleSystemCurveMode.TwoConstants);
            SetProp(main, "startSize.scalar",        sizeMax);
            SetProp(main, "startSize.minScalar",     sizeMin);
            SetColorProp(main, "startColor.minMaxState.maxColor", color1);
            SetColorProp(main, "startColor.minMaxState.minColor",
                new Color(color1.r, color1.g, color1.b, color1.a * 0.4f));
            SetProp(main, "startColor.state",        0);
            SetProp(main, "maxNumParticles",         Mathf.RoundToInt(rate * ((lifeMin + lifeMax) * 0.5f) * 1.5f));
            SetProp(main, "simulationSpace",         (int)ParticleSystemSimulationSpace.World);
            SetProp(main, "duration",                10.0f);
            SetProp(main, "looping",                 true);

            var emit = so.FindProperty("EmissionModule");
            SetProp(emit, "enabled",             true);
            SetProp(emit, "rateOverTime.scalar",  rate);
            SetProp(emit, "rateOverTime.state",   (int)ParticleSystemCurveMode.Constant);

            var shape = so.FindProperty("ShapeModule");
            SetProp(shape, "enabled",   true);
            SetProp(shape, "shapeType", 5);
            SetProp(shape, "boxX",      spawnArea.x);
            SetProp(shape, "boxY",      spawnArea.y);
            SetProp(shape, "boxZ",      spawnArea.z);

            // Drift velocity
            var vel = so.FindProperty("VelocityModule");
            SetProp(vel, "enabled",             true);
            SetProp(vel, "x.state",             (int)ParticleSystemCurveMode.TwoConstants);
            SetProp(vel, "x.scalar",             speedMax * 0.8f);
            SetProp(vel, "x.minScalar",         -speedMax * 0.8f);
            SetProp(vel, "y.state",             (int)ParticleSystemCurveMode.TwoConstants);
            SetProp(vel, "y.scalar",            -speedMin);
            SetProp(vel, "y.minScalar",         -speedMax * 0.5f);
            SetProp(vel, "z.state",             (int)ParticleSystemCurveMode.TwoConstants);
            SetProp(vel, "z.scalar",             speedMax * 0.4f);
            SetProp(vel, "z.minScalar",         -speedMax * 0.4f);
            SetProp(vel, "speedModifier.state",  (int)ParticleSystemCurveMode.Constant);
            SetProp(vel, "speedModifier.scalar", 1f);
            SetProp(vel, "inWorldSpace",         true);

            // Color over lifetime
            var col = so.FindProperty("ColorModule");
            SetProp(col, "enabled", true);
            var colGrad = new Gradient();
            colGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.5f, 0.8f), new GradientAlphaKey(0f, 1f) }
            );
            SetGradientProp(col, "gradient", colGrad);

            var noise = so.FindProperty("NoiseModule");
            SetProp(noise, "enabled",            true);
            SetProp(noise, "strength.scalar",    0.06f);
            SetProp(noise, "strength.state",     (int)ParticleSystemCurveMode.Constant);
            SetProp(noise, "frequency",          0.15f);
            SetProp(noise, "scrollSpeed.scalar", 0.04f);
            SetProp(noise, "scrollSpeed.state",  (int)ParticleSystemCurveMode.Constant);
            SetProp(noise, "quality",            1);

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        return ps;
    }

    // ─── Helpers ───────────────────────────────────────────────────────────────

    private static void RemoveAtmosphereGO(UnityEngine.SceneManagement.Scene scene, string goName)
    {
        foreach (var r in scene.GetRootGameObjects())
        {
            if (r.name == goName)
            {
                Object.DestroyImmediate(r);
                return;
            }
        }
    }

    private static IEnumerable<UnityEngine.SceneManagement.Scene> GetOpenScenes()
    {
        for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            yield return EditorSceneManager.GetSceneAt(i);
    }

    private static void SetProp(SerializedProperty parent, string relPath, float val)
    {
        var p = parent.FindPropertyRelative(relPath);
        if (p != null) p.floatValue = val;
    }

    private static void SetProp(SerializedProperty parent, string relPath, int val)
    {
        var p = parent.FindPropertyRelative(relPath);
        if (p != null) p.intValue = val;
    }

    private static void SetProp(SerializedProperty parent, string relPath, bool val)
    {
        var p = parent.FindPropertyRelative(relPath);
        if (p != null) p.boolValue = val;
    }

    private static void SetColorProp(SerializedProperty parent, string relPath, Color val)
    {
        var p = parent.FindPropertyRelative(relPath);
        if (p != null) p.colorValue = val;
    }

    private static void SetGradientProp(SerializedProperty parent, string relPath, Gradient val)
    {
        var p = parent.FindPropertyRelative(relPath);
        if (p != null) p.gradientValue = val;
    }
}
