using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum ValteraAudioBus
{
    Music,
    SFX,
    Ambient
}

/// <summary>
/// Komponen opsional: pasang pada GameObject yang memiliki AudioSource jika ingin
/// menentukan secara eksplisit apakah sumber suara ini masuk ke Musik, SFX, atau Suasana.
/// </summary>
[DisallowMultipleComponent]
public class ValteraAudioChannel : MonoBehaviour
{
    public ValteraAudioBus channel = ValteraAudioBus.SFX;

    private void OnEnable()
    {
        ValteraAudioRouter.ApplyAllImmediate();
    }
}

/// <summary>
/// Mengatur seluruh AudioSource di semua scene berdasarkan 3 jalur (Musik, SFX, Suasana)
/// secara non-destruktif (menyimpan volume dasar asli setiap AudioSource).
/// </summary>
public class ValteraAudioRouter : MonoBehaviour
{
    private class TrackedSource
    {
        public ValteraAudioBus bus;
        public float baseVolume;
        public float lastAppliedVolume;
        public bool initialized;
    }

    private static ValteraAudioRouter instance;
    private static readonly Dictionary<AudioSource, TrackedSource> tracked = new Dictionary<AudioSource, TrackedSource>();
    private static readonly List<AudioSource> staleSources = new List<AudioSource>();

    private float nextFullScanTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        EnsureInstance();
        ApplyAllImmediate();
    }

    private static void EnsureInstance()
    {
        if (instance != null)
            return;

        GameObject go = new GameObject("ValteraAudioRouter");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<ValteraAudioRouter>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);

        SceneManager.sceneLoaded += OnSceneLoaded;
        GameSettings.VolumeChanged += ApplyAllImmediate;
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            GameSettings.VolumeChanged -= ApplyAllImmediate;
            instance = null;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyAllImmediate();
    }

    private void LateUpdate()
    {
        bool fullScan = Time.unscaledTime >= nextFullScanTime;
        if (fullScan)
            nextFullScanTime = Time.unscaledTime + 0.15f;

        UpdateSources(fullScan);
    }

    public static void ApplyAllImmediate()
    {
        EnsureInstance();
        UpdateSources(true);

        if (SceneMusicManager.Instance != null)
            SceneMusicManager.Instance.ApplyImmediateVolume();
    }

    private static void UpdateSources(bool scanScene)
    {
        if (scanScene)
        {
            AudioSource[] allSources = FindObjectsByType<AudioSource>(FindObjectsInactive.Include);
            for (int i = 0; i < allSources.Length; i++)
            {
                AudioSource src = allSources[i];
                if (src == null)
                    continue;

                // SceneMusicManager mengatur crossfade & ducking-nya sendiri via GameSettings.MusicVolume.
                if (src.GetComponent<SceneMusicManager>() != null)
                    continue;

                if (!tracked.TryGetValue(src, out TrackedSource info))
                {
                    info = new TrackedSource
                    {
                        bus = Classify(src),
                        baseVolume = src.volume,
                        lastAppliedVolume = src.volume,
                        initialized = true
                    };
                    tracked[src] = info;
                }
                else
                {
                    info.bus = Classify(src);
                }
            }
        }

        staleSources.Clear();

        foreach (KeyValuePair<AudioSource, TrackedSource> kv in tracked)
        {
            AudioSource src = kv.Key;
            TrackedSource info = kv.Value;

            if (src == null)
            {
                staleSources.Add(src);
                continue;
            }

            float multiplier = GetBusMultiplier(info.bus);
            bool shouldMute = multiplier <= 0.0001f;

            // Jika script lain mengubah src.volume secara dinamis saat jalur tidak dimatikan,
            // perbarui baseVolume agar animasi fade tetap mulus.
            if (info.initialized && !shouldMute && Mathf.Abs(src.volume - info.lastAppliedVolume) > 0.002f)
            {
                info.baseVolume = Mathf.Clamp01(src.volume / multiplier);
            }

            float targetVolume = shouldMute ? 0f : Mathf.Clamp01(info.baseVolume * multiplier);

            src.mute = shouldMute;
            src.volume = targetVolume;
            info.lastAppliedVolume = targetVolume;
            info.initialized = true;
        }

        for (int i = 0; i < staleSources.Count; i++)
            tracked.Remove(staleSources[i]);
    }

    private static float GetBusMultiplier(ValteraAudioBus bus)
    {
        switch (bus)
        {
            case ValteraAudioBus.Music:
                return GameSettings.MusicVolume;
            case ValteraAudioBus.Ambient:
                return GameSettings.AmbientVolume;
            default:
                return GameSettings.SfxVolume;
        }
    }

    private static ValteraAudioBus Classify(AudioSource src)
    {
        ValteraAudioChannel explicitTag = src.GetComponentInParent<ValteraAudioChannel>(true);
        if (explicitTag != null)
            return explicitTag.channel;

        if (src.GetComponent<SceneMusicManager>() != null)
            return ValteraAudioBus.Music;

        string objName = src.gameObject.name.ToLowerInvariant();
        string clipName = src.clip != null ? src.clip.name.ToLowerInvariant() : "";
        string groupName = src.outputAudioMixerGroup != null ? src.outputAudioMixerGroup.name.ToLowerInvariant() : "";
        string combined = objName + " " + clipName + " " + groupName;

        if (ContainsAny(combined, "bgm", "music", "musik", "soundtrack", "theme"))
            return ValteraAudioBus.Music;

        if (ContainsAny(combined,
            "ambient", "ambience", "suasana", "wind", "angin", "rain", "hujan",
            "nature", "alam", "environment", "atmos", "village", "town", "city",
            "kota", "desa", "forest", "hutan", "river", "sungai", "water",
            "torch", "obor", "fire", "api", "bird", "burung", "cricket", "jangkrik"))
            return ValteraAudioBus.Ambient;

        if (ContainsAny(combined,
            "sfx", "effect", "efek", "rat", "tikus", "scurry", "bite", "gigit",
            "squeak", "player", "broom", "sapu", "sweep", "step", "footstep",
            "langkah", "trap", "perangkap", "coin", "koin", "shop", "toko",
            "ui", "button", "btn", "click", "klik", "victory", "menang",
            "gameover", "kalah", "ending", "wave", "gelombang", "nest", "sarang",
            "seal", "segel", "stun", "one shot audio"))
            return ValteraAudioBus.SFX;

        // AudioSource yang melakukan loop tanpa kata kunci SFX otomatis dianggap suara Suasana lingkungan.
        if (src.loop)
            return ValteraAudioBus.Ambient;

        return ValteraAudioBus.SFX;
    }

    private static bool ContainsAny(string text, params string[] keywords)
    {
        for (int i = 0; i < keywords.Length; i++)
        {
            if (text.Contains(keywords[i]))
                return true;
        }
        return false;
    }
}
