using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

/// <summary>
/// Menambahkan & menghubungkan tombol "Leaderboard" pada Scn_MainMenu.
/// Bisa dipasang ke Button yang sudah ada, atau dijalankan lewat menu:
/// Valtera > Pasang Tombol Leaderboard (Main Menu).
/// </summary>
public class MainMenuLeaderboardButton : MonoBehaviour
{
    [Header("Pengaturan Scene & Label")]
    [SerializeField] private string mainMenuKeyword = "Menu";
    [SerializeField] private string labelIndonesian = "Leaderboard";
    [SerializeField] private string labelEnglish = "Leaderboard";

    [Header("Referensi Tombol (Kosongkan agar otomatis)")]
    [SerializeField] private Button leaderboardButton;
    [SerializeField] private TMP_Text buttonLabel;

    private bool wired;

    private void Awake()
    {
        if (!IsMainMenuScene())
        {
            enabled = false;
            return;
        }

        if (leaderboardButton == null)
            leaderboardButton = GetComponent<Button>();

        if (leaderboardButton == null)
            leaderboardButton = FindExistingLeaderboardButton(gameObject.scene);

        if (leaderboardButton == null)
            leaderboardButton = CreateOrCloneMenuButton(gameObject.scene, out buttonLabel);

        if (leaderboardButton != null && buttonLabel == null)
            buttonLabel = leaderboardButton.GetComponentInChildren<TMP_Text>(true);

        DisableStaticLocalizer();
        WireButton();
        RefreshLabel();
    }

    private void OnEnable()
    {
        GameSettings.LanguageChanged += RefreshLabel;
        RefreshLabel();
    }

    private void OnDisable()
    {
        GameSettings.LanguageChanged -= RefreshLabel;
    }

    private void WireButton()
    {
        if (wired || leaderboardButton == null)
            return;

        wired = true;
        leaderboardButton.onClick.AddListener(OpenLeaderboard);
    }

    public void OpenLeaderboard()
    {
        SectorLeaderboard.OpenFromMainMenu();
    }

    private void RefreshLabel()
    {
        if (buttonLabel != null)
            buttonLabel.text = GameSettings.Tr(labelIndonesian, labelEnglish);
    }

    private void DisableStaticLocalizer()
    {
        if (leaderboardButton == null)
            return;

        MonoBehaviour[] behaviours = leaderboardButton.GetComponentsInChildren<MonoBehaviour>(true);
        for (int i = 0; i < behaviours.Length; i++)
        {
            MonoBehaviour mb = behaviours[i];
            if (mb == null || mb == this)
                continue;

            if (mb.GetType().Name.IndexOf("Localiz", StringComparison.OrdinalIgnoreCase) >= 0)
                mb.enabled = false;
        }
    }

    private bool IsMainMenuScene()
    {
        if (string.IsNullOrWhiteSpace(mainMenuKeyword))
            return true;

        string sceneName = gameObject.scene.name;
        return !string.IsNullOrEmpty(sceneName) &&
               sceneName.IndexOf(mainMenuKeyword.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static Button FindExistingLeaderboardButton(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root == null)
                continue;

            foreach (Button b in root.GetComponentsInChildren<Button>(true))
            {
                if (b != null && b.name.IndexOf("Leaderboard", StringComparison.OrdinalIgnoreCase) >= 0)
                    return b;
            }
        }
        return null;
    }

    /// <summary>
    /// Menggandakan salah satu tombol menu utama yang sudah ada agar bentuk, font,
    /// dan posisinya langsung serasi dengan tampilan Scn_MainMenu.
    /// </summary>
    private static Button CreateOrCloneMenuButton(Scene scene, out TMP_Text createdLabel)
    {
        createdLabel = null;

        Button templateBtn = null;
        Button exitBtn = null;
        Canvas targetCanvas = null;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root == null)
                continue;

            foreach (Button b in root.GetComponentsInChildren<Button>(true))
            {
                if (b == null || IsInsideSubPanel(b.transform))
                    continue;

                if (targetCanvas == null)
                    targetCanvas = b.GetComponentInParent<Canvas>();

                string n = b.name.ToLowerInvariant();
                if (n.Contains("exit") || n.Contains("quit") || n.Contains("keluar"))
                {
                    exitBtn = b;
                    if (templateBtn == null)
                        templateBtn = b;
                }
                else if (templateBtn == null)
                {
                    templateBtn = b;
                }
            }
        }

        if (templateBtn != null)
        {
            Transform parent = templateBtn.transform.parent;
            GameObject clone = Instantiate(templateBtn.gameObject, parent);
            clone.name = "Btn_Leaderboard";

            // Hapus komponen lama di tombol hasil kloning kecuali RectTransform, Image, Button, Outline/Shadow.
            MonoBehaviour[] comps = clone.GetComponents<MonoBehaviour>();
            for (int i = 0; i < comps.Length; i++)
            {
                MonoBehaviour c = comps[i];
                if (c == null || c is Image || c is Button || c is BaseMeshEffect)
                    continue;

                DestroyImmediate(c);
            }

            // Taruh tepat di atas tombol Keluar/Exit jika berada dalam LayoutGroup.
            if (exitBtn != null && exitBtn.transform.parent == parent)
                clone.transform.SetSiblingIndex(exitBtn.transform.GetSiblingIndex());

            // Jika tidak memakai LayoutGroup (posisi manual), geser sedikit ke bawah tombol template.
            if (parent.GetComponent<LayoutGroup>() == null)
            {
                RectTransform r = (RectTransform)clone.transform;
                r.anchoredPosition += new Vector2(0f, -(r.sizeDelta.y + 18f));
            }

            Button btn = clone.GetComponent<Button>();
            btn.onClick = new Button.ButtonClickedEvent();
            createdLabel = clone.GetComponentInChildren<TMP_Text>(true);
            return btn;
        }

        // Fallback jika scene belum punya tombol sama sekali.
        if (targetCanvas == null)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root == null) continue;
                targetCanvas = root.GetComponentInChildren<Canvas>(true);
                if (targetCanvas != null) break;
            }
        }

        if (targetCanvas == null)
            return null;

        GameObject btnGo = new GameObject("Btn_Leaderboard", typeof(RectTransform), typeof(Image), typeof(Button));
        btnGo.transform.SetParent(targetCanvas.transform, false);
        btnGo.layer = LayerMask.NameToLayer("UI");

        RectTransform rect = (RectTransform)btnGo.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, -140f);
        rect.sizeDelta = new Vector2(340f, 68f);

        ColorUtility.TryParseHtmlString("#8A4A2C", out Color brown);
        ColorUtility.TryParseHtmlString("#C9A15A", out Color gold);
        ColorUtility.TryParseHtmlString("#F3E6C8", out Color parchment);

        Image img = btnGo.GetComponent<Image>();
        img.color = brown;

        Outline outline = btnGo.AddComponent<Outline>();
        outline.effectColor = gold;
        outline.effectDistance = new Vector2(2f, -2f);

        GameObject txtGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtGo.transform.SetParent(btnGo.transform, false);
        txtGo.layer = LayerMask.NameToLayer("UI");

        RectTransform txtRect = (RectTransform)txtGo.transform;
        txtRect.anchorMin = Vector2.zero;
        txtRect.anchorMax = Vector2.one;
        txtRect.offsetMin = new Vector2(8f, 8f);
        txtRect.offsetMax = new Vector2(-8f, -8f);

        TextMeshProUGUI tmp = txtGo.GetComponent<TextMeshProUGUI>();
        tmp.text = "Leaderboard";
        tmp.fontSize = 28f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = parchment;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;

        createdLabel = tmp;
        return btnGo.GetComponent<Button>();
    }

    private static bool IsInsideSubPanel(Transform t)
    {
        Transform cur = t.parent;
        while (cur != null)
        {
            string n = cur.name.ToLowerInvariant();
            if (n.Contains("setting") || n.Contains("confirm") || n.Contains("leaderboard") || n.Contains("credit"))
                return true;
            cur = cur.parent;
        }
        return false;
    }

#if UNITY_EDITOR
    [MenuItem("Valtera/Pasang Tombol Leaderboard (Main Menu)")]
    private static void SetupMainMenuLeaderboardButton()
    {
        Scene activeScene = SceneManager.GetActiveScene();

        Button btn = FindExistingLeaderboardButton(activeScene);
        TMP_Text lbl = btn != null ? btn.GetComponentInChildren<TMP_Text>(true) : null;

        if (btn == null)
        {
            btn = CreateOrCloneMenuButton(activeScene, out lbl);
            if (btn != null)
                Undo.RegisterCreatedObjectUndo(btn.gameObject, "Buat Tombol Leaderboard");
        }

        if (btn == null)
        {
            EditorUtility.DisplayDialog("Valtera",
                "Tidak ditemukan Canvas di scene ini. Buka Scn_MainMenu terlebih dahulu.",
                "OK");
            return;
        }

        MainMenuLeaderboardButton controller = btn.GetComponent<MainMenuLeaderboardButton>();
        if (controller == null)
            controller = Undo.AddComponent<MainMenuLeaderboardButton>(btn.gameObject);

        controller.leaderboardButton = btn;
        controller.buttonLabel = lbl;
        controller.DisableStaticLocalizer();
        controller.RefreshLabel();

        EditorUtility.SetDirty(controller);
        EditorSceneManager.MarkSceneDirty(activeScene);
        Selection.activeGameObject = btn.gameObject;

        EditorUtility.DisplayDialog("Valtera",
            "Tombol 'Btn_Leaderboard' berhasil dipasang di scene ini.\n\n" +
            "• Silakan atur posisinya di Scene View jika diperlukan.\n" +
            "• Tekan Ctrl+S untuk menyimpan scene.",
            "OK");
    }
#endif
}
