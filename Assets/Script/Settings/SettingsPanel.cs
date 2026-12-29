using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Panel Setting tiga kolom (Resolusi, Suara: Musik / SFX / Suasana, Bahasa) untuk Main Menu dan Pause Menu.
/// </summary>
public class SettingsPanel : MonoBehaviour
{
    public static bool ClosedByButton { get; private set; }

    [Header("Judul Panel (otomatis dicari jika kosong)")]
    [SerializeField] private TMP_Text titleLabel;

    [Header("Kolom Suara (Musik, SFX, Suasana)")]
    [SerializeField] private Slider musicSlider;
    [SerializeField] private Slider sfxSlider;
    [SerializeField] private Slider ambientSlider;
    [SerializeField] private TMP_Text musicValue;
    [SerializeField] private TMP_Text sfxValue;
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

    [Header("Suara Klik Tombol (opsional, otomatis cari dari scene jika kosong)")]
    [SerializeField] private AudioClip buttonClickClip;
    [SerializeField, Range(0f, 1f)] private float buttonClickVolume = 0.8f;

    [Header("Tombol Kembali (otomatis, tidak perlu diatur)")]
    [SerializeField] private string settingsSceneName = "Settings";
    [SerializeField] private string mainMenuSceneName = "Scn_MainMenu";
    [SerializeField, Min(0f)] private float leaveDelay = 0.2f;

    [SerializeField, Min(0f)] private float fadeTime = 0.2f;

    private static readonly Vector2Int[] FallbackResolutions =
    {
        new Vector2Int(1280, 720),
        new Vector2Int(1366, 768),
        new Vector2Int(1600, 900),
        new Vector2Int(1920, 1080),
        new Vector2Int(2560, 1440)
    };

    private List<Vector2Int> resolutions = new List<Vector2Int>();
    private int resolutionIndex;
    private bool binding;
    private bool wired;
    private bool closing;
    private int openedFrame;

    private CanvasGroup group;
    private bool prepared;
    private KeybindsPanel keybinds;
    private bool lastKeybindsOpen;

    private AudioSource uiSfxSource;
    private readonly HashSet<Button> audioWiredButtons = new HashSet<Button>();
    private float lastClickSoundTime = -10f;

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        FindMissingReferences();

        if (IsAdditive)
            PrepareAdditiveScene();

        EnsureUiAudioSource();
        Wire();
    }

    private void FindMissingReferences()
    {
        if (titleLabel == null)
            titleLabel = FindChildComponent<TMP_Text>("Title");

        if (musicSlider == null)
            musicSlider = FindChildComponent<Slider>("MusicSlider");

        if (sfxSlider == null)
            sfxSlider = FindChildComponent<Slider>("SFXSlider");

        if (ambientSlider == null)
            ambientSlider = FindChildComponent<Slider>("AmbientSlider");

        if (musicValue == null)
            musicValue = FindChildComponent<TMP_Text>("MusicValue");

        if (sfxValue == null)
            sfxValue = FindChildComponent<TMP_Text>("SFXValue");

        if (ambientValue == null)
            ambientValue = FindChildComponent<TMP_Text>("AmbientValue");

        // Jika scene memakai build lama ("MasterSlider"), konversi otomatis menjadi "SFX".
        if (sfxSlider == null)
        {
            Slider legacyMaster = FindChildComponent<Slider>("MasterSlider");
            if (legacyMaster != null)
            {
                sfxSlider = legacyMaster;
                TMP_Text legacyLabel = FindChildComponent<TMP_Text>("MasterLabel");
                if (legacyLabel != null)
                {
                    StripLocalizedText(legacyLabel);
                    legacyLabel.text = "SFX";
                }
                if (sfxValue == null)
                    sfxValue = FindChildComponent<TMP_Text>("MasterValue");
            }
        }

        if (resolutionPrev == null)
            resolutionPrev = FindChildComponent<Button>("ResolutionPrev", "PrevResolution");

        if (resolutionNext == null)
            resolutionNext = FindChildComponent<Button>("ResolutionNext", "NextResolution");

        if (resolutionLabel == null)
            resolutionLabel = FindChildComponent<TMP_Text>("ResolutionValue", "ResolutionLabel", "ResolutionText");

        if (fullscreenButton == null)
            fullscreenButton = FindChildComponent<Button>("FullscreenButton", "Fullscreen");

        if (fullscreenLabel == null && fullscreenButton != null)
            fullscreenLabel = fullscreenButton.GetComponentInChildren<TMP_Text>(true);

        StripLocalizedText(resolutionLabel);
        StripLocalizedText(fullscreenLabel);
        StripLocalizedText(musicValue);
        StripLocalizedText(sfxValue);
        StripLocalizedText(ambientValue);
    }

    private T FindChildComponent<T>(params string[] candidateNames) where T : Component
    {
        Transform[] all = GetComponentsInChildren<Transform>(true);

        for (int n = 0; n < candidateNames.Length; n++)
        {
            for (int i = 0; i < all.Length; i++)
            {
                if (string.Equals(all[i].name, candidateNames[n], System.StringComparison.OrdinalIgnoreCase))
                {
                    T comp = all[i].GetComponent<T>();
                    if (comp != null)
                        return comp;
                }
            }
        }

        return null;
    }

    private static void StripLocalizedText(TMP_Text target)
    {
        if (target == null)
            return;

        LocalizedText loc = target.GetComponent<LocalizedText>();
        if (loc != null)
            Destroy(loc);
    }

    private void OnEnable()
    {
        Wire();

        closing = false;
        ClosedByButton = false;
        openedFrame = Time.frameCount;

        if (backButton != null)
            backButton.interactable = true;

        WireAllButtonSounds();

        GameSettings.LanguageChanged += RefreshTexts;

        RefreshAll();

        StartCoroutine(FadeIn());
    }

    private void OnDisable()
    {
        GameSettings.LanguageChanged -= RefreshTexts;
        GameSettings.Save();
    }

    private IEnumerator Start()
    {
        if (IsAdditive)
            PrepareAdditiveScene();

        WireAllButtonSounds();

        yield return null;
        WireAllButtonSounds();
    }

    public void Open()
    {
        gameObject.SetActive(true);
    }

    public void Close()
    {
        CloseInternal(false);
    }

    private void CloseFromButton()
    {
        CloseInternal(true);
    }

    private void CloseInternal(bool fromButton)
    {
        if (closing || !gameObject.activeInHierarchy)
            return;

        if (keybinds != null && keybinds.IsOpen)
        {
            keybinds.Hide();
            return;
        }

        ClosedByButton = fromButton;

        if (backButton != null)
            backButton.interactable = false;

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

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
                               "' tidak ditemukan. Pastikan sudah ada di File > Build Settings.", this);
                if (backButton != null)
                    backButton.interactable = true;
                return;
            }

            StartCoroutine(LeaveToMainMenuRoutine());
            return;
        }

        StartCoroutine(CloseRoutine());
    }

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

    private IEnumerator UnloadSelfRoutine()
    {
        closing = true;
        GameSettings.Save();
        yield return new WaitForSecondsRealtime(leaveDelay);

        AsyncOperation operation = SceneManager.UnloadSceneAsync(gameObject.scene);
        if (operation == null)
        {
            closing = false;
            if (backButton != null)
                backButton.interactable = true;
        }
    }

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
        bool keybindsOpen = keybinds != null && keybinds.IsOpen;
        if (keybindsOpen != lastKeybindsOpen)
        {
            lastKeybindsOpen = keybindsOpen;
            if (keybindsOpen)
                WireAllButtonSounds();
        }

        if (closing || Time.frameCount <= openedFrame)
            return;

        if (keybinds != null && keybinds.HandledBackThisFrame)
            return;

        bool esc = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
        bool back = Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;

        if (esc || back)
            CloseInternal(false);
    }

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
    // SUARA TOMBOL UI (MENGIKUTI SLIDER SFX)
    // =====================================

    private void EnsureUiAudioSource()
    {
        if (uiSfxSource != null)
            return;

        uiSfxSource = gameObject.AddComponent<AudioSource>();
        uiSfxSource.playOnAwake = false;
        uiSfxSource.loop = false;
        uiSfxSource.spatialBlend = 0f;
        uiSfxSource.ignoreListenerPause = true;

        if (buttonClickClip == null)
            buttonClickClip = FindExistingClickClip();
    }

    private static AudioClip FindExistingClickClip()
    {
        foreach (AudioSource src in FindObjectsByType<AudioSource>(FindObjectsInactive.Include))
        {
            if (src == null || src.loop || src.clip == null)
                continue;

            if (src.clip.length <= 1.2f)
                return src.clip;
        }

        return null;
    }

    private void WireAllButtonSounds()
    {
        EnsureUiAudioSource();

        Scene mine = gameObject.scene;
        foreach (GameObject root in mine.GetRootGameObjects())
        {
            Button[] buttons = root.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                Button btn = buttons[i];
                if (btn == null || !audioWiredButtons.Add(btn))
                    continue;

                if (btn.GetComponent<AudioSource>() != null)
                    continue;

                btn.onClick.AddListener(PlayButtonClickSound);
            }
        }
    }

    private void PlayButtonClickSound()
    {
        if (buttonClickClip == null || uiSfxSource == null)
            return;

        float sfxVol = GameSettings.SfxVolume;
        if (sfxVol <= 0.0001f)
            return;

        if (Time.unscaledTime - lastClickSoundTime < 0.12f)
            return;

        lastClickSoundTime = Time.unscaledTime;
        uiSfxSource.mute = false;
        uiSfxSource.volume = 1f;
        uiSfxSource.PlayOneShot(buttonClickClip, buttonClickVolume * sfxVol);
    }

    // =====================================
    // HUBUNGKAN KONTROL
    // =====================================

    private void Wire()
    {
        if (wired)
            return;

        wired = true;

        if (musicSlider != null)
            musicSlider.onValueChanged.AddListener(v =>
            {
                if (binding) return;
                GameSettings.SetMusicVolume(v);
                UpdateValueTexts();
            });

        if (sfxSlider != null)
            sfxSlider.onValueChanged.AddListener(v =>
            {
                if (binding) return;
                GameSettings.SetSfxVolume(v);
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
                bool nextFullscreen = !GameSettings.Fullscreen;
                ApplyFullscreen(nextFullscreen);
                RefreshTexts();
            });

        if (langIndonesia != null)
            langIndonesia.onClick.AddListener(() => GameSettings.SetLanguage(GameLanguage.Indonesia));

        if (langEnglish != null)
            langEnglish.onClick.AddListener(() => GameSettings.SetLanguage(GameLanguage.English));

        if (backButton != null)
            backButton.onClick.AddListener(CloseFromButton);

        if (resetButton != null)
            resetButton.onClick.AddListener(() =>
            {
                GameSettings.ResetToDefaults();
                RefreshAll();
                if (resolutions.Count > 0)
                {
                    Vector2Int r = resolutions[Mathf.Clamp(resolutionIndex, 0, resolutions.Count - 1)];
                    ApplyDisplaySettings(r.x, r.y, GameSettings.Fullscreen);
                }
            });

        SetupControls();
        WireAllButtonSounds();
    }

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

        if (musicSlider != null) musicSlider.value = GameSettings.MusicVolume;
        if (sfxSlider != null) sfxSlider.value = GameSettings.SfxVolume;
        if (ambientSlider != null) ambientSlider.value = GameSettings.AmbientVolume;

        resolutions = BuildResolutionList();
        resolutionIndex = FindResolutionIndex();

        binding = false;

        RefreshTexts();
    }

    private void RefreshTexts()
    {
        UpdateTitleTranslation();
        UpdateValueTexts();

        if (resolutionLabel != null && resolutions.Count > 0)
        {
            Vector2Int r = resolutions[Mathf.Clamp(resolutionIndex, 0, resolutions.Count - 1)];
            resolutionLabel.text = r.x + " x " + r.y;
        }

        if (resolutionPrev != null) resolutionPrev.interactable = resolutions.Count > 1 && resolutionIndex > 0;
        if (resolutionNext != null) resolutionNext.interactable = resolutions.Count > 1 && resolutionIndex < resolutions.Count - 1;

        if (fullscreenLabel != null)
        {
            fullscreenLabel.text =
                GameSettings.Tr("Layar Penuh: ", "Fullscreen: ") +
                (GameSettings.Fullscreen ? GameSettings.Tr("Ya", "On") : GameSettings.Tr("Tidak", "Off"));
        }

        StyleLanguageButton(langIndonesia, langIndonesiaLabel, GameSettings.Language == GameLanguage.Indonesia);
        StyleLanguageButton(langEnglish, langEnglishLabel, GameSettings.Language == GameLanguage.English);
    }

    private void UpdateTitleTranslation()
    {
        if (titleLabel == null)
            return;

        LocalizedText loc = titleLabel.GetComponent<LocalizedText>();
        if (loc != null)
            loc.Set("PENGATURAN", "SETTINGS");

        titleLabel.text = GameSettings.Tr("PENGATURAN", "SETTINGS");
    }

    private void UpdateValueTexts()
    {
        if (musicValue != null) musicValue.text = Percent(musicSlider);
        if (sfxValue != null) sfxValue.text = Percent(sfxSlider);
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
    // RESOLUSI & LAYAR PENUH
    // =====================================

    private static List<Vector2Int> BuildResolutionList()
    {
        List<Vector2Int> raw = GameSettings.GetResolutions();
        List<Vector2Int> result = new List<Vector2Int>();
        HashSet<long> seen = new HashSet<long>();

        if (raw != null)
        {
            for (int i = 0; i < raw.Count; i++)
                AddUniqueResolution(result, seen, raw[i].x, raw[i].y);
        }

        if (result.Count < 2)
        {
            int maxW = Display.main != null && Display.main.systemWidth > 0 ? Display.main.systemWidth : 2560;
            int maxH = Display.main != null && Display.main.systemHeight > 0 ? Display.main.systemHeight : 1440;

            for (int i = 0; i < FallbackResolutions.Length; i++)
            {
                Vector2Int fb = FallbackResolutions[i];
                if (fb.x <= maxW && fb.y <= maxH)
                    AddUniqueResolution(result, seen, fb.x, fb.y);
            }

            if (result.Count == 0)
            {
                for (int i = 0; i < FallbackResolutions.Length; i++)
                    AddUniqueResolution(result, seen, FallbackResolutions[i].x, FallbackResolutions[i].y);
            }
        }

        result.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        return result;
    }

    private static void AddUniqueResolution(List<Vector2Int> list, HashSet<long> seen, int w, int h)
    {
        if (w <= 0 || h <= 0)
            return;

        long key = ((long)w << 32) | (uint)h;
        if (seen.Add(key))
            list.Add(new Vector2Int(w, h));
    }

    private int FindResolutionIndex()
    {
        if (resolutions.Count == 0)
            return 0;

        int targetW = GameSettings.ResolutionWidth > 0 ? GameSettings.ResolutionWidth : Screen.width;
        int targetH = GameSettings.ResolutionHeight > 0 ? GameSettings.ResolutionHeight : Screen.height;

        int best = 0;
        long bestDistance = long.MaxValue;

        for (int i = 0; i < resolutions.Count; i++)
        {
            long dx = resolutions[i].x - targetW;
            long dy = resolutions[i].y - targetH;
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
        ApplyDisplaySettings(r.x, r.y, GameSettings.Fullscreen);
        RefreshTexts();
    }

    private void ApplyFullscreen(bool fullscreen)
    {
        int w = GameSettings.ResolutionWidth > 0 ? GameSettings.ResolutionWidth : Screen.width;
        int h = GameSettings.ResolutionHeight > 0 ? GameSettings.ResolutionHeight : Screen.height;

        if (resolutions.Count > 0)
        {
            Vector2Int r = resolutions[Mathf.Clamp(resolutionIndex, 0, resolutions.Count - 1)];
            w = r.x;
            h = r.y;
        }

        ApplyDisplaySettings(w, h, fullscreen);
    }

    private static void ApplyDisplaySettings(int width, int height, bool fullscreen)
    {
        GameSettings.SetResolution(width, height);
        GameSettings.SetFullscreen(fullscreen);

        FullScreenMode mode = fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        Screen.SetResolution(width, height, mode);
    }
}
