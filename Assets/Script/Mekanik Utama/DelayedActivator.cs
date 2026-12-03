using System.Collections;
using UnityEngine;

/// <summary>
/// Mengaktifkan objek (mis. tikus) setelah sejumlah debu bersih + jeda waktu.
/// Pasang di objek kosong (BUKAN di objek yang diaktifkan).
/// </summary>
public class DelayedActivator : MonoBehaviour
{
    [SerializeField] private GameObject target;

    [Tooltip("Jumlah debu yang harus bersih sebelum objek muncul")]
    [SerializeField, Min(0)] private int requiredCleaned = 1;

    [SerializeField, Min(0f)] private float delayAfter = 5f;

    [Tooltip("Opsional. Kosongkan jika tutorial dasar sudah menjelaskan tikus.")]
    [SerializeField, TextArea(1, 3)] private string hintMessage = "";

    private void Start()
    {
        if (target == null)
            return;

        target.SetActive(false);

        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        yield return new WaitUntil(
            () => SweepableArea.CleanedCount >= requiredCleaned);

        yield return new WaitForSeconds(delayAfter);

        target.SetActive(true);

        if (!string.IsNullOrEmpty(hintMessage))
            TutorialHints.Show(hintMessage, 5f);
    }
}
