using UnityEngine;

/// <summary>
/// Rintangan bergerak bolak-balik (pedagang, gerobak) untuk Sektor 3 - Pasar.
/// Pasang di objek ber-Collider2D non-trigger dengan Rigidbody2D (diatur Kinematic otomatis).
/// Menghalangi Player; tikus mengabaikannya.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class MovingObstacle : MonoBehaviour
{
    [Tooltip("Titik B relatif terhadap posisi awal (titik A)")]
    [SerializeField] private Vector2 offset = new Vector2(6f, 0f);

    [SerializeField, Min(0.1f)] private float speed = 1.5f;
    [SerializeField, Min(0f)] private float waitTime = 1f;

    private Rigidbody2D rb;
    private Vector2 pointA;
    private Vector2 pointB;
    private Vector2 goal;
    private float wait;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
    }

    private void Start()
    {
        pointA = rb.position;
        pointB = pointA + offset;
        goal = pointB;
    }

    private void FixedUpdate()
    {
        if (wait > 0f)
        {
            wait -= Time.fixedDeltaTime;
            return;
        }

        Vector2 next = Vector2.MoveTowards(
            rb.position, goal, speed * Time.fixedDeltaTime);

        rb.MovePosition(next);

        if ((next - goal).sqrMagnitude < 0.0001f)
        {
            goal = (goal == pointB) ? pointA : pointB;
            wait = waitTime;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Vector2 a = Application.isPlaying ? pointA : (Vector2)transform.position;
        Vector2 b = Application.isPlaying ? pointB : a + offset;

        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(a, b);
        Gizmos.DrawWireSphere(a, 0.2f);
        Gizmos.DrawWireSphere(b, 0.2f);
    }
}
