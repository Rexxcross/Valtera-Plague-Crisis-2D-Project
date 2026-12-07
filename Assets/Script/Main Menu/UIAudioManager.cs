using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public enum UISound
{
    None,
    Navigate,   // kursor menyentuh tombol / pindah pilihan dengan keyboard
    Click,      // klik biasa
    Back,       // kembali / tutup
    Open,       // buka panel (mis. Option)
    Success,    // konfirmasi berhasil (mis. Start)
    Error       // ditolak (mis. sektor terkunci)
}

/// <summary>
/// Pusat SFX antarmuka. Memakai beberapa AudioSource bergantian (voice pool) agar
/// suara yang beruntun tidak saling memotong, dan bertahan antar scene (DontDestroyOnLoad)
/// agar suara tombol Start tidak terputus saat pindah scene.
/// Otomatis memasang UIButtonSound di semua tombol.
/// </summary>
public class UIAudioManager : MonoBehaviour
{
    public static UIAudioManager Instance { get; private set; }

    private static float suppressNavigateUntil = 0f;

    [Header("Suara (drag dari Assets/Aset/Audio/SFX/UI)")]
    [SerializeField] private AudioClip navigateClip;
    [SerializeField] private AudioClip clickClip;
    [SerializeField] private AudioClip backClip;
    [SerializeField] private AudioClip openClip;
    [SerializeField] private AudioClip successClip;
    [SerializeField] private AudioClip errorClip;

    [Header("Volume")]
    [SerializeField, Range(0f, 1f)] private float volume = 0.8f;
    [Tooltip("Suara hover dibuat lebih pelan agar tidak melelahkan")]
    [SerializeField, Range(0f, 1f)] private float navigateVolume = 0.5f;

    [Header("Anti terpotong")]
    [Tooltip("Jumlah suara yang bisa berbunyi bersamaan tanpa saling memotong")]
    [SerializeField, Range(2, 16)] private int voices = 8;
    [Tooltip("Variasi nada kecil. Tiap suara memakai AudioSource sendiri, jadi tidak mengubah suara lain.")]
    [SerializeField, Range(0f, 0.2f)] private float pitchVariation = 0.03f;
    [Tooltip("Jarak minimal antar suara yang sama (detik). Mencegah dobel bunyi, tetap terasa instan.")]
    [SerializeField, Range(0f, 0.1f)] private float minInterval = 0.03f;

    private AudioSource[] pool;
    private int nextVoice = 0;

    private readonly Dictionary<AudioClip, float> lastPlayed =
        new Dictionary<AudioClip, float>();


    // =====================================
    // LIFECYCLE
    // =====================================

    private void Awake()
    {
        // Hanya satu manager; duplikat dihapus.
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        pool = new AudioSource[voices];

        for (int i = 0; i < voices; i++)
        {
            AudioSource s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;           // 2D: selalu terdengar jelas
            s.ignoreListenerPause = true;  // tetap bunyi saat game di-pause
            pool[i] = s;
        }

        SceneManager.sceneLoaded += OnSceneLoaded;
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
        EnsureButtonSounds();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureButtonSounds();
    }

    // Pasang UIButtonSound di tiap tombol yang belum punya (termasuk tombol di panel tersembunyi).
    private void EnsureButtonSounds()
    {
        Button[] buttons = FindObjectsByType<Button>(FindObjectsInactive.Include);

        foreach (Button button in buttons)
        {
            if (button != null && button.GetComponent<UIButtonSound>() == null)
                button.gameObject.AddComponent<UIButtonSound>();
        }
    }


    // =====================================
    // API
    // =====================================

    public static void Play(UISound sound)
    {
        if (Instance != null)
            Instance.PlayInternal(sound);
    }

    // Dipakai saat panel muncul dan memilih tombol pertama otomatis,
    // agar tidak ikut berbunyi "navigate".
    public static void SuppressNavigate(float seconds)
    {
        suppressNavigateUntil = Time.unscaledTime + seconds;
    }


    // =====================================
    // PUTAR
    // =====================================

    private AudioClip ClipFor(UISound sound)
    {
        switch (sound)
        {
            case UISound.Navigate: return navigateClip;
            case UISound.Click: return clickClip;
            case UISound.Back: return backClip != null ? backClip : clickClip;
            case UISound.Open: return openClip != null ? openClip : clickClip;
            case UISound.Success: return successClip != null ? successClip : clickClip;
            case UISound.Error: return errorClip;
            default: return null;
        }
    }

    private void PlayInternal(UISound sound)
    {
        if (sound == UISound.None || pool == null)
            return;

        if (sound == UISound.Navigate && Time.unscaledTime < suppressNavigateUntil)
            return;

        AudioClip clip = ClipFor(sound);

        if (clip == null)
            return;

        float now = Time.unscaledTime;

        float last;

        if (lastPlayed.TryGetValue(clip, out last) && now - last < minInterval)
            return;

        lastPlayed[clip] = now;

        AudioSource source = GetFreeVoice();

        source.clip = clip;
        source.volume = sound == UISound.Navigate ? navigateVolume : volume;
        source.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        source.Play();
    }

    // Cari AudioSource yang sedang menganggur; jika semua sibuk, pakai bergiliran.
    private AudioSource GetFreeVoice()
    {
        for (int i = 0; i < pool.Length; i++)
        {
            int index = (nextVoice + i) % pool.Length;

            if (!pool[index].isPlaying)
            {
                nextVoice = (index + 1) % pool.Length;
                return pool[index];
            }
        }

        AudioSource stolen = pool[nextVoice];
        nextVoice = (nextVoice + 1) % pool.Length;

        return stolen;
    }
}