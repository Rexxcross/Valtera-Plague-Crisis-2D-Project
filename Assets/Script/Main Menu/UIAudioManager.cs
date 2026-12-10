using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Tiga suara saja: Navigate, Open (klik buka/maju), Close (klik tutup/kembali).
// Click dan Back adalah nama lama (alias) agar script lain tidak error.
public enum UISound
{
    Navigate = 0,
    Open = 1,
    Close = 2,
    Click = 1,
    Back = 2
}

/// <summary>
/// Pemutar SFX UI sederhana. Cukup tempel 3 klip di Inspector.
/// AudioSource dibuat otomatis, bertahan antar scene, dan
/// UIButtonSound dipasang otomatis ke semua tombol.
/// </summary>
public class UIAudioManager : MonoBehaviour
{
    public static UIAudioManager Instance { get; private set; }

    [Header("Tempel audio di sini")]
    public AudioClip navigateClip;
    [Range(0f, 1f)] public float navigateVolume = 0.5f;

    public AudioClip clickOpenClip;
    [Range(0f, 1f)] public float clickOpenVolume = 0.9f;

    public AudioClip clickCloseClip;
    [Range(0f, 1f)] public float clickCloseVolume = 0.9f;

    [Header("Opsi")]
    [Tooltip("Suara Navigate baru memotong yang lama (tidak menumpuk saat kursor digerakkan cepat).")]
    public bool navigateCutsPrevious = true;

    [Tooltip("Pasang UIButtonSound otomatis ke semua tombol di setiap scene.")]
    public bool autoAttachToButtons = true;

    private AudioSource navigateSource;
    private AudioSource clickSource;

    private float navigateSuppressedUntil = -1f;
    private float lastNavigateTime = -10f;
    private const float NavigateMinInterval = 0.04f;


    // =====================================
    // LIFECYCLE
    // =====================================

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (transform.parent != null)
            transform.SetParent(null);

        DontDestroyOnLoad(gameObject);

        navigateSource = CreateSource();
        clickSource = CreateSource();

        // Muat lebih awal agar tidak ada delay saat pertama kali bunyi.
        if (navigateClip != null) navigateClip.LoadAudioData();
        if (clickOpenClip != null) clickOpenClip.LoadAudioData();
        if (clickCloseClip != null) clickCloseClip.LoadAudioData();
    }

    private AudioSource CreateSource()
    {
        AudioSource src = gameObject.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = false;
        src.spatialBlend = 0f;
        src.ignoreListenerPause = true;
        return src;
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Start()
    {
        if (Instance == this)
            AttachToButtons();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Instance == this)
            AttachToButtons();
    }


    // =====================================
    // PUBLIC API
    // =====================================

    public static void Play(UISound sound)
    {
        if (Instance != null)
            Instance.PlayInternal(sound);
    }

    // Dipanggil PanelFader sebelum memilih tombol pertama secara otomatis,
    // agar suara Navigate tidak bunyi.
    public static void SuppressNavigate(float seconds)
    {
        if (Instance == null)
            return;

        float until = Time.unscaledTime + seconds;

        if (until > Instance.navigateSuppressedUntil)
            Instance.navigateSuppressedUntil = until;
    }

    public void PlayNavigate() => PlayInternal(UISound.Navigate);
    public void PlayOpen() => PlayInternal(UISound.Open);
    public void PlayClose() => PlayInternal(UISound.Close);
    public void PlayClick() => PlayInternal(UISound.Open);


    // =====================================
    // INTERNAL
    // =====================================

    private void PlayInternal(UISound sound)
    {
        float now = Time.unscaledTime;

        switch (sound)
        {
            case UISound.Navigate:
                if (navigateClip == null)
                    return;

                if (now < navigateSuppressedUntil)
                    return;

                if (now - lastNavigateTime < NavigateMinInterval)
                    return;

                lastNavigateTime = now;

                if (!navigateCutsPrevious && navigateSource.isPlaying)
                    return;

                navigateSource.clip = navigateClip;
                navigateSource.volume = navigateVolume;
                navigateSource.Play();
                break;

            case UISound.Open:
                if (clickOpenClip != null)
                    clickSource.PlayOneShot(clickOpenClip, clickOpenVolume);
                break;

            case UISound.Close:
                if (clickCloseClip != null)
                    clickSource.PlayOneShot(clickCloseClip, clickCloseVolume);
                break;
        }
    }

    private void AttachToButtons()
    {
        if (!autoAttachToButtons)
            return;

        Button[] buttons =
            FindObjectsByType<Button>(FindObjectsInactive.Include);

        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i].GetComponent<UIButtonSound>() == null)
                buttons[i].gameObject.AddComponent<UIButtonSound>();
        }
    }
}