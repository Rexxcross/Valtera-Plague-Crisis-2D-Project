using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Toko skill perangkap (Sektor 1 & Sektor 2) dengan dukungan terjemahan penuh ID / EN.
/// Nonaktif otomatis di Sektor 3 karena Sektor 3 langsung menuju layar tamat permainan.
/// </summary>
public class TrapShopUI : MonoBehaviour
{
    public enum CardType { Unlock, Count, Duration }

    [Serializable]
    public class Card
    {
        public CardType type;
        public TMP_Text title, description, status, buttonLabel;
        public Button button;
    }

    [Header("Harga (koin)")]
    public int unlockPrice = 50;
    [Tooltip("Index 0 = level 1/2 (pakai gold kemenangan), Index 1 = level 2/2 (pakai gold bonus).")]
    public int[] countPrices = { 60, 100 };
    [Tooltip("Index 0 = level 1/2 (pakai gold kemenangan), Index 1 = level 2/2 (pakai gold bonus).")]
    public int[] durationPrices = { 80, 120 };

    [Header("Aturan Sektor & Hadiah Koin Kemenangan")]
    [Tooltip("Scene yang memuat kata kunci ini (mis. '3' untuk Scn_Sector3) tidak menampilkan toko.")]
    public string disabledSceneKeyword = "3";
    [Tooltip("Centang jika TIDAK ingin memberi koin otomatis saat sektor selesai.")]
    public bool disableVictoryCoins = false;

    [Header("Ikon Koin (opsional, otomatis dibuat jika kosong)")]
    public Sprite coinSprite;

    [Header("UI (diisi otomatis)")]
    public GameObject panel;
    public Button closeButton;
    public TMP_Text headerText, coinText, closeLabel;
    public Image coinIcon;
    public Card[] cards;

    [HideInInspector] public Button openButton;
    [HideInInspector] public TMP_Text openLabel;

    private ContaminationGaugeManager manager;
    private PlayerTrapPlacer placer;
    private RectTransform coinRowRect;

    private bool victoryOpened;
    private bool openedOnVictory;
    private string lastLangProbe;

    private bool IsOpen => panel != null && panel.activeSelf;
    private bool GameOver => manager != null && manager.IsGameOver;

    private void Awake()
    {
        if (openButton != null)
            openButton.gameObject.SetActive(false);

        Transform legacyOpen = transform.Find("OpenButton");
        if (legacyOpen != null)
            legacyOpen.gameObject.SetActive(false);

        AutoBindReferences();

        // Sektor 3 tidak memiliki Shop UI maupun upgrade.
        if (IsDisabledInCurrentScene())
        {
            if (panel != null)
                panel.SetActive(false);

            enabled = false;
            return;
        }

        EnsureSector2DualCards();
        DisableConflictingLocalizers();

        if (closeButton != null)
            closeButton.onClick.AddListener(Close);

        if (cards != null)
        {
            foreach (Card card in cards)
            {
                if (card == null || card.button == null)
                    continue;

                Card c = card;
                c.button.onClick.AddListener(() => Buy(c));
            }
        }

        EnsureCoinDisplay();
        Refresh();

        if (panel != null)
            panel.SetActive(false);
    }

    private void Start()
    {
        manager = FindAnyObjectByType<ContaminationGaugeManager>();
        placer = FindAnyObjectByType<PlayerTrapPlacer>();
        DisableConflictingLocalizers();
        Refresh();
    }

    private void OnEnable()
    {
        TrapProgress.Changed += Refresh;
        GameSettings.LanguageChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        TrapProgress.Changed -= Refresh;
        GameSettings.LanguageChanged -= Refresh;
    }

    private void Update()
    {
        // Pantau perubahan bahasa langsung meskipun panel dibuka saat Time.timeScale = 0.
        if (IsOpen)
        {
            string currentProbe = GameSettings.Tr("__ID__", "__EN__");
            if (currentProbe != lastLangProbe)
                Refresh();
        }

        if (victoryOpened || GameOver)
            return;

        bool allCleaned = SweepableArea.TotalCount > 0 &&
                          SweepableArea.CleanedCount >= SweepableArea.TotalCount;

        if (allCleaned)
            OpenOnVictory();
    }

    /// <summary>Membuka toko langsung saat sektor dimenangkan dan memberi koin kemenangan standar (non-bonus).</summary>
    public void OpenOnVictory()
    {
        if (victoryOpened || GameOver || IsDisabledInCurrentScene())
            return;

        victoryOpened = true;
        openedOnVictory = true;

        if (!disableVictoryCoins)
        {
            int reward = CalculateBaseVictoryReward();
            if (reward > 0)
                TrapProgress.AddCoins(reward);
        }

        BringCanvasToFront();
        Time.timeScale = 0f;

        if (panel != null)
            panel.SetActive(true);

        DisableConflictingLocalizers();
        Refresh();

        if (EventSystem.current != null && closeButton != null)
            EventSystem.current.SetSelectedGameObject(closeButton.gameObject);
    }

    private int CalculateBaseVictoryReward()
    {
        if (cards == null || cards.Length == 0)
            return 0;

        int total = 0;

        for (int i = 0; i < cards.Length; i++)
        {
            if (cards[i] == null)
                continue;

            CardType type = Effective(cards[i]);

            if (type == CardType.Unlock)
            {
                if (!TrapProgress.Unlocked)
                    total += unlockPrice;
            }
            else if (type == CardType.Count)
            {
                if (TrapProgress.CountLevel == 0 && countPrices.Length > 0)
                    total += countPrices[0];
            }
            else if (type == CardType.Duration)
            {
                if (TrapProgress.DurationLevel == 0 && durationPrices.Length > 0)
                    total += durationPrices[0];
            }
        }

        return total;
    }

    public void Open()
    {
        if (IsOpen || GameOver || IsDisabledInCurrentScene())
            return;

        openedOnVictory = false;
        BringCanvasToFront();
        Time.timeScale = 0f;

        if (panel != null)
            panel.SetActive(true);

        DisableConflictingLocalizers();
        Refresh();

        if (EventSystem.current != null && closeButton != null)
            EventSystem.current.SetSelectedGameObject(closeButton.gameObject);
    }

    public void Close()
    {
        if (!IsOpen)
            return;

        panel.SetActive(false);

        if (!openedOnVictory)
            Time.timeScale = 1f;

        openedOnVictory = false;

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    /// <summary>Sambungkan ke event di Inspector (mis. On Sealed) untuk memberi koin.</summary>
    public void AddCoins(int amount) => TrapProgress.AddCoins(amount);

    [ContextMenu("Tes: Tambah 100 Koin")]
    private void TestCoins() => TrapProgress.AddCoins(100);

    [ContextMenu("Tes: Reset Koin dan Upgrade")]
    private void TestReset() => TrapProgress.ResetAll();

    private bool IsDisabledInCurrentScene()
    {
        if (string.IsNullOrWhiteSpace(disabledSceneKeyword))
            return false;

        string sceneName = gameObject.scene.name;
        return !string.IsNullOrEmpty(sceneName) &&
               sceneName.IndexOf(disabledSceneKeyword.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;
    }

    /// <summary>Melengkapi referensi UI jika ada yang terlepas di Inspector.</summary>
    private void AutoBindReferences()
    {
        if (panel == null)
        {
            Transform p = transform.Find("Panel");
            if (p != null)
                panel = p.gameObject;
        }

        Transform searchRoot = panel != null ? panel.transform : transform;

        if (headerText == null)
            headerText = FindDeepText(searchRoot, "Header");

        if (coinText == null)
            coinText = FindDeepText(searchRoot, "Coins");

        if (coinIcon == null)
        {
            Transform iconT = FindDeep(searchRoot, "CoinIcon");
            if (iconT != null)
                coinIcon = iconT.GetComponent<Image>();
        }

        if (closeButton == null)
        {
            Transform closeT = FindDeep(searchRoot, "CloseButton");
            if (closeT != null)
                closeButton = closeT.GetComponent<Button>();
        }

        if (closeLabel == null && closeButton != null)
            closeLabel = closeButton.GetComponentInChildren<TMP_Text>(true);

        if (cards != null)
        {
            for (int i = 0; i < cards.Length; i++)
            {
                if (cards[i] == null)
                    continue;

                if (cards[i].button != null && cards[i].buttonLabel == null)
                    cards[i].buttonLabel = cards[i].button.GetComponentInChildren<TMP_Text>(true);

                Transform cardRoot = cards[i].button != null ? cards[i].button.transform.parent : null;
                if (cardRoot != null)
                {
                    if (cards[i].title == null) cards[i].title = FindDeepText(cardRoot, "Title");
                    if (cards[i].description == null) cards[i].description = FindDeepText(cardRoot, "Description");
                    if (cards[i].status == null) cards[i].status = FindDeepText(cardRoot, "Status");
                }
            }
        }
    }

    /// <summary>
    /// Menonaktifkan komponen LocalizedText statis di dalam TrapShopCanvas agar tidak menimpa
    /// terjemahan dinamis (harga, level, status) milik TrapShopUI.
    /// </summary>
    private void DisableConflictingLocalizers()
    {
        Transform root = panel != null ? panel.transform : transform;
        MonoBehaviour[] behaviours = root.GetComponentsInChildren<MonoBehaviour>(true);

        for (int i = 0; i < behaviours.Length; i++)
        {
            MonoBehaviour mb = behaviours[i];
            if (mb == null || mb == this)
                continue;

            string typeName = mb.GetType().Name;
            if (typeName.IndexOf("Localiz", StringComparison.OrdinalIgnoreCase) >= 0)
                mb.enabled = false;
        }
    }

    private static Transform FindDeep(Transform root, string childName)
    {
        if (root == null)
            return null;

        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == childName)
                return t;
        }
        return null;
    }

    private static TMP_Text FindDeepText(Transform root, string childName)
    {
        Transform t = FindDeep(root, childName);
        return t != null ? t.GetComponent<TMP_Text>() : null;
    }

    private void EnsureSector2DualCards()
    {
        string sceneName = gameObject.scene.name;
        bool isSector2 = !string.IsNullOrEmpty(sceneName) &&
                         sceneName.IndexOf("2", StringComparison.OrdinalIgnoreCase) >= 0;

        if (!isSector2 || cards == null || cards.Length != 1 || cards[0] == null || cards[0].button == null)
            return;

        RectTransform firstCardRect = cards[0].button.transform.parent as RectTransform;
        if (firstCardRect == null)
            return;

        RectTransform windowRect = firstCardRect.parent as RectTransform;
        if (windowRect == null)
            return;

        windowRect.sizeDelta = new Vector2(Mathf.Max(windowRect.sizeDelta.x, 970f), windowRect.sizeDelta.y);
        firstCardRect.anchoredPosition = new Vector2(-225f, firstCardRect.anchoredPosition.y);

        GameObject secondCardGo = Instantiate(firstCardRect.gameObject, windowRect);
        secondCardGo.name = "Card_Duration";
        RectTransform secondCardRect = (RectTransform)secondCardGo.transform;
        secondCardRect.anchoredPosition = new Vector2(225f, firstCardRect.anchoredPosition.y);

        Card durationCard = new Card { type = CardType.Duration };
        durationCard.title = FindDeepText(secondCardRect, "Title");
        durationCard.description = FindDeepText(secondCardRect, "Description");
        durationCard.status = FindDeepText(secondCardRect, "Status");

        Transform btnT = secondCardRect.Find("BuyButton");
        if (btnT != null)
        {
            durationCard.button = btnT.GetComponent<Button>();
            durationCard.buttonLabel = btnT.GetComponentInChildren<TMP_Text>(true);
        }

        cards = new[] { cards[0], durationCard };
    }

    private void BringCanvasToFront()
    {
        Canvas myCanvas = GetComponentInParent<Canvas>();
        if (myCanvas == null)
            return;

        int highestOrder = myCanvas.sortingOrder;
        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsInactive.Include))
        {
            if (c != null && c != myCanvas && c.sortingOrder > highestOrder)
                highestOrder = c.sortingOrder;
        }

        myCanvas.sortingOrder = Mathf.Max(myCanvas.sortingOrder, highestOrder + 10);
    }

    private void EnsureCoinDisplay()
    {
        if (coinText == null)
            return;

        if (coinIcon == null)
        {
            RectTransform textRect = coinText.rectTransform;
            Transform parent = textRect.parent;

            GameObject rowGo = new GameObject("CoinRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rowGo.transform.SetParent(parent, false);

            coinRowRect = (RectTransform)rowGo.transform;
            coinRowRect.anchorMin = textRect.anchorMin;
            coinRowRect.anchorMax = textRect.anchorMax;
            coinRowRect.pivot = textRect.pivot;
            coinRowRect.anchoredPosition = textRect.anchoredPosition;
            coinRowRect.sizeDelta = new Vector2(600f, 52f);

            HorizontalLayoutGroup layout = rowGo.GetComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 12f;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            textRect.SetParent(coinRowRect, false);

            GameObject iconGo = new GameObject("CoinIcon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(coinRowRect, false);
            ((RectTransform)iconGo.transform).sizeDelta = new Vector2(38f, 38f);
            coinIcon = iconGo.GetComponent<Image>();
        }
        else
        {
            coinRowRect = coinIcon.transform.parent as RectTransform;
        }

        coinText.alignment = TextAlignmentOptions.Right;

        ContentSizeFitter fitter = coinText.GetComponent<ContentSizeFitter>();
        if (fitter == null)
            fitter = coinText.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        if (coinIcon != null)
        {
            if (coinSprite != null)
                coinIcon.sprite = coinSprite;
            else if (coinIcon.sprite == null)
                coinIcon.sprite = CreateDefaultCoinSprite();

            coinIcon.preserveAspect = true;
            coinIcon.raycastTarget = false;

            if (coinRowRect != null &&
                coinText.transform.parent == coinRowRect &&
                coinIcon.transform.parent == coinRowRect)
            {
                coinText.rectTransform.SetAsFirstSibling();
                coinIcon.rectTransform.SetAsLastSibling();
            }
        }
    }

    public static Sprite CreateDefaultCoinSprite()
    {
        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;

        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float outerRadius = size * 0.46f;
        float rimRadius = size * 0.37f;

        Color rimColor = new Color(0.80f, 0.53f, 0.06f, 1f);
        Color faceColor = new Color(1.00f, 0.82f, 0.18f, 1f);
        Color innerHighlight = new Color(1.00f, 0.92f, 0.48f, 1f);
        Color emblemColor = new Color(0.84f, 0.56f, 0.08f, 1f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), center);
                if (dist > outerRadius)
                {
                    tex.SetPixel(x, y, Color.clear);
                    continue;
                }

                float alpha = Mathf.Clamp01((outerRadius - dist) * 1.5f);
                Color c;

                if (dist > rimRadius)
                {
                    c = rimColor;
                }
                else
                {
                    c = faceColor;

                    if (Mathf.Abs(dist - (rimRadius - 3.5f)) < 1.2f)
                        c = innerHighlight;

                    float dx = Mathf.Abs(x - center.x);
                    float dy = Mathf.Abs(y - center.y);
                    if (dx <= 2.5f && dy <= rimRadius * 0.48f)
                        c = emblemColor;
                }

                c.a = alpha;
                tex.SetPixel(x, y, c);
            }
        }

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private CardType Effective(Card card)
    {
        if (cards != null && cards.Length == 1 && card.type == CardType.Count && !TrapProgress.Unlocked)
            return CardType.Unlock;

        return card.type;
    }

    private int PriceOf(CardType type)
    {
        if (type == CardType.Unlock)
            return TrapProgress.Unlocked ? -1 : unlockPrice;

        int[] prices = type == CardType.Count ? countPrices : durationPrices;
        int level = type == CardType.Count ? TrapProgress.CountLevel : TrapProgress.DurationLevel;

        return level < prices.Length ? prices[level] : -1;
    }

    private void Buy(Card card)
    {
        CardType type = Effective(card);
        int price = PriceOf(type);

        if (price < 0)
            return;

        if (type == CardType.Unlock) TrapProgress.TryUnlock(price);
        else if (type == CardType.Count) TrapProgress.TryUpgradeCount(price);
        else TrapProgress.TryUpgradeDuration(price);
    }

    private void Refresh()
    {
        lastLangProbe = GameSettings.Tr("__ID__", "__EN__");

        if (headerText != null)
            headerText.text = GameSettings.Tr("TOKO SKILL", "SKILL SHOP");

        if (coinText != null)
            coinText.text = TrapProgress.Coins.ToString();

        if (coinRowRect != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(coinRowRect);

        if (closeLabel != null)
            closeLabel.text = GameSettings.Tr("Tutup", "Close");

        if (cards != null)
        {
            foreach (Card card in cards)
            {
                if (card != null)
                    RefreshCard(card);
            }
        }
    }

    private void RefreshCard(Card card)
    {
        CardType type = Effective(card);
        int price = PriceOf(type);

        if (type == CardType.Unlock)
        {
            if (card.title != null)
                card.title.text = GameSettings.Tr("Perangkap Tikus", "Rat Trap");

            if (card.description != null)
                card.description.text = GameSettings.Tr(
                    "Letakkan perangkap untuk menangkap tikus.",
                    "Place traps to catch rats.");

            if (card.status != null)
                card.status.text = TrapProgress.Unlocked
                    ? GameSettings.Tr("Sudah dimiliki", "Owned")
                    : GameSettings.Tr("Skill baru", "New skill");
        }
        else if (type == CardType.Count)
        {
            if (card.title != null)
                card.title.text = GameSettings.Tr("Tambah Perangkap", "More Traps");

            if (card.description != null)
                card.description.text = GameSettings.Tr(
                    "Kapasitas perangkap +1.",
                    "Trap capacity +1.");

            if (card.status != null)
                card.status.text = "Level " + TrapProgress.CountLevel + "/" + countPrices.Length;
        }
        else
        {
            float bonus = placer != null ? placer.ExtraLifetimePerLevel : 10f;

            if (card.title != null)
                card.title.text = GameSettings.Tr("Perangkap Tahan Lama", "Longer Traps");

            if (card.description != null)
                card.description.text = GameSettings.Tr(
                    "Perangkap bertahan " + bonus + " detik lebih lama.",
                    "Traps last " + bonus + " seconds longer.");

            if (card.status != null)
                card.status.text = "Level " + TrapProgress.DurationLevel + "/" + durationPrices.Length;
        }

        if (card.button != null)
            card.button.interactable = price >= 0 && TrapProgress.Coins >= price;

        if (card.buttonLabel != null)
        {
            if (price >= 0)
                card.buttonLabel.text = GameSettings.Tr("Beli - ", "Buy - ") + price + GameSettings.Tr(" koin", " coins");
            else if (type == CardType.Unlock)
                card.buttonLabel.text = GameSettings.Tr("Dimiliki", "Owned");
            else
                card.buttonLabel.text = GameSettings.Tr("Maksimal", "Maxed");
        }
    }
}
