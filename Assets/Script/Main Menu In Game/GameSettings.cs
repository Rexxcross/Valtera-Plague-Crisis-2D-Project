using System;
using System.Collections.Generic;
using UnityEngine;

public enum GameLanguage
{
    Indonesia = 0,
    English = 1
}

/// <summary>
/// Menyimpan & menerapkan pengaturan global (Musik, SFX, Suasana, Bahasa, Resolusi, Layar Penuh).
/// </summary>
public static class GameSettings
{
    private const string MusicKey = "Valtera.Settings.MusicVolume";
    private const string SfxKey = "Valtera.Settings.SfxVolume";
    private const string AmbientKey = "Valtera.Settings.AmbientVolume";
    private const string LanguageKey = "Valtera.Settings.Language";
    private const string WidthKey = "Valtera.Settings.ResolutionWidth";
    private const string HeightKey = "Valtera.Settings.ResolutionHeight";
    private const string FullscreenKey = "Valtera.Settings.Fullscreen";

    public static event Action LanguageChanged;
    public static event Action VolumeChanged;

    private static bool loaded;
    private static float musicVolume = 1f;
    private static float sfxVolume = 1f;
    private static float ambientVolume = 1f;
    private static GameLanguage language = GameLanguage.Indonesia;
    private static int resolutionWidth = 1920;
    private static int resolutionHeight = 1080;
    private static bool fullscreen = true;

    public static float MusicVolume
    {
        get { EnsureLoaded(); return musicVolume; }
    }

    public static float SfxVolume
    {
        get { EnsureLoaded(); return sfxVolume; }
    }

    public static float AmbientVolume
    {
        get { EnsureLoaded(); return ambientVolume; }
    }

    // Dipertahankan untuk kompatibilitas script lama; selalu 1 agar tidak mematikan jalur lain.
    public static float MasterVolume => 1f;

    public static GameLanguage Language
    {
        get { EnsureLoaded(); return language; }
    }

    public static int ResolutionWidth
    {
        get { EnsureLoaded(); return resolutionWidth; }
    }

    public static int ResolutionHeight
    {
        get { EnsureLoaded(); return resolutionHeight; }
    }

    public static bool Fullscreen
    {
        get { EnsureLoaded(); return fullscreen; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void InitOnBoot()
    {
        loaded = false;
        EnsureLoaded();
        AudioListener.volume = 1f;
        ValteraAudioRouter.ApplyAllImmediate();
    }

    private static void EnsureLoaded()
    {
        if (loaded)
            return;

        loaded = true;

        musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 1f));
        sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxKey, 1f));
        ambientVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(AmbientKey, 1f));

        int langInt = PlayerPrefs.GetInt(LanguageKey, (int)GameLanguage.Indonesia);
        language = Enum.IsDefined(typeof(GameLanguage), langInt)
            ? (GameLanguage)langInt
            : GameLanguage.Indonesia;

        resolutionWidth = PlayerPrefs.GetInt(WidthKey, Screen.currentResolution.width > 0 ? Screen.currentResolution.width : 1920);
        resolutionHeight = PlayerPrefs.GetInt(HeightKey, Screen.currentResolution.height > 0 ? Screen.currentResolution.height : 1080);
        fullscreen = PlayerPrefs.GetInt(FullscreenKey, Screen.fullScreen ? 1 : 0) == 1;
    }

    public static void SetMusicVolume(float value)
    {
        EnsureLoaded();
        musicVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(MusicKey, musicVolume);
        AudioListener.volume = 1f;
        ValteraAudioRouter.ApplyAllImmediate();
        VolumeChanged?.Invoke();
    }

    public static void SetSfxVolume(float value)
    {
        EnsureLoaded();
        sfxVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(SfxKey, sfxVolume);
        AudioListener.volume = 1f;
        ValteraAudioRouter.ApplyAllImmediate();
        VolumeChanged?.Invoke();
    }

    public static void SetAmbientVolume(float value)
    {
        EnsureLoaded();
        ambientVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(AmbientKey, ambientVolume);
        AudioListener.volume = 1f;
        ValteraAudioRouter.ApplyAllImmediate();
        VolumeChanged?.Invoke();
    }

    public static void SetMasterVolume(float value)
    {
        AudioListener.volume = 1f;
    }

    public static void SetLanguage(GameLanguage lang)
    {
        EnsureLoaded();
        if (language == lang)
            return;

        language = lang;
        PlayerPrefs.SetInt(LanguageKey, (int)language);
        PlayerPrefs.Save();
        LanguageChanged?.Invoke();
    }

    public static string Tr(string indonesia, string english)
    {
        EnsureLoaded();
        return language == GameLanguage.English ? english : indonesia;
    }

    public static void SetResolution(int width, int height)
    {
        EnsureLoaded();
        resolutionWidth = Mathf.Max(640, width);
        resolutionHeight = Mathf.Max(360, height);
        PlayerPrefs.SetInt(WidthKey, resolutionWidth);
        PlayerPrefs.SetInt(HeightKey, resolutionHeight);
    }

    public static void SetFullscreen(bool isFullscreen)
    {
        EnsureLoaded();
        fullscreen = isFullscreen;
        PlayerPrefs.SetInt(FullscreenKey, fullscreen ? 1 : 0);
    }

    public static List<Vector2Int> GetResolutions()
    {
        List<Vector2Int> list = new List<Vector2Int>();
        Resolution[] all = Screen.resolutions;
        for (int i = 0; i < all.Length; i++)
        {
            Vector2Int res = new Vector2Int(all[i].width, all[i].height);
            if (!list.Contains(res))
                list.Add(res);
        }
        return list;
    }

    public static void ResetToDefaults()
    {
        EnsureLoaded();
        musicVolume = 1f;
        sfxVolume = 1f;
        ambientVolume = 1f;
        language = GameLanguage.Indonesia;
        fullscreen = true;

        if (Display.main != null && Display.main.systemWidth > 0 && Display.main.systemHeight > 0)
        {
            resolutionWidth = Display.main.systemWidth;
            resolutionHeight = Display.main.systemHeight;
        }
        else
        {
            resolutionWidth = 1920;
            resolutionHeight = 1080;
        }

        AudioListener.volume = 1f;
        Save();
        ValteraAudioRouter.ApplyAllImmediate();
        VolumeChanged?.Invoke();
        LanguageChanged?.Invoke();
    }

    public static void Save()
    {
        if (!loaded)
            return;

        PlayerPrefs.SetFloat(MusicKey, musicVolume);
        PlayerPrefs.SetFloat(SfxKey, sfxVolume);
        PlayerPrefs.SetFloat(AmbientKey, ambientVolume);
        PlayerPrefs.SetInt(LanguageKey, (int)language);
        PlayerPrefs.SetInt(WidthKey, resolutionWidth);
        PlayerPrefs.SetInt(HeightKey, resolutionHeight);
        PlayerPrefs.SetInt(FullscreenKey, fullscreen ? 1 : 0);
        PlayerPrefs.Save();
    }
}
