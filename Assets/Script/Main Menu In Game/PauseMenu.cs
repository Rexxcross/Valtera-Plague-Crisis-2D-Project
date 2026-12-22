using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// Menu pause yang hidup di SCENE TERPISAH bernama "PauseMenu".
///
/// Alur: ESC di sektor -> PauseMenuLauncher memuat scene PauseMenu secara additive -> script ini
/// menghentikan game (timeScale 0) dan menampilkan menu -> Resume / ESC membuang scene ini lagi.
/// Tampilan dibangun SEKALI di scene PauseMenu lewat menu Valtera > Bangun Pause Menu (scene PauseMenu),
/// yang juga mengisi semua referensi di bawah. Script ini hanya mengatur perilakunya.
///
/// Jika scene PauseMenu dijalankan sendiri di Editor (tanpa sektor), menu langsung tampil untuk uji tampilan.
/// </summary>
public class PauseMenu : MonoBehaviour
{
    public enum ExitAction
    {
        MainMenu,
        QuitGame
    }

    public static bool IsPaused { get; private set; }

    /// <summary>Waktu (unscaled) terakhir pause ditutup. Dipakai PauseMenuLauncher agar ESC yang sama tidak membukanya lagi.</summary>
    public static float LastClosedTime { get; private set; } = -10f;

    /// <summary>true saat pause dibuka, false saat dilanjutkan.</summary>
    public static event System.Action<bool> PausedChanged;

    private const string VolumeKey = "Valtera.MasterVolume";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        IsPaused = false;
        LastClosedTime = -10f;
        PausedChanged = null;
    }

    // Volume yang tersimpan diterapkan sekali saat game dibuka.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ApplySavedVolume()
    {
        if (PlayerPrefs.HasKey(VolumeKey))
            AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey));
    }

    /// <summary>Buka menu pause dari kode lain (mis. tombol di HUD).</summary>
    public static void Open()
    {
        if (PauseMenuLauncher.Instance != null)
            PauseMenuLauncher.Instance.Open();
    }

    [Header("Referensi UI (diisi otomatis oleh Valtera > Bangun Pause Menu)")]
    [SerializeField] private CanvasGroup rootGroup;
    [SerializeField] private CanvasGroup mainGroup;
    [SerializeField] private CanvasGroup settingsGroup;
    [SerializeField] private CanvasGroup confirmGroup;
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button exitButton;
    [SerializeField] private Button settingsBackButton;
    [SerializeField] private Button fullscreenButton;
    [SerializeField] private Button confirmYesButton;
    [SerializeField] private Button confirmNoButton;
    [SerializeField] private Slider volumeSlider;
    [SerializeField] private TMP_Text volumeLabel;
    [SerializeField] private TMP_Text fullscreenLabel;
    [SerializeField] private TMP_Text confirmLabel;

    [Header("Tombol Exit")]
    [Tooltip("MainMenu = kembali ke menu utama. QuitGame = menutup game.")]
    [SerializeField] private ExitAction exitAction = ExitAction.MainMenu;

    [Tooltip("Nama scene main menu (harus ada di Build Settings)")]
    [SerializeField] private string mainMenuScene = "Scn_MainMenu";

    [Header("Teks")]
    [SerializeField] private string volumeFormat = "Volume  {0}%";
    [SerializeField] private string fullscreenOnText = "Fullscreen: On";
    [SerializeField] private string fullscreenOffText = "Fullscreen: Off";
    [SerializeField, TextArea(2, 3)] private string confirmMenuMessage = "Return to the main menu?\nProgress in this sector will not be saved.";
    [SerializeField, TextArea(2, 3)] private string confirmQuitMessage = "Quit the game?";

    [Header("Perilaku")]
    [Tooltip("Script gameplay (nama class) yang dimatikan sementara selama pause, agar E, Spasi, dan Q tidak bereaksi.")]
    [SerializeField] private string[] disableWhilePaused = { "PlayerSweep", "PlayerBroomSwing", "PlayerTrapPlacer" };

    [Tooltip("AudioSource LOOP milik objek yang memiliki script ini (nama class) dijeda selama pause, mis. suara sapu dan derap tikus. Musik dan ambient tidak ikut dijeda.")]
    [SerializeField] private string[] pauseLoopingSoundsOf = { "PlayerSweep", "RatEnemy", "PlayerMovement" };

    [SerializeField, Range(0.05f, 0.6f)] private float fadeTime = 0.15f;

    [Tooltip("Jeda sebelum pindah scene agar suara klik selesai")]
    [SerializeField, Range(0f, 0.6f)] private float leaveDelay = 0.2f;

    [Header("Scene Settings")]
    [Tooltip("Nama scene Settings (harus ada di Build Settings). Tombol Setting memuatnya additive di atas game; Back atau ESC di sana kembali ke menu ini. Kosongkan untuk memakai panel Setting bawaan.")]
    [SerializeField] private string settingsScene = "Settings";

    [Tooltip("Aktif: setelah Back atau ESC di Settings, game LANGSUNG lanjut (tidak lewat menu pause). Mati: kembali ke panel menu pause.")]
    [SerializeField] private bool resumeGameAfterSettings = true;

    [Header("Suara (opsional)")]
    [SerializeField] private AudioClip openClip;
    [SerializeField] private AudioClip closeClip;
    [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.8f;

    private CanvasGroup currentGroup;
    private AudioSource sfxSource;
    private Coroutine fadeRoutine;
    private System.Action pendingAction;
    private float savedTimeScale = 1f;
    private float enterTime;
    private bool busy;
    private bool isAdditive;
    private bool settingsSceneOpen;

    private readonly List<Behaviour> disabledByPause = new List<Behaviour>();
    private readonly List<AudioSource> pausedSources = new List<AudioSource>();


    // =====================================
    // LIFECYCLE
    // =====================================

    private void Awake()
    {
        // Dimuat additive di atas sektor (scene aktif = sektor) atau dijalankan sendiri untuk uji tampilan.
        isAdditive = gameObject.scene != SceneManager.GetActiveScene();

        if (!HasAllReferences())
        {
            Debug.LogError("[PauseMenu] Referensi UI belum lengkap. Buka scene PauseMenu lalu jalankan menu Valtera > Bangun Pause Menu (scene PauseMenu).", this);
            enabled = false;
            return;
        }

        if (isAdditive)
            PrepareAdditiveScene();

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.spatialBlend = 0f;
        sfxSource.ignoreListenerPause = true;

        resumeButton.onClick.AddListener(Resume);
        settingsButton.onClick.AddListener(OpenSettings);
        exitButton.onClick.AddListener(AskExit);
        settingsBackButton.onClick.AddListener(CloseSettings);
        fullscreenButton.onClick.AddListener(ToggleFullscreen);
        confirmYesButton.onClick.AddListener(ConfirmYes);
        confirmNoButton.onClick.AddListener(CancelConfirm);
        volumeSlider.onValueChanged.AddListener(OnVolumeChanged);

        NormalizeAllButtonColors();

        // Menu tersembunyi sampai EnterPausedState (di Editor boleh terlihat saat diedit).
        rootGroup.alpha = 0f;
        rootGroup.interactable = false;
        rootGroup.blocksRaycasts = false;

        SetPanel(mainGroup, true);
        SetPanel(settingsGroup, false);
        SetPanel(confirmGroup, false);
        currentGroup = mainGroup;
    }

    private void Start()
    {
        EnsureEventSystem();

        // Scene ini dimuat justru karena pemain menekan ESC, jadi langsung masuk keadaan pause.
        EnterPausedState();
    }

    private void OnDestroy()
    {
        if (!IsPaused)
            return;

        // Scene dibuang saat masih pause (mis. pindah scene): kembalikan semuanya.
        IsPaused = false;
        LastClosedTime = Time.unscaledTime;
        Time.timeScale = savedTimeScale > 0.001f ? savedTimeScale : 1f;

        SetGameplayLocked(false);

        if (PausedChanged != null)
            PausedChanged(false);
    }

    private void Update()
    {
        if (busy)
            return;

        if (IsPaused && EventSystem.current != null)
        {
            if (MouseMovedThisFrame() && EventSystem.current.currentSelectedGameObject != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
            else if (EventSystem.current.currentSelectedGameObject == null && NavigationPressedThisFrame())
            {
                Selectable fallback = GetDefaultSelectable();
                if (fallback != null && fallback.IsInteractable())
                    EventSystem.current.SetSelectedGameObject(fallback.gameObject);
            }
        }

        if (!EscapePressed())
            return;

        // ESC yang membuka menu ini tidak boleh langsung menutupnya.
        if (Time.unscaledTime - enterTime < 0.2f)
            return;

        if (IsPaused)
            HandleBack();
        else if (!isAdditive)
            EnterPausedState(); // hanya saat scene PauseMenu dijalankan sendiri (uji tampilan)
    }

    private bool HasAllReferences()
    {
        return rootGroup != null && mainGroup != null && settingsGroup != null && confirmGroup != null &&
               resumeButton != null && settingsButton != null && exitButton != null &&
               settingsBackButton != null && fullscreenButton != null &&
               confirmYesButton != null && confirmNoButton != null &&
               volumeSlider != null && volumeLabel != null && fullscreenLabel != null && confirmLabel != null;
    }

    private void NormalizeAllButtonColors()
    {
        NormalizeButtonColors(resumeButton);
        NormalizeButtonColors(settingsButton);
        NormalizeButtonColors(exitButton);
        NormalizeButtonColors(settingsBackButton);
        NormalizeButtonColors(fullscreenButton);
        NormalizeButtonColors(confirmYesButton);
        NormalizeButtonColors(confirmNoButton);
    }

    private static void NormalizeButtonColors(Button btn)
    {
        if (btn == null)
            return;

        ColorBlock cb = btn.colors;
        float normalLum = cb.normalColor.r * 0.299f + cb.normalColor.g * 0.587f + cb.normalColor.b * 0.114f;
        float selectedLum = cb.selectedColor.r * 0.299f + cb.selectedColor.g * 0.587f + cb.selectedColor.b * 0.114f;

        // Pastikan status Selected tidak pernah lebih gelap/transparan dibanding Normal.
        if (selectedLum < normalLum - 0.01f || cb.selectedColor.a < cb.normalColor.a - 0.01f)
        {
            float highLum = cb.highlightedColor.r * 0.299f + cb.highlightedColor.g * 0.587f + cb.highlightedColor.b * 0.114f;
            cb.selectedColor = (highLum >= normalLum && cb.highlightedColor.a >= cb.normalColor.a)
                ? cb.highlightedColor
                : cb.normalColor;
            btn.colors = cb;
        }
    }

    private Selectable GetDefaultSelectable()
    {
        if (currentGroup == settingsGroup)
            return volumeSlider;
        if (currentGroup == confirmGroup)
            return confirmNoButton;
        return resumeButton;
    }

    private static bool MouseMovedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        Mouse mouse = Mouse.current;
        return mouse != null && mouse.delta.ReadValue().sqrMagnitude > 0.01f;
#else
        return Mathf.Abs(Input.GetAxisRaw("Mouse X")) > 0.01f ||
               Mathf.Abs(Input.GetAxisRaw("Mouse Y")) > 0.01f;
#endif
    }

    private static bool NavigationPressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null && (kb.upArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame ||
                           kb.wKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame ||
                           kb.tabKey.wasPressedThisFrame))
            return true;

        Gamepad gp = Gamepad.current;
        if (gp != null && (gp.dpad.up.wasPressedThisFrame || gp.dpad.down.wasPressedThisFrame ||
                           gp.leftStick.up.wasPressedThisFrame || gp.leftStick.down.wasPressedThisFrame))
            return true;

        return false;
#else
        return Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow) ||
               Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.S) ||
               Input.GetKeyDown(KeyCode.Tab);
#endif
    }

    private static bool EscapePressed()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        Gamepad gp = Gamepad.current;

        return (kb != null && kb.escapeKey.wasPressedThisFrame) ||
               (gp != null && gp.startButton.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton7);
#endif
    }

    // Scene ini dimuat di atas sektor: jangan ada kamera/AudioListener kedua, sisa objek template
    // di dunia (SpriteRenderer) harus tersembunyi, dan hanya boleh ada satu EventSystem.
    private void PrepareAdditiveScene()
    {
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
    // BUKA DAN TUTUP
    // =====================================

    private void EnterPausedState()
    {
        if (!enabled || IsPaused || busy)
            return;

        IsPaused = true;
        enterTime = Time.unscaledTime;

        savedTimeScale = Time.timeScale > 0.001f ? Time.timeScale : 1f;
        Time.timeScale = 0f;

        SetGameplayLocked(true);

        if (resumeButton != null)
            resumeButton.interactable = true;

        ShowPanel(mainGroup, resumeButton);
        FadeRoot(true, false);

        PlaySfx(openClip);

        if (PausedChanged != null)
            PausedChanged(true);
    }

    public void Resume()
    {
        Resume(true);
    }

    private void Resume(bool playSound)
    {
        if (!IsPaused || busy)
            return;

        PlayerPrefs.Save();

        ExitPausedState(savedTimeScale);
        if (playSound)
            PlayDetached(closeClip);

        StartCoroutine(CloseRoutine());
    }

    // Game sudah berjalan lagi; menu memudar sebentar lalu scene ini dibuang.
    private IEnumerator CloseRoutine()
    {
        busy = true;

        FadeRoot(false, false);

        yield return new WaitForSecondsRealtime(fadeTime + 0.02f);

        busy = false;

        if (isAdditive)
            SceneManager.UnloadSceneAsync(gameObject.scene);
    }

    // Mengembalikan semua yang diubah saat pause, tanpa animasi.
    private void ExitPausedState(float timeScale)
    {
        if (!IsPaused)
            return;

        IsPaused = false;
        LastClosedTime = Time.unscaledTime;
        Time.timeScale = timeScale;

        SetGameplayLocked(false);

        // Agar tombol yang masih terpilih tidak ikut ditekan oleh Spasi/Enter di game.
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        if (PausedChanged != null)
            PausedChanged(false);
    }

    private void SetGameplayLocked(bool locked)
    {
        if (locked)
        {
            disabledByPause.Clear();
            pausedSources.Clear();

            MonoBehaviour[] all = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude);

            foreach (MonoBehaviour b in all)
            {
                if (b == null || b == this)
                    continue;

                string typeName = b.GetType().Name;

                if (b.enabled && IsListed(disableWhilePaused, typeName))
                {
                    b.enabled = false;
                    disabledByPause.Add(b);
                }

                if (IsListed(pauseLoopingSoundsOf, typeName))
                    PauseLoopingSources(b.gameObject);
            }
        }
        else
        {
            foreach (Behaviour b in disabledByPause)
            {
                if (b != null)
                    b.enabled = true;
            }

            disabledByPause.Clear();

            foreach (AudioSource s in pausedSources)
            {
                if (s != null)
                    s.UnPause();
            }

            pausedSources.Clear();
        }
    }

    private void PauseLoopingSources(GameObject owner)
    {
        foreach (AudioSource s in owner.GetComponents<AudioSource>())
        {
            if (s != null && s.isPlaying && s.loop && !pausedSources.Contains(s))
            {
                s.Pause();
                pausedSources.Add(s);
            }
        }
    }

    private static bool IsListed(string[] list, string typeName)
    {
        return list != null && System.Array.IndexOf(list, typeName) >= 0;
    }

    // Suara yang harus selesai walau scene pause sudah dibuang (dibuat di scene sektor).
    private void PlayDetached(AudioClip clip)
    {
        if (clip == null)
            return;

        GameObject go = new GameObject("PauseCloseSFX");

        AudioSource src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        src.clip = clip;
        src.volume = sfxVolume;
        src.Play();

        Destroy(go, clip.length + 0.1f);
    }


    // =====================================
    // NAVIGASI PANEL
    // =====================================

    private void ShowPanel(CanvasGroup target, Selectable first)
    {
        SetPanel(mainGroup, target == mainGroup);
        SetPanel(settingsGroup, target == settingsGroup);
        SetPanel(confirmGroup, target == confirmGroup);

        currentGroup = target;

        if (first != null)
            StartCoroutine(SelectLater(first));
    }

    private static void SetPanel(CanvasGroup g, bool on)
    {
        g.alpha = on ? 1f : 0f;
        g.interactable = on;
        g.blocksRaycasts = on;
    }

    private IEnumerator SelectLater(Selectable s)
    {
        // Tunggu satu frame agar status interactable panel sudah diperbarui.
        yield return null;

        if (s != null && IsPaused && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(s.gameObject);
    }

    private void HandleBack()
    {
        if (currentGroup == settingsGroup)
            CloseSettings();
        else if (currentGroup == confirmGroup)
            CancelConfirm();
        else
            Resume();
    }

    private void OpenSettings()
    {
        if (settingsSceneOpen)
            return;

        // Jalur utama: scene Settings dimuat additive di atas game.
        if (!string.IsNullOrEmpty(settingsScene))
        {
            if (Application.CanStreamedLevelBeLoaded(settingsScene))
            {
                StartCoroutine(SettingsSceneRoutine());
                return;
            }

            Debug.LogWarning("[PauseMenu] Scene '" + settingsScene + "' tidak ada di Build Settings. Memakai panel Setting bawaan.", this);
        }

        OpenBuiltInSettings();
    }

    // Cadangan: panel Setting bawaan menu ini (dipakai jika scene Settings tidak tersedia).
    private void OpenBuiltInSettings()
    {
        volumeSlider.SetValueWithoutNotify(AudioListener.volume);
        RefreshVolumeLabel(AudioListener.volume);
        RefreshFullscreenLabel();

        ShowPanel(settingsGroup, volumeSlider);
    }

    // Memuat scene Settings di atas game, menyembunyikan menu pause selama Settings terbuka,
    // lalu menampilkannya lagi setelah scene Settings dibuang (Back atau ESC di sana).
    // busy = true mengunci ESC dan Resume di menu ini, jadi ESC yang menutup Settings
    // tidak ikut menutup menu pause atau melanjutkan game.
    private IEnumerator SettingsSceneRoutine()
    {
        settingsSceneOpen = true;
        busy = true;

        FadeRoot(false, true);

        AsyncOperation operation = null;

        if (!SceneManager.GetSceneByName(settingsScene).isLoaded)
            operation = SceneManager.LoadSceneAsync(settingsScene, LoadSceneMode.Additive);

        while (operation != null && !operation.isDone)
            yield return null;

        // Tunggu sampai scene Settings dibuang lagi.
        // Jika gagal dimuat, loop ini tidak jalan dan menu pause langsung dikembalikan.
        while (SceneManager.GetSceneByName(settingsScene).isLoaded)
            yield return null;

        PlayerPrefs.Save();

        settingsSceneOpen = false;
        busy = false;

        // ESC yang menutup Settings tidak boleh langsung dibaca lagi oleh menu ini.
        enterTime = Time.unscaledTime;

        if (!IsPaused)
            yield break;

        if (resumeGameAfterSettings)
        {
            Resume(!SettingsPanel.ClosedByButton);
            yield break;
        }

        ShowPanel(mainGroup, settingsButton);
        FadeRoot(true, false);
    }

    private void CloseSettings()
    {
        PlayerPrefs.Save();
        ShowPanel(mainGroup, settingsButton);
    }

    private void AskExit()
    {
        if (exitAction == ExitAction.QuitGame)
            Ask(confirmQuitMessage, DoQuit);
        else
            Ask(confirmMenuMessage, DoMainMenu);
    }

    private void Ask(string message, System.Action onYes)
    {
        pendingAction = onYes;
        confirmLabel.text = message;

        ShowPanel(confirmGroup, confirmNoButton);
    }

    private void ConfirmYes()
    {
        System.Action action = pendingAction;
        pendingAction = null;

        if (action != null)
            action();
    }

    private void CancelConfirm()
    {
        pendingAction = null;
        ShowPanel(mainGroup, resumeButton);
    }


    // =====================================
    // AKSI
    // =====================================

    private void DoMainMenu()
    {
        if (!Application.CanStreamedLevelBeLoaded(mainMenuScene))
        {
            Debug.LogError("[PauseMenu] Scene '" + mainMenuScene + "' tidak ada di Build Settings.", this);
            CancelConfirm();
            return;
        }

        StartCoroutine(LeaveRoutine(() => SceneManager.LoadSceneAsync(mainMenuScene)));
    }

    private void DoQuit()
    {
        StartCoroutine(LeaveRoutine(() =>
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }));
    }

    private IEnumerator LeaveRoutine(System.Action action)
    {
        busy = true;
        rootGroup.interactable = false;

        yield return new WaitForSecondsRealtime(leaveDelay);

        PlayerPrefs.Save();

        ExitPausedState(1f);
        FadeRoot(false, true);

        busy = false;

        if (action != null)
            action();
    }

    private void OnVolumeChanged(float value)
    {
        AudioListener.volume = value;
        PlayerPrefs.SetFloat(VolumeKey, value);

        RefreshVolumeLabel(value);
    }

    private void RefreshVolumeLabel(float value)
    {
        volumeLabel.text = string.Format(volumeFormat, Mathf.RoundToInt(value * 100f));
    }

    private void ToggleFullscreen()
    {
        bool next = !Screen.fullScreen;
        Screen.fullScreen = next;

        fullscreenLabel.text = next ? fullscreenOnText : fullscreenOffText;
    }

    private void RefreshFullscreenLabel()
    {
        fullscreenLabel.text = Screen.fullScreen ? fullscreenOnText : fullscreenOffText;
    }

    private void PlaySfx(AudioClip clip)
    {
        if (clip != null && sfxSource != null)
            sfxSource.PlayOneShot(clip, sfxVolume);
    }

    private void FadeRoot(bool show, bool instant)
    {
        if (fadeRoutine != null)
            StopCoroutine(fadeRoutine);

        rootGroup.interactable = show;
        rootGroup.blocksRaycasts = show;

        if (instant || !isActiveAndEnabled)
        {
            rootGroup.alpha = show ? 1f : 0f;
            return;
        }

        fadeRoutine = StartCoroutine(FadeRoutine(show ? 1f : 0f));
    }

    private IEnumerator FadeRoutine(float target)
    {
        float from = rootGroup.alpha;
        float t = 0f;

        while (t < fadeTime)
        {
            t += Time.unscaledDeltaTime;
            rootGroup.alpha = Mathf.Lerp(from, target, Mathf.Clamp01(t / fadeTime));
            yield return null;
        }

        rootGroup.alpha = target;
        fadeRoutine = null;
    }

    private void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null)
            return;

        GameObject go = new GameObject("EventSystem", typeof(EventSystem));

#if ENABLE_INPUT_SYSTEM
        InputSystemUIInputModule module = go.AddComponent<InputSystemUIInputModule>();
        module.AssignDefaultActions();
#else
        go.AddComponent<StandaloneInputModule>();
#endif
    }
}
