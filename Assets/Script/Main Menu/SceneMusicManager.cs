using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

/// <summary>
/// Musik latar berbeda per scene (crossfade) + DUCKING + sinkronisasi penuh dengan slider Musik.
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

    [Header("Lagu per Scene")]
    [SerializeField] private List<SceneTrack> tracks = new List<SceneTrack>();
    [SerializeField, Range(0.1f, 5f)] private float crossfadeTime = 1.5f;
    [SerializeField] private bool loop = true;

    [Header("Ducking (BGM mengecil saat ada aktivitas)")]
    [SerializeField] private bool duckingEnabled = true;
    [SerializeField, Range(0.05f, 1f)] private float duckedMultiplier = 0.4f;
    [SerializeField, Range(0.01f, 0.5f)] private float attackTime = 0.06f;
    [SerializeField, Range(0f, 5f)] private float holdTime = 0.7f;
    [SerializeField, Range(0.1f, 5f)] private float releaseTime = 1.2f;

    [Header("Apa yang dianggap aktivitas")]
    [SerializeField] private bool duckOnKeyboard = true;
    [SerializeField] private bool duckOnMouseClick = true;
    [SerializeField] private bool duckOnGamepad = true;
    [SerializeField] private bool duckOnMouseMove = false;
    [SerializeField] private bool duckWhileHeld = false;

    [Header("Pause")]
    [SerializeField, Range(0.05f, 1f)] private float pausedMultiplier = 1f;

    [Header("Debug")]
    [SerializeField] private bool logChanges = false;

    private class Voice
    {
        public AudioSource src;
        public float fade;
        public float fadeTarget;
        public float baseVolume;
    }

    private Voice[] voices;
    private int activeIndex = -1;
    private bool isDuplicate;

    private float duckLevel = 1f;
    private float duckTimer;
    private float activeDuckMultiplier = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoSpawnIfMissing()
    {
        if (Instance != null)
            return;

        GameObject prefab = Resources.Load<GameObject>("SceneMusicManager");
        if (prefab != null)
            Instantiate(prefab);
    }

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
        DontDestroyOnLoad(gameObject);

        voices = new Voice[2];

        for (int i = 0; i < voices.Length; i++)
        {
            AudioSource s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0f;
            s.volume = 0f;
            s.mute = GameSettings.MusicVolume <= 0.0001f;
            s.ignoreListenerPause = true;

            voices[i] = new Voice { src = s };
        }

        SceneManager.sceneLoaded += OnSceneLoaded;
        GameSettings.VolumeChanged += ApplyImmediateVolume;
    }

    private void Start()
    {
        if (isDuplicate)
            return;

        PlayForScene(SceneManager.GetActiveScene());
    }

    private void OnDestroy()
    {
        if (isDuplicate)
            return;

        if (Instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            GameSettings.VolumeChanged -= ApplyImmediateVolume;
            Instance = null;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single)
            return;

        PlayForScene(scene);
    }

    public void ApplyImmediateVolume()
    {
        if (voices == null)
            return;

        float musicVol = GameSettings.MusicVolume;
        bool muted = musicVol <= 0.0001f;

        for (int i = 0; i < voices.Length; i++)
        {
            Voice v = voices[i];
            if (v == null || v.src == null)
                continue;

            float smooth = Mathf.SmoothStep(0f, 1f, v.fade);
            v.src.mute = muted;
            v.src.volume = muted ? 0f : smooth * v.baseVolume * duckLevel * musicVol;
        }
    }

    private void PlayForScene(Scene scene)
    {
        SceneTrack track = FindTrack(scene.name);

        if (track == null || track.clip == null)
        {
            if (logChanges)
                Debug.Log("[Music] '" + scene.name + "': tidak ada entri, musik dilanjutkan.");
            return;
        }

        if (activeIndex >= 0 && voices[activeIndex].src.clip == track.clip)
        {
            Voice current = voices[activeIndex];
            current.baseVolume = track.volume;
            current.fadeTarget = 1f;
            current.src.mute = GameSettings.MusicVolume <= 0.0001f;

            if (!current.src.isPlaying)
                current.src.Play();

            ApplyImmediateVolume();
            return;
        }

        if (activeIndex >= 0)
            voices[activeIndex].fadeTarget = 0f;

        int next = (activeIndex + 1) % voices.Length;
        Voice v = voices[next];

        v.src.Stop();
        v.src.clip = track.clip;
        v.src.loop = loop;
        v.src.mute = GameSettings.MusicVolume <= 0.0001f;
        v.src.volume = 0f;
        v.fade = 0f;
        v.fadeTarget = 1f;
        v.baseVolume = track.volume;
        v.src.Play();

        activeIndex = next;
    }

    private SceneTrack FindTrack(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
            return null;

        string target = sceneName.Trim();

        for (int i = 0; i < tracks.Count; i++)
        {
            if (tracks[i] != null &&
                !string.IsNullOrWhiteSpace(tracks[i].sceneName) &&
                string.Equals(tracks[i].sceneName.Trim(), target, StringComparison.OrdinalIgnoreCase))
            {
                return tracks[i];
            }
        }

        return null;
    }

    private void Update()
    {
        if (isDuplicate || voices == null)
            return;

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

        if (Time.timeScale <= 0.0001f)
            target = Mathf.Min(target, pausedMultiplier);

        if (target < duckLevel)
            duckLevel = Mathf.MoveTowards(duckLevel, target, dt / Mathf.Max(0.005f, attackTime));
        else
            duckLevel = Mathf.MoveTowards(duckLevel, target, dt / Mathf.Max(0.005f, releaseTime));
    }

    private void UpdateVoices(float dt)
    {
        float musicVol = GameSettings.MusicVolume;
        bool muted = musicVol <= 0.0001f;

        for (int i = 0; i < voices.Length; i++)
        {
            Voice v = voices[i];

            if (!v.src.isPlaying)
                continue;

            v.fade = Mathf.MoveTowards(v.fade, v.fadeTarget, dt / Mathf.Max(0.01f, crossfadeTime));

            float smooth = Mathf.SmoothStep(0f, 1f, v.fade);
            v.src.mute = muted;
            v.src.volume = muted ? 0f : smooth * v.baseVolume * duckLevel * musicVol;

            if (v.fadeTarget <= 0f && v.fade <= 0f)
                v.src.Stop();
        }
    }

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

    public static void Duck()
    {
        if (Instance != null)
            Instance.RequestDuck(Instance.holdTime, Instance.duckedMultiplier);
    }

    public static void Duck(float holdSeconds)
    {
        if (Instance != null)
            Instance.RequestDuck(holdSeconds, Instance.duckedMultiplier);
    }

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

        activeDuckMultiplier = duckTimer > 0f
            ? Mathf.Min(activeDuckMultiplier, multiplier)
            : multiplier;

        duckTimer = Mathf.Max(duckTimer, hold);
    }
}
