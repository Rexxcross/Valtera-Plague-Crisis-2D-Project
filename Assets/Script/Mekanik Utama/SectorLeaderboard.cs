using System;
using System.Collections.Generic;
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
/// Menyimpan catatan waktu tiap sektor (Sektor 1 - 3) dan menampilkan
/// Leaderboard berdasarkan total waktu tercepat dari semua sektor.
/// Pasang langsung di scene lewat menu: Valtera > Pasang UI Leaderboard.
/// </summary>
public class SectorLeaderboard : MonoBehaviour
{
    private const string BoardStorageKey = "Valtera.Leaderboard.V1";
    private const string RunS1Key = "Valtera.CurrentRun.S1";
    private const string RunS2Key = "Valtera.CurrentRun.S2";
    private const string RunS3Key = "Valtera.CurrentRun.S3";
    private const string RunHasS1Key = "Valtera.CurrentRun.HasS1";
    private const string RunHasS2Key = "Valtera.CurrentRun.HasS2";
    private const string RunHasS3Key = "Valtera.CurrentRun.HasS3";
    private const string RunStarsKey = "Valtera.CurrentRun.Stars";
    private const string RunSubmittedKey = "Valtera.CurrentRun.Submitted";
    private const string RunCounterKey = "Valtera.Leaderboard.RunCounter";
    private const int MaxEntries = 10;

    // Palet warna selaras dengan UI Valtera.
    private static readonly Color BackdropColor = Hex("120B07", 0.96f);
    private static readonly Color PanelFill = Hex("2A1810", 0.98f);
    private static readonly Color HeaderRowFill = Hex("1B0F0A", 0.96f);
    private static readonly Color RowEvenFill = Hex("22130C", 0.92f);
    private static readonly Color RowOddFill = Hex("2E1A11", 0.92f);
    private static readonly Color RowHighlightFill = Hex("462A14", 0.98f);
    private static readonly Color BorderGold = Hex("C9A15A");
    private static readonly Color TitleGold = Hex("E0B84A");
    private static readonly Color SilverRank = Hex("D8DEE9");
    private static readonly Color BronzeRank = Hex("D68A4A");
    private static readonly Color Parchment = Hex("F3E6C8");
    private static readonly Color MutedParchment = Hex("CBB994");
    private static readonly Color BtnBrown = Hex("8A4A2C");

    [Serializable]
    public class LeaderboardEntry
    {
        public string entryId;
        public string runLabel;
        public string recordedDate;
        public float sector1Time;
        public float sector2Time;
        public float sector3Time;
        public bool hasSector1;
        public bool hasSector2;
        public bool hasSector3;
        public float totalTime;
        public int totalStars;
        public int coins;

        public int CompletedSectorCount =>
            (hasSector1 ? 1 : 0) + (hasSector2 ? 1 : 0) + (hasSector3 ? 1 : 0);
    }

    [Serializable]
    private class LeaderboardData
    {
        public List<LeaderboardEntry> entries = new List<LeaderboardEntry>();
    }

    private static SectorLeaderboard instance;
    private static string lastSubmittedEntryId = "";

    [Header("Referensi UI Leaderboard (Kosongkan agar otomatis)")]
    [SerializeField] private GameObject boardPanel;
    [SerializeField] private TMP_Text kickerText;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text subtitleText;
    [SerializeField] private TMP_Text colRankText;
    [SerializeField] private TMP_Text colPlayerText;
    [SerializeField] private TMP_Text colSectorsText;
    [SerializeField] private TMP_Text colTotalText;
    [SerializeField] private TMP_Text emptyText;
    [SerializeField] private RectTransform listContent;
    [SerializeField] private RectTransform buttonRowRect;
    [SerializeField] private Button backButton;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private Button exitButton;
    [SerializeField] private TMP_Text backLabel;
    [SerializeField] private TMP_Text mainMenuLabel;
    [SerializeField] private TMP_Text exitLabel;

    private TMP_FontAsset cachedFont;
    private GameObject returnTargetPanel;
    private GameOverUI gameOverUI;
    private bool openedFromMainMenu;
    private bool buttonsWired;

    // =====================================
    // API STATIS UNTUK PENCATATAN WAKTU
    // =====================================

    /// <summary>Dipanggil saat mulai permainan baru / "Ulang dari Awal".</summary>
    public static void ResetCurrentRun()
    {
        PlayerPrefs.DeleteKey(RunS1Key);
        PlayerPrefs.DeleteKey(RunS2Key);
        PlayerPrefs.DeleteKey(RunS3Key);
        PlayerPrefs.DeleteKey(RunHasS1Key);
        PlayerPrefs.DeleteKey(RunHasS2Key);
        PlayerPrefs.DeleteKey(RunHasS3Key);
        PlayerPrefs.DeleteKey(RunStarsKey);
        PlayerPrefs.DeleteKey(RunSubmittedKey);
        PlayerPrefs.Save();
        lastSubmittedEntryId = "";
    }

    /// <summary>Mencatat waktu penyelesaian satu sektor berdasarkan nama scene.</summary>
    public static void RecordSectorTime(string sceneName, float elapsedSeconds, int stars = 0, int coins = 0)
    {
        int sectorIndex = DetectSectorNumber(sceneName);
        if (sectorIndex < 1 || sectorIndex > 3)
            return;

        float cleanTime = Mathf.Max(0.01f, elapsedSeconds);

        if (sectorIndex == 1)
        {
            PlayerPrefs.SetFloat(RunS1Key, cleanTime);
            PlayerPrefs.SetInt(RunHasS1Key, 1);
            PlayerPrefs.DeleteKey(RunS2Key);
            PlayerPrefs.DeleteKey(RunS3Key);
            PlayerPrefs.DeleteKey(RunHasS2Key);
            PlayerPrefs.DeleteKey(RunHasS3Key);
            PlayerPrefs.DeleteKey(RunSubmittedKey);
            PlayerPrefs.SetInt(RunStarsKey, Mathf.Max(0, stars));
        }
        else if (sectorIndex == 2)
        {
            PlayerPrefs.SetFloat(RunS2Key, cleanTime);
            PlayerPrefs.SetInt(RunHasS2Key, 1);
            PlayerPrefs.DeleteKey(RunS3Key);
            PlayerPrefs.DeleteKey(RunHasS3Key);
            PlayerPrefs.DeleteKey(RunSubmittedKey);

            int prevStars = PlayerPrefs.GetInt(RunStarsKey, 0);
            PlayerPrefs.SetInt(RunStarsKey, prevStars + Mathf.Max(0, stars));
        }
        else
        {
            PlayerPrefs.SetFloat(RunS3Key, cleanTime);
            PlayerPrefs.SetInt(RunHasS3Key, 1);

            int prevStars = PlayerPrefs.GetInt(RunStarsKey, 0);
            PlayerPrefs.SetInt(RunStarsKey, prevStars + Mathf.Max(0, stars));
        }

        PlayerPrefs.Save();
    }

    /// <summary>Menghitung total waktu yang tercatat pada sesi permainan saat ini.</summary>
    public static float GetCurrentRunTotalTime()
    {
        float total = 0f;
        if (PlayerPrefs.GetInt(RunHasS1Key, 0) == 1)
            total += PlayerPrefs.GetFloat(RunS1Key, 0f);
        if (PlayerPrefs.GetInt(RunHasS2Key, 0) == 1)
            total += PlayerPrefs.GetFloat(RunS2Key, 0f);
        if (PlayerPrefs.GetInt(RunHasS3Key, 0) == 1)
            total += PlayerPrefs.GetFloat(RunS3Key, 0f);
        return total;
    }

    /// <summary>Memasukkan sesi yang baru tamat ke daftar Leaderboard (sekali per sesi).</summary>
    public static LeaderboardEntry SubmitCurrentRun(float fallbackSector3Time = 0f, int fallbackStars = 0)
    {
        if (PlayerPrefs.GetInt(RunHasS3Key, 0) != 1 && fallbackSector3Time > 0f)
            RecordSectorTime("Scn_Sector3", fallbackSector3Time, fallbackStars, TrapProgress.Coins);

        LeaderboardData data = LoadData();

        if (PlayerPrefs.GetInt(RunSubmittedKey, 0) == 1 && !string.IsNullOrEmpty(lastSubmittedEntryId))
        {
            for (int i = 0; i < data.entries.Count; i++)
            {
                if (data.entries[i].entryId == lastSubmittedEntryId)
                    return data.entries[i];
            }
        }

        bool hasS1 = PlayerPrefs.GetInt(RunHasS1Key, 0) == 1;
        bool hasS2 = PlayerPrefs.GetInt(RunHasS2Key, 0) == 1;
        bool hasS3 = PlayerPrefs.GetInt(RunHasS3Key, 0) == 1;

        float s1 = hasS1 ? PlayerPrefs.GetFloat(RunS1Key, 0f) : 0f;
        float s2 = hasS2 ? PlayerPrefs.GetFloat(RunS2Key, 0f) : 0f;
        float s3 = hasS3 ? PlayerPrefs.GetFloat(RunS3Key, 0f) : Mathf.Max(0.01f, fallbackSector3Time);
        if (!hasS3 && s3 > 0f)
            hasS3 = true;

        float total = s1 + s2 + s3;
        if (total <= 0f)
            return null;

        int runNumber = PlayerPrefs.GetInt(RunCounterKey, 0) + 1;
        PlayerPrefs.SetInt(RunCounterKey, runNumber);

        string id = Guid.NewGuid().ToString("N");
        LeaderboardEntry entry = new LeaderboardEntry
        {
            entryId = id,
            runLabel = "#" + runNumber,
            recordedDate = DateTime.Now.ToString("dd/MM/yyyy HH:mm"),
            sector1Time = s1,
            sector2Time = s2,
            sector3Time = s3,
            hasSector1 = hasS1,
            hasSector2 = hasS2,
            hasSector3 = hasS3,
            totalTime = total,
            totalStars = PlayerPrefs.GetInt(RunStarsKey, Mathf.Max(0, fallbackStars)),
            coins = TrapProgress.Coins
        };

        data.entries.Add(entry);
        SortAndTrim(data);
        SaveData(data);

        lastSubmittedEntryId = id;
        PlayerPrefs.SetInt(RunSubmittedKey, 1);
        PlayerPrefs.Save();

        return entry;
    }

    /// <summary>Membuka Leaderboard langsung dari Main Menu (hanya melihat peringkat tanpa mencatat sesi baru).</summary>
    public static void OpenFromMainMenu()
    {
        OpenLeaderboard(null, 0f, 0);
    }

    /// <summary>Membuka UI Leaderboard di scene aktif.</summary>
    public static void OpenLeaderboard(GameObject panelToReturnTo = null, float fallbackSector3Time = 0f, int fallbackStars = 0)
    {
        bool shouldSubmit = panelToReturnTo != null ||
                            fallbackSector3Time > 0f ||
                            PlayerPrefs.GetInt(RunHasS3Key, 0) == 1;

        if (shouldSubmit)
            SubmitCurrentRun(fallbackSector3Time, fallbackStars);

        if (instance == null)
        {
            instance = FindAnyObjectByType<SectorLeaderboard>(FindObjectsInactive.Include);
            if (instance == null)
            {
                GameObject go = new GameObject("SectorLeaderboardController");
                instance = go.AddComponent<SectorLeaderboard>();
            }
        }

        instance.Show(panelToReturnTo);
    }

    public static string FormatTime(float seconds)
    {
        if (seconds < 0f)
            seconds = 0f;

        int mins = Mathf.FloorToInt(seconds / 60f);
        float rem = seconds - mins * 60f;
        return string.Format("{0:00}:{1:00.00}", mins, rem);
    }

    private static int DetectSectorNumber(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
            return 0;

        if (sceneName.IndexOf("3", StringComparison.OrdinalIgnoreCase) >= 0) return 3;
        if (sceneName.IndexOf("2", StringComparison.OrdinalIgnoreCase) >= 0) return 2;
        if (sceneName.IndexOf("1", StringComparison.OrdinalIgnoreCase) >= 0) return 1;
        return 0;
    }

    private static void SortAndTrim(LeaderboardData data)
    {
        data.entries.Sort((a, b) =>
        {
            int countCmp = b.CompletedSectorCount.CompareTo(a.CompletedSectorCount);
            if (countCmp != 0)
                return countCmp;

            int timeCmp = a.totalTime.CompareTo(b.totalTime);
            if (timeCmp != 0)
                return timeCmp;

            int starCmp = b.totalStars.CompareTo(a.totalStars);
            if (starCmp != 0)
                return starCmp;

            return b.coins.CompareTo(a.coins);
        });

        if (data.entries.Count > MaxEntries)
            data.entries.RemoveRange(MaxEntries, data.entries.Count - MaxEntries);
    }

    private static LeaderboardData LoadData()
    {
        string json = PlayerPrefs.GetString(BoardStorageKey, "");
        if (string.IsNullOrWhiteSpace(json))
            return new LeaderboardData();

        try
        {
            LeaderboardData data = JsonUtility.FromJson<LeaderboardData>(json);
            return data != null && data.entries != null ? data : new LeaderboardData();
        }
        catch
        {
            return new LeaderboardData();
        }
    }

    private static void SaveData(LeaderboardData data)
    {
        string json = JsonUtility.ToJson(data);
        PlayerPrefs.SetString(BoardStorageKey, json);
        PlayerPrefs.Save();
    }

    // =====================================
    // LIFECYCLE & TAMPILAN UI
    // =====================================

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;

        if (boardPanel == null)
        {
            Transform existing = FindPanelInScene(gameObject.scene, "LeaderboardPanel");
            if (existing != null)
                boardPanel = existing.gameObject;
        }

        if (boardPanel != null)
        {
            BindExistingBoardReferences();
            boardPanel.SetActive(false);
        }
    }

    private void Start()
    {
        gameOverUI = FindAnyObjectByType<GameOverUI>(FindObjectsInactive.Include);
    }

    private void OnEnable()
    {
        GameSettings.LanguageChanged += RefreshBoard;
    }

    private void OnDisable()
    {
        GameSettings.LanguageChanged -= RefreshBoard;
    }

    public void Show(GameObject panelToReturnTo)
    {
        returnTargetPanel = panelToReturnTo;
        openedFromMainMenu = returnTargetPanel == null &&
                             gameObject.scene.name.IndexOf("Menu", StringComparison.OrdinalIgnoreCase) >= 0;

        if (gameOverUI == null)
            gameOverUI = FindAnyObjectByType<GameOverUI>(FindObjectsInactive.Include);

        if (boardPanel == null)
        {
            Transform existing = FindPanelInScene(gameObject.scene, "LeaderboardPanel");
            if (existing != null)
                boardPanel = existing.gameObject;
        }

        if (boardPanel == null)
            BuildBoardUI();
        else
            BindExistingBoardReferences();

        WireBoardButtons();

        if (returnTargetPanel != null)
            returnTargetPanel.SetActive(false);

        ConfigureFooterButtons();

        if (!openedFromMainMenu)
            Time.timeScale = 0f;

        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        boardPanel.SetActive(true);
        boardPanel.transform.SetAsLastSibling();

        Canvas parentCanvas = boardPanel.GetComponentInParent<Canvas>();
        if (parentCanvas != null && parentCanvas.sortingOrder < 160)
            parentCanvas.sortingOrder = 160;

        RefreshBoard();

        if (EventSystem.current != null && backButton != null)
            EventSystem.current.SetSelectedGameObject(backButton.gameObject);
    }

    private void WireBoardButtons()
    {
        if (buttonsWired)
            return;

        buttonsWired = true;

        if (backButton != null)
        {
            backButton.onClick.RemoveAllListeners();
            backButton.onClick.AddListener(OnClickBack);
        }

        if (mainMenuButton != null)
        {
            mainMenuButton.onClick.RemoveAllListeners();
            mainMenuButton.onClick.AddListener(OnClickMainMenu);
        }

        if (exitButton != null)
        {
            exitButton.onClick.RemoveAllListeners();
            exitButton.onClick.AddListener(OnClickExit);
        }
    }

    private void ConfigureFooterButtons()
    {
        if (openedFromMainMenu)
        {
            if (mainMenuButton != null) mainMenuButton.gameObject.SetActive(false);
            if (exitButton != null) exitButton.gameObject.SetActive(false);
            if (buttonRowRect != null) buttonRowRect.sizeDelta = new Vector2(360f, 70f);
        }
        else
        {
            if (mainMenuButton != null) mainMenuButton.gameObject.SetActive(true);
            if (exitButton != null) exitButton.gameObject.SetActive(true);
            if (buttonRowRect != null) buttonRowRect.sizeDelta = new Vector2(920f, 70f);
        }
    }

    private void OnClickBack()
    {
        if (boardPanel != null)
            boardPanel.SetActive(false);

        if (returnTargetPanel != null)
        {
            returnTargetPanel.SetActive(true);
            returnTargetPanel.transform.SetAsLastSibling();
        }
        else
        {
            Time.timeScale = 1f;
        }
    }

    private void OnClickMainMenu()
    {
        Time.timeScale = 1f;

        if (gameOverUI != null)
        {
            gameOverUI.BackToMainMenu();
            return;
        }

        if (Application.CanStreamedLevelBeLoaded("Scn_MainMenu"))
            SceneManager.LoadScene("Scn_MainMenu");
    }

    private void OnClickExit()
    {
        if (gameOverUI != null)
        {
            gameOverUI.ExitGame();
            return;
        }

#if UNITY_EDITOR
        EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void RefreshBoard()
    {
        if (boardPanel == null || !boardPanel.activeSelf)
            return;

        if (kickerText != null)
            kickerText.text = GameSettings.Tr(
                "REKOR PEMBERSIH VALTERA",
                "VALTERA CLEANER RECORDS");

        if (titleText != null)
            titleText.text = GameSettings.Tr("LEADERBOARD WAKTU", "TIME LEADERBOARD");

        if (subtitleText != null)
            subtitleText.text = GameSettings.Tr(
                "Diurutkan berdasarkan total waktu tercepat dari semua sektor",
                "Ranked by fastest total completion time across all sectors");

        if (colRankText != null) colRankText.text = GameSettings.Tr("PERINGKAT", "RANK");
        if (colPlayerText != null) colPlayerText.text = GameSettings.Tr("SESI / TANGGAL", "RUN / DATE");
        if (colSectorsText != null) colSectorsText.text = GameSettings.Tr("RINCIAN WAKTU SEKTOR", "SECTOR TIME BREAKDOWN");
        if (colTotalText != null) colTotalText.text = GameSettings.Tr("TOTAL WAKTU", "TOTAL TIME");

        if (backLabel != null)
            backLabel.text = openedFromMainMenu
                ? GameSettings.Tr("Tutup", "Close")
                : GameSettings.Tr("Kembali", "Back");

        if (mainMenuLabel != null) mainMenuLabel.text = GameSettings.Tr("Main Menu", "Main Menu");
        if (exitLabel != null) exitLabel.text = GameSettings.Tr("Keluar", "Exit");

        RebuildRows();
    }

    private void RebuildRows()
    {
        if (listContent == null)
            return;

        for (int i = listContent.childCount - 1; i >= 0; i--)
            Destroy(listContent.GetChild(i).gameObject);

        LeaderboardData data = LoadData();
        bool hasEntries = data.entries != null && data.entries.Count > 0;

        if (emptyText != null)
        {
            emptyText.gameObject.SetActive(!hasEntries);
            emptyText.text = GameSettings.Tr(
                "Belum ada catatan waktu tersimpan.",
                "No completion times recorded yet.");
        }

        if (!hasEntries)
            return;

        for (int i = 0; i < data.entries.Count; i++)
            CreateRow(i, data.entries[i]);
    }

    private void CreateRow(int index, LeaderboardEntry entry)
    {
        bool isCurrentRun = !string.IsNullOrEmpty(lastSubmittedEntryId) &&
                            entry.entryId == lastSubmittedEntryId;

        Color bg = isCurrentRun
            ? RowHighlightFill
            : (index % 2 == 0 ? RowEvenFill : RowOddFill);

        GameObject rowGo = NewUI("Row_" + (index + 1), listContent);
        Image rowBg = rowGo.AddComponent<Image>();
        rowBg.color = bg;
        rowBg.raycastTarget = false;

        if (isCurrentRun)
        {
            Outline outline = rowGo.AddComponent<Outline>();
            outline.effectColor = TitleGold;
            outline.effectDistance = new Vector2(2f, -2f);
        }

        LayoutElement le = rowGo.AddComponent<LayoutElement>();
        le.preferredHeight = 62f;
        le.minHeight = 62f;

        Color rankColor = index == 0 ? TitleGold
            : index == 1 ? SilverRank
            : index == 2 ? BronzeRank
            : Parchment;

        TMP_FontAsset font = cachedFont != null ? cachedFont : FindFont(boardPanel.transform);

        string rankStr = "#" + (index + 1);
        MakeRowCell(rowGo.transform, "Rank", rankStr, 28f, rankColor, FontStyles.Bold,
            TextAlignmentOptions.Center, 0.00f, 0.13f, font);

        string tag = isCurrentRun
            ? (index == 0
                ? GameSettings.Tr("  [REKOR BARU!]", "  [NEW RECORD!]")
                : GameSettings.Tr("  [BARU]", "  [NEW]"))
            : "";

        string playerInfo = GameSettings.Tr("Sesi ", "Run ") + entry.runLabel + tag +
                            "\n<size=17><color=#CBB994>" + entry.recordedDate +
                            "  ·  ★ " + entry.totalStars + "</color></size>";

        MakeRowCell(rowGo.transform, "Player", playerInfo, 22f, Parchment, FontStyles.Bold,
            TextAlignmentOptions.Left, 0.14f, 0.43f, font);

        string s1Str = entry.hasSector1 ? FormatTime(entry.sector1Time) : "--:--";
        string s2Str = entry.hasSector2 ? FormatTime(entry.sector2Time) : "--:--";
        string s3Str = entry.hasSector3 ? FormatTime(entry.sector3Time) : "--:--";

        string breakdown = "S1: " + s1Str + "   |   S2: " + s2Str + "   |   S3: " + s3Str;
        MakeRowCell(rowGo.transform, "Sectors", breakdown, 21f, MutedParchment, FontStyles.Normal,
            TextAlignmentOptions.Center, 0.44f, 0.81f, font);

        MakeRowCell(rowGo.transform, "Total", FormatTime(entry.totalTime), 27f,
            index == 0 || isCurrentRun ? TitleGold : Parchment,
            FontStyles.Bold, TextAlignmentOptions.Center, 0.82f, 0.99f, font);
    }

    private static void MakeRowCell(Transform parent, string name, string text, float size,
        Color color, FontStyles style, TextAlignmentOptions align, float minX, float maxX, TMP_FontAsset font)
    {
        GameObject go = NewUI(name, parent);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.fontStyle = style;
        tmp.alignment = align;
        tmp.raycastTarget = false;

        RectTransform r = (RectTransform)go.transform;
        r.anchorMin = new Vector2(minX, 0f);
        r.anchorMax = new Vector2(maxX, 1f);
        r.offsetMin = new Vector2(8f, 4f);
        r.offsetMax = new Vector2(-8f, -4f);
    }

    // =====================================
    // PEMBANGUN & PENGHUBUNG UI LEADERBOARD
    // =====================================

    private void BindExistingBoardReferences()
    {
        if (boardPanel == null)
            return;

        Transform root = boardPanel.transform;

        if (kickerText == null) kickerText = FindDeepText(root, "Kicker");
        if (titleText == null) titleText = FindDeepText(root, "Title");
        if (subtitleText == null) subtitleText = FindDeepText(root, "Subtitle");
        if (colRankText == null) colRankText = FindDeepText(root, "ColRank");
        if (colPlayerText == null) colPlayerText = FindDeepText(root, "ColPlayer");
        if (colSectorsText == null) colSectorsText = FindDeepText(root, "ColSectors");
        if (colTotalText == null) colTotalText = FindDeepText(root, "ColTotal");
        if (emptyText == null) emptyText = FindDeepText(root, "EmptyText");

        if (listContent == null)
        {
            Transform contentT = FindDeep(root, "Content");
            if (contentT != null)
                listContent = contentT as RectTransform;
        }

        if (buttonRowRect == null)
        {
            Transform btnRowT = FindDeep(root, "Buttons");
            if (btnRowT != null)
                buttonRowRect = btnRowT as RectTransform;
        }

        if (backButton == null) backButton = FindDeepButton(root, "Btn_Back");
        if (mainMenuButton == null) mainMenuButton = FindDeepButton(root, "Btn_MainMenu");
        if (exitButton == null) exitButton = FindDeepButton(root, "Btn_Exit");

        if (backLabel == null && backButton != null)
            backLabel = backButton.GetComponentInChildren<TMP_Text>(true);
        if (mainMenuLabel == null && mainMenuButton != null)
            mainMenuLabel = mainMenuButton.GetComponentInChildren<TMP_Text>(true);
        if (exitLabel == null && exitButton != null)
            exitLabel = exitButton.GetComponentInChildren<TMP_Text>(true);

        if (cachedFont == null)
            cachedFont = titleText != null && titleText.font != null ? titleText.font : FindFont(root);
    }

    private void BuildBoardUI()
    {
        Transform canvasTransform = FindOrCreateCanvas(gameObject.scene);
        cachedFont = FindFont(canvasTransform);
        Sprite sharedSprite = FindButtonSprite(canvasTransform);

        boardPanel = CreateLeaderboardHierarchy(
            canvasTransform,
            cachedFont,
            sharedSprite,
            out kickerText,
            out titleText,
            out subtitleText,
            out colRankText,
            out colPlayerText,
            out colSectorsText,
            out colTotalText,
            out emptyText,
            out listContent,
            out buttonRowRect,
            out backButton,
            out mainMenuButton,
            out exitButton,
            out backLabel,
            out mainMenuLabel,
            out exitLabel);
    }

    private static GameObject CreateLeaderboardHierarchy(
        Transform parent,
        TMP_FontAsset sharedFont,
        Sprite sharedSprite,
        out TMP_Text kicker,
        out TMP_Text title,
        out TMP_Text subtitle,
        out TMP_Text colRank,
        out TMP_Text colPlayer,
        out TMP_Text colSectors,
        out TMP_Text colTotal,
        out TMP_Text empty,
        out RectTransform contentRect,
        out RectTransform btnRowRect,
        out Button btnBack,
        out Button btnMainMenu,
        out Button btnExit,
        out TMP_Text lblBack,
        out TMP_Text lblMainMenu,
        out TMP_Text lblExit)
    {
        Vector2 center = new Vector2(0.5f, 0.5f);

        GameObject panel = NewUI("LeaderboardPanel", parent);
        Image backdrop = AddImage(panel, BackdropColor, null, false);
        backdrop.raycastTarget = true;
        Stretch((RectTransform)panel.transform, 0f);

        GameObject outerFrame = NewUI("BoardFrame", panel.transform);
        AddImage(outerFrame, BorderGold, sharedSprite, true);
        Anchor((RectTransform)outerFrame.transform, center, Vector2.zero, new Vector2(1340f, 840f));

        GameObject innerPanel = NewUI("BoardFill", outerFrame.transform);
        AddImage(innerPanel, PanelFill, sharedSprite, true);
        Stretch((RectTransform)innerPanel.transform, 4f);

        Transform root = innerPanel.transform;

        kicker = MakeText(root, "Kicker", "REKOR PEMBERSIH VALTERA", 24f, TitleGold,
            FontStyles.Bold, new Vector2(0f, 365f), new Vector2(1100f, 38f), sharedFont);
        kicker.characterSpacing = 8f;

        title = MakeText(root, "Title", "LEADERBOARD WAKTU", 62f, TitleGold,
            FontStyles.Bold, new Vector2(0f, 305f), new Vector2(1100f, 82f), sharedFont);
        title.characterSpacing = 8f;

        subtitle = MakeText(root, "Subtitle",
            "Diurutkan berdasarkan total waktu tercepat dari semua sektor",
            23f, MutedParchment, FontStyles.Normal, new Vector2(0f, 248f), new Vector2(1100f, 36f), sharedFont);

        GameObject tableHeader = NewUI("TableHeader", root);
        AddImage(tableHeader, HeaderRowFill, sharedSprite, true);
        Anchor((RectTransform)tableHeader.transform, center, new Vector2(0f, 192f), new Vector2(1220f, 48f));

        colRank = MakeHeaderCol(tableHeader.transform, "ColRank", "PERINGKAT", 0.00f, 0.13f, TextAlignmentOptions.Center, sharedFont);
        colPlayer = MakeHeaderCol(tableHeader.transform, "ColPlayer", "SESI / TANGGAL", 0.14f, 0.43f, TextAlignmentOptions.Left, sharedFont);
        colSectors = MakeHeaderCol(tableHeader.transform, "ColSectors", "RINCIAN WAKTU SEKTOR", 0.44f, 0.81f, TextAlignmentOptions.Center, sharedFont);
        colTotal = MakeHeaderCol(tableHeader.transform, "ColTotal", "TOTAL WAKTU", 0.82f, 0.99f, TextAlignmentOptions.Center, sharedFont);

        GameObject scrollBox = NewUI("ScrollBox", root);
        AddImage(scrollBox, HeaderRowFill, sharedSprite, true);
        Anchor((RectTransform)scrollBox.transform, center, new Vector2(0f, -65f), new Vector2(1220f, 455f));

        ScrollRect scroll = scrollBox.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 32f;

        GameObject viewport = NewUI("Viewport", scrollBox.transform);
        viewport.AddComponent<RectMask2D>();
        RectTransform vpRect = (RectTransform)viewport.transform;
        Stretch(vpRect, 8f);
        scroll.viewport = vpRect;

        GameObject content = NewUI("Content", viewport.transform);
        contentRect = (RectTransform)content.transform;
        contentRect.anchorMin = new Vector2(0f, 1f);
        contentRect.anchorMax = new Vector2(1f, 1f);
        contentRect.pivot = new Vector2(0.5f, 1f);
        contentRect.anchoredPosition = Vector2.zero;
        contentRect.sizeDelta = new Vector2(0f, 0f);

        VerticalLayoutGroup vlg = content.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 8f;
        vlg.padding = new RectOffset(4, 4, 4, 4);
        vlg.childControlWidth = true;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        ContentSizeFitter csf = content.AddComponent<ContentSizeFitter>();
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.content = contentRect;

        empty = MakeText(scrollBox.transform, "EmptyText", "Belum ada catatan waktu tersimpan.",
            26f, MutedParchment, FontStyles.Italic, Vector2.zero, new Vector2(900f, 60f), sharedFont);

        GameObject btnRow = NewUI("Buttons", root);
        btnRowRect = (RectTransform)btnRow.transform;
        Anchor(btnRowRect, center, new Vector2(0f, -345f), new Vector2(920f, 70f));

        HorizontalLayoutGroup hlg = btnRow.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 24f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;

        btnBack = MakeButton(btnRow.transform, "Btn_Back", "Kembali", sharedFont, sharedSprite, out lblBack);
        btnMainMenu = MakeButton(btnRow.transform, "Btn_MainMenu", "Main Menu", sharedFont, sharedSprite, out lblMainMenu);
        btnExit = MakeButton(btnRow.transform, "Btn_Exit", "Keluar", sharedFont, sharedSprite, out lblExit);

        return panel;
    }

    private static Transform FindPanelInScene(Scene scene, string objectName)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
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

    private static Transform FindDeep(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == name)
                return t;
        }
        return null;
    }

    private static TMP_Text FindDeepText(Transform root, string name)
    {
        Transform t = FindDeep(root, name);
        return t != null ? t.GetComponent<TMP_Text>() : null;
    }

    private static Button FindDeepButton(Transform root, string name)
    {
        Transform t = FindDeep(root, name);
        return t != null ? t.GetComponent<Button>() : null;
    }

    private static Transform FindOrCreateCanvas(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root != null && root.name == "UI_Valtera" && root.GetComponent<Canvas>() != null)
                return root.transform;
        }

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root == null) continue;
            Canvas c = root.GetComponentInChildren<Canvas>(true);
            if (c != null && c.renderMode == RenderMode.ScreenSpaceOverlay)
                return c.transform;
        }

        GameObject canvasGo = new GameObject("UI_Leaderboard",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.layer = LayerMask.NameToLayer("UI");

        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 160;

        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        return canvasGo.transform;
    }

    private static TMP_FontAsset FindFont(Transform root)
    {
        if (root != null)
        {
            TMP_Text sample = root.GetComponentInChildren<TMP_Text>(true);
            if (sample != null && sample.font != null)
                return sample.font;
        }
        return TMP_Settings.defaultFontAsset;
    }

    private static Sprite FindButtonSprite(Transform root)
    {
        if (root != null)
        {
            Button sample = root.GetComponentInChildren<Button>(true);
            if (sample != null && sample.targetGraphic is Image img && img.sprite != null)
                return img.sprite;
        }
        return null;
    }

    private static TMP_Text MakeHeaderCol(Transform parent, string name, string label,
        float minX, float maxX, TextAlignmentOptions align, TMP_FontAsset font)
    {
        GameObject go = NewUI(name, parent);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = label;
        tmp.fontSize = 20f;
        tmp.color = TitleGold;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = align;
        tmp.raycastTarget = false;

        RectTransform r = (RectTransform)go.transform;
        r.anchorMin = new Vector2(minX, 0f);
        r.anchorMax = new Vector2(maxX, 1f);
        r.offsetMin = new Vector2(8f, 0f);
        r.offsetMax = new Vector2(-8f, 0f);
        return tmp;
    }

    private static GameObject NewUI(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.layer = LayerMask.NameToLayer("UI");
        return go;
    }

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
        if (font != null) t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.fontStyle = style;
        t.raycastTarget = false;
        Anchor((RectTransform)go.transform, new Vector2(0.5f, 0.5f), pos, rectSize);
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

        textComp = MakeText(go.transform, "Text", label, 26f, Parchment,
            FontStyles.Bold, Vector2.zero, Vector2.zero, font);
        Stretch((RectTransform)textComp.gameObject.transform, 8f);

        return btn;
    }

    private static Color Hex(string hex, float alpha = 1f)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out Color c);
        c.a = alpha;
        return c;
    }

#if UNITY_EDITOR
    [MenuItem("Valtera/Pasang UI Leaderboard")]
    private static void SetupLeaderboardInEditor()
    {
        Scene activeScene = SceneManager.GetActiveScene();

        SectorLeaderboard controller = FindAnyObjectByType<SectorLeaderboard>(FindObjectsInactive.Include);
        if (controller == null)
        {
            GameObject holder = new GameObject("SectorLeaderboardController");
            Undo.RegisterCreatedObjectUndo(holder, "Buat SectorLeaderboardController");
            controller = Undo.AddComponent<SectorLeaderboard>(holder);
        }

        Transform canvasTransform = FindOrCreateCanvas(activeScene);

        Transform oldPanel = FindPanelInScene(activeScene, "LeaderboardPanel");
        if (oldPanel != null)
            Undo.DestroyObjectImmediate(oldPanel.gameObject);

        TMP_FontAsset font = FindFont(canvasTransform);
        Sprite sprite = FindButtonSprite(canvasTransform);

        GameObject panel = CreateLeaderboardHierarchy(
            canvasTransform,
            font,
            sprite,
            out controller.kickerText,
            out controller.titleText,
            out controller.subtitleText,
            out controller.colRankText,
            out controller.colPlayerText,
            out controller.colSectorsText,
            out controller.colTotalText,
            out controller.emptyText,
            out controller.listContent,
            out controller.buttonRowRect,
            out controller.backButton,
            out controller.mainMenuButton,
            out controller.exitButton,
            out controller.backLabel,
            out controller.mainMenuLabel,
            out controller.exitLabel);

        Undo.RegisterCreatedObjectUndo(panel, "Buat LeaderboardPanel");
        controller.boardPanel = panel;
        controller.cachedFont = font;
        panel.SetActive(false);

        EditorUtility.SetDirty(controller);
        EditorSceneManager.MarkSceneDirty(activeScene);
        Selection.activeGameObject = panel;

        EditorUtility.DisplayDialog("Valtera",
            "UI Leaderboard ('LeaderboardPanel') berhasil dipasang di scene ini dalam keadaan nonaktif.\n\n" +
            "• Aktifkan sementara checkbox di pojok kiri atas Inspector jika ingin melihat/mengedit tampilannya, lalu nonaktifkan kembali.\n" +
            "• Tekan Ctrl+S untuk menyimpan scene.",
            "OK");
    }
#endif
}
