using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Panel Setting tiga kolom (Resolusi, Suara, Bahasa) untuk Main Menu dan Pause Menu.
/// Dibangun otomatis oleh menu Valtera > Bangun Panel Setting. Cukup SetActive(true) atau
/// Open() untuk membuka; Back, ESC, atau tombol B gamepad untuk menutup. Semua perubahan
/// langsung diterapkan dan tersimpan lewat GameSettings. Tombol "Kontrol" (dibuat otomatis oleh
/// KeybindsPanel) membuka halaman keybinds.
/// </summary>
public class SettingsPanel : MonoBehaviour
{
    [Header("Kolom Suara")]
    [SerializeField] private Slider masterSlider;
    [SerializeField] private Slider musicSlider;
    [SerializeField] private Slider ambientSlider;
    [SerializeField] private TMP_Text masterValue;
    [SerializeField] private TMP_Text musicValue;
    [SerializeField] private TMP_Text ambientValue;

    [Header("Kolom Resolusi")]
    [SerializeField] private Button resolutionPrev;
    [SerializeField] private Button resolutionNext;
    [SerializeField] private TMP_Text resolutionLabel;
    [SerializeField] private Button fullscreenButton;
    [SerializeField] private TMP_Text fullscreenLabel;

    [Header("Kolom Bahasa")]
    [SerializeField] private Button langIndonesia;
    [SerializeField] private Button langEnglish;
    [SerializeField] private TMP_Text langIndonesiaLabel;
    [SerializeField] private TMP_Text langEnglishLabel;
    [SerializeField] private Color selectedFill = new Color(0.92f, 0.94f, 0.98f);
    [SerializeField] private Color selectedText = new Color(0.09f, 0.15f, 0.29f);
    [SerializeField] private Color normalFill = new Color(0.12f, 0.21f, 0.42f);
    [SerializeField] private Color normalText = new Color(0.92f, 0.94f, 0.98f);

    [Header("Tombol bawah")]
    [SerializeField] private Button backButton;
    [SerializeField] private Button resetButton;
    [Tooltip("Tombol menuju halaman Kontrol (keybinds). Kosongkan: dibuat otomatis di antara Kembali dan Atur Ulang.")]
    [SerializeField] private Button controlsButton;

    [Header("Tombol Kembali (otomatis, tidak perlu diatur)")]
    [Tooltip("Nama scene Settings ini. Jika scene dimuat SENDIRIAN dengan nama ini (dari Main Menu), Back memuat scene Main Menu. Jika dimuat additive (dari Pause Menu), Back hanya membuang scene ini.")]
    [SerializeField] private string settingsSceneName = "Settings";
    [Tooltip("Nama scene Main Menu (harus ada di Build Settings).")]
    [SerializeField] private string mainMenuSceneName = "Scn_MainMenu";
    [Tooltip("Jeda sebelum pindah scene agar suara klik tidak terpotong.")]
    [SerializeField, Min(0f)] private float leaveDelay = 0.25f;

    [SerializeField, Min(0f)] private float fadeTime = 0.2f;

    private List<Vector2Int> resolutions = new List<Vector2Int>();
    private int resolutionIndex;
    private bool binding;
    private bool wired;
    private bool closing;
    private int openedFrame;

    private CanvasGroup group;
    private bool prepared;
    private KeybindsPanel keybinds;


    // =====================================
    // LIFECYCLE
    // =====================================

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();

        Wire();
    }

    private void OnEnable()
    {
        Wire();

        closing = false;
        openedFrame = Time.frameCount;

        GameSettings.LanguageChanged += RefreshTexts;

        RefreshAll();

        StartCoroutine(FadeIn());
    }

    private void OnDisable()
    {
        GameSettings.LanguageChanged -= RefreshTexts;
        GameSettings.Save();
    }

    private void Start()
    {
        // Dilakukan di Start (bukan Awake) agar scene aktif sudah pasti benar.
        if (IsAdditive)
            PrepareAdditiveScene();
    }

    public void Open()
    {
        gameObject.SetActive(true);
    }

    // Tombol Kembali (juga ESC dan tombol B) SELALU ditentukan dari cara scene ini dimuat,
    // bukan dari pengaturan manual, supaya tidak pernah tertukar:
    //  1. Dimuat ADDITIVE di atas game (dari Pause Menu): scene Settings dibuang saja.
    //     Jalur ini TIDAK PERNAH memuat Main Menu.
    //  2. Dimuat SENDIRIAN dengan nama settingsSceneName (dari Main Menu): memuat scene Main Menu.
    //  3. Panel tertanam di scene lain: panel hanya disembunyikan.
    public void Close()
    {
        if (closing || !gameObject.activeInHierarchy)
            return;

        // Halaman Kontrol terbuka: Back atau ESC menutup halaman itu dulu, bukan panel Setting.
        if (keybinds != null && keybinds.IsOpen)
        {
            keybinds.Hide();
            return;
        }

        if (IsAdditive)
        {
            StartCoroutine(UnloadSelfRoutine());
            return;
        }

        if (IsStandaloneSettingsScene)
        {
            if (!Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
            {
                Debug.LogError("[SettingsPanel] Scene '" + mainMenuSceneName +
                               "' tidak ditemukan. Periksa nama scene di Inspector " +
                               "dan pastikan sudah ada di File > Build Settings.", this);
                return;
            }

            StartCoroutine(LeaveToMainMenuRoutine());
            return;
        }

        StartCoroutine(CloseRoutine());
    }

    // true jika scene ini dimuat additive di atas scene lain (cara Pause Menu membukanya).
    private bool IsAdditive
    {
        get { return gameObject.scene != SceneManager.GetActiveScene(); }
    }

    private bool IsStandaloneSettingsScene
    {
        get
        {
            return string.Equals(gameObject.scene.name, settingsSceneName,
                                 System.StringComparison.OrdinalIgnoreCase);
        }
    }

    // Pause Menu: buang scene Settings. Pause Menu menunggu scene ini hilang lalu muncul lagi.
    // timeScale tidak disentuh (game tetap berhenti sampai pemain menekan Resume).
    private IEnumerator UnloadSelfRoutine()
    {
        closing = true;

        GameSettings.Save();

        yield return new WaitForSecondsRealtime(leaveDelay);

        AsyncOperation operation = SceneManager.UnloadSceneAsync(gameObject.scene);

        if (operation == null)
        {
            Debug.LogError("[SettingsPanel] Scene Settings gagal ditutup.", this);
            closing = false;
        }
    }

    // Main Menu: kembali ke scene Main Menu.
    private IEnumerator LeaveToMainMenuRoutine()
    {
        closing = true;

        GameSettings.Save();

        Time.timeScale = 1f;

        yield return new WaitForSecondsRealtime(leaveDelay);

        AsyncOperation operation = SceneManager.LoadSceneAsync(mainMenuSceneName);

        while (operation != null && !operation.isDone)
            yield return null;
    }

    private IEnumerator CloseRoutine()
    {
        closing = true;

        GameSettings.Save();

        yield return null;

        closing = false;
        gameObject.SetActive(false);
    }

    private IEnumerator FadeIn()
    {
        if (group == null || fadeTime <= 0f)
            yield break;

        group.alpha = 0f;

        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            group.alpha = t / fadeTime;
            yield return null;
        }

        group.alpha = 1f;
    }

    private void Update()
    {
        if (closing || Time.frameCount <= openedFrame)
            return;

        // ESC atau B yang sudah dipakai halaman Kontrol (menutup halaman atau membatalkan
        // pemasangan tombol) tidak boleh ikut menutup panel Setting.
        if (keybinds != null && keybinds.HandledBackThisFrame)
            return;

        bool esc = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
        bool back = Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;

        if (esc || back)
            Close();
    }


    // =====================================
    // SCENE ADDITIVE (dibuka dari Pause Menu)
    // =====================================

    // Scene Settings dimuat di atas game: jangan ada kamera atau AudioListener kedua,
    // sisa objek template di dunia (bukan UI) disembunyikan, dan hanya boleh ada satu EventSystem.
    private void PrepareAdditiveScene()
    {
        if (prepared)
            return;

        prepared = true;

        Scene mine = gameObject.scene;

        foreach (Camera c in FindObjectsByType<Camera>(FindObjectsInactive.Include))
        {
            if (c.gameObject.scene == mine)
                c.enabled = false;
        }

        foreach (AudioListener l in FindObjectsByType<AudioListener>(FindObjectsInactive.Include))
        {
            if (l.gameObject.scene == mine)
                l.enabled = false;
        }

        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsInactive.Include))
        {
            if (r.gameObject.scene == mine && r.GetComponentInParent<Canvas>() == null)
                r.enabled = false;
        }

        EventSystem[] systems = FindObjectsByType<EventSystem>(FindObjectsInactive.Include);
        bool otherExists = false;

        foreach (EventSystem es in systems)
        {
            if (es.gameObject.scene != mine)
                otherExists = true;
        }

        if (otherExists)
        {
            foreach (EventSystem es in systems)
            {
                if (es.gameObject.scene == mine)
                    es.gameObject.SetActive(false);
            }
        }
    }


    // =====================================
    // HUBUNGKAN KONTROL
    // =====================================

    private void Wire()
    {
        if (wired)
            return;

        wired = true;

        if (masterSlider != null)
            masterSlider.onValueChanged.AddListener(v =>
            {
                if (binding) return;
                GameSettings.SetMasterVolume(v);
                UpdateValueTexts();
            });

        if (musicSlider != null)
            musicSlider.onValueChanged.AddListener(v =>
            {
                if (binding) return;
                GameSettings.SetMusicVolume(v);
                UpdateValueTexts();
            });

        if (ambientSlider != null)
            ambientSlider.onValueChanged.AddListener(v =>
            {
                if (binding) return;
                GameSettings.SetAmbientVolume(v);
                UpdateValueTexts();
            });

        if (resolutionPrev != null)
            resolutionPrev.onClick.AddListener(() => StepResolution(-1));

        if (resolutionNext != null)
            resolutionNext.onClick.AddListener(() => StepResolution(1));

        if (fullscreenButton != null)
            fullscreenButton.onClick.AddListener(() =>
            {
                GameSettings.SetFullscreen(!GameSettings.Fullscreen);
                RefreshTexts();
            });

        if (langIndonesia != null)
            langIndonesia.onClick.AddListener(() => GameSettings.SetLanguage(GameLanguage.Indonesia));

        if (langEnglish != null)
            langEnglish.onClick.AddListener(() => GameSettings.SetLanguage(GameLanguage.English));

        if (backButton != null)
            backButton.onClick.AddListener(Close);

        if (resetButton != null)
            resetButton.onClick.AddListener(() =>
            {
                GameSettings.ResetToDefaults();
                RefreshAll();
            });

        SetupControls();
    }

    // Halaman Kontrol (keybinds) dibangun lewat kode, jadi tidak perlu menjalankan builder lagi.
    private void SetupControls()
    {
        keybinds = GetComponent<KeybindsPanel>();

        if (keybinds == null)
            keybinds = gameObject.AddComponent<KeybindsPanel>();

        keybinds.Init(transform as RectTransform, backButton, resetButton, controlsButton);
    }


    // =====================================
    // TAMPILKAN NILAI
    // =====================================

    private void RefreshAll()
    {
        binding = true;

        if (masterSlider != null) masterSlider.value = GameSettings.MasterVolume;
        if (musicSlider != null) musicSlider.value = GameSettings.MusicVolume;
        if (ambientSlider != null) ambientSlider.value = GameSettings.AmbientVolume;

        resolutions = GameSettings.GetResolutions();
        resolutionIndex = FindResolutionIndex();

        binding = false;

        RefreshTexts();
    }

    private void RefreshTexts()
    {
        UpdateValueTexts();

        if (resolutionLabel != null && resolutions.Count > 0)
        {
            Vector2Int r = resolutions[Mathf.Clamp(resolutionIndex, 0, resolutions.Count - 1)];
            resolutionLabel.text = r.x + " x " + r.y;
        }

        if (resolutionPrev != null) resolutionPrev.interactable = resolutionIndex > 0;
        if (resolutionNext != null) resolutionNext.interactable = resolutionIndex < resolutions.Count - 1;

        if (fullscreenLabel != null)
        {
            fullscreenLabel.text =
                GameSettings.Tr("Layar Penuh: ", "Fullscreen: ") +
                (GameSettings.Fullscreen ? GameSettings.Tr("Ya", "On") : GameSettings.Tr("Tidak", "Off"));
        }

        StyleLanguageButton(langIndonesia, langIndonesiaLabel, GameSettings.Language == GameLanguage.Indonesia);
        StyleLanguageButton(langEnglish, langEnglishLabel, GameSettings.Language == GameLanguage.English);
    }

    private void UpdateValueTexts()
    {
        if (masterValue != null) masterValue.text = Percent(masterSlider);
        if (musicValue != null) musicValue.text = Percent(musicSlider);
        if (ambientValue != null) ambientValue.text = Percent(ambientSlider);
    }

    private static string Percent(Slider slider)
    {
        return slider != null ? Mathf.RoundToInt(slider.value * 100f) + "%" : "";
    }

    private void StyleLanguageButton(Button button, TMP_Text label, bool selected)
    {
        if (button != null && button.targetGraphic != null)
            button.targetGraphic.color = selected ? selectedFill : normalFill;

        if (label != null)
            label.color = selected ? selectedText : normalText;
    }


    // =====================================
    // RESOLUSI
    // =====================================

    private int FindResolutionIndex()
    {
        int best = 0;
        long bestDistance = long.MaxValue;

        for (int i = 0; i < resolutions.Count; i++)
        {
            long dx = resolutions[i].x - GameSettings.ResolutionWidth;
            long dy = resolutions[i].y - GameSettings.ResolutionHeight;
            long distance = dx * dx + dy * dy;

            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = i;
            }
        }

        return best;
    }

    private void StepResolution(int direction)
    {
        if (resolutions.Count == 0)
            return;

        resolutionIndex = Mathf.Clamp(resolutionIndex + direction, 0, resolutions.Count - 1);

        Vector2Int r = resolutions[resolutionIndex];

        GameSettings.SetResolution(r.x, r.y);

        RefreshTexts();
    }
}