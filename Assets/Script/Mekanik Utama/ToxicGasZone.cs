using UnityEngine;

/// <summary>
/// Zona gas beracun (Sektor 4 - Selokan). Selama Player berada di dalamnya,
/// gauge lokal naik terus. Pasang di objek ber-Collider2D (isTrigger aktif otomatis).
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class ToxicGasZone : MonoBehaviour
{
    [SerializeField, Min(0f)] private float gaugePerSecond = 4f;
    [SerializeField] private string warningHint = "Gas beracun! Menjauhlah dari kabut hijau.";

    [Header("Visual (opsional)")]
    [SerializeField] private SpriteRenderer visual;
    [SerializeField, Range(0f, 1f)] private float pulseAmount = 0.3f;

    private ContaminationGaugeManager manager;
    private Color baseColor = Color.white;
    private bool hinted = false;

    private void Reset()
    {
        Collider2D col = GetComponent<Collider2D>();

        if (col != null)
            col.isTrigger = true;
    }

    private void Awake()
    {
        Collider2D col = GetComponent<Collider2D>();

        if (col != null)
            col.isTrigger = true;
    }

    private void Start()
    {
        manager = FindAnyObjectByType<ContaminationGaugeManager>();

        if (visual == null)
            visual = GetComponentInChildren<SpriteRenderer>();

        if (visual != null)
            baseColor = visual.color;
    }

    private void Update()
    {
        // Kabut berdenyut pelan.
        if (visual != null)
        {
            Color c = baseColor;
            c.a = baseColor.a * (1f - pulseAmount + pulseAmount * Mathf.Sin(Time.time * 2f));
            visual.color = c;
        }
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (manager == null || other.GetComponentInParent<PlayerSweep>() == null)
            return;

        manager.AddContamination(gaugePerSecond * Time.fixedDeltaTime);

        if (!hinted)
        {
            hinted = true;
            TutorialHints.Show(warningHint, 4f);
        }
    }
}
