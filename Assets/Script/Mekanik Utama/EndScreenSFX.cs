using System.Collections;
using UnityEngine;

/// <summary>
/// SFX untuk panel Game Over, Bad Ending, Victory, dan Final Ending. Berbunyi tepat saat panel
/// muncul, apa pun script yang memunculkannya.
/// Saat KALAH (Game Over / Bad Ending): BGM dihilangkan dengan fade-out dan ambient
/// dikecilkan. Saat Victory / Final Ending: BGM dikecilkan sementara.
/// Panel dicari otomatis berdasarkan nama (GameOverPanel, BadEndingPanel, VictoryPanel,
/// FinalEndingPanel), atau seret manual di Inspector.
/// </summary>
public class EndScreenSFX : MonoBehaviour
{
    [Header("Panel (kosongkan agar dicari otomatis berdasarkan nama)")]
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private GameObject badEndingPanel;
    [SerializeField] private GameObject victoryPanel;
    [SerializeField] private GameObject finalEndingPanel;

    [Header("Game Over (gauge lokal penuh)")]
    [SerializeField] private AudioClip gameOverClip;
    [SerializeField, Range(0f, 1f)] private float gameOverVolume = 0.9f;

    [Header("Bad Ending (gauge global penuh)")]
    [SerializeField] private AudioClip badEndingClip;
    [SerializeField, Range(0f, 1f)] private float badEndingVolume = 0.9f;

    [Header("Victory (sektor selesai)")]
    [SerializeField] private AudioClip victoryClip;
    [SerializeField, Range(0f, 1f)] private float victoryVolume = 0.9f;

    [Header("Final Ending (tamat permainan / sektor terakhir)")]
    [SerializeField] private AudioClip finalEndingClip;
    [SerializeField, Range(0f, 1f)] private float finalEndingVolume = 0.9f;

    [Header("Saat KALAH (Game Over / Bad Ending)")]
    [Tooltip("BGM dihilangkan dengan fade-out, dan kembali otomatis saat scene dimuat ulang")]
    [SerializeField] private bool silenceMusicOnLose = true;
    [SerializeField, Min(0f)] private float musicFadeSeconds = 1f;
    [Tooltip("Ambient (angin, rumput) dikecilkan agar suasana kalah terasa sunyi")]
    [SerializeField] private bool lowerAmbientOnLose = true;
    [SerializeField, Range(0f, 1f)] private float ambientMultiplierOnLose = 0.2f;

    [Header("Saat Victory / Final Ending")]
    [Tooltip("BGM dikecilkan sementara agar suara Victory / Final Ending terdengar (butuh SceneMusicManager dengan fungsi Duck)")]
    [SerializeField] private bool duckMusicOnVictory = true;
    [SerializeField, Min(0.5f)] private float duckSeconds = 4f;
    [SerializeField, Range(0.05f, 1f)] private float duckMultiplier = 0.25f;

    [Header("Opsi")]
    [Tooltip("Jeda sebelum suara dimulai (detik). 0 = tepat saat panel muncul.")]
    [SerializeField, Min(0f)] private float delay = 0f;

    [Tooltip("Tulis di Console saat panel terdeteksi muncul (untuk pengecekan)")]
    [SerializeField] private bool logEvents = false;

    private AudioSource source;
    private FinalEndingUI finalEndingController;

    private bool gameOverWasOpen;
    private bool badEndingWasOpen;
    private bool victoryWasOpen;
    private bool finalEndingWasOpen;


    // =====================================
    // LIFECYCLE
    // =====================================

    private void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;          // 2D: selalu terdengar jelas
        source.ignoreListenerPause = true; // tetap bunyi walau game dihentikan
    }

    private void Start()
    {
        finalEndingController = FindAnyObjectByType<FinalEndingUI>(FindObjectsInactive.Include);

        if (gameOverPanel == null)
            gameOverPanel = FindPanel("gameover");

        if (badEndingPanel == null)
            badEndingPanel = FindPanel("badending");

        if (victoryPanel == null)
            victoryPanel = FindPanel("victory");

        if (victoryPanel == null)
            victoryPanel = FindPanel("sectorcomplete");

        if (finalEndingPanel == null)
            finalEndingPanel = FindPanel("finalending");

        if (logEvents)
        {
            Debug.Log(
                "[EndSFX] Panel ditemukan: GameOver=" + Name(gameOverPanel) +
                ", BadEnding=" + Name(badEndingPanel) +
                ", Victory=" + Name(victoryPanel) +
                ", FinalEnding=" + Name(finalEndingPanel));
        }

        // Catat kondisi awal agar panel yang sudah aktif sejak scene dimuat tidak memicu suara.
        gameOverWasOpen = IsOpen(gameOverPanel);
        badEndingWasOpen = IsOpen(badEndingPanel);
        victoryWasOpen = IsOpen(victoryPanel);
        finalEndingWasOpen = IsOpen(finalEndingPanel) ||
                             (finalEndingController != null && finalEndingController.IsEndingShown);
    }

    // Update tetap berjalan saat Time.timeScale = 0 (Game Over / Victory / Final Ending).
    private void Update()
    {
        Check(gameOverPanel, ref gameOverWasOpen, gameOverClip, gameOverVolume, "Game Over", true);
        Check(badEndingPanel, ref badEndingWasOpen, badEndingClip, badEndingVolume, "Bad Ending", true);

        // Di sektor terakhir (Sektor 3), lewati Victory biasa agar tidak bentrok dengan Final Ending.
        bool isFinalSectorActive = finalEndingController != null && finalEndingController.isActiveAndEnabled;
        if (!isFinalSectorActive)
            Check(victoryPanel, ref victoryWasOpen, victoryClip, victoryVolume, "Victory", false);

        if (finalEndingPanel != null)
        {
            Check(finalEndingPanel, ref finalEndingWasOpen, finalEndingClip, finalEndingVolume, "Final Ending", false);
        }
        else if (finalEndingController != null)
        {
            bool open = finalEndingController.IsEndingShown;
            if (open && !finalEndingWasOpen)
                Trigger(finalEndingClip, finalEndingVolume, "Final Ending", false);
            finalEndingWasOpen = open;
        }
    }


    // =====================================
    // DETEKSI PANEL MUNCUL
    // =====================================

    private void Check(
        GameObject panel, ref bool wasOpen,
        AudioClip clip, float volume, string label, bool isLoss)
    {
        bool open = IsOpen(panel);

        if (open && !wasOpen)
            Trigger(clip, volume, label, isLoss);

        wasOpen = open;
    }

    private static bool IsOpen(GameObject panel)
    {
        return panel != null && panel.activeInHierarchy;
    }

    private static string Name(GameObject go)
    {
        return go != null ? go.name : "(tidak ditemukan)";
    }

    private void Trigger(AudioClip clip, float volume, string label, bool isLoss)
    {
        if (logEvents)
            Debug.Log("[EndSFX] " + label + " muncul.");

        if (isLoss)
        {
            // Kalah: BGM hilang, ambient mengecil.
            if (silenceMusicOnLose)
                MusicSilencer.Silence(this, musicFadeSeconds);

            if (lowerAmbientOnLose)
                LowerAmbient(ambientMultiplierOnLose);
        }
        else if (duckMusicOnVictory)
        {
            DuckMusic(duckSeconds, duckMultiplier);
        }

        if (clip == null)
            return;

        if (delay > 0f)
            StartCoroutine(PlayAfterDelay(clip, volume));
        else
            source.PlayOneShot(clip, volume);
    }

    private IEnumerator PlayAfterDelay(AudioClip clip, float volume)
    {
        yield return new WaitForSecondsRealtime(delay);

        source.PlayOneShot(clip, volume);
    }


    // =====================================
    // CARI PANEL BERDASARKAN NAMA
    // =====================================

    private GameObject FindPanel(string keyword)
    {
        GameObject best = null;
        int bestScore = 0;

        Transform[] all = Resources.FindObjectsOfTypeAll<Transform>();

        foreach (Transform t in all)
        {
            if (t == null || t.gameObject.scene != gameObject.scene)
                continue;

            string lower = t.name.ToLowerInvariant().Replace(" ", "").Replace("_", "");

            if (!lower.Contains(keyword))
                continue;

            int score = lower.EndsWith("panel") ? 2 : 1;

            if (score > bestScore)
            {
                bestScore = score;
                best = t.gameObject;
            }
        }

        return best;
    }


    // =====================================
    // PANGGILAN KE MANAGER LAIN (LEWAT REFLECTION)
    // =====================================

    private static void DuckMusic(float seconds, float multiplier)
    {
        System.Type type = System.Type.GetType("SceneMusicManager");

        if (type == null)
            return;

        System.Reflection.MethodInfo method = type.GetMethod(
            "Duck",
            new[] { typeof(float), typeof(float) });

        if (method != null)
            method.Invoke(null, new object[] { seconds, multiplier });
    }

    private static void LowerAmbient(float multiplier)
    {
        System.Type type = System.Type.GetType("AmbientSoundManager");

        if (type == null)
            return;

        System.Reflection.PropertyInfo property = type.GetProperty("Instance");

        object instance = property != null ? property.GetValue(null) : null;

        System.Reflection.MethodInfo method = type.GetMethod(
            "SetExternalMultiplier",
            new[] { typeof(float) });

        if (instance != null && method != null)
            method.Invoke(instance, new object[] { multiplier });
    }
}
