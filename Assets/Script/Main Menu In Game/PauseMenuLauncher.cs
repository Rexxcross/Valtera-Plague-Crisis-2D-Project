using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Membuka menu pause yang hidup di SCENE TERPISAH ("PauseMenu") saat ESC (atau Start gamepad)
/// ditekan di dalam sektor. Scene dimuat additive, lalu dibuang lagi oleh PauseMenu saat Resume.
///
/// Dibuat OTOMATIS saat game berjalan: tidak perlu ditaruh di scene mana pun.
/// (Boleh juga ditaruh manual di objek kosong tersendiri untuk mengubah pengaturannya.)
/// </summary>
public class PauseMenuLauncher : MonoBehaviour
{
    public static PauseMenuLauncher Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (Instance != null)
            return;

        if (FindFirstObjectByType<PauseMenuLauncher>() != null)
            return;

        new GameObject("PauseMenuLauncher").AddComponent<PauseMenuLauncher>();
    }

    [Header("Scene")]
    [Tooltip("Nama scene menu pause (harus ada di Build Settings).")]
    [SerializeField] private string pauseSceneName = "PauseMenu";

    [Tooltip("Pause hanya bisa dibuka di scene yang namanya diawali teks ini (sektor permainan).")]
    [SerializeField] private string gameplayScenePrefix = "Scn_Sector";

    [Tooltip("Scene gameplay lain di luar awalan di atas (opsional).")]
    [SerializeField] private string[] extraGameplayScenes;

    [Header("Perilaku")]
    [Tooltip("Pause otomatis saat jendela game kehilangan fokus (hanya di build, tidak di Editor).")]
    [SerializeField] private bool pauseOnFocusLoss = true;

    [Tooltip("Pause tidak bisa dibuka jika salah satu panel ini sedang aktif (layar akhir). Dicari berdasarkan nama.")]
    [SerializeField] private string[] blockingPanelNames = { "GameOverPanel", "BadEndingPanel", "VictoryPanel", "SectorCompletePanel" };

    private bool loading;
    private float lastBlockedTime = -10f;


    // =====================================
    // LIFECYCLE
    // =====================================

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            // Hanya komponen ini yang dihapus, bukan objeknya (siapa tahu objek itu dipakai hal lain).
            enabled = false;
            Destroy(this);
            return;
        }

        Instance = this;

        if (transform.parent != null)
            transform.SetParent(null);

        DontDestroyOnLoad(gameObject);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Update()
    {
        if (PauseMenu.IsPaused || loading)
            return;

        // Dicatat agar ESC yang menutup kartu intro tidak langsung membuka pause.
        if (Time.timeScale <= 0.001f)
            lastBlockedTime = Time.unscaledTime;

        if (!InGameplayScene())
            return;

        if (!EscapePressed())
            return;

        Open();
    }

#if !UNITY_EDITOR
    private void OnApplicationFocus(bool focus)
    {
        if (!focus && pauseOnFocusLoss && InGameplayScene())
            Open();
    }
#endif


    // =====================================
    // MEMBUKA MENU PAUSE
    // =====================================

    /// <summary>Buka menu pause (bisa dipanggil dari tombol HUD lewat PauseMenu.Open()).</summary>
    public void Open()
    {
        if (!CanOpen())
            return;

        if (!Application.CanStreamedLevelBeLoaded(pauseSceneName))
        {
            Debug.LogError("[PauseMenuLauncher] Scene '" + pauseSceneName + "' belum ada di Build Settings. " +
                           "Jalankan menu Valtera > Bangun Pause Menu (scene PauseMenu), atau tambahkan lewat File > Build Profiles.", this);
            return;
        }

        StartCoroutine(LoadRoutine());
    }

    private IEnumerator LoadRoutine()
    {
        loading = true;

        AsyncOperation op = SceneManager.LoadSceneAsync(pauseSceneName, LoadSceneMode.Additive);

        if (op != null)
        {
            while (!op.isDone)
                yield return null;

            // Beri waktu agar Start() PauseMenu sempat berjalan.
            yield return null;
            yield return null;

            if (!PauseMenu.IsPaused)
            {
                Debug.LogWarning("[PauseMenuLauncher] Scene '" + pauseSceneName + "' dimuat, tetapi menu tidak aktif " +
                                 "(referensi UI belum lengkap?). Scene dibuang. Jalankan ulang Valtera > Bangun Pause Menu (scene PauseMenu).");

                Scene s = SceneManager.GetSceneByName(pauseSceneName);

                if (s.isLoaded)
                    SceneManager.UnloadSceneAsync(s);
            }
        }

        loading = false;
    }

    private bool CanOpen()
    {
        if (PauseMenu.IsPaused || loading)
            return false;

        if (Time.timeScale <= 0.001f)
            return false;

        if (Time.unscaledTime - lastBlockedTime < 0.25f)
            return false;

        // ESC yang baru saja menutup pause tidak boleh membukanya lagi.
        if (Time.unscaledTime - PauseMenu.LastClosedTime < 0.3f)
            return false;

        // Scene pause masih ada (sedang dibuang).
        if (SceneManager.GetSceneByName(pauseSceneName).isLoaded)
            return false;

        return !IsBlockedByPanel();
    }

    private bool IsBlockedByPanel()
    {
        if (blockingPanelNames == null || blockingPanelNames.Length == 0)
            return false;

        Transform[] all = FindObjectsByType<Transform>(FindObjectsInactive.Include);

        for (int i = 0; i < all.Length; i++)
        {
            if (!all[i].gameObject.activeInHierarchy)
                continue;

            if (System.Array.IndexOf(blockingPanelNames, all[i].name) >= 0)
                return true;
        }

        return false;
    }

    private bool InGameplayScene()
    {
        string n = SceneManager.GetActiveScene().name;

        if (n == pauseSceneName)
            return false;

        if (!string.IsNullOrEmpty(gameplayScenePrefix) && n.StartsWith(gameplayScenePrefix))
            return true;

        return extraGameplayScenes != null && System.Array.IndexOf(extraGameplayScenes, n) >= 0;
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
}
