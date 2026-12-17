using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Mengocok posisi Sarang Tikus (RatNest) dan Kotoran (SweepableArea) ke titik-titik
/// yang sudah ditaruh di scene setiap kali game dimulai atau diulang setelah kalah.
/// </summary>
public class DirtRandomizer : MonoBehaviour
{
    [Header("Daftar Titik Lokasi (Parent berisi objek kosong di jalan)")]
    [Tooltip("Buat 1 objek kosong (mis. 'TitikAcak'), lalu isi anak-anaknya di posisi jalan terbuka.")]
    [SerializeField] private Transform spawnPointsParent;

    [Tooltip("Ikut sertakan posisi awal sarang & kotoran yang sudah ada di scene sebagai kandidat titik.")]
    [SerializeField] private bool includeInitialPositions = true;

    [Header("Jumlah Muncul Acak (0 = munculkan semua yang ada di scene)")]
    [Tooltip("Contoh: taruh 10 kotoran di scene, isi 7 di sini agar tiap ronde hanya 7 yang muncul acak.")]
    [SerializeField, Min(0)] private int activeDirtCount = 0;

    [Tooltip("Contoh: taruh 2 sarang di scene, isi 1 di sini agar tiap ronde sarang muncul di lokasi berbeda.")]
    [SerializeField, Min(0)] private int activeNestCount = 0;

    [Header("Jarak Minimal Antar Titik")]
    [SerializeField, Min(0f)] private float minDistanceBetweenPoints = 2f;

    private void Awake()
    {
        RandomizeAll();
    }

    public void RandomizeAll()
    {
        RatNest[] nests = FindObjectsByType<RatNest>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        SweepableArea[] dirts = FindObjectsByType<SweepableArea>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        // 1. Kumpulkan semua titik kandidat
        List<Vector3> points = new List<Vector3>();

        if (spawnPointsParent != null)
        {
            for (int i = 0; i < spawnPointsParent.childCount; i++)
            {
                AddPointIfFarEnough(points, spawnPointsParent.GetChild(i).position);
            }
        }

        if (includeInitialPositions || points.Count == 0)
        {
            for (int i = 0; i < nests.Length; i++)
                AddPointIfFarEnough(points, nests[i].transform.position);

            for (int i = 0; i < dirts.Length; i++)
                AddPointIfFarEnough(points, dirts[i].transform.position);
        }

        // 2. Kocok urutan titik (Fisher-Yates Shuffle)
        for (int i = points.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            Vector3 temp = points[i];
            points[i] = points[j];
            points[j] = temp;
        }

        int pointIndex = 0;

        // 3. Tempatkan Sarang Tikus
        ShuffleArray(nests);
        int targetNests = activeNestCount > 0 ? Mathf.Min(activeNestCount, nests.Length) : nests.Length;

        for (int i = 0; i < nests.Length; i++)
        {
            bool shouldActive = i < targetNests;
            nests[i].gameObject.SetActive(shouldActive);

            if (shouldActive && pointIndex < points.Count)
            {
                Vector3 p = points[pointIndex++];
                nests[i].transform.position = new Vector3(p.x, p.y, 0f);
            }
        }

        // 4. Tempatkan Kotoran
        ShuffleArray(dirts);
        int targetDirts = activeDirtCount > 0 ? Mathf.Min(activeDirtCount, dirts.Length) : dirts.Length;

        for (int i = 0; i < dirts.Length; i++)
        {
            bool shouldActive = i < targetDirts;
            dirts[i].gameObject.SetActive(shouldActive);

            if (shouldActive && pointIndex < points.Count)
            {
                Vector3 p = points[pointIndex++];
                dirts[i].transform.position = new Vector3(p.x, p.y, dirts[i].transform.position.z);
            }
        }
    }

    private void AddPointIfFarEnough(List<Vector3> list, Vector3 pos)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (Vector2.Distance(list[i], pos) < minDistanceBetweenPoints)
                return;
        }
        list.Add(pos);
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
}
