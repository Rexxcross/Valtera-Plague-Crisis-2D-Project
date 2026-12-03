using System.Collections;
using UnityEngine;

/// <summary>
/// Musik latar yang berlanjut mulus antar scene. Jika scene berikutnya memakai
/// lagu yang sama, musik tidak diulang; jika beda, lagu lama memudar.
/// Letakkan satu objek dengan script ini di tiap scene (Main Menu, Sector Selection, Sektor).
/// </summary>
public class BackgroundMusic : MonoBehaviour
{
    private static BackgroundMusic current;

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic()
    {
        current = null;
    }

    [SerializeField] private AudioClip clip;
    [SerializeField, Range(0f, 1f)] private float volume = 0.5f;
    [SerializeField, Min(0.1f)] private float fadeTime = 1.5f;

    private AudioSource source;

    private void Awake()
    {
        if (current != null)
        {
            // Lagu sama: biarkan yang lama terus berjalan.
            if (current.clip == clip)
            {
                Destroy(gameObject);
                return;
            }

            // Lagu beda: lama memudar, baru masuk.
            current.StartCoroutine(current.FadeOutAndDestroy());
        }

        current = this;

        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        source = gameObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = true;
        source.volume = 0f;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.ignoreListenerPause = true;

        if (clip != null)
        {
            source.Play();
            StartCoroutine(FadeTo(volume));
        }
    }

    private IEnumerator FadeTo(float target)
    {
        while (!Mathf.Approximately(source.volume, target))
        {
            source.volume = Mathf.MoveTowards(
                source.volume, target, Time.unscaledDeltaTime / fadeTime * volume);

            yield return null;
        }
    }

    private IEnumerator FadeOutAndDestroy()
    {
        while (source != null && source.volume > 0.001f)
        {
            source.volume = Mathf.MoveTowards(
                source.volume, 0f, Time.unscaledDeltaTime / fadeTime * volume);

            yield return null;
        }

        Destroy(gameObject);
    }
}
