using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

/// <summary>
/// Petunjuk singkat di bawah layar. Menjalankan tutorial dasar otomatis
/// (gerak, menyapu, tikus) dan bisa dipanggil dari script lain:
/// TutorialHints.Show("pesan", 4f);
/// </summary>
public class TutorialHints : MonoBehaviour
{
    public static TutorialHints Instance { get; private set; }

    private static bool basicTutorialShown = false;

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic()
    {
        basicTutorialShown = false;
    }

    [Header("UI (diisi otomatis oleh Valtera > Bangun UI Sektor)")]
    [SerializeField] private CanvasGroup hintGroup;
    [SerializeField] private TMP_Text hintText;

    [Header("Tutorial dasar otomatis")]
    [Tooltip("Aktifkan hanya di Sektor 1. Hanya tampil sekali per sesi permainan.")]
    [SerializeField] private bool runBasicTutorial = true;
    [SerializeField, Min(0f)] private float startDelay = 1f;
    [SerializeField, Min(0.5f)] private float defaultDuration = 5f;

    private class Hint
    {
        public string message;
        public float duration;
        public Func<bool> until;
    }

    private readonly Queue<Hint> queue = new Queue<Hint>();
    private Transform player;


    // =====================================
    // LIFECYCLE
    // =====================================

    private void Awake()
    {
        Instance = this;

        if (hintGroup != null)
            hintGroup.alpha = 0f;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Start()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");

        if (p != null)
            player = p.transform;

        StartCoroutine(Runner());

        if (runBasicTutorial && !basicTutorialShown)
        {
            basicTutorialShown = true;
            StartCoroutine(BasicTutorial());
        }
    }


    // =====================================
    // API
    // =====================================

    public static void Show(string message, float duration = 5f)
    {
        if (Instance == null || string.IsNullOrEmpty(message))
            return;

        Instance.Enqueue(message, duration, null);
    }

    private void Enqueue(string message, float duration, Func<bool> until)
    {
        queue.Enqueue(new Hint
        {
            message = message,
            duration = duration,
            until = until
        });
    }


    // =====================================
    // TAMPILAN
    // =====================================

    private IEnumerator Runner()
    {
        while (true)
        {
            if (queue.Count == 0)
            {
                yield return null;
                continue;
            }

            yield return Display(queue.Dequeue());
        }
    }

    private IEnumerator Display(Hint hint)
    {
        if (hintText != null)
            hintText.text = hint.message;

        yield return Fade(1f);

        float elapsed = 0f;
        float limit = hint.duration > 0f ? hint.duration : defaultDuration;

        while (true)
        {
            elapsed += Time.unscaledDeltaTime;

            // Pesan bersyarat: tampil sampai syarat terpenuhi.
            if (hint.until != null && hint.until())
                break;

            // Pesan biasa: tampil selama durasi. Pesan bersyarat dengan
            // durasi > 0 memakai durasi itu sebagai batas waktu.
            if (elapsed >= limit &&
                (hint.until == null || hint.duration > 0f))
                break;

            yield return null;
        }

        yield return Fade(0f);
    }

    private IEnumerator Fade(float target)
    {
        if (hintGroup == null)
            yield break;

        while (!Mathf.Approximately(hintGroup.alpha, target))
        {
            hintGroup.alpha = Mathf.MoveTowards(
                hintGroup.alpha, target, Time.unscaledDeltaTime * 4f);

            yield return null;
        }
    }


    // =====================================
    // TUTORIAL DASAR
    // =====================================

    private IEnumerator BasicTutorial()
    {
        yield return new WaitForSecondsRealtime(startDelay);

        // Tunggu kartu intro selesai (timeScale kembali 1).
        yield return new WaitUntil(() => Time.timeScale > 0f);

        Vector3 startPosition = player != null ? player.position : Vector3.zero;

        Func<bool> moved = () =>
            player != null &&
            Vector3.Distance(player.position, startPosition) > 1.5f;

        Enqueue("Gunakan  W  A  S  D  untuk bergerak. Tahan Shift untuk berlari.", 0f, moved);

        yield return new WaitUntil(moved);

        Func<bool> firstClean = () => SweepableArea.CleanedCount >= 1;

        Enqueue("Dekati debu, lalu TAHAN  E  untuk menyapunya sampai bersih.", 0f, firstClean);

        yield return new WaitUntil(firstClean);

        Enqueue("Bagus! Setiap debu bersih menurunkan bar kontaminasi. Jangan biarkan bar penuh.", 6f, null);

        // Petunjuk tikus: muncul begitu ada tikus aktif di scene.
        yield return new WaitUntil(() => RatEnemy.All.Count > 0);
        yield return new WaitForSeconds(1f);

        Enqueue("Tikus pembawa wabah! Ia mengotori area yang sudah bersih. Dekati agar kabur, atau tekan SPASI untuk mengusirnya.", 8f, null);
    }
}
