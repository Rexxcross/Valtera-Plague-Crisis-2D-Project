using System.Collections;
using UnityEngine;

/// <summary>
/// SFX untuk panel Game Over, Bad Ending, dan Victory. Berbunyi tepat saat panel
/// muncul, apa pun script yang memunculkannya (tidak perlu mengubah script lain).
/// Saat KALAH (Game Over / Bad Ending): BGM dihilangkan dengan fade-out dan ambient
/// dikecilkan. Saat Victory: BGM hanya dikecilkan sementara.
/// Panel dicari otomatis berdasarkan nama (GameOverPanel, BadEndingPanel, VictoryPanel
/// atau SectorCompletePanel), atau seret manual di Inspector.
/// Jadikan prefab lalu taruh di setiap scene sektor.
/// </summary>
public class EndScreenSFX : MonoBehaviour
{
    [Header("Panel (kosongkan agar dicari otomatis berdasarkan nama)")]
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private GameObject badEndingPanel;
    [SerializeField] private GameObject victoryPanel;

    [Header("Game Over (gauge lokal penuh)")]
    [SerializeField] private AudioClip gameOverClip;
    [SerializeField, Range(0f, 1f)] private float gameOverVolume = 0.9f;

    [Header("Bad Ending (gauge global penuh)")]
    [SerializeField] private AudioClip badEndingClip;
    [SerializeField, Range(0f, 1f)] private float badEndingVolume = 0.9f;

    [Header("Victory (sektor selesai)")]
    [SerializeField] private AudioClip victoryClip;
    [SerializeField, Range(0f, 1f)] private float victoryVolume = 0.9f;

    [Header("Saat KALAH (Game Over / Bad Ending)")]
    [Tooltip("BGM dihilangkan dengan fade-out, dan kembali otomatis saat scene dimuat ulang")]
    [SerializeField] private bool silenceMusicOnLose = true;
    [SerializeField, Min(0f)] private float musicFadeSeconds = 1f;
    [Tooltip("Ambient (angin, rumput) dikecilkan agar suasana kalah terasa sunyi")]
    [SerializeField] private bool lowerAmbientOnLose = true;
    [SerializeField, Range(0f, 1f)] private float ambientMultiplierOnLose = 0.2f;

    [Header("Saat Victory")]
    [Tooltip("BGM dikecilkan sementara agar suara Victory terdengar (butuh SceneMusicManager dengan fungsi Duck)")]
    [SerializeField] private bool duckMusicOnVictory = true;
    [SerializeField, Min(0.5f)] private float duckSeconds = 4f;
    [SerializeField, Range(0.05f, 1f)] private float duckMultiplier = 0.25f;

    [Header("Opsi")]
    [Tooltip("Jeda sebelum suara dimulai (detik). 0 = tepat saat panel muncul.")]
    [SerializeField, Min(0f)] private float delay = 0f;

    [Tooltip("Tulis di Console saat panel terdeteksi muncul (untuk pengecekan)")]
    [SerializeField] private bool logEvents = false;

    private AudioSource source;

    private bool gameOverWasOpen;
    private bool badEndingWasOpen;
    private bool victoryWasOpen;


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
        if (gameOverPanel == null)
            gameOverPanel = FindPanel("gameover");

        if (badEndingPanel == null)
            badEndingPanel = FindPanel("badending");

        if (victoryPanel == null)
            victoryPanel = FindPanel("victory");

        if (victoryPanel == null)
            victoryPanel = FindPanel("sectorcomplete");

        if (logEvents)
        {
            Debug.Log(
                "[EndSFX] Panel ditemukan: GameOver=" + Name(gameOverPanel) +
                ", BadEnding=" + Name(badEndingPanel) +
                ", Victory=" + Name(victoryPanel));
        }

        // Catat kondisi awal agar panel yang sudah aktif sejak scene dimuat tidak memicu suara.
        gameOverWasOpen = IsOpen(gameOverPanel);
        badEndingWasOpen = IsOpen(badEndingPanel);
        victoryWasOpen = IsOpen(victoryPanel);
    }

    // Update tetap berjalan saat Time.timeScale = 0 (Game Over / Victory).
    private void Update()
    {
        Check(gameOverPanel, ref gameOverWasOpen, gameOverClip, gameOverVolume, "Game Over", true);
        Check(badEndingPanel, ref badEndingWasOpen, badEndingClip, badEndingVolume, "Bad Ending", true);
        Check(victoryPanel, ref victoryWasOpen, victoryClip, victoryVolume, "Victory", false);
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

    // Mencari objek (termasuk yang nonaktif) di scene ini yang namanya memuat kata kunci.
    // Nama berakhiran "panel" diutamakan agar yang dipilih adalah panel induknya.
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
    // Tidak error jika script tujuan tidak ada di project.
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