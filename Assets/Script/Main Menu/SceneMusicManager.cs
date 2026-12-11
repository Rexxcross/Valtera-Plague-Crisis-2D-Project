using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

/// <summary>
/// Musik latar berbeda per scene (crossfade) + DUCKING:
/// BGM mengecil saat pemain menekan/melakukan sesuatu, lalu kembali normal saat idle.
/// Pasang di Scn_MainMenu, jadikan prefab, dan taruh di scene lain (duplikat menghapus dirinya).
/// </summary>
public class SceneMusicManager : MonoBehaviour
{
    [Serializable]
    public class SceneTrack
    {
        public string sceneName;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 0.6f;
    }

    public static SceneMusicManager Instance { get; private set; }

    // =====================================
    // PENGATURAN
    // =====================================

    [Header("Lagu per Scene")]
    [SerializeField] private List<SceneTrack> tracks = new List<SceneTrack>();
    [SerializeField, Range(0.1f, 5f)] private float crossfadeTime = 1.5f;
    [SerializeField] private bool loop = true;

    [Header("Ducking (BGM mengecil saat ada aktivitas)")]
    [SerializeField] private bool duckingEnabled = true;

    [Tooltip("Volume BGM saat ducking. 0.4 = turun ke 40%.")]
    [SerializeField, Range(0.05f, 1f)] private float duckedMultiplier = 0.4f;

    [Tooltip("Lama turun ke volume ducking (detik). Kecil = langsung responsif.")]
    [SerializeField, Range(0.01f, 0.5f)] private float attackTime = 0.06f;

    [Tooltip("Lama BGM bertahan pelan sejak aktivitas terakhir (detik).")]
    [SerializeField, Range(0f, 5f)] private float holdTime = 0.7f;

    [Tooltip("Lama BGM naik kembali ke normal setelah idle (detik).")]
    [SerializeField, Range(0.1f, 5f)] private float releaseTime = 1.2f;

    [Header("Apa yang dianggap aktivitas")]
    [SerializeField] private bool duckOnKeyboard = true;
    [SerializeField] private bool duckOnMouseClick = true;
    [SerializeField] private bool duckOnGamepad = true;

    [Tooltip("Gerakan mouse juga dianggap aktivitas (hover tombol menu).")]
    [SerializeField] private bool duckOnMouseMove = false;

    [Tooltip("Mati: menahan tombol (mis. WASD) hanya menurunkan BGM saat awal ditekan.\n" +
             "Nyala: BGM tetap pelan selama ada tombol yang ditahan.")]
    [SerializeField] private bool duckWhileHeld = false;

    [Header("Pause")]
    [Tooltip("Volume BGM saat Time.timeScale = 0 (pause / kartu intro). 1 = tidak berubah.")]
    [SerializeField, Range(0.05f, 1f)] private float pausedMultiplier = 1f;

    [Header("Debug")]
    [SerializeField] private bool logChanges = false;

    // =====================================
    // STATE
    // =====================================

    private class Voice
    {
        public AudioSource src;
        public float fade;        // 0..1 (crossfade)
        public float fadeTarget;  // 0 atau 1
        public float baseVolume;  // volume dari daftar Tracks
    }

    private Voice[] voices;
    private int activeIndex = -1;
    private bool isDuplicate;

    private float duckLevel = 1f;   // pengali ducking saat ini (1 = normal)
    private float duckTimer;        // sisa waktu tahan
    private float activeDuckMultiplier = 1f;

    // =====================================
    // LIFECYCLE
    // =====================================

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            // Nonaktifkan dulu agar Start/Update duplikat tidak sempat jalan.
            isDuplicate = true;
            enabled = false;
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        voices = new Voice[2];

        for (int i = 0; i < voices.Length; i++)
        {
            AudioSource s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0f;
            s.volume = 0f;
            s.ignoreListenerPause = true;

            voices[i] = new Voice { src = s };
        }

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start()
    {
        if (isDuplicate)
            return;

        // sceneLoaded tidak terpanggil untuk scene tempat manager dibuat.
        PlayForScene(SceneManager.GetActiveScene());
    }

    private void OnDestroy()
    {
        if (isDuplicate)
            return;

        if (Instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Instance = null;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Scene additive (pause, settings) tidak mengganti musik.
        if (mode != LoadSceneMode.Single)
            return;

        PlayForScene(scene);
    }

    // =====================================
    // PILIH LAGU
    // =====================================

    private void PlayForScene(Scene scene)
    {
        SceneTrack track = FindTrack(scene.name);

        // Scene tanpa entri: lanjutkan musik sebelumnya.
        if (track == null || track.clip == null)
        {
            if (logChanges)
                Debug.Log("[Music] '" + scene.name + "': tidak ada entri, musik dilanjutkan.");
            return;
        }

        // Lagu sama: jangan diulang dari awal, cukup sesuaikan volumenya.
        if (activeIndex >= 0 && voices[activeIndex].src.clip == track.clip)
        {
            Voice current = voices[activeIndex];
            current.baseVolume = track.volume;
            current.fadeTarget = 1f;

            if (!current.src.isPlaying)
                current.src.Play();

            if (logChanges)
                Debug.Log("[Music] '" + scene.name + "': lagu sama (" + track.clip.name + "), tidak diulang.");
            return;
        }

        // Crossfade: voice lama memudar, voice lain memutar lagu baru.
        if (activeIndex >= 0)
            voices[activeIndex].fadeTarget = 0f;

        int next = (activeIndex + 1) % voices.Length;
        Voice v = voices[next];

        v.src.Stop();
        v.src.clip = track.clip;
        v.src.loop = loop;
        v.src.volume = 0f;
        v.fade = 0f;
        v.fadeTarget = 1f;
        v.baseVolume = track.volume;
        v.src.Play();

        activeIndex = next;

        if (logChanges)
            Debug.Log("[Music] '" + scene.name + "': memutar " + track.clip.name);
    }

    private SceneTrack FindTrack(string sceneName)
    {
        for (int i = 0; i < tracks.Count; i++)
        {
            if (tracks[i] != null && tracks[i].sceneName == sceneName)
                return tracks[i];
        }

        return null;
    }

    // =====================================
    // UPDATE: INPUT, DUCKING, CROSSFADE
    // =====================================

    private void Update()
    {
        if (isDuplicate || voices == null)
            return;

        // Waktu real agar tetap jalan saat Time.timeScale = 0.
        float dt = Time.unscaledDeltaTime;

        UpdateDucking(dt);
        UpdateVoices(dt);
    }

    private void UpdateDucking(float dt)
    {
        if (duckingEnabled && DetectActivity())
            RequestDuck(holdTime, duckedMultiplier);

        float target = 1f;

        if (duckingEnabled && duckTimer > 0f)
        {
            duckTimer -= dt;
            target = activeDuckMultiplier;
        }
        else
        {
            activeDuckMultiplier = 1f;
        }

        // BGM lebih pelan saat game di-pause (opsional).
        if (Time.timeScale <= 0.0001f)
            target = Mathf.Min(target, pausedMultiplier);

        // Turun = attack (cepat), naik = release (halus).
        if (target < duckLevel)
            duckLevel = Mathf.MoveTowards(duckLevel, target, dt / Mathf.Max(0.005f, attackTime));
        else
            duckLevel = Mathf.MoveTowards(duckLevel, target, dt / Mathf.Max(0.005f, releaseTime));
    }

    private void UpdateVoices(float dt)
    {
        for (int i = 0; i < voices.Length; i++)
        {
            Voice v = voices[i];

            if (!v.src.isPlaying)
                continue;

            v.fade = Mathf.MoveTowards(v.fade, v.fadeTarget, dt / Mathf.Max(0.01f, crossfadeTime));

            float smooth = Mathf.SmoothStep(0f, 1f, v.fade);
            v.src.volume = smooth * v.baseVolume * duckLevel;

            if (v.fadeTarget <= 0f && v.fade <= 0f)
                v.src.Stop();
        }
    }

    // =====================================
    // DETEKSI AKTIVITAS
    // =====================================

    private bool DetectActivity()
    {
#if ENABLE_INPUT_SYSTEM
        if (duckOnKeyboard)
        {
            Keyboard kb = Keyboard.current;

            if (kb != null)
            {
                if (duckWhileHeld ? kb.anyKey.isPressed : kb.anyKey.wasPressedThisFrame)
                    return true;
            }
        }

        if (duckOnMouseClick || duckOnMouseMove)
        {
            Mouse mouse = Mouse.current;

            if (mouse != null)
            {
                if (duckOnMouseClick)
                {
                    if (duckWhileHeld)
                    {
                        if (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed)
                            return true;
                    }
                    else if (mouse.leftButton.wasPressedThisFrame ||
                             mouse.rightButton.wasPressedThisFrame ||
                             mouse.middleButton.wasPressedThisFrame)
                    {
                        return true;
                    }
                }

                if (duckOnMouseMove && mouse.delta.ReadValue().sqrMagnitude > 4f)
                    return true;
            }
        }

        if (duckOnGamepad)
        {
            Gamepad pad = Gamepad.current;

            if (pad != null)
            {
                foreach (var control in pad.allControls)
                {
                    ButtonControl button = control as ButtonControl;

                    if (button == null)
                        continue;

                    if (duckWhileHeld ? button.isPressed : button.wasPressedThisFrame)
                        return true;
                }
            }
        }

        return false;
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (duckOnKeyboard && (duckWhileHeld ? Input.anyKey : Input.anyKeyDown))
            return true;

        if (duckOnMouseClick)
        {
            for (int b = 0; b < 3; b++)
            {
                if (duckWhileHeld ? Input.GetMouseButton(b) : Input.GetMouseButtonDown(b))
                    return true;
            }
        }

        if (duckOnMouseMove &&
            (Mathf.Abs(Input.GetAxis("Mouse X")) + Mathf.Abs(Input.GetAxis("Mouse Y"))) > 0.1f)
            return true;

        return false;
#else
        return false;
#endif
    }

    // =====================================
    // DUCKING DARI SCRIPT LAIN
    // =====================================

    /// <summary>Turunkan BGM dengan pengaturan bawaan.</summary>
    public static void Duck()
    {
        if (Instance != null)
            Instance.RequestDuck(Instance.holdTime, Instance.duckedMultiplier);
    }

    /// <summary>Turunkan BGM selama holdSeconds (volume bawaan).</summary>
    public static void Duck(float holdSeconds)
    {
        if (Instance != null)
            Instance.RequestDuck(holdSeconds, Instance.duckedMultiplier);
    }

    /// <summary>Turunkan BGM ke 'multiplier' (0..1) selama holdSeconds.</summary>
    public static void Duck(float holdSeconds, float multiplier)
    {
        if (Instance != null)
            Instance.RequestDuck(holdSeconds, multiplier);
    }

    private void RequestDuck(float hold, float multiplier)
    {
        if (!duckingEnabled || isDuplicate)
            return;

        multiplier = Mathf.Clamp(multiplier, 0.05f, 1f);

        // Jika sudah ducking, pakai yang paling pelan.
        activeDuckMultiplier = duckTimer > 0f
            ? Mathf.Min(activeDuckMultiplier, multiplier)
            : multiplier;

        duckTimer = Mathf.Max(duckTimer, hold);
    }
}