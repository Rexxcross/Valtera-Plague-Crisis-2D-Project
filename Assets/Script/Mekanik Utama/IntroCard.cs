using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

/// <summary>
/// Kartu intro cerita di awal sektor. Game berhenti sampai pemain menekan tombol apa saja.
/// Tampil sekali per sesi (tidak muncul lagi saat "Ulang dari Sektor").
/// </summary>
public class IntroCard : MonoBehaviour
{
    private static readonly HashSet<string> shownScenes = new HashSet<string>();

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic()
    {
        shownScenes.Clear();
    }

    [Header("Isi Kartu")]
    [SerializeField] private string kicker = "SEKTOR 1";
    [SerializeField] private string title = "PEMUKIMAN";
    [SerializeField, TextArea(3, 6)]
    private string body =
        "Wabah telah menyebar di Kerajaan Valtera. " +
        "Sebagai Cleaner, tugas Anda membersihkan sisa kontaminasi " +
        "sebelum seluruh kerajaan jatuh.";

    [Header("UI (diisi otomatis oleh Valtera > Bangun UI Sektor)")]
    [SerializeField] private CanvasGroup cardGroup;
    [SerializeField] private TMP_Text kickerText;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text bodyText;
    [SerializeField] private TMP_Text promptText;

    [Header("Pengaturan")]
    [SerializeField] private bool showOnlyOncePerSession = true;
    [SerializeField, Min(0f)] private float minShowTime = 1f;
    [SerializeField, Min(0.1f)] private float fadeTime = 0.6f;

    private void Awake()
    {
        if (cardGroup != null)
        {
            cardGroup.alpha = 0f;
            cardGroup.interactable = false;
            cardGroup.blocksRaycasts = false;
        }
    }

    private void Start()
    {
        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        if (cardGroup == null)
            yield break;

        string key = UnityEngine.SceneManagement.SceneManager
            .GetActiveScene().name;

        if (showOnlyOncePerSession && shownScenes.Contains(key))
        {
            cardGroup.gameObject.SetActive(false);
            yield break;
        }

        shownScenes.Add(key);

        // Tunggu satu frame agar semua Start() lain (yang menyetel timeScale = 1) selesai.
        yield return null;

        Time.timeScale = 0f;

        if (kickerText != null) kickerText.text = kicker;
        if (titleText != null) titleText.text = title;
        if (bodyText != null) bodyText.text = body;

        cardGroup.blocksRaycasts = true;

        yield return Fade(0f, 1f);

        float elapsed = 0f;

        while (true)
        {
            elapsed += Time.unscaledDeltaTime;

            if (elapsed >= minShowTime && AnyPress())
                break;

            // Teks "tekan tombol" berkedip pelan.
            if (promptText != null)
            {
                Color c = promptText.color;
                c.a = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 3f);
                promptText.color = c;
            }

            yield return null;
        }

        yield return Fade(1f, 0f);

        cardGroup.blocksRaycasts = false;
        cardGroup.gameObject.SetActive(false);

        Time.timeScale = 1f;
    }

    private IEnumerator Fade(float from, float to)
    {
        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            cardGroup.alpha = Mathf.Lerp(from, to, t / fadeTime);
            yield return null;
        }

        cardGroup.alpha = to;
    }

    private static bool AnyPress()
    {
        bool key = Keyboard.current != null &&
            Keyboard.current.anyKey.wasPressedThisFrame;

        bool click = Mouse.current != null &&
            Mouse.current.leftButton.wasPressedThisFrame;

        return key || click;
    }
}
