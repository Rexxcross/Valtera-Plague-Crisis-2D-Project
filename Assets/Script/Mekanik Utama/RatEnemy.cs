using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tikus pembawa wabah. Ia mencari area yang SUDAH bersih lalu mengotorinya lagi.
/// Berjalan memutari tembok (butuh GridPathfinder2D di scene; tanpa itu ia berjalan lurus).
/// Kabur jika Player mendekat dan terlihat, dan bisa dipukul (Spasi) agar pingsan.
/// Bisa dipakai juga untuk lalat: kecepatan tinggi, waktu mengotori singkat, penalti kecil.
/// </summary>
public class RatEnemy : MonoBehaviour
{
    public static readonly List<RatEnemy> All = new List<RatEnemy>();

    private enum State { Idle, Hunting, Contaminating, Fleeing, Stunned }

    [Header("Gerakan")]
    [SerializeField, Min(0f)] private float moveSpeed = 2.5f;
    [SerializeField, Min(0f)] private float fleeSpeed = 4.5f;
    [SerializeField, Min(0f)] private float wanderRadius = 3f;
    [SerializeField] private bool flipWithDirection = true;

    [Header("Perilaku")]
    [Tooltip("Tikus kabur jika Player lebih dekat dari jarak ini (dan terlihat)")]
    [SerializeField, Min(0f)] private float fleeRadius = 2f;
    [SerializeField, Min(0f)] private float fleeDuration = 1.5f;
    [SerializeField, Min(0f)] private float fleeDistance = 4f;
    [Tooltip("Jeda sebelum tikus mencari area bersih berikutnya")]
    [SerializeField, Min(0.5f)] private float huntInterval = 6f;

    [Header("Menyebarkan Wabah")]
    [Tooltip("Jarak maksimal ke area agar bisa mengotorinya")]
    [SerializeField, Min(0.1f)] private float contaminateReach = 1f;
    [SerializeField, Min(0f)] private float contaminateTime = 1.5f;
    [SerializeField, Min(0f)] private float localPenalty = 6f;
    [SerializeField, Min(0f)] private float globalPenalty = 1f;

    [Header("Dipukul")]
    [SerializeField, Min(0f)] private float stunDuration = 3f;
    [SerializeField, Min(0f)] private float knockbackDistance = 1.5f;

    [Header("Varian & Suara")]
    [Tooltip("Centang untuk LALAT: terbang lurus melewati tembok")]
    [SerializeField] private bool ignoreWalls = false;
    [SerializeField] private AudioClip squeakSFX;

    private State state = State.Idle;
    private float timer;
    private float huntTimer;
    private float wanderPause;

    private Vector3 home;

    private readonly List<Vector3> path = new List<Vector3>();
    private int pathIndex;

    private readonly List<SweepableArea> candidates = new List<SweepableArea>();

    private SweepableArea target;
    private Transform player;
    private ContaminationGaugeManager manager;
    private GridPathfinder2D pathfinder;

    private SpriteRenderer sr;
    private Color baseColor = Color.white;

    public bool IsStunned => state == State.Stunned;


    // =====================================
    // LIFECYCLE
    // =====================================

    private void OnEnable() { All.Add(this); }

    private void OnDisable() { All.Remove(this); }

    private void Start()
    {
        home = transform.position;

        sr = GetComponentInChildren<SpriteRenderer>();

        if (sr != null)
            baseColor = sr.color;

        GameObject playerObject =
            GameObject.FindGameObjectWithTag("Player");

        if (playerObject != null)
            player = playerObject.transform;

        manager = FindAnyObjectByType<ContaminationGaugeManager>();

        pathfinder = ignoreWalls ? null : GridPathfinder2D.Instance;

        if (pathfinder == null && !ignoreWalls)
        {
            Debug.LogWarning(
                "[RatEnemy] GridPathfinder2D tidak ditemukan di scene. " +
                "Tikus akan berjalan lurus dan menembus tembok.",
                this
            );
        }

        huntTimer = Random.Range(huntInterval * 0.5f, huntInterval);

        PickWanderPoint();
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        switch (state)
        {
            case State.Idle: UpdateIdle(dt); break;
            case State.Hunting: UpdateHunting(dt); break;
            case State.Contaminating: UpdateContaminating(dt); break;
            case State.Fleeing: UpdateFleeing(dt); break;
            case State.Stunned: UpdateStunned(dt); break;
        }
    }


    // =====================================
    // STATE
    // =====================================

    private void UpdateIdle(float dt)
    {
        // Tunggu sampai peta selesai dipindai.
        if (pathfinder != null && !pathfinder.IsReady)
            return;

        // Berkeliaran santai di sekitar titik awal.
        if (wanderPause > 0f)
        {
            wanderPause -= dt;
        }
        else if (FollowPath(moveSpeed * 0.5f, dt))
        {
            wanderPause = Random.Range(0.5f, 2f);
            PickWanderPoint();
        }

        huntTimer -= dt;

        if (huntTimer <= 0f)
        {
            if (!TryStartHunt())
                huntTimer = 2f; // belum ada area bersih yang terjangkau.
        }
    }

    private void UpdateHunting(float dt)
    {
        if (target == null || !target.IsCleaned)
        {
            ResetToIdle(2f);
            return;
        }

        if (PlayerTooClose())
        {
            StartFlee();
            return;
        }

        if (FollowPath(moveSpeed, dt))
        {
            if (Distance(transform.position, target.transform.position)
                <= contaminateReach)
            {
                state = State.Contaminating;
                timer = contaminateTime;
            }
            else
            {
                // Area tidak terjangkau sepenuhnya, coba lagi nanti.
                ResetToIdle(3f);
            }
        }
    }

    private void UpdateContaminating(float dt)
    {
        if (target == null || !target.IsCleaned)
        {
            ResetToIdle(2f);
            return;
        }

        // Player mendekat = rencana tikus digagalkan.
        if (PlayerTooClose())
        {
            StartFlee();
            return;
        }

        timer -= dt;

        // Berkedip saat sedang mengotori.
        if (sr != null)
        {
            float blink = 0.5f + 0.5f * Mathf.Sin(Time.time * 18f);

            sr.color = Color.Lerp(
                baseColor, new Color(0.6f, 1f, 0.4f, 1f), blink);
        }

        if (timer <= 0f)
        {
            if (target.Recontaminate() && manager != null)
                manager.AddContamination(localPenalty, globalPenalty);

            RestoreColor();
            ResetToIdle(huntInterval);
        }
    }

    private void UpdateFleeing(float dt)
    {
        timer -= dt;

        bool arrived = FollowPath(fleeSpeed, dt);

        if (arrived || timer <= 0f)
            ResetToIdle(huntInterval * 0.5f);
    }

    private void UpdateStunned(float dt)
    {
        timer -= dt;

        if (timer <= 0f)
        {
            RestoreColor();
            ResetToIdle(huntInterval);
        }
    }


    // =====================================
    // AKSI
    // =====================================

    private bool TryStartHunt()
    {
        candidates.Clear();

        foreach (SweepableArea area in SweepableArea.All)
        {
            if (area == null || !area.IsCleaned || !area.CanBeRecontaminated)
                continue;

            if (IsTargetedByOtherRat(area))
                continue;

            candidates.Add(area);
        }

        if (candidates.Count == 0)
            return false;

        // Urutkan dari yang terdekat.
        Vector3 pos = transform.position;

        candidates.Sort((a, b) =>
            Distance(pos, a.transform.position)
                .CompareTo(Distance(pos, b.transform.position)));

        // Coba beberapa area terdekat sampai ada yang bisa dicapai.
        int attempts = Mathf.Min(3, candidates.Count);

        for (int i = 0; i < attempts; i++)
        {
            if (SetDestination(candidates[i].transform.position))
            {
                target = candidates[i];
                state = State.Hunting;

                return true;
            }
        }

        return false;
    }

    private bool IsTargetedByOtherRat(SweepableArea area)
    {
        foreach (RatEnemy rat in All)
        {
            if (rat != this && rat.target == area)
                return true;
        }

        return false;
    }

    private void StartFlee()
    {
        target = null;
        state = State.Fleeing;
        timer = fleeDuration;

        PlaySqueak();

        RestoreColor();

        Vector3 threat = player != null ? player.position : transform.position;

        Vector3 goal;

        if (pathfinder != null)
        {
            goal = pathfinder.FindFleePoint(
                transform.position, threat, fleeDistance);
        }
        else
        {
            Vector2 away = (Vector2)(transform.position - threat);

            if (away.sqrMagnitude < 0.0001f)
                away = Random.insideUnitCircle;

            goal = transform.position + (Vector3)(away.normalized * fleeDistance);
        }

        SetDestination(goal);
    }

    // Dipanggil PlayerBroomSwing saat Player memukul.
    public void Stun(Vector2 hitOrigin)
    {
        Vector2 direction = (Vector2)transform.position - hitOrigin;

        if (direction.sqrMagnitude < 0.0001f)
            direction = Vector2.up;

        direction.Normalize();

        Vector3 desired =
            transform.position + (Vector3)(direction * knockbackDistance);

        // Terpental, tetapi tidak menembus tembok.
        transform.position = pathfinder != null
            ? pathfinder.SafePoint(transform.position, desired)
            : desired;

        target = null;
        path.Clear();
        pathIndex = 0;

        state = State.Stunned;
        timer = stunDuration;

        PlaySqueak();

        if (sr != null)
            sr.color = new Color(0.6f, 0.7f, 1f, 1f);
    }

    private void PlaySqueak()
    {
        if (squeakSFX != null)
            AudioSource.PlayClipAtPoint(squeakSFX, transform.position);
    }

    private void ResetToIdle(float nextHuntDelay)
    {
        target = null;
        state = State.Idle;
        huntTimer = nextHuntDelay;

        RestoreColor();
        PickWanderPoint();
    }


    // =====================================
    // PATHFINDING
    // =====================================

    // Susun jalur ke 'goal'. False jika tidak ada jalur.
    private bool SetDestination(Vector3 goal)
    {
        path.Clear();
        pathIndex = 0;

        if (pathfinder == null)
        {
            path.Add(goal); // tanpa pathfinder: jalan lurus.
            return true;
        }

        return pathfinder.FindPath(transform.position, goal, path);
    }

    // Ikuti jalur. True jika sudah sampai di titik terakhir.
    private bool FollowPath(float speed, float dt)
    {
        if (pathIndex >= path.Count)
            return true;

        Vector3 waypoint = path[pathIndex];

        MoveTowards(waypoint, speed, dt);

        if (Distance(transform.position, waypoint) < 0.08f)
            pathIndex++;

        return pathIndex >= path.Count;
    }

    private void PickWanderPoint()
    {
        Vector3 goal = pathfinder != null
            ? pathfinder.RandomWalkablePoint(home, wanderRadius)
            : home + (Vector3)(Random.insideUnitCircle * wanderRadius);

        SetDestination(goal);
    }


    // =====================================
    // HELPER
    // =====================================

    private bool PlayerTooClose()
    {
        if (player == null)
            return false;

        if (Distance(transform.position, player.position) >= fleeRadius)
            return false;

        // Tembok menghalangi pandangan: tikus tidak "melihat" Player di balik tembok.
        return pathfinder == null ||
            pathfinder.HasLineOfSight(transform.position, player.position);
    }

    private void MoveTowards(Vector3 goal, float speed, float dt)
    {
        Vector3 from = transform.position;

        Vector3 to = Vector3.MoveTowards(
            from,
            new Vector3(goal.x, goal.y, from.z),
            speed * dt
        );

        if (flipWithDirection && sr != null &&
            Mathf.Abs(to.x - from.x) > 0.001f)
        {
            sr.flipX = to.x < from.x;
        }

        transform.position = to;
    }

    private void RestoreColor()
    {
        if (sr != null)
            sr.color = baseColor;
    }

    private static float Distance(Vector3 a, Vector3 b)
    {
        return ((Vector2)a - (Vector2)b).magnitude;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, fleeRadius);

        // Jalur yang sedang ditempuh.
        Gizmos.color = Color.cyan;

        Vector3 previous = transform.position;

        for (int i = pathIndex; i < path.Count; i++)
        {
            Gizmos.DrawLine(previous, path[i]);
            previous = path[i];
        }
    }
}