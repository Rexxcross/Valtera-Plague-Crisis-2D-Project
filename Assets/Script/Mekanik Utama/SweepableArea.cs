using System.Collections.Generic;
using UnityEngine;

public class SweepableArea : MonoBehaviour
{
    // Daftar semua area kotor di scene (termasuk yang sudah bersih / nonaktif).
    public static readonly List<SweepableArea> All = new List<SweepableArea>();

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic()
    {
        All.Clear();
    }

    public static int TotalCount => All.Count;

    public static int CleanedCount
    {
        get
        {
            int count = 0;

            foreach (SweepableArea area in All)
            {
                if (area != null && area.IsCleaned)
                    count++;
            }

            return count;
        }
    }

    [Header("Pembersihan")]
    [SerializeField, Min(0.1f)]
    private float secondsToClean = 2f;

    [Tooltip("Pengali pengurangan gauge saat bersih. Debu besar = angka lebih besar.")]
    [SerializeField, Min(0.1f)]
    private float rewardMultiplier = 1f;

    [Tooltip("Matikan untuk sumber rembesan: tidak bisa dikotori lagi oleh tikus / gelombang.")]
    [SerializeField]
    private bool canBeRecontaminated = true;

    [Header("Efek Visual")]
    [Tooltip("Transparansi terendah saat hampir bersih (1 = tidak memudar)")]
    [SerializeField, Range(0f, 1f)]
    private float minAlpha = 0.3f;

    [SerializeField] private bool spawnDustBurst = true;

    private float sweepTime = 0f;
    private bool isCleaned = false;

    private SpriteRenderer[] renderers;
    private Color[] baseColors;

    public bool IsCleaned => isCleaned;
    public float RewardMultiplier => rewardMultiplier;
    public bool CanBeRecontaminated => canBeRecontaminated;

    public float Progress01 =>
        isCleaned ? 1f :
        Mathf.Clamp01(sweepTime / secondsToClean);

    public void SetRecontaminable(bool value)
    {
        canBeRecontaminated = value;
    }

    private void Awake()
    {
        All.Add(this);

        renderers = GetComponentsInChildren<SpriteRenderer>();
        baseColors = new Color[renderers.Length];

        for (int i = 0; i < renderers.Length; i++)
            baseColors[i] = renderers[i].color;
    }

    private void OnDestroy()
    {
        All.Remove(this);
    }

    public bool Sweep(float deltaTime)
    {
        if (isCleaned)
            return false;

        sweepTime += deltaTime;

        ApplyVisual(Progress01);

        if (sweepTime >= secondsToClean)
        {
            isCleaned = true;

            if (spawnDustBurst)
            {
                Color burst = baseColors != null && baseColors.Length > 0
                    ? baseColors[0]
                    : new Color(0.6f, 0.5f, 0.35f);

                burst.a = 1f;

                DustBurst.Spawn(transform.position, burst, 14);
            }

            // Hilangkan debu ketika sudah 100%.
            gameObject.SetActive(false);

            return true;
        }

        return false;
    }

    public void CancelSweep()
    {
        if (!isCleaned)
        {
            // Reset jika tombol E dilepas.
            sweepTime = 0f;
            ApplyVisual(0f);
        }
    }

    // Dipanggil tikus / gelombang wabah: area yang sudah bersih kotor lagi.
    public bool Recontaminate()
    {
        if (!isCleaned || !canBeRecontaminated)
            return false;

        isCleaned = false;
        sweepTime = 0f;

        ApplyVisual(0f);

        gameObject.SetActive(true);

        if (spawnDustBurst)
            DustBurst.Spawn(transform.position, new Color(0.55f, 0.9f, 0.3f), 10);

        return true;
    }

    // Debu memudar saat disapu, kembali normal jika dibatalkan.
    private void ApplyVisual(float progress)
    {
        if (renderers == null)
            return;

        float alpha = Mathf.Lerp(1f, minAlpha, progress);

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null)
                continue;

            Color c = baseColors[i];
            c.a = baseColors[i].a * alpha;
            renderers[i].color = c;
        }
    }
}