using UnityEngine;

/// <summary>
/// Zona pemicu petunjuk: saat Player masuk, pesan tampil di bawah layar.
/// Pasang di objek dengan Collider2D (isTrigger aktif otomatis).
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class TutorialHintZone : MonoBehaviour
{
    [SerializeField, TextArea(2, 4)] private string message = "Petunjuk di sini.";
    [SerializeField, Min(0.5f)] private float duration = 5f;
    [Tooltip("Tampil hanya sekali")]
    [SerializeField] private bool once = true;

    private bool shown = false;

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

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (shown && once)
            return;

        if (other.GetComponentInParent<PlayerSweep>() == null)
            return;

        shown = true;

        TutorialHints.Show(message, duration);
    }
}
