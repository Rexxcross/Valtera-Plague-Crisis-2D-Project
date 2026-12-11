using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Pasang di Player. Tombol Q (gamepad: tombol utara) meletakkan perangkap tikus.
/// Persediaan terbatas dan terisi ulang pelan.
/// </summary>
public class PlayerTrapPlacer : MonoBehaviour
{
    [Header("Persediaan")]
    [SerializeField, Min(1)] private int maxTraps = 3;
    [SerializeField, Min(0)] private int startTraps = 2;

    [Tooltip("Detik untuk mendapat 1 perangkap baru saat jumlah di bawah maksimal. 0 = tidak mengisi ulang.")]
    [SerializeField, Min(0f)] private float regenSeconds = 20f;

    [Header("Perangkap")]
    [Tooltip("Posisi peletakan relatif terhadap Player (sekitar kaki).")]
    [SerializeField] private Vector2 placeOffset = new Vector2(0f, -0.35f);
    [SerializeField, Min(0.1f)] private float trapRadius = 0.7f;
    [SerializeField, Min(3f)] private float trapLifetime = 25f;
    [Tooltip("Opsional. Kosongkan untuk memakai lingkaran bawaan.")]
    [SerializeField] private Sprite trapSprite;
    [SerializeField] private Color trapColor = new Color(1f, 0.62f, 0.15f, 1f);
    [SerializeField] private string sortingLayerName = "Default";
    [SerializeField] private int sortingOrder = 5;

    [Header("Suara (opsional)")]
    [SerializeField] private AudioClip placeClip;
    [SerializeField] private AudioClip catchClip;
    [Tooltip("Dibunyikan saat menekan Q tetapi persediaan habis.")]
    [SerializeField] private AudioClip emptyClip;
    [SerializeField, Range(0f, 1f)] private float volume = 0.9f;

    [Header("HUD sementara (OnGUI, kiri bawah)")]
    [SerializeField] private bool showHud = true;
    [SerializeField] private Vector2 hudMargin = new Vector2(40f, 40f);

    /// <summary>Terpanggil saat jumlah perangkap berubah: (sekarang, maksimal).</summary>
    public event Action<int, int> Changed;

    public int Traps => traps;
    public int MaxTraps => maxTraps;

    private int traps;
    private float regenTimer;
    private GUIStyle labelStyle;
    private ContaminationGaugeManager manager;

    private void Awake()
    {
        traps = Mathf.Min(startTraps, maxTraps);
    }

    private void Start()
    {
        manager = FindAnyObjectByType<ContaminationGaugeManager>();
        Changed?.Invoke(traps, maxTraps);
    }

    private void Update()
    {
        // Tidak aktif saat game di-pause, kartu intro tampil, atau Game Over.
        if (Time.timeScale <= 0.0001f)
            return;

        if (manager != null && manager.IsGameOver)
            return;

        UpdateRegen();

        if (PlacePressed())
            TryPlace();
    }

    private void UpdateRegen()
    {
        if (regenSeconds <= 0f || traps >= maxTraps)
        {
            regenTimer = 0f;
            return;
        }

        regenTimer += Time.deltaTime;

        if (regenTimer >= regenSeconds)
        {
            regenTimer = 0f;
            AddTrap(1);
        }
    }

    /// <summary>Tambah perangkap (bisa dipanggil dari item atau event On Sealed).</summary>
    public void AddTrap(int amount)
    {
        int before = traps;
        traps = Mathf.Clamp(traps + amount, 0, maxTraps);

        if (traps != before)
            Changed?.Invoke(traps, maxTraps);
    }

    private void TryPlace()
    {
        if (traps <= 0)
        {
            RuntimeUtil.PlayFlat(emptyClip, volume);
            return;
        }

        traps--;

        // Menaruh perangkap dihitung aktivitas (bukan diam).
        if (manager != null)
            manager.RegisterActivity();

        Changed?.Invoke(traps, maxTraps);

        GameObject go = new GameObject("RatTrap");
        go.transform.position = transform.position + (Vector3)placeOffset;

        RatTrap trap = go.AddComponent<RatTrap>();
        trap.Setup(
            trapRadius, trapLifetime, trapSprite, trapColor,
            catchClip, volume, sortingLayerName, sortingOrder);

        RuntimeUtil.PlayFlat(placeClip, volume);
    }

    private bool PlacePressed()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;

        if (kb != null && kb.qKey.wasPressedThisFrame)
            return true;

        Gamepad pad = Gamepad.current;
        return pad != null && pad.buttonNorth.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Q);
#else
        return false;
#endif
    }


    // =====================================
    // HUD SEMENTARA
    // Ganti dengan ikon di Canvas jika sudah ingin rapi.
    // =====================================

    private void OnGUI()
    {
        if (!showHud || Event.current.type != EventType.Repaint)
            return;

        float s = Screen.height / 1080f;
        float size = 30f * s;
        float gap = 8f * s;
        float x = hudMargin.x * s;
        float y = Screen.height - hudMargin.y * s - size;

        if (labelStyle == null)
            labelStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };

        labelStyle.fontSize = Mathf.Max(10, Mathf.RoundToInt(20f * s));

        Texture disc = RuntimeUtil.Circle().texture;
        Color old = GUI.color;

        for (int i = 0; i < maxTraps; i++)
        {
            Rect r = new Rect(x + i * (size + gap), y, size, size);

            GUI.color = new Color(0f, 0f, 0f, 0.45f);
            GUI.DrawTexture(
                new Rect(r.x - 3f * s, r.y - 3f * s, r.width + 6f * s, r.height + 6f * s), disc);

            GUI.color = i < traps ? trapColor : new Color(1f, 1f, 1f, 0.15f);
            GUI.DrawTexture(r, disc);
        }

        // Bar pengisian ulang.
        if (regenSeconds > 0f && traps < maxTraps)
        {
            float totalWidth = maxTraps * (size + gap) - gap;
            Rect bar = new Rect(x, y + size + 6f * s, totalWidth, 5f * s);

            GUI.color = new Color(0f, 0f, 0f, 0.5f);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);

            GUI.color = trapColor;
            GUI.DrawTexture(
                new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(regenTimer / regenSeconds), bar.height),
                Texture2D.whiteTexture);
        }

        Rect label = new Rect(x, y - 32f * s, 320f * s, 28f * s);

        GUI.color = new Color(0f, 0f, 0f, 0.8f);
        GUI.Label(new Rect(label.x + 1.5f * s, label.y + 1.5f * s, label.width, label.height),
            "[Q] PERANGKAP", labelStyle);

        GUI.color = Color.white;
        GUI.Label(label, "[Q] PERANGKAP", labelStyle);

        GUI.color = old;
    }
}