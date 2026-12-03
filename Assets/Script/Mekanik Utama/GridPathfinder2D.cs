using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pathfinding A* di grid 2D (tanpa paket tambahan).
/// Saat game mulai, peta dipindai: sel yang tertutup collider (tembok, rumah, dll.)
/// ditandai terblokir. Tikus memakai FindPath() untuk berjalan memutari rintangan.
/// Pasang di satu objek kosong bernama "Pathfinder" di tiap scene sektor.
/// </summary>
public class GridPathfinder2D : MonoBehaviour
{
    public static GridPathfinder2D Instance { get; private set; }

    [Header("Area Peta")]
    [Tooltip("Collider pembatas peta (mis. MapBounds). Kosong = cari objek bernama MapBounds, atau pakai area manual di bawah.")]
    [SerializeField] private Collider2D boundsCollider;
    [SerializeField] private Vector2 manualMin = new Vector2(-30f, -30f);
    [SerializeField] private Vector2 manualMax = new Vector2(30f, 30f);

    [Header("Grid")]
    [Tooltip("Ukuran satu sel. Kecil = lebih akurat tetapi lebih berat.")]
    [SerializeField, Min(0.1f)] private float cellSize = 0.5f;
    [Tooltip("Radius tubuh tikus. Makin besar, jarak tikus dari tembok makin lebar.")]
    [SerializeField, Min(0f)] private float agentRadius = 0.3f;
    [SerializeField, Min(1000)] private int maxCells = 300000;

    [Header("Rintangan")]
    [Tooltip("Layer yang dianggap rintangan. Biarkan Everything jika ragu.")]
    [SerializeField] private LayerMask obstacleMask = ~0;
    [Tooltip("Collider yang TIDAK dianggap rintangan (mis. collider tanah / pembatas kamera).")]
    [SerializeField] private Collider2D[] ignoredColliders;

    [Header("Debug")]
    [SerializeField] private bool showBlockedCells = true;

    private static readonly int[] DX = { 1, -1, 0, 0, 1, 1, -1, -1 };
    private static readonly int[] DY = { 0, 0, 1, -1, 1, -1, 1, -1 };

    private struct HeapItem
    {
        public int node;
        public float f;
    }

    private bool ready;
    private Vector2 origin;
    private float cs;
    private int cols;
    private int rows;
    private bool[] blocked;

    private float[] gCost;
    private int[] parent;
    private byte[] state; // 0 = belum, 1 = open, 2 = closed

    private readonly List<HeapItem> heap = new List<HeapItem>();
    private readonly List<int> rawPath = new List<int>();

    public bool IsReady => ready;


    // =====================================
    // LIFECYCLE
    // =====================================

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Start()
    {
        StartCoroutine(BakeRoutine());
    }

    private IEnumerator BakeRoutine()
    {
        // Tunggu satu langkah fisika agar collider tilemap sudah terbentuk.
        yield return new WaitForFixedUpdate();

        Physics2D.SyncTransforms();

        Bake();
    }

    /// <summary>Panggil ulang jika ada tembok yang berubah saat permainan berjalan.</summary>
    public void Rebake()
    {
        Bake();
    }


    // =====================================
    // BAKE (PINDAI PETA)
    // =====================================

    private Bounds GetArea()
    {
        if (boundsCollider == null)
        {
            GameObject mapBounds = GameObject.Find("MapBounds");

            if (mapBounds != null)
                boundsCollider = mapBounds.GetComponent<Collider2D>();
        }

        if (boundsCollider != null && boundsCollider.bounds.size.sqrMagnitude > 0.01f)
            return boundsCollider.bounds;

        Vector2 center = (manualMin + manualMax) * 0.5f;
        Vector2 size = manualMax - manualMin;

        return new Bounds(center, size);
    }

    private void Bake()
    {
        Bounds area = GetArea();

        Vector2 size = area.size;

        cs = cellSize;

        if ((size.x / cs) * (size.y / cs) > maxCells)
        {
            cs = Mathf.Sqrt(size.x * size.y / maxCells);

            Debug.LogWarning(
                "[Pathfinder] Peta terlalu besar, ukuran sel dinaikkan ke " +
                cs.ToString("0.00") + ". Kecilkan area atau naikkan Cell Size."
            );
        }

        origin = area.min;
        cols = Mathf.Max(1, Mathf.CeilToInt(size.x / cs));
        rows = Mathf.Max(1, Mathf.CeilToInt(size.y / cs));

        int total = cols * rows;

        blocked = new bool[total];
        gCost = new float[total];
        parent = new int[total];
        state = new byte[total];

        ContactFilter2D filter = new ContactFilter2D();
        filter.useTriggers = false;
        filter.SetLayerMask(obstacleMask);

        Collider2D[] hits = new Collider2D[32];

        int blockedCount = 0;

        for (int y = 0; y < rows; y++)
        {
            for (int x = 0; x < cols; x++)
            {
                Vector2 center = CellCenter2D(x, y);

                int count = Physics2D.OverlapCircle(
                    center, agentRadius, filter, hits);

                bool isBlocked = false;

                for (int i = 0; i < count && !isBlocked; i++)
                {
                    if (IsObstacle(hits[i]))
                        isBlocked = true;
                }

                if (isBlocked)
                {
                    blocked[y * cols + x] = true;
                    blockedCount++;
                }
            }
        }

        ready = true;

        float percent = blockedCount / (float)total * 100f;

        Debug.Log(
            "[Pathfinder] Grid " + cols + "x" + rows +
            ", terblokir " + blockedCount + " (" + percent.ToString("0") + "%)."
        );

        if (percent > 85f)
        {
            Debug.LogWarning(
                "[Pathfinder] Hampir seluruh peta terblokir. Kemungkinan collider " +
                "pembatas peta atau tanah ikut terhitung. Isi 'Bounds Collider' " +
                "atau tambahkan collider itu ke 'Ignored Colliders'."
            );
        }
    }

    private bool IsObstacle(Collider2D c)
    {
        if (c == null || c.isTrigger)
            return false;

        if (c == boundsCollider)
            return false;

        if (ignoredColliders != null &&
            System.Array.IndexOf(ignoredColliders, c) >= 0)
            return false;

        // Benda bergerak (Player, tikus) bukan rintangan permanen.
        if (c.attachedRigidbody != null &&
            c.attachedRigidbody.bodyType != RigidbodyType2D.Static)
            return false;

        if (c.GetComponentInParent<SweepableArea>() != null)
            return false;

        if (c.GetComponentInParent<PowerUpPickup>() != null)
            return false;

        return true;
    }


    // =====================================
    // KONVERSI SEL
    // =====================================

    private Vector2 CellCenter2D(int x, int y)
    {
        return new Vector2(
            origin.x + (x + 0.5f) * cs,
            origin.y + (y + 0.5f) * cs
        );
    }

    private Vector3 CellCenter(int index, float z)
    {
        Vector2 c = CellCenter2D(index % cols, index / cols);

        return new Vector3(c.x, c.y, z);
    }

    private int CellX(float worldX)
    {
        return Mathf.FloorToInt((worldX - origin.x) / cs);
    }

    private int CellY(float worldY)
    {
        return Mathf.FloorToInt((worldY - origin.y) / cs);
    }

    private bool InBounds(int x, int y)
    {
        return x >= 0 && y >= 0 && x < cols && y < rows;
    }

    private bool IsBlocked(Vector2 p)
    {
        int x = CellX(p.x);
        int y = CellY(p.y);

        return !InBounds(x, y) || blocked[y * cols + x];
    }

    public bool IsWalkable(Vector3 world)
    {
        return ready && !IsBlocked(world);
    }

    // Sel bebas terdekat dari (x, y), atau -1 jika tidak ada.
    private int NearestWalkable(int x, int y, int maxRing = 12)
    {
        x = Mathf.Clamp(x, 0, cols - 1);
        y = Mathf.Clamp(y, 0, rows - 1);

        if (!blocked[y * cols + x])
            return y * cols + x;

        int best = -1;
        float bestDist = float.MaxValue;

        for (int r = 1; r <= maxRing; r++)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r)
                        continue;

                    int nx = x + dx;
                    int ny = y + dy;

                    if (!InBounds(nx, ny) || blocked[ny * cols + nx])
                        continue;

                    float d = dx * dx + dy * dy;

                    if (d < bestDist)
                    {
                        bestDist = d;
                        best = ny * cols + nx;
                    }
                }
            }

            if (best >= 0)
                return best;
        }

        return -1;
    }


    // =====================================
    // API UNTUK TIKUS
    // =====================================

    public bool HasLineOfSight(Vector3 a, Vector3 b)
    {
        if (!ready)
            return true;

        Vector2 from = a;
        Vector2 to = b;

        float distance = Vector2.Distance(from, to);

        int steps = Mathf.CeilToInt(distance / (cs * 0.5f));

        for (int k = 1; k < steps; k++)
        {
            Vector2 p = Vector2.Lerp(from, to, k / (float)steps);

            if (IsBlocked(p))
                return false;
        }

        return true;
    }

    public Vector3 RandomWalkablePoint(Vector3 center, float radius)
    {
        if (!ready)
            return center;

        for (int i = 0; i < 20; i++)
        {
            Vector2 p = (Vector2)center + Random.insideUnitCircle * radius;

            if (!IsBlocked(p))
                return new Vector3(p.x, p.y, center.z);
        }

        return center;
    }

    // Titik bebas yang menjauhi 'threat' sejauh kira-kira 'distance'.
    public Vector3 FindFleePoint(Vector3 from, Vector3 threat, float distance)
    {
        if (!ready)
            return from;

        Vector2 away = (Vector2)(from - threat);

        if (away.sqrMagnitude < 0.0001f)
            away = Random.insideUnitCircle;

        away.Normalize();

        Vector3 best = from;
        float bestScore = -1f;

        for (int k = 0; k < 8; k++)
        {
            Vector3 dir = Quaternion.Euler(0f, 0f, k * 45f) * (Vector3)away;

            Vector3 candidate = from + dir * distance;

            candidate = NearestWalkableWorld(candidate);

            if (!IsWalkable(candidate))
                continue;

            float score = Vector2.Distance(candidate, threat);

            if (score > bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        return best;
    }

    public Vector3 NearestWalkableWorld(Vector3 world)
    {
        if (!ready)
            return world;

        int index = NearestWalkable(CellX(world.x), CellY(world.y));

        return index < 0 ? world : CellCenter(index, world.z);
    }

    // Titik tujuan yang aman jika bergerak dari 'from' menuju 'desired'
    // (dipakai untuk terpental tanpa menembus tembok).
    public Vector3 SafePoint(Vector3 from, Vector3 desired)
    {
        if (!ready)
            return desired;

        float[] fractions = { 1f, 0.75f, 0.5f, 0.25f };

        foreach (float f in fractions)
        {
            Vector3 p = Vector3.Lerp(from, desired, f);

            if (!IsBlocked(p) && HasLineOfSight(from, p))
                return p;
        }

        return from;
    }


    // =====================================
    // A*
    // =====================================

    public bool FindPath(Vector3 from, Vector3 to, List<Vector3> result)
    {
        result.Clear();

        if (!ready)
            return false;

        int start = NearestWalkable(CellX(from.x), CellY(from.y));
        int goal = NearestWalkable(CellX(to.x), CellY(to.y));

        if (start < 0 || goal < 0)
            return false;

        if (start == goal)
        {
            result.Add(CellCenter(goal, from.z));
            return true;
        }

        System.Array.Clear(state, 0, state.Length);
        heap.Clear();

        gCost[start] = 0f;
        parent[start] = -1;
        state[start] = 1;

        Push(start, Heuristic(start, goal));

        bool found = false;

        while (heap.Count > 0)
        {
            int current = Pop();

            if (state[current] == 2)
                continue;

            state[current] = 2;

            if (current == goal)
            {
                found = true;
                break;
            }

            int cx = current % cols;
            int cy = current / cols;

            for (int d = 0; d < 8; d++)
            {
                int nx = cx + DX[d];
                int ny = cy + DY[d];

                if (!InBounds(nx, ny))
                    continue;

                int ni = ny * cols + nx;

                if (blocked[ni] || state[ni] == 2)
                    continue;

                bool diagonal = DX[d] != 0 && DY[d] != 0;

                // Jangan memotong sudut tembok.
                if (diagonal &&
                    (blocked[cy * cols + nx] || blocked[ny * cols + cx]))
                    continue;

                float cost = gCost[current] + (diagonal ? 1.4142f : 1f);

                if (state[ni] == 0 || cost < gCost[ni])
                {
                    gCost[ni] = cost;
                    parent[ni] = current;
                    state[ni] = 1;

                    Push(ni, cost + Heuristic(ni, goal));
                }
            }
        }

        if (!found)
            return false;

        // Susun jalur dari tujuan ke awal, lalu balik.
        rawPath.Clear();

        for (int n = goal; n != -1; n = parent[n])
            rawPath.Add(n);

        rawPath.Reverse();

        // Haluskan jalur: lewati titik yang bisa dilihat langsung.
        Vector3 anchor = from;
        int i = 0;

        while (i < rawPath.Count)
        {
            int best = i;
            int last = Mathf.Min(rawPath.Count - 1, i + 40);

            for (int j = last; j > i; j--)
            {
                if (HasLineOfSight(anchor, CellCenter(rawPath[j], from.z)))
                {
                    best = j;
                    break;
                }
            }

            Vector3 p = CellCenter(rawPath[best], from.z);

            result.Add(p);

            anchor = p;
            i = best + 1;
        }

        // Titik terakhir = posisi tujuan sebenarnya jika masih di sel yang sama.
        if (result.Count > 0 &&
            CellX(to.x) == CellX(result[result.Count - 1].x) &&
            CellY(to.y) == CellY(result[result.Count - 1].y))
        {
            result[result.Count - 1] = new Vector3(to.x, to.y, from.z);
        }

        return true;
    }

    private float Heuristic(int a, int b)
    {
        float dx = Mathf.Abs(a % cols - b % cols);
        float dy = Mathf.Abs(a / cols - b / cols);

        return (dx + dy) + (1.4142f - 2f) * Mathf.Min(dx, dy);
    }


    // =====================================
    // BINARY HEAP (ANTREAN PRIORITAS)
    // =====================================

    private void Push(int node, float f)
    {
        heap.Add(new HeapItem { node = node, f = f });

        int i = heap.Count - 1;

        while (i > 0)
        {
            int p = (i - 1) / 2;

            if (heap[p].f <= heap[i].f)
                break;

            HeapItem tmp = heap[p];
            heap[p] = heap[i];
            heap[i] = tmp;

            i = p;
        }
    }

    private int Pop()
    {
        int result = heap[0].node;

        int lastIndex = heap.Count - 1;

        heap[0] = heap[lastIndex];
        heap.RemoveAt(lastIndex);

        int i = 0;
        int count = heap.Count;

        while (true)
        {
            int left = i * 2 + 1;
            int right = left + 1;
            int smallest = i;

            if (left < count && heap[left].f < heap[smallest].f)
                smallest = left;

            if (right < count && heap[right].f < heap[smallest].f)
                smallest = right;

            if (smallest == i)
                break;

            HeapItem tmp = heap[smallest];
            heap[smallest] = heap[i];
            heap[i] = tmp;

            i = smallest;
        }

        return result;
    }


    // =====================================
    // GIZMOS (LIHAT DI SCENE VIEW)
    // =====================================

    private void OnDrawGizmosSelected()
    {
        if (ready)
        {
            Vector3 center = new Vector3(
                origin.x + cols * cs * 0.5f,
                origin.y + rows * cs * 0.5f,
                0f);

            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(center, new Vector3(cols * cs, rows * cs, 0f));

            if (showBlockedCells)
            {
                Gizmos.color = new Color(1f, 0.15f, 0.15f, 0.35f);

                for (int i = 0; i < blocked.Length; i++)
                {
                    if (blocked[i])
                        Gizmos.DrawCube(CellCenter(i, 0f), new Vector3(cs * 0.9f, cs * 0.9f, 0.01f));
                }
            }
        }
        else if (boundsCollider != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(boundsCollider.bounds.center, boundsCollider.bounds.size);
        }
        else
        {
            Vector2 c = (manualMin + manualMax) * 0.5f;
            Vector2 s = manualMax - manualMin;

            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(c, s);
        }
    }
}
