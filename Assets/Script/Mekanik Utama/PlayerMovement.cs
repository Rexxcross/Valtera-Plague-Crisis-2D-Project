using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMovement : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float runSpeed = 8f;

    [Header("Penalti Digigit Tikus")]
    [Tooltip("Tampilkan teks 'TIDAK BISA LARI' selama tombol Lari terkunci")]
    [SerializeField] private bool showSprintLockHud = true;
    [SerializeField, Min(0.05f)] private float hurtFlashDuration = 0.3f;

    [Header("Footstep SFX")]
    [Tooltip("Suara langkah bawaan. Dipakai jika tidak ada FootstepSurface atau tile di bawah kaki tidak punya aturan.")]
    [SerializeField] private AudioClip[] footstepClips;

    [SerializeField, Range(0f, 1f)] private float footstepVolume = 0.5f;

    [Tooltip("Variasi volume acak agar tiap langkah sedikit berbeda")]
    [SerializeField, Range(0f, 0.3f)] private float footstepVolumeVariation = 0.15f;

    [Tooltip("Variasi nada acak agar tidak terdengar seperti rekaman yang diulang")]
    [SerializeField, Range(0f, 0.3f)] private float footstepPitchVariation = 0.1f;

    [Tooltip("Jarak waktu antar langkah saat berjalan (detik)")]
    [SerializeField, Min(0.1f)] private float walkStepInterval = 0.45f;

    [Tooltip("Jarak waktu antar langkah saat berlari / menahan tombol Lari (detik)")]
    [SerializeField, Min(0.1f)] private float runStepInterval = 0.3f;

    [Tooltip("Langkah saat berlari dibuat sedikit lebih keras")]
    [SerializeField, Range(1f, 2f)] private float runVolumeMultiplier = 1.15f;

    [Tooltip("Langkah hanya berbunyi jika kecepatan NYATA di atas nilai ini. Menekan tombol ke arah tembok (tidak bergerak) tidak menghasilkan langkah.")]
    [SerializeField, Min(0f)] private float minSpeedForSteps = 0.3f;

    [Tooltip("Centang jika langkah dipicu Animation Event bernama PlayFootstep pada klip animasi jalan (lebih sinkron dengan kaki). Timer otomatis dimatikan.")]
    [SerializeField] private bool useAnimationEvents = false;

    private AudioSource[] footstepSources;
    private int nextFootstepSource = 0;
    private int lastFootstepIndex = -1;
    private AudioClip[] lastFootstepClips;
    private float stepTimer = 0f;

    private FootstepSurface surface;

    private Rigidbody2D rb;
    private Vector2 moveInput;
    private Vector2 lastMoveDir = Vector2.down;
    private bool wasWalking;
    private Animator animator;

    private bool isSprinting;

    // Penalti: tombol Lari tidak berfungsi sementara.
    private float sprintLockedUntil = -1f;
    private float hurtFlashTimer = 0f;
    private SpriteRenderer sprite;
    private Color spriteBaseColor = Color.white;
    private GUIStyle hudStyle;

    public bool IsSprintLocked => Time.time < sprintLockedUntil;
    public float SprintLockRemaining => Mathf.Max(0f, sprintLockedUntil - Time.time);

    /// <summary>Arah hadap terakhir (sama dengan yang dipakai animasi jalan). Dibaca PlayerSweep untuk animasi menyapu.</summary>
    public Vector2 FacingDirection => lastMoveDir;

    // =====================================
    // START
    // =====================================

    private void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();

        SetupFootsteps();

        surface = GetComponent<FootstepSurface>();

        sprite = GetComponentInChildren<SpriteRenderer>();

        if (sprite != null)
            spriteBaseColor = sprite.color;

        if (rb == null)
        {
            Debug.LogError("Rigidbody2D tidak ditemukan!");
        }

        if (animator == null)
        {
            Debug.LogWarning("Animator tidak ditemukan!");
        }
    }

    // =====================================
    // UPDATE
    // =====================================

    private void Update()
    {
        UpdateMovementInput();

        // Periksa apakah tombol Lari (KeyBindings) sedang ditahan dan tidak terkunci akibat gigitan.
        isSprinting = Time.timeScale > 0f &&
                      KeyBindings.IsHeld(GameAction.Run) &&
                      !IsSprintLocked;

        UpdateHurtFlash();

        UpdateFootsteps();
    }

    private void UpdateMovementInput()
    {
        if (Time.timeScale <= 0f)
        {
            moveInput = Vector2.zero;
            return;
        }

        Vector2 input = KeyBindings.Move;

        if (input.sqrMagnitude < 0.01f && Gamepad.current != null)
        {
            Vector2 stick = Gamepad.current.leftStick.ReadValue();
            if (stick.sqrMagnitude > 0.04f)
                input = Vector2.ClampMagnitude(stick, 1f);
        }

        moveInput = input;

        if (animator != null)
        {
            bool isWalking = moveInput.sqrMagnitude > 0.01f;

            if (isWalking)
            {
                lastMoveDir = moveInput;
                animator.SetBool("isWalking", true);
                animator.SetFloat("InputX", moveInput.x);
                animator.SetFloat("InputY", moveInput.y);
            }
            else if (wasWalking)
            {
                animator.SetBool("isWalking", false);
                animator.SetFloat("LastInputX", lastMoveDir.x);
                animator.SetFloat("LastInputY", lastMoveDir.y);
            }

            wasWalking = isWalking;
        }
    }

    // =====================================
    // PENALTI LARI (DIPANGGIL TIKUS)
    // =====================================

    // Tombol Lari tidak berfungsi selama 'seconds'. Gigitan beruntun memperpanjang, tidak menumpuk.
    public void LockSprint(float seconds)
    {
        sprintLockedUntil = Mathf.Max(sprintLockedUntil, Time.time + seconds);
        hurtFlashTimer = hurtFlashDuration;
    }

    // Player berkedip merah sebentar saat digigit.
    private void UpdateHurtFlash()
    {
        if (hurtFlashTimer <= 0f || sprite == null)
            return;

        hurtFlashTimer -= Time.unscaledDeltaTime;

        float k = Mathf.Clamp01(hurtFlashTimer / hurtFlashDuration);

        sprite.color = hurtFlashTimer > 0f
            ? Color.Lerp(spriteBaseColor, new Color(1f, 0.35f, 0.35f), k)
            : spriteBaseColor;
    }

    private void OnGUI()
    {
        if (!showSprintLockHud || !IsSprintLocked)
            return;

        if (hudStyle == null)
        {
            hudStyle = new GUIStyle(GUI.skin.box);
            hudStyle.fontSize = 22;
            hudStyle.fontStyle = FontStyle.Bold;
            hudStyle.alignment = TextAnchor.MiddleCenter;
            hudStyle.normal.textColor = new Color(1f, 0.55f, 0.5f);
        }

        float width = 320f;
        float height = 44f;

        Rect rect = new Rect(
            (Screen.width - width) * 0.5f,
            Screen.height - 130f,
            width,
            height);

        GUI.Box(rect,
            GameSettings.Tr("TIDAK BISA LARI  ", "CAN'T RUN  ") + SprintLockRemaining.ToString("0.0") + "s",
            hudStyle);
    }

    // =====================================
    // FOOTSTEP SFX
    // =====================================

    private void SetupFootsteps()
    {
        footstepSources = new AudioSource[2];

        for (int i = 0; i < footstepSources.Length; i++)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;

            footstepSources[i] = source;
        }
    }

    private void UpdateFootsteps()
    {
        if (useAnimationEvents || rb == null)
            return;

        bool moving =
            moveInput.sqrMagnitude > 0.01f &&
            rb.linearVelocity.magnitude > minSpeedForSteps &&
            Time.timeScale > 0f;

        if (!moving)
        {
            stepTimer = 0f;
            return;
        }

        stepTimer -= Time.deltaTime;

        if (stepTimer <= 0f)
        {
            PlayFootstep();

            stepTimer = isSprinting ? runStepInterval : walkStepInterval;
        }
    }

    public void PlayFootstep()
    {
        if (footstepSources == null)
            return;

        AudioClip[] clips = footstepClips;
        float surfaceVolume = 1f;

        if (surface != null)
        {
            FootstepSurface.Surface found = surface.GetSurface(transform.position);

            if (found != null && found.clips != null && found.clips.Length > 0)
            {
                clips = found.clips;
                surfaceVolume = found.volumeMultiplier;
            }
        }

        if (clips == null || clips.Length == 0)
            return;

        if (clips != lastFootstepClips)
        {
            lastFootstepClips = clips;
            lastFootstepIndex = -1;
        }

        int index = Random.Range(0, clips.Length);

        if (clips.Length > 1)
        {
            index = Random.Range(0, clips.Length - 1);

            if (lastFootstepIndex >= 0 && index >= lastFootstepIndex)
                index++;
        }

        lastFootstepIndex = index;

        AudioClip clip = clips[index];

        if (clip == null)
            return;

        float volume =
            footstepVolume *
            surfaceVolume *
            (isSprinting ? runVolumeMultiplier : 1f) *
            (1f + Random.Range(-footstepVolumeVariation, footstepVolumeVariation));

        AudioSource source = footstepSources[nextFootstepSource];
        nextFootstepSource = (nextFootstepSource + 1) % footstepSources.Length;

        source.pitch = 1f + Random.Range(-footstepPitchVariation, footstepPitchVariation);
        source.PlayOneShot(clip, Mathf.Clamp01(volume));
    }

    // =====================================
    // PHYSICS MOVEMENT
    // =====================================

    private void FixedUpdate()
    {
        if (rb == null)
            return;

        float currentSpeed = isSprinting
            ? runSpeed
            : moveSpeed;

        rb.linearVelocity = moveInput * currentSpeed;
    }

    // Dipertahankan agar event PlayerInput di Inspector tidak error; arah gerak dibaca dari KeyBindings.Move.
    public void Move(InputAction.CallbackContext context)
    {
    }
}