using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using ArenaVisuals;

public static class UpgradePass
{
    private const string MatDir = "Assets/Environment/Materials";
    private const string PrefabDir = "Assets/Environment/Prefabs";
    private const string TexDir = "Assets/Environment/Textures";

    public static string Run()
    {
        Vector3 arenaCenter = new Vector3(-0.08f, 0f, -0.58f);
        var envRoot = GameObject.Find("Environment_Redesigned");
        if (envRoot == null) return "Error: Environment_Redesigned not found.";

        // 1. Materials for Energy Ball & Vertical Cyan Beam
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
        Shader urpPartUnlit = Shader.Find("Universal Render Pipeline/Particles/Unlit");

        var matCore = CreateOrUpdateMat(MatDir + "/MAT_EnergyCore.mat", urpLit);
        matCore.SetColor("_BaseColor", new Color(1.0f, 0.85f, 0.35f, 1f));
        matCore.EnableKeyword("_EMISSION");
        matCore.SetColor("_EmissionColor", new Color(5.2f, 2.8f, 0.45f, 1f));

        var matShell = CreateOrUpdateMat(MatDir + "/MAT_EnergyShell.mat", urpUnlit);
        SetupTransparentAdditive(matShell, new Color(1.0f, 0.45f, 0.08f, 0.42f));

        var matTrail = CreateOrUpdateMat(MatDir + "/MAT_EnergyTrail.mat", urpPartUnlit != null ? urpPartUnlit : urpUnlit);
        SetupTransparentAdditive(matTrail, new Color(1.0f, 0.55f, 0.10f, 0.85f));
        var mistTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/TEX_Mist.png");
        if (mistTex != null) matTrail.SetTexture("_BaseMap", mistTex);

        var matSpark = CreateOrUpdateMat(MatDir + "/MAT_EnergySpark.mat", urpPartUnlit != null ? urpPartUnlit : urpUnlit);
        SetupTransparentAdditive(matSpark, new Color(1.0f, 0.65f, 0.15f, 1.0f));
        if (mistTex != null) matSpark.SetTexture("_BaseMap", mistTex);

        var matBeam = CreateOrUpdateMat(MatDir + "/MAT_CyanBeam.mat", urpUnlit);
        SetupTransparentAdditive(matBeam, new Color(0.15f, 0.85f, 1.0f, 0.25f));

        // 2. Build Energy Ball Prefab & Place in Scene
        var ballPrefab = BuildEnergyBallPrefab(matCore, matShell, matTrail, matSpark);
        var oldBall = GameObject.Find("EnergyBall");
        if (oldBall != null) Object.DestroyImmediate(oldBall);

        var ballGo = (GameObject)PrefabUtility.InstantiatePrefab(ballPrefab);
        ballGo.name = "EnergyBall";
        ballGo.transform.position = arenaCenter + new Vector3(1.8f, 0.85f, 1.2f);

        // 3. Upgrade Pillars with PillarHighlight & ActivePillarController
        var pillarsRoot = GameObject.Find("Pillars");
        var ringsRoot = GameObject.Find("PillarBaseRings");
        var highlightList = new List<PillarHighlight>();

        if (pillarsRoot != null && ringsRoot != null)
        {
            int count = Mathf.Min(pillarsRoot.transform.childCount, ringsRoot.transform.childCount);
            for (int i = 0; i < count; i++)
            {
                var pillar = pillarsRoot.transform.GetChild(i);
                var ring = ringsRoot.transform.GetChild(i);

                var ph = pillar.GetComponent<PillarHighlight>();
                if (ph == null) ph = pillar.gameObject.AddComponent<PillarHighlight>();

                // Ensure VerticalBeam child exists on the ring
                Transform beamT = ring.Find("VerticalBeam");
                GameObject beamGo;
                if (beamT == null)
                {
                    beamGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    beamGo.name = "VerticalBeam";
                    Object.DestroyImmediate(beamGo.GetComponent<Collider>());
                    beamGo.transform.SetParent(ring, false);
                    beamGo.transform.localPosition = new Vector3(0f, 1.35f, 0f);
                    beamGo.transform.localScale = new Vector3(1.15f, 1.35f, 1.15f);
                }
                else
                {
                    beamGo = beamT.gameObject;
                }
                var beamMr = beamGo.GetComponent<MeshRenderer>();
                beamMr.sharedMaterial = matBeam;
                beamMr.shadowCastingMode = ShadowCastingMode.Off;
                beamMr.receiveShadows = false;

                var pillarMr = pillar.GetComponentInChildren<MeshRenderer>();
                var ringMr = ring.GetComponent<MeshRenderer>();
                var cyanLight = ring.GetComponentInChildren<Light>();

                ph.Configure(pillarMr, ringMr, beamMr, cyanLight);
                highlightList.Add(ph);
            }

            var ctrl = envRoot.GetComponent<ActivePillarController>();
            if (ctrl == null) ctrl = envRoot.AddComponent<ActivePillarController>();
            // Highlight index 1 (right-side pillar) initially
            ctrl.SetPillars(highlightList, initialIndex: Mathf.Min(1, highlightList.Count - 1));
        }

        // 4. Environment & Fog separation (remove Moon, deepen navy/black void)
        var moon = GameObject.Find("Moon");
        if (moon != null) Object.DestroyImmediate(moon);

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.04f, 0.055f, 0.13f, 1f);
        RenderSettings.fogDensity = 0.012f;

        // 5. Save & Mark Dirty
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        return $"UpgradePass complete! Pillars wired: {highlightList.Count}, EnergyBall created.";
    }

    private static GameObject BuildEnergyBallPrefab(Material matCore, Material matShell, Material matTrail, Material matSpark)
    {
        var root = new GameObject("PF_EnergyBall");

        // Physics (Rigidbody-compatible, no hardcoded movement)
        var rb = root.AddComponent<Rigidbody>();
        rb.useGravity = false;
        rb.linearDamping = 0f;
        rb.angularDamping = 0.05f;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

        var col = root.AddComponent<SphereCollider>();
        col.radius = 0.36f;

        // Inner Core Sphere
        var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        core.name = "Core";
        Object.DestroyImmediate(core.GetComponent<Collider>());
        core.transform.SetParent(root.transform, false);
        core.transform.localScale = Vector3.one * 0.42f;
        core.GetComponent<MeshRenderer>().sharedMaterial = matCore;

        // Outer Emissive Shell
        var shell = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        shell.name = "OuterShell";
        Object.DestroyImmediate(shell.GetComponent<Collider>());
        shell.transform.SetParent(root.transform, false);
        shell.transform.localScale = Vector3.one * 0.68f;
        var shellMr = shell.GetComponent<MeshRenderer>();
        shellMr.sharedMaterial = matShell;
        shellMr.shadowCastingMode = ShadowCastingMode.Off;

        // Point Light
        var lightGo = new GameObject("BallLight");
        lightGo.transform.SetParent(root.transform, false);
        var lt = lightGo.AddComponent<Light>();
        lt.type = LightType.Point;
        lt.color = new Color(1.0f, 0.52f, 0.10f);
        lt.intensity = 6.5f;
        lt.range = 5.5f;
        lt.shadows = LightShadows.None;

        // Smooth Tapered Trail Renderer
        var trail = root.AddComponent<TrailRenderer>();
        trail.time = 0.55f;
        trail.minVertexDistance = 0.04f;
        trail.sharedMaterial = matTrail;
        trail.shadowCastingMode = ShadowCastingMode.Off;
        trail.widthCurve = new AnimationCurve(
            new Keyframe(0f, 0.45f),
            new Keyframe(0.5f, 0.20f),
            new Keyframe(1f, 0.0f)
        );
        var grad = new Gradient();
        grad.SetKeys(
            new[] {
                new GradientColorKey(new Color(1.0f, 0.78f, 0.25f), 0f),
                new GradientColorKey(new Color(1.0f, 0.42f, 0.05f), 0.5f),
                new GradientColorKey(new Color(0.8f, 0.18f, 0.02f), 1f)
            },
            new[] {
                new GradientAlphaKey(0.95f, 0f),
                new GradientAlphaKey(0.50f, 0.6f),
                new GradientAlphaKey(0.0f, 1f)
            }
        );
        trail.colorGradient = grad;

        // Sparks & Aura Particle System (World space so sparks trail behind movement)
        var sparksGo = new GameObject("BallSparks");
        sparksGo.transform.SetParent(root.transform, false);
        var ps = sparksGo.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.78f, 0.25f, 1f), new Color(1.0f, 0.38f, 0.05f, 1f));
        main.maxParticles = 60;

        var emission = ps.emission;
        emission.rateOverTime = 24f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.28f;

        var colOverLife = ps.colorOverLifetime;
        colOverLife.enabled = true;
        var pGrad = new Gradient();
        pGrad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.4f, 0.05f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
        );
        colOverLife.color = pGrad;

        var psr = sparksGo.GetComponent<ParticleSystemRenderer>();
        psr.sharedMaterial = matSpark;
        psr.shadowCastingMode = ShadowCastingMode.Off;

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "/PF_EnergyBall.prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static Material CreateOrUpdateMat(string path, Shader shader)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void SetupTransparentAdditive(Material mat, Color color)
    {
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Surface", 1f); // Transparent
        mat.SetFloat("_Blend", 2f);   // Additive
        mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)BlendMode.One);
        mat.SetInt("_ZWrite", 0);
        mat.renderQueue = 3000;
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        EditorUtility.SetDirty(mat);
    }
}
