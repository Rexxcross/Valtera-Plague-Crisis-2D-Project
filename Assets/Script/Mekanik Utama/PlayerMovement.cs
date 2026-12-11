using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMovement : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float runSpeed = 8f;

    [Header("Footstep SFX")]
    [Tooltip("Isi 1-4 klip langkah pendek. Dipilih acak dan tidak mengulang klip yang sama berturut-turut.")]
    [SerializeField] private AudioClip[] footstepClips;

    [SerializeField, Range(0f, 1f)] private float footstepVolume = 0.5f;

    [Tooltip("Variasi volume acak agar tiap langkah sedikit berbeda")]
    [SerializeField, Range(0f, 0.3f)] private float footstepVolumeVariation = 0.15f;

    [Tooltip("Variasi nada acak agar tidak terdengar seperti rekaman yang diulang")]
    [SerializeField, Range(0f, 0.3f)] private float footstepPitchVariation = 0.1f;

    [Tooltip("Jarak waktu antar langkah saat berjalan (detik)")]
    [SerializeField, Min(0.1f)] private float walkStepInterval = 0.45f;

    [Tooltip("Jarak waktu antar langkah saat berlari / menahan Shift (detik)")]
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
    private float stepTimer = 0f;

    private Rigidbody2D rb;
    private Vector2 moveInput;
    private Animator animator;

    private bool isSprinting;

    // =====================================
    // START
    // =====================================

    private void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();

        SetupFootsteps();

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
        // Periksa apakah tombol Shift sedang ditahan.
        if (Keyboard.current != null)
        {
            isSprinting =
                Keyboard.current.leftShiftKey.isPressed ||
                Keyboard.current.rightShiftKey.isPressed;
        }
        else
        {
            isSprinting = false;
        }

        UpdateFootsteps();
    }

    // =====================================
    // FOOTSTEP SFX
    // =====================================

    // Dua AudioSource bergantian (kiri-kanan) agar langkah beruntun tidak
    // saling memotong dan perubahan pitch tidak mengganggu langkah sebelumnya.
    private void SetupFootsteps()
    {
        footstepSources = new AudioSource[2];

        for (int i = 0; i < footstepSources.Length; i++)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f; // 2D: selalu terdengar jelas

            footstepSources[i] = source;
        }
    }

    private void UpdateFootsteps()
    {
        if (useAnimationEvents ||
            rb == null ||
            footstepClips == null ||
            footstepClips.Length == 0)
            return;

        // Bergerak = ada input DAN benar-benar berpindah (bukan menabrak tembok).
        bool moving =
            moveInput.sqrMagnitude > 0.01f &&
            rb.linearVelocity.magnitude > minSpeedForSteps &&
            Time.timeScale > 0f;

        if (!moving)
        {
            // Langkah pertama langsung berbunyi saat mulai bergerak lagi.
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

    // Public agar bisa dipanggil Animation Event (nama event: PlayFootstep).
    public void PlayFootstep()
    {
        if (footstepSources == null ||
            footstepClips == null ||
            footstepClips.Length == 0)
            return;

        // Pilih klip acak yang berbeda dari klip sebelumnya.
        int index = Random.Range(0, footstepClips.Length);

        if (footstepClips.Length > 1)
        {
            index = Random.Range(0, footstepClips.Length - 1);

            if (lastFootstepIndex >= 0 && index >= lastFootstepIndex)
                index++;
        }

        lastFootstepIndex = index;

        AudioClip clip = footstepClips[index];

        if (clip == null)
            return;

        float volume =
            footstepVolume *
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

        // Tentukan kecepatan Player.
        float currentSpeed = isSprinting
            ? runSpeed
            : moveSpeed;

        // Terapkan pergerakan.
        rb.linearVelocity = moveInput * currentSpeed;
    }

    // =====================================
    // INPUT MOVEMENT
    // =====================================

    public void Move(InputAction.CallbackContext context)
    {
        if (context.canceled)
        {
            if (animator != null)
            {
                animator.SetBool("isWalking", false);

                animator.SetFloat("LastInputX", moveInput.x);
                animator.SetFloat("LastInputY", moveInput.y);
            }

            moveInput = Vector2.zero;
            return;
        }

        // Ambil input arah pergerakan.
        moveInput = Vector2.ClampMagnitude(
            context.ReadValue<Vector2>(),
            1f
        );

        if (animator != null)
        {
            bool isWalking = moveInput.sqrMagnitude > 0.01f;

            animator.SetBool("isWalking", isWalking);

            animator.SetFloat("InputX", moveInput.x);
            animator.SetFloat("InputY", moveInput.y);
        }
    }
}