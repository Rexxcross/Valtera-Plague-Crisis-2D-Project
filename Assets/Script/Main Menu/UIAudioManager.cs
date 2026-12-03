using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Memutar SFX klik (dan hover, opsional) di SEMUA tombol, otomatis.
/// Aman ditaruh di objek mana pun (termasuk Canvas): script membuat objek host
/// sendiri yang persisten, sehingga UI di scene TIDAK ikut terbawa antar scene.
/// Hover memakai crossfade singkat agar tidak terdengar terpotong kasar.
/// </summary>
public class UIAudioManager : MonoBehaviour
{
    public static UIAudioManager Instance { get; private set; }

    [Header("Suara")]
    [SerializeField] private AudioClip clickClip;
    [Tooltip("Opsional. Kosongkan jika tidak ingin suara saat kursor menyentuh tombol.")]
    [SerializeField] private AudioClip hoverClip;

    [SerializeField, Range(0f, 1f)] private float volume = 0.8f;
    [Tooltip("Variasi nada kecil agar tidak monoton")]
    [SerializeField, Range(0f, 0.3f)] private float pitchVariation = 0.05f;

    [Header("Hover")]
    [Tooltip("Lama fade-in hover baru (detik). Mencegah bunyi 'pop' di awal.")]
    [SerializeField, Range(0.002f, 0.1f)] private float hoverFadeIn = 0.015f;

    [Tooltip("Lama fade-out hover lama saat pindah tombol (detik).")]
    [SerializeField, Range(0.01f, 0.3f)] private float hoverFadeOut = 0.08f;

    [Tooltip("Jeda minimal antar suara hover (detik). Mencegah spam saat kursor digeser cepat.")]
    [SerializeField, Range(0f, 0.3f)] private float hoverCooldown = 0.05f;

    [Tooltip("Fade-out hover saat tombol diklik (detik).")]
    [SerializeField, Range(0.005f, 0.2f)] private float clickFadeOut = 0.03f;

    [Tooltip("Hentikan (fade) hover yang masih berbunyi saat tombol diklik")]
    [SerializeField] private bool stopHoverOnClick = true;

    private const int HoverVoiceCount = 3;

    private class HoverVoice
    {
        public AudioSource src;
        public float gain;    // 0..1, dikalikan volume
        public float target;  // 0 atau 1
        public float rate;    // kecepatan perubahan gain per detik
    }

    private AudioSource clickSource;
    private HoverVoice[] hoverVoices;
    private float lastHoverTime = -999f;

    // Penanda: instance ini adalah host persisten (bukan komponen di scene).
    private bool isHost;
    private static bool spawningHost;


    // =====================================
    // BUAT OTOMATIS (OPSIONAL)
    // Jika ada file Assets/Resources/UI/ClickSFX, host dibuat sendiri
    // di scene mana pun (berguna saat tes langsung dari scene sektor).
    // =====================================

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (Instance != null)
            return;

        AudioClip click = Resources.Load<AudioClip>("UI/ClickSFX");

        if (click == null)
            return;

        AudioClip hover = Resources.Load<AudioClip>("UI/HoverSFX");

        SpawnHost(null, click, hover);
    }


    // =====================================
    // HOST PERSISTEN
    // Objek terpisah & kosong, jadi tidak membawa tombol/Canvas
    // dari Main Menu ke scene lain.
    // =====================================

    private static void SpawnHost(
        UIAudioManager template, AudioClip click, AudioClip hover)
    {
        GameObject go = new GameObject("UIAudioManager (Persistent)");

        spawningHost = true;
        UIAudioManager host = go.AddComponent<UIAudioManager>();
        spawningHost = false;

        if (template != null)
        {
            host.volume = template.volume;
            host.pitchVariation = template.pitchVariation;
            host.hoverFadeIn = template.hoverFadeIn;
            host.hoverFadeOut = template.hoverFadeOut;
            host.hoverCooldown = template.hoverCooldown;
            host.clickFadeOut = template.clickFadeOut;
            host.stopHoverOnClick = template.stopHoverOnClick;
        }

        host.clickClip = click;
        host.hoverClip = hover;

        host.HookAllButtons();
    }


    // =====================================
    // LIFECYCLE
    // =====================================

    private void Awake()
    {
        // Sudah ada host: komponen ini cukup dihapus (BUKAN gameObject-nya,
        // karena bisa saja ini objek menu/Canvas).
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        // Komponen yang ditaruh di scene: buat host persisten, lalu hapus diri sendiri.
        if (!spawningHost)
        {
            SpawnHost(this, clickClip, hoverClip);
            Destroy(this);
            return;
        }

        // Dari sini berarti ini adalah host.
        isHost = true;
        Instance = this;

        DontDestroyOnLoad(gameObject);

        clickSource = CreateSource();

        hoverVoices = new HoverVoice[HoverVoiceCount];
        for (int i = 0; i < HoverVoiceCount; i++)
        {
            hoverVoices[i] = new HoverVoice { src = CreateSource() };
        }

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private AudioSource CreateSource()
    {
        AudioSource s = gameObject.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.spatialBlend = 0f;           // 2D, selalu terdengar jelas
        s.ignoreListenerPause = true;  // tetap bunyi saat game di-pause
        return s;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Instance = null;
        }
    }

    private void Start()
    {
        if (!isHost)
            return;

        HookAllButtons();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        HookAllButtons();
    }

    private void Update()
    {
        if (!isHost || hoverVoices == null)
            return;

        // Fade memakai waktu real agar tetap jalan saat Time.timeScale = 0.
        float dt = Time.unscaledDeltaTime;

        for (int i = 0; i < hoverVoices.Length; i++)
        {
            HoverVoice v = hoverVoices[i];

            if (!v.src.isPlaying)
                continue;

            v.gain = Mathf.MoveTowards(v.gain, v.target, v.rate * dt);
            v.src.volume = v.gain * volume;

            if (v.target <= 0f && v.gain <= 0f)
                v.src.Stop();
        }
    }


    // =====================================
    // PASANG KE SEMUA TOMBOL
    // =====================================

    private void HookAllButtons()
    {
        // Termasuk tombol di panel yang masih tersembunyi (Game Over, Victory, dll).
        Button[] buttons = FindObjectsByType<Button>(FindObjectsInactive.Include);

        foreach (Button button in buttons)
        {
            if (button == null)
                continue;

            // Cegah pemasangan ganda.
            button.onClick.RemoveListener(PlayClick);
            button.onClick.AddListener(PlayClick);

            if (hoverClip != null &&
                button.GetComponent<UIButtonHover>() == null)
            {
                button.gameObject.AddComponent<UIButtonHover>();
            }
        }
    }


    // =====================================
    // PUTAR SUARA
    // =====================================

    public static void PlayClick()
    {
        if (Instance != null)
            Instance.PlayClickClip();
    }

    public static void PlayHover()
    {
        if (Instance != null)
            Instance.PlayHoverClip();
    }

    private void PlayClickClip()
    {
        if (clickClip == null || clickSource == null)
            return;

        // Hover yang masih berbunyi memudar cepat agar klik terdengar bersih.
        if (stopHoverOnClick)
            FadeOutAllHover(clickFadeOut);

        clickSource.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        clickSource.PlayOneShot(clickClip, volume);
    }

    private void PlayHoverClip()
    {
        if (hoverClip == null || hoverVoices == null)
            return;

        // Cooldown: abaikan hover yang datang terlalu rapat.
        float now = Time.unscaledTime;

        if (now - lastHoverTime < hoverCooldown)
            return;

        lastHoverTime = now;

        // 1) Hover yang sedang berbunyi dipudarkan (bukan dipotong mendadak).
        FadeOutAllHover(hoverFadeOut);

        // 2) Mulai hover baru di voice yang bebas.
        StartVoice(GetFreeVoice());
    }

    private void FadeOutAllHover(float duration)
    {
        if (hoverVoices == null)
            return;

        float rate = 1f / Mathf.Max(0.001f, duration);

        for (int i = 0; i < hoverVoices.Length; i++)
        {
            HoverVoice v = hoverVoices[i];

            if (!v.src.isPlaying)
                continue;

            v.target = 0f;
            v.rate = rate;
        }
    }

    private HoverVoice GetFreeVoice()
    {
        // Utamakan voice yang tidak sedang berbunyi.
        for (int i = 0; i < hoverVoices.Length; i++)
        {
            if (!hoverVoices[i].src.isPlaying)
                return hoverVoices[i];
        }

        // Semua sibuk: ambil yang paling pelan (paling hampir selesai memudar).
        HoverVoice quietest = hoverVoices[0];

        for (int i = 1; i < hoverVoices.Length; i++)
        {
            if (hoverVoices[i].gain < quietest.gain)
                quietest = hoverVoices[i];
        }

        return quietest;
    }

    private void StartVoice(HoverVoice v)
    {
        v.src.Stop();

        v.src.clip = hoverClip;
        v.src.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);

        // Mulai dari senyap lalu naik cepat, supaya tidak ada bunyi "pop".
        v.gain = 0f;
        v.target = 1f;
        v.rate = 1f / Mathf.Max(0.001f, hoverFadeIn);
        v.src.volume = 0f;

        v.src.Play();
    }
}