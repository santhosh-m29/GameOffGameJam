using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class ArenaBuilder
{
    private const string RootDir = "Assets/Environment";
    private const string TexDir = RootDir + "/Textures";
    private const string MatDir = RootDir + "/Materials";
    private const string MeshDir = RootDir + "/Meshes";
    private const string PrefabDir = RootDir + "/Prefabs";

    public static string BuildAll()
    {
        EnsureFolders();

        // 1. Generate textures
        GenerateFloorTextures();
        GenerateWallTextures();
        GenerateMistTexture();
        GenerateSkyboxTextures();
        AssetDatabase.Refresh();
        ConfigureTextureImports();

        // 2. Create materials
        var mats = CreateMaterials();

        // 3. Create custom meshes
        var floorMesh = CreatePentagonFloorMesh();
        var wallMesh = CreateBeveledWallMesh(12.30f, 3.85f, 1.0f);
        var bastionMesh = CreateCornerBastionMesh(1.65f, 4.25f);
        var ringMesh = CreateRingMesh(0.48f, 0.68f, 48);
        var monolithMesh = CreateMonolithMesh();

        // 4. Create prefabs
        var floorPrefab = CreateFloorPrefab(floorMesh, mats.floor);
        var wallPrefab = CreateWallPrefab(wallMesh, mats.wall, mats.trim, mats.amber);
        var bastionPrefab = CreateBastionPrefab(bastionMesh, mats.wall, mats.trim, mats.amber);
        var ringPrefab = CreatePillarRingPrefab(ringMesh, mats.cyan);
        var monolithPrefab = CreateMonolithPrefab(monolithMesh, mats.distant);

        // 5. Assemble open scene
        AssembleScene(floorPrefab, wallPrefab, bastionPrefab, ringPrefab, monolithPrefab, mats);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        return "Arena environment built successfully!";
    }

    private static void EnsureFolders()
    {
        string[] folders = { RootDir, TexDir, MatDir, MeshDir, PrefabDir };
        foreach (var f in folders)
        {
            if (!AssetDatabase.IsValidFolder(f))
            {
                var parent = Path.GetDirectoryName(f).Replace("\\", "/");
                var name = Path.GetFileName(f);
                AssetDatabase.CreateFolder(parent, name);
            }
        }
    }

    // ==================== TEXTURE GENERATION ====================

    private static void GenerateFloorTextures()
    {
        int size = 1024;
        float[,] height = new float[size, size];
        Color[] albedo = new Color[size * size];
        Color[] metallic = new Color[size * size];

        Color baseDark = new Color(0.11f, 0.125f, 0.16f, 1f);
        Color panelAlt = new Color(0.135f, 0.15f, 0.19f, 1f);
        Color seamCol = new Color(0.055f, 0.06f, 0.08f, 1f);
        Color ringCol = new Color(0.16f, 0.18f, 0.23f, 1f);
        Color accentGold = new Color(0.45f, 0.30f, 0.14f, 1f);

        for (int y = 0; y < size; y++)
        {
            float v = (y + 0.5f) / size;
            float dy = v - 0.5f;
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size;
                float dx = u - 0.5f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float angle = Mathf.Atan2(dy, dx);

                // Subtle procedural noise
                float n = Mathf.PerlinNoise(u * 28f, v * 28f) * 0.06f + Mathf.PerlinNoise(u * 90f, v * 90f) * 0.03f;

                // Grid panels (8x8)
                float gx = Mathf.Abs(((u * 8f) % 1f) - 0.5f);
                float gy = Mathf.Abs(((v * 8f) % 1f) - 0.5f);
                bool isSeam = gx > 0.486f || gy > 0.486f;

                // Secondary diagonal/chamfered panel lines
                int cellX = Mathf.FloorToInt(u * 8f);
                int cellY = Mathf.FloorToInt(v * 8f);
                bool alt = ((cellX + cellY) % 2) == 0;

                float h = 0.65f + n * 0.4f;
                Color c = alt ? baseDark : panelAlt;
                c += new Color(n, n, n, 0f) * 0.35f;
                float met = 0.72f;
                float smooth = 0.42f;

                if (isSeam)
                {
                    h = 0.25f;
                    c = seamCol;
                    met = 0.45f;
                    smooth = 0.22f;
                }

                // Rivets near panel corners
                if (gx > 0.43f && gx < 0.46f && gy > 0.43f && gy < 0.46f)
                {
                    h = 0.85f;
                    c = ringCol;
                    smooth = 0.6f;
                }

                // Central circular geometric engravings (matches concept art)
                // Outer engraved circle (r ~ 0.31), inner circle (r ~ 0.22), center diamond
                bool outerRing = Mathf.Abs(r - 0.315f) < 0.0045f;
                bool midRing = Mathf.Abs(r - 0.285f) < 0.0025f;
                bool innerRing = Mathf.Abs(r - 0.19f) < 0.003f;

                if (outerRing || midRing || innerRing)
                {
                    h = 0.3f;
                    c = Color.Lerp(seamCol, ringCol, 0.35f);
                    smooth = 0.55f;
                }

                // 5 radial engraved spokes & cardinal triangle markers
                float spokeAngle = Mathf.Repeat(angle + Mathf.PI, Mathf.PI * 2f / 5f) - Mathf.PI / 5f;
                if (r > 0.19f && r < 0.315f && Mathf.Abs(spokeAngle) * r < 0.0035f)
                {
                    h = 0.35f;
                    c = seamCol;
                }

                // Subtle warm-bronze tick accents on outer ring
                if (Mathf.Abs(r - 0.332f) < 0.006f && Mathf.Abs(spokeAngle) < 0.025f)
                {
                    h = 0.75f;
                    c = accentGold;
                    met = 0.85f;
                    smooth = 0.65f;
                }

                // Center diamond motif
                float manhattan = Mathf.Abs(dx) + Mathf.Abs(dy);
                if (manhattan < 0.075f && manhattan > 0.068f)
                {
                    h = 0.32f;
                    c = seamCol;
                }
                else if (manhattan < 0.068f)
                {
                    c = Color.Lerp(baseDark, panelAlt, 0.6f);
                }

                int idx = y * size + x;
                height[x, y] = h;
                albedo[idx] = c;
                metallic[idx] = new Color(met, met, met, smooth);
            }
        }

        SaveTexture(size, albedo, TexDir + "/TEX_Floor_Albedo.png");
        SaveTexture(size, metallic, TexDir + "/TEX_Floor_Metallic.png");
        SaveNormalFromHeight(size, height, 2.5f, TexDir + "/TEX_Floor_Normal.png");
    }

    private static void GenerateWallTextures()
    {
        int size = 512;
        float[,] height = new float[size, size];
        Color[] albedo = new Color[size * size];

        Color baseMetal = new Color(0.14f, 0.16f, 0.20f, 1f);
        Color darkSeam = new Color(0.06f, 0.07f, 0.09f, 1f);

        for (int y = 0; y < size; y++)
        {
            float v = (y + 0.5f) / size;
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size;
                float n = Mathf.PerlinNoise(u * 24f, v * 12f) * 0.05f;
                bool seamX = Mathf.Abs(((u * 4f) % 1f) - 0.5f) > 0.485f;
                bool seamY = Mathf.Abs(((v * 2f) % 1f) - 0.5f) > 0.482f;

                float h = (seamX || seamY) ? 0.25f : 0.65f + n;
                Color c = (seamX || seamY) ? darkSeam : baseMetal + new Color(n, n, n, 0f) * 0.4f;

                height[x, y] = h;
                albedo[y * size + x] = c;
            }
        }

        SaveTexture(size, albedo, TexDir + "/TEX_Wall_Albedo.png");
        SaveNormalFromHeight(size, height, 2.2f, TexDir + "/TEX_Wall_Normal.png");
    }

    private static void GenerateMistTexture()
    {
        int size = 256;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            float dy = (y + 0.5f) / size - 0.5f;
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size - 0.5f;
                float r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
                float falloff = Mathf.Clamp01(1f - r);
                falloff = falloff * falloff;
                float cloud = Mathf.PerlinNoise(x * 0.03f + 5.2f, y * 0.03f + 1.7f);
                float alpha = falloff * Mathf.Lerp(0.35f, 1f, cloud) * 0.45f;
                pixels[y * size + x] = new Color(0.16f, 0.20f, 0.35f, alpha);
            }
        }
        SaveTexture(size, pixels, TexDir + "/TEX_Mist.png");
    }

    private static void GenerateSkyboxTextures()
    {
        int size = 512;
        string[] faces = { "Front", "Back", "Left", "Right", "Up", "Down" };
        Vector3[] forwards = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right, Vector3.up, Vector3.down };
        Vector3[] ups = { Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.back, Vector3.forward };
        Vector3[] rights = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back, Vector3.right, Vector3.right };

        Color zenith = new Color(0.035f, 0.045f, 0.11f, 1f);
        Color horizon = new Color(0.10f, 0.115f, 0.24f, 1f);
        Color nadir = new Color(0.04f, 0.05f, 0.12f, 1f);
        Color nebula = new Color(0.18f, 0.14f, 0.34f, 1f);

        System.Random rng = new System.Random(42);
        var starDirs = new List<Vector3>();
        for (int i = 0; i < 350; i++)
        {
            float theta = (float)(rng.NextDouble() * Math.PI * 2.0);
            float z = (float)(rng.NextDouble() * 1.4 - 0.2);
            float rad = Mathf.Sqrt(Mathf.Max(0f, 1f - z * z));
            starDirs.Add(new Vector3(rad * Mathf.Cos(theta), z, rad * Mathf.Sin(theta)).normalized);
        }

        for (int f = 0; f < 6; f++)
        {
            Color[] cols = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = ((y + 0.5f) / size) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float u = ((x + 0.5f) / size) * 2f - 1f;
                    Vector3 dir = (forwards[f] + rights[f] * u + ups[f] * v).normalized;

                    float elev = dir.y;
                    Color sky = elev >= 0f
                        ? Color.Lerp(horizon, zenith, Mathf.Pow(elev, 0.65f))
                        : Color.Lerp(horizon, nadir, Mathf.Pow(-elev, 0.5f));

                    // Subtle nebula band
                    float neb = Mathf.PerlinNoise(dir.x * 2.5f + 10f, dir.z * 2.5f + dir.y * 1.5f + 4f);
                    sky = Color.Lerp(sky, nebula, Mathf.SmoothStep(0.45f, 0.85f, neb) * 0.32f);

                    cols[y * size + x] = sky;
                }
            }

            // Stamp subtle stars on upper faces
            if (f != 5)
            {
                foreach (var sd in starDirs)
                {
                    float denom = Vector3.Dot(sd, forwards[f]);
                    if (denom <= 0.1f) continue;
                    float u = Vector3.Dot(sd, rights[f]) / denom;
                    float v = Vector3.Dot(sd, ups[f]) / denom;
                    if (Mathf.Abs(u) <= 1f && Mathf.Abs(v) <= 1f)
                    {
                        int px = Mathf.Clamp((int)((u * 0.5f + 0.5f) * size), 0, size - 1);
                        int py = Mathf.Clamp((int)((v * 0.5f + 0.5f) * size), 0, size - 1);
                        cols[py * size + px] += new Color(0.35f, 0.40f, 0.60f, 0f);
                    }
                }
            }

            SaveTexture(size, cols, $"{TexDir}/TEX_Skybox_{faces[f]}.png");
        }
    }

    private static void SaveTexture(int size, Color[] pixels, string path)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.SetPixels(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
    }

    private static void SaveNormalFromHeight(int size, float[,] h, float strength, string path)
    {
        Color[] cols = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            int ym = (y - 1 + size) % size;
            int yp = (y + 1) % size;
            for (int x = 0; x < size; x++)
            {
                int xm = (x - 1 + size) % size;
                int xp = (x + 1) % size;
                float dx = (h[xp, y] - h[xm, y]) * strength;
                float dy = (h[x, yp] - h[x, ym]) * strength;
                Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                cols[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
        }
        SaveTexture(size, cols, path);
    }

    private static void ConfigureTextureImports()
    {
        SetNormalImport(TexDir + "/TEX_Floor_Normal.png");
        SetNormalImport(TexDir + "/TEX_Wall_Normal.png");

        string[] faces = { "Front", "Back", "Left", "Right", "Up", "Down" };
        foreach (var f in faces)
        {
            var imp = AssetImporter.GetAtPath($"{TexDir}/TEX_Skybox_{f}.png") as TextureImporter;
            if (imp != null)
            {
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.mipmapEnabled = false;
                imp.SaveAndReimport();
            }
        }
    }

    private static void SetNormalImport(string path)
    {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp != null)
        {
            imp.textureType = TextureImporterType.NormalMap;
            imp.SaveAndReimport();
        }
    }

    // ==================== MATERIALS ====================

    private struct MaterialSet
    {
        public Material floor, wall, trim, amber, cyan, pillarCyan, distant, moon, mist, skybox;
    }

    private static MaterialSet CreateMaterials()
    {
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
        Shader skyShader = Shader.Find("Skybox/6 Sided");

        var m = new MaterialSet();

        // Floor
        m.floor = CreateOrUpdateMat(MatDir + "/MAT_ArenaFloor.mat", urpLit);
        m.floor.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/TEX_Floor_Albedo.png"));
        m.floor.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/TEX_Floor_Normal.png"));
        m.floor.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/TEX_Floor_Metallic.png"));
        m.floor.EnableKeyword("_NORMALMAP");
        m.floor.EnableKeyword("_METALLICSPECGLOSSMAP");
        m.floor.SetFloat("_BumpScale", 1.1f);
        m.floor.SetFloat("_Smoothness", 0.58f);

        // Wall Armor
        m.wall = CreateOrUpdateMat(MatDir + "/MAT_ArenaWall.mat", urpLit);
        m.wall.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/TEX_Wall_Albedo.png"));
        m.wall.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/TEX_Wall_Normal.png"));
        m.wall.EnableKeyword("_NORMALMAP");
        m.wall.SetFloat("_Metallic", 0.78f);
        m.wall.SetFloat("_Smoothness", 0.48f);

        // Dark Structural Trim / Vents
        m.trim = CreateOrUpdateMat(MatDir + "/MAT_ArenaWallTrim.mat", urpLit);
        m.trim.SetColor("_BaseColor", new Color(0.065f, 0.075f, 0.095f, 1f));
        m.trim.SetFloat("_Metallic", 0.85f);
        m.trim.SetFloat("_Smoothness", 0.30f);

        // Amber Emissive
        m.amber = CreateOrUpdateMat(MatDir + "/MAT_AmberEmissive.mat", urpLit);
        m.amber.SetColor("_BaseColor", new Color(1.0f, 0.55f, 0.12f, 1f));
        m.amber.EnableKeyword("_EMISSION");
        m.amber.SetColor("_EmissionColor", new Color(3.6f, 1.45f, 0.22f, 1f));

        // Cyan Emissive
        m.cyan = CreateOrUpdateMat(MatDir + "/MAT_CyanEmissive.mat", urpLit);
        m.cyan.SetColor("_BaseColor", new Color(0.15f, 0.85f, 1.0f, 1f));
        m.cyan.EnableKeyword("_EMISSION");
        m.cyan.SetColor("_EmissionColor", new Color(0.15f, 2.5f, 3.8f, 1f));

        // Pillar Cyan Material (preserving existing Voxel URP textures)
        var origPillarMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Mahfouz Games/Voxel - Pillar Set/Materials/Voxel URP.mat");
        m.pillarCyan = CreateOrUpdateMat(MatDir + "/MAT_Pillar_Cyan.mat", origPillarMat != null ? origPillarMat.shader : urpLit);
        if (origPillarMat != null) m.pillarCyan.CopyPropertiesFromMaterial(origPillarMat);
        m.pillarCyan.EnableKeyword("_EMISSION");
        m.pillarCyan.SetColor("_EmissionColor", new Color(0.10f, 2.2f, 3.4f, 1f));

        // Distant Structures
        m.distant = CreateOrUpdateMat(MatDir + "/MAT_DistantStructure.mat", urpLit);
        m.distant.SetColor("_BaseColor", new Color(0.055f, 0.068f, 0.12f, 1f));
        m.distant.SetFloat("_Metallic", 0.5f);
        m.distant.SetFloat("_Smoothness", 0.22f);

        // Moon
        m.moon = CreateOrUpdateMat(MatDir + "/MAT_Moon.mat", urpLit);
        m.moon.SetColor("_BaseColor", new Color(0.55f, 0.72f, 0.92f, 1f));
        m.moon.EnableKeyword("_EMISSION");
        m.moon.SetColor("_EmissionColor", new Color(0.45f, 0.68f, 0.95f, 1f));
        m.moon.SetFloat("_Smoothness", 0.1f);

        // Mist Plane
        m.mist = CreateOrUpdateMat(MatDir + "/MAT_MistPlane.mat", urpUnlit);
        m.mist.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/TEX_Mist.png"));
        m.mist.SetColor("_BaseColor", new Color(0.55f, 0.65f, 0.95f, 0.72f));
        m.mist.SetFloat("_Surface", 1f); // Transparent
        m.mist.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        m.mist.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        m.mist.SetInt("_ZWrite", 0);
        m.mist.renderQueue = 3000;
        m.mist.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

        // Skybox
        m.skybox = CreateOrUpdateMat(MatDir + "/MAT_SciFiSkybox.mat", skyShader);
        m.skybox.SetTexture("_FrontTex", AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/TEX_Skybox_Front.png"));
        m.skybox.SetTexture("_BackTex", AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/TEX_Skybox_Back.png"));
        m.skybox.SetTexture("_LeftTex", AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/TEX_Skybox_Left.png"));
        m.skybox.SetTexture("_RightTex", AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/TEX_Skybox_Right.png"));
        m.skybox.SetTexture("_UpTex", AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/TEX_Skybox_Up.png"));
        m.skybox.SetTexture("_DownTex", AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/TEX_Skybox_Down.png"));

        EditorUtility.SetDirty(m.floor);
        EditorUtility.SetDirty(m.wall);
        EditorUtility.SetDirty(m.trim);
        EditorUtility.SetDirty(m.amber);
        EditorUtility.SetDirty(m.cyan);
        EditorUtility.SetDirty(m.pillarCyan);
        EditorUtility.SetDirty(m.distant);
        EditorUtility.SetDirty(m.moon);
        EditorUtility.SetDirty(m.mist);
        EditorUtility.SetDirty(m.skybox);

        return m;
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
        return mat;
    }

    // ==================== PROCEDURAL MESHES ====================

    private static Mesh SaveMesh(Mesh mesh, string path)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            EditorUtility.CopySerialized(mesh, existing);
            UnityEngine.Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    private static Mesh CreatePentagonFloorMesh()
    {
        // Regular pentagon centered at (0,0), apothem = 8.05 (so outer edge is under wall center),
        // corner radius = 8.05 / cos(36 deg) = 9.950
        float cornerR = 8.35f / Mathf.Cos(36f * Mathf.Deg2Rad);
        float skirtR = 9.0f / Mathf.Cos(36f * Mathf.Deg2Rad);
        float depth = -2.2f;

        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        // Top face: center + 5 corners (angle 36, 108, 180, 252, 324 deg so flat edge is at +Z)
        verts.Add(new Vector3(0, 0, 0));
        uvs.Add(new Vector2(0.5f, 0.5f));
        for (int i = 0; i < 5; i++)
        {
            float rad = (36f + i * 72f) * Mathf.Deg2Rad;
            float x = Mathf.Sin(rad) * cornerR;
            float z = Mathf.Cos(rad) * cornerR;
            verts.Add(new Vector3(x, 0, z));
            uvs.Add(new Vector2(0.5f + x / 19f, 0.5f + z / 19f));
        }
        for (int i = 0; i < 5; i++)
        {
            tris.Add(0);
            tris.Add(1 + i);
            tris.Add(1 + (i + 1) % 5);
        }

        // Beveled outer skirt underneath so the platform looks thick from angled camera
        for (int i = 0; i < 5; i++)
        {
            int next = (i + 1) % 5;
            float radA = (36f + i * 72f) * Mathf.Deg2Rad;
            float radB = (36f + next * 72f) * Mathf.Deg2Rad;

            Vector3 tA = new Vector3(Mathf.Sin(radA) * cornerR, 0, Mathf.Cos(radA) * cornerR);
            Vector3 tB = new Vector3(Mathf.Sin(radB) * cornerR, 0, Mathf.Cos(radB) * cornerR);
            Vector3 bA = new Vector3(Mathf.Sin(radA) * skirtR, depth, Mathf.Cos(radA) * skirtR);
            Vector3 bB = new Vector3(Mathf.Sin(radB) * skirtR, depth, Mathf.Cos(radB) * skirtR);

            int bIdx = verts.Count;
            verts.Add(tA); uvs.Add(new Vector2(0, 1));
            verts.Add(tB); uvs.Add(new Vector2(1, 1));
            verts.Add(bB); uvs.Add(new Vector2(1, 0));
            verts.Add(bA); uvs.Add(new Vector2(0, 0));

            tris.Add(bIdx); tris.Add(bIdx + 2); tris.Add(bIdx + 1);
            tris.Add(bIdx); tris.Add(bIdx + 3); tris.Add(bIdx + 2);
        }

        var mesh = new Mesh { name = "MESH_ArenaFloor" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return SaveMesh(mesh, MeshDir + "/MESH_ArenaFloor.asset");
    }

    private static Mesh CreateBeveledWallMesh(float width, float height, float depth)
    {
        // Extrude a beveled cross-section along X (-width/2 .. +width/2)
        float hw = width * 0.5f;
        float hh = height * 0.5f;
        float hd = depth * 0.5f;
        float bev = 0.22f;

        Vector2[] profile = new Vector2[]
        {
            new Vector2(-hd - 0.08f, -hh),
            new Vector2( hd + 0.08f, -hh),
            new Vector2( hd + 0.08f,  hh - bev * 1.6f),
            new Vector2( hd - bev,    hh),
            new Vector2(-hd + bev,    hh),
            new Vector2(-hd - 0.08f,  hh - bev * 1.6f),
        };

        return ExtrudeProfileX("MESH_WallSegment", profile, -hw, hw, MeshDir + "/MESH_WallSegment.asset");
    }

    private static Mesh CreateCornerBastionMesh(float radius, float height)
    {
        // Octagonal beveled column centered at y=0 (from -height/2 to +height/2)
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        float hh = height * 0.5f;
        float topR = radius * 0.82f;
        int sides = 8;

        // Sides
        for (int i = 0; i < sides; i++)
        {
            float a0 = (i + 0.5f) * Mathf.PI * 2f / sides;
            float a1 = (i + 1.5f) * Mathf.PI * 2f / sides;

            Vector3 b0 = new Vector3(Mathf.Cos(a0) * radius, -hh, Mathf.Sin(a0) * radius);
            Vector3 b1 = new Vector3(Mathf.Cos(a1) * radius, -hh, Mathf.Sin(a1) * radius);
            Vector3 m0 = new Vector3(Mathf.Cos(a0) * radius, hh - 0.35f, Mathf.Sin(a0) * radius);
            Vector3 m1 = new Vector3(Mathf.Cos(a1) * radius, hh - 0.35f, Mathf.Sin(a1) * radius);
            Vector3 t0 = new Vector3(Mathf.Cos(a0) * topR, hh, Mathf.Sin(a0) * topR);
            Vector3 t1 = new Vector3(Mathf.Cos(a1) * topR, hh, Mathf.Sin(a1) * topR);

            AddQuad(verts, uvs, tris, b0, m0, m1, b1);
            AddQuad(verts, uvs, tris, m0, t0, t1, m1);
        }

        // Top cap
        int cIdx = verts.Count;
        verts.Add(new Vector3(0, hh, 0));
        uvs.Add(new Vector2(0.5f, 0.5f));
        for (int i = 0; i < sides; i++)
        {
            float a = (i + 0.5f) * Mathf.PI * 2f / sides;
            verts.Add(new Vector3(Mathf.Cos(a) * topR, hh, Mathf.Sin(a) * topR));
            uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
        }
        for (int i = 0; i < sides; i++)
        {
            tris.Add(cIdx);
            tris.Add(cIdx + 1 + (i + 1) % sides);
            tris.Add(cIdx + 1 + i);
        }

        var mesh = new Mesh { name = "MESH_CornerBastion" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return SaveMesh(mesh, MeshDir + "/MESH_CornerBastion.asset");
    }

    private static Mesh CreateRingMesh(float innerR, float outerR, int segs)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        for (int i = 0; i <= segs; i++)
        {
            float t = (float)i / segs;
            float a = t * Mathf.PI * 2f;
            float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
            verts.Add(new Vector3(cos * innerR, 0, sin * innerR));
            uvs.Add(new Vector2(t, 0));
            verts.Add(new Vector3(cos * outerR, 0, sin * outerR));
            uvs.Add(new Vector2(t, 1));
        }
        for (int i = 0; i < segs; i++)
        {
            int idx = i * 2;
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 3);
            tris.Add(idx); tris.Add(idx + 3); tris.Add(idx + 2);
        }

        var mesh = new Mesh { name = "MESH_PillarRing" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return SaveMesh(mesh, MeshDir + "/MESH_PillarRing.asset");
    }

    private static Mesh CreateMonolithMesh()
    {
        // Stepped sci-fi tower monolith
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        AddBox(verts, uvs, tris, new Vector3(0, 0, 0), new Vector3(4.5f, 16f, 4.5f));
        AddBox(verts, uvs, tris, new Vector3(0, 9.5f, 0), new Vector3(3.4f, 4f, 3.4f));
        AddBox(verts, uvs, tris, new Vector3(0, -6.5f, 0), new Vector3(5.6f, 3.5f, 5.6f));

        var mesh = new Mesh { name = "MESH_DistantMonolith" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return SaveMesh(mesh, MeshDir + "/MESH_DistantMonolith.asset");
    }

    private static Mesh ExtrudeProfileX(string name, Vector2[] prof, float xMin, float xMax, string path)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        int n = prof.Length;
        for (int i = 0; i < n; i++)
        {
            Vector2 p0 = prof[i];
            Vector2 p1 = prof[(i + 1) % n];
            Vector3 a = new Vector3(xMin, p0.y, p0.x);
            Vector3 b = new Vector3(xMax, p0.y, p0.x);
            Vector3 c = new Vector3(xMax, p1.y, p1.x);
            Vector3 d = new Vector3(xMin, p1.y, p1.x);
            AddQuad(verts, uvs, tris, a, b, c, d);
        }

        // End caps
        for (int i = 1; i < n - 1; i++)
        {
            int idx = verts.Count;
            verts.Add(new Vector3(xMin, prof[0].y, prof[0].x)); uvs.Add(Vector2.zero);
            verts.Add(new Vector3(xMin, prof[i].y, prof[i].x)); uvs.Add(Vector2.right);
            verts.Add(new Vector3(xMin, prof[i + 1].y, prof[i + 1].x)); uvs.Add(Vector2.one);
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);

            int idx2 = verts.Count;
            verts.Add(new Vector3(xMax, prof[0].y, prof[0].x)); uvs.Add(Vector2.zero);
            verts.Add(new Vector3(xMax, prof[i + 1].y, prof[i + 1].x)); uvs.Add(Vector2.one);
            verts.Add(new Vector3(xMax, prof[i].y, prof[i].x)); uvs.Add(Vector2.right);
            tris.Add(idx2); tris.Add(idx2 + 1); tris.Add(idx2 + 2);
        }

        var mesh = new Mesh { name = name };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return SaveMesh(mesh, path);
    }

    private static void AddQuad(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        int i = verts.Count;
        verts.Add(a); uvs.Add(new Vector2(0, 0));
        verts.Add(b); uvs.Add(new Vector2(1, 0));
        verts.Add(c); uvs.Add(new Vector2(1, 1));
        verts.Add(d); uvs.Add(new Vector2(0, 1));
        tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
        tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
    }

    private static void AddBox(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3 c, Vector3 s)
    {
        Vector3 h = s * 0.5f;
        Vector3[] p = {
            c + new Vector3(-h.x,-h.y,-h.z), c + new Vector3(h.x,-h.y,-h.z),
            c + new Vector3(h.x, h.y,-h.z), c + new Vector3(-h.x,h.y,-h.z),
            c + new Vector3(-h.x,-h.y, h.z), c + new Vector3(h.x,-h.y, h.z),
            c + new Vector3(h.x, h.y, h.z), c + new Vector3(-h.x,h.y, h.z),
        };
        AddQuad(verts, uvs, tris, p[0], p[3], p[2], p[1]);
        AddQuad(verts, uvs, tris, p[5], p[6], p[7], p[4]);
        AddQuad(verts, uvs, tris, p[4], p[7], p[3], p[0]);
        AddQuad(verts, uvs, tris, p[1], p[2], p[6], p[5]);
        AddQuad(verts, uvs, tris, p[3], p[7], p[6], p[2]);
        AddQuad(verts, uvs, tris, p[4], p[0], p[1], p[5]);
    }

    // ==================== PREFABS ====================

    private static GameObject SavePrefab(GameObject root, string path)
    {
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        UnityEngine.Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject CreateFloorPrefab(Mesh floorMesh, Material floorMat)
    {
        var go = new GameObject("PF_ArenaFloor");
        go.AddComponent<MeshFilter>().sharedMesh = floorMesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = floorMat;
        var mc = go.AddComponent<MeshCollider>();
        mc.sharedMesh = floorMesh;
        return SavePrefab(go, PrefabDir + "/PF_ArenaFloor.prefab");
    }

    private static GameObject CreateWallPrefab(Mesh wallMesh, Material wallMat, Material trimMat, Material amberMat)
    {
        var root = new GameObject("PF_ArenaWallSegment");
        root.AddComponent<MeshFilter>().sharedMesh = wallMesh;
        root.AddComponent<MeshRenderer>().sharedMaterial = wallMat;

        // Exact gameplay boundary collider matching original 12.30 x 3.85 x 1.0
        var col = root.AddComponent<BoxCollider>();
        col.size = new Vector3(12.30f, 3.85f, 1.0f);

        // Inner amber light strip (facing -Z, toward arena center)
        CreateBoxChild(root.transform, "AmberStrip_Inner", new Vector3(0, 1.15f, -0.56f), new Vector3(4.6f, 0.22f, 0.08f), amberMat);
        // Inner dark housing frame around strip
        CreateBoxChild(root.transform, "StripHousing_Inner", new Vector3(0, 1.15f, -0.52f), new Vector3(5.0f, 0.34f, 0.08f), trimMat);

        // Outer amber light strip (facing +Z, visible on near wall from top-down camera)
        CreateBoxChild(root.transform, "AmberStrip_Outer", new Vector3(0, 1.15f, 0.56f), new Vector3(4.6f, 0.22f, 0.08f), amberMat);
        CreateBoxChild(root.transform, "StripHousing_Outer", new Vector3(0, 1.15f, 0.52f), new Vector3(5.0f, 0.34f, 0.08f), trimMat);

        // Inner floor-edge amber accent strip
        CreateBoxChild(root.transform, "FloorTrim_Amber", new Vector3(0, 0.04f, -0.78f), new Vector3(9.4f, 0.06f, 0.28f), amberMat);

        // Structural buttress ribs (4 along the wall)
        float[] ribX = { -4.4f, -2.5f, 2.5f, 4.4f };
        foreach (float x in ribX)
        {
            CreateBoxChild(root.transform, "SupportRib", new Vector3(x, 0.05f, 0f), new Vector3(0.42f, 3.65f, 1.24f), trimMat);
        }

        // Slotted vents on lower exterior & interior plinth
        for (int i = -3; i <= 3; i++)
        {
            if (Mathf.Abs(i) <= 1) continue;
            CreateBoxChild(root.transform, "VentSlat", new Vector3(i * 0.72f, 0.42f, -0.56f), new Vector3(0.48f, 0.14f, 0.08f), trimMat);
            CreateBoxChild(root.transform, "VentSlat_Ext", new Vector3(i * 0.72f, 0.42f, 0.56f), new Vector3(0.48f, 0.14f, 0.08f), trimMat);
        }

        // Warm amber bounce point light (non-shadow-casting for performance)
        var lightGo = new GameObject("AmberWallLight");
        lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = new Vector3(0, 1.3f, -1.6f);
        var lt = lightGo.AddComponent<Light>();
        lt.type = LightType.Point;
        lt.color = new Color(1.0f, 0.52f, 0.14f);
        lt.intensity = 6.5f;
        lt.range = 7.5f;
        lt.shadows = LightShadows.None;

        return SavePrefab(root, PrefabDir + "/PF_ArenaWallSegment.prefab");
    }

    private static GameObject CreateBastionPrefab(Mesh bastionMesh, Material wallMat, Material trimMat, Material amberMat)
    {
        var root = new GameObject("PF_ArenaCornerBastion");
        root.AddComponent<MeshFilter>().sharedMesh = bastionMesh;
        root.AddComponent<MeshRenderer>().sharedMaterial = wallMat;

        // Vertical amber light strip facing inward (-Z in local space)
        CreateBoxChild(root.transform, "AmberStrip_Vert", new Vector3(0, 0.75f, -1.52f), new Vector3(0.24f, 1.35f, 0.12f), amberMat);
        CreateBoxChild(root.transform, "BastionCap", new Vector3(0, 2.08f, 0), new Vector3(1.9f, 0.16f, 1.9f), trimMat);

        var lightGo = new GameObject("AmberCornerLight");
        lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = new Vector3(0, 1.1f, -2.1f);
        var lt = lightGo.AddComponent<Light>();
        lt.type = LightType.Point;
        lt.color = new Color(1.0f, 0.48f, 0.12f);
        lt.intensity = 7.5f;
        lt.range = 8.0f;
        lt.shadows = LightShadows.None;

        return SavePrefab(root, PrefabDir + "/PF_ArenaCornerBastion.prefab");
    }

    private static GameObject CreatePillarRingPrefab(Mesh ringMesh, Material cyanMat)
    {
        var root = new GameObject("PF_PillarBaseRing");
        root.AddComponent<MeshFilter>().sharedMesh = ringMesh;
        root.AddComponent<MeshRenderer>().sharedMaterial = cyanMat;

        var lightGo = new GameObject("CyanPillarLight");
        lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = new Vector3(0, 1.65f, 0);
        var lt = lightGo.AddComponent<Light>();
        lt.type = LightType.Point;
        lt.color = new Color(0.15f, 0.85f, 1.0f);
        lt.intensity = 11.0f;
        lt.range = 6.5f;
        lt.shadows = LightShadows.None;

        return SavePrefab(root, PrefabDir + "/PF_PillarBaseRing.prefab");
    }

    private static GameObject CreateMonolithPrefab(Mesh monolithMesh, Material distantMat)
    {
        var root = new GameObject("PF_DistantMonolith");
        root.AddComponent<MeshFilter>().sharedMesh = monolithMesh;
        root.AddComponent<MeshRenderer>().sharedMaterial = distantMat;
        return SavePrefab(root, PrefabDir + "/PF_DistantMonolith.prefab");
    }

    private static void CreateBoxChild(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }

    // ==================== SCENE ASSEMBLY ====================

    private static void AssembleScene(
        GameObject floorPrefab,
        GameObject wallPrefab,
        GameObject bastionPrefab,
        GameObject ringPrefab,
        GameObject monolithPrefab,
        MaterialSet mats)
    {
        // Compute exact arena world center from existing Walls (including inactive if re-running)
        GameObject oldWalls = null;
        foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (root.name == "Walls") { oldWalls = root; break; }
        }
        Vector3 arenaCenter = new Vector3(-0.08f, 0f, -0.58f);
        var wallTransforms = new List<(Vector3 pos, Quaternion rot)>();

        if (oldWalls != null)
        {
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < oldWalls.transform.childCount; i++)
            {
                var c = oldWalls.transform.GetChild(i);
                sum += c.position;
                wallTransforms.Add((c.position, c.rotation));
            }
            if (oldWalls.transform.childCount > 0)
                arenaCenter = new Vector3(sum.x / oldWalls.transform.childCount, 0f, sum.z / oldWalls.transform.childCount);
        }

        // Remove previous Environment_Redesigned if re-running
        var prevEnv = GameObject.Find("Environment_Redesigned");
        if (prevEnv != null) UnityEngine.Object.DestroyImmediate(prevEnv);

        var envRoot = new GameObject("Environment_Redesigned");

        // 1. Floor: hide old Plane, instantiate PF_ArenaFloor at arenaCenter rotated by 200 deg
        var oldPlane = GameObject.Find("Plane");
        if (oldPlane != null) oldPlane.SetActive(false);

        var floorGo = (GameObject)PrefabUtility.InstantiatePrefab(floorPrefab, envRoot.transform);
        floorGo.name = "ArenaFloor";
        floorGo.transform.position = arenaCenter;
        floorGo.transform.rotation = Quaternion.Euler(0, 200f, 0);

        // 2. Walls: hide old Walls, instantiate 5 PF_ArenaWallSegment at exact positions & rotations
        if (oldWalls != null) oldWalls.SetActive(false);

        var wallsContainer = new GameObject("ArenaWalls");
        wallsContainer.transform.SetParent(envRoot.transform, false);

        for (int i = 0; i < wallTransforms.Count; i++)
        {
            var w = (GameObject)PrefabUtility.InstantiatePrefab(wallPrefab, wallsContainer.transform);
            w.name = $"ArenaWall_{i + 1}";
            w.transform.position = wallTransforms[i].pos;
            w.transform.rotation = wallTransforms[i].rot;
        }

        // 3. 5 Corner Bastions at the 5 vertices of the pentagon
        var bastionsContainer = new GameObject("ArenaCorners");
        bastionsContainer.transform.SetParent(envRoot.transform, false);
        float cornerRadius = 8.0f / Mathf.Cos(36f * Mathf.Deg2Rad); // ~9.888
        for (int i = 0; i < 5; i++)
        {
            float worldAngle = 200f + 36f + i * 72f;
            float rad = worldAngle * Mathf.Deg2Rad;
            Vector3 cPos = arenaCenter + new Vector3(Mathf.Sin(rad) * cornerRadius, 0.2f, Mathf.Cos(rad) * cornerRadius);
            var b = (GameObject)PrefabUtility.InstantiatePrefab(bastionPrefab, bastionsContainer.transform);
            b.name = $"ArenaCorner_{i + 1}";
            b.transform.position = cPos;
            b.transform.rotation = Quaternion.Euler(0, worldAngle, 0);
        }

        // 4. Existing Pillars: keep them untouched in hierarchy/transform, update material to cyan glow & add PF_PillarBaseRing
        var pillarsRoot = GameObject.Find("Pillars");
        var ringsContainer = new GameObject("PillarBaseRings");
        ringsContainer.transform.SetParent(envRoot.transform, false);

        if (pillarsRoot != null)
        {
            for (int i = 0; i < pillarsRoot.transform.childCount; i++)
            {
                var pillar = pillarsRoot.transform.GetChild(i);
                foreach (var mr in pillar.GetComponentsInChildren<MeshRenderer>())
                {
                    mr.sharedMaterial = mats.pillarCyan;
                }
                var ring = (GameObject)PrefabUtility.InstantiatePrefab(ringPrefab, ringsContainer.transform);
                ring.name = $"PillarRing_{i + 1}";
                ring.transform.position = new Vector3(pillar.position.x, 0.015f, pillar.position.z);
            }
        }

        // 5. Distant Floating Structures, Mist & Moon
        var bgContainer = new GameObject("DistantAtmosphere");
        bgContainer.transform.SetParent(envRoot.transform, false);

        (Vector3 pos, Vector3 scale, float rotY)[] monoliths = {
            (arenaCenter + new Vector3(-22f, -4f,  16f), new Vector3(1.1f, 1.4f, 1.1f), 15f),
            (arenaCenter + new Vector3(-26f, -9f,  -4f), new Vector3(0.9f, 1.0f, 0.9f), 42f),
            (arenaCenter + new Vector3( 23f, -3f,  18f), new Vector3(1.2f, 1.6f, 1.2f), -25f),
            (arenaCenter + new Vector3( 26f, -8f,  -2f), new Vector3(0.85f, 1.1f, 0.85f), 60f),
            (arenaCenter + new Vector3(-14f, -11f, 24f), new Vector3(0.8f, 0.9f, 0.8f), 10f),
            (arenaCenter + new Vector3( 15f, -12f, 26f), new Vector3(0.95f, 1.1f, 0.95f), -40f),
        };
        for (int i = 0; i < monoliths.Length; i++)
        {
            var mGo = (GameObject)PrefabUtility.InstantiatePrefab(monolithPrefab, bgContainer.transform);
            mGo.name = $"DistantMonolith_{i + 1}";
            mGo.transform.position = monoliths[i].pos;
            mGo.transform.localScale = monoliths[i].scale;
            mGo.transform.rotation = Quaternion.Euler(0, monoliths[i].rotY, 0);
        }

        // Moon in upper-right sky
        var moon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        moon.name = "Moon";
        UnityEngine.Object.DestroyImmediate(moon.GetComponent<Collider>());
        moon.transform.SetParent(bgContainer.transform, false);
        moon.transform.position = arenaCenter + new Vector3(17f, 2.5f, 36f);
        moon.transform.localScale = Vector3.one * 5.2f;
        moon.GetComponent<MeshRenderer>().sharedMaterial = mats.moon;

        // Atmospheric mist quads around/below platform
        Vector3[] mistOffsets = {
            new Vector3(-13f, -2.8f,  7f),
            new Vector3( 13f, -2.8f,  8f),
            new Vector3( -15f, -3.5f, -6f),
            new Vector3( 15f, -3.5f, -5f),
            new Vector3(  0f, -4.0f, 15f),
        };
        for (int i = 0; i < mistOffsets.Length; i++)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = $"MistLayer_{i + 1}";
            UnityEngine.Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(bgContainer.transform, false);
            quad.transform.position = arenaCenter + mistOffsets[i];
            quad.transform.rotation = Quaternion.Euler(65f, 0, i * 35f);
            quad.transform.localScale = new Vector3(26f, 26f, 1f);
            quad.GetComponent<MeshRenderer>().sharedMaterial = mats.mist;
        }

        // 6. Skybox, Fog, Ambient & Directional Light
        RenderSettings.skybox = mats.skybox;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.095f, 0.115f, 0.24f, 1f);
        RenderSettings.fogDensity = 0.011f;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.20f, 0.24f, 0.42f, 1f);
        RenderSettings.ambientEquatorColor = new Color(0.14f, 0.16f, 0.26f, 1f);
        RenderSettings.ambientGroundColor = new Color(0.06f, 0.07f, 0.12f, 1f);

        var dirLight = GameObject.Find("Directional Light");
        if (dirLight != null)
        {
            var lt = dirLight.GetComponent<Light>();
            lt.color = new Color(0.75f, 0.84f, 1.0f);
            lt.intensity = 1.45f;
            lt.shadows = LightShadows.Soft;
            dirLight.transform.rotation = Quaternion.Euler(46f, 325f, 0f);
        }

        // 7. Global Volume (URP Post-Processing)
        var vol = UnityEngine.Object.FindAnyObjectByType<Volume>();
        if (vol != null && vol.sharedProfile != null)
        {
            var profile = vol.sharedProfile;
            if (!profile.TryGet<Tonemapping>(out var tone)) tone = profile.Add<Tonemapping>(true);
            tone.mode.overrideState = true;
            tone.mode.value = TonemappingMode.ACES;

            if (!profile.TryGet<Bloom>(out var bloom)) bloom = profile.Add<Bloom>(true);
            bloom.threshold.overrideState = true; bloom.threshold.value = 0.90f;
            bloom.intensity.overrideState = true; bloom.intensity.value = 0.65f;
            bloom.scatter.overrideState = true; bloom.scatter.value = 0.72f;

            if (!profile.TryGet<Vignette>(out var vig)) vig = profile.Add<Vignette>(true);
            vig.intensity.overrideState = true; vig.intensity.value = 0.28f;
            vig.smoothness.overrideState = true; vig.smoothness.value = 0.45f;

            if (!profile.TryGet<ColorAdjustments>(out var ca)) ca = profile.Add<ColorAdjustments>(true);
            ca.contrast.overrideState = true; ca.contrast.value = 12f;
            ca.postExposure.overrideState = true; ca.postExposure.value = 0.15f;

            EditorUtility.SetDirty(profile);
        }

        // 8. Camera: Fixed top-down perspective with slight angle, clear visibility of entire arena
        var cam = Camera.main;
        if (cam != null)
        {
            cam.transform.position = arenaCenter + new Vector3(0f, 16.5f, -14.0f);
            cam.transform.LookAt(arenaCenter + new Vector3(0f, 0.2f, 0.8f));
            cam.fieldOfView = 54f;
            var ucd = cam.GetComponent<UniversalAdditionalCameraData>();
            if (ucd != null) ucd.renderPostProcessing = true;

            // Position Moon in upper-right of camera view
            moon.transform.position = cam.ViewportToWorldPoint(new Vector3(0.84f, 0.88f, 52f));
            moon.transform.localScale = Vector3.one * 6.0f;
        }
    }
}
