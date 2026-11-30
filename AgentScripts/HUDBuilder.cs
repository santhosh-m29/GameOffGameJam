using System.IO;
using ArenaGameplay;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public static class HUDBuilder
{
    private const string TexDir = "Assets/Environment/Textures";
    private const string PrefabDir = "Assets/Environment/Prefabs";
    private const string FontDir = "Assets/Environment/Fonts";
    private static TMP_FontAsset _arcadeFont;

    public static string BuildAll()
    {
        if (!AssetDatabase.IsValidFolder(FontDir))
            AssetDatabase.CreateFolder("Assets/Environment", "Fonts");

        _arcadeFont = EnsureArcadeFontAsset();
        var heartSprite = CreateArcadeHeartSprite();
        var chamferBtnSprite = CreateChamferButtonSprite();

        // Ensure Managers on GameManager
        var gm = GameObject.Find("GameManager");
        if (gm == null) gm = new GameObject("GameManager");
        var shake = EnsureComp<CameraShakeController>(gm);
        var shakeSo = new SerializedObject(shake);
        shakeSo.FindProperty("targetCamera").objectReferenceValue = Camera.main;
        shakeSo.ApplyModifiedProperties();
        EnsureComp<ScoreManager>(gm);
        EnsureComp<LifeManager>(gm);

        // Ensure EventSystem with InputSystemUIInputModule
        var es = Object.FindAnyObjectByType<EventSystem>();
        if (es == null)
        {
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();
        }
        else if (es.GetComponent<InputSystemUIInputModule>() == null)
        {
            es.gameObject.AddComponent<InputSystemUIInputModule>();
        }

        // Rebuild GameplayHUDCanvas
        var oldCanvas = GameObject.Find("GameplayHUDCanvas");
        if (oldCanvas != null) Object.DestroyImmediate(oldCanvas);

        var canvasGo = new GameObject("GameplayHUDCanvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();
        var hud = canvasGo.AddComponent<GameplayHUD>();

        // 1. TOP-LEFT SCORE (Floating, NO background panel)
        var scoreContainer = CreateRect(canvasGo.transform, "ScoreHUD",
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(48f, -34f), new Vector2(420f, 130f));

        var scoreTitle = CreateTMP(scoreContainer.transform, "ScoreTitle", "SCORE", 24,
            new Color(0.85f, 0.96f, 1f, 0.92f), FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Left,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -14f), new Vector2(0f, 30f));

        var scoreLabel = CreateTMP(scoreContainer.transform, "ScoreLabel", "0", 66,
            Color.white, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Left,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -68f), new Vector2(0f, 76f));

        // 2. TOP-CENTER ACTIVE COMBO (Floating, hidden until 3+ hits)
        var activeComboGo = CreateRect(canvasGo.transform, "ActiveComboGroup",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -36f), new Vector2(560f, 110f));
        var activeComboCg = activeComboGo.AddComponent<CanvasGroup>();

        var comboLabel = CreateTMP(activeComboGo.transform, "ComboLabel", "<color=#FF9918>3</color> HIT COMBO!", 42,
            Color.white, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center,
            new Vector2(0f, 0.42f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);

        var multLabel = CreateTMP(activeComboGo.transform, "MultLabel", "x1", 32,
            new Color(1f, 0.74f, 0.16f, 1f), FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center,
            new Vector2(0f, 0f), new Vector2(1f, 0.44f), Vector2.zero, Vector2.zero);

        activeComboCg.alpha = 0f;
        activeComboGo.SetActive(false);

        // 3. TOP-RIGHT HEARTS (Floating, NO background panel)
        var heartsContainer = CreateRect(canvasGo.transform, "HeartsHUD",
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-48f, -36f), new Vector2(240f, 76f));

        var heartControllers = new HeartUIController[3];
        for (int i = 0; i < 3; i++)
        {
            var hGo = new GameObject($"Heart_{i + 1}");
            hGo.transform.SetParent(heartsContainer.transform, false);
            var hRt = hGo.AddComponent<RectTransform>();
            hRt.anchorMin = new Vector2(1f, 0.5f);
            hRt.anchorMax = new Vector2(1f, 0.5f);
            hRt.pivot = new Vector2(0.5f, 0.5f);
            hRt.anchoredPosition = new Vector2(-34f - (2 - i) * 76f, 0f);
            hRt.sizeDelta = new Vector2(64f, 64f);

            var hImg = hGo.AddComponent<Image>();
            hImg.sprite = heartSprite;
            hImg.preserveAspect = true;
            hImg.color = new Color(1f, 0.34f, 0.18f, 1f);
            hImg.raycastTarget = false;

            var hc = hGo.AddComponent<HeartUIController>();
            var hcSo = new SerializedObject(hc);
            hcSo.FindProperty("heartImage").objectReferenceValue = hImg;
            hcSo.FindProperty("pulseOffset").floatValue = i * 0.65f;
            hcSo.ApplyModifiedProperties();
            heartControllers[i] = hc;
        }

        // 4. UPPER-MIDDLE MILESTONE NOTIFICATION
        var notifGo = CreateRect(canvasGo.transform, "ComboNotification",
            new Vector2(0.5f, 0.80f), new Vector2(0.5f, 0.80f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(620f, 130f));
        notifGo.AddComponent<CanvasGroup>();
        var comboNotif = notifGo.AddComponent<ComboNotification>();

        var cnLine1 = CreateTMP(notifGo.transform, "ComboLine", "5 HIT STREAK!", 50,
            new Color(0.22f, 0.96f, 1f, 1f), FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center,
            new Vector2(0f, 0.48f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
        var cnLine2 = CreateTMP(notifGo.transform, "MultLine", "MULTIPLIER x2!", 32,
            new Color(1f, 0.74f, 0.16f, 1f), FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center,
            new Vector2(0f, 0f), new Vector2(1f, 0.48f), Vector2.zero, Vector2.zero);

        var cnSo = new SerializedObject(comboNotif);
        cnSo.FindProperty("comboLine").objectReferenceValue = cnLine1;
        cnSo.FindProperty("multLine").objectReferenceValue = cnLine2;
        cnSo.ApplyModifiedProperties();
        notifGo.SetActive(false);

        // 5. FLOATING SCORE POPUP POOL (Centered over arena)
        var popupAnchorGo = CreateRect(canvasGo.transform, "PopupAnchor",
            new Vector2(0.5f, 0.56f), new Vector2(0.5f, 0.56f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(360f, 120f));
        var popupPrefab = CreateFloatingPopupPrefab();
        var pool = popupAnchorGo.AddComponent<FloatingScorePopupPool>();
        var poolSo = new SerializedObject(pool);
        poolSo.FindProperty("prefab").objectReferenceValue = popupPrefab;
        poolSo.FindProperty("spawnAnchor").objectReferenceValue = popupAnchorGo.GetComponent<RectTransform>();
        poolSo.FindProperty("spawnSpread").floatValue = 90f;
        poolSo.ApplyModifiedProperties();

        // 6. GAME OVER OVERLAY (Floating over subtle darkened arena, NO rectangular box)
        var goPanel = new GameObject("GameOverPanel");
        goPanel.transform.SetParent(canvasGo.transform, false);
        var goRt = goPanel.AddComponent<RectTransform>();
        goRt.anchorMin = Vector2.zero;
        goRt.anchorMax = Vector2.one;
        goRt.offsetMin = Vector2.zero;
        goRt.offsetMax = Vector2.zero;
        var goBg = goPanel.AddComponent<Image>();
        goBg.color = new Color(0.02f, 0.03f, 0.08f, 0.62f);

        CreateTMP(goPanel.transform, "Title", "<color=#FFFFFF>GAME</color> <color=#FF4D26>OVER</color>", 82,
            Color.white, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center,
            new Vector2(0.5f, 0.80f), new Vector2(0.5f, 0.80f), Vector2.zero, new Vector2(720f, 100f));

        CreateTMP(goPanel.transform, "FinalScoreTitle", "FINAL SCORE", 22,
            new Color(0.85f, 0.94f, 1f, 0.9f), FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center,
            new Vector2(0.5f, 0.67f), new Vector2(0.5f, 0.67f), Vector2.zero, new Vector2(400f, 34f));
        var finalScoreLabel = CreateTMP(goPanel.transform, "FinalScore", "0", 68,
            new Color(0.22f, 0.95f, 1f, 1f), FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center,
            new Vector2(0.5f, 0.60f), new Vector2(0.5f, 0.60f), Vector2.zero, new Vector2(500f, 82f));

        CreateTMP(goPanel.transform, "BestComboTitle", "BEST COMBO", 20,
            new Color(0.85f, 0.94f, 1f, 0.9f), FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center,
            new Vector2(0.5f, 0.50f), new Vector2(0.5f, 0.50f), Vector2.zero, new Vector2(400f, 30f));
        var bestComboLabel = CreateTMP(goPanel.transform, "BestCombo", "0", 48,
            new Color(1f, 0.74f, 0.16f, 1f), FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center,
            new Vector2(0.5f, 0.44f), new Vector2(0.5f, 0.44f), Vector2.zero, new Vector2(400f, 60f));

        CreateTMP(goPanel.transform, "BestScoreTitle", "BEST SCORE", 20,
            new Color(0.85f, 0.94f, 1f, 0.9f), FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center,
            new Vector2(0.5f, 0.35f), new Vector2(0.5f, 0.35f), Vector2.zero, new Vector2(400f, 30f));
        var bestScoreLabel = CreateTMP(goPanel.transform, "BestScore", "0", 44,
            new Color(0.22f, 0.95f, 1f, 1f), FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center,
            new Vector2(0.5f, 0.29f), new Vector2(0.5f, 0.29f), Vector2.zero, new Vector2(450f, 56f));

        var retryBtn = CreateChamferButton(goPanel.transform, "RetryButton", "RETRY",
            new Vector2(-155f, -345f), new Vector2(260f, 66f), chamferBtnSprite, new Color(0.18f, 0.92f, 1f, 1f));
        var menuBtn = CreateChamferButton(goPanel.transform, "MainMenuButton", "MAIN MENU",
            new Vector2(155f, -345f), new Vector2(260f, 66f), chamferBtnSprite, new Color(1f, 0.55f, 0.12f, 1f));

        goPanel.SetActive(false);

        // 7. Wire GameplayHUD
        var hudSo = new SerializedObject(hud);
        hudSo.FindProperty("scoreTitleLabel").objectReferenceValue = scoreTitle;
        hudSo.FindProperty("scoreLabel").objectReferenceValue = scoreLabel;
        hudSo.FindProperty("activeComboGroup").objectReferenceValue = activeComboCg;
        hudSo.FindProperty("comboLabel").objectReferenceValue = comboLabel;
        hudSo.FindProperty("multLabel").objectReferenceValue = multLabel;
        hudSo.FindProperty("comboNotification").objectReferenceValue = comboNotif;
        hudSo.FindProperty("popupPool").objectReferenceValue = pool;
        hudSo.FindProperty("gameOverPanel").objectReferenceValue = goPanel;
        hudSo.FindProperty("finalScoreLabel").objectReferenceValue = finalScoreLabel;
        hudSo.FindProperty("bestComboLabel").objectReferenceValue = bestComboLabel;
        hudSo.FindProperty("bestScoreLabel").objectReferenceValue = bestScoreLabel;
        hudSo.FindProperty("retryButton").objectReferenceValue = retryBtn;
        hudSo.FindProperty("mainMenuButton").objectReferenceValue = menuBtn;

        var heartsProp = hudSo.FindProperty("hearts");
        heartsProp.ClearArray();
        heartsProp.arraySize = 3;
        for (int i = 0; i < 3; i++)
            heartsProp.GetArrayElementAtIndex(i).objectReferenceValue = heartControllers[i];
        hudSo.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        return "Futuristic Arcade HUD built successfully!";
    }

    private static T EnsureComp<T>(GameObject go) where T : Component
    {
        var c = go.GetComponent<T>();
        return c != null ? c : go.AddComponent<T>();
    }

    private static GameObject CreateRect(Transform parent, string name,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return go;
    }

    private static FloatingScorePopup CreateFloatingPopupPrefab()
    {
        var go = new GameObject("PF_FloatingScorePopup");
        var rt = go.AddComponent<RectTransform>();
        rt.sizeDelta = new Vector2(320f, 95f);
        go.AddComponent<CanvasGroup>();
        var comp = go.AddComponent<FloatingScorePopup>();

        var tmp = go.AddComponent<TextMeshProUGUI>();
        if (_arcadeFont != null) tmp.font = _arcadeFont;
        tmp.text = "+100";
        tmp.fontSize = 42;
        tmp.fontStyle = FontStyles.Bold | FontStyles.Italic;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        if (tmp.fontSharedMaterial != null)
        {
            tmp.outlineWidth = 0.22f;
            tmp.outlineColor = new Color32(5, 16, 28, 235);
        }

        var so = new SerializedObject(comp);
        so.FindProperty("label").objectReferenceValue = tmp;
        so.ApplyModifiedProperties();

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabDir + "/PF_FloatingScorePopup.prefab");
        Object.DestroyImmediate(go);
        return prefab.GetComponent<FloatingScorePopup>();
    }

    private static TextMeshProUGUI CreateTMP(Transform parent, string name, string text, float fontSize,
        Color color, FontStyles style, TextAlignmentOptions align,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        if (anchorMin != anchorMax && pos == Vector2.zero && size == Vector2.zero)
        {
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
        var tmp = go.AddComponent<TextMeshProUGUI>();
        if (_arcadeFont != null) tmp.font = _arcadeFont;
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.fontStyle = style;
        tmp.alignment = align;
        tmp.raycastTarget = false;
        if (tmp.fontSharedMaterial != null)
        {
            tmp.outlineWidth = 0.20f;
            tmp.outlineColor = new Color32(4, 10, 22, 235);
        }
        return tmp;
    }

    private static Button CreateChamferButton(Transform parent, string name, string label,
        Vector2 pos, Vector2 size, Sprite sprite, Color accentColor)
    {
        var go = CreateRect(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        img.color = accentColor;
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        go.AddComponent<ArcadeButtonAnimator>();

        CreateTMP(go.transform, "Label", label, 28, Color.white, FontStyles.Bold | FontStyles.Italic,
            TextAlignmentOptions.Center, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        return btn;
    }

    private static TMP_FontAsset EnsureArcadeFontAsset()
    {
        string assetPath = FontDir + "/TMP_ArcadeFont.asset";
        var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
        if (existing != null) return existing;

        string ttfDest = FontDir + "/Bahnschrift.ttf";
        if (!File.Exists(ttfDest))
        {
            string winFont = @"C:\Windows\Fonts\bahnschrift.ttf";
            if (File.Exists(winFont))
            {
                File.Copy(winFont, ttfDest, true);
                AssetDatabase.Refresh();
            }
        }

        Font srcFont = AssetDatabase.LoadAssetAtPath<Font>(ttfDest);
        if (srcFont == null)
            return TMP_Settings.instance != null ? TMP_Settings.defaultFontAsset : null;

        var fontAsset = TMP_FontAsset.CreateFontAsset(srcFont);
        if (fontAsset == null)
            return TMP_Settings.instance != null ? TMP_Settings.defaultFontAsset : null;

        AssetDatabase.CreateAsset(fontAsset, assetPath);
        if (fontAsset.material != null)
        {
            fontAsset.material.name = "TMP_ArcadeFont Material";
            AssetDatabase.AddObjectToAsset(fontAsset.material, assetPath);
        }
        if (fontAsset.atlasTexture != null)
        {
            fontAsset.atlasTexture.name = "TMP_ArcadeFont Atlas";
            AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, assetPath);
        }
        AssetDatabase.SaveAssets();
        return fontAsset;
    }

    private static Sprite CreateArcadeHeartSprite()
    {
        int size = 128;
        Color[] px = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            float py = ((y + 0.5f) / size) * 2.5f - 1.15f;
            for (int x = 0; x < size; x++)
            {
                float pxCoord = ((x + 0.5f) / size) * 2.5f - 1.25f;
                float a = pxCoord * pxCoord + py * py - 0.72f;
                float val = a * a * a - pxCoord * pxCoord * py * py * py;
                float fill = Mathf.Clamp01((-val) * 18f + 0.4f);
                float rim = Mathf.Clamp01(1f - Mathf.Abs(val) * 14f);
                Color inner = Color.Lerp(new Color(0.95f, 0.20f, 0.12f, 1f), new Color(1f, 0.55f, 0.25f, 1f), Mathf.Clamp01(py * 0.5f + 0.5f));
                Color col = Color.Lerp(inner, new Color(1f, 0.85f, 0.65f, 1f), rim * 0.85f);
                col.a = Mathf.Max(fill, rim * 0.7f);
                px[y * size + x] = col;
            }
        }
        return SaveSprite(size, px, TexDir + "/TEX_HeartArcade.png", Vector4.zero);
    }

    private static Sprite CreateChamferButtonSprite()
    {
        int w = 128, h = 64;
        Color[] px = new Color[w * h];
        int cham = 16;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                // Signed distance inside chamfered rectangle
                int dx = Mathf.Min(x, w - 1 - x);
                int dy = Mathf.Min(y, h - 1 - y);
                int diag = dx + dy;
                bool inside = diag >= cham;
                bool border = inside && (dx < 3 || dy < 3 || diag < cham + 4);
                if (!inside) px[y * w + x] = Color.clear;
                else if (border) px[y * w + x] = Color.white;
                else px[y * w + x] = new Color(0.06f, 0.09f, 0.16f, 0.72f);
            }
        }
        return SaveSpriteRect(w, h, px, TexDir + "/TEX_ChamferButton.png", new Vector4(22f, 18f, 22f, 18f));
    }

    private static Sprite SaveSprite(int size, Color[] pixels, string path, Vector4 border) =>
        SaveSpriteRect(size, size, pixels, path, border);

    private static Sprite SaveSpriteRect(int w, int h, Color[] pixels, string path, Vector4 border)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.Refresh();

        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp != null)
        {
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.spriteBorder = border;
            imp.SaveAndReimport();
        }
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
