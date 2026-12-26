using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>Letakkan di Assets/Editor. Buka scene sektornya, lalu pilih menu yang sesuai.</summary>
public static class TrapShopBuilder
{
    private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
    private static readonly Vector2 Top = new Vector2(0.5f, 1f);
    private static readonly Vector2 Bottom = new Vector2(0.5f, 0f);
    private static readonly Color Orange = new Color(1f, 0.62f, 0.15f, 1f);

    [MenuItem("Valtera/Toko Perangkap/Sektor 1 (beli skill)")]
    private static void Sector1() => Build(TrapShopUI.CardType.Unlock);

    [MenuItem("Valtera/Toko Perangkap/Sektor 2 (upgrade jumlah)")]
    private static void Sector2() => Build(TrapShopUI.CardType.Count);

    [MenuItem("Valtera/Toko Perangkap/Sektor 3 (jumlah dan durasi)")]
    private static void Sector3() => Build(TrapShopUI.CardType.Count, TrapShopUI.CardType.Duration);

    private static void Build(params TrapShopUI.CardType[] types)
    {
        TrapShopUI old = Object.FindAnyObjectByType<TrapShopUI>(FindObjectsInactive.Include);

        if (old != null)
        {
            if (!EditorUtility.DisplayDialog("Toko Perangkap",
                "Toko di scene ini akan diganti. Harga yang diubah di Inspector kembali ke bawaan.",
                "Ganti", "Batal"))
                return;

            Undo.DestroyObjectImmediate(old.gameObject);
        }

        GameObject root = new GameObject("TrapShopCanvas",
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(root, "Bangun Toko Perangkap");

        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        TrapShopUI shop = root.AddComponent<TrapShopUI>();

        // Panel gelap selayar, sekaligus menahan klik ke UI di belakangnya.
        RectTransform panel = MakeImage("Panel", root.transform, new Color(0f, 0f, 0f, 0.7f));
        panel.anchorMin = Vector2.zero;
        panel.anchorMax = Vector2.one;
        panel.offsetMin = panel.offsetMax = Vector2.zero;
        shop.panel = panel.gameObject;

        float width = Mathf.Max(700f, types.Length * 450f + 70f);
        RectTransform window = MakeImage("Window", panel, new Color(0.12f, 0.11f, 0.1f, 1f));
        Place(window, Center, Vector2.zero, new Vector2(width, 760f));

        shop.headerText = MakeText("Header", window, Top, new Vector2(0f, -30f),
            new Vector2(600f, 70f), 52f, Orange);

        // Baris koin: angka koin di sebelah kiri, ikon koin di sebelah kanannya.
        GameObject coinRow = new GameObject("CoinRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        coinRow.transform.SetParent(window, false);
        RectTransform coinRowRect = (RectTransform)coinRow.transform;
        Place(coinRowRect, Top, new Vector2(0f, -105f), new Vector2(600f, 52f));

        HorizontalLayoutGroup coinLayout = coinRow.GetComponent<HorizontalLayoutGroup>();
        coinLayout.childAlignment = TextAnchor.MiddleCenter;
        coinLayout.spacing = 12f;
        coinLayout.childControlWidth = false;
        coinLayout.childControlHeight = false;
        coinLayout.childForceExpandWidth = false;
        coinLayout.childForceExpandHeight = false;

        shop.coinText = MakeText("Coins", coinRowRect, Center, Vector2.zero,
            new Vector2(200f, 50f), 36f, Color.white);
        shop.coinText.alignment = TextAlignmentOptions.Right;
        shop.coinText.fontStyle = FontStyles.Bold;
        shop.coinText.text = "0";
        ContentSizeFitter fitter = shop.coinText.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        GameObject iconGo = new GameObject("CoinIcon", typeof(RectTransform), typeof(Image));
        iconGo.transform.SetParent(coinRowRect, false);
        ((RectTransform)iconGo.transform).sizeDelta = new Vector2(40f, 40f);
        shop.coinIcon = iconGo.GetComponent<Image>();
        shop.coinIcon.sprite = TrapShopUI.CreateDefaultCoinSprite();
        shop.coinIcon.preserveAspect = true;
        shop.coinIcon.raycastTarget = false;

        shop.cards = new TrapShopUI.Card[types.Length];

        for (int i = 0; i < types.Length; i++)
        {
            float x = (i - (types.Length - 1) * 0.5f) * 450f;
            shop.cards[i] = MakeCard(window, types[i], x);
        }

        shop.closeButton = MakeButton("CloseButton", window, Bottom,
            new Vector2(0f, 30f), new Vector2(260f, 70f), out shop.closeLabel);

        panel.gameObject.SetActive(false);

        if (Object.FindAnyObjectByType<EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem",
                typeof(EventSystem), typeof(InputSystemUIInputModule));
            Undo.RegisterCreatedObjectUndo(es, "Buat EventSystem");
        }

        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
    }

    private static TrapShopUI.Card MakeCard(Transform parent, TrapShopUI.CardType type, float x)
    {
        RectTransform card = MakeImage("Card_" + type, parent, new Color(0.22f, 0.2f, 0.17f, 1f));
        Place(card, Center, new Vector2(x, -20f), new Vector2(420f, 440f));

        TrapShopUI.Card result = new TrapShopUI.Card { type = type };

        result.title = MakeText("Title", card, Top, new Vector2(0f, -30f),
            new Vector2(380f, 90f), 36f, Orange);
        result.description = MakeText("Description", card, Top, new Vector2(0f, -140f),
            new Vector2(360f, 130f), 28f, Color.white);
        result.status = MakeText("Status", card, Bottom, new Vector2(0f, 125f),
            new Vector2(360f, 45f), 28f, new Color(0.75f, 0.75f, 0.75f, 1f));
        result.button = MakeButton("BuyButton", card, Bottom, new Vector2(0f, 30f),
            new Vector2(360f, 80f), out result.buttonLabel);

        return result;
    }

    private static RectTransform MakeImage(string name, Transform parent, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = color;
        return (RectTransform)go.transform;
    }

    private static TMP_Text MakeText(string name, Transform parent, Vector2 anchor,
        Vector2 position, Vector2 size, float fontSize, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        Place((RectTransform)go.transform, anchor, position, size);

        TMP_Text text = go.GetComponent<TMP_Text>();
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        text.text = name;
        return text;
    }

    private static Button MakeButton(string name, Transform parent, Vector2 anchor,
        Vector2 position, Vector2 size, out TMP_Text label)
    {
        RectTransform rect = MakeImage(name, parent, Orange);
        Place(rect, anchor, position, size);

        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = rect.GetComponent<Image>();

        label = MakeText("Label", rect, Center, Vector2.zero, size, 30f, Color.black);

        return button;
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
