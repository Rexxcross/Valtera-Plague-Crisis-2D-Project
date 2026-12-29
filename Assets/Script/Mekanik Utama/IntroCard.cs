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

    private const string DefaultKicker = "SEKTOR 1";
    private const string DefaultTitle = "PEMUKIMAN";
    private const string DefaultBody =
        "Wabah telah menyebar di Kerajaan Valtera. " +
        "Sebagai Cleaner, tugas Anda membersihkan sisa kontaminasi " +
        "sebelum seluruh kerajaan jatuh.";

    [Header("Isi Kartu (Indonesia)")]
    [SerializeField] private string kicker = DefaultKicker;
    [SerializeField] private string title = DefaultTitle;
    [SerializeField, TextArea(3, 6)] private string body = DefaultBody;

    [Header("Isi Kartu (English)")]
    [SerializeField] private string kickerEnglish = "";
    [SerializeField] private string titleEnglish = "";
    [SerializeField, TextArea(3, 6)] private string bodyEnglish = "";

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

        SetCardText(kickerText, kicker, kickerEnglish,
            DefaultKicker, "SECTOR 1");
        SetCardText(titleText, title, titleEnglish,
            DefaultTitle, "SETTLEMENT");
        SetCardText(bodyText, body, bodyEnglish,
            DefaultBody,
            "The plague has spread across the Kingdom of Valtera. " +
            "As a Cleaner, your task is to clear the remaining contamination " +
            "before the entire kingdom falls.");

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

    private static void SetCardText(TMP_Text target,
        string indonesia, string english,
        string defaultIndonesia, string defaultEnglish)
    {
        if (target == null)
            return;

        // Teks ini diatur IntroCard, jadi LocalizedText (jika ada) tidak boleh menimpanya.
        LocalizedText localized = target.GetComponent<LocalizedText>();

        if (localized != null)
            localized.enabled = false;

        // Terjemahan bawaan hanya dipakai jika teks Indonesianya masih bawaan.
        if (string.IsNullOrEmpty(english) && indonesia == defaultIndonesia)
            english = defaultEnglish;

        // Kolom English kosong: tetap tampilkan teks Indonesia.
        target.text = string.IsNullOrEmpty(english)
            ? indonesia
            : GameSettings.Tr(indonesia, english);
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