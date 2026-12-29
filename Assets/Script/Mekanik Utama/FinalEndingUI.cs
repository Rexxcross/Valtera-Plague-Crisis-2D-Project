using System.Collections;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

/// <summary>
/// UI khusus berakhirnya permainan (Tamat / Good Ending) untuk Sektor 3 (sektor terakhir).
/// Menampilkan tombol "Lihat Leaderboard" untuk melihat peringkat waktu seluruh sektor.
/// </summary>
public class FinalEndingUI : MonoBehaviour
{
    // Palet warna selaras dengan ValteraUIBuilder.
    private static readonly Color BackdropColor = Hex("120B07", 0.98f);
    private static readonly Color PanelFill = Hex("2A1810", 0.98f);
    private static readonly Color InnerBoxFill = Hex("1B0F0A", 0.95f);
    private static readonly Color BorderGold = Hex("C9A15A");
    private static readonly Color TitleGold = Hex("E0B84A");
    private static readonly Color Parchment = Hex("F3E6C8");
    private static readonly Color BtnBrown = Hex("8A4A2C");

    [Header("Pengaturan Sektor Terakhir")]
    [Tooltip("Kata kunci nama scene sektor terakhir (mis. '3' untuk Scn_Sector3).")]
    [SerializeField] private string finalSectorKeyword = "3";

    [Tooltip("Jika dicentang, toko skill dibuka dulu sebelum layar tamat muncul.")]
    [SerializeField] private bool openShopBeforeEnding = false;

    [Tooltip("Durasi animasi fade-in layar tamat.")]
    [SerializeField, Min(0.05f)] private float fadeDuration = 0.35f;

    [Header("Referensi UI (Kosongkan agar otomatis)")]
    [SerializeField] private GameObject endingPanel;
    [SerializeField] private CanvasGroup panelGroup;
    [SerializeField] private TMP_Text kickerText;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text epilogueText;
    [SerializeField] private TMP_Text summaryText;
    [SerializeField] private TMP_Text statsText;
    [SerializeField] private Button leaderboardButton;
    [SerializeField] private TMP_Text leaderboardLabel;

    private ContaminationGaugeManager gaugeManager;
    private PlayerSweep playerSweep;
    private TrapShopUI trapShopUI;

    private GameObject standardVictoryPanel;
    private TMP_Text standardVictoryStats;
    private GameObject waveBannerObj;
    private GameObject warningChipObj;

    private string cachedVictoryStats = "";
    private bool endingShown;
    private bool buttonsWired;

    public bool IsEndingShown => endingShown;

    private void Awake()
    {
        if (!IsFinalSector())
        {
            enabled = false;
            return;
        }

        if (endingPanel == null)
        {
            Transform existing = FindPanelInScene("FinalEndingPanel");
            if (existing != null)
                endingPanel = existing.gameObject;
        }

        if (endingPanel != null)
        {
            BindExistingReferences();
            endingPanel.SetActive(false);
        }
    }

    private void Start()
    {
        gaugeManager = FindAnyObjectByType<ContaminationGaugeManager>();
        playerSweep = FindAnyObjectByType<PlayerSweep>();
        trapShopUI = FindAnyObjectByType<TrapShopUI>(FindObjectsInactive.Include);

        ResolveValteraUiReferences();
    }

    private void OnEnable()
    {
        GameSettings.LanguageChanged += RefreshTexts;
    }

    private void OnDisable()
    {
        GameSettings.LanguageChanged -= RefreshTexts;
    }

    private void LateUpdate()
    {
        if (gaugeManager != null && gaugeManager.IsGameOver)
            return;

        if (!endingShown)
        {
            bool victoryTriggeredBySweep = standardVictoryPanel != null && standardVictoryPanel.activeSelf;
            bool victoryTriggeredByCount = SweepableArea.TotalCount > 0 &&
                                           SweepableArea.CleanedCount >= SweepableArea.TotalCount;

            if (!victoryTriggeredBySweep && !victoryTriggeredByCount)
                return;

            if (standardVictoryStats != null && !string.IsNullOrWhiteSpace(standardVictoryStats.text))
                cachedVictoryStats = standardVictoryStats.text;

            if (standardVictoryPanel != null && standardVictoryPanel.activeSelf)
                standardVictoryPanel.SetActive(false);

            if (openShopBeforeEnding && trapShopUI != null && trapShopUI.panel != null && trapShopUI.panel.activeSelf)
                return;

            ShowEnding();
            return;
        }

        if (standardVictoryPanel != null && standardVictoryPanel.activeSelf)
            standardVictoryPanel.SetActive(false);

        if (waveBannerObj != null && waveBannerObj.activeSelf)
            waveBannerObj.SetActive(false);

        if (warningChipObj != null && warningChipObj.activeSelf)
            warningChipObj.SetActive(false);

        if (!openShopBeforeEnding && trapShopUI != null && trapShopUI.panel != null && trapShopUI.panel.activeSelf)
            trapShopUI.panel.SetActive(false);
    }

    /// <summary>Menampilkan UI akhir permainan (Tamat) dan menyimpan catatan waktu ke Leaderboard.</summary>
    public void ShowEnding()
    {
        if (endingShown)
            return;

        endingShown = true;

        float s3Time = gaugeManager != null ? gaugeManager.ElapsedTime : 0f;
        int s3Stars = gaugeManager != null ? gaugeManager.CalculateStars() : 0;
        SectorLeaderboard.SubmitCurrentRun(s3Time, s3Stars);

        if (endingPanel == null)
            BuildRuntimeEndingUI();

        WireButtons();

        if (standardVictoryPanel != null)
            standardVictoryPanel.SetActive(false);

        if (waveBannerObj != null)
            waveBannerObj.SetActive(false);

        if (warningChipObj != null)
            warningChipObj.SetActive(false);

        if (!openShopBeforeEnding && trapShopUI != null && trapShopUI.panel != null)
            trapShopUI.panel.SetActive(false);

        Time.timeScale = 0f;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        endingPanel.SetActive(true);
        endingPanel.transform.SetAsLastSibling();

        Canvas parentCanvas = endingPanel.GetComponentInParent<Canvas>();
        if (parentCanvas != null && parentCanvas.sortingOrder < 150)
            parentCanvas.sortingOrder = 150;

        RefreshTexts();

        StopAllCoroutines();
        StartCoroutine(FadeInRoutine());

        if (EventSystem.current != null && leaderboardButton != null)
            EventSystem.current.SetSelectedGameObject(leaderboardButton.gameObject);
    }

    private IEnumerator FadeInRoutine()
    {
        if (panelGroup == null)
            yield break;

        panelGroup.alpha = 0f;
        panelGroup.interactable = false;
        panelGroup.blocksRaycasts = true;

        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            panelGroup.alpha = Mathf.Clamp01(elapsed / fadeDuration);
            yield return null;
        }

        panelGroup.alpha = 1f;
        panelGroup.interactable = true;
    }

    private void RefreshTexts()
    {
        if (endingPanel == null)
            return;

        if (kickerText != null)
            kickerText.text = GameSettings.Tr(
                "KERAJAAN VALTERA  ·  MISI SELESAI",
                "KINGDOM OF VALTERA  ·  MISSION COMPLETE");

        if (titleText != null)
            titleText.text = GameSettings.Tr("VALTERA PULIH", "VALTERA RESTORED");

        if (epilogueText != null)
            epilogueText.text = GameSettings.Tr(
                "Seluruh sektor telah dibersihkan dari sumber wabah.\nBerkat ketekunanmu, udara Valtera kembali segar dan warga dapat hidup dengan tenang.",
                "All sectors have been cleansed of the plague.\nThanks to your perseverance, Valtera's air is fresh once more and its citizens can live in peace.");

        if (summaryText != null)
            summaryText.text = GameSettings.Tr(
                "SELURUH SEKTOR BERSIH (1 – 3)  ·  PERMAINAN SELESAI",
                "ALL SECTORS CLEANSED (1 – 3)  ·  GAME COMPLETE");

        if (statsText != null)
        {
            float totalRunTime = SectorLeaderboard.GetCurrentRunTotalTime();
            string totalTimeText = totalRunTime > 0f
                ? GameSettings.Tr("Total Waktu: ", "Total Time: ") + SectorLeaderboard.FormatTime(totalRunTime) + "   ·   "
                : "";

            string baseStats = !string.IsNullOrWhiteSpace(cachedVictoryStats)
                ? cachedVictoryStats
                : (standardVictoryStats != null && !string.IsNullOrWhiteSpace(standardVictoryStats.text)
                    ? standardVictoryStats.text
                    : GameSettings.Tr("Semua Kotoran Bersih", "All Dirt Cleansed"));

            statsText.text = totalTimeText + baseStats + "   ·   " +
                             GameSettings.Tr("Total Koin: ", "Total Coins: ") +
                             TrapProgress.Coins;
        }

        if (leaderboardLabel != null)
            leaderboardLabel.text = GameSettings.Tr("Lihat Leaderboard", "View Leaderboard");
    }

    // =====================================
    // AKSI TOMBOL LIHAT LEADERBOARD
    // =====================================

    private void WireButtons()
    {
        if (buttonsWired)
            return;

        buttonsWired = true;

        if (leaderboardButton != null)
        {
            leaderboardButton.onClick.RemoveAllListeners();
            leaderboardButton.onClick.AddListener(OnClickViewLeaderboard);
        }
    }

    private void OnClickViewLeaderboard()
    {
        float s3Time = gaugeManager != null ? gaugeManager.ElapsedTime : 0f;
        int s3Stars = gaugeManager != null ? gaugeManager.CalculateStars() : 0;
        SectorLeaderboard.OpenLeaderboard(endingPanel, s3Time, s3Stars);
    }

    // =====================================
    // DETEKSI & PENCARIAN REFERENSI UI_VALTERA
    // =====================================

    private void ResolveValteraUiReferences()
    {
        if (playerSweep != null)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            System.Type sweepType = playerSweep.GetType();

            FieldInfo panelField = sweepType.GetField("sectorCompletePanel", flags);
            if (panelField != null)
            {
                object val = panelField.GetValue(playerSweep);
                if (val is GameObject go)
                    standardVictoryPanel = go;
                else if (val is Component comp)
                    standardVictoryPanel = comp.gameObject;
            }

            FieldInfo statsField = sweepType.GetField("victoryStatsText", flags);
            if (statsField != null)
                standardVictoryStats = statsField.GetValue(playerSweep) as TMP_Text;
        }

        if (standardVictoryPanel == null)
        {
            Transform vPanel = FindPanelInScene("VictoryPanel");
            if (vPanel != null)
                standardVictoryPanel = vPanel.gameObject;
        }

        if (standardVictoryStats == null && standardVictoryPanel != null)
        {
            Transform s = standardVictoryPanel.transform.Find("Stats");
            if (s != null)
                standardVictoryStats = s.GetComponent<TMP_Text>();
        }

        Transform banner = FindPanelInScene("WaveBanner");
        if (banner != null)
            waveBannerObj = banner.gameObject;

        Transform warn = FindPanelInScene("WarningChip");
        if (warn != null)
            warningChipObj = warn.gameObject;
    }

    private bool IsFinalSector()
    {
        if (string.IsNullOrWhiteSpace(finalSectorKeyword))
            return true;

        string sceneName = gameObject.scene.name;
        return !string.IsNullOrEmpty(sceneName) &&
               sceneName.IndexOf(finalSectorKeyword.Trim(), System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private Transform FindPanelInScene(string objectName)
    {
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
        {
            if (root == null)
                continue;

            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == objectName)
                    return t;
            }
        }
        return null;
    }

    private void BindExistingReferences()
    {
        if (endingPanel == null)
            return;

        Transform root = endingPanel.transform;

        if (panelGroup == null)
            panelGroup = endingPanel.GetComponent<CanvasGroup>();

        if (kickerText == null) kickerText = FindChildText(root, "Kicker");
        if (titleText == null) titleText = FindChildText(root, "Title");
        if (epilogueText == null) epilogueText = FindChildText(root, "Epilogue");
        if (summaryText == null) summaryText = FindChildText(root, "Summary");
        if (statsText == null) statsText = FindChildText(root, "Stats");

        Button oldRestart = FindChildButton(root, "Btn_Restart");
        if (oldRestart != null)
            oldRestart.gameObject.SetActive(false);

        Button oldMainMenu = FindChildButton(root, "Btn_MainMenu");
        if (oldMainMenu != null)
            oldMainMenu.gameObject.SetActive(false);

        if (leaderboardButton == null)
            leaderboardButton = FindChildButton(root, "Btn_Leaderboard");

        if (leaderboardButton == null)
        {
            leaderboardButton = FindChildButton(root, "Btn_Exit");
            if (leaderboardButton != null)
                leaderboardButton.gameObject.name = "Btn_Leaderboard";
        }

        if (leaderboardButton != null && leaderboardButton.transform.parent is RectTransform btnRowRect)
            btnRowRect.sizeDelta = new Vector2(440f, btnRowRect.sizeDelta.y);

        if (leaderboardLabel == null && leaderboardButton != null)
            leaderboardLabel = leaderboardButton.GetComponentInChildren<TMP_Text>(true);
    }

    private static TMP_Text FindChildText(Transform root, string childName)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == childName)
                return t.GetComponent<TMP_Text>();
        }
        return null;
    }

    private static Button FindChildButton(Transform root, string childName)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == childName)
                return t.GetComponent<Button>();
        }
        return null;
    }

    // =====================================
    // PEMBANGUN UI OTOMATIS (SELARAS VALTERA)
    // =====================================

    private void BuildRuntimeEndingUI()
    {
        Transform targetCanvas = FindOrCreateTargetCanvas();
        TMP_FontAsset sharedFont = FindExistingFont(targetCanvas);
        Sprite sharedSprite = FindExistingButtonSprite(targetCanvas);

        endingPanel = CreateEndingHierarchy(
            targetCanvas,
            sharedFont,
            sharedSprite,
            out panelGroup,
            out kickerText,
            out titleText,
            out epilogueText,
            out summaryText,
            out statsText,
            out leaderboardButton,
            out leaderboardLabel);
    }

    private Transform FindOrCreateTargetCanvas()
    {
        Transform existingUi = FindPanelInScene("UI_Valtera");
        if (existingUi != null && existingUi.GetComponent<Canvas>() != null)
            return existingUi;

        GameObject canvasGo = new GameObject("UI_FinalEnding",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.layer = LayerMask.NameToLayer("UI");

        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 150;

        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        return canvasGo.transform;
    }

    private static TMP_FontAsset FindExistingFont(Transform root)
    {
        if (root != null)
        {
            TMP_Text sample = root.GetComponentInChildren<TMP_Text>(true);
            if (sample != null && sample.font != null)
                return sample.font;
        }
        return TMP_Settings.defaultFontAsset;
    }

    private static Sprite FindExistingButtonSprite(Transform root)
    {
        if (root != null)
        {
            Button sample = root.GetComponentInChildren<Button>(true);
            if (sample != null && sample.targetGraphic is Image img && img.sprite != null)
                return img.sprite;
        }
        return null;
    }

    private static GameObject CreateEndingHierarchy(
        Transform parent,
        TMP_FontAsset font,
        Sprite uiSprite,
        out CanvasGroup group,
        out TMP_Text kicker,
        out TMP_Text title,
        out TMP_Text epilogue,
        out TMP_Text summary,
        out TMP_Text stats,
        out Button btnLeaderboard,
        out TMP_Text lblLeaderboard)
    {
        Vector2 center = new Vector2(0.5f, 0.5f);

        GameObject root = NewUI("FinalEndingPanel", parent);
        Image backdrop = AddImage(root, BackdropColor, null, false);
        backdrop.raycastTarget = true;
        Stretch(Rect(root), 0f);

        group = root.AddComponent<CanvasGroup>();
        group.alpha = 1f;

        GameObject outerFrame = NewUI("CardFrame", root.transform);
        AddImage(outerFrame, BorderGold, uiSprite, true);
        Anchor(Rect(outerFrame), center, new Vector2(0f, 10f), new Vector2(1060f, 740f));

        GameObject innerCard = NewUI("CardFill", outerFrame.transform);
        AddImage(innerCard, PanelFill, uiSprite, true);
        Stretch(Rect(innerCard), 4f);

        GameObject innerLine = NewUI("InnerBorder", innerCard.transform);
        AddImage(innerLine, Hex("C9A15A", 0.35f), uiSprite, true);
        Stretch(Rect(innerLine), 14f);

        GameObject contentBox = NewUI("Content", innerLine.transform);
        AddImage(contentBox, PanelFill, uiSprite, true);
        Stretch(Rect(contentBox), 2f);

        Transform c = contentBox.transform;

        kicker = MakeText(c, "Kicker", "KERAJAAN VALTERA  ·  MISI SELESAI", 26f, TitleGold,
            FontStyles.Bold, new Vector2(0f, 265f), new Vector2(920f, 44f), font);
        kicker.characterSpacing = 8f;

        title = MakeText(c, "Title", "VALTERA PULIH", 86f, TitleGold,
            FontStyles.Bold, new Vector2(0f, 185f), new Vector2(960f, 110f), font);
        title.characterSpacing = 10f;

        GameObject divider = NewUI("Divider", c);
        AddImage(divider, Hex("C9A15A", 0.65f), null, false);
        Anchor(Rect(divider), center, new Vector2(0f, 115f), new Vector2(680f, 2f));

        epilogue = MakeText(c, "Epilogue",
            "Seluruh sektor telah dibersihkan dari sumber wabah.\nBerkat ketekunanmu, udara Valtera kembali segar dan warga dapat hidup dengan tenang.",
            28f, Parchment, FontStyles.Normal, new Vector2(0f, 25f), new Vector2(880f, 140f), font);

        GameObject statsFrame = NewUI("StatsBox", c);
        AddImage(statsFrame, Hex("C9A15A", 0.55f), uiSprite, true);
        Anchor(Rect(statsFrame), center, new Vector2(0f, -115f), new Vector2(920f, 108f));

        GameObject statsFill = NewUI("Fill", statsFrame.transform);
        AddImage(statsFill, InnerBoxFill, uiSprite, true);
        Stretch(Rect(statsFill), 2f);

        summary = MakeText(statsFill.transform, "Summary",
            "SELURUH SEKTOR BERSIH (1 – 3)  ·  PERMAINAN SELESAI",
            22f, TitleGold, FontStyles.Bold, new Vector2(0f, 22f), new Vector2(880f, 36f), font);

        stats = MakeText(statsFill.transform, "Stats",
            "Total Waktu: 00:00.00   ·   Kotoran bersih 0/0   ·   Total Koin: 0",
            23f, Parchment, FontStyles.Bold, new Vector2(0f, -18f), new Vector2(880f, 40f), font);

        // Tombol Lihat Leaderboard di tengah bawah kartu.
        GameObject btnRow = NewUI("Buttons", c);
        Anchor(Rect(btnRow), center, new Vector2(0f, -245f), new Vector2(440f, 76f));

        HorizontalLayoutGroup layout = btnRow.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 0f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = true;

        btnLeaderboard = MakeButton(btnRow.transform, "Btn_Leaderboard", "Lihat Leaderboard", font, uiSprite, out lblLeaderboard);

        return root;
    }

    private static GameObject NewUI(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.layer = LayerMask.NameToLayer("UI");
        return go;
    }

    private static RectTransform Rect(GameObject go) => (RectTransform)go.transform;

    private static void Anchor(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        r.anchorMin = anchor;
        r.anchorMax = anchor;
        r.pivot = anchor;
        r.anchoredPosition = pos;
        r.sizeDelta = size;
    }

    private static void Stretch(RectTransform r, float inset)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.pivot = new Vector2(0.5f, 0.5f);
        r.offsetMin = new Vector2(inset, inset);
        r.offsetMax = new Vector2(-inset, -inset);
    }

    private static Image AddImage(GameObject go, Color color, Sprite sprite, bool sliced)
    {
        Image img = go.AddComponent<Image>();
        if (sprite != null)
        {
            img.sprite = sprite;
            img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
        }
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static TMP_Text MakeText(Transform parent, string name, string text, float size,
        Color color, FontStyles style, Vector2 pos, Vector2 rectSize, TMP_FontAsset font)
    {
        GameObject go = NewUI(name, parent);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (font != null)
            t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.fontStyle = style;
        t.raycastTarget = false;
        Anchor(Rect(go), new Vector2(0.5f, 0.5f), pos, rectSize);
        return t;
    }

    private static Button MakeButton(Transform parent, string name, string label,
        TMP_FontAsset font, Sprite sprite, out TMP_Text textComp)
    {
        GameObject go = NewUI(name, parent);
        Image img = go.AddComponent<Image>();
        if (sprite != null)
        {
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
        }
        img.color = BtnBrown;
        img.raycastTarget = true;

        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = BorderGold;
        outline.effectDistance = new Vector2(2f, -2f);

        Button btn = go.AddComponent<Button>();
        btn.targetGraphic = img;

        ColorBlock cb = btn.colors;
        cb.normalColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        cb.highlightedColor = Color.white;
        cb.selectedColor = Color.white;
        cb.pressedColor = new Color(0.65f, 0.65f, 0.65f, 1f);
        cb.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
        cb.colorMultiplier = 1f;
        cb.fadeDuration = 0.08f;
        btn.colors = cb;

        textComp = MakeText(go.transform, "Text", label, 28f, Parchment,
            FontStyles.Bold, Vector2.zero, Vector2.zero, font);
        Stretch(Rect(textComp.gameObject), 8f);

        return btn;
    }

    private static Color Hex(string hex, float alpha = 1f)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out Color c);
        c.a = alpha;
        return c;
    }

#if UNITY_EDITOR
    [MenuItem("Valtera/Pasang UI Tamat (Sektor 3)")]
    private static void SetupFinalEndingInEditor()
    {
        Scene activeScene = SceneManager.GetActiveScene();

        FinalEndingUI controller = FindAnyObjectByType<FinalEndingUI>(FindObjectsInactive.Include);
        if (controller == null)
        {
            GameObject holder = new GameObject("FinalEndingController");
            Undo.RegisterCreatedObjectUndo(holder, "Buat FinalEndingController");
            controller = Undo.AddComponent<FinalEndingUI>(holder);
        }

        Transform canvasTransform = null;
        foreach (GameObject root in activeScene.GetRootGameObjects())
        {
            if (root != null && root.name == "UI_Valtera" && root.GetComponent<Canvas>() != null)
            {
                canvasTransform = root.transform;
                break;
            }
        }

        if (canvasTransform == null)
            canvasTransform = controller.FindOrCreateTargetCanvas();

        Transform oldPanel = null;
        foreach (Transform t in canvasTransform.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "FinalEndingPanel")
            {
                oldPanel = t;
                break;
            }
        }

        if (oldPanel != null)
            Undo.DestroyObjectImmediate(oldPanel.gameObject);

        TMP_FontAsset font = FindExistingFont(canvasTransform);
        Sprite sprite = FindExistingButtonSprite(canvasTransform);

        GameObject panel = CreateEndingHierarchy(
            canvasTransform,
            font,
            sprite,
            out controller.panelGroup,
            out controller.kickerText,
            out controller.titleText,
            out controller.epilogueText,
            out controller.summaryText,
            out controller.statsText,
            out controller.leaderboardButton,
            out controller.leaderboardLabel);

        Undo.RegisterCreatedObjectUndo(panel, "Buat FinalEndingPanel");
        controller.endingPanel = panel;
        panel.SetActive(false);

        EditorUtility.SetDirty(controller);
        EditorSceneManager.MarkSceneDirty(activeScene);
        Selection.activeGameObject = panel;

        EditorUtility.DisplayDialog("Valtera",
            "UI Tamat ('FinalEndingPanel') berhasil diperbarui dengan tombol Lihat Leaderboard.\n\n" +
            "• Tekan Ctrl+S untuk menyimpan scene.",
            "OK");
    }
#endif
}
