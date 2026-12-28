using UnityEngine;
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
    [Tooltip("Suara menyapu. Diulang selama tombol Bersihkan ditahan.")]
    [SerializeField] private AudioClip sweepLoopClip;
    [SerializeField, Range(0f, 1f)] private float sweepLoopVolume = 0.6f;

    [Tooltip("Suara saat satu debu selesai dibersihkan.")]
    [SerializeField] private AudioClip cleaningSFX;
    [SerializeField, Range(0f, 1f)] private float cleaningSFXVolume = 1f;

    private AudioSource audioSource;
    private AudioSource sweepLoopSource;

    private int sweepBoolHash;
    private bool animatorChecked;
    private bool animatorHasParam;
    private bool warnedMissingParam;
    private bool sweepAnimating;
    private bool spriteSaved;
    private Sprite savedSprite;
    private bool savedFlipX;
    private float sweepAnimTime;
    private Vector2 facing = Vector2.down;
    private Rigidbody2D body;
    private PlayerMovement movement;
    private int dirXHash;
    private int dirYHash;
    private bool hasDirX;
    private bool hasDirY;

    [Header("Animasi Menyapu (pilih salah satu cara)")]
    [Tooltip("Cara 1: Animator Player. Kosongkan untuk dicari otomatis di Player atau anak-anaknya.")]
    [SerializeField] private Animator animator;
    [Tooltip("Parameter Bool di Animator yang bernilai true selama Player menyapu. Kosongkan untuk mematikan cara 1. Pasang state-nya lewat menu Valtera > Animasi Menyapu.")]
    [SerializeField] private string sweepBoolParameter = "IsSweeping";
    [Tooltip("Animasi 4 arah: parameter Float arah hadap (-1, 0, atau 1) untuk Blend Tree menyapu. Kosongkan jika menyapu memakai satu klip untuk semua arah.")]
    [SerializeField] private string sweepDirXParameter = "SweepX";
    [SerializeField] private string sweepDirYParameter = "SweepY";

    [Tooltip("Cara 2 (tanpa Animator): urutan gambar menyapu. Kosongkan SpriteRenderer untuk dicari otomatis.")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Sprite[] sweepFramesDown;
    [SerializeField] private Sprite[] sweepFramesUp;
    [Tooltip("Gambar menyamping. Saat menghadap arah sebaliknya otomatis dibalik (flipX).")]
    [SerializeField] private Sprite[] sweepFramesSide;
    [Tooltip("Centang jika gambar menyamping aslinya menghadap KIRI (bukan kanan).")]
    [SerializeField] private bool sideFramesFaceLeft = false;
    [SerializeField, Min(1f)] private float sweepFramesPerSecond = 10f;

    [Header("Sector Completion")]
    [SerializeField] private GameObject sectorCompletePanel;
    [SerializeField] private TMP_Text victoryStatsText;

    private bool sectorCompleted = false;

    [Header("Progress Keseluruhan")]
    [SerializeField] private TMP_Text progressText;

    private SweepableArea currentArea;
    private bool requireReleaseClean = false;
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

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        body = GetComponent<Rigidbody2D>();
        movement = GetComponent<PlayerMovement>();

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
        requireReleaseClean = false;
        interruptTimer = 0f;
        UpdateSweepLoop(false);
        UpdateSweepAnimation(false);
        RestoreSprite();
    }

    private void Start()
    {
        if (mainCamera == null)
            mainCamera = Camera.main;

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

        bool rawHoldingClean = KeyBindings.IsHeld(GameAction.Clean);

        if (interruptTimer > 0f)
            interruptTimer -= Time.deltaTime;

        // Jika baru dibatalkan oleh tikus, pemain harus melepas tombol dulu sebelum bisa menyapu lagi.
        if (requireReleaseClean && !rawHoldingClean && interruptTimer <= 0f)
            requireReleaseClean = false;

        bool holdingClean =
            currentArea != null &&
            !requireReleaseClean &&
            rawHoldingClean;

        if (currentArea != null)
        {
            if (holdingClean)
            {
                sweepInProgress = true;

                if (contaminationManager != null)
                    contaminationManager.RegisterActivity();

                SweepableArea area = currentArea;

                bool completed = area.Sweep(Time.deltaTime);

                if (sweepSlider != null)
                    sweepSlider.value = area.Progress01;

                if (completed)
                {
                    holdingClean = false;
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

        UpdateInteractionUI(holdingClean);
        UpdateSweepLoop(holdingClean);
        UpdateSweepAnimation(holdingClean);
    }

    /// <summary>Dipanggil oleh RatEnemy saat menggigit Player untuk membatalkan sapuan.</summary>
    public void InterruptSweep()
    {
        if (sectorCompleted)
            return;

        if (currentArea != null)
            currentArea.CancelSweep();

        if (sweepInProgress && contaminationManager != null)
            contaminationManager.RegisterCancelledSweep();

        sweepInProgress = false;
        requireReleaseClean = true;
        interruptTimer = interruptRecoverySeconds;

        if (sweepSlider != null)
            sweepSlider.value = 0f;

        UpdateSweepLoop(false);
        UpdateInteractionUI(false);
        UpdateSweepAnimation(false);
    }


    // =====================================
    // ANIMASI MENYAPU
    // =====================================

    // Dua cara, pilih salah satu:
    //  1. Animator: parameter Bool (default "IsSweeping") bernilai true selama Player menyapu.
    //  2. Urutan gambar: isi Sweep Frames (Down, Up, Side); PlayerSweep mengganti sprite sendiri
    //     selama menyapu lalu mengembalikannya. Arah mengikuti gerakan terakhir Player.

    private static bool Has(Sprite[] frames)
    {
        return frames != null && frames.Length > 0;
    }

    private bool HasSpriteFrames()
    {
        return Has(sweepFramesDown) || Has(sweepFramesUp) || Has(sweepFramesSide);
    }

    private bool AnimatorReady()
    {
        if (animator == null || string.IsNullOrEmpty(sweepBoolParameter) ||
            animator.runtimeAnimatorController == null)
            return false;

        if (!animatorChecked)
        {
            animatorChecked = true;
            sweepBoolHash = Animator.StringToHash(sweepBoolParameter);

            dirXHash = string.IsNullOrEmpty(sweepDirXParameter) ? 0 : Animator.StringToHash(sweepDirXParameter);
            dirYHash = string.IsNullOrEmpty(sweepDirYParameter) ? 0 : Animator.StringToHash(sweepDirYParameter);

            foreach (AnimatorControllerParameter p in animator.parameters)
            {
                if (p.nameHash == sweepBoolHash && p.type == AnimatorControllerParameterType.Bool)
                    animatorHasParam = true;

                if (dirXHash != 0 && p.nameHash == dirXHash && p.type == AnimatorControllerParameterType.Float)
                    hasDirX = true;

                if (dirYHash != 0 && p.nameHash == dirYHash && p.type == AnimatorControllerParameterType.Float)
                    hasDirY = true;
            }
        }

        return animatorHasParam;
    }

    private void UpdateSweepAnimation(bool sweeping)
    {
        sweepAnimating = sweeping;

        if (!AnimatorReady())
        {
            if (sweeping && animatorChecked && !warnedMissingParam && !HasSpriteFrames())
            {
                warnedMissingParam = true;

                Debug.LogWarning("[PlayerSweep] Animator tidak punya parameter Bool '" + sweepBoolParameter +
                                 "'. Pasang lewat menu Valtera > Animasi Menyapu > Pasang ke Animator Player, " +
                                 "atau isi Sweep Frames di Inspector.", this);
            }

            return;
        }

        if (sweeping)
        {
            UpdateFacing();
            ApplySweepDirection();
        }

        if (animator.GetBool(sweepBoolHash) == sweeping)
            return;

        animator.SetBool(sweepBoolHash, sweeping);

        // Saat sektor selesai atau game berhenti (timeScale 0), Animator tidak maju sendiri:
        // paksa satu evaluasi agar pose menyapu tidak tertinggal.
        if (!sweeping && (sectorCompleted || Time.timeScale <= 0.0001f))
            animator.Update(0f);
    }

    // Arah hadap: dari PlayerMovement (sama dengan animasi jalan). Tanpa itu, dari kecepatan atau input gerak.
    private void UpdateFacing()
    {
        Vector2 dir;

        if (movement != null)
        {
            dir = movement.FacingDirection;
        }
        else
        {
            dir = body != null ? body.linearVelocity : Vector2.zero;

            if (dir.sqrMagnitude < 0.01f)
                dir = KeyBindings.Move;
        }

        if (dir.sqrMagnitude > 0.01f)
            facing = dir.normalized;
    }

    // Animasi 4 arah: arah hadap dibulatkan ke atas, bawah, kiri, atau kanan lalu dikirim ke Blend Tree.
    private void ApplySweepDirection()
    {
        if (!hasDirX && !hasDirY)
            return;

        Vector2 snapped = Mathf.Abs(facing.x) > Mathf.Abs(facing.y)
            ? new Vector2(facing.x > 0f ? 1f : -1f, 0f)
            : new Vector2(0f, facing.y > 0f ? 1f : -1f);

        if (hasDirX)
            animator.SetFloat(dirXHash, snapped.x);

        if (hasDirY)
            animator.SetFloat(dirYHash, snapped.y);
    }

    private Sprite[] PickFrames(out bool side)
    {
        side = Mathf.Abs(facing.x) > Mathf.Abs(facing.y);

        Sprite[] wanted = side ? sweepFramesSide : (facing.y > 0f ? sweepFramesUp : sweepFramesDown);

        if (Has(wanted))
            return wanted;

        // Arah itu tidak punya gambar: pakai arah lain yang tersedia.
        if (Has(sweepFramesDown)) { side = false; return sweepFramesDown; }
        if (Has(sweepFramesSide)) { side = true; return sweepFramesSide; }

        side = false;
        return Has(sweepFramesUp) ? sweepFramesUp : null;
    }

    private void UpdateSweepSprite()
    {
        UpdateFacing();

        if (spriteRenderer == null || !HasSpriteFrames())
            return;

        if (!sweepAnimating)
        {
            RestoreSprite();
            return;
        }

        bool side;
        Sprite[] frames = PickFrames(out side);

        if (frames == null)
            return;

        if (!spriteSaved)
        {
            savedSprite = spriteRenderer.sprite;
            savedFlipX = spriteRenderer.flipX;
            spriteSaved = true;
            sweepAnimTime = 0f;
        }

        sweepAnimTime += Time.deltaTime;

        int index = Mathf.FloorToInt(sweepAnimTime * sweepFramesPerSecond) % frames.Length;

        spriteRenderer.sprite = frames[index];
        spriteRenderer.flipX = side && (sideFramesFaceLeft ? facing.x > 0f : facing.x < 0f);
    }

    private void RestoreSprite()
    {
        if (spriteSaved && spriteRenderer != null)
        {
            spriteRenderer.sprite = savedSprite;
            spriteRenderer.flipX = savedFlipX;
        }

        spriteSaved = false;
    }


    // =====================================
    // SINKRONISASI POSISI UI
    // =====================================

    private void OnWillRenderCanvases()
    {
        UpdatePromptPosition(false);
    }

    private void LateUpdate()
    {
        UpdatePromptPosition(false);
        UpdateSweepSprite();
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

    private void UpdateInteractionUI(bool holdingClean)
    {
        bool nearDust =
            currentArea != null && !currentArea.IsCleaned;

        bool showPrompt = nearDust && !holdingClean;
        bool showSlider = nearDust && holdingClean;

        if (promptRoot != null)
            SetActive(promptRoot, nearDust);

        SetActive(interactionText, showPrompt);
        SetActive(sweepSlider, showSlider);

        if (showPrompt && interactionText != null)
        {
            string key = KeyBindings.Label(GameAction.Clean);
            interactionText.text = GameSettings.Tr(
                $"Tahan [{key}] untuk membersihkan",
                $"Hold [{key}] to clean");
        }

        if (nearDust)
            UpdatePromptPosition(true);
    }

    private void HidePrompt()
    {
        UpdateSweepLoop(false);
        UpdateSweepAnimation(false);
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
            progressText.text = GameSettings.Tr($"Kotoran {cleaned}/{total}", $"Dirt {cleaned}/{total}");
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