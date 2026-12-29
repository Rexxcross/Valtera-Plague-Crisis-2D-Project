using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Menerapkan teks dua bahasa (LocalizedText) ke SEMUA scene di Build Settings, bukan hanya Setting.
/// Letakkan di folder "Editor" (Assets/Editor), bersama LocalizationGlossary.cs.
///
/// Menu Valtera > Lokalisasi:
///   1. Terapkan Kamus Bawaan ke Semua Scene   cepat, tanpa Excel (START, EXIT, tombol layar akhir, dst.)
///   2. Ekspor Teks Semua Scene (CSV)          daftar semua teks untuk diterjemahkan
///   3. Impor CSV ke Semua Scene               memasang terjemahan dari CSV ke tiap scene
///   4. Cari Teks di Script (laporan)          teks yang diisi lewat kode (.text = "...") dan belum dua bahasa
///
/// Catatan: teks yang berubah saat game berjalan (angka, skor, pesan dari script) tidak boleh diberi
/// LocalizedText karena akan tertimpa; ubah scriptnya memakai GameSettings.Tr("Indonesia", "English").
/// </summary>
public static class LocalizeAllScenes
{
    private class Row
    {
        public string scene, path, status, indonesia, english;
    }

    private const string CsvHeader = "Scene,Path,Status,Indonesia,English";


    // =====================================
    // 1. KAMUS BAWAAN (cepat)
    // =====================================

    [MenuItem("Valtera/Lokalisasi/1. Terapkan Kamus Bawaan ke Semua Scene")]
    public static void QuickApply()
    {
        if (!EditorUtility.DisplayDialog("Terapkan Kamus Bawaan",
            "Semua scene di Build Settings akan dibuka satu per satu, teks yang cocok dengan kamus " +
            "(START, EXIT, BACK, tombol layar akhir, dll.) diberi LocalizedText, lalu scene disimpan.\n\n" +
            "Teks yang tidak ada di kamus tidak diubah. Lanjut?", "Lanjut", "Batal"))
            return;

        int added = 0;

        bool done = ProcessScenes("Terapkan kamus", BuildScenePaths(), (scene, path) =>
        {
            bool changed = false;

            foreach (TMP_Text t in TextsIn(scene))
            {
                if (IsManagedElsewhere(t))
                    continue;

                if (LocalizationGlossary.Localize(t))
                {
                    added++;
                    changed = true;
                }
            }

            return changed;
        });

        if (done)
            EditorUtility.DisplayDialog("Selesai", added + " teks diberi terjemahan.\n\n" +
                "Teks lain bisa diterjemahkan lewat menu 2 (ekspor CSV) lalu menu 3 (impor CSV).", "OK");
    }


    // =====================================
    // 2. EKSPOR CSV
    // =====================================

    [MenuItem("Valtera/Lokalisasi/2. Ekspor Teks Semua Scene (CSV)")]
    public static void Export()
    {
        List<Row> rows = new List<Row>();
        int empty = 0;

        bool done = ProcessScenes("Ekspor teks", BuildScenePaths(), (scene, path) =>
        {
            foreach (TMP_Text t in TextsIn(scene))
            {
                if (IsManagedElsewhere(t))
                    continue;

                string text = t.text;

                if (string.IsNullOrWhiteSpace(text))
                {
                    empty++;
                    continue;
                }

                // Hanya angka atau simbol (mis. "0%", "1920 x 1080"): tidak perlu diterjemahkan.
                if (LetterCount(text) < 2)
                    continue;

                Row r = new Row { scene = path, path = PathOf(t.transform) };
                LocalizedText existing = t.GetComponent<LocalizedText>();
                string id, en;

                if (existing != null)
                {
                    SerializedObject so = new SerializedObject(existing);
                    r.status = "SUDAH";
                    r.indonesia = so.FindProperty("indonesia").stringValue;
                    r.english = so.FindProperty("english").stringValue;
                }
                else if (LocalizationGlossary.TryTranslate(text, out id, out en))
                {
                    r.status = "OTOMATIS";
                    r.indonesia = id;
                    r.english = en;
                }
                else if (LooksDynamic(text))
                {
                    r.status = "DINAMIS?";
                    r.indonesia = text;
                    r.english = "";
                }
                else
                {
                    r.status = "ISI";
                    r.indonesia = text;
                    r.english = "";
                }

                rows.Add(r);
            }

            return false; // scene tidak diubah
        });

        if (!done)
            return;

        Directory.CreateDirectory(Path.GetDirectoryName(CsvPath));

        StringBuilder sb = new StringBuilder();
        sb.Append("sep=,\r\n");
        sb.Append(CsvHeader).Append("\r\n");

        int fill = 0, dynamic = 0, auto = 0, already = 0;

        foreach (Row r in rows)
        {
            sb.Append(Esc(r.scene)).Append(',')
              .Append(Esc(r.path)).Append(',')
              .Append(Esc(r.status)).Append(',')
              .Append(Esc(r.indonesia)).Append(',')
              .Append(Esc(r.english)).Append("\r\n");

            if (r.status == "ISI") fill++;
            else if (r.status == "DINAMIS?") dynamic++;
            else if (r.status == "OTOMATIS") auto++;
            else already++;
        }

        File.WriteAllText(CsvPath, sb.ToString(), new UTF8Encoding(true));

        EditorUtility.DisplayDialog("Ekspor selesai",
            rows.Count + " teks ditulis ke:\n" + CsvPath + "\n\n" +
            "• SUDAH: " + already + " (sudah dua bahasa)\n" +
            "• OTOMATIS: " + auto + " (terjemahan dari kamus, cek saja)\n" +
            "• ISI: " + fill + " (isi kolom English)\n" +
            "• DINAMIS?: " + dynamic + " (mengandung angka atau titik dua, mungkin diubah script; isi English hanya jika teksnya memang tetap)\n" +
            "• " + empty + " teks kosong dilewati (diisi script)\n\n" +
            "Isi kolom English, simpan, lalu jalankan menu 3. Baris dengan English kosong dilewati.", "OK");

        EditorUtility.RevealInFinder(CsvPath);
    }


    // =====================================
    // 3. IMPOR CSV
    // =====================================

    [MenuItem("Valtera/Lokalisasi/3. Impor CSV ke Semua Scene")]
    public static void Import()
    {
        if (!File.Exists(CsvPath))
        {
            EditorUtility.DisplayDialog("Impor CSV", "File belum ada:\n" + CsvPath + "\n\nJalankan menu 2 dulu.", "OK");
            return;
        }

        List<List<string>> table = ParseCsv(File.ReadAllText(CsvPath, Encoding.UTF8));

        int header = -1;

        for (int i = 0; i < table.Count; i++)
        {
            if (table[i].Count >= 5 && table[i][0].Trim() == "Scene")
            {
                header = i;
                break;
            }
        }

        if (header < 0)
        {
            EditorUtility.DisplayDialog("Impor CSV", "Baris judul (Scene, Path, Status, Indonesia, English) tidak ditemukan.", "OK");
            return;
        }

        Dictionary<string, List<Row>> byScene = new Dictionary<string, List<Row>>();
        int skipped = 0;

        for (int i = header + 1; i < table.Count; i++)
        {
            List<string> f = table[i];

            if (f.Count < 5 || string.IsNullOrWhiteSpace(f[0]))
                continue;

            string english = Clean(f[4]);
            string indonesia = Clean(f[3]);

            if (english.Length == 0 || indonesia.Length == 0)
            {
                skipped++;
                continue;
            }

            string scene = f[0].Trim();

            if (!byScene.ContainsKey(scene))
                byScene[scene] = new List<Row>();

            byScene[scene].Add(new Row { scene = scene, path = f[1].Trim(), indonesia = indonesia, english = english });
        }

        if (byScene.Count == 0)
        {
            EditorUtility.DisplayDialog("Impor CSV", "Tidak ada baris dengan kolom English terisi.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Impor CSV",
            "Scene yang akan dibuka, diubah, dan disimpan: " + byScene.Count + "\nTeks yang akan dipasang: " +
            CountRows(byScene) + "\n\nLanjut?", "Lanjut", "Batal"))
            return;

        int applied = 0, missing = 0;

        bool done = ProcessScenes("Impor terjemahan", new List<string>(byScene.Keys), (scene, path) =>
        {
            bool changed = false;

            foreach (Row r in byScene[path])
            {
                GameObject go = FindByPath(scene, r.path);
                TMP_Text t = go != null ? go.GetComponent<TMP_Text>() : null;

                if (t == null)
                {
                    missing++;
                    Debug.LogWarning("[Lokalisasi] Objek teks tidak ditemukan: " + path + " > " + r.path);
                    continue;
                }

                LocalizedText loc = t.GetComponent<LocalizedText>();

                if (loc == null)
                    loc = Undo.AddComponent<LocalizedText>(t.gameObject);

                LocalizationGlossary.SetFields(loc, r.indonesia, r.english);

                applied++;
                changed = true;
            }

            return changed;
        });

        if (done)
            EditorUtility.DisplayDialog("Impor selesai",
                applied + " teks dipasang.\n" + missing + " tidak ditemukan (lihat Console).\n" +
                skipped + " baris dilewati (English atau Indonesia kosong).", "OK");
    }

    private static int CountRows(Dictionary<string, List<Row>> byScene)
    {
        int n = 0;

        foreach (KeyValuePair<string, List<Row>> kv in byScene)
            n += kv.Value.Count;

        return n;
    }


    // =====================================
    // 4. LAPORAN TEKS DI SCRIPT
    // =====================================

    [MenuItem("Valtera/Lokalisasi/4. Cari Teks di Script (laporan)")]
    public static void ScanScripts()
    {
        Regex assign = new Regex("(\\.text\\s*=|SetText\\s*\\()[^\\n]*\"[^\"\\n]*\\p{L}[^\"\\n]*\"");
        Regex tr = new Regex("\\bTr\\(");

        string[] files = Directory.GetFiles(Application.dataPath, "*.cs", SearchOption.AllDirectories);
        Array.Sort(files, StringComparer.OrdinalIgnoreCase);

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("Teks yang diisi lewat script dan belum dua bahasa (belum memakai Tr).");
        sb.AppendLine("Ubah menjadi GameSettings.Tr(\"Indonesia\", \"English\"), atau kirim laporan ini agar dibantu.");
        sb.AppendLine();

        int count = 0;

        foreach (string file in files)
        {
            string norm = file.Replace('\\', '/');

            if (norm.Contains("/Editor/") || norm.Contains("/Plugins/") || norm.Contains("/TextMesh Pro/"))
                continue;

            string[] lines = File.ReadAllLines(file);

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();

                if (line.StartsWith("//") || line.StartsWith("*") || line.StartsWith("/*"))
                    continue;

                if (!assign.IsMatch(line) || tr.IsMatch(line) || line.Contains("Debug."))
                    continue;

                sb.AppendLine(Path.GetFileName(file) + ":" + (i + 1) + "   " + line);
                count++;
            }
        }

        string path = Path.Combine(ProjectRoot, "Localization", "TeksDiScript.txt");

        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));

        EditorUtility.DisplayDialog("Laporan selesai",
            count + " baris ditemukan.\n\nFile: " + path, "OK");

        EditorUtility.RevealInFinder(path);
    }


    // =====================================
    // PEMROSESAN SCENE
    // =====================================

    private static string ProjectRoot
    {
        get { return Directory.GetParent(Application.dataPath).FullName; }
    }

    private static string CsvPath
    {
        get { return Path.Combine(ProjectRoot, "Localization", "ValteraTeks.csv"); }
    }

    private static List<string> BuildScenePaths()
    {
        List<string> list = new List<string>();

        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
        {
            if (s.enabled && !string.IsNullOrEmpty(s.path))
                list.Add(s.path);
        }

        return list;
    }

    // Membuka tiap scene, menjalankan visitor, menyimpan jika visitor mengembalikan true,
    // lalu mengembalikan susunan scene seperti semula.
    private static bool ProcessScenes(string title, List<string> paths, Func<Scene, string, bool> visitor)
    {
        if (paths.Count == 0)
        {
            EditorUtility.DisplayDialog(title, "Tidak ada scene aktif di Build Settings.", "OK");
            return false;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return false;

        SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();

        try
        {
            for (int i = 0; i < paths.Count; i++)
            {
                EditorUtility.DisplayProgressBar(title, paths[i], (float)i / paths.Count);

                if (!File.Exists(Path.Combine(ProjectRoot, paths[i])))
                {
                    Debug.LogWarning("[Lokalisasi] Scene tidak ditemukan, dilewati: " + paths[i]);
                    continue;
                }

                Scene scene = EditorSceneManager.OpenScene(paths[i], OpenSceneMode.Single);

                if (visitor(scene, paths[i]))
                    EditorSceneManager.SaveScene(scene);
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();

            if (setup != null && setup.Length > 0)
                EditorSceneManager.RestoreSceneManagerSetup(setup);
        }

        return true;
    }

    private static IEnumerable<TMP_Text> TextsIn(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (TMP_Text t in root.GetComponentsInChildren<TMP_Text>(true))
                yield return t;
        }
    }

    // Teks di dalam panel Setting dikelola SettingsPanel sendiri (nilai dan label dinamis).
    private static bool IsManagedElsewhere(TMP_Text t)
    {
        return t.GetComponentInParent<SettingsPanel>(true) != null;
    }

    private static int LetterCount(string text)
    {
        int n = 0;

        foreach (char c in text)
        {
            if (char.IsLetter(c))
                n++;
        }

        return n;
    }

    private static bool LooksDynamic(string text)
    {
        foreach (char c in text)
        {
            if (char.IsDigit(c) || c == ':' || c == '%')
                return true;
        }

        return false;
    }


    // =====================================
    // JALUR OBJEK DI HIERARKI
    // =====================================

    // Jalur "Canvas/Panel/Text". Saudara kembar bernama sama diberi "#nomor" agar tidak tertukar.
    private static string PathOf(Transform t)
    {
        List<string> parts = new List<string>();

        for (Transform cur = t; cur != null; cur = cur.parent)
            parts.Add(Segment(cur));

        parts.Reverse();

        return string.Join("/", parts);
    }

    private static string Segment(Transform t)
    {
        int total = 0;
        int index = 0;

        if (t.parent != null)
        {
            foreach (Transform sibling in t.parent)
            {
                if (sibling.name != t.name)
                    continue;

                if (sibling == t)
                    index = total;

                total++;
            }
        }
        else
        {
            foreach (GameObject root in t.gameObject.scene.GetRootGameObjects())
            {
                if (root.name != t.name)
                    continue;

                if (root.transform == t)
                    index = total;

                total++;
            }
        }

        return total > 1 ? t.name + "#" + index : t.name;
    }

    private static GameObject FindByPath(Scene scene, string path)
    {
        string[] parts = path.Split('/');
        Transform current = null;

        for (int i = 0; i < parts.Length; i++)
        {
            Transform next = null;

            if (i == 0)
            {
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    if (Segment(root.transform) == parts[0])
                    {
                        next = root.transform;
                        break;
                    }
                }
            }
            else
            {
                foreach (Transform child in current)
                {
                    if (Segment(child) == parts[i])
                    {
                        next = child;
                        break;
                    }
                }
            }

            if (next == null)
                return null;

            current = next;
        }

        return current != null ? current.gameObject : null;
    }


    // =====================================
    // CSV
    // =====================================

    private static string Esc(string s)
    {
        if (s == null)
            s = "";

        if (s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0)
            return "\"" + s.Replace("\"", "\"\"") + "\"";

        return s;
    }

    private static string Clean(string s)
    {
        return s == null ? "" : s.Replace("\r\n", "\n").Replace("\r", "").Trim();
    }

    private static int CountChar(string s, char c)
    {
        int n = 0;

        foreach (char x in s)
        {
            if (x == c)
                n++;
        }

        return n;
    }

    // Pemisah dideteksi otomatis: Excel versi Indonesia menyimpan CSV dengan titik koma.
    private static List<List<string>> ParseCsv(string content)
    {
        if (content.Length > 0 && content[0] == '\uFEFF')
            content = content.Substring(1);

        // Buang baris petunjuk "sep=," bila ada.
        if (content.StartsWith("sep=", StringComparison.OrdinalIgnoreCase))
        {
            int cut = content.IndexOf('\n');
            content = cut >= 0 ? content.Substring(cut + 1) : "";
        }

        int nl = content.IndexOf('\n');
        string headerLine = nl >= 0 ? content.Substring(0, nl) : content;
        char delimiter = CountChar(headerLine, ';') > CountChar(headerLine, ',') ? ';' : ',';

        List<List<string>> rows = new List<List<string>>();
        List<string> row = new List<string>();
        StringBuilder field = new StringBuilder();
        bool quoted = false;

        for (int i = 0; i < content.Length; i++)
        {
            char c = content[i];

            if (quoted)
            {
                if (c == '"')
                {
                    if (i + 1 < content.Length && content[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        quoted = false;
                    }
                }
                else
                {
                    field.Append(c);
                }
            }
            else if (c == '"')
            {
                quoted = true;
            }
            else if (c == delimiter)
            {
                row.Add(field.ToString());
                field.Length = 0;
            }
            else if (c == '\r')
            {
                // diabaikan, baris baru ditangani oleh '\n'
            }
            else if (c == '\n')
            {
                row.Add(field.ToString());
                field.Length = 0;
                rows.Add(row);
                row = new List<string>();
            }
            else
            {
                field.Append(c);
            }
        }

        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            rows.Add(row);
        }

        return rows;
    }
}
