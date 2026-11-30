using System.Collections.Generic;
using ArenaGameplay;
using ArenaVisuals;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class GameplaySetup
{
    private const string PhysMatDir = "Assets/Environment/Materials";

    public static string Run()
    {
        var log = new System.Text.StringBuilder();

        // ── 1. Physics Material (Bounciness = 1, zero friction) ───────────────
        string ballMatPath   = PhysMatDir + "/PHYS_BallBouncy.physicsmaterial";
        string arenaMatPath  = PhysMatDir + "/PHYS_ArenaSurface.physicsmaterial";
        var ballPhysMat  = GetOrCreatePhysMat(ballMatPath,  1f, PhysicsMaterialCombine.Maximum, 0f);
        var arenaPhysMat = GetOrCreatePhysMat(arenaMatPath, 1f, PhysicsMaterialCombine.Maximum, 0f);
        log.AppendLine($"PhysMats created: {ballMatPath}, {arenaMatPath}");

        // ── 2. Arena wall + floor colliders: assign arena physics material ────
        var arenaWalls = GameObject.Find("ArenaWalls");
        if (arenaWalls != null)
        {
            foreach (var bc in arenaWalls.GetComponentsInChildren<BoxCollider>())
            {
                bc.sharedMaterial = arenaPhysMat;
                EditorUtility.SetDirty(bc.gameObject);
            }
            log.AppendLine("Wall BoxColliders: physics material set");
        }

        var arenaFloor = GameObject.Find("ArenaFloor");
        if (arenaFloor != null)
        {
            var mc = arenaFloor.GetComponent<MeshCollider>();
            if (mc != null) { mc.sharedMaterial = arenaPhysMat; EditorUtility.SetDirty(arenaFloor); }
        }

        // ── 3. Pillars: add SphereColliders with arena physics mat ───────────
        var pillarsRoot = GameObject.Find("Pillars");
        var pillarList = new List<GameObject>();

        if (pillarsRoot != null)
        {
            for (int i = 0; i < pillarsRoot.transform.childCount; i++)
            {
                var pillar = pillarsRoot.transform.GetChild(i).gameObject;
                pillarList.Add(pillar);

                // Collider on the top-level pillar parent (child mesh has no collider yet)
                var sc = pillar.GetComponent<SphereCollider>();
                if (sc == null) sc = pillar.AddComponent<SphereCollider>();
                // Fit to roughly the pillar mesh extents (scale 0.5, mesh extents 0.70)
                sc.radius = 0.70f;
                sc.center = new Vector3(0f, 2.1f, 0f); // mid-height of pillar mesh
                sc.sharedMaterial = arenaPhysMat;
                EditorUtility.SetDirty(pillar);
                log.AppendLine($"Pillar[{i}] '{pillar.name}': SphereCollider configured");
            }
        }

        // ── 4. Energy Ball: configure Rigidbody, SphereCollider, components ──
        var ballGo = GameObject.Find("EnergyBall");
        if (ballGo == null)
        {
            // Ball was not found – create a minimal one at arena center
            ballGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ballGo.name = "EnergyBall";
            ballGo.transform.position = new Vector3(-0.08f, 0.85f, -0.58f);
            ballGo.transform.localScale = Vector3.one * 0.42f;
            log.AppendLine("EnergyBall: created as fallback primitive");
        }
        else
        {
            // Fix Y height so it's on the floor surface with proper clearance
            var p = ballGo.transform.position;
            if (p.y < 0.4f || p.y > 5f) ballGo.transform.position = new Vector3(p.x, 0.85f, p.z);
        }

        // SphereCollider
        var ballSc = ballGo.GetComponent<SphereCollider>();
        if (ballSc == null) ballSc = ballGo.AddComponent<SphereCollider>();
        ballSc.radius = 0.36f;
        ballSc.sharedMaterial = ballPhysMat;

        // Rigidbody
        var rb = ballGo.GetComponent<Rigidbody>();
        if (rb == null) rb = ballGo.AddComponent<Rigidbody>();
        rb.useGravity = false;
        rb.linearDamping = 0f;
        rb.angularDamping = 0f;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.constraints = RigidbodyConstraints.FreezePositionY
                       | RigidbodyConstraints.FreezeRotationX
                       | RigidbodyConstraints.FreezeRotationZ;

        // BallController
        var bc2 = ballGo.GetComponent<BallController>();
        if (bc2 == null) bc2 = ballGo.AddComponent<BallController>();
        log.AppendLine($"EnergyBall: Rigidbody + BallController attached");

        // BallPillarCollisionHandler
        var bpch = ballGo.GetComponent<BallPillarCollisionHandler>();
        if (bpch == null) bpch = ballGo.AddComponent<BallPillarCollisionHandler>();
        log.AppendLine("EnergyBall: BallPillarCollisionHandler attached");

        // ── 5. PlayerPillarController on a GameManager object ────────────────
        var gm = GameObject.Find("GameManager");
        if (gm == null)
        {
            gm = new GameObject("GameManager");
            log.AppendLine("GameManager: created");
        }

        var ppc = gm.GetComponent<PlayerPillarController>();
        if (ppc == null) ppc = gm.AddComponent<PlayerPillarController>();

        // Wire activePillarController already on Environment_Redesigned
        var envRoot = GameObject.Find("Environment_Redesigned");
        ActivePillarController apc = null;
        if (envRoot != null)
        {
            apc = envRoot.GetComponent<ActivePillarController>();
            if (apc == null) apc = envRoot.AddComponent<ActivePillarController>();
        }

        // Wire pillar list into PlayerPillarController via SerializedObject
        // so the Inspector reflects the assignment properly
        var so = new SerializedObject(ppc);
        var pillarsArrayProp = so.FindProperty("pillars");
        pillarsArrayProp.ClearArray();
        pillarsArrayProp.arraySize = pillarList.Count;
        for (int i = 0; i < pillarList.Count; i++)
            pillarsArrayProp.GetArrayElementAtIndex(i).objectReferenceValue = pillarList[i];
        so.FindProperty("currentPillarIndex").intValue = 0;

        if (apc != null)
        {
            var apcProp = so.FindProperty("activePillarVisuals");
            if (apcProp != null) apcProp.objectReferenceValue = apc;
        }
        so.ApplyModifiedProperties();

        // Wire PlayerPillarController ref into BallPillarCollisionHandler
        var bpchSo = new SerializedObject(bpch);
        var ppcProp = bpchSo.FindProperty("playerPillarController");
        if (ppcProp != null) ppcProp.objectReferenceValue = ppc;
        bpchSo.ApplyModifiedProperties();

        // Wire ActivePillarController's pillar list (PillarHighlight components)
        if (apc != null && pillarList.Count > 0)
        {
            var apcSo = new SerializedObject(apc);
            var hlListProp = apcSo.FindProperty("pillars");
            if (hlListProp != null)
            {
                hlListProp.ClearArray();
                int filled = 0;
                for (int i = 0; i < pillarList.Count; i++)
                {
                    var hl = pillarList[i].GetComponent<PillarHighlight>();
                    if (hl == null) continue;
                    hlListProp.arraySize = filled + 1;
                    hlListProp.GetArrayElementAtIndex(filled).objectReferenceValue = hl;
                    filled++;
                }
                apcSo.FindProperty("activeIndex").intValue = 0;
                apcSo.ApplyModifiedProperties();
            }
            log.AppendLine($"ActivePillarController: wired {pillarList.Count} PillarHighlights");
        }

        log.AppendLine($"PlayerPillarController: wired {pillarList.Count} pillars on GameManager");

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();

        // ── 6. Quick sanity print ─────────────────────────────────────────────
        log.AppendLine("\n=== SCENE WIRING SUMMARY ===");
        log.AppendLine($"Pillars registered: {pillarList.Count}");
        log.AppendLine($"Ball position: {ballGo.transform.position}");
        log.AppendLine($"Rigidbody constraints: {rb.constraints}");
        log.AppendLine($"BallController attached: {ballGo.GetComponent<BallController>() != null}");
        log.AppendLine($"BallPillarCollisionHandler attached: {ballGo.GetComponent<BallPillarCollisionHandler>() != null}");
        log.AppendLine($"PlayerPillarController attached to GameManager: {gm.GetComponent<PlayerPillarController>() != null}");
        return log.ToString();
    }

    private static PhysicsMaterial GetOrCreatePhysMat(string path, float bounciness,
        PhysicsMaterialCombine bounceCombine, float friction)
    {
        var mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
        if (mat == null)
        {
            mat = new PhysicsMaterial(System.IO.Path.GetFileNameWithoutExtension(path))
            {
                bounciness = bounciness,
                bounceCombine = bounceCombine,
                dynamicFriction = friction,
                staticFriction = friction,
                frictionCombine = PhysicsMaterialCombine.Minimum
            };
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.bounciness = bounciness;
            mat.bounceCombine = bounceCombine;
            mat.dynamicFriction = friction;
            mat.staticFriction = friction;
            mat.frictionCombine = PhysicsMaterialCombine.Minimum;
            EditorUtility.SetDirty(mat);
        }
        return mat;
    }
}
