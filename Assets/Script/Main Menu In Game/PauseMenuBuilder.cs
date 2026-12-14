using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// Menu: Valtera > Bangun Pause Menu (scene PauseMenu)
/// Membangun menu pause di scene TERPISAH bernama "PauseMenu" (taruh file ini di Assets/Editor).
/// Scene itu dimuat additive oleh PauseMenuLauncher saat ESC ditekan di sektor, jadi cukup dibangun SEKALI.
///
/// Tampilan mengikuti isi scene PauseMenu milik Anda: sprite ornamen (Border_0, Line UP_0, Line Down-export_2),
/// posisi dan ukurannya, font dan warna judul (objek "Teks"), serta warna latar kamera dibaca otomatis.
/// Objek template dunia lalu dikelompokkan dan dinonaktifkan agar tidak muncul di dalam game.
/// Jika scene PauseMenu belum ada, dibuatkan scene baru dengan tata letak bawaan yang mirip.
/// Scene juga otomatis dimasukkan ke Build Settings.
/// </summary>
public static class PauseMenuBuilder
{
    private const string TemplateSceneName = "PauseMenu";
    private const string TemplateGroupName = "_Template (nonaktif)";
    private const float RefW = 1920f;
    private const float RefH = 1080f;

    private class Ornament
    {
        public string objectName;
        public string templateKey;     // nama objek di scene template
        public string spriteKeyword;   // pencarian cadangan di folder Assets
        public Sprite sprite;
        public Vector2 position;       // relatif ke tengah layar, dalam px canvas 1920x1080
        public float width;
        public float height;           // 0 = ikuti rasio sprite
        public bool flipX;
        public float rotation;
    }

    private class Style
    {
        public TMP_FontAsset font;
        public Color titleColor = Color.white;
        public Color textColor = Color.white;
        public Color backdrop = new Color(0.20f, 0.31f, 0.50f, 0.94f);
        public string titleText = "PAUSED";
        public float titleSpacing = 0f;
        public FontStyles titleStyle = FontStyles.Normal;
    }

    [MenuItem("Valtera/Bangun Pause Menu (scene PauseMenu)")]
    public static void Build()
    {
        if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Pause Menu", "Hentikan mode Play dulu, lalu jalankan lagi.", "OK");
            return;
        }

        Scene scene;

        if (!PrepareScene(out scene))
            return;

        PauseMenu old = FindExisting(scene);

        if (old != null)
        {
            if (!EditorUtility.DisplayDialog("Pause Menu",
                    "Scene PauseMenu sudah punya menu pause. Ganti dengan yang baru?", "Ganti", "Batal"))
                return;

            Undo.DestroyObjectImmediate(old.gameObject);
        }

        List<Ornament> ornaments = DefaultOrnaments();
        Style style = new Style();

        try
        {
            ReadTemplate(scene, ornaments, style);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[PauseMenuBuilder] Tampilan scene tidak terbaca (" + e.Message + "). Memakai tata letak bawaan.");
        }

        foreach (Ornament o in ornaments)
        {
            if (o.sprite == null)
                o.sprite = FindSprite(o.templateKey, o.spriteKeyword);

            if (o.sprite == null)
                Debug.LogWarning("[PauseMenuBuilder] Sprite '" + o.templateKey + "' tidak ditemukan. Ornamen itu dilewati, isi manual lewat Image di Hierarchy.");
        }

        BuildHierarchy(scene, ornaments, style);
    }

    // Memastikan scene "PauseMenu" yang aktif: membukanya, atau membuatnya jika belum ada.
    private static bool PrepareScene(out Scene scene)
    {
        scene = SceneManager.GetActiveScene();

        if (scene.IsValid() && scene.isLoaded && scene.name == TemplateSceneName)
            return true;

        string path = FindTemplateScenePath();

        string question = path != null
            ? "Menu pause dibangun di scene '" + TemplateSceneName + "' (scene terpisah yang dibuka saat ESC). " +
              "Buka scene itu sekarang? Scene yang sedang terbuka disimpan dulu."
            : "Scene '" + TemplateSceneName + "' belum ada. Buat scene baru dengan nama itu (Assets/Scenes/" + TemplateSceneName + ".unity)? " +
              "Scene yang sedang terbuka disimpan dulu.";

        if (!EditorUtility.DisplayDialog("Pause Menu", question, "Lanjut", "Batal"))
            return false;

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return false;

        if (path != null)
        {
            scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        }
        else
        {
            if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
                AssetDatabase.CreateFolder("Assets", "Scenes");

            scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/" + TemplateSceneName + ".unity");
        }

        return scene.IsValid() && scene.isLoaded;
    }

    // =====================================
    // PEMBACA TEMPLATE
    // =====================================

    private static List<Ornament> DefaultOrnaments()
    {
        // Urutan = urutan gambar (yang belakang dulu). Angka bawaan diambil dari proporsi contoh tampilan.
        return new List<Ornament>
        {
            new Ornament { objectName = "Line Down", templateKey = "Line Down-export_2", spriteKeyword = "line down",
                           position = new Vector2(0f, -259f), width = 985f },
            new Ornament { objectName = "Border Left", templateKey = "Border_0", spriteKeyword = "border",
                           position = new Vector2(-245f, 238f), width = 490f },
            new Ornament { objectName = "Border Right", templateKey = "Border_0 (1)", spriteKeyword = "border",
                           position = new Vector2(245f, 238f), width = 490f, flipX = true },
            new Ornament { objectName = "Line Up", templateKey = "LIne UP_0", spriteKeyword = "line up",
                           position = new Vector2(0f, 345f), width = 170f }
        };
    }

    private static string FindTemplateScenePath()
    {
        foreach (string guid in AssetDatabase.FindAssets(TemplateSceneName + " t:Scene", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);

            if (System.IO.Path.GetFileNameWithoutExtension(path) == TemplateSceneName)
                return path;
        }

        return null;
    }

    private static void ReadTemplate(Scene scene, List<Ornament> ornaments, Style style)
    {
        ReadFromScene(scene, ornaments, style);
        Debug.Log("[PauseMenuBuilder] Tampilan dibaca dari scene '" + scene.name + "'.");
    }

    private static void ReadFromScene(Scene template, List<Ornament> ornaments, Style style)
    {
        Camera cam = null;
        List<SpriteRenderer> renderers = new List<SpriteRenderer>();
        List<TMP_Text> texts = new List<TMP_Text>();

        foreach (GameObject root in template.GetRootGameObjects())
        {
            if (cam == null)
                cam = root.GetComponentInChildren<Camera>(true);

            renderers.AddRange(root.GetComponentsInChildren<SpriteRenderer>(true));
            texts.AddRange(root.GetComponentsInChildren<TMP_Text>(true));
        }

        if (cam != null)
        {
            if (cam.clearFlags == CameraClearFlags.SolidColor)
            {
                Color bg = cam.backgroundColor;
                style.backdrop = new Color(bg.r, bg.g, bg.b, style.backdrop.a);
            }

            cam.ResetAspect();
            cam.aspect = RefW / RefH;
        }

        // Ornamen: sprite, posisi, ukuran, cermin, dan putaran.
        foreach (Ornament o in ornaments)
        {
            foreach (SpriteRenderer sr in renderers)
            {
                if (sr.sprite == null || Normalize(sr.gameObject.name) != Normalize(o.templateKey))
                    continue;

                o.sprite = sr.sprite;
                o.flipX = sr.flipX ^ (sr.transform.lossyScale.x < 0f);
                o.rotation = sr.transform.eulerAngles.z;

                if (cam != null)
                {
                    Bounds b = WorldBounds(sr);
                    Vector3 p0 = cam.WorldToViewportPoint(b.min);
                    Vector3 p1 = cam.WorldToViewportPoint(b.max);

                    float w = Mathf.Abs(p1.x - p0.x) * RefW;
                    float h = Mathf.Abs(p1.y - p0.y) * RefH;

                    if (w > 1f && h > 1f)
                    {
                        o.width = w;
                        o.height = h;
                        o.position = new Vector2(
                            ((p0.x + p1.x) * 0.5f - 0.5f) * RefW,
                            ((p0.y + p1.y) * 0.5f - 0.5f) * RefH);
                    }
                }

                break;
            }
        }

        // Judul: font, warna, dan jarak huruf.
        TMP_Text title = null;

        foreach (TMP_Text t in texts)
        {
            if (Normalize(t.gameObject.name) == "teks")
            {
                title = t;
                break;
            }
        }

        if (title == null)
        {
            foreach (TMP_Text t in texts)
            {
                if (!string.IsNullOrEmpty(t.text) && t.text.ToLowerInvariant().Contains("paus"))
                {
                    title = t;
                    break;
                }
            }
        }

        if (title != null)
        {
            style.font = title.font;
            style.titleColor = title.color;
            style.titleSpacing = title.characterSpacing;
            style.titleStyle = title.fontStyle;

            if (!string.IsNullOrEmpty(title.text) && title.text.ToLowerInvariant().Contains("paus"))
                style.titleText = title.text;
        }

        // Scene ini akan disimpan, jadi aspek kamera dikembalikan seperti semula.
        if (cam != null)
            cam.ResetAspect();
    }

    private static string Normalize(string s)
    {
        return string.IsNullOrEmpty(s) ? "" : s.Replace(" ", "").ToLowerInvariant();
    }

    private static Sprite FindSprite(string exactName, string keyword)
    {
        Sprite partial = null;
        string wantedExact = Normalize(exactName);
        string wantedPart = Normalize(keyword);

        foreach (string guid in AssetDatabase.FindAssets(keyword + " t:Sprite", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);

            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                Sprite s = o as Sprite;

                if (s == null)
                    continue;

                string n = Normalize(s.name);

                if (n == wantedExact)
                    return s;

                if (partial == null && n.Contains(wantedPart))
                    partial = s;
            }
        }

        return partial;
    }

    private static PauseMenu FindExisting(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            PauseMenu pm = root.GetComponentInChildren<PauseMenu>(true);

            if (pm != null)
                return pm;
        }

        return null;
    }


    // Bounds dunia dihitung dari sprite agar tetap benar walau objek template sudah dinonaktifkan.
    private static Bounds WorldBounds(SpriteRenderer sr)
    {
        Bounds local = sr.sprite.bounds;
        Matrix4x4 m = sr.transform.localToWorldMatrix;

        Vector3 c = local.center;
        Vector3 e = local.extents;

        Bounds result = new Bounds(m.MultiplyPoint3x4(c + new Vector3(-e.x, -e.y, 0f)), Vector3.zero);
        result.Encapsulate(m.MultiplyPoint3x4(c + new Vector3(e.x, -e.y, 0f)));
        result.Encapsulate(m.MultiplyPoint3x4(c + new Vector3(-e.x, e.y, 0f)));
        result.Encapsulate(m.MultiplyPoint3x4(c + new Vector3(e.x, e.y, 0f)));

        return result;
    }

    // Merapikan scene PauseMenu: objek template dunia (SpriteRenderer, Canvas lama) dikelompokkan dan
    // dinonaktifkan agar tidak tampil di dalam game saat scene ini dimuat additive.
    // Kamera (tanpa AudioListener) dan EventSystem dipertahankan.
    private static void TidyTemplate(Scene scene)
    {
        GameObject group = null;
        List<GameObject> toMove = new List<GameObject>();

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == TemplateGroupName)
            {
                group = root;
                continue;
            }

            if (root.name == "PauseMenu")
                continue;

            if (root.GetComponent<EventSystem>() != null)
                continue;

            if (root.GetComponent<Camera>() != null)
            {
                AudioListener listener = root.GetComponent<AudioListener>();

                if (listener != null)
                    Undo.DestroyObjectImmediate(listener);

                // Agar Camera.main di dalam game tidak salah menunjuk kamera scene ini.
                root.tag = "Untagged";
                continue;
            }

            toMove.Add(root);
        }

        if (toMove.Count == 0)
            return;

        if (group == null)
        {
            group = new GameObject(TemplateGroupName);
            Undo.RegisterCreatedObjectUndo(group, "Bangun Pause Menu");
            group.SetActive(false);
        }

        foreach (GameObject g in toMove)
            Undo.SetTransformParent(g.transform, group.transform, "Bangun Pause Menu");
    }

    // Scene harus ada di Build Settings agar bisa dimuat lewat nama saat game berjalan.
    private static void EnsureInBuildSettings(Scene scene)
    {
        if (string.IsNullOrEmpty(scene.path))
        {
            Debug.LogWarning("[PauseMenuBuilder] Scene PauseMenu belum disimpan, jadi belum bisa dimasukkan ke Build Settings. Simpan scene lalu jalankan menu ini lagi.");
            return;
        }

        List<EditorBuildSettingsScene> list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);

        foreach (EditorBuildSettingsScene s in list)
        {
            if (s.path != scene.path)
                continue;

            if (!s.enabled)
            {
                s.enabled = true;
                EditorBuildSettings.scenes = list.ToArray();
                Debug.Log("[PauseMenuBuilder] Scene PauseMenu diaktifkan di Build Settings.");
            }

            return;
        }

        list.Add(new EditorBuildSettingsScene(scene.path, true));
        EditorBuildSettings.scenes = list.ToArray();

        Debug.Log("[PauseMenuBuilder] Scene PauseMenu ditambahkan ke Build Settings.");
    }

    // =====================================
    // PEMBANGUN HIERARCHY
    // =====================================

    private static void BuildHierarchy(Scene scene, List<Ornament> ornaments, Style style)
    {
        Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

        GameObject root = new GameObject("PauseMenu");
        Undo.RegisterCreatedObjectUndo(root, "Bangun Pause Menu");

        PauseMenu pm = root.AddComponent<PauseMenu>();

        // ---- Canvas ----
        GameObject canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.layer = LayerMask.NameToLayer("UI");
        canvasGo.transform.SetParent(root.transform, false);

        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;

        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(RefW, RefH);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        // ---- Root: latar + grup transparansi ----
        RectTransform rootRect = NewRect("Root", canvasGo.transform);
        Stretch(rootRect);

        Image backdrop = rootRect.gameObject.AddComponent<Image>();
        backdrop.color = style.backdrop;

        CanvasGroup rootGroup = rootRect.gameObject.AddComponent<CanvasGroup>();

        // ---- Bingkai ornamen ----
        RectTransform frame = NewRect("Frame", rootRect);
        Stretch(frame);

        foreach (Ornament o in ornaments)
        {
            if (o.sprite == null)
                continue;

            RectTransform rt = NewRect(o.objectName, frame);

            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = o.sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;

            float h = o.height > 0f
                ? o.height
                : o.width * o.sprite.rect.height / Mathf.Max(1f, o.sprite.rect.width);

            Place(rt, o.position, new Vector2(o.width, h));

            if (o.flipX)
                rt.localScale = new Vector3(-1f, 1f, 1f);

            rt.localEulerAngles = new Vector3(0f, 0f, o.rotation);
        }

        // ---- Panel utama: PAUSED / Resume / Setting / Exit ----
        CanvasGroup mainGroup = NewPanel("Panel Pause", rootRect, true);

        AddTitle(mainGroup.transform, "Title", style.titleText, style);

        Button resume = AddButton(mainGroup.transform, "Btn_Back_Resume", "Resume", new Vector2(0f, 130f), style, uiSprite);
        Button setting = AddButton(mainGroup.transform, "Btn_Settings", "Setting", new Vector2(0f, 30f), style, uiSprite);
        Button exit = AddButton(mainGroup.transform, "Btn_Exit", "Exit", new Vector2(0f, -70f), style, uiSprite);

        // ---- Panel pengaturan ----
        CanvasGroup settingsGroup = NewPanel("Panel Setting", rootRect, false);

        AddTitle(settingsGroup.transform, "Title", "SETTING", style);

        TextMeshProUGUI volumeLabel = AddText(settingsGroup.transform, "Volume Label", "Volume  100%",
            34f, new Vector2(0f, 150f), new Vector2(700f, 50f), style, style.textColor, FontStyles.Normal, 0f);

        Slider volumeSlider = AddSlider(settingsGroup.transform, new Vector2(0f, 85f));

        Button fullscreen = AddButton(settingsGroup.transform, "Btn_Fullscreen", "Fullscreen: On", new Vector2(0f, -10f), style, uiSprite);
        Button settingsBack = AddButton(settingsGroup.transform, "Btn_Back_Settings", "Back", new Vector2(0f, -110f), style, uiSprite);

        TextMeshProUGUI fullscreenLabel = fullscreen.GetComponentInChildren<TextMeshProUGUI>();

        // ---- Panel konfirmasi ----
        CanvasGroup confirmGroup = NewPanel("Panel Confirm", rootRect, false);

        AddTitle(confirmGroup.transform, "Title", "CONFIRM", style);

        TextMeshProUGUI confirmLabel = AddText(confirmGroup.transform, "Message", "Are you sure?",
            32f, new Vector2(0f, 105f), new Vector2(780f, 150f), style, style.textColor, FontStyles.Normal, 0f);

        Button yes = AddButton(confirmGroup.transform, "Btn_ConfirmYes", "Yes", new Vector2(0f, -20f), style, uiSprite);
        Button no = AddButton(confirmGroup.transform, "Btn_Back_Cancel", "No", new Vector2(0f, -120f), style, uiSprite);

        // ---- Sambungkan referensi ke script ----
        SerializedObject so = new SerializedObject(pm);

        Assign(so, "rootGroup", rootGroup);
        Assign(so, "mainGroup", mainGroup);
        Assign(so, "settingsGroup", settingsGroup);
        Assign(so, "confirmGroup", confirmGroup);
        Assign(so, "resumeButton", resume);
        Assign(so, "settingsButton", setting);
        Assign(so, "exitButton", exit);
        Assign(so, "settingsBackButton", settingsBack);
        Assign(so, "fullscreenButton", fullscreen);
        Assign(so, "confirmYesButton", yes);
        Assign(so, "confirmNoButton", no);
        Assign(so, "volumeSlider", volumeSlider);
        Assign(so, "volumeLabel", volumeLabel);
        Assign(so, "fullscreenLabel", fullscreenLabel);
        Assign(so, "confirmLabel", confirmLabel);

        so.ApplyModifiedPropertiesWithoutUndo();

        EnsureEventSystem();
        TidyTemplate(scene);
        EnsureInBuildSettings(scene);

        Selection.activeGameObject = root;
        EditorGUIUtility.PingObject(root);
        EditorSceneManager.MarkSceneDirty(scene);

        Debug.Log("[PauseMenuBuilder] Pause Menu dibangun di scene '" + scene.name + "'. Tekan Ctrl+S untuk menyimpan. " +
                  "Lalu mainkan scene sektor dan tekan ESC (PauseMenuLauncher dibuat otomatis).");
    }

    private static void Assign(SerializedObject so, string field, Object value)
    {
        SerializedProperty p = so.FindProperty(field);

        if (p == null)
        {
            Debug.LogError("[PauseMenuBuilder] Field '" + field + "' tidak ada di PauseMenu.cs. Pastikan PauseMenu.cs versi terbaru.");
            return;
        }

        p.objectReferenceValue = value;
    }

    private static void EnsureEventSystem()
    {
        if (Object.FindFirstObjectByType<EventSystem>() != null)
            return;

        GameObject es = new GameObject("EventSystem", typeof(EventSystem));
        Undo.RegisterCreatedObjectUndo(es, "Bangun Pause Menu");

#if ENABLE_INPUT_SYSTEM
        InputSystemUIInputModule module = es.AddComponent<InputSystemUIInputModule>();
        module.AssignDefaultActions();
#else
        es.AddComponent<StandaloneInputModule>();
#endif
    }


    // =====================================
    // PEMBANTU UI
    // =====================================

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        go.transform.SetParent(parent, false);

        return go.GetComponent<RectTransform>();
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static void Place(RectTransform rt, Vector2 position, Vector2 size)
    {
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    private static CanvasGroup NewPanel(string name, Transform parent, bool visible)
    {
        RectTransform rt = NewRect(name, parent);
        Stretch(rt);

        CanvasGroup g = rt.gameObject.AddComponent<CanvasGroup>();
        g.alpha = visible ? 1f : 0f;
        g.interactable = visible;
        g.blocksRaycasts = visible;

        return g;
    }

    private static TextMeshProUGUI AddText(Transform parent, string name, string text, float size,
        Vector2 position, Vector2 box, Style style, Color color, FontStyles fontStyle, float spacing)
    {
        RectTransform rt = NewRect(name, parent);
        Place(rt, position, box);

        TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();

        if (style.font != null)
            t.font = style.font;

        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.fontStyle = fontStyle;
        t.characterSpacing = spacing;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;

        return t;
    }

    private static void AddTitle(Transform parent, string name, string text, Style style)
    {
        AddText(parent, name, text, 64f, new Vector2(0f, 250f), new Vector2(900f, 100f),
            style, style.titleColor, style.titleStyle, style.titleSpacing);
    }

    private static Button AddButton(Transform parent, string name, string label, Vector2 position, Style style, Sprite sprite)
    {
        RectTransform rt = NewRect(name, parent);
        Place(rt, position, new Vector2(340f, 64f));

        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        img.color = Color.white;

        Button button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = img;

        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0.04f, 0.09f, 0.20f, 0.45f);
        colors.highlightedColor = new Color(0.14f, 0.26f, 0.50f, 0.95f);
        colors.selectedColor = new Color(0.14f, 0.26f, 0.50f, 0.95f);
        colors.pressedColor = new Color(0.03f, 0.06f, 0.14f, 1f);
        colors.disabledColor = new Color(0.04f, 0.09f, 0.20f, 0.2f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.08f;
        button.colors = colors;

        TextMeshProUGUI t = AddText(rt, "Label", label, 32f, Vector2.zero, Vector2.zero,
            style, style.textColor, FontStyles.Normal, 0f);

        Stretch(t.rectTransform);

        return button;
    }

    private static Slider AddSlider(Transform parent, Vector2 position)
    {
        DefaultControls.Resources res = new DefaultControls.Resources();
        res.standard = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        res.background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
        res.knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

        GameObject go = DefaultControls.CreateSlider(res);
        go.name = "Volume Slider";
        go.transform.SetParent(parent, false);
        SetLayerRecursively(go, LayerMask.NameToLayer("UI"));

        Place(go.GetComponent<RectTransform>(), position, new Vector2(520f, 34f));

        Slider slider = go.GetComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
        slider.value = 1f;

        // Gagang dibuat bulat dan mengikuti lebar slider.
        slider.handleRect.sizeDelta = new Vector2(34f, 0f);

        RectTransform slideArea = slider.handleRect.parent as RectTransform;

        if (slideArea != null)
        {
            slideArea.offsetMin = new Vector2(17f, 0f);
            slideArea.offsetMax = new Vector2(-17f, 0f);
        }

        Transform bg = go.transform.Find("Background");

        if (bg != null)
        {
            Image bgImage = bg.GetComponent<Image>();

            if (bgImage != null)
                bgImage.color = new Color(0.04f, 0.09f, 0.20f, 0.65f);
        }

        if (slider.fillRect != null)
        {
            Image fillImage = slider.fillRect.GetComponent<Image>();

            if (fillImage != null)
                fillImage.color = new Color(0.82f, 0.90f, 1f, 1f);
        }

        ColorBlock colors = slider.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.75f, 0.90f, 1f, 1f);
        colors.selectedColor = new Color(0.75f, 0.90f, 1f, 1f);
        colors.pressedColor = new Color(0.55f, 0.75f, 0.95f, 1f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.08f;
        slider.colors = colors;

        return slider;
    }

    private static void SetLayerRecursively(GameObject go, int layer)
    {
        go.layer = layer;

        foreach (Transform child in go.transform)
            SetLayerRecursively(child.gameObject, layer);
    }
}