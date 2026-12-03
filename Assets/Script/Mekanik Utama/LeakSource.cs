using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sumber Rembesan (Sektor 2 - Sumur). Terus merembes: tiap beberapa detik ia
/// menaikkan gauge lokal dan mengotori lagi satu area bersih di dekatnya,
/// sampai Player menyegelnya (tahan E lebih lama, diatur di SweepableArea).
/// Pasang di objek yang SUDAH punya SweepableArea (komponen ditambahkan otomatis).
/// </summary>
[RequireComponent(typeof(SweepableArea))]
public class LeakSource : MonoBehaviour
{
    [Header("Rembesan")]
    [SerializeField, Min(1f)] private float leakInterval = 20f;
    [Tooltip("Hanya area dalam jarak ini yang bisa dikotori lagi")]
    [SerializeField, Min(1f)] private float leakRadius = 8f;
    [Tooltip("Tambahan gauge lokal tiap merembes")]
    [SerializeField, Min(0f)] private float localPenalty = 3f;

    [Header("Peringatan & Efek")]
    [Tooltip("Detik sebelum merembes: objek berdenyut")]
    [SerializeField, Min(0f)] private float warningTime = 2.5f;
    [SerializeField, Min(0f)] private float pulseScale = 0.15f;
    [SerializeField] private AudioClip leakSFX;

    private SweepableArea area;
    private ContaminationGaugeManager manager;

    private Vector3 baseScale;
    private float timer;

    private readonly List<SweepableArea> candidates = new List<SweepableArea>();

    private void Awake()
    {
        area = GetComponent<SweepableArea>();

        // Sumber rembesan sendiri tidak boleh dikotori lagi (hanya disegel sekali).
        area.SetRecontaminable(false);

        baseScale = transform.localScale;
    }

    private void Start()
    {
        manager = FindAnyObjectByType<ContaminationGaugeManager>();
    }

    private void Update()
    {
        // Sudah disegel: objek nonaktif, Update berhenti sendiri.
        if (area.IsCleaned)
            return;

        timer += Time.deltaTime;

        float remaining = leakInterval - timer;

        float pulse = remaining <= warningTime
            ? 1f + pulseScale * Mathf.Abs(Mathf.Sin(Time.time * 10f))
            : 1f;

        transform.localScale = baseScale * pulse;

        if (timer >= leakInterval)
        {
            timer = 0f;
            Leak();
        }
    }

    private void Leak()
    {
        candidates.Clear();

        foreach (SweepableArea other in SweepableArea.All)
        {
            if (other == null || other == area)
                continue;

            if (!other.IsCleaned || !other.CanBeRecontaminated)
                continue;

            float distance = Vector2.Distance(
                transform.position, other.transform.position);

            if (distance <= leakRadius)
                candidates.Add(other);
        }

        if (candidates.Count > 0)
            candidates[Random.Range(0, candidates.Count)].Recontaminate();

        if (manager != null)
            manager.AddContamination(localPenalty);

        DustBurst.Spawn(transform.position, new Color(0.35f, 0.8f, 0.9f), 16);

        if (leakSFX != null)
            AudioSource.PlayClipAtPoint(leakSFX, transform.position);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.35f, 0.8f, 0.9f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, leakRadius);
    }
}
