using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

/// <summary>
/// Halaman "Kontrol" (keybinds) di dalam panel Setting. Dipasang dan dibangun OTOMATIS oleh
/// SettingsPanel lewat kode (tidak perlu menjalankan builder lagi): tombol "Kontrol" muncul di
/// antara Kembali dan Atur Ulang, lalu membuka halaman berisi semua aksi dengan dua slot tombol
/// (utama dan alternatif).
///
/// Cara pakai: klik sebuah tombol lalu tekan tombol baru. ESC atau B gamepad membatalkan.
/// Backspace atau Delete mengosongkan slot alternatif. Tombol yang sudah dipakai aksi lain
/// ditukar otomatis, jadi tidak pernah ada dua aksi dengan tombol sama.
/// </summary>
public class KeybindsPanel : MonoBehaviour
{
    private class Row
    {
        public GameAction action;
        public TMP_Text nameText;
        public Button[] buttons = new Button[KeyBindings.SlotCount];
        public TMP_Text[] labels = new TMP_Text[KeyBindings.SlotCount];
        public Image[] fills = new Image[KeyBindings.SlotCount];
    }

    // Warna selaras dengan panel Setting (navy dan terang).
    private static readonly Color Light = new Color(0.918f, 0.941f, 0.980f);
    private static readonly Color Navy = new Color(0.122f, 0.208f, 0.420f);
    private static readonly Color NavyDark = new Color(0.09f, 0.15f, 0.29f);
    private static readonly Color Warn = new Color(1f, 0.85f, 0.5f);

    private RectTransform host;
    private Button backTemplate;
    private Button resetTemplate;
    private Button controlsButton;
    private TMP_Text controlsLabel;

    private TMP_FontAsset font;
    private Sprite sprite;
    private Image.Type spriteType = Image.Type.Sliced;
    private Color pageColor = new Color(0.19f, 0.31f, 0.50f, 1f);

    private GameObject page;
    private CanvasGroup pageGroup;
    private TMP_Text titleText, hintText, headName, headMain, headAlt, messageText, backLabel, resetLabel;
    private readonly List<Row> rows = new List<Row>();

    private bool initialized;
    private bool built;
    private bool listening;
    private GameAction listenAction;
    private int listenSlot;
    private int listenFrame;
    private int openFrame;
    private int handledFrame = -1;
    private float messageUntil;

    /// <summary>Halaman Kontrol sedang terbuka.</summary>
    public bool IsOpen
    {
        get { return page != null && page.activeSelf; }
    }

    /// <summary>
    /// Dipakai SettingsPanel agar ESC atau B yang sama tidak ikut menutup panel Setting:
    /// true selama halaman terbuka, dan pada frame saat halaman ini baru menutup dirinya.
    /// </summary>
    public bool HandledBackThisFrame
    {
        get { return IsOpen || handledFrame == Time.frameCount; }
    }


    // =====================================
    // LIFECYCLE
    // =====================================

    private void OnEnable()
    {
        GameSettings.LanguageChanged += RefreshTexts;
        KeyBindings.Changed += RefreshRows;
    }

    private void OnDisable()
    {
        GameSettings.LanguageChanged -= RefreshTexts;
        KeyBindings.Changed -= RefreshRows;

        listening = false;

        // Panel Setting ditutup: halaman Kontrol ikut ditutup agar saat dibuka lagi mulai dari awal.
        if (page != null)
            page.SetActive(false);
    }

    /// <summary>Dipanggil SettingsPanel sekali: memberi tahu panel induk dan tombol-tombol acuan.</summary>
    public void Init(RectTransform root, Button back, Button reset, Button existingControlsButton)
    {
        if (initialized)
            return;

        initialized = true;

        host = root;
        backTemplate = back != null ? back : FindButton("Back");
        resetTemplate = reset != null ? reset : FindButton("Reset");
        controlsButton = existingControlsButton;

        CacheStyle();
        EnsureControlsButton();
    }

    private Button FindButton(string childName)
    {
        if (host == null)
            return null;

        Transform t = host.Find(childName);

        return t != null ? t.GetComponent<Button>() : null;
    }

    private void CacheStyle()
    {
        if (resetTemplate != null)
        {
            TMP_Text t = resetTemplate.GetComponentInChildren<TMP_Text>(true);

            if (t != null)
                font = t.font;

            Image img = resetTemplate.targetGraphic as Image;

            if (img != null && img.sprite != null)
            {
                sprite = img.sprite;
                spriteType = img.type;
            }
        }

        if (host != null)
        {
            Image bg = host.GetComponent<Image>();

            if (bg != null)
            {
                pageColor = bg.color;
                pageColor.a = 1f;
            }
        }
    }

    // Tombol "Kontrol" dibuat dengan menggandakan tombol Atur Ulang, lalu ketiganya disejajarkan.
    private void EnsureControlsButton()
    {
        if (controlsButton == null && resetTemplate != null && backTemplate != null)
        {
            RectTransform backRt = (RectTransform)backTemplate.transform;
            RectTransform resetRt = (RectTransform)resetTemplate.transform;

            GameObject clone = Instantiate(resetTemplate.gameObject, resetRt.parent);
            clone.name = "Controls";

            controlsButton = clone.GetComponent<Button>();
            controlsButton.onClick.RemoveAllListeners();

            LocalizedText loc = clone.GetComponentInChildren<LocalizedText>(true);

            if (loc != null)
                Destroy(loc);

            RectTransform cloneRt = (RectTransform)clone.transform;

            Vector2 a = backRt.anchoredPosition;
            Vector2 b = resetRt.anchoredPosition;

            float midX = (a.x + b.x) * 0.5f;
            float step = Mathf.Max(Mathf.Abs(b.x - a.x), resetRt.sizeDelta.x + 40f);

            backRt.anchoredPosition = new Vector2(midX - step, a.y);
            cloneRt.anchoredPosition = new Vector2(midX, b.y);
            resetRt.anchoredPosition = new Vector2(midX + step, b.y);
        }

        // Cadangan: tombol acuan tidak ditemukan, buat tombol Kontrol sendiri di tengah bawah.
        if (controlsButton == null && host != null)
        {
            Image fill;

            controlsButton = MakeButton(host, "Controls", new Vector2(0f, -430f), new Vector2(300f, 66f), 32f,
                out controlsLabel, out fill);

            Debug.LogWarning("[Keybinds] Tombol Kembali atau Atur Ulang tidak ditemukan di panel ini. " +
                             "Tombol 'Kontrol' dibuat sendiri di tengah bawah.", this);
        }

        if (controlsButton != null)
        {
            controlsButton.gameObject.SetActive(true);
            controlsButton.onClick.AddListener(Show);

            if (controlsLabel == null)
                controlsLabel = controlsButton.GetComponentInChildren<TMP_Text>(true);

            Debug.Log("[Keybinds] Tombol 'Kontrol' siap di " + host.name + ".", this);
        }

        RefreshTexts();
    }


    // =====================================
    // BUKA DAN TUTUP
    // =====================================

    public void Show()
    {
        if (host == null)
            return;

        Build();

        if (page == null)
            return;

        openFrame = Time.frameCount;

        CancelListening();

        page.SetActive(true);
        page.transform.SetAsLastSibling();

        RefreshTexts();

        StopAllCoroutines();
        StartCoroutine(FadeIn());

        if (Gamepad.current != null && EventSystem.current != null && rows.Count > 0)
            EventSystem.current.SetSelectedGameObject(rows[0].buttons[0].gameObject);
    }

    public void Hide()
    {
        handledFrame = Time.frameCount;

        CancelListening();

        if (page != null)
            page.SetActive(false);

        if (Gamepad.current != null && EventSystem.current != null && controlsButton != null)
            EventSystem.current.SetSelectedGameObject(controlsButton.gameObject);
    }

    private IEnumerator FadeIn()
    {
        if (pageGroup == null)
            yield break;

        const float duration = 0.15f;

        pageGroup.alpha = 0f;

        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            pageGroup.alpha = t / duration;
            yield return null;
        }

        pageGroup.alpha = 1f;
    }


    // =====================================
    // INPUT
    // =====================================

    private void Update()
    {
        if (!IsOpen)
            return;

        if (messageText != null && messageText.text.Length > 0 && !listening && Time.unscaledTime > messageUntil)
            messageText.text = "";

        if (Time.frameCount <= openFrame)
            return;

        Keyboard kb = Keyboard.current;
        Gamepad gp = Gamepad.current;

        bool esc = kb != null && kb.escapeKey.wasPressedThisFrame;
        bool pad = gp != null && gp.buttonEast.wasPressedThisFrame;

        if (listening)
        {
            // Klik atau Enter yang memulai mode tekan-tombol tidak boleh terbaca sebagai tombol baru.
            if (Time.frameCount <= listenFrame)
                return;

            if (esc || pad)
            {
                handledFrame = Time.frameCount;
                CancelListening();
                ShowMessage(Tr("Dibatalkan.", "Cancelled."), false);
                return;
            }

            if (kb == null)
                return;

            if (kb.backspaceKey.wasPressedThisFrame || kb.deleteKey.wasPressedThisFrame)
            {
                handledFrame = Time.frameCount;
                ClearListened();
                return;
            }

            if (!kb.anyKey.wasPressedThisFrame)
                return;

            foreach (KeyControl k in kb.allKeys)
            {
                if (!k.wasPressedThisFrame)
                    continue;

                Key code = k.keyCode;

                if (code == Key.None || code == Key.IMESelected)
                    continue;

                ApplyListened(code);
                return;
            }

            return;
        }

        if (esc || pad)
            Hide();
    }

    private void BeginListening(GameAction action, int slot)
    {
        listening = true;
        listenAction = action;
        listenSlot = slot;
        listenFrame = Time.frameCount;

        ShowMessage(Tr("Tekan tombol baru untuk ", "Press a new key for ") + KeyBindings.ActionName(action) +
                    (slot == 1 ? Tr(" (alternatif)", " (alternate)") : "") + "   -   ESC: " + Tr("batal", "cancel"), false);

        messageUntil = float.MaxValue;

        RefreshRows();
    }

    private void CancelListening()
    {
        if (!listening)
            return;

        listening = false;
        RefreshRows();
    }

    private void ApplyListened(Key code)
    {
        GameAction other;
        int otherSlot;

        BindResult result = KeyBindings.Assign(listenAction, listenSlot, code, out other, out otherSlot);

        string mine = KeyBindings.ActionName(listenAction) + " = " + KeyBindings.KeyLabel(code);
        string theirs = KeyBindings.ActionName(other) + (otherSlot == 1 ? Tr(" (alternatif)", " (alternate)") : "");

        switch (result)
        {
            case BindResult.Reserved:
                // Tetap menunggu tombol lain.
                ShowMessage(Tr("Tombol ini tidak bisa dipakai. Pilih tombol lain.", "This key can't be used. Pick another."), true);
                messageUntil = float.MaxValue;
                return;

            case BindResult.InUse:
                ShowMessage(Tr("Tombol itu adalah tombol utama ", "That key is the main key of ") + KeyBindings.ActionName(other) +
                            Tr(". Ganti tombol utama itu dulu.", ". Change that one first."), true);
                break;

            case BindResult.Swapped:
                ShowMessage(mine + "   -   " + Tr("tombol lama dipindah ke ", "old key moved to ") + theirs, false);
                break;

            case BindResult.TookFromAlternate:
                ShowMessage(mine + "   -   " + Tr("slot ", "slot of ") + theirs + Tr(" dikosongkan", " cleared"), false);
                break;

            case BindResult.Assigned:
                ShowMessage(Tr("Tersimpan: ", "Saved: ") + mine, false);
                break;
        }

        CancelListening();
    }

    private void ClearListened()
    {
        if (listenSlot == 0)
        {
            ShowMessage(Tr("Tombol utama tidak bisa dikosongkan.", "The main key can't be cleared."), true);
            messageUntil = float.MaxValue;
            return;
        }

        KeyBindings.Clear(listenAction, listenSlot);
        ShowMessage(Tr("Slot alternatif dikosongkan: ", "Alternate cleared: ") + KeyBindings.ActionName(listenAction), false);
        CancelListening();
    }

    private void ResetAll()
    {
        CancelListening();
        KeyBindings.ResetAll();
        ShowMessage(Tr("Semua tombol dikembalikan ke bawaan.", "All keys restored to defaults."), false);
    }

    private void ShowMessage(string text, bool warning)
    {
        if (messageText == null)
            return;

        messageText.text = text;
        messageText.color = warning ? Warn : Light;
        messageUntil = Time.unscaledTime + 5f;
    }


    // =====================================
    // TEKS
    // =====================================

    private static string Tr(string id, string en)
    {
        return GameSettings.Tr(id, en);
    }

    private void RefreshTexts()
    {
        if (controlsLabel != null)
            controlsLabel.text = Tr("Kontrol", "Controls");

        if (!built)
            return;

        titleText.text = Tr("KONTROL", "CONTROLS");
        hintText.text = Tr("Klik tombol lalu tekan tombol baru   ·   ESC batal   ·   Backspace kosongkan slot alternatif",
                           "Click a button then press the new key   ·   ESC cancel   ·   Backspace clears the alternate slot");
        headName.text = Tr("Aksi", "Action");
        headMain.text = Tr("Utama", "Primary");
        headAlt.text = Tr("Alternatif", "Alternate");
        backLabel.text = Tr("Kembali", "Back");
        resetLabel.text = Tr("Atur Ulang", "Reset");

        for (int i = 0; i < rows.Count; i++)
            rows[i].nameText.text = KeyBindings.ActionName(rows[i].action);

        RefreshRows();
    }

    private void RefreshRows()
    {
        if (!built)
            return;

        for (int i = 0; i < rows.Count; i++)
        {
            Row row = rows[i];

            for (int s = 0; s < KeyBindings.SlotCount; s++)
            {
                bool active = listening && listenAction == row.action && listenSlot == s;
                Key key = KeyBindings.Get(row.action, s);

                row.labels[s].text = active ? Tr("Tekan tombol...", "Press a key...") : KeyBindings.KeyLabel(key);
                row.labels[s].color = active ? NavyDark : (key == Key.None ? new Color(Light.r, Light.g, Light.b, 0.55f) : Light);
                row.fills[s].color = active ? Light : Navy;
            }
        }
    }


    // =====================================
    // MEMBANGUN HALAMAN (lewat kode)
    // =====================================

    private void Build()
    {
        if (built)
            return;

        built = true;

        page = NewUI("KeybindsPage", host);
        Stretch(Rect(page));

        Image bg = page.AddComponent<Image>();
        bg.color = pageColor;
        bg.raycastTarget = true; // menahan klik ke kolom Setting di belakangnya

        pageGroup = page.AddComponent<CanvasGroup>();

        titleText = Txt(page.transform, "Title", "", 64, Light, TextAlignmentOptions.Center, FontStyles.Bold,
            new Vector2(0f, 410f), new Vector2(900f, 90f));
        titleText.characterSpacing = 8f;

        hintText = Txt(page.transform, "Hint", "", 24, Light, TextAlignmentOptions.Center, FontStyles.Normal,
            new Vector2(0f, 345f), new Vector2(1500f, 36f));

        headName = Txt(page.transform, "HeadAction", "", 28, Light, TextAlignmentOptions.Left, FontStyles.Underline,
            new Vector2(-285f, 290f), new Vector2(380f, 40f));
        headMain = Txt(page.transform, "HeadMain", "", 28, Light, TextAlignmentOptions.Center, FontStyles.Underline,
            new Vector2(85f, 290f), new Vector2(240f, 40f));
        headAlt = Txt(page.transform, "HeadAlt", "", 28, Light, TextAlignmentOptions.Center, FontStyles.Underline,
            new Vector2(355f, 290f), new Vector2(240f, 40f));

        float y = 225f;

        foreach (GameAction action in System.Enum.GetValues(typeof(GameAction)))
        {
            BuildRow(action, y);
            y -= 60f;
        }

        messageText = Txt(page.transform, "Message", "", 26, Light, TextAlignmentOptions.Center, FontStyles.Bold,
            new Vector2(0f, -330f), new Vector2(1500f, 40f));

        Button back = MakeButton(page.transform, "Back", new Vector2(-180f, -420f), new Vector2(300f, 66f), 32f, out backLabel, out Image backFill);
        back.onClick.AddListener(Hide);

        Button reset = MakeButton(page.transform, "ResetKeys", new Vector2(180f, -420f), new Vector2(300f, 66f), 32f, out resetLabel, out Image resetFill);
        reset.onClick.AddListener(ResetAll);

        RefreshTexts();
    }

    private void BuildRow(GameAction action, float y)
    {
        Row row = new Row();
        row.action = action;

        // Garis latar tipis agar baris mudah dibaca.
        GameObject stripe = NewUI("Stripe_" + action, page.transform);
        Image stripeImg = stripe.AddComponent<Image>();
        stripeImg.color = new Color(Light.r, Light.g, Light.b, 0.07f);
        stripeImg.raycastTarget = false;
        Anchor(Rect(stripe), new Vector2(0f, y), new Vector2(980f, 54f));

        row.nameText = Txt(page.transform, "Name_" + action, "", 28, Light, TextAlignmentOptions.Left, FontStyles.Bold,
            new Vector2(-285f, y), new Vector2(380f, 50f));

        float[] xs = { 85f, 355f };

        for (int s = 0; s < KeyBindings.SlotCount; s++)
        {
            TMP_Text label;
            Image fill;

            GameAction captured = action;
            int slot = s;

            Button b = MakeButton(page.transform, "Key_" + action + "_" + s, new Vector2(xs[s], y), new Vector2(240f, 48f), 26f, out label, out fill);
            b.onClick.AddListener(() => BeginListening(captured, slot));

            row.buttons[s] = b;
            row.labels[s] = label;
            row.fills[s] = fill;
        }

        rows.Add(row);
    }


    // =====================================
    // HELPER UI
    // =====================================

    private GameObject NewUI(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = host.gameObject.layer;
        go.transform.SetParent(parent, false);
        return go;
    }

    private static RectTransform Rect(GameObject go)
    {
        return (RectTransform)go.transform;
    }

    private static void Anchor(RectTransform r, Vector2 pos, Vector2 size)
    {
        Vector2 c = new Vector2(0.5f, 0.5f);

        r.anchorMin = c;
        r.anchorMax = c;
        r.pivot = c;
        r.anchoredPosition = pos;
        r.sizeDelta = size;
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.pivot = new Vector2(0.5f, 0.5f);
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }

    private TMP_Text Txt(Transform parent, string name, string text, float size, Color color,
        TextAlignmentOptions align, FontStyles style, Vector2 pos, Vector2 rectSize)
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

    private Button MakeButton(Transform parent, string name, Vector2 pos, Vector2 size, float fontSize,
        out TMP_Text label, out Image fill)
    {
        GameObject go = NewUI(name, parent);

        fill = go.AddComponent<Image>();

        if (sprite != null)
        {
            fill.sprite = sprite;
            fill.type = spriteType;
        }

        fill.color = Navy;
        fill.raycastTarget = true;

        Anchor(Rect(go), pos, size);

        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = Light;
        outline.effectDistance = new Vector2(2f, -2f);

        Button b = go.AddComponent<Button>();
        b.targetGraphic = fill;

        ColorBlock cb = b.colors;
        cb.normalColor = new Color(0.88f, 0.88f, 0.88f, 1f);
        cb.highlightedColor = Color.white;
        cb.selectedColor = Color.white;
        cb.pressedColor = new Color(0.65f, 0.65f, 0.65f, 1f);
        cb.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
        cb.colorMultiplier = 1f;
        cb.fadeDuration = 0.08f;
        b.colors = cb;

        label = Txt(go.transform, "Text", "", fontSize, Light, TextAlignmentOptions.Center, FontStyles.Bold,
            Vector2.zero, Vector2.zero);
        Stretch(Rect(label.gameObject));

        label.enableAutoSizing = true;
        label.fontSizeMin = 14f;
        label.fontSizeMax = fontSize;

        return b;
    }
}
