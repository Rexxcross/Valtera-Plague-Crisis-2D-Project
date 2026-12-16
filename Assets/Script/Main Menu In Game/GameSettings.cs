using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum GameLanguage
{
    Indonesia = 0,
    English = 1
}

/// <summary>
/// Pengaturan permainan yang tersimpan (PlayerPrefs) dan langsung diterapkan:
/// volume (utama, musik, suasana), resolusi, layar penuh, dan bahasa.
/// Dimuat otomatis saat game dimulai, sebelum scene pertama.
/// </summary>
public static class GameSettings
{
    // Kunci Master sama dengan PauseMenu lama, jadi nilai yang sudah tersimpan tetap dipakai.
    private const string KeyMaster = "Valtera.MasterVolume";
    private const string KeyMusic = "Valtera.MusicVolume";
    private const string KeyAmbient = "Valtera.AmbientVolume";
    private const string KeyWidth = "Valtera.ResWidth";
    private const string KeyHeight = "Valtera.ResHeight";
    private const string KeyFullscreen = "Valtera.Fullscreen";
    private const string KeyLanguage = "Valtera.Language";

    public static float MasterVolume { get; private set; } = 1f;
    public static float MusicVolume { get; private set; } = 1f;
    public static float AmbientVolume { get; private set; } = 1f;
    public static int ResolutionWidth { get; private set; }
    public static int ResolutionHeight { get; private set; }
    public static bool Fullscreen { get; private set; }
    public static GameLanguage Language { get; private set; } = GameLanguage.Indonesia;

    public static event Action Changed;
    public static event Action LanguageChanged;

    private static float ambientBase = -1f;


    // =====================================
    // MULAI
    // =====================================

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        ambientBase = -1f;

        Load();
        ApplyAudio();

        // Resolusi hanya diterapkan jika pemain pernah mengubahnya.
        if (PlayerPrefs.HasKey(KeyWidth))
            ApplyDisplay();

        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Pengatur musik / ambient mungkin baru muncul di scene ini.
        ApplyAudio();
    }

    private static void Load()
    {
        MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMaster, 1f));
        MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMusic, 1f));
        AmbientVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyAmbient, 1f));

        ResolutionWidth = PlayerPrefs.GetInt(KeyWidth, Screen.width);
        ResolutionHeight = PlayerPrefs.GetInt(KeyHeight, Screen.height);
        Fullscreen = PlayerPrefs.GetInt(KeyFullscreen, Screen.fullScreen ? 1 : 0) == 1;

        Language = (GameLanguage)Mathf.Clamp(PlayerPrefs.GetInt(KeyLanguage, 0), 0, 1);
    }

    public static void Save()
    {
        PlayerPrefs.Save();
    }


    // =====================================
    // UBAH PENGATURAN
    // =====================================

    public static void SetMasterVolume(float value)
    {
        MasterVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(KeyMaster, MasterVolume);

        ApplyAudio();
        Changed?.Invoke();
    }

    public static void SetMusicVolume(float value)
    {
        MusicVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(KeyMusic, MusicVolume);

        Changed?.Invoke();
    }

    public static void SetAmbientVolume(float value)
    {
        AmbientVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(KeyAmbient, AmbientVolume);

        ApplyAmbient();
        Changed?.Invoke();
    }

    public static void SetResolution(int width, int height)
    {
        ResolutionWidth = width;
        ResolutionHeight = height;

        PlayerPrefs.SetInt(KeyWidth, width);
        PlayerPrefs.SetInt(KeyHeight, height);

        ApplyDisplay();
        Changed?.Invoke();
    }

    public static void SetFullscreen(bool value)
    {
        Fullscreen = value;
        PlayerPrefs.SetInt(KeyFullscreen, value ? 1 : 0);

        ApplyDisplay();
        Changed?.Invoke();
    }

    public static void SetLanguage(GameLanguage language)
    {
        if (Language == language)
            return;

        Language = language;
        PlayerPrefs.SetInt(KeyLanguage, (int)language);

        LanguageChanged?.Invoke();
        Changed?.Invoke();
    }

    // Semua kembali ke bawaan: volume penuh, bahasa Indonesia, layar penuh pada resolusi monitor.
    public static void ResetToDefaults()
    {
        MasterVolume = 1f;
        MusicVolume = 1f;
        AmbientVolume = 1f;

        PlayerPrefs.SetFloat(KeyMaster, 1f);
        PlayerPrefs.SetFloat(KeyMusic, 1f);
        PlayerPrefs.SetFloat(KeyAmbient, 1f);

        Resolution native = Screen.currentResolution;

        ResolutionWidth = native.width;
        ResolutionHeight = native.height;
        Fullscreen = true;

        PlayerPrefs.SetInt(KeyWidth, ResolutionWidth);
        PlayerPrefs.SetInt(KeyHeight, ResolutionHeight);
        PlayerPrefs.SetInt(KeyFullscreen, 1);

        bool languageChanged = Language != GameLanguage.Indonesia;

        Language = GameLanguage.Indonesia;
        PlayerPrefs.SetInt(KeyLanguage, 0);

        ApplyAudio();
        ApplyDisplay();

        if (languageChanged)
            LanguageChanged?.Invoke();

        Changed?.Invoke();
    }


    // =====================================
    // TERAPKAN
    // =====================================

    private static void ApplyAudio()
    {
        AudioListener.volume = MasterVolume;

        AudioCategoryBridge.EnsureAttached();

        ApplyAmbient();
    }

    private static void ApplyDisplay()
    {
        Screen.SetResolution(
            ResolutionWidth,
            ResolutionHeight,
            Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
    }

    // Volume ambient = volume asli di Inspector x slider (lewat reflection, aman jika script tidak ada).
    private static void ApplyAmbient()
    {
        Type type = Type.GetType("AmbientSoundManager");

        if (type == null)
            return;

        System.Reflection.PropertyInfo instanceProperty = type.GetProperty("Instance");
        System.Reflection.PropertyInfo masterProperty = type.GetProperty("MasterVolume");

        if (instanceProperty == null || masterProperty == null)
            return;

        object instance = instanceProperty.GetValue(null);

        UnityEngine.Object unityObject = instance as UnityEngine.Object;

        if (instance == null || unityObject == null)
            return;

        if (ambientBase < 0f)
            ambientBase = (float)masterProperty.GetValue(instance);

        masterProperty.SetValue(instance, ambientBase * AmbientVolume);
    }


    // =====================================
    // DAFTAR RESOLUSI & BAHASA
    // =====================================

    public static List<Vector2Int> GetResolutions()
    {
        List<Vector2Int> list = new List<Vector2Int>();

        foreach (Resolution r in Screen.resolutions)
        {
            if (r.width < 800 || r.height < 600)
                continue;

            Vector2Int v = new Vector2Int(r.width, r.height);

            if (!list.Contains(v))
                list.Add(v);
        }

        Vector2Int current = new Vector2Int(ResolutionWidth, ResolutionHeight);

        if (!list.Contains(current))
            list.Add(current);

        list.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));

        return list;
    }

    /// <summary>Pilih teks sesuai bahasa: Tr("Kembali", "Back").</summary>
    public static string Tr(string indonesia, string english)
    {
        return Language == GameLanguage.English ? english : indonesia;
    }
}
