using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

[DefaultExecutionOrder(200)]
public class PlayerSweep : MonoBehaviour
{
    [Header("Contamination Manager")]
    [SerializeField] private ContaminationGaugeManager contaminationManager;

    private bool sweepInProgress = false;

    [Header("Interaksi")]
    [Tooltip("Wadah prompt (latar + teks + slider). Jika diisi, wadah inilah yang mengikuti Player.")]
    [SerializeField] private RectTransform promptRoot;
    [SerializeField] private TMP_Text interactionText;
    [SerializeField] private Slider sweepSlider;
    [SerializeField] private Camera mainCamera;

    [SerializeField] private Vector3 uiOffset =
        new Vector3(0f, 1.2f, 0f);

    [Tooltip("Jeda singkat setelah digigit tikus sebelum Player bisa menyapu lagi (detik).")]
    [SerializeField, Min(0f)] private float interruptRecoverySeconds = 0.25f;

    [Header("Audio (cukup tempel klip, tanpa AudioSource)")]
    [Tooltip("Suara menyapu. Diulang selama E ditahan.")]
    [SerializeField] private AudioClip sweepLoopClip;
    [SerializeField, Range(0f, 1f)] private float sweepLoopVolume = 0.6f;

    [Tooltip("Suara saat satu debu selesai dibersihkan.")]
    [SerializeField] private AudioClip cleaningSFX;
    [SerializeField, Range(0f, 1f)] private float cleaningSFXVolume = 1f;

    // Dibuat otomatis oleh script ini (tidak perlu Add Component).
    private AudioSource audioSource;
    private AudioSource sweepLoopSource;

    [Header("Sector Completion")]
    [SerializeField] private GameObject sectorCompletePanel;
    [SerializeField] private TMP_Text victoryStatsText;

    private bool sectorCompleted = false;

    [Header("Progress Keseluruhan")]
    [SerializeField] private TMP_Text progressText;

    private SweepableArea currentArea;
    private bool requireReleaseE = false;
    private float interruptTimer = 0f;

    private Canvas cachedCanvas;
    private RectTransform promptParentRect;

    // Dibaca TutorialDirector.
    public SweepableArea CurrentArea => currentArea;
    public bool IsSweeping => sweepInProgress;
    private int shownCleaned = -1;
    private int shownTotal = -1;


    // =====================================
    // START & LIFECYCLE
    // =====================================

    private void Awake()
    {
        sweepLoopSource = CreateSource(true);
        sweepLoopSource.clip = sweepLoopClip;
        sweepLoopSource.volume = sweepLoopVolume;

        audioSource = CreateSource(false);

        if (sweepLoopClip != null) sweepLoopClip.LoadAudioData();
        if (cleaningSFX != null) cleaningSFX.LoadAudioData();
    }

    private AudioSource CreateSource(bool loop)
    {
        AudioSource src = gameObject.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = loop;
        src.spatialBlend = 0f;
        return src;
    }

    private void OnEnable()
    {
        Canvas.willRenderCanvases += OnWillRenderCanvases;
    }

    private void OnDisable()
    {
        Canvas.willRenderCanvases -= OnWillRenderCanvases;

        sweepInProgress = false;
        requireReleaseE = false;
        interruptTimer = 0f;
        UpdateSweepLoop(false);
    }

    private void Start()
    {
        if (mainCamera == null)
            mainCamera = Camera.main;

        // Pastikan Rigidbody2D terinterpolasi agar posisi Player halus terhadap pergerakan kamera.
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null && rb.interpolation == RigidbodyInterpolation2D.None)
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;

        CachePromptCanvas();

        if (promptRoot != null)
            promptRoot.gameObject.SetActive(false);

        if (interactionText != null)
            interactionText.gameObject.SetActive(false);

        if (sweepSlider != null)
        {
            sweepSlider.minValue = 0f;
            sweepSlider.maxValue = 1f;
            sweepSlider.value = 0f;
            sweepSlider.interactable = false;
            sweepSlider.gameObject.SetActive(false);
        }

        if (contaminationManager == null)
        {
            contaminationManager =
                FindAnyObjectByType<ContaminationGaugeManager>();
        }

        if (sectorCompletePanel != null)
        {
            sectorCompletePanel.SetActive(false);
        }

        UpdateProgressText();
    }

    private void CachePromptCanvas()
    {
        if (promptRoot == null)
            return;

        cachedCanvas = promptRoot.GetComponentInParent<Canvas>();
        promptParentRect = promptRoot.parent as RectTransform;
    }


    // =====================================
    // UPDATE
    // =====================================

    private void Update()
    {
        if (sectorCompleted)
            return;

        if (contaminationManager != null &&
            contaminationManager.IsGameOver)
        {
            HidePrompt();
            return;
        }

        UpdateProgressText();

        if (currentArea != null && currentArea.IsCleaned)
            currentArea = null;

        bool rawHoldingE =
            Keyboard.current != null &&
            Keyboard.current.eKey.isPressed;

        if (interruptTimer > 0f)
            interruptTimer -= Time.deltaTime;

        // Jika baru dibatalkan oleh tikus, pemain harus melepas tombol E dulu sebelum bisa menyapu lagi.
        if (requireReleaseE && !rawHoldingE && interruptTimer <= 0f)
            requireReleaseE = false;

        bool holdingE =
            currentArea != null &&
            !requireReleaseE &&
            rawHoldingE;

        if (currentArea != null)
        {
            if (holdingE)
            {
                sweepInProgress = true;

                if (contaminationManager != null)
                    contaminationManager.RegisterActivity();

                SweepableArea area = currentArea;

                bool completed = area.Sweep(Time.deltaTime);

                if (sweepSlider != null)
                    sweepSlider.value = area.Progress01;

                // Debu selesai dibersihkan.
                if (completed)
                {
                    holdingE = false;
                    UpdateSweepLoop(false);

                    if (audioSource != null && cleaningSFX != null)
                    {
                        audioSource.PlayOneShot(cleaningSFX, cleaningSFXVolume);
                    }

                    if (contaminationManager != null)
                    {
                        contaminationManager.RegisterCleaningSuccess(area.RewardMultiplier);
                    }

                    currentArea = null;
                    sweepInProgress = false;

                    UpdateProgressText();

                    if (SweepableArea.CleanedCount >=
                        SweepableArea.TotalCount)
                    {
                        CompleteSector();
                        return;
                    }
                }
            }
            else
            {
                // E dilepas sebelum selesai.
                if (sweepInProgress)
                {
                    currentArea.CancelSweep();

                    if (contaminationManager != null)
                    {
                        contaminationManager.RegisterCancelledSweep();
                    }

                    sweepInProgress = false;
                }

                if (sweepSlider != null)
                    sweepSlider.value = 0f;
            }
        }

        UpdateInteractionUI(holdingE);
        UpdateSweepLoop(holdingE);
    }

    /// <summary>Dipanggil oleh RatEnemy saat menggigit Player untuk membatalkan sapuan E.</summary>
    public void InterruptSweep()
    {
        if (sectorCompleted)
            return;

        if (currentArea != null)
            currentArea.CancelSweep();

        if (sweepInProgress && contaminationManager != null)
            contaminationManager.RegisterCancelledSweep();

        sweepInProgress = false;
        requireReleaseE = true;
        interruptTimer = interruptRecoverySeconds;

        if (sweepSlider != null)
            sweepSlider.value = 0f;

        UpdateSweepLoop(false);
        UpdateInteractionUI(false);
    }


    // =====================================
    // SINKRONISASI POSISI UI (SETELAH KAMERA BERGERAK)
    // =====================================

    private void OnWillRenderCanvases()
    {
        UpdatePromptPosition(false);
    }

    private void LateUpdate()
    {
        UpdatePromptPosition(false);
    }

    private void UpdatePromptPosition(bool force)
    {
        if (!force)
        {
            bool anyVisible =
                (promptRoot != null && promptRoot.gameObject.activeInHierarchy) ||
                (interactionText != null && interactionText.gameObject.activeInHierarchy) ||
                (sweepSlider != null && sweepSlider.gameObject.activeInHierarchy);

            if (!anyVisible)
                return;
        }

        if (mainCamera == null)
            mainCamera = Camera.main;

        if (mainCamera == null)
            return;

        Vector3 screenPosition =
            mainCamera.WorldToScreenPoint(
                transform.position + uiOffset
            );

        if (promptRoot != null)
        {
            if (cachedCanvas == null || promptParentRect == null)
                CachePromptCanvas();

            Camera uiCamera =
                (cachedCanvas != null && cachedCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
                ? cachedCanvas.worldCamera
                : null;

            if (promptParentRect != null &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    promptParentRect,
                    screenPosition,
                    uiCamera,
                    out Vector2 localPoint))
            {
                promptRoot.anchoredPosition = localPoint;
            }
            else
            {
                promptRoot.position = screenPosition;
            }

            return;
        }

        if (interactionText != null)
        {
            interactionText.transform.position = screenPosition;
        }

        if (sweepSlider != null)
        {
            sweepSlider.transform.position =
                screenPosition + new Vector3(0f, -25f, 0f);
        }
    }


    // =====================================
    // TRIGGER ENTER / STAY / EXIT
    // =====================================

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (sectorCompleted)
            return;

        SweepableArea area =
            other.GetComponentInParent<SweepableArea>();

        if (area != null && !area.IsCleaned)
        {
            currentArea = area;
            UpdatePromptPosition(true);
        }
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (sectorCompleted || currentArea != null)
            return;

        SweepableArea area =
            other.GetComponentInParent<SweepableArea>();

        if (area != null && !area.IsCleaned)
        {
            currentArea = area;
            UpdatePromptPosition(true);
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        SweepableArea area =
            other.GetComponentInParent<SweepableArea>();

        if (area != null && currentArea == area)
        {
            if (sweepInProgress && contaminationManager != null)
            {
                contaminationManager.RegisterCancelledSweep();
            }

            area.CancelSweep();

            currentArea = null;
            sweepInProgress = false;

            if (sweepSlider != null)
                sweepSlider.value = 0f;

            HidePrompt();
        }
    }


    // =====================================
    // UPDATE INTERACTION UI
    // =====================================

    private void UpdateInteractionUI(bool holdingE)
    {
        bool nearDust =
            currentArea != null && !currentArea.IsCleaned;

        bool showPrompt = nearDust && !holdingE;
        bool showSlider = nearDust && holdingE;

        if (promptRoot != null)
            SetActive(promptRoot, nearDust);

        SetActive(interactionText, showPrompt);
        SetActive(sweepSlider, showSlider);

        if (nearDust)
            UpdatePromptPosition(true);
    }

    private void HidePrompt()
    {
        UpdateSweepLoop(false);
        SetActive(promptRoot, false);
        SetActive(interactionText, false);
        SetActive(sweepSlider, false);
    }

    private static void SetActive(Component target, bool active)
    {
        if (target != null &&
            target.gameObject.activeSelf != active)
        {
            target.gameObject.SetActive(active);
        }
    }


    // =====================================
    // UPDATE PROGRESS TEXT
    // =====================================

    private void UpdateSweepLoop(bool sweeping)
    {
        if (sweepLoopSource == null || sweepLoopSource.clip == null)
            return;

        if (sweeping && !sweepLoopSource.isPlaying)
            sweepLoopSource.Play();
        else if (!sweeping && sweepLoopSource.isPlaying)
            sweepLoopSource.Stop();
    }

    private void UpdateProgressText()
    {
        int cleaned = SweepableArea.CleanedCount;
        int total = SweepableArea.TotalCount;

        if (cleaned == shownCleaned && total == shownTotal)
            return;

        shownCleaned = cleaned;
        shownTotal = total;

        if (progressText != null)
        {
            progressText.text = $"Kotoran {cleaned}/{total}";
        }
    }


    // =====================================
    // SECTOR COMPLETED (VICTORY)
    // =====================================

    private void CompleteSector()
    {
        if (sectorCompleted)
            return;

        if (contaminationManager != null &&
            contaminationManager.IsGameOver)
            return;

        sectorCompleted = true;

        string sceneName = SceneManager.GetActiveScene().name;

        GameProgress.CompleteSector(sceneName);

        if (contaminationManager != null)
        {
            contaminationManager.StopSector();

            GameProgress.SaveStars(
                sceneName,
                contaminationManager.CalculateStars());

            Debug.Log(
                "[Playtest] " + sceneName +
                " | waktu " + contaminationManager.ElapsedTime.ToString("0") + "s" +
                " | bintang " + contaminationManager.CalculateStars() + "/3" +
                " | pernah kritis: " + contaminationManager.ReachedCritical +
                " | global " + contaminationManager.GlobalValue.ToString("0") + "%" +
                " | lokal " + contaminationManager.LocalValue.ToString("0") + "%" +
                " | kotoran bersih " + contaminationManager.CleanCount);
        }

        HidePrompt();

        if (victoryStatsText != null && contaminationManager != null)
            victoryStatsText.text = contaminationManager.BuildVictoryLine();

        if (sectorCompletePanel != null)
        {
            StartCoroutine(PanelFader.FadeIn(sectorCompletePanel));
        }
        else
        {
            Debug.LogWarning(
                "Sector Complete Panel belum dihubungkan!"
            );
        }

        Time.timeScale = 0f;
    }


    // =====================================
    // NEXT SECTOR
    // =====================================

    public void NextSector()
    {
        GameProgress.LoadNextSectorOrSelection();
    }
}
