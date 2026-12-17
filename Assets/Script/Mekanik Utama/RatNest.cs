using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Sarang tikus: melepas tikus berkala dengan jatah TERBATAS.
/// Pemain bisa menyegelnya dengan mendekat lalu menahan E (sarang "panik" selama disegel).
/// </summary>
public class RatNest : MonoBehaviour
{
    [Header("Tikus")]
    [Tooltip("DISARANKAN. Prefab tikus (RatEnemy).")]
    [SerializeField] private GameObject ratPrefab;

    [Tooltip("Opsional. Tikus yang sudah ada di scene dan DIMATIKAN (inactive); dipakai lebih dulu sebelum prefab.")]
    [SerializeField] private List<GameObject> ratsToRelease = new List<GameObject>();

    [Tooltip("Total tikus yang bisa keluar dari sarang ini. 0 = tanpa batas (tidak disarankan).")]
    [SerializeField, Min(0)] private int totalRatBudget = 6;

    [Tooltip("Jumlah tikus dari sarang ini yang boleh hidup bersamaan.")]
    [SerializeField, Min(1)] private int maxAlive = 2;

    [Tooltip("Jeda acak (detik) antar pelepasan tikus: x = minimum, y = maksimum.")]
    [SerializeField] private Vector2 spawnInterval = new Vector2(6f, 10f);

    [SerializeField, Min(0f)] private float firstSpawnDelay = 2.5f;
    [SerializeField, Min(0f)] private float spawnScatter = 0.35f;

    [Header("Menyegel (tahan E dekat sarang)")]
    [SerializeField, Min(0.5f)] private float sealTime = 2.5f;
    [SerializeField, Min(0.3f)] private float interactRadius = 1.5f;

    [Tooltip("Kecepatan progres turun saat E dilepas (1 = penuh per detik).")]
    [SerializeField, Min(0f)] private float progressDecay = 0.5f;

    [Tooltip("Saat disegel, sarang melepas tikus tambahan tiap sekian detik.")]
    [SerializeField, Min(0.5f)] private float panicSpawnInterval = 3.5f;

    [Tooltip("Tambahan batas tikus hidup selama sarang panik.")]
    [SerializeField, Min(0)] private int panicExtraAlive = 1;

    [Header("Hadiah saat tersegel")]
    [Tooltip("Opsional. Mis. prefab item Kapur atau Ramuan.")]
    [SerializeField] private GameObject rewardPrefab;
    [SerializeField] private Vector2 rewardOffset = new Vector2(0.8f, 0f);
    [Tooltip("Bisa dipasangi PlayerTrapPlacer.AddTrap dengan nilai 1 untuk hadiah perangkap.")]
    [SerializeField] private UnityEvent onSealed;

    [Header("Visual dan suara")]
    [SerializeField] private Color sealedTint = new Color(0.45f, 0.5f, 0.45f, 1f);
    [SerializeField] private Color exhaustedTint = new Color(0.65f, 0.6f, 0.55f, 1f);
    [SerializeField, Min(0.3f)] private float barWidth = 1.2f;
    [SerializeField] private float barYOffset = 0.9f;
    [SerializeField] private string sortingLayerName = "Default";
    [SerializeField] private int sortingOrder = 10;
    [SerializeField] private AudioClip spawnClip;
    [SerializeField] private AudioClip sealedClip;
    [SerializeField, Range(0f, 1f)] private float volume = 0.9f;

    public bool IsSealed => isSealed;
    public bool IsExhausted => totalRatBudget > 0 && released >= totalRatBudget;

    private readonly List<GameObject> live = new List<GameObject>();
    private readonly HashSet<GameObject> releasedPool = new HashSet<GameObject>();

    private PlayerSweep sweeper;
    private Transform player;
    private ContaminationGaugeManager manager;
    private float findTimer;

    private int released;
    private bool isSealed;
    private bool exhaustedVisualApplied;
    private bool playerNear;
    private float progress;
    private float spawnTimer;
    private float panicTimer;
    private float pulse;

    private SpriteRenderer nestRenderer;
    private Color nestBaseColor;
    private Vector3 nestBaseScale;

    private Transform barRoot;
    private Transform barFill;
    private SpriteRenderer barFillRenderer;

    private void Awake()
    {
        for (int i = 0; i < ratsToRelease.Count; i++)
        {
            if (ratsToRelease[i] != null)
                ratsToRelease[i].SetActive(false);
        }

        BuildVisual();
        BuildBar();

        spawnTimer = firstSpawnDelay;
        panicTimer = panicSpawnInterval;
    }

    private void Start()
    {
        manager = FindAnyObjectByType<ContaminationGaugeManager>();

        if (ratPrefab == null && ratsToRelease.Count == 0)
        {
            Debug.LogWarning("[RatNest] '" + name + "' belum memiliki Rat Prefab atau Rats To Release sehingga tidak bisa memunculkan tikus.", this);
        }
    }

    private void OnValidate()
    {
        if (spawnInterval.y < spawnInterval.x)
            spawnInterval.y = spawnInterval.x;
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        UpdateVisuals(dt);

        if (isSealed)
            return;

        if (manager != null && manager.IsGameOver)
            return;

        FindPlayer(dt);
        PruneLive();
        HandleSealing(dt);

        if (!isSealed)
            HandleSpawning(dt);
    }

    private void FindPlayer(float dt)
    {
        if (sweeper != null)
            return;

        findTimer -= dt;
        if (findTimer > 0f)
            return;

        findTimer = 0.5f;
        sweeper = FindFirstObjectByType<PlayerSweep>();

        if (sweeper != null)
            player = sweeper.transform;
    }

    private void HandleSealing(float dt)
    {
        playerNear = player != null &&
            Vector2.Distance((Vector2)transform.position, (Vector2)player.position) <= interactRadius;

        bool free = sweeper == null || sweeper.CurrentArea == null;
        bool holding = playerNear && free && SealHeld();

        if (holding)
        {
            progress += dt / sealTime;

            if (manager != null)
                manager.RegisterActivity();

            panicTimer -= dt;
            if (panicTimer <= 0f)
            {
                panicTimer = panicSpawnInterval;
                TryRelease(maxAlive + panicExtraAlive);
            }

            if (progress >= 1f)
                Seal();
        }
        else
        {
            progress = Mathf.Max(0f, progress - progressDecay * dt);
            panicTimer = panicSpawnInterval;
        }
    }

    private bool SealHeld()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.eKey.isPressed)
            return true;

        Gamepad pad = Gamepad.current;
        return pad != null && pad.buttonWest.isPressed;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKey(KeyCode.E);
#else
        return false;
#endif
    }

    private void Seal()
    {
        isSealed = true;
        progress = 1f;
        playerNear = false;

        if (nestRenderer != null)
            nestRenderer.color = nestBaseColor * sealedTint;

        DustBurst.Spawn(transform.position, new Color(0.5f, 1f, 0.5f), 18);

        if (rewardPrefab != null)
        {
            Vector3 rewardPos = transform.position + (Vector3)rewardOffset;
            rewardPos.z = 0f;
            Instantiate(rewardPrefab, rewardPos, Quaternion.identity);
        }

        RuntimeUtil.PlayFlat(sealedClip, volume);
        onSealed?.Invoke();
    }

    private void HandleSpawning(float dt)
    {
        if (IsExhausted)
        {
            if (!exhaustedVisualApplied && nestRenderer != null)
            {
                exhaustedVisualApplied = true;
                nestRenderer.color = nestBaseColor * exhaustedTint;
            }
            return;
        }

        spawnTimer -= dt;
        if (spawnTimer > 0f)
            return;

        // Hanya reset jeda penuh jika tikus benar-benar berhasil keluar.
        // Jika jumlah tikus hidup sedang penuh, cek ulang tiap 0.5 detik.
        if (TryRelease(maxAlive))
            spawnTimer = Random.Range(spawnInterval.x, spawnInterval.y);
        else
            spawnTimer = 0.5f;
    }

    private bool HasBudget()
    {
        return totalRatBudget <= 0 || released < totalRatBudget;
    }

    private GameObject PoolCandidate()
    {
        for (int i = 0; i < ratsToRelease.Count; i++)
        {
            GameObject g = ratsToRelease[i];
            if (g != null && !g.activeSelf && !releasedPool.Contains(g))
                return g;
        }

        return null;
    }

    private void PruneLive()
    {
        live.RemoveAll(g => g == null || !g.activeInHierarchy);
    }

    private bool TryRelease(int cap)
    {
        if (live.Count >= cap || !HasBudget())
            return false;

        Vector2 offset = Random.insideUnitCircle * spawnScatter;
        Vector3 pos = new Vector3(transform.position.x + offset.x, transform.position.y + offset.y, 0f);

        GameObject rat = PoolCandidate();

        if (rat != null)
        {
            releasedPool.Add(rat);
            rat.transform.position = pos;
            rat.SetActive(true);
        }
        else if (ratPrefab != null)
        {
            rat = Instantiate(ratPrefab, pos, Quaternion.identity);
            // Pastikan aktif meskipun sumber prefab/objek awalnya dalam keadaan nonaktif.
            if (!rat.activeSelf)
                rat.SetActive(true);
        }
        else
        {
            return false;
        }

        released++;
        live.Add(rat);
        pulse = 1f;

        RuntimeUtil.PlayFlat(spawnClip, volume);
        return true;
    }

    private void BuildVisual()
    {
        nestRenderer = GetComponentInChildren<SpriteRenderer>();

        if (nestRenderer == null)
        {
            GameObject v = new GameObject("NestVisual");
            v.transform.SetParent(transform, false);
            v.transform.localScale = Vector3.one * 1.1f;

            nestRenderer = v.AddComponent<SpriteRenderer>();
            nestRenderer.sprite = RuntimeUtil.Circle();
            nestRenderer.color = new Color(0.42f, 0.2f, 0.14f, 1f);
            nestRenderer.sortingOrder = sortingOrder;

            if (!string.IsNullOrEmpty(sortingLayerName) && SortingLayer.NameToID(sortingLayerName) != 0)
                nestRenderer.sortingLayerName = sortingLayerName;
        }

        nestBaseColor = nestRenderer.color;
        nestBaseScale = nestRenderer.transform.localScale;
    }

    private void BuildBar()
    {
        GameObject root = new GameObject("SealBar");
        root.transform.SetParent(transform, false);
        root.transform.localPosition = new Vector3(0f, barYOffset, 0f);
        barRoot = root.transform;

        GameObject bg = new GameObject("BG");
        bg.transform.SetParent(barRoot, false);
        bg.transform.localScale = new Vector3(barWidth + 0.06f, 0.16f, 1f);

        SpriteRenderer bgRenderer = bg.AddComponent<SpriteRenderer>();
        bgRenderer.sprite = RuntimeUtil.Square();
        bgRenderer.color = new Color(0f, 0f, 0f, 0.65f);
        bgRenderer.sortingOrder = Mathf.Max(60, sortingOrder + 10);

        GameObject fill = new GameObject("Fill");
        fill.transform.SetParent(barRoot, false);
        fill.transform.localPosition = new Vector3(-barWidth * 0.5f, 0f, 0f);
        fill.transform.localScale = new Vector3(0f, 0.1f, 1f);
        barFill = fill.transform;

        barFillRenderer = fill.AddComponent<SpriteRenderer>();
        barFillRenderer.sprite = RuntimeUtil.SquareLeft();
        barFillRenderer.sortingOrder = Mathf.Max(61, sortingOrder + 11);

        if (!string.IsNullOrEmpty(sortingLayerName) && SortingLayer.NameToID(sortingLayerName) != 0)
        {
            bgRenderer.sortingLayerName = sortingLayerName;
            barFillRenderer.sortingLayerName = sortingLayerName;
        }

        barRoot.gameObject.SetActive(false);
    }

    private void UpdateVisuals(float dt)
    {
        pulse = Mathf.MoveTowards(pulse, 0f, dt * 3f);

        if (nestRenderer != null)
            nestRenderer.transform.localScale = nestBaseScale * (1f + 0.18f * pulse);

        if (barRoot == null)
            return;

        bool show = !isSealed && (progress > 0.001f || playerNear);
        barRoot.gameObject.SetActive(show);

        if (!show)
            return;

        float p = Mathf.Clamp01(progress);
        barFill.localScale = new Vector3(barWidth * p, 0.1f, 1f);
        barFillRenderer.color = Color.Lerp(
            new Color(1f, 0.55f, 0.1f), new Color(0.4f, 1f, 0.4f), p);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, interactRadius);
    }
}
