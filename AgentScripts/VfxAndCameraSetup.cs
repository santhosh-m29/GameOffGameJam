using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ArenaGameplay;

public static class VfxAndCameraSetup
{
    public static string Setup()
    {
        // 1. Move CameraShakeController onto Main Camera
        var gm = GameObject.Find("GameManager");
        if (gm != null)
        {
            var oldShake = gm.GetComponent<CameraShakeController>();
            if (oldShake != null) Object.DestroyImmediate(oldShake);
        }

        var cam = Camera.main;
        if (cam == null) return "ERROR: Main Camera not found!";

        var camShake = cam.GetComponent<CameraShakeController>();
        if (camShake == null) camShake = cam.gameObject.AddComponent<CameraShakeController>();

        var shakeSo = new SerializedObject(camShake);
        shakeSo.FindProperty("targetCamera").objectReferenceValue = cam;
        shakeSo.FindProperty("wallDuration").floatValue = 0.12f;
        shakeSo.FindProperty("wallIntensity").floatValue = 0.06f;
        shakeSo.FindProperty("pillarDuration").floatValue = 0.24f;
        shakeSo.FindProperty("pillarIntensity").floatValue = 0.20f;
        shakeSo.FindProperty("maxIntensity").floatValue = 0.35f;
        shakeSo.ApplyModifiedProperties();

        // 2. Ensure VFX prefab & material folders
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs"))
            AssetDatabase.CreateFolder("Assets", "Prefabs");
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs/VFX"))
            AssetDatabase.CreateFolder("Assets/Prefabs", "VFX");
        if (!AssetDatabase.IsValidFolder("Assets/Environment/Materials"))
            AssetDatabase.CreateFolder("Assets/Environment", "Materials");

        // Shared URP particle material
        string matPath = "Assets/Environment/Materials/MAT_ImpactSpark.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            mat = new Material(shader);
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", 2f);   // Additive
            mat.SetColor("_BaseColor", Color.white);
            // Soft radial circle texture
            var tex = CreateSoftCircleTex();
            mat.SetTexture("_BaseMap", tex);
            AssetDatabase.CreateAsset(mat, matPath);
        }

        var wallVfx = CreateImpactPrefab(
            "Assets/Prefabs/VFX/PF_WallImpactVFX.prefab",
            "PF_WallImpactVFX",
            mat,
            new Color(1f, 0.58f, 0.12f, 1f),
            new Color(1f, 0.32f, 0.05f, 0f),
            burstCount: 22,
            speedMin: 3.5f, speedMax: 7.0f,
            sizeMin: 0.10f, sizeMax: 0.22f,
            lifetime: 0.32f,
            coneAngle: 52f);

        var pillarVfx = CreateImpactPrefab(
            "Assets/Prefabs/VFX/PF_PillarImpactVFX.prefab",
            "PF_PillarImpactVFX",
            mat,
            new Color(0.22f, 0.96f, 1f, 1f),
            new Color(0.45f, 0.95f, 1f, 0f),
            burstCount: 38,
            speedMin: 4.5f, speedMax: 9.5f,
            sizeMin: 0.14f, sizeMax: 0.30f,
            lifetime: 0.42f,
            coneAngle: 68f);

        var wrongPillarVfx = CreateImpactPrefab(
            "Assets/Prefabs/VFX/PF_WrongPillarImpactVFX.prefab",
            "PF_WrongPillarImpactVFX",
            mat,
            new Color(1f, 0.24f, 0.12f, 1f),
            new Color(1f, 0.12f, 0.05f, 0f),
            burstCount: 34,
            speedMin: 4.2f, speedMax: 8.8f,
            sizeMin: 0.14f, sizeMax: 0.28f,
            lifetime: 0.40f,
            coneAngle: 65f);

        // 3. Wire prefabs onto EnergyBall's BallPillarCollisionHandler
        var ball = GameObject.Find("EnergyBall");
        if (ball == null) return "ERROR: EnergyBall not found!";
        var handler = ball.GetComponent<BallPillarCollisionHandler>();
        if (handler == null) return "ERROR: BallPillarCollisionHandler not found!";

        var hSo = new SerializedObject(handler);
        hSo.FindProperty("wallImpactParticlesPrefab").objectReferenceValue = wallVfx;
        hSo.FindProperty("pillarImpactParticlesPrefab").objectReferenceValue = pillarVfx;
        hSo.FindProperty("wrongPillarImpactParticlesPrefab").objectReferenceValue = wrongPillarVfx;
        hSo.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveOpenScenes();
        return "Wired CameraShakeController onto Main Camera and created/wired 3 Impact ParticleSystem prefabs!";
    }

    private static ParticleSystem CreateImpactPrefab(
        string path, string name, Material mat,
        Color startColor, Color endColor,
        short burstCount, float speedMin, float speedMax,
        float sizeMin, float sizeMax, float lifetime, float coneAngle)
    {
        var go = new GameObject(name);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.25f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.65f, lifetime);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startColor = startColor;
        main.gravityModifier = 0.6f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, burstCount) });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = coneAngle;
        shape.radius = 0.12f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(startColor, 0f), new GradientColorKey(endColor, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(grad);

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.material = mat;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab.GetComponent<ParticleSystem>();
    }

    private static Texture2D CreateSoftCircleTex()
    {
        const int sz = 64;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        float c = (sz - 1) * 0.5f;
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c)) / c;
                float a = Mathf.Clamp01(1f - d);
                a = a * a;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        byte[] png = tex.EncodeToPNG();
        string texPath = "Assets/Environment/Materials/TEX_ImpactSpark.png";
        System.IO.File.WriteAllBytes(texPath, png);
        AssetDatabase.ImportAsset(texPath);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
    }
}
