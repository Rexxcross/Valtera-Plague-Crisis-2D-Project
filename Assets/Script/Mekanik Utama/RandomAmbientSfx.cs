using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Suara ambient ACAK (burung, tetesan air, dll.) yang berbunyi saat BGM aktif,
/// ikut mengecil saat BGM di-duck, tidak menumpuk sesama ambient, dan mengikuti slider Suasana.
/// </summary>
public class RandomAmbientSfx : MonoBehaviour
{
    [System.Serializable]
    public class AmbientClip
    {
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 0.5f;
        [Tooltip("Makin besar makin sering terpilih.")]
        [Min(0.01f)] public float weight = 1f;
    }

    [System.Serializable]
    public class AmbientProfile
    {
        [Tooltip("Nama scene persis seperti di Build Settings. Daftar klip kosong = scene ini hening.")]
        public string sceneName;
        public List<AmbientClip> clips = new List<AmbientClip>();

        [Tooltip("Jeda acak (detik) SETELAH suara selesai: x = minimum, y = maksimum.")]
        public Vector2 interval = new Vector2(8f, 20f);

        [Tooltip("Jeda sebelum ambient pertama setelah scene dimuat (detik).")]
        [Min(0f)] public float firstDelay = 4f;
    }

    public static RandomAmbientSfx Instance { get; private set; }

    [Header("Daftar per Scene")]
    [SerializeField] private List<AmbientProfile> scenes = new List<AmbientProfile>();

    [Header("Volume dan variasi")]
    [SerializeField, Range(0f, 1f)] private float masterVolume = 0.7f;
    [SerializeField, Range(0f, 0.3f)] private float pitchVariation = 0.08f;
    [SerializeField, Range(0f, 0.5f)] private float volumeVariation = 0.15f;
    [Tooltip("Posisi kiri-kanan acak. 0 = selalu tengah.")]
    [SerializeField, Range(0f, 1f)] private float panRange = 0.7f;
    [SerializeField, Range(0f, 2f)] private float fadeIn = 0.4f;
    [SerializeField, Range(0f, 3f)] private float fadeOut = 0.6f;

    [Header("Agar tidak menabrak BGM")]
    [Tooltip("Ambient hanya berbunyi pada scene yang memutar BGM.")]
    [SerializeField] private bool requireMusic = true;

    [Tooltip("Volume minimum AudioSource BGM agar dianggap sedang menyala.")]
    [SerializeField, Range(0f, 0.5f)] private float musicAudibleThreshold = 0.02f;

    [Tooltip("Ambient ikut mengecil saat BGM di-duck (aktivitas pemain).")]
    [SerializeField] private bool followMusicDucking = true;

    [Tooltip("Redam nada tinggi agar ambient duduk di belakang musik.")]
    [SerializeField] private bool softenHighs = true;
    [SerializeField, Range(500f, 22000f)] private float lowPassCutoff = 9000f;

    [Tooltip("Mati: ambient tidak pernah menumpuk dengan ambient lain.")]
    [SerializeField] private bool allowOverlap = false;

    [Tooltip("Jangan mulai suara baru saat Time.timeScale = 0 (pause, kartu intro, layar akhir).")]
    [SerializeField] private bool pauseWhenTimeStopped = true;

    [Header("Debug")]
    [SerializeField] private bool logChanges = false;

    private class Voice
    {
        public AudioSource src;
        public AudioLowPassFilter lowPass;
        public float baseVolume;
        public float length;
        public bool killing;
        public float killMul = 1f;
    }

    private const int VoiceCount = 2;
    private const float KillFadeTime = 0.8f;

    private static FieldInfo duckField;

    private Voice[] voices;
    private AmbientProfile profile;
    private float nextTime;
    private int lastIndex = -1;
    private bool isDuplicate;

    private SceneMusicManager music;
    private AudioSource[] musicSources;
    private float musicFindTimer;

    private float duckTarget = 1f;
    private float duckSmoothed = 1f;
    private float duckSampleTimer;

    public float MasterVolume
    {
        get => masterVolume;
        set => masterVolume = Mathf.Clamp01(value);
    }

    // =====================================
    // LIFECYCLE
    // =====================================

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            isDuplicate = true;
            enabled = false;
            Destroy(gameObject);
            return;
        }

        Instance = this;

        // Pastikan berada di root Hierarchy agar DontDestroyOnLoad tidak memunculkan warning.
        if (transform.parent != null)
            transform.SetParent(null, true);

        DontDestroyOnLoad(gameObject);

        voices = new Voice[VoiceCount];
        bool initialMuted = GameSettings.AmbientVolume <= 0.0001f;

        for (int i = 0; i < VoiceCount; i++)
        {
            GameObject go = new GameObject("AmbientVoice_" + i);
            go.transform.SetParent(transform, false);

            AudioSource s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = false;
            s.spatialBlend = 0f;
            s.mute = initialMuted;

            AudioLowPassFilter f = go.AddComponent<AudioLowPassFilter>();
            f.enabled = false;

            voices[i] = new Voice { src = s, lowPass = f };
        }

        if (duckField == null)
        {
            duckField = typeof(SceneMusicManager).GetField(
                "duckLevel", BindingFlags.Instance | BindingFlags.NonPublic);
        }

        SceneManager.sceneLoaded += OnSceneLoaded;
        GameSettings.VolumeChanged += ApplyImmediateAmbientVolume;
    }

    private void Start()
    {
        if (isDuplicate)
            return;

        ApplyProfile(SceneManager.GetActiveScene().name);
    }

    private void OnDestroy()
    {
        if (isDuplicate)
            return;

        if (Instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            GameSettings.VolumeChanged -= ApplyImmediateAmbientVolume;
            Instance = null;
        }
    }

    private void OnValidate()
    {
        for (int i = 0; i < scenes.Count; i++)
        {
            if (scenes[i] != null && scenes[i].interval.y < scenes[i].interval.x)
                scenes[i].interval.y = scenes[i].interval.x;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single)
            return;

        ApplyProfile(scene.name);
    }

    public void ApplyImmediateAmbientVolume()
    {
        if (voices == null)
            return;

        float ambientBus = GameSettings.AmbientVolume;
        bool muted = ambientBus <= 0.0001f;

        for (int i = 0; i < voices.Length; i++)
        {
            Voice v = voices[i];
            if (v == null || v.src == null)
                continue;

            v.src.mute = muted;
            if (muted)
                v.src.volume = 0f;
        }
    }

    // =====================================
    // PROFIL PER SCENE
    // =====================================

    private void ApplyProfile(string sceneName)
    {
        AmbientProfile p = FindProfile(sceneName);

        if (p == null)
        {
            if (logChanges)
                Debug.Log("[Ambient] '" + sceneName + "': tidak ada entri, profil sebelumnya dilanjutkan.");
            return;
        }

        if (p == profile)
            return;

        profile = p;
        lastIndex = -1;

        FadeOutAll();

        nextTime = Time.unscaledTime + p.firstDelay + Random.Range(0f, 2f);

        if (logChanges)
        {
            int count = p.clips != null ? p.clips.Count : 0;
            Debug.Log("[Ambient] '" + sceneName + "': " + count + " klip, ambient pertama dalam " +
                      (nextTime - Time.unscaledTime).ToString("0.0") + " detik.");
        }
    }

    private AmbientProfile FindProfile(string sceneName)
    {
        for (int i = 0; i < scenes.Count; i++)
        {
            if (scenes[i] != null && scenes[i].sceneName == sceneName)
                return scenes[i];
        }

        return null;
    }

    private void FadeOutAll()
    {
        for (int i = 0; i < voices.Length; i++)
        {
            if (voices[i].src.isPlaying)
                voices[i].killing = true;
        }
    }

    // =====================================
    // UPDATE
    // =====================================

    private void Update()
    {
        if (isDuplicate || voices == null)
            return;

        float dt = Time.unscaledDeltaTime;

        UpdateDuck(dt);
        UpdateVoices(dt);
        TrySchedule();
    }

    private void UpdateDuck(float dt)
    {
        duckSampleTimer -= dt;

        if (duckSampleTimer <= 0f)
        {
            duckSampleTimer = 0.05f;
            duckTarget = ReadMusicDuck();
        }

        duckSmoothed = Mathf.MoveTowards(duckSmoothed, duckTarget, dt * 6f);
    }

    private void UpdateVoices(float dt)
    {
        float ambientBus = GameSettings.AmbientVolume;
        bool muted = ambientBus <= 0.0001f;

        for (int i = 0; i < voices.Length; i++)
        {
            Voice v = voices[i];

            if (!v.src.isPlaying)
                continue;

            if (v.killing)
            {
                v.killMul = Mathf.MoveTowards(v.killMul, 0f, dt / KillFadeTime);

                if (v.killMul <= 0f)
                {
                    v.src.Stop();
                    continue;
                }
            }

            float t = v.src.time;
            float remain = v.length - t;

            float env = 1f;

            if (fadeIn > 0.001f)
                env = Mathf.Min(env, t / fadeIn);

            if (fadeOut > 0.001f)
                env = Mathf.Min(env, remain / fadeOut);

            env = Mathf.Clamp01(env);

            float duck = followMusicDucking ? duckSmoothed : 1f;

            v.src.mute = muted;
            v.src.volume = muted
                ? 0f
                : v.baseVolume * masterVolume * env * v.killMul * duck * ambientBus;
        }
    }

    private void TrySchedule()
    {
        if (profile == null || profile.clips == null || profile.clips.Count == 0)
            return;

        float now = Time.unscaledTime;

        if (now < nextTime)
            return;

        if (pauseWhenTimeStopped && Time.timeScale <= 0.0001f)
        {
            nextTime = now + 1f;
            return;
        }

        if (requireMusic && !MusicAudible())
        {
            nextTime = now + 1f;
            return;
        }

        if (!allowOverlap && AnyActivePlaying())
        {
            nextTime = now + 0.5f;
            return;
        }

        PlayOne();
    }

    private bool AnyActivePlaying()
    {
        for (int i = 0; i < voices.Length; i++)
        {
            if (voices[i].src.isPlaying && !voices[i].killing)
                return true;
        }

        return false;
    }

    // =====================================
    // MEMUTAR SATU AMBIENT
    // =====================================

    private bool PlayOne()
    {
        Voice v = FreeVoice();

        if (v == null)
            return false;

        int index = PickClipIndex();

        if (index < 0)
            return false;

        AmbientClip c = profile.clips[index];
        lastIndex = index;

        float pitch = 1f + Random.Range(-pitchVariation, pitchVariation);

        v.baseVolume = Mathf.Clamp01(
            c.volume * (1f + Random.Range(-volumeVariation, volumeVariation)));
        v.length = c.clip.length;
        v.killing = false;
        v.killMul = 1f;

        v.src.clip = c.clip;
        v.src.pitch = pitch;
        v.src.panStereo = Random.Range(-panRange, panRange);
        v.src.mute = GameSettings.AmbientVolume <= 0.0001f;
        v.src.volume = 0f;
        v.src.time = 0f;

        v.lowPass.enabled = softenHighs;

        if (softenHighs)
            v.lowPass.cutoffFrequency = lowPassCutoff;

        v.src.Play();

        float interval = Random.Range(profile.interval.x, profile.interval.y);
        float duration = allowOverlap ? 0f : v.length / Mathf.Max(0.1f, pitch);

        nextTime = Time.unscaledTime + duration + interval;

        if (logChanges)
            Debug.Log("[Ambient] memutar " + c.clip.name + ", berikutnya sekitar " +
                      (duration + interval).ToString("0") + " detik lagi.");

        return true;
    }

    private Voice FreeVoice()
    {
        for (int i = 0; i < voices.Length; i++)
        {
            if (!voices[i].src.isPlaying)
                return voices[i];
        }

        return null;
    }

    private int PickClipIndex()
    {
        List<AmbientClip> list = profile.clips;

        float total = 0f;

        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] == null || list[i].clip == null)
                continue;

            if (i == lastIndex && list.Count > 1)
                continue;

            total += list[i].weight;
        }

        if (total <= 0f)
            return -1;

        float r = Random.value * total;

        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] == null || list[i].clip == null)
                continue;

            if (i == lastIndex && list.Count > 1)
                continue;

            r -= list[i].weight;

            if (r <= 0f)
                return i;
        }

        return -1;
    }

    // =====================================
    // MEMBACA STATUS BGM
    // =====================================

    private bool MusicAudible()
    {
        FindMusic();

        if (music == null || musicSources == null)
            return true;

        float musicMul = GameSettings.MusicVolume;

        for (int i = 0; i < musicSources.Length; i++)
        {
            AudioSource s = musicSources[i];
            if (s == null || !s.isPlaying || s.clip == null)
                continue;

            // Jika pemain membisukan slider Musik (0%), BGM tetap dianggap aktif
            // sehingga suara Suasana tidak ikut mati.
            if (musicMul <= 0.0001f)
                return true;

            if (s.volume > musicAudibleThreshold * musicMul)
                return true;
        }

        return false;
    }

    private void FindMusic()
    {
        if (music != null)
            return;

        if (Time.unscaledTime < musicFindTimer)
            return;

        musicFindTimer = Time.unscaledTime + 1f;

        music = FindFirstObjectByType<SceneMusicManager>();

        if (music != null)
            musicSources = music.GetComponents<AudioSource>();
    }

    private float ReadMusicDuck()
    {
        if (!followMusicDucking)
            return 1f;

        FindMusic();

        if (music == null || duckField == null)
            return 1f;

        object value = duckField.GetValue(music);

        return value is float f ? Mathf.Clamp01(f) : 1f;
    }

    // =====================================
    // TES DARI EDITOR
    // =====================================

    [ContextMenu("Putar satu ambient sekarang (tes)")]
    private void PlayNowForTest()
    {
        if (!Application.isPlaying || voices == null || profile == null ||
            profile.clips == null || profile.clips.Count == 0)
        {
            Debug.LogWarning("[Ambient] Jalankan Play dulu dan pastikan scene aktif punya entri berisi klip.");
            return;
        }

        PlayOne();
    }
}
