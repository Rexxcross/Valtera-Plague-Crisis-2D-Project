using TMPro;
using UnityEngine;

/// <summary>
/// Teks dua bahasa. Isi otomatis berganti saat pemain mengubah bahasa di menu Setting.
/// Tempel di objek TextMeshPro mana pun lalu isi dua kolom teks.
/// </summary>
[RequireComponent(typeof(TMP_Text))]
public class LocalizedText : MonoBehaviour
{
    [SerializeField] private string indonesia;
    [SerializeField] private string english;

    private TMP_Text label;

    private void OnEnable()
    {
        GameSettings.LanguageChanged += Refresh;

        Refresh();
    }

    private void OnDisable()
    {
        GameSettings.LanguageChanged -= Refresh;
    }

    public void Set(string indonesiaText, string englishText)
    {
        indonesia = indonesiaText;
        english = englishText;

        Refresh();
    }

    private void Refresh()
    {
        if (label == null)
            label = GetComponent<TMP_Text>();

        if (label == null)
            return;

        string text = GameSettings.Language == GameLanguage.English ? english : indonesia;

        if (!string.IsNullOrEmpty(text))
            label.text = text;
    }
}
