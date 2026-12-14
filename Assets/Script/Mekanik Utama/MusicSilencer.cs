using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Menghilangkan BGM (milik SceneMusicManager) dengan fade-out saat kalah, lalu
/// mengembalikannya otomatis saat scene dimuat ulang (Ulang dari Sektor / Main Menu).
/// Tidak perlu mengubah SceneMusicManager.
/// </summary>
public static class MusicSilencer
{
    private class Saved
    {
        public AudioSource source;
        public AudioClip clip;
        public float volume;
    }

    private static readonly List<Saved> saved = new List<Saved>();
    private static Behaviour musicBehaviour;
    private static bool silenced;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Init()
    {
        saved.Clear();
        musicBehaviour = null;
        silenced = false;

        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Additive)
            return;

        Resume();
    }

    /// <summary>Fade-out BGM lalu dijeda. 'host' menjalankan fade (mis. EndScreenSFX).</summary>
    public static void Silence(MonoBehaviour host, float fadeSeconds)
    {
        if (silenced || host == null)
            return;

        System.Type type = System.Type.GetType("SceneMusicManager");

        if (type == null)
            return;

        Component music = Object.FindFirstObjectByType(type) as Component;

        if (music == null)
            return;

        silenced = true;

        // Hentikan sementara pengatur musik (ducking, crossfade) agar tidak melawan fade.
        musicBehaviour = music as Behaviour;

        if (musicBehaviour != null)
            musicBehaviour.enabled = false;

        saved.Clear();

        foreach (AudioSource s in music.GetComponentsInChildren<AudioSource>())
        {
            if (s.isPlaying)
            {
                saved.Add(new Saved
                {
                    source = s,
                    clip = s.clip,
                    volume = s.volume
                });
            }
        }

        host.StartCoroutine(FadeOut(fadeSeconds));
    }

    private static IEnumerator FadeOut(float seconds)
    {
        float t = 0f;

        while (t < seconds)
        {
            t += Time.unscaledDeltaTime;

            float k = seconds > 0f ? Mathf.Clamp01(t / seconds) : 1f;

            foreach (Saved s in saved)
            {
                if (s.source != null)
                    s.source.volume = s.volume * (1f - k);
            }

            yield return null;
        }

        foreach (Saved s in saved)
        {
            if (s.source != null)
            {
                s.source.volume = 0f;
                s.source.Pause();
            }
        }
    }

    /// <summary>Kembalikan BGM. Dipanggil otomatis saat scene dimuat.</summary>
    public static void Resume()
    {
        if (!silenced)
            return;

        silenced = false;

        foreach (Saved s in saved)
        {
            // Jika pengatur musik sudah memutar lagu lain di sumber ini, biarkan.
            if (s.source != null && s.source.clip == s.clip)
            {
                s.source.volume = s.volume;
                s.source.UnPause();
            }
        }

        saved.Clear();

        if (musicBehaviour != null)
            musicBehaviour.enabled = true;

        musicBehaviour = null;
    }
}
