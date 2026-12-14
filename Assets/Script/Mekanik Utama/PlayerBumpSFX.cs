using UnityEngine;

/// <summary>
/// SFX "kebentur" saat Player menabrak lingkungan (rumah, tembok, objek) dan ujung peta.
/// Tidak berbunyi untuk tikus, item, atau debu. Pasang di objek Player
/// (yang punya Rigidbody2D dan Collider2D non-trigger).
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class PlayerBumpSFX : MonoBehaviour
{
    [Header("Suara")]
    [Tooltip("Isi 1-3 klip pendek. Jika lebih dari satu, dipilih acak agar tidak monoton.")]
    [SerializeField] private AudioClip[] bumpClips;
    [SerializeField, Range(0f, 1f)] private float volume = 0.7f;
    [SerializeField, Range(0f, 0.3f)] private float pitchVariation = 0.08f;

    [Header("Kapan berbunyi")]
    [Tooltip("Kecepatan benturan minimal. Mencegah bunyi saat hanya menyenggol pelan.")]
    [SerializeField, Min(0f)] private float minImpactSpeed = 1.5f;

    [Tooltip("Kecepatan benturan yang dianggap kuat (volume penuh)")]
    [SerializeField, Min(0.1f)] private float fullVolumeSpeed = 6f;

    [Tooltip("Jeda minimal antar bunyi benturan (detik). Naikkan jika masih terlalu sering.")]
    [SerializeField, Min(0f)] private float bumpDelay = 0.9f;

    [Tooltip("Hanya layer ini yang menimbulkan bunyi. Everything = semua rintangan.")]
    [SerializeField] private LayerMask environmentLayers = ~0;

    [Header("Debug")]
    [Tooltip("Tulis di Console apa yang ditabrak dan alasan bunyi tidak keluar")]
    [SerializeField] private bool logCollisions = false;

    private AudioSource source;
    private float nextAllowedTime = 0f;

    private void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f; // 2D: selalu terdengar jelas
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (Time.timeScale == 0f)
            return;

        float speed = collision.relativeVelocity.magnitude;

        string reason = Evaluate(collision, speed);

        if (logCollisions)
        {
            Debug.Log(
                "[Bump] " + collision.collider.name +
                " | kecepatan " + speed.ToString("0.0") +
                " | " + (reason == null ? "BERBUNYI" : "dilewati: " + reason));
        }

        if (reason != null)
            return;

        nextAllowedTime = Time.time + bumpDelay;

        AudioClip clip = bumpClips[Random.Range(0, bumpClips.Length)];

        float strength = Mathf.Clamp01(speed / fullVolumeSpeed);

        source.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        source.PlayOneShot(clip, volume * Mathf.Lerp(0.5f, 1f, strength));
    }

    // Mengembalikan null jika harus berbunyi, atau alasan jika dilewati.
    private string Evaluate(Collision2D collision, float speed)
    {
        if (bumpClips == null || bumpClips.Length == 0)
            return "Bump Clips kosong";

        for (int i = 0; i < bumpClips.Length; i++)
        {
            if (bumpClips[i] == null)
                return "ada elemen Bump Clips yang kosong";
        }

        if (Time.time < nextAllowedTime)
            return "cooldown";

        Collider2D other = collision.collider;

        if (other == null || other.isTrigger)
            return "trigger";

        if (((1 << other.gameObject.layer) & environmentLayers.value) == 0)
            return "layer tidak termasuk Environment Layers";

        // Benda dinamis lain (karakter) bukan lingkungan.
        if (collision.rigidbody != null &&
            collision.rigidbody.bodyType == RigidbodyType2D.Dynamic)
            return "benda dinamis";

        if (other.GetComponentInParent<RatEnemy>() != null)
            return "tikus";

        if (other.GetComponentInParent<PowerUpPickup>() != null)
            return "item";

        if (other.GetComponentInParent<SweepableArea>() != null)
            return "debu";

        if (speed < minImpactSpeed)
            return "terlalu pelan";

        return null;
    }
}