using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Toko skill perangkap. Muncul otomatis saat sektor berhasil dimenangkan.</summary>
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
    [Tooltip("Satu angka per level upgrade.")]
    public int[] countPrices = { 60, 100 };
    public int[] durationPrices = { 80, 120 };

    [Header("Hadiah Koin Otomatis Saat Menang")]
    [Tooltip("Centang jika TIDAK ingin memberi koin otomatis saat sektor selesai.")]
    public bool disableVictoryCoins = false;
    [Tooltip("Centang jika hanya memberi koin sebesar harga kartu termurah (bukan total semua kartu).")]
    public bool onlyLowestCardPrice = false;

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

    private bool IsOpen => panel != null && panel.activeSelf;
    private bool GameOver => manager != null && manager.IsGameOver;

    private void Awake()
    {
        if (openButton != null)
            openButton.gameObject.SetActive(false);

        Transform legacyOpen = transform.Find("OpenButton");
        if (legacyOpen != null)
            legacyOpen.gameObject.SetActive(false);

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

        if (panel != null)
            panel.SetActive(false);
    }

    private void Start()
    {
        manager = FindAnyObjectByType<ContaminationGaugeManager>();
        placer = FindAnyObjectByType<PlayerTrapPlacer>();
        Refresh();
    }

    private void OnEnable()
    {
        TrapProgress.Changed += Refresh;
        GameSettings.LanguageChanged += Refresh;
    }

    private void OnDisable()
    {
        TrapProgress.Changed -= Refresh;
        GameSettings.LanguageChanged -= Refresh;
    }

    private void Update()
    {
        if (victoryOpened || GameOver)
            return;

        bool allCleaned = SweepableArea.TotalCount > 0 &&
                          SweepableArea.CleanedCount >= SweepableArea.TotalCount;

        if (allCleaned)
            OpenOnVictory();
    }

    /// <summary>Membuka toko langsung saat sektor dimenangkan dan memberi koin sesuai harga beli.</summary>
    public void OpenOnVictory()
    {
        if (victoryOpened || GameOver)
            return;

        victoryOpened = true;
        openedOnVictory = true;

        if (!disableVictoryCoins)
        {
            int reward = CalculateVictoryReward();
            if (reward > 0)
                TrapProgress.AddCoins(reward);
        }

        BringCanvasToFront();
        Time.timeScale = 0f;

        if (panel != null)
            panel.SetActive(true);

        Refresh();

        if (EventSystem.current != null && closeButton != null)
            EventSystem.current.SetSelectedGameObject(closeButton.gameObject);
    }

    private int CalculateVictoryReward()
    {
        if (cards == null || cards.Length == 0)
            return 0;

        int total = 0;
        int lowest = int.MaxValue;

        for (int i = 0; i < cards.Length; i++)
        {
            if (cards[i] == null)
                continue;

            CardType type = Effective(cards[i]);
            int price = PriceOf(type);

            if (price <= 0)
                continue;

            total += price;
            if (price < lowest)
                lowest = price;
        }

        if (total <= 0)
            return 0;

        return onlyLowestCardPrice ? lowest : total;
    }

    public void Open()
    {
        if (IsOpen || GameOver)
            return;

        openedOnVictory = false;
        BringCanvasToFront();
        Time.timeScale = 0f;

        if (panel != null)
            panel.SetActive(true);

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

            // Angka koin di sebelah kiri.
            textRect.SetParent(coinRowRect, false);

            // Ikon koin di sebelah kanan angka.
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

            // Pastikan angka di kiri dan ikon koin di sebelah kanannya.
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

    private static CardType Effective(Card card)
    {
        return card.type == CardType.Count && !TrapProgress.Unlocked ? CardType.Unlock : card.type;
    }

    private int PriceOf(CardType type)
    {
        if (type == CardType.Unlock)
            return TrapProgress.Unlocked ? -1 : unlockPrice;

        if (!TrapProgress.Unlocked)
            return -1;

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
            card.title.text = GameSettings.Tr("Perangkap Tikus", "Rat Trap");
            card.description.text = GameSettings.Tr(
                "Letakkan perangkap untuk menangkap tikus.",
                "Place traps to catch rats.");
            card.status.text = TrapProgress.Unlocked
                ? GameSettings.Tr("Sudah dimiliki", "Owned")
                : GameSettings.Tr("Skill baru", "New skill");
        }
        else if (type == CardType.Count)
        {
            card.title.text = GameSettings.Tr("Tambah Perangkap", "More Traps");
            card.description.text = GameSettings.Tr(
                "Kapasitas perangkap +1.", "Trap capacity +1.");
            card.status.text = "Level " + TrapProgress.CountLevel + "/" + countPrices.Length;
        }
        else
        {
            float bonus = placer != null ? placer.ExtraLifetimePerLevel : 10f;
            card.title.text = GameSettings.Tr("Perangkap Tahan Lama", "Longer Traps");
            card.description.text = GameSettings.Tr(
                "Perangkap bertahan " + bonus + " detik lebih lama.",
                "Traps last " + bonus + " seconds longer.");
            card.status.text = "Level " + TrapProgress.DurationLevel + "/" + durationPrices.Length;
        }

        card.button.interactable = price >= 0 && TrapProgress.Coins >= price;

        if (price >= 0)
            card.buttonLabel.text = GameSettings.Tr("Beli - ", "Buy - ") + price + GameSettings.Tr(" koin", " coins");
        else if (type == CardType.Unlock)
            card.buttonLabel.text = GameSettings.Tr("Dimiliki", "Owned");
        else if (!TrapProgress.Unlocked)
            card.buttonLabel.text = GameSettings.Tr("Beli skill dulu", "Buy the skill first");
        else
            card.buttonLabel.text = GameSettings.Tr("Maksimal", "Maxed");
    }
}
