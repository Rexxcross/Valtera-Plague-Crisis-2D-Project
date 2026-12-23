using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Toko skill perangkap. UI-nya dibuat lewat menu Valtera > Toko Perangkap.</summary>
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

    [Header("Kontrol (gamepad: tombol Select)")]
    public Key toggleKey = Key.B;

    [Header("UI (diisi otomatis)")]
    public GameObject panel;
    public Button openButton, closeButton;
    public TMP_Text openLabel, headerText, coinText, closeLabel;
    public Card[] cards;

    private ContaminationGaugeManager manager;
    private PlayerTrapPlacer placer;

    private bool IsOpen => panel.activeSelf;
    private bool GameOver => manager != null && manager.IsGameOver;

    private void Awake()
    {
        openButton.onClick.AddListener(Open);
        closeButton.onClick.AddListener(Close);

        foreach (Card card in cards)
        {
            Card c = card;
            c.button.onClick.AddListener(() => Buy(c));
        }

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
        // Tombol TOKO disembunyikan saat intro, jeda, atau game over.
        openButton.gameObject.SetActive(!IsOpen && Time.timeScale > 0.0001f && !GameOver);

        bool pressed =
            (Keyboard.current != null && Keyboard.current[toggleKey].wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.selectButton.wasPressedThisFrame);

        if (!pressed)
            return;

        if (IsOpen) Close();
        else Open();
    }

    public void Open()
    {
        if (IsOpen || Time.timeScale <= 0.0001f || GameOver)
            return;

        Time.timeScale = 0f;
        panel.SetActive(true);
        Refresh();

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(closeButton.gameObject);
    }

    public void Close()
    {
        if (!IsOpen)
            return;

        panel.SetActive(false);
        Time.timeScale = 1f;

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    /// <summary>Sambungkan ke event di Inspector (mis. On Sealed) untuk memberi koin.</summary>
    public void AddCoins(int amount) => TrapProgress.AddCoins(amount);

    [ContextMenu("Tes: Tambah 100 Koin")]
    private void TestCoins() => TrapProgress.AddCoins(100);

    [ContextMenu("Tes: Reset Koin dan Upgrade")]
    private void TestReset() => TrapProgress.ResetAll();

    // Kartu upgrade jumlah berubah jadi kartu beli skill jika skill belum dimiliki,
    // supaya pemain yang melewatkan pembelian di Sektor 1 tidak buntu.
    private static CardType Effective(Card card)
    {
        return card.type == CardType.Count && !TrapProgress.Unlocked ? CardType.Unlock : card.type;
    }

    // -1 berarti tidak bisa dibeli (sudah dimiliki, maksimal, atau terkunci).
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
        openLabel.text = "[" + toggleKey + "] " + GameSettings.Tr("TOKO", "SHOP");
        headerText.text = GameSettings.Tr("TOKO SKILL", "SKILL SHOP");
        coinText.text = GameSettings.Tr("Koin: ", "Coins: ") + TrapProgress.Coins;
        closeLabel.text = GameSettings.Tr("Tutup", "Close");

        foreach (Card card in cards)
            RefreshCard(card);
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
