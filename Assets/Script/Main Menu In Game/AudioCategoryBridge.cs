using UnityEngine;

/// <summary>
/// Menerapkan slider "Musik" pada AudioSource milik SceneMusicManager tanpa mengubah
/// script itu. Di awal tiap frame volume dikembalikan ke nilai asli milik pengatur musik
/// (ducking, crossfade, pause), lalu di akhir frame dikalikan slider. Dipasang otomatis
/// oleh GameSettings.
/// </summary>
[DefaultExecutionOrder(-10000)]
public class AudioCategoryBridge : MonoBehaviour
{
    private AudioSource[] sources;
    private float[] unscaled;
    private bool[] applied;
    private float refreshTimer;

    public static void EnsureAttached()
    {
        System.Type type = System.Type.GetType("SceneMusicManager");

        if (type == null)
            return;

        Component music = Object.FindFirstObjectByType(type) as Component;

        if (music != null && music.GetComponent<AudioCategoryBridge>() == null)
            music.gameObject.AddComponent<AudioCategoryBridge>();
    }

    private void Awake()
    {
        Refresh();
    }

    private void Refresh()
    {
        sources = GetComponentsInChildren<AudioSource>(true);
        unscaled = new float[sources.Length];
        applied = new bool[sources.Length];
    }

    // Awal frame: batalkan skala frame lalu agar pengatur musik melihat nilai aslinya.
    private void Update()
    {
        Restore();

        refreshTimer -= Time.unscaledDeltaTime;

        if (refreshTimer <= 0f)
        {
            refreshTimer = 2f;

            if (sources.Length != GetComponentsInChildren<AudioSource>(true).Length)
                Refresh();
        }
    }

    // Akhir frame: setelah pengatur musik selesai mengubah volume.
    private void LateUpdate()
    {
        float scale = GameSettings.MusicVolume;

        if (Mathf.Approximately(scale, 1f))
            return;

        for (int i = 0; i < sources.Length; i++)
        {
            if (sources[i] == null)
                continue;

            unscaled[i] = sources[i].volume;
            sources[i].volume = unscaled[i] * scale;
            applied[i] = true;
        }
    }

    private void OnDisable()
    {
        Restore();
    }

    private void Restore()
    {
        if (sources == null)
            return;

        for (int i = 0; i < sources.Length; i++)
        {
            if (sources[i] != null && applied[i])
            {
                sources[i].volume = unscaled[i];
                applied[i] = false;
            }
        }
    }
}
