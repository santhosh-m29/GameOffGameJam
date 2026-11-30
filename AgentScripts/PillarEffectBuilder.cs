using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ArenaVisuals;
using System.Collections.Generic;

/// <summary>
/// Creates and wires the full pillar selection visual effect for every pillar in the scene.
/// Run once from AgentScripts/. Safe to re-run; it destroys and recreates the effect children.
/// </summary>
public static class PillarEffectBuilder
{
    private const string MatDir    = "Assets/Environment/Materials";
    private const string MeshDir   = "Assets/Environment/Meshes";
    private const string PrefabDir = "Assets/Prefabs";

    // Pillar world-space size from inspector inspection
    private const float PillarHeight = 2.10f;
    private const float PillarRadius = 0.45f;  // half of 0.90

    public static string Build()
    {
        EnsureFolders();

        var beamMat  = CreateOrUpdateBeamMaterial();
        var ringMat  = CreateOrUpdateRingMaterial();
        var beamMesh = CreateOrUpdateBeamMesh();
        var arcMesh  = CreateOrUpdateArcMesh(innerRadius: 0.66f, outerRadius: 0.76f, arcDeg: 62f, subdivisions: 12);

        var pillars = Object.FindObjectsByType<PillarHighlight>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (pillars.Length == 0) return "ERROR: No PillarHighlight components found in scene.";

        int rebuilt = 0;
        foreach (var ph in pillars)
        {
            RebuildPillarEffects(ph, beamMat, ringMat, beamMesh, arcMesh);
            rebuilt++;
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        return $"Built pillar selection effects on {rebuilt} pillars. Scene saved.";
    }

    // ── Per-pillar rebuild ─────────────────────────────────────────────────────

    private static void RebuildPillarEffects(
        PillarHighlight ph,
        Material beamMat,
        Material ringMat,
        Mesh beamMesh,
        Mesh arcMesh)
    {
        for (int i = ph.transform.childCount - 1; i >= 0; i--)
        {
            var child = ph.transform.GetChild(i);
            if (child.name == "FX_SelectionBeam"
             || child.name == "FX_RingContainer"
             || child.name == "FX_FloorGlow")
            {
                Object.DestroyImmediate(child.gameObject);
            }
        }

        Renderer pillarRenderer = null;
        var defaultChild = ph.transform.Find("default");
        if (defaultChild != null) pillarRenderer = defaultChild.GetComponent<Renderer>();

        // 1. Selection Beam (open-ended vertical light column with soft top fade)
        var beam = BuildBeam(ph.transform, beamMat, beamMesh);

        // 2. Segmented Ring Indicator (independent container with curved arc segments)
        var (ringContainer, ringSegments) = BuildRingContainer(ph.transform, ringMat, arcMesh);

        // 3. Floor glow point light
        var floorLight = BuildFloorLight(ph.transform);

        // 4. Ensure PillarSelectionEffect on the pillar root
        var effect = ph.GetComponent<PillarSelectionEffect>();
        if (effect == null) effect = ph.gameObject.AddComponent<PillarSelectionEffect>();

        var effectSo = new SerializedObject(effect);
        effectSo.FindProperty("beamRenderer").objectReferenceValue = beam;
        effectSo.FindProperty("ringContainer").objectReferenceValue = ringContainer.transform;
        effectSo.FindProperty("floorGlowLight").objectReferenceValue = floorLight;
        effectSo.FindProperty("pillarRenderer").objectReferenceValue = pillarRenderer;

        var listProp = effectSo.FindProperty("ringSegmentRenderers");
        listProp.ClearArray();
        listProp.arraySize = ringSegments.Count;
        for (int i = 0; i < ringSegments.Count; i++)
            listProp.GetArrayElementAtIndex(i).objectReferenceValue = ringSegments[i];
        effectSo.ApplyModifiedProperties();

        ph.SetHighlighted(false, instant: true);
    }

    // ── Selection Beam ─────────────────────────────────────────────────────────

    private static Renderer BuildBeam(Transform parent, Material beamMat, Mesh beamMesh)
    {
        float invX = parent.lossyScale.x > 0.001f ? 1f / parent.lossyScale.x : 1f;
        float invY = parent.lossyScale.y > 0.001f ? 1f / parent.lossyScale.y : 1f;
        float invZ = parent.lossyScale.z > 0.001f ? 1f / parent.lossyScale.z : 1f;

        var beamGo = new GameObject("FX_SelectionBeam");
        beamGo.transform.SetParent(parent, false);
        beamGo.transform.localPosition = Vector3.zero;
        // World diameter ~1.12m (radius 0.56m around 0.45m pillar), world height ~3.2m
        beamGo.transform.localScale = new Vector3(1.12f * invX, 3.20f * invY, 1.12f * invZ);
        beamGo.SetActive(false);

        var mf = beamGo.AddComponent<MeshFilter>();
        mf.sharedMesh = beamMesh;

        var mr = beamGo.AddComponent<MeshRenderer>();
        mr.sharedMaterial = beamMat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        return mr;
    }

    // ── Ring Segments ──────────────────────────────────────────────────────────

    private static (GameObject container, List<Renderer> segments) BuildRingContainer(
        Transform parent,
        Material ringMat,
        Mesh arcMesh)
    {
        float invX = parent.lossyScale.x > 0.001f ? 1f / parent.lossyScale.x : 1f;
        float invY = parent.lossyScale.y > 0.001f ? 1f / parent.lossyScale.y : 1f;
        float invZ = parent.lossyScale.z > 0.001f ? 1f / parent.lossyScale.z : 1f;

        var container = new GameObject("FX_RingContainer");
        container.transform.SetParent(parent, false);
        container.transform.localPosition = new Vector3(0f, 0.04f * invY, 0f);
        container.transform.localScale = new Vector3(invX, invY, invZ);
        container.SetActive(false);

        const int segmentCount = 4;
        var renderers = new List<Renderer>();

        for (int i = 0; i < segmentCount; i++)
        {
            float baseAngle = i * (360f / segmentCount);

            var segGo = new GameObject($"RingSeg_{i}");
            segGo.transform.SetParent(container.transform, false);
            segGo.transform.localEulerAngles = new Vector3(0f, baseAngle, 0f);

            var arcGo = new GameObject("ArcMesh");
            arcGo.transform.SetParent(segGo.transform, false);

            var mf = arcGo.AddComponent<MeshFilter>();
            mf.sharedMesh = arcMesh;

            var mr = arcGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = ringMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            renderers.Add(mr);
        }

        return (container, renderers);
    }

    // ── Floor Glow Light ───────────────────────────────────────────────────────

    private static Light BuildFloorLight(Transform parent)
    {
        var lightGo = new GameObject("FX_FloorGlow");
        lightGo.transform.SetParent(parent, false);
        lightGo.transform.localPosition = new Vector3(0f, 0.18f, 0f);

        var lt = lightGo.AddComponent<Light>();
        lt.type      = LightType.Point;
        lt.color     = new Color(0.18f, 0.88f, 1.0f);
        lt.range     = 3.0f;
        lt.intensity = 0.6f;
        lt.shadows   = LightShadows.None;

        return lt;
    }

    // ── Custom Procedural Meshes (saved as assets) ─────────────────────────────

    private static Mesh CreateOrUpdateBeamMesh()
    {
        string path = MeshDir + "/SelectionBeamMesh.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        var mesh = existing != null ? existing : new Mesh();
        mesh.Clear();
        mesh.name = "SelectionBeamMesh";

        // Open-ended cylinder: radius 0.5, height 0..1, 4 vertical rings for smooth alpha fade
        const int radialSegs = 24;
        float[] ringHeights = { 0.00f, 0.18f, 0.58f, 1.00f };
        float[] ringAlphas  = { 0.40f, 1.00f, 0.45f, 0.00f };

        int rings = ringHeights.Length;
        int vertCount = rings * (radialSegs + 1);
        var verts  = new Vector3[vertCount];
        var norms  = new Vector3[vertCount];
        var uvs    = new Vector2[vertCount];
        var colors = new Color[vertCount];

        int idx = 0;
        for (int r = 0; r < rings; r++)
        {
            float y = ringHeights[r];
            float a = ringAlphas[r];
            for (int s = 0; s <= radialSegs; s++)
            {
                float u = (float)s / radialSegs;
                float angle = u * Mathf.PI * 2f;
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);

                verts[idx]  = new Vector3(cos * 0.5f, y, sin * 0.5f);
                norms[idx]  = new Vector3(cos, 0f, sin);
                uvs[idx]    = new Vector2(u, y);
                colors[idx] = new Color(1f, 1f, 1f, a);
                idx++;
            }
        }

        var tris = new List<int>((rings - 1) * radialSegs * 6);
        int stride = radialSegs + 1;
        for (int r = 0; r < rings - 1; r++)
        {
            for (int s = 0; s < radialSegs; s++)
            {
                int i0 = r * stride + s;
                int i1 = i0 + 1;
                int i2 = (r + 1) * stride + s;
                int i3 = i2 + 1;

                tris.Add(i0); tris.Add(i2); tris.Add(i1);
                tris.Add(i1); tris.Add(i2); tris.Add(i3);
            }
        }

        mesh.vertices  = verts;
        mesh.normals   = norms;
        mesh.uv        = uvs;
        mesh.colors    = colors;
        mesh.triangles = tris.ToArray();
        mesh.RecalculateBounds();

        if (existing == null) AssetDatabase.CreateAsset(mesh, path);
        else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    private static Mesh CreateOrUpdateArcMesh(float innerRadius, float outerRadius, float arcDeg, int subdivisions)
    {
        string path = MeshDir + "/RingArcSegmentMesh.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        var mesh = existing != null ? existing : new Mesh();
        mesh.Clear();
        mesh.name = "RingArcSegmentMesh";

        float halfRad = arcDeg * 0.5f * Mathf.Deg2Rad;
        int vertCount = (subdivisions + 1) * 2;
        var verts = new Vector3[vertCount];
        var norms = new Vector3[vertCount];
        var uvs   = new Vector2[vertCount];
        var tris  = new int[subdivisions * 6];

        for (int i = 0; i <= subdivisions; i++)
        {
            float t = (float)i / subdivisions;
            float angle = Mathf.Lerp(-halfRad, halfRad, t);
            float sin = Mathf.Sin(angle);
            float cos = Mathf.Cos(angle);

            int v0 = i * 2;
            int v1 = v0 + 1;

            verts[v0] = new Vector3(sin * innerRadius, 0f, cos * innerRadius);
            verts[v1] = new Vector3(sin * outerRadius, 0f, cos * outerRadius);
            norms[v0] = Vector3.up;
            norms[v1] = Vector3.up;
            uvs[v0]   = new Vector2(t, 0f);
            uvs[v1]   = new Vector2(t, 1f);
        }

        for (int i = 0; i < subdivisions; i++)
        {
            int v0 = i * 2;
            int v1 = v0 + 1;
            int v2 = v0 + 2;
            int v3 = v0 + 3;

            int ti = i * 6;
            tris[ti + 0] = v0; tris[ti + 1] = v1; tris[ti + 2] = v2;
            tris[ti + 3] = v2; tris[ti + 4] = v1; tris[ti + 5] = v3;
        }

        mesh.vertices  = verts;
        mesh.normals   = norms;
        mesh.uv        = uvs;
        mesh.triangles = tris;
        mesh.RecalculateBounds();

        if (existing == null) AssetDatabase.CreateAsset(mesh, path);
        else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    // ── Materials ──────────────────────────────────────────────────────────────

    private static Material CreateOrUpdateBeamMaterial()
    {
        string path = MatDir + "/MAT_SelectionBeam.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                  ?? Shader.Find("Universal Render Pipeline/Unlit");

        if (mat == null)
        {
            mat = new Material(shader);
            mat.name = "MAT_SelectionBeam";
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
        }

        // Transparent Additive with Vertex Color alpha gradient
        mat.SetFloat("_Surface",   1f);  // Transparent
        mat.SetFloat("_Blend",     2f);  // Additive
        mat.SetFloat("_SrcBlend",  (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend",  (float)UnityEngine.Rendering.BlendMode.One);
        mat.SetFloat("_ZWrite",    0f);
        mat.SetFloat("_Cull",      0f);  // Double-sided (Cull Off)
        mat.SetFloat("_ColorMode", 0f);  // Multiply vertex color with _BaseColor
        mat.renderQueue = 3000;

        mat.SetColor("_BaseColor", new Color(0.15f, 0.88f, 1.0f, 0.22f));
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.EnableKeyword("_BLENDMODE_ADD");
        EditorUtility.SetDirty(mat);

        return mat;
    }

    private static Material CreateOrUpdateRingMaterial()
    {
        string path = MatDir + "/MAT_RingSegment.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        var shader = Shader.Find("Universal Render Pipeline/Lit")
                  ?? Shader.Find("Standard");

        if (mat == null)
        {
            mat = new Material(shader);
            mat.name = "MAT_RingSegment";
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
        }

        mat.SetColor("_BaseColor",     new Color(0.20f, 0.90f, 1.00f, 1f));
        mat.SetColor("_EmissionColor", new Color(0.25f, 3.80f, 5.50f, 1f));
        mat.EnableKeyword("_EMISSION");
        mat.SetFloat("_Metallic",   0.0f);
        mat.SetFloat("_Smoothness", 0.9f);
        EditorUtility.SetDirty(mat);

        return mat;
    }

    // ── Utilities ──────────────────────────────────────────────────────────────

    private static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder(MatDir))
            AssetDatabase.CreateFolder("Assets/Environment", "Materials");
        if (!AssetDatabase.IsValidFolder(MeshDir))
            AssetDatabase.CreateFolder("Assets/Environment", "Meshes");
        if (!AssetDatabase.IsValidFolder(PrefabDir))
            AssetDatabase.CreateFolder("Assets", "Prefabs");
    }
}
