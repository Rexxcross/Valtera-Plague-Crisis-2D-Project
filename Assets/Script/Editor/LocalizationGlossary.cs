using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Kamus terjemahan bawaan Indonesia dan Inggris untuk teks UI Valtera, dipakai oleh
/// LocalizeAllScenes dan ValteraUIBuilder. Letakkan di folder "Editor" (Assets/Editor).
///
/// Tambahkan entri baru di dua kamus di bawah. Tulis terjemahan dengan huruf natural
/// ("Local Contamination"); jika teks aslinya HURUF BESAR SEMUA, hasilnya otomatis jadi huruf besar.
/// </summary>
public static class LocalizationGlossary
{
    // Teks asli berbahasa Indonesia, nilainya terjemahan Inggris.
    private static readonly Dictionary<string, string> IdToEn =
        new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase)
    {
        { "Kontaminasi Global", "Global Contamination" },
        { "Kontaminasi Lokal", "Local Contamination" },
        { "Objektif", "Objective" },
        { "Sektor Tercemar", "Contaminated Sector" },
        { "Kerajaan Valtera", "Kingdom of Valtera" },
        { "Sektor Bersih", "Sector Cleared" },
        { "Ulang dari Awal", "Restart from the Beginning" },
        { "Ulang dari Sektor", "Retry Sector" },
        { "Lanjut ke Sektor Berikutnya", "Continue to Next Sector" },
        { "Tahan [E] untuk membersihkan", "Hold [E] to clean" },
        { "Tekan tombol apa saja untuk mulai", "Press any key to start" },
        { "Gauge lokal mencapai 100%. Wabah merebut kembali sektor ini.",
          "The local gauge reached 100%. The plague has taken this sector back." },
        { "Gauge global mencapai 100%. Wabah menyebar ke seluruh kerajaan.",
          "The global gauge reached 100%. The plague has spread across the entire kingdom." },
        { "Semua kotoran berhasil dibersihkan. Sektor berikutnya terbuka.",
          "All the filth has been cleaned. The next sector is now open." },
        { "Pilih Sektor", "Select Sector" },
        { "Kembali", "Back" },
        { "Lanjut", "Resume" },
        { "Mulai", "Start" },
        { "Pengaturan", "Settings" },
        { "Keluar", "Exit" },
        { "Menu Utama", "Main Menu" },
        { "Dijeda", "Paused" },
        { "Ya", "Yes" },
        { "Tidak", "No" }
    };

    // Teks asli berbahasa Inggris (umum di template menu), nilainya terjemahan Indonesia.
    private static readonly Dictionary<string, string> EnToId =
        new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase)
    {
        { "Start", "Mulai" }, { "Play", "Main" }, { "New Game", "Game Baru" },
        { "Continue", "Lanjutkan" }, { "Option", "Pengaturan" }, { "Options", "Pengaturan" },
        { "Setting", "Pengaturan" }, { "Settings", "Pengaturan" }, { "Credits", "Kredit" },
        { "Exit", "Keluar" }, { "Quit", "Keluar" }, { "Resume", "Lanjut" },
        { "Paused", "Dijeda" }, { "Pause", "Jeda" }, { "Yes", "Ya" }, { "No", "Tidak" },
        { "Back", "Kembali" }, { "Main Menu", "Menu Utama" }, { "Retry", "Ulangi" },
        { "Restart", "Ulang" }, { "Select Sector", "Pilih Sektor" }
    };


    // =====================================
    // PENCARIAN
    // =====================================

    /// <summary>Mengisi pasangan Indonesia dan Inggris untuk teks asli, jika ada di kamus.</summary>
    public static bool TryTranslate(string original, out string indonesia, out string english)
    {
        indonesia = null;
        english = null;

        string key = Normalize(original);

        if (key.Length == 0)
            return false;

        string value;

        if (IdToEn.TryGetValue(key, out value))
        {
            indonesia = original.Trim();
            english = Adapt(original, value);
            return true;
        }

        if (EnToId.TryGetValue(key, out value))
        {
            english = original.Trim();
            indonesia = Adapt(original, value);
            return true;
        }

        return false;
    }

    private static string Normalize(string text)
    {
        if (string.IsNullOrEmpty(text))
            return "";

        StringBuilder sb = new StringBuilder();
        bool space = false;

        foreach (char c in text.Trim())
        {
            if (char.IsWhiteSpace(c))
            {
                space = true;
                continue;
            }

            if (space && sb.Length > 0)
                sb.Append(' ');

            space = false;
            sb.Append(c);
        }

        return sb.ToString();
    }

    private static string Adapt(string original, string translation)
    {
        return IsAllUpper(original) ? translation.ToUpperInvariant() : translation;
    }

    private static bool IsAllUpper(string s)
    {
        bool hasLetter = false;

        foreach (char c in s)
        {
            if (!char.IsLetter(c))
                continue;

            hasLetter = true;

            if (char.IsLower(c))
                return false;
        }

        return hasLetter;
    }


    // =====================================
    // MEMASANG KE TEKS
    // =====================================

    /// <summary>
    /// Mengisi dua kolom LocalizedText lewat SerializedObject. Sengaja TIDAK memakai
    /// LocalizedText.Set agar teks di scene tidak ikut berubah mengikuti bahasa tersimpan.
    /// </summary>
    public static void SetFields(LocalizedText loc, string indonesia, string english)
    {
        SerializedObject so = new SerializedObject(loc);

        so.FindProperty("indonesia").stringValue = indonesia ?? "";
        so.FindProperty("english").stringValue = english ?? "";
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(loc);
    }

    /// <summary>Menambahkan LocalizedText ke teks jika cocok dengan kamus. true jika ditambahkan.</summary>
    public static bool Localize(TMP_Text text)
    {
        if (text == null || text.GetComponent<LocalizedText>() != null)
            return false;

        string indonesia, english;

        if (!TryTranslate(text.text, out indonesia, out english))
            return false;

        LocalizedText loc = Undo.AddComponent<LocalizedText>(text.gameObject);
        SetFields(loc, indonesia, english);

        return true;
    }
}
