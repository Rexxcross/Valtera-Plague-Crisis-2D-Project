using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tikus pemburu. Selalu mengejar Player (berjalan memutari tembok jika GridPathfinder2D ada),
/// lalu menggigit: Player tidak bisa berlari (Shift) selama beberapa detik. Karena mengikuti
/// Player, tikus bisa dipancing melewati perangkap (Q). Bisa dipukul dengan Spasi (pingsan).
/// Bersuara terus: derap kaki selama bergerak + cicitan acak, makin keras saat dekat.
/// Bisa dipakai juga untuk lalat (centang Ignore Walls).
/// </summary>
public class RatEnemy : MonoBehaviour
{
    public static readonly List<RatEnemy> All = new List<RatEnemy>();

    private enum State { Chasing, Windup, Retreating, Stunned }

    [Header("Mengejar Player")]
    [Tooltip("Lebih lambat dari jalan Player (5) supaya masih bisa dihindari; lari (8) pasti lebih cepat.")]
    [SerializeField, Min(0f)] private float chaseSpeed = 3.2f;
    [Tooltip("Seberapa sering rute dihitung ulang saat terhalang tembok (detik)")]
    [SerializeField, Min(0.1f)] private float repathInterval = 0.35f;
    [Tooltip("Tikus berhenti sedekat ini dari Player agar tidak menumpuk di atasnya")]
    [SerializeField, Min(0f)] private float stopDistance = 0.6f;
    [Tooltip("Jarak antar tikus agar tidak bertumpuk (0 = mati)")]
    [SerializeField, Min(0f)] private float separationRadius = 0.6f;
    [SerializeField] private bool flipWithDirection = true;

    [Header("Serangan (gigitan)")]
    [Tooltip("Jarak mulai menggigit")]
    [SerializeField, Min(0.1f)] private float attackRange = 0.9f;
    [Tooltip("Jeda sebelum gigitan mengenai (tikus memerah). Player sempat menghindar jika menjauh.")]
    [SerializeField, Min(0f)] private float biteWindup = 0.3f;
    [Tooltip("Jarak maksimal gigitan masih mengenai setelah jeda")]
    [SerializeField, Min(0.1f)] private float biteReach = 1.2f;
    [SerializeField, Min(0.5f)] private float attackCooldown = 3f;
    [Tooltip("Lama tombol Shift (lari) tidak berfungsi setelah digigit (detik)")]
    [SerializeField, Min(0f)] private float sprintLockSeconds = 4f;
    [Tooltip("Tikus mundur sebentar setelah menggigit")]
    [SerializeField, Min(0f)] private float retreatTime = 0.7f;
    [Tooltip("Tambahan gauge lokal saat digigit (0 = tidak ada)")]
    [SerializeField, Min(0f)] private float localPenalty = 0f;

    [Header("Dipukul (Spasi)")]
    [SerializeField, Min(0f)] private float stunDuration = 3f;
    [SerializeField, Min(0f)] private float knockbackDistance = 1.5f;

    [Header("Varian")]
    [Tooltip("Centang untuk LALAT: terbang lurus melewati tembok")]
    [SerializeField] private bool ignoreWalls = false;

    [Header("Suara (terus-menerus)")]
    [Tooltip("Derap kaki berulang, berbunyi selama tikus bergerak")]
    [SerializeField] private AudioClip scurryLoopClip;
    [SerializeField, Range(0f, 1f)] private float scurryVolume = 0.35f;
    [Tooltip("Cicitan acak, berbunyi terus tiap beberapa detik")]
    [SerializeField] private AudioClip[] squeakClips;
    [SerializeField, Range(0f, 1f)] private float squeakVolume = 0.5f;
    [SerializeField] private Vector2 squeakInterval = new Vector2(1.5f, 4f);
    [SerializeField] private AudioClip biteClip;
    [SerializeField, Range(0f, 1f)] private float biteVolume = 0.7f;
    [SerializeField] private AudioClip stunClip;
    [Tooltip("Tikus terdengar jika lebih dekat dari jarak ini (unit). Makin dekat makin keras.")]
    [SerializeField, Min(1f)] private float hearDistance = 12f;
    [Tooltip("Jarak kiri-kanan (unit) yang membuat suara sepenuhnya di satu telinga")]
    [SerializeField, Min(1f)] private float panRange = 8f;

    private State state = State.Chasing;
    private float timer;
    private float repathTimer;
    private float nextAttackTime;

    private readonly List<Vector3> path = new List<Vector3>();
    private int pathIndex;

    private Transform player;
    private PlayerMovement playerMovement;
    private ContaminationGaugeManager manager;
    private GridPathfinder2D pathfinder;

    private SpriteRenderer sr;
    private Color baseColor = Color.white;

    private AudioSource loopSource;
    private AudioSource squeakSource;
    private float squeakTimer;
    private int lastSqueakIndex = -1;
    private float lastProximity;
    private Vector3 lastPosition;

    public bool IsStunned => state == State.Stunned;


    // =====================================
    // LIFECYCLE
    // =====================================

    private void Awake()
    {
        loopSource = gameObject.AddComponent<AudioSource>();
        loopSource.clip = scurryLoopClip;
        loopSource.loop = true;
        loopSource.playOnAwake = false;
        loopSource.spatialBlend = 0f; // volume dan posisi kiri-kanan diatur manual
        loopSource.volume = 0f;

        squeakSource = gameObject.AddComponent<AudioSource>();
        squeakSource.playOnAwake = false;
        squeakSource.loop = false;
        squeakSource.spatialBlend = 0f;
    }

    private void OnEnable() { All.Add(this); }

    private void OnDisable() { All.Remove(this); }

    private void Start()
    {
        sr = GetComponentInChildren<SpriteRenderer>();

        if (sr != null)
            baseColor = sr.color;

        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");

        if (playerObject != null)
        {
            player = playerObject.transform;
            playerMovement = playerObject.GetComponentInParent<PlayerMovement>();
        }
        else
        {
            Debug.LogWarning("[RatEnemy] Player dengan tag 'Player' tidak ditemukan.", this);
        }

        manager = FindAnyObjectByType<ContaminationGaugeManager>();

        pathfinder = ignoreWalls ? null : GridPathfinder2D.Instance;

        if (pathfinder == null && !ignoreWalls)
        {
            Debug.LogWarning(
                "[RatEnemy] GridPathfinder2D tidak ditemukan. Tikus mengejar lurus dan menembus tembok.",
                this);
        }

        lastPosition = transform.position;
        nextAttackTime = Time.time + 1f; // tidak langsung menggigit saat muncul

        squeakTimer = Random.Range(0.3f, Mathf.Max(0.4f, squeakInterval.x));
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        switch (state)
        {
            case State.Chasing: UpdateChasing(dt); break;
            case State.Windup: UpdateWindup(dt); break;
            case State.Retreating: UpdateRetreating(dt); break;
            case State.Stunned: UpdateStunned(dt); break;
        }

        UpdateAudio(dt);

        lastPosition = transform.position;
    }


    // =====================================
    // STATE
    // =====================================

    private void UpdateChasing(float dt)
    {
        if (player == null)
            return;

        Vector3 target = player.position;
        float distance = Distance(transform.position, target);

        // Cukup dekat dan gigitan siap: mulai menggigit.
        if (distance <= attackRange && Time.time >= nextAttackTime)
        {
            BeginWindup();
            return;
        }

        if (distance > stopDistance)
        {
            if (pathfinder == null || pathfinder.HasLineOfSight(transform.position, target))
            {
                // Tidak terhalang: kejar lurus.
                MoveTowards(target, chaseSpeed, dt);

                path.Clear();
                pathIndex = 0;
            }
            else
            {
                // Terhalang tembok: ikuti rute A*.
                repathTimer -= dt;

                if (repathTimer <= 0f || pathIndex >= path.Count)
                {
                    repathTimer = repathInterval;
                    SetDestination(target);
                }

                FollowPath(chaseSpeed, dt);
            }
        }

        ApplySeparation(dt);
    }

    private void BeginWindup()
    {
        state = State.Windup;
        timer = biteWindup;

        if (sr != null)
            sr.color = new Color(1f, 0.45f, 0.45f); // memerah: peringatan sebelum menggigit

        PlaySqueak(true);
    }

    private void UpdateWindup(float dt)
    {
        if (player != null)
            Face(player.position);

        timer -= dt;

        if (timer > 0f)
            return;

        RestoreColor();

        // Gigitan hanya mengenai jika Player masih dekat (bisa dihindari).
        if (player != null && Distance(transform.position, player.position) <= biteReach)
            Bite();

        nextAttackTime = Time.time + attackCooldown;

        // Mundur sebentar setelah menggigit.
        state = State.Retreating;
        timer = retreatTime;

        Vector3 threat = player != null ? player.position : transform.position;

        Vector3 goal = pathfinder != null
            ? pathfinder.FindFleePoint(transform.position, threat, 3f)
            : transform.position + (Vector3)((Vector2)(transform.position - threat)).normalized * 3f;

        SetDestination(goal);
    }

    private void UpdateRetreating(float dt)
    {
        timer -= dt;

        bool arrived = FollowPath(chaseSpeed * 1.3f, dt);

        if (arrived || timer <= 0f)
        {
            state = State.Chasing;
            repathTimer = 0f;
        }
    }

    private void UpdateStunned(float dt)
    {
        timer -= dt;

        if (timer <= 0f)
        {
            RestoreColor();

            state = State.Chasing;
            repathTimer = 0f;
        }
    }

    private void Bite()
    {
        if (playerMovement != null)
            playerMovement.LockSprint(sprintLockSeconds);

        if (manager != null && localPenalty > 0f)
            manager.AddContamination(localPenalty);

        if (biteClip != null)
            squeakSource.PlayOneShot(biteClip, biteVolume);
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

        path.Clear();
        pathIndex = 0;

        state = State.Stunned;
        timer = stunDuration;

        if (sr != null)
            sr.color = new Color(0.6f, 0.7f, 1f, 1f);

        if (stunClip != null)
            squeakSource.PlayOneShot(stunClip, squeakVolume * Mathf.Max(0.5f, lastProximity));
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

    // Dorong menjauh dari tikus lain yang terlalu dekat.
    private void ApplySeparation(float dt)
    {
        if (separationRadius <= 0f)
            return;

        Vector2 push = Vector2.zero;

        foreach (RatEnemy other in All)
        {
            if (other == null || other == this)
                continue;

            Vector2 offset = (Vector2)(transform.position - other.transform.position);
            float d = offset.magnitude;

            if (d > 0.0001f && d < separationRadius)
                push += offset / d * (separationRadius - d);
        }

        if (push == Vector2.zero)
            return;

        Vector3 next = transform.position + (Vector3)(push * (3f * dt));

        if (pathfinder == null || !pathfinder.IsReady || pathfinder.IsWalkable(next))
            transform.position = next;
    }


    // =====================================
    // SUARA
    // =====================================

    private void UpdateAudio(float dt)
    {
        bool paused = Time.timeScale == 0f;

        float proximity = 0f;
        float pan = 0f;

        if (player != null)
        {
            float d = Distance(transform.position, player.position);

            proximity = Mathf.Pow(Mathf.Clamp01(1f - d / hearDistance), 1.5f);
            pan = Mathf.Clamp((transform.position.x - player.position.x) / panRange, -1f, 1f);
        }

        lastProximity = proximity;

        loopSource.panStereo = pan;
        squeakSource.panStereo = pan;

        // Derap kaki: berbunyi selama tikus benar-benar bergerak.
        bool moved = (transform.position - lastPosition).sqrMagnitude > 0.000001f;
        bool scurrying = moved && state != State.Stunned && !paused && scurryLoopClip != null;

        float targetVolume = scurrying ? scurryVolume * proximity : 0f;

        loopSource.volume = Mathf.MoveTowards(loopSource.volume, targetVolume, 4f * Time.unscaledDeltaTime);

        if (scurrying && !loopSource.isPlaying)
            loopSource.Play();
        else if (!scurrying && loopSource.isPlaying && loopSource.volume <= 0.001f)
            loopSource.Stop();

        // Cicitan acak terus-menerus.
        if (!paused && state != State.Stunned && squeakClips != null && squeakClips.Length > 0)
        {
            squeakTimer -= dt;

            if (squeakTimer <= 0f)
            {
                PlaySqueak(false);

                float min = Mathf.Max(0.3f, squeakInterval.x);
                float max = Mathf.Max(min, squeakInterval.y);

                squeakTimer = Random.Range(min, max);
            }
        }
    }

    private void PlaySqueak(bool alert)
    {
        if (squeakClips == null || squeakClips.Length == 0)
            return;

        int index = Random.Range(0, squeakClips.Length);

        if (squeakClips.Length > 1)
        {
            index = Random.Range(0, squeakClips.Length - 1);

            if (lastSqueakIndex >= 0 && index >= lastSqueakIndex)
                index++;
        }

        lastSqueakIndex = index;

        AudioClip clip = squeakClips[index];

        if (clip == null)
            return;

        float volume = squeakVolume * (alert ? Mathf.Max(0.6f, lastProximity) : lastProximity);

        if (volume <= 0.01f)
            return;

        squeakSource.pitch = Random.Range(0.92f, 1.1f);
        squeakSource.PlayOneShot(clip, volume);
    }


    // =====================================
    // HELPER
    // =====================================

    private void Face(Vector3 point)
    {
        if (flipWithDirection && sr != null &&
            Mathf.Abs(point.x - transform.position.x) > 0.001f)
        {
            sr.flipX = point.x < transform.position.x;
        }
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
        Gizmos.DrawWireSphere(transform.position, attackRange);

        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireSphere(transform.position, biteReach);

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