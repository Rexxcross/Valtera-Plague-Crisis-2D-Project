using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Mengocok posisi Kotoran (SweepableArea) ke semua titik acak (ikon ungu) di scene
/// setiap kali game dimulai atau diulang setelah kalah.
/// Sarang Tikus (RatNest) dan Sumber Rembesan (LeakSource) tidak ikut diacak.
/// </summary>
public class DirtRandomizer : MonoBehaviour
{
    [Header("Daftar Titik Lokasi")]
    [Tooltip("Opsional: seret objek induk (mis. 'TitikAcak') jika titik-titik dijadikan child di dalamnya.")]
    [SerializeField] private Transform spawnPointsParent;

    [Tooltip("Otomatis cari semua objek di scene yang namanya diawali kata ini (mis. 'Titik') walau tidak berada di dalam parent.")]
    [SerializeField] private string autoFindNamePrefix = "Titik";

    [Tooltip("Opsional: daftar titik tambahan manual.")]
    [SerializeField] private List<Transform> extraSpawnPoints = new List<Transform>();

    [Tooltip("Matikan agar kotoran SELALU pindah ke titik ungu (tidak balik ke posisi asal).")]
    [SerializeField] private bool includeInitialPositions = false;

    [Header("Jumlah Kotoran Muncul Acak (0 = munculkan semua yang ada di scene)")]
    [SerializeField, Min(0)] private int activeDirtCount = 0;

    [Header("Filter Jarak & Debug")]
    [SerializeField, Min(0f)] private float minDistanceBetweenPoints = 0.8f;
    [SerializeField] private bool logRandomResult = true;

    private static string lastLayoutSignature = "";

    private void Awake()
    {
        RandomizeAll();
    }

    [ContextMenu("Tes Acak Sekarang")]
    public void RandomizeAll()
    {
        RatNest[] nests = FindObjectsByType<RatNest>(FindObjectsInactive.Exclude);
        LeakSource[] leaks = FindObjectsByType<LeakSource>(FindObjectsInactive.Exclude);
        SweepableArea[] allSweepables = FindObjectsByType<SweepableArea>(FindObjectsInactive.Include);

        // Kecualikan LeakSource agar posisi aslinya tetap dan tidak ikut dinonaktifkan.
        List<SweepableArea> filteredDirts = new List<SweepableArea>(allSweepables.Length);
        for (int i = 0; i < allSweepables.Length; i++)
        {
            SweepableArea area = allSweepables[i];
            if (area == null || area.GetComponentInParent<LeakSource>() != null)
                continue;

            filteredDirts.Add(area);
        }

        SweepableArea[] dirts = filteredDirts.ToArray();

        List<Vector3> points = CollectCandidatePoints(nests, leaks, dirts);

        if (points.Count == 0)
        {
            Debug.LogWarning("[DirtRandomizer] Tidak ada titik acak yang ditemukan! Pastikan objek titik diberi nama berawalan 'Titik' atau dimasukkan ke dalam Spawn Points Parent.", this);
            return;
        }

        List<Vector3> chosenPoints = new List<Vector3>(points);
        SweepableArea[] shuffledDirts = (SweepableArea[])dirts.Clone();

        int targetDirts = activeDirtCount > 0 ? Mathf.Min(activeDirtCount, shuffledDirts.Length) : shuffledDirts.Length;

        string signature = "";

        for (int attempt = 0; attempt < 12; attempt++)
        {
            ShuffleList(chosenPoints);
            ShuffleArray(shuffledDirts);

            signature = BuildSignature(chosenPoints, shuffledDirts, targetDirts);
            if (signature != lastLayoutSignature || points.Count <= 1)
                break;
        }

        lastLayoutSignature = signature;

        int pointIndex = 0;

        // Tempatkan Kotoran saja (RatNest & LeakSource dibiarkan tetap di posisi aslinya)
        for (int i = 0; i < shuffledDirts.Length; i++)
        {
            bool shouldActive = i < targetDirts;
            shuffledDirts[i].gameObject.SetActive(shouldActive);

            if (shouldActive && pointIndex < chosenPoints.Count)
            {
                Vector3 p = chosenPoints[pointIndex++];
                shuffledDirts[i].transform.position = new Vector3(p.x, p.y, shuffledDirts[i].transform.position.z);
            }
        }

        if (logRandomResult)
        {
            Debug.Log($"[DirtRandomizer] Berhasil mengacak {targetDirts} kotoran ke {points.Count} titik acak (sarang & sumber rembesan tetap di posisinya).", this);
        }
    }

    private List<Vector3> CollectCandidatePoints(RatNest[] nests, LeakSource[] leaks, SweepableArea[] dirts)
    {
        List<Vector3> points = new List<Vector3>();

        // 1. Ambil semua child dari Spawn Points Parent (atau child dari objek ini sendiri).
        Transform parent = spawnPointsParent != null ? spawnPointsParent : transform;
        if (parent != null)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (IsValidPointTransform(child))
                    AddPointIfValid(points, nests, leaks, child.position);
            }
        }

        // 2. Otomatis cari semua objek aktif di scene yang namanya diawali 'Titik' (walau sejajar di luar parent).
        if (!string.IsNullOrWhiteSpace(autoFindNamePrefix))
        {
            string prefix = autoFindNamePrefix.Trim();
            Transform[] allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Exclude);

            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (!IsValidPointTransform(t))
                    continue;

                if (t.childCount > 0)
                    continue;

                if (t.name.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase))
                    AddPointIfValid(points, nests, leaks, t.position);
            }
        }

        // 3. Titik tambahan dari list Inspector.
        if (extraSpawnPoints != null)
        {
            for (int i = 0; i < extraSpawnPoints.Count; i++)
            {
                if (IsValidPointTransform(extraSpawnPoints[i]))
                    AddPointIfValid(points, nests, leaks, extraSpawnPoints[i].position);
            }
        }

        // 4. Posisi awal kotoran (hanya dipakai jika dicentang atau tidak ada titik sama sekali).
        if (includeInitialPositions || points.Count == 0)
        {
            for (int i = 0; i < dirts.Length; i++)
            {
                if (dirts[i] != null)
                    AddPointIfValid(points, nests, leaks, dirts[i].transform.position);
            }
        }

        return points;
    }

    private static string BuildSignature(
        List<Vector3> pts,
        SweepableArea[] dirts, int dirtCount)
    {
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        int idx = 0;

        for (int i = 0; i < dirtCount && idx < pts.Count; i++, idx++)
            sb.Append("D:").Append(dirts[i].name).Append('@').Append(pts[idx].ToString("F1")).Append(';');

        return sb.ToString();
    }

    private static bool IsValidPointTransform(Transform t)
    {
        if (t == null || !t.gameObject.activeInHierarchy)
            return false;

        if (t.GetComponent<RatNest>() != null ||
            t.GetComponent<LeakSource>() != null ||
            t.GetComponent<SweepableArea>() != null)
            return false;

        return true;
    }

    private void AddPointIfValid(List<Vector3> list, RatNest[] nests, LeakSource[] leaks, Vector3 pos)
    {
        // Hindari titik yang terlalu dekat dengan Sarang Tikus tetap
        if (nests != null)
        {
            for (int i = 0; i < nests.Length; i++)
            {
                if (nests[i] != null && Vector2.Distance(nests[i].transform.position, pos) < minDistanceBetweenPoints)
                    return;
            }
        }

        // Hindari titik yang terlalu dekat dengan Sumber Rembesan tetap
        if (leaks != null)
        {
            for (int i = 0; i < leaks.Length; i++)
            {
                if (leaks[i] != null && Vector2.Distance(leaks[i].transform.position, pos) < minDistanceBetweenPoints)
                    return;
            }
        }

        for (int i = 0; i < list.Count; i++)
        {
            if (Vector2.Distance(list[i], pos) < minDistanceBetweenPoints)
                return;
        }

        list.Add(pos);
    }

    private static void ShuffleList<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            T temp = list[i];
            list[i] = list[j];
            list[j] = temp;
        }
    }

    private static void ShuffleArray<T>(T[] array)
    {
        for (int i = array.Length - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            T temp = array[i];
            array[i] = array[j];
            array[j] = temp;
        }
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.9f);

        Transform parent = spawnPointsParent != null ? spawnPointsParent : transform;
        if (parent != null)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (IsValidPointTransform(child))
                    Gizmos.DrawWireSphere(child.position, 0.4f);
            }
        }

        if (!string.IsNullOrWhiteSpace(autoFindNamePrefix))
        {
            string prefix = autoFindNamePrefix.Trim();
            Transform[] allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Exclude);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (IsValidPointTransform(t) && t.childCount == 0 &&
                    t.name.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase))
                {
                    Gizmos.DrawWireSphere(t.position, 0.4f);
                }
            }
        }
    }
}
