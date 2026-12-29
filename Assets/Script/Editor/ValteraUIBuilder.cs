using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// Membangun HUD + layar akhir (Game Over, Bad Ending, Victory) otomatis,
/// lalu menyambungkannya ke ContaminationGaugeManager dan PlayerSweep.
/// Menu: Valtera > Bangun UI Sektor (scene aktif)
/// Menu: Valtera > Sambungkan UI Sektor (tanpa membangun ulang)   <- aman untuk UI yang sudah Anda percantik
/// UI yang sudah ada TIDAK PERNAH dihapus: pilih "Pertahankan UI saya" atau lama dicadangkan saat dibangun baru.
/// Letakkan file ini di folder bernama "Editor" (Assets/Editor).
/// </summary>
public static class ValteraUIBuilder
{
    // ---------- Palet (selaras dengan tombol Main Menu yang cokelat) ----------
    static readonly Color PanelFill = Hex("2A1810", 0.95f);
    static readonly Color Border = Hex("C9A15A");
    static readonly Color Parchment = Hex("F3E6C8");
    static readonly Color Gold = Hex("E0B84A");
    static readonly Color BtnBrown = Hex("8A4A2C");
    static readonly Color Dark = Hex("120B07");
    static readonly Color Danger = Hex("FF6B5E");

    static readonly Vector2 TL = new Vector2(0f, 1f);
    static readonly Vector2 TR = new Vector2(1f, 1f);
    static readonly Vector2 TC = new Vector2(0.5f, 1f);
    static readonly Vector2 BL = new Vector2(0f, 0f);
    static readonly Vector2 BR = new Vector2(1f, 0f);
    static readonly Vector2 C = new Vector2(0.5f, 0.5f);

    static TMP_FontAsset font;
    static Sprite sprite;

    // =====================================================================
    [MenuItem("Valtera/Bangun UI Sektor (scene aktif)")]
    public static void Build()
    {
        var manager = Object.FindAnyObjectByType<ContaminationGaugeManager>();
        var sweep = Object.FindAnyObjectByType<PlayerSweep>();

        if (manager == null || sweep == null)
        {
            EditorUtility.DisplayDialog("Valtera",
                "Scene ini harus punya ContaminationGaugeManager dan PlayerSweep (di Player).\n\nBuka scene sektor dulu, lalu coba lagi.",
                "OK");
            return;
        }

        GameObject existing = FindUiRoot(manager.gameObject.scene);

        if (existing != null)
        {
            int choice = EditorUtility.DisplayDialogComplex("Bangun UI Sektor",
                "'UI_Valtera' sudah ada di scene ini.\n\n" +
                "• Pertahankan UI saya: tampilan TIDAK diubah sama sekali, hanya disambungkan ulang ke script (aman untuk UI yang sudah Anda percantik).\n\n" +
                "• Bangun baru: UI dibuat ulang dari nol. UI lama TIDAK dihapus, hanya diganti nama dan dinonaktifkan sebagai cadangan.",
                "Pertahankan UI saya", "Batal", "Bangun baru");

            if (choice == 1)
                return;

            if (choice == 0)
            {
                Reconnect(manager, sweep, existing);
                return;
            }
        }

        if (existing == null && !EditorUtility.DisplayDialog("Bangun UI Sektor",
            "Tool ini akan:\n" +
            "• membuat Canvas baru 'UI_Valtera' (HUD + 3 layar akhir)\n" +
            "• menyambungkannya ke ContaminationGaugeManager & PlayerSweep\n" +
            "• MENONAKTIFKAN Canvas lama (tidak dihapus)\n\nLanjut?",
            "Lanjut", "Batal"))
            return;

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();

        font = PickFont();
        sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

        // Amankan komponen IntroCard jika sebelumnya menempel di dalam Canvas/UI lama yang akan dinonaktifkan.
        var intro = EnsureActiveIntroCard(manager.gameObject.scene, true);

        // UI_Valtera lama dicadangkan (diganti nama + dinonaktifkan), TIDAK dihapus. Canvas lain dinonaktifkan.
        string stamp = System.DateTime.Now.ToString("yyyy-MM-dd HHmm");

        foreach (var root in manager.gameObject.scene.GetRootGameObjects())
        {
            if (root != null && root.name == "UI_Valtera")
            {
                Undo.RecordObject(root, "Cadangkan UI lama");
                root.name = "UI_Valtera (cadangan " + stamp + ")";
                root.SetActive(false);
            }
        }
        foreach (var root in manager.gameObject.scene.GetRootGameObjects())
        {
            if (root != null && !root.name.StartsWith("UI_Valtera") && root.GetComponent<Canvas>() != null)
            {
                Undo.RecordObject(root, "Nonaktifkan Canvas lama");
                root.SetActive(false);
            }
        }

        // Pastikan GameOverUI & SectorNavigation ada.
        var gameOver = Object.FindAnyObjectByType<GameOverUI>();
        if (gameOver == null)
        {
            var g = new GameObject("GameOverUI");
            Undo.RegisterCreatedObjectUndo(g, "Buat GameOverUI");
            gameOver = Undo.AddComponent<GameOverUI>(g);
        }
        var nav = Object.FindAnyObjectByType<SectorNavigation>();
        if (nav == null)
        {
            var g = new GameObject("SectorNavigation");
            Undo.RegisterCreatedObjectUndo(g, "Buat SectorNavigation");
            nav = Undo.AddComponent<SectorNavigation>(g);
        }
        string eventSystemNote = EnsureEventSystem();
        if (eventSystemNote != null)
            Debug.Log("[Valtera] " + eventSystemNote);

        // ---------- Canvas ----------
        var canvasGO = new GameObject("UI_Valtera", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(canvasGO, "Bangun UI Valtera");
        canvasGO.layer = LayerMask.NameToLayer("UI");
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        Transform cv = canvasGO.transform;

        // ================= HUD: PANEL GAUGE =================
        var gauge = BorderPanel(cv, "GaugePanel", Border, PanelFill, 3f);
        Anchor(gauge.outer, TC, TC, TC, new Vector2(0f, -24f), new Vector2(900f, 140f));

        Txt(gauge.inner, "GlobalLabel", "KONTAMINASI GLOBAL", 22, Gold, TextAlignmentOptions.Left, FontStyles.Bold, TL, TL, new Vector2(21f, -10f), new Vector2(520f, 30f));
        var globalText = Txt(gauge.inner, "GlobalValue", "0%", 30, Parchment, TextAlignmentOptions.Right, FontStyles.Bold, TR, TR, new Vector2(-21f, -8f), new Vector2(200f, 36f));
        var globalFill = MakeBar(gauge.inner, "GlobalBar", new Vector2(21f, -44f), new Vector2(852f, 26f), true);

        Txt(gauge.inner, "LocalLabel", "KONTAMINASI LOKAL", 18, Parchment, TextAlignmentOptions.Left, FontStyles.Bold, TL, TL, new Vector2(21f, -78f), new Vector2(520f, 26f));
        var localText = Txt(gauge.inner, "LocalValue", "0%", 24, Parchment, TextAlignmentOptions.Right, FontStyles.Bold, TR, TR, new Vector2(-21f, -76f), new Vector2(200f, 30f));
        var localFill = MakeBar(gauge.inner, "LocalBar", new Vector2(21f, -106f), new Vector2(852f, 18f), true);

        // ================= HUD: PERINGATAN =================
        var warn = BorderPanel(cv, "WarningChip", Danger, Hex("4A1414", 0.96f), 2f);
        Anchor(warn.outer, TC, TC, TC, new Vector2(0f, -182f), new Vector2(640f, 48f));
        Txt(warn.inner, "Text", "GAUGE LOKAL KRITIS · BERSIHKAN SEKARANG", 22, Hex("FFD9D4"), TextAlignmentOptions.Center, FontStyles.Bold, C, C, Vector2.zero, new Vector2(620f, 40f));
        var warnGroup = warn.outer.gameObject.AddComponent<CanvasGroup>();
        warnGroup.alpha = 0f;
        warnGroup.interactable = false;
        warnGroup.blocksRaycasts = false;

        // ================= HUD: OBJEKTIF =================
        var obj = BorderPanel(cv, "ObjectivePanel", Border, PanelFill, 3f);
        Anchor(obj.outer, TR, TR, TR, new Vector2(-24f, -24f), new Vector2(360f, 92f));
        Txt(obj.inner, "Label", "OBJEKTIF", 18, Gold, TextAlignmentOptions.Left, FontStyles.Bold, TL, TL, new Vector2(18f, -10f), new Vector2(320f, 26f));
        var progressText = Txt(obj.inner, "ProgressText", "Kotoran 0/0", 32, Parchment, TextAlignmentOptions.Left, FontStyles.Bold, TL, TL, new Vector2(18f, -38f), new Vector2(320f, 44f));

        // ================= HUD: KOMBO & PETUNJUK =================
        var comboText = Txt(cv, "ComboText", "", 52, Gold, TextAlignmentOptions.Right, FontStyles.Bold, BR, BR, new Vector2(-36f, 36f), new Vector2(520f, 76f));
        Txt(cv, "ControlsHint", "WASD  Gerak     ·     Shift  Lari     ·     E  Tahan untuk membersihkan     ·     Spasi  Usir tikus", 20, Hex("F3E6C8", 0.75f), TextAlignmentOptions.Left, FontStyles.Normal, BL, BL, new Vector2(32f, 24f), new Vector2(1300f, 34f));

        // ================= HUD: EFEK ITEM & BANNER GELOMBANG =================
        var buffText = Txt(cv, "BuffText", "", 30, Hex("9ADBF0"), TextAlignmentOptions.Right, FontStyles.Bold, BR, BR, new Vector2(-36f, 120f), new Vector2(520f, 44f));

        var banner = BorderPanel(cv, "WaveBanner", Danger, Hex("2A0F0F", 0.96f), 2f);
        Anchor(banner.outer, TC, TC, TC, new Vector2(0f, -250f), new Vector2(780f, 64f));
        var bannerText = Txt(banner.inner, "Text", "GELOMBANG WABAH!", 30, Hex("FFD9D4"), TextAlignmentOptions.Center, FontStyles.Bold, C, C, Vector2.zero, new Vector2(760f, 50f));
        var bannerGroup = banner.outer.gameObject.AddComponent<CanvasGroup>();
        bannerGroup.alpha = 0f;
        bannerGroup.interactable = false;
        bannerGroup.blocksRaycasts = false;

        // ================= HUD: PROMPT BERSIHKAN =================
        var prompt = BorderPanel(cv, "PromptRoot", Border, PanelFill, 3f);
        Anchor(prompt.outer, C, C, C, Vector2.zero, new Vector2(420f, 84f));
        var promptText = Txt(prompt.inner, "PromptText", "Tahan [E] untuk membersihkan", 26, Parchment, TextAlignmentOptions.Center, FontStyles.Bold, C, C, Vector2.zero, new Vector2(400f, 60f));
        var slider = MakeSlider(prompt.inner, "SweepSlider", new Vector2(360f, 24f));
        prompt.outer.gameObject.SetActive(false);

        // ================= LAYAR AKHIR =================
        TMP_Text goStats, beStats, vStats;
        RectTransform goArea, beArea, vArea;

        var goPanel = EndPanel(cv, "GameOverPanel", Hex("1C0A0C", 0.93f), "SEKTOR TERCEMAR", "GAME OVER", Danger,
            "Gauge lokal mencapai 100%. Wabah merebut kembali sektor ini.",
            out goStats, out goArea, new Vector2(864f, 168f), new Vector2(0f, -190f), 2);
        var beP = EndPanel(cv, "BadEndingPanel", Hex("120A1E", 0.95f), "KERAJAAN VALTERA", "BAD ENDING", Hex("C9A7FF"),
            "Gauge global mencapai 100%. Wabah menyebar ke seluruh kerajaan.",
            out beStats, out beArea, new Vector2(420f, 264f), new Vector2(0f, -210f), 1);
        var vP = EndPanel(cv, "VictoryPanel", Hex("1E1708", 0.92f), "SEKTOR BERSIH", "VICTORY", Gold,
            "Semua kotoran berhasil dibersihkan. Sektor berikutnya terbuka.",
            out vStats, out vArea, new Vector2(620f, 72f), new Vector2(0f, -170f), 1);

        // Tombol Game Over: Ulang dari Awal, Ulang dari Sektor, Main Menu, Exit
        Wire(MakeButton(goArea, "Ulang dari Awal"), gameOver.RestartFromBeginning);
        Wire(MakeButton(goArea, "Ulang dari Sektor"), gameOver.RetryCurrentSector);
        Wire(MakeButton(goArea, "Main Menu"), gameOver.BackToMainMenu);
        Wire(MakeButton(goArea, "Exit"), gameOver.ExitGame);

        // Tombol Bad Ending: Ulang dari Awal, Main Menu, Exit
        Wire(MakeButton(beArea, "Ulang dari Awal"), gameOver.RestartFromBeginning);
        Wire(MakeButton(beArea, "Main Menu"), gameOver.BackToMainMenu);
        Wire(MakeButton(beArea, "Exit"), gameOver.ExitGame);

        // Tombol Victory: lanjut ke sektor berikutnya
        Wire(MakeButton(vArea, "Lanjut ke Sektor Berikutnya"), nav.NextSector);

        goPanel.SetActive(false);
        beP.SetActive(false);
        vP.SetActive(false);

        // ================= PETUNJUK TUTORIAL & KARTU INTRO =================
        var hint = BorderPanel(cv, "HintPanel", Border, PanelFill, 3f);
        Anchor(hint.outer, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1000f, 76f));
        var hintText = Txt(hint.inner, "Text", "", 28, Parchment, TextAlignmentOptions.Center, FontStyles.Bold, C, C, Vector2.zero, new Vector2(970f, 64f));
        var hintGroup = hint.outer.gameObject.AddComponent<CanvasGroup>();
        hintGroup.alpha = 0f;
        hintGroup.interactable = false;
        hintGroup.blocksRaycasts = false;

        string defaultKicker = DetectSectorKicker(manager.gameObject.scene);
        var introRoot = NewUI("IntroCard", cv);
        var introBg = AddImage(introRoot, Hex("120B07", 0.96f), false);
        introBg.raycastTarget = true;
        Stretch(Rect(introRoot));
        var introGroup = introRoot.AddComponent<CanvasGroup>();
        introGroup.alpha = 1f;
        introGroup.interactable = true;
        introGroup.blocksRaycasts = true;

        var introKicker = Txt(introRoot.transform, "Kicker", defaultKicker, 30, Gold, TextAlignmentOptions.Center, FontStyles.Bold, C, C, new Vector2(0f, 250f), new Vector2(1400f, 50f));
        introKicker.characterSpacing = 10f;
        var introTitle = Txt(introRoot.transform, "Title", "PEMUKIMAN", 130, Parchment, TextAlignmentOptions.Center, FontStyles.Bold, C, C, new Vector2(0f, 140f), new Vector2(1600f, 170f));
        introTitle.characterSpacing = 12f;
        var introBody = Txt(introRoot.transform, "Body", "", 36, Parchment, TextAlignmentOptions.Center, FontStyles.Normal, C, C, new Vector2(0f, -60f), new Vector2(1300f, 260f));
        var introPrompt = Txt(introRoot.transform, "Prompt", "Klik atau tekan tombol apa saja untuk mulai", 26, Gold, TextAlignmentOptions.Center, FontStyles.Bold, C, C, new Vector2(0f, -320f), new Vector2(1000f, 44f));

        var tutorial = Object.FindAnyObjectByType<TutorialHints>(FindObjectsInactive.Include);
        introRoot.SetActive(intro != null);

        // ================= SAMBUNGKAN KE SCRIPT =================
        SetRef(manager, "globalGaugeFill", globalFill);
        SetRef(manager, "globalGaugeText", globalText);
        SetRef(manager, "localGaugeFill", localFill);
        SetRef(manager, "localGaugeText", localText);
        SetRef(manager, "warningChip", warnGroup);
        SetRef(manager, "comboText", comboText);
        SetRef(manager, "badEndingPanel", beP);
        SetRef(manager, "badEndingStatsText", beStats);
        SetRef(manager, "localGameOverPanel", goPanel);
        SetRef(manager, "gameOverStatsText", goStats);

        SetRef(sweep, "promptRoot", prompt.outer);
        SetRef(sweep, "interactionText", promptText);
        SetRef(sweep, "sweepSlider", slider);
        SetRef(sweep, "progressText", progressText);
        SetRef(sweep, "sectorCompletePanel", vP);
        SetRef(sweep, "victoryStatsText", vStats);

        SetRef(manager, "buffText", buffText);

        var wave = Object.FindAnyObjectByType<PlagueWaveEvent>(FindObjectsInactive.Include);
        if (wave != null)
        {
            SetRef(wave, "bannerGroup", bannerGroup);
            SetRef(wave, "bannerText", bannerText);
            EditorUtility.SetDirty(wave);
        }

        if (tutorial != null)
        {
            SetRef(tutorial, "hintGroup", hintGroup);
            SetRef(tutorial, "hintText", hintText);
            EditorUtility.SetDirty(tutorial);
        }

        if (intro != null)
        {
            SetRef(intro, "cardGroup", introGroup);
            SetRef(intro, "kickerText", introKicker);
            SetRef(intro, "titleText", introTitle);
            SetRef(intro, "bodyText", introBody);
            SetRef(intro, "promptText", introPrompt);
            SetupIntroCardClick(introRoot.transform, intro);
            EditorUtility.SetDirty(intro);
        }

        EditorUtility.SetDirty(manager);
        EditorUtility.SetDirty(sweep);
        EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
        Undo.CollapseUndoOperations(undoGroup);
        Selection.activeGameObject = canvasGO;

        EditorUtility.DisplayDialog("Valtera",
            "UI berhasil dibuat di objek 'UI_Valtera'.\n\nTekan Ctrl+S untuk menyimpan scene, lalu tekan Play.\n(UI dan Canvas lama hanya dinonaktifkan / dicadangkan, bukan dihapus.)\n\n" +
            "Setelah Anda mempercantik UI ini, jangan pilih \"Bangun baru\" lagi. Pakai \"Pertahankan UI saya\" atau menu Valtera > Sambungkan UI Sektor.",
            "OK");
    }

    // =====================================================================
    //  SAMBUNGKAN TANPA MEMBANGUN ULANG
    // =====================================================================
    [MenuItem("Valtera/Sambungkan UI Sektor (tanpa membangun ulang)")]
    public static void ReconnectOnly()
    {
        var manager = Object.FindAnyObjectByType<ContaminationGaugeManager>();
        var sweep = Object.FindAnyObjectByType<PlayerSweep>();

        if (manager == null || sweep == null)
        {
            EditorUtility.DisplayDialog("Valtera",
                "Scene ini harus punya ContaminationGaugeManager dan PlayerSweep (di Player).\n\nBuka scene sektor dulu, lalu coba lagi.",
                "OK");
            return;
        }

        var ui = FindUiRoot(manager.gameObject.scene);

        if (ui == null)
        {
            EditorUtility.DisplayDialog("Valtera",
                "Tidak ada objek bernama 'UI_Valtera' di scene ini.\n\n" +
                "• Salin UI dari sektor lain (Ctrl+C lalu Ctrl+V di Hierarchy) atau seret prefab UI_Valtera ke scene ini, lalu jalankan menu ini lagi.\n" +
                "• Atau jalankan Valtera > Bangun UI Sektor untuk membuat UI baru.",
                "OK");
            return;
        }

        Reconnect(manager, sweep, ui);
    }

    static GameObject FindUiRoot(Scene scene)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root != null && root.name == "UI_Valtera")
                return root;
        }
        return null;
    }

    static Transform FindDeep(Transform root, string name)
    {
        if (root == null) return null;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == name) return t;
        }
        return null;
    }

    static T Comp<T>(Transform t) where T : Component
    {
        return t != null ? t.GetComponent<T>() : null;
    }

    static List<string> missingRefs;
    static int linkedRefs;

    static void Link(Object target, string field, Object value, string what)
    {
        if (target == null) return;

        if (value == null)
        {
            missingRefs.Add(what);
            return;
        }

        SetRef(target, field, value);
        linkedRefs++;
    }

    static T EnsureScriptObject<T>(string objectName) where T : Component
    {
        var found = Object.FindAnyObjectByType<T>(FindObjectsInactive.Include);
        if (found != null)
        {
            if (!found.gameObject.activeSelf && !IsBackupUiObject(found.transform))
            {
                Undo.RecordObject(found.gameObject, "Aktifkan " + objectName);
                found.gameObject.SetActive(true);
            }
            return found;
        }

        var g = new GameObject(objectName);
        Undo.RegisterCreatedObjectUndo(g, "Buat " + objectName);
        return Undo.AddComponent<T>(g);
    }

    static bool IsBackupUiObject(Transform t)
    {
        while (t != null)
        {
            if (t.name.StartsWith("UI_Valtera (cadangan"))
                return true;
            t = t.parent;
        }
        return false;
    }

    static string DetectSectorKicker(Scene scene)
    {
        string n = scene.name.ToLowerInvariant();
        if (n.Contains("3")) return "SEKTOR 3";
        if (n.Contains("2")) return "SEKTOR 2";
        return "SEKTOR 1";
    }

    /// <summary>
    /// Memastikan ada komponen IntroCard aktif di scene (termasuk saat menyalin UI dari Sektor 1 ke Sektor 2/3).
    /// </summary>
    static IntroCard EnsureActiveIntroCard(Scene scene, bool createIfMissing)
    {
        IntroCard found = null;
        foreach (var candidate in Object.FindObjectsByType<IntroCard>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (candidate == null || candidate.gameObject.scene != scene)
                continue;

            found = candidate;
            if (!IsBackupUiObject(candidate.transform))
                break;
        }

        if (found != null)
        {
            // Jika IntroCard sebelumnya menempel pada Canvas/UI lama yang akan dinonaktifkan, pindahkan ke objek mandiri.
            if (found.GetComponentInParent<Canvas>() != null)
            {
                var holder = new GameObject("IntroCardController");
                Undo.RegisterCreatedObjectUndo(holder, "Buat IntroCardController");
                var copy = Undo.AddComponent<IntroCard>(holder);
                EditorUtility.CopySerialized(found, copy);
                return copy;
            }

            if (!found.gameObject.activeSelf)
            {
                Undo.RecordObject(found.gameObject, "Aktifkan IntroCard");
                found.gameObject.SetActive(true);
            }

            return found;
        }

        if (!createIfMissing)
            return null;

        var g = new GameObject("IntroCardController");
        Undo.RegisterCreatedObjectUndo(g, "Buat IntroCardController");
        return Undo.AddComponent<IntroCard>(g);
    }

    /// <summary>
    /// Memasang Button + klik layar penuh pada IntroCard dan menyambungkannya ke method penutup di IntroCard.cs.
    /// </summary>
    static bool SetupIntroCardClick(Transform introRoot, IntroCard intro)
    {
        if (introRoot == null || intro == null)
            return false;

        var go = introRoot.gameObject;

        var img = go.GetComponent<Image>();
        if (img == null)
        {
            img = Undo.AddComponent<Image>(go);
            img.color = Hex("120B07", 0.96f);
        }
        if (!img.raycastTarget)
        {
            Undo.RecordObject(img, "Aktifkan Raycast IntroCard");
            img.raycastTarget = true;
        }

        var cg = go.GetComponent<CanvasGroup>();
        if (cg == null)
            cg = Undo.AddComponent<CanvasGroup>(go);

        Undo.RecordObject(cg, "Atur CanvasGroup IntroCard");
        cg.interactable = true;
        cg.blocksRaycasts = true;

        var btn = go.GetComponent<Button>();
        if (btn == null)
            btn = Undo.AddComponent<Button>(go);

        Undo.RecordObject(btn, "Sambungkan Klik IntroCard");
        btn.targetGraphic = img;
        btn.transition = Selectable.Transition.None;
        btn.interactable = true;

        UnityAction closeAction = FindIntroCloseAction(intro);
        if (closeAction == null)
            return false;

        for (int i = btn.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
        {
            var target = btn.onClick.GetPersistentTarget(i);
            if (target == null || target is IntroCard)
                UnityEventTools.RemovePersistentListener(btn.onClick, i);
        }

        UnityEventTools.AddPersistentListener(btn.onClick, closeAction);
        EditorUtility.SetDirty(btn);
        return true;
    }

    static UnityAction FindIntroCloseAction(IntroCard intro)
    {
        if (intro == null)
            return null;

        System.Type type = intro.GetType();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        string[] preferredNames =
        {
            "Dismiss", "Close", "Hide", "Skip", "StartSector",
            "Begin", "Continue", "OnClick", "HandleClick", "CloseCard", "HideCard"
        };

        for (int i = 0; i < preferredNames.Length; i++)
        {
            MethodInfo m = type.GetMethod(preferredNames[i], flags, null, System.Type.EmptyTypes, null);
            if (m != null && m.ReturnType == typeof(void))
            {
                var del = System.Delegate.CreateDelegate(typeof(UnityAction), intro, m, false) as UnityAction;
                if (del != null)
                    return del;
            }
        }

        var ignoredUnityMethods = new HashSet<string>
        {
            "Awake", "Start", "Update", "LateUpdate", "FixedUpdate",
            "OnEnable", "OnDisable", "OnDestroy", "OnValidate", "Reset"
        };

        foreach (MethodInfo m in type.GetMethods(flags))
        {
            if (m.DeclaringType != type || m.IsSpecialName)
                continue;
            if (m.ReturnType != typeof(void) || m.GetParameters().Length != 0)
                continue;
            if (ignoredUnityMethods.Contains(m.Name))
                continue;

            var del = System.Delegate.CreateDelegate(typeof(UnityAction), intro, m, false) as UnityAction;
            if (del != null)
                return del;
        }

        return null;
    }

    // Tombol tidak bisa diklik tanpa EventSystem yang memakai modul input yang tepat.
    static string EnsureEventSystem()
    {
        var es = Object.FindAnyObjectByType<EventSystem>();

        if (es == null)
        {
            var go = new GameObject("EventSystem", typeof(EventSystem));
            Undo.RegisterCreatedObjectUndo(go, "Buat EventSystem");
#if ENABLE_INPUT_SYSTEM
            var module = go.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
#else
            go.AddComponent<StandaloneInputModule>();
#endif
            return "EventSystem tidak ada di scene ini, jadi dibuat otomatis (tanpa ini tombol tidak bisa diklik).";
        }

#if ENABLE_INPUT_SYSTEM
        if (es.GetComponent<InputSystemUIInputModule>() == null)
        {
            var module = Undo.AddComponent<InputSystemUIInputModule>(es.gameObject);
            module.AssignDefaultActions();

            var legacy = es.GetComponent<StandaloneInputModule>();
            if (legacy != null)
                Undo.DestroyObjectImmediate(legacy);

            return "EventSystem memakai modul input lama (StandaloneInputModule) padahal project memakai Input System, sehingga tombol tidak bisa diklik. Sudah diganti.";
        }
#endif
        return null;
    }

    static void Rewire(Button b, UnityAction action)
    {
        Undo.RecordObject(b, "Sambungkan tombol");

        for (int i = b.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
        {
            var target = b.onClick.GetPersistentTarget(i);
            if (target == null || target is GameOverUI || target is SectorNavigation || target is PlayerSweep)
                UnityEventTools.RemovePersistentListener(b.onClick, i);
        }

        UnityEventTools.AddPersistentListener(b.onClick, action);
        EditorUtility.SetDirty(b);
    }

    static int WirePanel(Transform panel, (string key, UnityAction action)[] rules)
    {
        if (panel == null) return 0;

        int count = 0;

        foreach (var b in panel.GetComponentsInChildren<Button>(true))
        {
            string label = b.gameObject.name.ToLowerInvariant();

            foreach (var rule in rules)
            {
                if (!label.Contains(rule.key)) continue;

                Rewire(b, rule.action);
                count++;
                break;
            }
        }

        return count;
    }

    static void Reconnect(ContaminationGaugeManager manager, PlayerSweep sweep, GameObject uiRoot)
    {
        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();

        missingRefs = new List<string>();
        linkedRefs = 0;

        var fixes = new List<string>();

        var gameOver = EnsureScriptObject<GameOverUI>("GameOverUI");
        var nav = EnsureScriptObject<SectorNavigation>("SectorNavigation");

        string esNote = EnsureEventSystem();
        if (esNote != null) fixes.Add(esNote);

        // Canvas harus punya GraphicRaycaster.
        if (uiRoot.GetComponent<Canvas>() != null && uiRoot.GetComponent<GraphicRaycaster>() == null)
        {
            Undo.AddComponent<GraphicRaycaster>(uiRoot);
            fixes.Add("Canvas UI_Valtera tidak punya GraphicRaycaster (tombol tidak bisa diklik). Sudah ditambahkan.");
        }

        Transform ui = uiRoot.transform;

        var goPanel = FindDeep(ui, "GameOverPanel");
        var bePanel = FindDeep(ui, "BadEndingPanel");
        var vPanel = FindDeep(ui, "VictoryPanel");

        // ---- ContaminationGaugeManager ----
        var globalBar = FindDeep(ui, "GlobalBar");
        var localBar = FindDeep(ui, "LocalBar");

        Link(manager, "globalGaugeFill", Comp<Image>(FindDeep(globalBar, "Fill")), "GlobalBar > Fill (Image)");
        Link(manager, "globalGaugeText", Comp<TMP_Text>(FindDeep(ui, "GlobalValue")), "GlobalValue (teks)");
        Link(manager, "localGaugeFill", Comp<Image>(FindDeep(localBar, "Fill")), "LocalBar > Fill (Image)");
        Link(manager, "localGaugeText", Comp<TMP_Text>(FindDeep(ui, "LocalValue")), "LocalValue (teks)");
        Link(manager, "warningChip", Comp<CanvasGroup>(FindDeep(ui, "WarningChip")), "WarningChip (CanvasGroup)");
        Link(manager, "comboText", Comp<TMP_Text>(FindDeep(ui, "ComboText")), "ComboText (teks)");
        Link(manager, "buffText", Comp<TMP_Text>(FindDeep(ui, "BuffText")), "BuffText (teks)");
        Link(manager, "badEndingPanel", bePanel != null ? bePanel.gameObject : null, "BadEndingPanel");
        Link(manager, "badEndingStatsText", Comp<TMP_Text>(FindDeep(bePanel, "Stats")), "BadEndingPanel > Stats (teks)");
        Link(manager, "localGameOverPanel", goPanel != null ? goPanel.gameObject : null, "GameOverPanel");
        Link(manager, "gameOverStatsText", Comp<TMP_Text>(FindDeep(goPanel, "Stats")), "GameOverPanel > Stats (teks)");

        // ---- PlayerSweep ----
        var promptRoot = FindDeep(ui, "PromptRoot");
        Link(sweep, "promptRoot", Comp<RectTransform>(promptRoot), "PromptRoot");
        Link(sweep, "interactionText", Comp<TMP_Text>(FindDeep(promptRoot, "PromptText")), "PromptText (teks)");
        Link(sweep, "sweepSlider", Comp<Slider>(FindDeep(promptRoot, "SweepSlider")), "SweepSlider");
        Link(sweep, "progressText", Comp<TMP_Text>(FindDeep(ui, "ProgressText")), "ProgressText (teks)");
        Link(sweep, "sectorCompletePanel", vPanel != null ? vPanel.gameObject : null, "VictoryPanel");
        Link(sweep, "victoryStatsText", Comp<TMP_Text>(FindDeep(vPanel, "Stats")), "VictoryPanel > Stats (teks)");

        // ---- Opsional: gelombang wabah, tutorial, kartu intro ----
        var wave = Object.FindAnyObjectByType<PlagueWaveEvent>(FindObjectsInactive.Include);
        if (wave != null)
        {
            var banner = FindDeep(ui, "WaveBanner");
            Link(wave, "bannerGroup", Comp<CanvasGroup>(banner), "WaveBanner (CanvasGroup)");
            Link(wave, "bannerText", Comp<TMP_Text>(FindDeep(banner, "Text")), "WaveBanner > Text");
            EditorUtility.SetDirty(wave);
        }

        var tutorial = Object.FindAnyObjectByType<TutorialHints>(FindObjectsInactive.Include);
        if (tutorial != null)
        {
            var hint = FindDeep(ui, "HintPanel");
            Link(tutorial, "hintGroup", Comp<CanvasGroup>(hint), "HintPanel (CanvasGroup)");
            Link(tutorial, "hintText", Comp<TMP_Text>(FindDeep(hint, "Text")), "HintPanel > Text");
            EditorUtility.SetDirty(tutorial);
        }

        var introRoot = FindDeep(ui, "IntroCard");
        bool introUiWasActive = introRoot != null && introRoot.gameObject.activeSelf;
        var intro = EnsureActiveIntroCard(manager.gameObject.scene, introUiWasActive);

        if (intro != null && introRoot != null)
        {
            if (!introRoot.gameObject.activeSelf)
            {
                Undo.RecordObject(introRoot.gameObject, "Aktifkan IntroCard");
                introRoot.gameObject.SetActive(true);
            }

            Link(intro, "cardGroup", Comp<CanvasGroup>(introRoot), "IntroCard (CanvasGroup)");
            Link(intro, "kickerText", Comp<TMP_Text>(FindDeep(introRoot, "Kicker")), "IntroCard > Kicker");
            Link(intro, "titleText", Comp<TMP_Text>(FindDeep(introRoot, "Title")), "IntroCard > Title");
            Link(intro, "bodyText", Comp<TMP_Text>(FindDeep(introRoot, "Body")), "IntroCard > Body");
            Link(intro, "promptText", Comp<TMP_Text>(FindDeep(introRoot, "Prompt")), "IntroCard > Prompt");

            if (SetupIntroCardClick(introRoot, intro))
                fixes.Add("IntroCard disambungkan dengan tombol klik layar penuh dan EventSystem aktif.");

            EditorUtility.SetDirty(intro);
        }
        else if (introRoot != null && introRoot.gameObject.activeSelf)
        {
            Undo.RecordObject(introRoot.gameObject, "Nonaktifkan IntroCard");
            introRoot.gameObject.SetActive(false);
            fixes.Add("IntroCard di UI aktif padahal tidak ada script IntroCard di scene ini. Sudah dinonaktifkan.");
        }

        // ---- Tombol layar akhir (dikenali dari kata di namanya) ----
        int buttons = 0;

        buttons += WirePanel(goPanel, new (string, UnityAction)[]
        {
            ("awal", gameOver.RestartFromBeginning),
            ("sektor", gameOver.RetryCurrentSector),
            ("main", gameOver.BackToMainMenu),
            ("menu", gameOver.BackToMainMenu),
            ("exit", gameOver.ExitGame),
            ("keluar", gameOver.ExitGame),
        });

        buttons += WirePanel(bePanel, new (string, UnityAction)[]
        {
            ("awal", gameOver.RestartFromBeginning),
            ("main", gameOver.BackToMainMenu),
            ("menu", gameOver.BackToMainMenu),
            ("exit", gameOver.ExitGame),
            ("keluar", gameOver.ExitGame),
        });

        buttons += WirePanel(vPanel, new (string, UnityAction)[]
        {
            ("", nav.NextSector),
        });

        // Pastikan IntroCard berada tepat di bawah layar akhir agar tidak tertutup elemen HUD lain.
        if (introRoot != null && introRoot.parent == ui)
        {
            Undo.SetTransformParent(introRoot, ui, "Urutan IntroCard");
            introRoot.SetAsLastSibling();
        }

        // Layar akhir harus paling depan agar tidak tertutup elemen UI lain yang menahan klik.
        foreach (var p in new[] { goPanel, bePanel, vPanel })
        {
            if (p != null && p.parent == ui && p.GetSiblingIndex() != ui.childCount - 1)
            {
                Undo.SetTransformParent(p, ui, "Urutan layar akhir");
                p.SetAsLastSibling();
            }
        }

        EditorUtility.SetDirty(manager);
        EditorUtility.SetDirty(sweep);
        EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
        Undo.CollapseUndoOperations(undoGroup);
        Selection.activeGameObject = uiRoot;

        var report = new System.Text.StringBuilder();
        report.AppendLine("UI Anda TIDAK diubah. Hanya penyambungan yang diperbarui.");
        report.AppendLine();
        report.AppendLine("• " + linkedRefs + " referensi script tersambung");
        report.AppendLine("• " + buttons + " tombol layar akhir tersambung");

        if (fixes.Count > 0)
        {
            report.AppendLine();
            report.AppendLine("Diperbaiki otomatis:");
            foreach (var f in fixes) report.AppendLine("• " + f);
        }

        if (missingRefs.Count > 0)
        {
            report.AppendLine();
            report.AppendLine("Tidak ditemukan (nama objek diubah atau dihapus?):");
            foreach (var m in missingRefs) report.AppendLine("• " + m);
            report.AppendLine("Kembalikan nama objek itu, lalu jalankan menu ini lagi.");
        }

        report.AppendLine();
        report.AppendLine("Tekan Ctrl+S untuk menyimpan scene.");

        Debug.Log("[Valtera] " + report.ToString());
        EditorUtility.DisplayDialog("Sambungkan UI Sektor", report.ToString(), "OK");
    }

    // =====================================================================
    //  HELPER
    // =====================================================================
    static Color Hex(string hex, float alpha = 1f)
    {
        Color c;
        ColorUtility.TryParseHtmlString("#" + hex, out c);
        c.a = alpha;
        return c;
    }

    static TMP_FontAsset PickFont()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:TMP_FontAsset"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.Contains("TextMeshPro") || path.Contains("TextMesh Pro") ||
                path.Contains("LiberationSans") || path.StartsWith("Packages/"))
                continue;
            var f = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (f != null) return f;
        }
        return TMP_Settings.defaultFontAsset;
    }

    static GameObject NewUI(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.layer = LayerMask.NameToLayer("UI");
        return go;
    }

    static RectTransform Rect(GameObject go) { return (RectTransform)go.transform; }

    static void Anchor(RectTransform r, Vector2 min, Vector2 max, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        r.anchorMin = min;
        r.anchorMax = max;
        r.pivot = pivot;
        r.anchoredPosition = pos;
        r.sizeDelta = size;
    }

    static void Stretch(RectTransform r, float inset = 0f)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.pivot = C;
        r.offsetMin = new Vector2(inset, inset);
        r.offsetMax = new Vector2(-inset, -inset);
    }

    static Image AddImage(GameObject go, Color color, bool useSprite = true)
    {
        var img = go.AddComponent<Image>();
        if (useSprite && sprite != null)
        {
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
        }
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    static TMP_Text Txt(Transform parent, string name, string text, float size, Color color,
        TextAlignmentOptions align, FontStyles style, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 rectSize)
    {
        var go = NewUI(name, parent);
        var t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.fontStyle = style;
        t.raycastTarget = false;
        Anchor(Rect(go), anchor, anchor, pivot, pos, rectSize);
        return t;
    }

    static (RectTransform outer, RectTransform inner) BorderPanel(Transform parent, string name, Color border, Color fill, float thickness)
    {
        var outer = NewUI(name, parent);
        AddImage(outer, border);
        var inner = NewUI("Fill", outer.transform);
        AddImage(inner, fill);
        Stretch(Rect(inner), thickness);
        return (Rect(outer), Rect(inner));
    }

    static Image MakeBar(Transform parent, string name, Vector2 pos, Vector2 size, bool ticks)
    {
        var frame = NewUI(name, parent);
        AddImage(frame, Border);
        Anchor(Rect(frame), TL, TL, TL, pos, size);

        var back = NewUI("Back", frame.transform);
        AddImage(back, Dark);
        Stretch(Rect(back), 2f);

        var fillGO = NewUI("Fill", back.transform);
        var fill = fillGO.AddComponent<Image>();
        fill.sprite = sprite;
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        fill.fillAmount = 0.5f;
        fill.color = Gold;
        fill.raycastTarget = false;
        Stretch(Rect(fillGO));

        if (ticks)
        {
            foreach (float t in new[] { 0.25f, 0.5f, 0.75f })
            {
                var tick = NewUI("Tick" + (int)(t * 100), back.transform);
                AddImage(tick, Hex("F3E6C8", 0.4f), false);
                var r = Rect(tick);
                r.anchorMin = new Vector2(t, 0f);
                r.anchorMax = new Vector2(t, 1f);
                r.pivot = C;
                r.anchoredPosition = Vector2.zero;
                r.sizeDelta = new Vector2(2f, 0f);
            }
        }
        return fill;
    }

    static Slider MakeSlider(Transform parent, string name, Vector2 size)
    {
        var go = NewUI(name, parent);
        Anchor(Rect(go), C, C, C, Vector2.zero, size);

        var bg = NewUI("Background", go.transform);
        AddImage(bg, Dark);
        Stretch(Rect(bg));

        var area = NewUI("Fill Area", go.transform);
        Stretch(Rect(area), 3f);

        var fill = NewUI("Fill", area.transform);
        AddImage(fill, Gold);
        Stretch(Rect(fill));

        var s = go.AddComponent<Slider>();
        s.fillRect = Rect(fill);
        s.targetGraphic = null;
        s.direction = Slider.Direction.LeftToRight;
        s.minValue = 0f;
        s.maxValue = 1f;
        s.wholeNumbers = false;
        s.transition = Selectable.Transition.None;
        s.interactable = false;
        s.value = 0f;
        go.SetActive(false);
        return s;
    }

    static Button MakeButton(RectTransform parent, string label)
    {
        var go = NewUI("Btn_" + label, parent);
        var img = go.AddComponent<Image>();
        if (sprite != null) { img.sprite = sprite; img.type = Image.Type.Sliced; }
        img.color = BtnBrown;

        var outline = go.AddComponent<Outline>();
        outline.effectColor = Border;
        outline.effectDistance = new Vector2(2f, -2f);

        var b = go.AddComponent<Button>();
        b.targetGraphic = img;
        var cb = b.colors;
        cb.normalColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        cb.highlightedColor = Color.white;
        cb.selectedColor = Color.white;
        cb.pressedColor = new Color(0.6f, 0.6f, 0.6f, 1f);
        cb.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
        cb.colorMultiplier = 1f;
        cb.fadeDuration = 0.08f;
        b.colors = cb;

        var t = Txt(go.transform, "Text", label, 30, Parchment, TextAlignmentOptions.Center, FontStyles.Bold, C, C, Vector2.zero, Vector2.zero);
        Stretch(Rect(t.gameObject));
        return b;
    }

    static void Wire(Button b, UnityAction action)
    {
        UnityEventTools.AddPersistentListener(b.onClick, action);
    }

    static GameObject EndPanel(Transform parent, string name, Color overlay, string kicker, string title, Color titleColor,
        string subtitle, out TMP_Text stats, out RectTransform buttonArea, Vector2 areaSize, Vector2 areaPos, int columns)
    {
        var root = NewUI(name, parent);
        AddImage(root, overlay, false).raycastTarget = true;
        Stretch(Rect(root));
        root.AddComponent<CanvasGroup>();

        Txt(root.transform, "Kicker", kicker, 30, Gold, TextAlignmentOptions.Center, FontStyles.Bold, C, C, new Vector2(0f, 300f), new Vector2(1400f, 50f)).characterSpacing = 10f;
        var tt = Txt(root.transform, "Title", title, 140, titleColor, TextAlignmentOptions.Center, FontStyles.Bold, C, C, new Vector2(0f, 190f), new Vector2(1600f, 180f));
        tt.characterSpacing = 12f;
        Txt(root.transform, "Subtitle", subtitle, 34, Parchment, TextAlignmentOptions.Center, FontStyles.Normal, C, C, new Vector2(0f, 70f), new Vector2(1500f, 60f));
        stats = Txt(root.transform, "Stats", "", 28, Gold, TextAlignmentOptions.Center, FontStyles.Bold, C, C, new Vector2(0f, 0f), new Vector2(1500f, 50f));

        var area = NewUI("Buttons", root.transform);
        Anchor(Rect(area), C, C, C, areaPos, areaSize);
        var grid = area.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(columns == 2 ? 420f : areaSize.x, 72f);
        grid.spacing = new Vector2(24f, 24f);
        grid.childAlignment = TextAnchor.MiddleCenter;
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = columns;
        buttonArea = Rect(area);
        return root;
    }

    static void SetRef(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        var p = so.FindProperty(field);
        if (p == null)
        {
            Debug.LogWarning("[Valtera] Field '" + field + "' tidak ditemukan di " + target.GetType().Name + ". Pastikan script terbaru sudah dipasang.");
            return;
        }
        p.objectReferenceValue = value;
        so.ApplyModifiedProperties();
    }
}
