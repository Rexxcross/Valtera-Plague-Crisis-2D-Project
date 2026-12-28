using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Koin bonus eksplorasi untuk Sektor 2.
/// Tempatkan di titik-titik tersembunyi pada scene Scn_Sector2.
/// </summary>
[RequireComponent(typeof(CircleCollider2D))]
public class BonusCoin : MonoBehaviour
{
    private static readonly List<BonusCoin> ActiveCoins = new List<BonusCoin>();
    private static BonusCoinHud hudInstance;
    private static AudioClip fallbackChimeClip;

    [Header("Nilai & Aturan")]
    [Tooltip("Jumlah koin yang didapat saat diambil.")]
    [SerializeField, Min(1)] private int coinValue = 10;

    [Tooltip("Kosongkan agar aktif di scene mana pun koin ditaruh, atau isi 'Scn_Sector2' agar khusus Sektor 2.")]
    [SerializeField] private string requiredSceneName = "Scn_Sector2";

    [Tooltip("Jika aktif, koin yang sudah diambil tidak muncul lagi saat sektor dimuat ulang (reset lewat TrapProgress.ResetAll).")]
    [SerializeField] private bool collectOnlyOnce = true;

    [Tooltip("ID unik koin untuk penyimpanan. Kosongkan untuk memakai koordinat posisi otomatis.")]
    [SerializeField] private string customSaveId = "";

    [Header("Visual & Animasi")]
    [Tooltip("Opsional. Kosongkan untuk memakai gambar koin emas bawaan toko.")]
    [SerializeField] private Sprite coinSprite;
    [SerializeField, Min(0.1f)] private float visualScale = 0.75f;
    [SerializeField, Min(0f)] private float bobHeight = 0.08f;
    [SerializeField, Min(0f)] private float bobSpeed = 3.2f;
    [SerializeField] private bool showGroundShadow = true;

    [Header("Jarak Ambil & Magnet")]
    [SerializeField, Min(0.1f)] private float pickupRadius = 0.45f;
    [Tooltip("Jarak mulai koin tertarik pelan ke arah Player (0 = matikan magnet).")]
    [SerializeField, Min(0f)] private float magnetRadius = 1.6f;
    [SerializeField, Min(1f)] private float magnetSpeed = 7.5f;

    [Header("Urutan Tampil (agar di atas lantai)")]
    [SerializeField] private bool matchPlayerSortingLayer = true;
    [SerializeField] private string sortingLayerName = "Default";
    [SerializeField] private int sortingOrder = 16;

    [Header("Audio (opsional, otomatis bunyi chime jika kosong)")]
    [SerializeField] private AudioClip pickupClip;
    [SerializeField, Range(0f, 1f)] private float pickupVolume = 0.85f;

    private SpriteRenderer spriteRenderer;
    private SpriteRenderer shadowRenderer;
    private CircleCollider2D triggerCollider;
    private Transform playerTransform;
    private ContaminationGaugeManager gaugeManager;

    private Vector3 basePosition;
    private float bobPhase;
    private bool collected;

    public static int TotalInScene => ActiveCoins.Count;

    public static int CollectedInScene
    {
        get
        {
            int count = 0;
            for (int i = 0; i < ActiveCoins.Count; i++)
            {
                if (ActiveCoins[i] != null && ActiveCoins[i].collected)
                    count++;
            }
            return count;
        }
    }

    private void Awake()
    {
        if (!string.IsNullOrWhiteSpace(requiredSceneName) &&
            !string.Equals(gameObject.scene.name, requiredSceneName.Trim(), System.StringComparison.OrdinalIgnoreCase))
        {
            gameObject.SetActive(false);
            return;
        }

        triggerCollider = GetComponent<CircleCollider2D>();
        triggerCollider.isTrigger = true;
        triggerCollider.radius = pickupRadius;

        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null)
            spriteRenderer = gameObject.AddComponent<SpriteRenderer>();

        if (coinSprite != null)
            spriteRenderer.sprite = coinSprite;
        else if (spriteRenderer.sprite == null)
            spriteRenderer.sprite = TrapShopUI.CreateDefaultCoinSprite();

        transform.localScale = Vector3.one * visualScale;
        basePosition = transform.position;
        bobPhase = (basePosition.x * 1.7f + basePosition.y * 2.3f);

        if (showGroundShadow)
            CreateShadow();
    }

    private void OnEnable()
    {
        if (!ActiveCoins.Contains(this))
            ActiveCoins.Add(this);

        EnsureHud();
    }

    private void OnDisable()
    {
        ActiveCoins.Remove(this);
    }

    private void Start()
    {
        gaugeManager = FindAnyObjectByType<ContaminationGaugeManager>();

        PlayerMovement player = FindAnyObjectByType<PlayerMovement>();
        if (player != null)
        {
            playerTransform = player.transform;

            if (matchPlayerSortingLayer)
            {
                SpriteRenderer playerSr = player.GetComponentInChildren<SpriteRenderer>();
                if (playerSr != null)
                {
                    sortingLayerName = playerSr.sortingLayerName;
                    sortingOrder = Mathf.Max(sortingOrder, playerSr.sortingOrder);
                }
            }
        }

        ApplySorting();

        if (collectOnlyOnce && IsAlreadyCollected())
        {
            collected = true;
            SetVisualVisible(false);
            triggerCollider.enabled = false;
            RefreshHud();
        }
    }

    private void Update()
    {
        if (collected || Time.timeScale <= 0.0001f)
            return;

        if (gaugeManager != null && gaugeManager.IsGameOver)
            return;

        // Tarikan magnet jika Player berada dekat koin.
        if (magnetRadius > pickupRadius && playerTransform != null)
        {
            float dist = Vector2.Distance(transform.position, playerTransform.position);
            if (dist <= magnetRadius)
            {
                basePosition = Vector3.MoveTowards(
                    basePosition,
                    playerTransform.position,
                    magnetSpeed * Time.deltaTime);

                if (dist <= pickupRadius)
                {
                    Collect();
                    return;
                }
            }
        }

        float offsetY = Mathf.Sin(Time.time * bobSpeed + bobPhase) * bobHeight;
        transform.position = basePosition + new Vector3(0f, offsetY, 0f);

        if (shadowRenderer != null)
        {
            shadowRenderer.transform.position = basePosition + new Vector3(0f, -0.26f * visualScale, 0f);
            float scaleFactor = 1f - (offsetY / Mathf.Max(0.01f, bobHeight)) * 0.12f;
            shadowRenderer.transform.localScale = new Vector3(0.75f * scaleFactor, 0.28f * scaleFactor, 1f);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (collected)
            return;

        if (!IsPlayerCollider(other))
            return;

        Collect();
    }

    private static bool IsPlayerCollider(Collider2D other)
    {
        if (other == null)
            return false;

        return other.CompareTag("Player") ||
               other.GetComponentInParent<PlayerMovement>() != null ||
               other.GetComponentInParent<PlayerSweep>() != null;
    }

    private void Collect()
    {
        if (collected)
            return;

        collected = true;
        triggerCollider.enabled = false;

        if (collectOnlyOnce)
            MarkCollected();

        TrapProgress.AddCoins(coinValue);

        if (gaugeManager != null)
            gaugeManager.RegisterActivity();

        PlayPickupSound();
        SpawnFloatingPopup(transform.position + new Vector3(0f, 0.35f, 0f), "+" + coinValue);
        RefreshHud();

        StartCoroutine(CollectBurstRoutine());
    }

    private IEnumerator CollectBurstRoutine()
    {
        if (shadowRenderer != null)
            shadowRenderer.enabled = false;

        Vector3 startPos = transform.position;
        Vector3 startScale = transform.localScale;
        Color startColor = spriteRenderer.color;

        const float duration = 0.22f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            transform.position = startPos + new Vector3(0f, 0.45f * t, 0f);
            transform.localScale = startScale * (1f + 0.45f * t);

            Color c = startColor;
            c.a = 1f - t;
            spriteRenderer.color = c;

            yield return null;
        }

        SetVisualVisible(false);
    }

    private void SetVisualVisible(bool visible)
    {
        if (spriteRenderer != null)
            spriteRenderer.enabled = visible;

        if (shadowRenderer != null)
            shadowRenderer.enabled = visible;
    }

    private void CreateShadow()
    {
        GameObject shadowGo = new GameObject("Shadow");
        shadowGo.transform.SetParent(transform, false);
        shadowGo.transform.localPosition = new Vector3(0f, -0.26f, 0f);
        shadowGo.transform.localScale = new Vector3(0.75f, 0.28f, 1f);

        shadowRenderer = shadowGo.AddComponent<SpriteRenderer>();
        shadowRenderer.sprite = RuntimeUtil.Circle();
        shadowRenderer.color = new Color(0f, 0f, 0f, 0.32f);
    }

    private void ApplySorting()
    {
        if (spriteRenderer != null)
        {
            spriteRenderer.sortingLayerName = sortingLayerName;
            spriteRenderer.sortingOrder = sortingOrder;
        }

        if (shadowRenderer != null)
        {
            shadowRenderer.sortingLayerName = sortingLayerName;
            shadowRenderer.sortingOrder = sortingOrder - 1;
        }
    }

    // =====================================
    // PENYIMPANAN STATUS PER KOIN
    // =====================================

    private string GetSaveKey()
    {
        string id = string.IsNullOrWhiteSpace(customSaveId)
            ? Mathf.RoundToInt(basePosition.x * 10f) + "_" + Mathf.RoundToInt(basePosition.y * 10f)
            : customSaveId.Trim();

        return "Valtera.BonusCoin." + gameObject.scene.name + "." + id;
    }

    private bool IsAlreadyCollected()
    {
        // Jika progres toko baru di-reset (koin 0 & skill belum terbuka), bersihkan juga status koin bonus.
        if (TrapProgress.Coins == 0 && !TrapProgress.Unlocked &&
            TrapProgress.CountLevel == 0 && TrapProgress.DurationLevel == 0)
        {
            PlayerPrefs.DeleteKey(GetSaveKey());
            return false;
        }

        return PlayerPrefs.GetInt(GetSaveKey(), 0) == 1;
    }

    private void MarkCollected()
    {
        PlayerPrefs.SetInt(GetSaveKey(), 1);
        PlayerPrefs.Save();
    }

    [ContextMenu("Tes: Reset Status Koin Ini")]
    private void ResetThisCoinStatus()
    {
        PlayerPrefs.DeleteKey(GetSaveKey());
        PlayerPrefs.Save();
        Debug.Log("[BonusCoin] Status koin '" + name + "' direset.", this);
    }

    // =====================================
    // EFEK POPUP & SUARA
    // =====================================

    private void SpawnFloatingPopup(Vector3 worldPos, string text)
    {
        GameObject popupGo = new GameObject("CoinPopup");
        popupGo.transform.position = worldPos;

        TextMeshPro tmp = popupGo.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.fontSize = 4.2f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(1f, 0.88f, 0.25f, 1f);

        MeshRenderer mr = popupGo.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.sortingLayerName = sortingLayerName;
            mr.sortingOrder = sortingOrder + 10;
        }

        popupGo.AddComponent<CoinPopupMover>();
    }

    private void PlayPickupSound()
    {
        AudioClip clip = pickupClip != null ? pickupClip : GetFallbackChime();
        if (clip != null)
            RuntimeUtil.PlayFlat(clip, pickupVolume);
    }

    private static AudioClip GetFallbackChime()
    {
        if (fallbackChimeClip != null)
            return fallbackChimeClip;

        const int sampleRate = 44100;
        const float duration = 0.22f;
        int samples = Mathf.CeilToInt(sampleRate * duration);
        float[] data = new float[samples];

        // Nada dua tingkat lembut: B5 (987.77 Hz) -> E6 (1318.51 Hz).
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sampleRate;
            float freq = t < 0.08f ? 987.77f : 1318.51f;
            float env = Mathf.Exp(-t * 14f);
            data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.45f;
        }

        fallbackChimeClip = AudioClip.Create("BonusCoinChime", samples, 1, sampleRate, false);
        fallbackChimeClip.SetData(data, 0);
        return fallbackChimeClip;
    }

    // =====================================
    // HUD PENGHITUNG KOIN BONUS DI SEKTOR
    // =====================================

    private static void EnsureHud()
    {
        if (hudInstance != null)
            return;

        GameObject hudGo = new GameObject("BonusCoinHudCanvas",
            typeof(Canvas), typeof(CanvasScaler));
        Canvas canvas = hudGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 25;

        CanvasScaler scaler = hudGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        hudInstance = hudGo.AddComponent<BonusCoinHud>();
    }

    private static void RefreshHud()
    {
        if (hudInstance != null)
            hudInstance.Refresh();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.85f, 0.15f, 0.9f);
        Gizmos.DrawWireSphere(transform.position, pickupRadius);

        if (magnetRadius > pickupRadius)
        {
            Gizmos.color = new Color(1f, 0.85f, 0.15f, 0.3f);
            Gizmos.DrawWireSphere(transform.position, magnetRadius);
        }
    }

    private class CoinPopupMover : MonoBehaviour
    {
        private TextMeshPro tmp;
        private float elapsed;

        private void Awake() => tmp = GetComponent<TextMeshPro>();

        private void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / 0.65f);

            transform.position += new Vector3(0f, 1.1f * Time.deltaTime, 0f);

            if (tmp != null)
            {
                Color c = tmp.color;
                c.a = 1f - t;
                tmp.color = c;
            }

            if (t >= 1f)
                Destroy(gameObject);
        }
    }

    private class BonusCoinHud : MonoBehaviour
    {
        private GameObject badgeRoot;
        private TMP_Text label;
        private ContaminationGaugeManager manager;

        private void Awake()
        {
            GameObject badge = new GameObject("CoinBadge", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
            badge.transform.SetParent(transform, false);
            badgeRoot = badge;

            RectTransform rect = (RectTransform)badge.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(36f, -155f);
            rect.sizeDelta = new Vector2(310f, 48f);

            Image bg = badge.GetComponent<Image>();
            bg.color = new Color(0.08f, 0.08f, 0.08f, 0.65f);
            bg.raycastTarget = false;

            HorizontalLayoutGroup layout = badge.GetComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(14, 14, 6, 6);
            layout.spacing = 10f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = false;
            layout.childControlHeight = false;

            GameObject iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(rect, false);
            ((RectTransform)iconGo.transform).sizeDelta = new Vector2(30f, 30f);
            Image icon = iconGo.GetComponent<Image>();
            icon.sprite = TrapShopUI.CreateDefaultCoinSprite();
            icon.preserveAspect = true;
            icon.raycastTarget = false;

            GameObject textGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(rect, false);
            ((RectTransform)textGo.transform).sizeDelta = new Vector2(240f, 36f);
            label = textGo.GetComponent<TextMeshProUGUI>();
            label.fontSize = 22f;
            label.fontStyle = FontStyles.Bold;
            label.color = Color.white;
            label.alignment = TextAlignmentOptions.Left;
            label.raycastTarget = false;
        }

        private void Start()
        {
            manager = FindAnyObjectByType<ContaminationGaugeManager>();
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
            bool hasCoins = TotalInScene > 0;
            bool isVictory = SweepableArea.TotalCount > 0 && SweepableArea.CleanedCount >= SweepableArea.TotalCount;
            bool isGameOver = manager != null && manager.IsGameOver;
            bool show = hasCoins && Time.timeScale > 0.0001f && !isVictory && !isGameOver;

            if (badgeRoot != null && badgeRoot.activeSelf != show)
                badgeRoot.SetActive(show);
        }

        public void Refresh()
        {
            if (label == null)
                return;

            string bonusTag = GameSettings.Tr("Bonus", "Bonus");
            label.text = TrapProgress.Coins + "  (" + bonusTag + " " + CollectedInScene + "/" + TotalInScene + ")";
        }
    }
}
