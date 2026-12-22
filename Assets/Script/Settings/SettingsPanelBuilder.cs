using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// Membangun panel Setting tiga kolom (Resolusi, Suara, Bahasa) langsung ke Hierarchy,
/// meniru scene template "Settings" (ornamen, font, warna, posisi), memasang audio klik tombol,
/// menerjemahkan teks menu di scene, lalu menyambungkannya ke MainMenuController / PauseMenu.
/// Menu: Valtera > Bangun Panel Setting (scene aktif). Taruh file ini di Assets/Editor.
/// </summary>
public static class SettingsPanelBuilder
{
    // Skala desain template agar kontrol punya ruang cukup.
    private const float S = 1.3f;

    private static readonly Color Light = Hex("EAF0FA");
    private static readonly Color Navy = Hex("1F356B");
    private static readonly Color TrackDark = Hex("0F1E3A", 0.85f);
    private static readonly Color FillLight = Hex("DCE6F5");

    private static readonly Vector2 C = new Vector2(0.5f, 0.5f);

    private static Sprite uiSprite;
    private static Sprite knobSprite;

    // ---------- data template ----------
    private class SpriteInfo
    {
        public string name;
        public Sprite sprite;
        public Color color;
        public Vector2 pos;      // piksel canvas (belum diskalakan)
        public Vector2 size;     // piksel canvas (belum diskalakan)
        public float rotation;
        public bool flipX, flipY;
        public SpriteDrawMode mode;
        public int order;
        public int index;
    }

    private class TextInfo
    {
        public string text;
        public TMP_FontAsset font;
        public Color color;
        public FontStyles style;
        public float spacing;
        public Vector2 pos;      // piksel canvas (belum diskalakan)
    }

    private class Template
    {
        public Color background = Hex("31507F");
        public List<SpriteInfo> sprites = new List<SpriteInfo>();
        public List<TextInfo> texts = new List<TextInfo>();
    }

    // Kamus cadangan lengkap (selaras dengan LocalizationGlossary) jika LocalizationGlossary tidak dipakai.
    private static readonly Dictionary<string, (string id, string en)> FallbackTranslations =
        new Dictionary<string, (string, string)>(System.StringComparer.OrdinalIgnoreCase)
    {
        { "START", ("Mulai", "Start") },
        { "MULAI", ("Mulai", "Start") },
        { "PLAY", ("Main", "Play") },
        { "NEW GAME", ("Game Baru", "New Game") },
        { "CONTINUE", ("Lanjutkan", "Continue") },
        { "OPTION", ("Pengaturan", "Settings") },
        { "OPTIONS", ("Pengaturan", "Settings") },
        { "SETTING", ("Pengaturan", "Settings") },
        { "SETTINGS", ("Pengaturan", "Settings") },
        { "PENGATURAN", ("Pengaturan", "Settings") },
        { "CREDITS", ("Kredit", "Credits") },
        { "EXIT", ("Keluar", "Exit") },
        { "QUIT", ("Keluar", "Exit") },
        { "KELUAR", ("Keluar", "Exit") },
        { "RESUME", ("Lanjut", "Resume") },
        { "LANJUT", ("Lanjut", "Resume") },
        { "PAUSED", ("Dijeda", "Paused") },
        { "DIJEDA", ("Dijeda", "Paused") },
        { "PAUSE", ("Jeda", "Pause") },
        { "YES", ("Ya", "Yes") },
        { "YA", ("Ya", "Yes") },
        { "NO", ("Tidak", "No") },
        { "TIDAK", ("Tidak", "No") },
        { "BACK", ("Kembali", "Back") },
        { "KEMBALI", ("Kembali", "Back") },
        { "MAIN MENU", ("Menu Utama", "Main Menu") },
        { "MENU UTAMA", ("Menu Utama", "Main Menu") },
        { "RETRY", ("Ulangi", "Retry") },
        { "RESTART", ("Ulang", "Restart") },
        { "SELECT SECTOR", ("Pilih Sektor", "Select Sector") },
        { "PILIH SEKTOR", ("Pilih Sektor", "Select Sector") },
        { "KONTAMINASI GLOBAL", ("Kontaminasi Global", "Global Contamination") },
        { "KONTAMINASI LOKAL", ("Kontaminasi Lokal", "Local Contamination") },
        { "OBJEKTIF", ("Objektif", "Objective") },
        { "SEKTOR TERCEMAR", ("Sektor Tercemar", "Contaminated Sector") },
        { "KERAJAAN VALTERA", ("Kerajaan Valtera", "Kingdom of Valtera") },
        { "SEKTOR BERSIH", ("Sektor Bersih", "Sector Cleared") },
        { "ULANG DARI AWAL", ("Ulang dari Awal", "Restart from the Beginning") },
        { "ULANG DARI SEKTOR", ("Ulang dari Sektor", "Retry Sector") },
        { "LANJUT KE SEKTOR BERIKUTNYA", ("Lanjut ke Sektor Berikutnya", "Continue to Next Sector") },
        { "TAHAN [E] UNTUK MEMBERSIHKAN", ("Tahan [E] untuk membersihkan", "Hold [E] to clean") },
        { "TEKAN TOMBOL APA SAJA UNTUK MULAI", ("Tekan tombol apa saja untuk mulai", "Press any key to start") }
    };


    // =====================================================================
    [MenuItem("Valtera/Bangun Panel Setting (scene aktif)")]
    public static void Build()
    {
        Scene scene = SceneManager.GetActiveScene();

        if (!EditorUtility.DisplayDialog("Bangun Panel Setting",
            "Tool ini akan:\n" +
            "• membuat 'SettingsCanvas' berisi panel Setting tiga kolom (Resolusi, Suara, Bahasa)\n" +
            "• meniru scene template 'Settings' (ornamen, font, warna)\n" +
            "• menyambungkan judul dua bahasa, suara klik tombol, serta pengaturan resolusi & layar penuh\n" +
            "• menyambungkan ke tombol Option di Main Menu atau tombol Setting di Pause Menu\n" +
            "• menonaktifkan panel Setting lama (tidak dihapus)\n\nLanjut?",
            "Lanjut", "Batal"))
            return;

        bool translateOthers = EditorUtility.DisplayDialog("Bahasa",
            "Terjemahkan juga teks menu & UI lain di scene ini (START, OPTION, EXIT, RESUME, YES, NO, BACK, dll.) " +
            "mengikuti pilihan bahasa?\n\nBahasa bawaan: Indonesia (START menjadi MULAI).",
            "Ya, terjemahkan", "Tidak");

        uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        knobSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();

        // Hapus hasil build sebelumnya.
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == "SettingsCanvas")
                Undo.DestroyObjectImmediate(root);
        }

        bool isSettingsSceneItself = string.Equals(scene.name, "Settings", System.StringComparison.OrdinalIgnoreCase);
        Template template = ReadTemplate(scene, isSettingsSceneItself);

        if (template == null)
            template = new Template();

        // Jika dijalankan langsung di scene 'Settings', nonaktifkan objek template dunia agar tidak bertumpuk.
        if (isSettingsSceneItself)
            HideWorldTemplateObjects(scene);

        // ---------- Canvas ----------
        GameObject canvasGO = new GameObject("SettingsCanvas",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(canvasGO, "Bangun Panel Setting");
        canvasGO.layer = LayerMask.NameToLayer("UI");

        Canvas canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 600; // di atas Pause Menu (500)

        CanvasScaler scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        // ---------- Panel ----------
        GameObject panel = NewUI("SettingsPanel", canvasGO.transform);
        Stretch(Rect(panel));
        Color bg = template.background;
        bg.a = 0.98f;
        AddImage(panel, bg, false).raycastTarget = true; // menahan klik ke belakang panel
        panel.AddComponent<CanvasGroup>();
        SettingsPanel script = panel.AddComponent<SettingsPanel>();

        BuildOrnaments(panel.transform, template, out float lineDownY);

        // Posisi judul dan kolom dibaca dari template (atau bawaan).
        TextInfo title = FindText(template, "settings") ?? FindText(template, "pengaturan");
        TextInfo colRes = FindText(template, "resolusi") ?? FindText(template, "resolution");
        TextInfo colSound = FindText(template, "suara") ?? FindText(template, "sound");
        TextInfo colLang = FindText(template, "bahasa") ?? FindText(template, "language");

        TMP_FontAsset font = title != null ? title.font : (colRes != null ? colRes.font : null);

        Vector2 titlePos = title != null ? title.pos * S : new Vector2(20f, 330f);
        float colY = colSound != null ? colSound.pos.y * S : 196f;
        float x0 = colRes != null ? colRes.pos.x * S : -380f;
        float x1 = colSound != null ? colSound.pos.x * S : 10f;
        float x2 = colLang != null ? colLang.pos.x * S : 400f;

        Color titleColor = title != null ? title.color : Light;
        Color colColor = colRes != null ? colRes.color : Hex("14213D");

        // ---------- Judul dan judul kolom ----------
        TMP_Text titleText = Txt(panel.transform, "Title", "PENGATURAN", 64, titleColor,
            TextAlignmentOptions.Center, title != null ? title.style : FontStyles.Bold,
            titlePos, new Vector2(700f, 90f), font);
        if (title != null) titleText.characterSpacing = title.spacing;
        Loc(titleText, "PENGATURAN", "SETTINGS");

        ColumnTitle(panel.transform, "Resolusi", "Resolution", new Vector2(x0, colY), colColor, font, colRes);
        ColumnTitle(panel.transform, "Suara", "Sound", new Vector2(x1, colY), colColor, font, colSound);
        ColumnTitle(panel.transform, "Bahasa", "Language", new Vector2(x2, colY), colColor, font, colLang);

        // ---------- Kolom 1: Resolusi ----------
        float y = colY - 100f;
        TMP_Text prevText, nextText, fsText;

        Button prev = MakeButton(panel.transform, "ResolutionPrev", "<", new Vector2(x0 - 130f, y), new Vector2(58f, 58f), 34f, font, out prevText);
        TMP_Text resLabel = Txt(panel.transform, "ResolutionLabel", "1920 x 1080", 30, Light,
            TextAlignmentOptions.Center, FontStyles.Bold, new Vector2(x0, y), new Vector2(190f, 58f), font);
        Button next = MakeButton(panel.transform, "ResolutionNext", ">", new Vector2(x0 + 130f, y), new Vector2(58f, 58f), 34f, font, out nextText);

        Button fullscreen = MakeButton(panel.transform, "Fullscreen", "Layar Penuh: Ya",
            new Vector2(x0, y - 95f), new Vector2(320f, 58f), 28f, font, out fsText);

        // ---------- Kolom 2: Suara ----------
        Slider master = SoundRow(panel.transform, "Master", "Utama", "Master", new Vector2(x1, colY - 85f), font, out TMP_Text masterValue);
        Slider music = SoundRow(panel.transform, "Music", "Musik", "Music", new Vector2(x1, colY - 175f), font, out TMP_Text musicValue);
        Slider ambient = SoundRow(panel.transform, "Ambient", "Suasana", "Ambience", new Vector2(x1, colY - 265f), font, out TMP_Text ambientValue);

        // ---------- Kolom 3: Bahasa ----------
        TMP_Text idText, enText;
        Button langId = MakeButton(panel.transform, "LangIndonesia", "Indonesia", new Vector2(x2, y), new Vector2(280f, 64f), 30f, font, out idText);
        Button langEn = MakeButton(panel.transform, "LangEnglish", "English", new Vector2(x2, y - 90f), new Vector2(280f, 64f), 30f, font, out enText);

        // ---------- Tombol bawah ----------
        float bottomY = Mathf.Max(-470f, lineDownY - 80f);
        TMP_Text backText, resetText;

        Button back = MakeButton(panel.transform, "Back", "Kembali", new Vector2(-180f, bottomY), new Vector2(300f, 66f), 32f, font, out backText);
        Loc(backText, "Kembali", "Back");

        Button reset = MakeButton(panel.transform, "Reset", "Atur Ulang", new Vector2(180f, bottomY), new Vector2(300f, 66f), 32f, font, out resetText);
        Loc(resetText, "Atur Ulang", "Reset");

        // ---------- Sambungkan ke script ----------
        SetRef(script, "titleLabel", titleText);
        SetRef(script, "masterSlider", master);
        SetRef(script, "musicSlider", music);
        SetRef(script, "ambientSlider", ambient);
        SetRef(script, "masterValue", masterValue);
        SetRef(script, "musicValue", musicValue);
        SetRef(script, "ambientValue", ambientValue);
        SetRef(script, "resolutionPrev", prev);
        SetRef(script, "resolutionNext", next);
        SetRef(script, "resolutionLabel", resLabel);
        SetRef(script, "fullscreenButton", fullscreen);
        SetRef(script, "fullscreenLabel", fsText);
        SetRef(script, "langIndonesia", langId);
        SetRef(script, "langEnglish", langEn);
        SetRef(script, "langIndonesiaLabel", idText);
        SetRef(script, "langEnglishLabel", enText);
        SetRef(script, "backButton", back);
        SetRef(script, "resetButton", reset);

        AudioClip clickClip = FindButtonClickClip(scene);
        if (clickClip != null)
            SetRef(script, "buttonClickClip", clickClip);

        // Jika dijalankan langsung di scene 'Settings', panel dibiarkan aktif agar langsung tampil saat dimuat additive.
        panel.SetActive(isSettingsSceneItself);

        // ---------- Sambungkan ke Main Menu / Pause Menu ----------
        WireMainMenu(panel);
        WirePauseMenu(script);

        if (translateOthers)
            TranslateSceneTexts(scene, canvasGO);

        EnsureEventSystem();

        EditorUtility.SetDirty(script);
        EditorSceneManager.MarkSceneDirty(scene);
        Undo.CollapseUndoOperations(undoGroup);
        Selection.activeGameObject = panel;

        string clipInfo = clickClip != null
            ? "• Suara klik tombol otomatis disambungkan ke '" + clickClip.name + "'.\n"
            : "• Klip suara klik tidak ditemukan otomatis; isi 'Button Click Clip' di Inspector SettingsPanel jika diperlukan.\n";

        EditorUtility.DisplayDialog("Valtera",
            "Panel Setting berhasil dibuat di 'SettingsCanvas > SettingsPanel'.\n\n" +
            clipInfo +
            "• Judul dua bahasa (PENGATURAN / SETTINGS), resolusi, dan layar penuh sudah terhubung.\n" +
            "• Tekan Ctrl+S untuk menyimpan scene, lalu Play.",
            "OK");
    }


    // =====================================================================
    //  BACA TEMPLATE (scene 'Settings')
    // =====================================================================
    private static Template ReadTemplate(Scene activeScene, bool isSettingsSceneItself)
    {
        if (isSettingsSceneItself)
            return ExtractTemplateFromScene(activeScene);

        string path = null;

        foreach (string guid in AssetDatabase.FindAssets("t:Scene"))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);

            if (Path.GetFileNameWithoutExtension(p) == "Settings")
            {
                path = p;
                break;
            }
        }

        if (path == null)
        {
            Debug.LogWarning("[SettingsBuilder] Scene template 'Settings' tidak ditemukan. Dipakai tata letak bawaan tanpa ornamen.");
            return null;
        }

        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);

        try
        {
            return ExtractTemplateFromScene(scene);
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static Template ExtractTemplateFromScene(Scene scene)
    {
        Camera cam = null;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Camera c in root.GetComponentsInChildren<Camera>(true))
            {
                bool cOn = c.enabled && c.gameObject.activeInHierarchy;

                if (cam == null || (!(cam.enabled && cam.gameObject.activeInHierarchy) && cOn))
                    cam = c;
            }
        }

        if (cam == null || !cam.orthographic)
        {
            Debug.LogWarning("[SettingsBuilder] Kamera orthographic di scene 'Settings' tidak ditemukan. Dipakai tata letak bawaan.");
            return null;
        }

        float ppu = 1080f / (2f * cam.orthographicSize);
        Vector3 cp = cam.transform.position;

        Template t = new Template();
        t.background = cam.backgroundColor;

        int index = 0;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (SpriteRenderer sr in root.GetComponentsInChildren<SpriteRenderer>(false))
            {
                if (sr.sprite == null || !sr.enabled)
                    continue;

                if (sr.name.Trim().ToLowerInvariant() == "circle")
                    continue; // penanda putih di template

                Vector3 ls = sr.transform.lossyScale;

                Vector2 worldSize = sr.drawMode == SpriteDrawMode.Simple
                    ? sr.sprite.rect.size / sr.sprite.pixelsPerUnit
                    : sr.size;

                worldSize = new Vector2(worldSize.x * Mathf.Abs(ls.x), worldSize.y * Mathf.Abs(ls.y));

                Vector3 center = sr.bounds.center;

                SpriteInfo info = new SpriteInfo();
                info.name = sr.name;
                info.sprite = sr.sprite;
                info.color = sr.color;
                info.pos = new Vector2((center.x - cp.x) * ppu, (center.y - cp.y) * ppu);
                info.size = worldSize * ppu;
                info.rotation = sr.transform.eulerAngles.z;
                info.flipX = sr.flipX ^ (ls.x < 0f);
                info.flipY = sr.flipY ^ (ls.y < 0f);
                info.mode = sr.drawMode;
                info.order = SortingLayer.GetLayerValueFromID(sr.sortingLayerID) * 1000 + sr.sortingOrder;
                info.index = index++;

                t.sprites.Add(info);
            }

            foreach (TMP_Text tmp in root.GetComponentsInChildren<TMP_Text>(false))
            {
                if (string.IsNullOrWhiteSpace(tmp.text))
                    continue;

                Vector3 p = tmp.transform.position;

                TextInfo ti = new TextInfo();
                ti.text = tmp.text;
                ti.font = tmp.font;
                ti.color = tmp.color;
                ti.style = tmp.fontStyle;
                ti.spacing = tmp.characterSpacing;
                ti.pos = new Vector2((p.x - cp.x) * ppu, (p.y - cp.y) * ppu);

                t.texts.Add(ti);
            }
        }

        Debug.Log("[SettingsBuilder] Template dibaca: " + t.sprites.Count + " ornamen, " + t.texts.Count + " teks.");

        return t;
    }

    private static void HideWorldTemplateObjects(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == "SettingsCanvas" || root.GetComponent<EventSystem>() != null)
                continue;

            if (root.GetComponent<Camera>() != null)
            {
                AudioListener listener = root.GetComponent<AudioListener>();
                if (listener != null)
                    Undo.DestroyObjectImmediate(listener);
                root.tag = "Untagged";
                continue;
            }

            if (root.activeSelf)
            {
                Undo.RecordObject(root, "Nonaktifkan template Setting");
                root.SetActive(false);
            }
        }
    }

    private static TextInfo FindText(Template t, string lowerText)
    {
        foreach (TextInfo ti in t.texts)
        {
            if (ti.text.Trim().ToLowerInvariant() == lowerText)
                return ti;
        }

        return null;
    }

    // Ornamen template menjadi Image UI. Mengembalikan posisi Y garis bawah (untuk tombol bawah).
    private static void BuildOrnaments(Transform parent, Template t, out float lineDownY)
    {
        lineDownY = -338f;

        if (t.sprites.Count == 0)
            return;

        GameObject container = NewUI("Ornamen", parent);
        Stretch(Rect(container));

        List<SpriteInfo> sorted = new List<SpriteInfo>(t.sprites);
        sorted.Sort((a, b) => a.order != b.order ? a.order.CompareTo(b.order) : a.index.CompareTo(b.index));

        foreach (SpriteInfo info in sorted)
        {
            GameObject go = NewUI(info.name, container.transform);

            Image img = go.AddComponent<Image>();
            img.sprite = info.sprite;
            img.color = info.color;
            img.raycastTarget = false;

            img.type = info.mode == SpriteDrawMode.Sliced ? Image.Type.Sliced
                     : info.mode == SpriteDrawMode.Tiled ? Image.Type.Tiled
                     : Image.Type.Simple;

            RectTransform r = Rect(go);
            r.anchorMin = C; r.anchorMax = C; r.pivot = C;
            r.anchoredPosition = info.pos * S;
            r.sizeDelta = info.size * S;
            r.localRotation = Quaternion.Euler(0f, 0f, info.rotation);
            r.localScale = new Vector3(info.flipX ? -1f : 1f, info.flipY ? -1f : 1f, 1f);

            if (info.name.ToLowerInvariant().Contains("down"))
                lineDownY = info.pos.y * S;
        }
    }

    private static void ColumnTitle(Transform parent, string id, string en, Vector2 pos, Color color, TMP_FontAsset font, TextInfo info)
    {
        TMP_Text t = Txt(parent, "Kolom_" + id, id, 40, color, TextAlignmentOptions.Center,
            info != null ? info.style : FontStyles.Underline, pos, new Vector2(340f, 56f), font);

        if (info != null)
            t.characterSpacing = info.spacing;

        Loc(t, id, en);
    }


    // =====================================================================
    //  KONTROL UI
    // =====================================================================
    private static Slider SoundRow(Transform parent, string name, string labelId, string labelEn, Vector2 pos, TMP_FontAsset font, out TMP_Text valueText)
    {
        TMP_Text label = Txt(parent, name + "Label", labelId, 28, Light, TextAlignmentOptions.Left,
            FontStyles.Bold, pos + new Vector2(-70f, 26f), new Vector2(160f, 34f), font);
        Loc(label, labelId, labelEn);

        valueText = Txt(parent, name + "Value", "100%", 26, Light, TextAlignmentOptions.Right,
            FontStyles.Bold, pos + new Vector2(95f, 26f), new Vector2(100f, 34f), font);

        return MakeSlider(parent, name + "Slider", pos + new Vector2(0f, -14f), new Vector2(300f, 24f));
    }

    private static Slider MakeSlider(Transform parent, string name, Vector2 pos, Vector2 size)
    {
        GameObject go = NewUI(name, parent);
        Anchor(Rect(go), pos, size);

        GameObject bg = NewUI("Background", go.transform);
        AddImage(bg, TrackDark).raycastTarget = true;
        Stretch(Rect(bg));

        GameObject area = NewUI("Fill Area", go.transform);
        Stretch(Rect(area));
        Rect(area).offsetMin = new Vector2(4f, 4f);
        Rect(area).offsetMax = new Vector2(-4f, -4f);

        GameObject fill = NewUI("Fill", area.transform);
        AddImage(fill, FillLight);
        Stretch(Rect(fill));

        GameObject handleArea = NewUI("Handle Slide Area", go.transform);
        Stretch(Rect(handleArea));
        Rect(handleArea).offsetMin = new Vector2(14f, -5f);
        Rect(handleArea).offsetMax = new Vector2(-14f, 5f);

        GameObject handle = NewUI("Handle", handleArea.transform);
        Image handleImg = handle.AddComponent<Image>();
        handleImg.sprite = knobSprite;
        handleImg.color = Color.white;
        Anchor(Rect(handle), Vector2.zero, new Vector2(34f, 34f));
        Rect(handle).sizeDelta = new Vector2(34f, 0f); // tinggi mengikuti area (24 + 10)

        Slider slider = go.AddComponent<Slider>();
        slider.fillRect = Rect(fill);
        slider.handleRect = Rect(handle);
        slider.targetGraphic = handleImg;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
        slider.value = 1f;

        return slider;
    }

    private static Button MakeButton(Transform parent, string name, string label, Vector2 pos, Vector2 size,
        float fontSize, TMP_FontAsset font, out TMP_Text text)
    {
        GameObject go = NewUI(name, parent);
        Image img = AddImage(go, Navy);
        img.raycastTarget = true;
        Anchor(Rect(go), pos, size);

        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = Light;
        outline.effectDistance = new Vector2(2f, -2f);

        Button b = go.AddComponent<Button>();
        b.targetGraphic = img;

        ColorBlock cb = b.colors;
        cb.normalColor = new Color(0.88f, 0.88f, 0.88f, 1f);
        cb.highlightedColor = Color.white;
        cb.selectedColor = Color.white;
        cb.pressedColor = new Color(0.65f, 0.65f, 0.65f, 1f);
        cb.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
        cb.colorMultiplier = 1f;
        cb.fadeDuration = 0.08f;
        b.colors = cb;

        text = Txt(go.transform, "Text", label, fontSize, Light, TextAlignmentOptions.Center, FontStyles.Bold,
            Vector2.zero, Vector2.zero, font);
        Stretch(Rect(text.gameObject));

        return b;
    }

    private static void Loc(TMP_Text text, string indonesia, string english)
    {
        LocalizedText loc = text.gameObject.AddComponent<LocalizedText>();
        LocalizationGlossary.SetFields(loc, indonesia, english);
    }


    // =====================================================================
    //  SAMBUNGKAN KE MENU & AUDIO YANG SUDAH ADA
    // =====================================================================
    private static AudioClip FindButtonClickClip(Scene scene)
    {
        // 1. Cek AudioSource pada tombol/UI di scene aktif terlebih dahulu.
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (AudioSource src in root.GetComponentsInChildren<AudioSource>(true))
            {
                if (src != null && !src.loop && src.clip != null && src.clip.length <= 1.2f)
                    return src.clip;
            }
        }

        // 2. Cari di folder Assets berdasarkan kata kunci suara klik tombol.
        string[] keywords = { "click", "button", "btn", "ui", "select", "tap" };
        for (int k = 0; k < keywords.Length; k++)
        {
            foreach (string guid in AssetDatabase.FindAssets(keywords[k] + " t:AudioClip", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip != null && clip.length <= 1.5f)
                    return clip;
            }
        }

        return null;
    }

    private static void EnsureEventSystem()
    {
        if (Object.FindAnyObjectByType<EventSystem>() != null)
            return;

        GameObject es = new GameObject("EventSystem", typeof(EventSystem));
        Undo.RegisterCreatedObjectUndo(es, "Buat EventSystem");

#if ENABLE_INPUT_SYSTEM
        InputSystemUIInputModule module = es.AddComponent<InputSystemUIInputModule>();
        module.AssignDefaultActions();
#else
        es.AddComponent<StandaloneInputModule>();
#endif
    }

    private static void WireMainMenu(GameObject panel)
    {
        MainMenuController menu = Object.FindAnyObjectByType<MainMenuController>(FindObjectsInactive.Include);

        if (menu == null)
            return;

        SerializedObject so = new SerializedObject(menu);
        SerializedProperty prop = so.FindProperty("settingsPanel");

        if (prop == null)
        {
            Debug.LogWarning("[SettingsBuilder] Field 'settingsPanel' tidak ada di MainMenuController.");
            return;
        }

        GameObject old = prop.objectReferenceValue as GameObject;

        if (old != null && old != panel)
        {
            Undo.RecordObject(old, "Nonaktifkan panel Setting lama");
            old.SetActive(false);
        }

        prop.objectReferenceValue = panel;
        so.ApplyModifiedProperties();

        Debug.Log("[SettingsBuilder] MainMenuController.settingsPanel sekarang menunjuk ke panel Setting baru. Tombol Option membukanya.");
    }

    // Tombol "Setting" milik PauseMenu dialihkan membuka panel ini.
    private static void WirePauseMenu(SettingsPanel script)
    {
        System.Type pauseType = System.Type.GetType("PauseMenu");

        if (pauseType == null)
            return;

        Component pause = Object.FindFirstObjectByType(pauseType, FindObjectsInactive.Include) as Component;

        if (pause == null)
            return;

        int rewired = 0;

        foreach (Button b in pause.GetComponentsInChildren<Button>(true))
        {
            if (!LooksLikeSettingButton(b))
                continue;

            for (int i = b.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
                UnityEventTools.RemovePersistentListener(b.onClick, i);

            UnityEventTools.AddPersistentListener(b.onClick, new UnityAction(script.Open));
            EditorUtility.SetDirty(b);
            rewired++;

            Debug.Log("[SettingsBuilder] Tombol '" + b.name + "' di Pause Menu sekarang membuka panel Setting baru.");
        }

        if (rewired == 0)
        {
            Debug.LogWarning("[SettingsBuilder] Tombol Setting di Pause Menu tidak ditemukan otomatis. " +
                             "Sambungkan manual: OnClick tombol Setting > SettingsPanel > Open().");
        }
    }

    private static bool LooksLikeSettingButton(Button b)
    {
        string n = b.name.ToLowerInvariant();

        if (n.Contains("setting") || n.Contains("option") || n.Contains("pengaturan"))
            return true;

        TMP_Text label = b.GetComponentInChildren<TMP_Text>(true);

        if (label != null)
        {
            string t = label.text.Trim().ToLowerInvariant();
            return t == "setting" || t == "settings" || t == "option" || t == "options" || t == "pengaturan";
        }

        return false;
    }

    // Teks menu lain (START, EXIT, ...) ikut berganti bahasa menggunakan LocalizationGlossary.
    private static void TranslateSceneTexts(Scene scene, GameObject exclude)
    {
        int count = 0;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (TMP_Text t in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (t == null || t.transform.IsChildOf(exclude.transform) || t.GetComponent<LocalizedText>() != null)
                    continue;

                if (LocalizationGlossary.Localize(t))
                {
                    EditorUtility.SetDirty(t);
                    count++;
                    continue;
                }

                string key = t.text.Trim().ToUpperInvariant();
                if (FallbackTranslations.TryGetValue(key, out var pair))
                {
                    LocalizedText loc = Undo.AddComponent<LocalizedText>(t.gameObject);
                    LocalizationGlossary.SetFields(loc, pair.id, pair.en);
                    EditorUtility.SetDirty(t);
                    count++;
                }
            }
        }

        Debug.Log("[SettingsBuilder] " + count + " teks menu diberi terjemahan.");
    }


    // =====================================================================
    //  HELPER
    // =====================================================================
    private static Color Hex(string hex, float alpha = 1f)
    {
        Color c;
        ColorUtility.TryParseHtmlString("#" + hex, out c);
        c.a = alpha;
        return c;
    }

    private static GameObject NewUI(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.layer = LayerMask.NameToLayer("UI");
        return go;
    }

    private static RectTransform Rect(GameObject go)
    {
        return (RectTransform)go.transform;
    }

    // Titik tengah dengan ukuran tetap.
    private static void Anchor(RectTransform r, Vector2 pos, Vector2 size)
    {
        r.anchorMin = C;
        r.anchorMax = C;
        r.pivot = C;
        r.anchoredPosition = pos;
        r.sizeDelta = size;
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.pivot = C;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }

    private static Image AddImage(GameObject go, Color color, bool useSprite = true)
    {
        Image img = go.AddComponent<Image>();

        if (useSprite && uiSprite != null)
        {
            img.sprite = uiSprite;
            img.type = Image.Type.Sliced;
        }

        img.color = color;
        img.raycastTarget = false;

        return img;
    }

    private static TMP_Text Txt(Transform parent, string name, string text, float size, Color color,
        TextAlignmentOptions align, FontStyles style, Vector2 pos, Vector2 rectSize, TMP_FontAsset font)
    {
        GameObject go = NewUI(name, parent);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();

        if (font != null)
            t.font = font;

        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.fontStyle = style;
        t.raycastTarget = false;

        Anchor(Rect(go), pos, rectSize);

        return t;
    }

    private static void SetRef(Object target, string field, Object value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);

        if (p == null)
        {
            Debug.LogWarning("[SettingsBuilder] Field '" + field + "' tidak ditemukan di " + target.GetType().Name + ".");
            return;
        }

        p.objectReferenceValue = value;
        so.ApplyModifiedProperties();
    }
}
