using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using ArenaGameplay;

public static class MainMenuBallSetup
{
    public static string Setup()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
        var canvas = Object.FindAnyObjectByType<Canvas>();
        if (canvas == null) return "Canvas not found";

        var cam = Camera.main;
        if (cam == null) return "Main Camera not found";

        // 1. Ensure CameraShakeController exists on Main Camera
        var shake = cam.GetComponent<CameraShakeController>();
        if (shake == null)
        {
            shake = cam.gameObject.AddComponent<CameraShakeController>();
        }

        // 2. Setup MainMenuManager for Play and Quit buttons
        var menuMgrGo = GameObject.Find("MainMenuManager");
        if (menuMgrGo == null) menuMgrGo = new GameObject("MainMenuManager");
        var menuMgr = menuMgrGo.GetComponent<MainMenuManager>();
        if (menuMgr == null) menuMgr = menuMgrGo.AddComponent<MainMenuManager>();

        // Wire Play button
        var playBtnGo = canvas.transform.Find("MainMenuButton")?.GetComponent<Button>();
        if (playBtnGo != null)
        {
            // Clear existing and add persistent listener to menuMgr.PlayGame
            UnityEditor.Events.UnityEventTools.RemovePersistentListener(playBtnGo.onClick, menuMgr.PlayGame);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(playBtnGo.onClick, menuMgr.PlayGame);
            EditorUtility.SetDirty(playBtnGo);
        }

        // Wire Quit button
        var quitBtnGo = canvas.transform.Find("MainMenuButton (1)")?.GetComponent<Button>();
        if (quitBtnGo != null)
        {
            UnityEditor.Events.UnityEventTools.RemovePersistentListener(quitBtnGo.onClick, menuMgr.QuitGame);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(quitBtnGo.onClick, menuMgr.QuitGame);
            EditorUtility.SetDirty(quitBtnGo);
        }

        // 3. Find or load physics material
        var bouncyMat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>("Assets/Environment/Materials/PHYS_BallBouncy.physicMaterial");

        // 4. Setup Canvas Screen Boundaries (colliders along the 4 edges of the Canvas)
        var boundsRoot = GameObject.Find("CanvasScreenBounds");
        if (boundsRoot != null) Object.DestroyImmediate(boundsRoot);
        boundsRoot = new GameObject("CanvasScreenBounds");
        boundsRoot.transform.SetParent(canvas.transform, false);

        var canvasRt = canvas.GetComponent<RectTransform>();
        Rect r = canvasRt.rect;
        float halfW = r.width * 0.5f;
        float halfH = r.height * 0.5f;
        float thickness = 40f;

        // Top wall
        CreateBoundaryBox(boundsRoot.transform, "TopWall", new Vector3(0f, halfH + thickness * 0.5f, 0f), new Vector3(r.width + thickness * 2f, thickness, 50f), bouncyMat);
        // Bottom wall
        CreateBoundaryBox(boundsRoot.transform, "BottomWall", new Vector3(0f, -halfH - thickness * 0.5f, 0f), new Vector3(r.width + thickness * 2f, thickness, 50f), bouncyMat);
        // Left wall
        CreateBoundaryBox(boundsRoot.transform, "LeftWall", new Vector3(-halfW - thickness * 0.5f, 0f, 0f), new Vector3(thickness, r.height + thickness * 2f, 50f), bouncyMat);
        // Right wall
        CreateBoundaryBox(boundsRoot.transform, "RightWall", new Vector3(halfW + thickness * 0.5f, 0f, 0f), new Vector3(thickness, r.height + thickness * 2f, 50f), bouncyMat);

        // 5. Add Colliders to UI Obstacles
        // PLAY Button
        SetupUIObstacle(playBtnGo?.gameObject, bouncyMat, 0f, 0f);
        // QUIT Button
        SetupUIObstacle(quitBtnGo?.gameObject, bouncyMat, 0f, 0f);

        // Title (ActiveComboGroup / ComboLabel "BALLER" and MultLabel)
        var titleGroup = canvas.transform.Find("ActiveComboGroup");
        if (titleGroup != null)
        {
            var comboLabel = titleGroup.Find("ComboLabel");
            if (comboLabel != null) SetupUIObstacle(comboLabel.gameObject, bouncyMat, -20f, -10f);

            var multLabel = titleGroup.Find("MultLabel");
            if (multLabel != null) SetupUIObstacle(multLabel.gameObject, bouncyMat, -10f, -6f);
        }

        // 6. Instantiate EnergyBall in the canvas/scene
        var ballPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Environment/Prefabs/PF_EnergyBall.prefab");
        var existingBall = GameObject.Find("EnergyBall");
        if (existingBall != null) Object.DestroyImmediate(existingBall);

        GameObject ballObj = null;
        if (ballPrefab != null)
        {
            ballObj = (GameObject)PrefabUtility.InstantiatePrefab(ballPrefab);
        }
        else
        {
            ballObj = new GameObject("EnergyBall");
        }
        ballObj.name = "EnergyBall";
        // Place as child of Canvas so it naturally shares the canvas coordinate plane (XY)
        ballObj.transform.SetParent(canvas.transform, false);
        ballObj.transform.localPosition = new Vector3(0f, 50f, 0f);
        // Sphere collider radius in world space was 0.36; canvas scale is ~0.04 so in canvas local scale ~18-20 units
        // If ball localScale is (25, 25, 25) with radius 0.5, diameter is ~25 canvas units (similar to button height 66)
        ballObj.transform.localScale = new Vector3(32f, 32f, 32f);

        // Rigidbody
        var rb = ballObj.GetComponent<Rigidbody>();
        if (rb == null) rb = ballObj.AddComponent<Rigidbody>();
        rb.useGravity = false;
        rb.linearDamping = 0f;
        rb.angularDamping = 0f;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        // SphereCollider
        var col = ballObj.GetComponent<SphereCollider>();
        if (col == null) col = ballObj.AddComponent<SphereCollider>();
        col.sharedMaterial = bouncyMat;
        col.radius = 0.5f;

        // BallController
        var bc = ballObj.GetComponent<BallController>();
        if (bc == null) bc = ballObj.AddComponent<BallController>();
        
        var bcSo = new SerializedObject(bc);
        bcSo.FindProperty("movementPlane").enumValueIndex = 1; // MovementPlane.XY
        bcSo.FindProperty("initialSpeed").floatValue = 280f; // in canvas units/sec
        bcSo.FindProperty("minSpeed").floatValue = 220f;
        bcSo.FindProperty("maxSpeed").floatValue = 500f;
        bcSo.FindProperty("progressiveSpeed").boolValue = true;
        bcSo.FindProperty("speedIncreasePerSecond").floatValue = 5f;
        bcSo.FindProperty("initialDirection").vector2Value = new Vector2(0.82f, 0.57f).normalized;
        bcSo.FindProperty("randomizeDirection").boolValue = true;
        bcSo.ApplyModifiedProperties();
        bc.ConfigureRigidbody();

        // BallPillarCollisionHandler
        var bph = ballObj.GetComponent<BallPillarCollisionHandler>();
        if (bph == null) bph = ballObj.AddComponent<BallPillarCollisionHandler>();

        var wallVfx = AssetDatabase.LoadAssetAtPath<ParticleSystem>("Assets/Prefabs/VFX/PF_WallImpactVFX.prefab");
        var pillarVfx = AssetDatabase.LoadAssetAtPath<ParticleSystem>("Assets/Prefabs/VFX/PF_PillarImpactVFX.prefab");
        var wrongVfx = AssetDatabase.LoadAssetAtPath<ParticleSystem>("Assets/Prefabs/VFX/PF_WrongPillarImpactVFX.prefab");

        var bphSo = new SerializedObject(bph);
        bphSo.FindProperty("wallImpactParticlesPrefab").objectReferenceValue = wallVfx;
        bphSo.FindProperty("pillarImpactParticlesPrefab").objectReferenceValue = pillarVfx;
        bphSo.FindProperty("wrongPillarImpactParticlesPrefab").objectReferenceValue = wrongVfx;
        bphSo.ApplyModifiedProperties();

        // TrailRenderer adjustments for canvas scale
        var tr = ballObj.GetComponentInChildren<TrailRenderer>();
        if (tr != null)
        {
            tr.widthMultiplier = 24f;
            tr.time = 0.45f;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        return "MainMenu bouncing ball and UI buttons setup complete!";
    }

    private static void CreateBoundaryBox(Transform parent, string name, Vector3 localPos, Vector3 size, PhysicsMaterial mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var box = go.AddComponent<BoxCollider>();
        box.size = size;
        box.sharedMaterial = mat;
    }

    private static void SetupUIObstacle(GameObject go, PhysicsMaterial mat, float paddingX, float paddingY)
    {
        if (go == null) return;
        var rt = go.GetComponent<RectTransform>();
        if (rt == null) return;

        var box = go.GetComponent<BoxCollider>();
        if (box == null) box = go.AddComponent<BoxCollider>();
        box.sharedMaterial = mat;
        box.size = new Vector3(Mathf.Max(10f, rt.rect.width + paddingX), Mathf.Max(10f, rt.rect.height + paddingY), 50f);
        box.center = new Vector3(0f, 0f, 0f);
    }
}
