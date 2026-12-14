using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Suara lingkungan (angin, rumput, burung, dll.) sebagai lapisan TERPISAH dari BGM.
/// Memakai AudioSource sendiri, jadi tidak menggantikan atau memotong musik.
/// Per scene bisa punya suara dasar yang berulang (loop) dan suara acak yang muncul
/// sesekali dengan posisi kiri-kanan acak. Berpindah scene = crossfade lembut; suara
/// yang sama di scene berikutnya berlanjut tanpa putus.
/// Letakkan di Scn_MainMenu, jadikan prefab, lalu taruh juga di scene lain
/// (duplikat menghapus dirinya sendiri).
/// </summary>
public class AmbientSoundManager : MonoBehaviour
{
    public static AmbientSoundManager Instance { get; private set; }

    [System.Serializable]
    public class AmbientScene
    {
        [Tooltip("Nama scene persis seperti di Build Settings, mis. Scn_Sector1")]
        public string sceneName;

        [Header("Suara dasar (loop), mis. angin di rumput")]
        public AudioClip loopClip;
        [Range(0f, 1f)] public float loopVolume = 0.3f;

        [Header("Suara acak sesekali, mis. burung, gemerisik daun")]
        public AudioClip[] randomClips;
        [Range(0f, 1f)] public float randomVolume = 0.35f;
        [Tooltip("Jeda antar suara acak (detik): X = tercepat, Y = terlama")]
        public Vector2 randomInterval = new Vector2(8f, 20f);
    }

    [Header("Ambient per scene")]
    [SerializeField] private AmbientScene[] scenes;

    [Header("Scene yang tidak ada di daftar")]
    [Tooltip("Kosongkan Loop Clip dan Random Clips agar ambient sebelumnya tetap berlanjut (cocok untuk scene Settings / Pause).")]
    [SerializeField] private AmbientScene fallback;

    [Header("Volume & transisi")]
    [Tooltip("Volume keseluruhan ambient (bisa dihubungkan ke slider di menu Settings)")]
    [SerializeField, Range(0f, 1f)] private float ambientMasterVolume = 0.5f;
    [SerializeField, Min(0.1f)] private float fadeTime = 2.5f;
    [Tooltip("Ambient dikecilkan saat game dihentikan (Game Over, Victory, kartu intro). 1 = mati.")]
    [SerializeField, Range(0f, 1f)] private float pausedMultiplier = 0.5f;

    [Header("Angin 'bernapas' (agar tidak terdengar seperti rekaman berulang)")]
    [Tooltip("Seberapa besar volume naik-turun pelan. 0 = rata.")]
    [SerializeField, Range(0f, 0.6f)] private float swellAmount = 0.25f;
    [SerializeField, Min(0.01f)] private float swellSpeed = 0.12f;

    [Header("Debug")]
    [SerializeField] private bool logChanges = true;

    // Dipanggil dari luar (mis. EndScreenSFX saat kalah). Kembali ke 1 otomatis saat scene dimuat.
    public void SetExternalMultiplier(float multiplier)
    {
        externalTarget = Mathf.Clamp01(multiplier);
    }

    public float MasterVolume
    {
        get => ambientMasterVolume;
        set => ambientMasterVolume = Mathf.Clamp01(value);
    }

    private AudioSource[] loops;
    private AudioSource[] oneShots;

    private readonly float[] baseVolume = new float[2];
    private readonly float[] gain = new float[2];
    private readonly float[] targetGain = new float[2];

    private AudioClip currentLoopClip;
    private AmbientScene current;

    private float pauseFactor = 1f;
    private float externalTarget = 1f;
    private float externalFactor = 1f;
    private float nextRandomTime = 0f;
    private int lastRandomIndex = -1;
    private int nextOneShot = 0;


    // =====================================
    // LIFECYCLE
    // =====================================

    private void Awake()
    {
        // Hanya satu manager; duplikat dihapus.
        if (Instance != null && Instance != this)
        {
            enabled = false; // cegah Start/Update berjalan pada duplikat
            Destroy(gameObject);
            return;
        }

        Instance = this;

        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        // Dua sumber untuk suara dasar (crossfade), dua untuk suara acak (bergantian).
        loops = new AudioSource[2];
        oneShots = new AudioSource[2];

        for (int i = 0; i < 2; i++)
        {
            loops[i] = CreateSource(true);
            oneShots[i] = CreateSource(false);
        }

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private AudioSource CreateSource(bool loop)
    {
        AudioSource s = gameObject.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.loop = loop;
        s.spatialBlend = 0f;           // 2D
        s.ignoreListenerPause = true;  // tetap bunyi saat game dihentikan
        s.volume = 0f;

        return s;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Instance = null;
        }
    }

    private void Start()
    {
        ApplyScene(SceneManager.GetActiveScene().name);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Scene tambahan (mis. panel Pause) tidak mengganti ambient.
        if (mode == LoadSceneMode.Additive)
            return;

        // Scene baru: ambient kembali normal (setelah dikecilkan saat kalah).
        externalTarget = 1f;

        ApplyScene(scene.name);
    }


    // =====================================
    // PILIH AMBIENT UNTUK SCENE
    // =====================================

    private void ApplyScene(string sceneName)
    {
        AmbientScene entry = null;

        if (scenes != null)
        {
            foreach (AmbientScene s in scenes)
            {
                if (s != null && s.sceneName == sceneName)
                {
                    entry = s;
                    break;
                }
            }
        }

        if (entry == null)
            entry = fallback;

        bool empty = entry == null ||
            (entry.loopClip == null &&
             (entry.randomClips == null || entry.randomClips.Length == 0));

        // Tidak ada ambient untuk scene ini: yang sebelumnya dilanjutkan.
        if (empty)
        {
            if (logChanges)
            {
                Debug.Log(
                    "[Ambient] Tidak ada ambient untuk scene '" + sceneName +
                    "'. Ambient sebelumnya dilanjutkan.");
            }

            return;
        }

        if (logChanges)
        {
            Debug.Log(
                "[Ambient] " + sceneName + " -> " +
                (entry.loopClip != null ? entry.loopClip.name : "(tanpa loop)"));
        }

        current = entry;

        SetLoop(entry.loopClip, entry.loopVolume);

        ScheduleNextRandom(true);
    }

    private void SetLoop(AudioClip clip, float volume)
    {
        // Suara dasar sama: biarkan berlanjut, hanya sesuaikan volumenya.
        if (clip != null && clip == currentLoopClip)
        {
            for (int i = 0; i < 2; i++)
            {
                if (targetGain[i] > 0f)
                    baseVolume[i] = volume;
            }

            return;
        }

        // Fade-out semua suara dasar yang sedang aktif.
        for (int i = 0; i < 2; i++)
            targetGain[i] = 0f;

        currentLoopClip = clip;

        if (clip == null)
            return;

        // Sumber dengan gain terendah dipakai untuk suara baru.
        int next = gain[0] <= gain[1] ? 0 : 1;

        AudioSource source = loops[next];

        source.clip = clip;
        source.time = Random.Range(0f, clip.length * 0.9f); // mulai di titik acak
        source.volume = 0f;
        source.Play();

        baseVolume[next] = volume;
        gain[next] = 0f;
        targetGain[next] = 1f;
    }


    // =====================================
    // UPDATE
    // =====================================

    private void Update()
    {
        if (loops == null)
            return;

        float dt = Time.unscaledDeltaTime;

        // Ambient mengecil halus saat game dihentikan.
        pauseFactor = Mathf.MoveTowards(
            pauseFactor, Time.timeScale == 0f ? pausedMultiplier : 1f, dt * 2f);

        externalFactor = Mathf.MoveTowards(externalFactor, externalTarget, dt * 1.5f);

        // Volume naik-turun pelan seperti hembusan angin.
        float swell = 1f - swellAmount +
            swellAmount * Mathf.PerlinNoise(Time.unscaledTime * swellSpeed, 0.37f);

        for (int i = 0; i < 2; i++)
        {
            gain[i] = Mathf.MoveTowards(
                gain[i], targetGain[i], dt / Mathf.Max(0.1f, fadeTime));

            AudioSource s = loops[i];

            if (!s.isPlaying)
                continue;

            s.volume = Mathf.Clamp01(
                baseVolume[i] * gain[i] * swell * pauseFactor * ambientMasterVolume * externalFactor);

            if (gain[i] <= 0.0001f && targetGain[i] <= 0f)
                s.Stop();
        }

        UpdateRandom();
    }


    // =====================================
    // SUARA ACAK
    // =====================================

    private void UpdateRandom()
    {
        if (current == null ||
            current.randomClips == null ||
            current.randomClips.Length == 0)
            return;

        // Tidak ada burung saat game dihentikan atau ambient sedang dikecilkan.
        if (Time.timeScale == 0f || externalTarget < 0.99f)
            return;

        if (Time.unscaledTime < nextRandomTime)
            return;

        ScheduleNextRandom(false);
        PlayRandom();
    }

    private void ScheduleNextRandom(bool first)
    {
        if (current == null)
            return;

        float min = Mathf.Max(1f, current.randomInterval.x);
        float max = Mathf.Max(min, current.randomInterval.y);

        float wait = Random.Range(min, max);

        // Suara acak pertama muncul lebih cepat.
        if (first)
            wait *= 0.5f;

        nextRandomTime = Time.unscaledTime + wait;
    }

    private void PlayRandom()
    {
        AudioClip[] clips = current.randomClips;

        // Pilih klip yang berbeda dari sebelumnya.
        int index = Random.Range(0, clips.Length);

        if (clips.Length > 1)
        {
            index = Random.Range(0, clips.Length - 1);

            if (lastRandomIndex >= 0 && index >= lastRandomIndex)
                index++;
        }

        lastRandomIndex = index;

        AudioClip clip = clips[index];

        if (clip == null)
            return;

        AudioSource source = oneShots[nextOneShot];
        nextOneShot = (nextOneShot + 1) % oneShots.Length;

        source.panStereo = Random.Range(-0.8f, 0.8f); // datang dari kiri atau kanan
        source.pitch = Random.Range(0.94f, 1.06f);
        source.PlayOneShot(clip, current.randomVolume * ambientMasterVolume * pauseFactor);
    }
}
