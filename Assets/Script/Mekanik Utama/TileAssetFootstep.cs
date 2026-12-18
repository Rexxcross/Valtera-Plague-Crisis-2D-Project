using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Skrip baru khusus SFX langkah kaki berdasarkan aset Tile (TileBase) yang diinjak Player.
/// Pasang di objek Player.
/// </summary>
public class TileAssetFootstep : MonoBehaviour
{
    [System.Serializable]
    public class TileAssetRule
    {
        [Tooltip("Nama jenis pijakan (mis. Rumput, Batu, Kayu, Tanah)")]
        public string label = "Rumput";

        [Tooltip("Seret aset Tile (bukan PNG mentah) dari folder Project ke sini")]
        public TileBase[] tileAssets;

        [Tooltip("Klip SFX langkah kaki khusus untuk aset tile di atas (dipilih acak)")]
        public AudioClip[] clips;

        [Range(0.1f, 2f)] public float volumeMultiplier = 1f;
    }

    [Header("Daftar SFX per Aset Tile")]
    [SerializeField] private TileAssetRule[] rules;

    [Tooltip("Opsional: SFX cadangan jika menginjak tile yang belum didaftarkan di atas")]
    [SerializeField] private AudioClip[] defaultClips;

    [Header("Pengaturan Langkah & Volume")]
    [SerializeField, Range(0f, 1f)] private float baseVolume = 0.8f;
    [SerializeField, Min(0.1f)] private float walkStepInterval = 0.45f;
    [SerializeField, Min(0.1f)] private float runStepInterval = 0.30f;
    [SerializeField, Min(0.1f)] private float runSpeedThreshold = 6.2f;
    [SerializeField, Min(0.05f)] private float minMoveSpeed = 0.4f;
    [SerializeField] private Vector2 pitchRange = new Vector2(0.94f, 1.06f);

    [Header("Deteksi Kaki & Debug")]
    [Tooltip("Titik kaki relatif terhadap pivot Player")]
    [SerializeField] private Vector2 footOffset = new Vector2(0f, -0.3f);

    [Tooltip("Tampilkan nama aset Tile yang sedang diinjak di Console")]
    [SerializeField] private bool logTileAsset = false;

    private readonly Dictionary<TileBase, TileAssetRule> lookup = new Dictionary<TileBase, TileAssetRule>();
    private Tilemap[] sortedTilemaps;
    private Rigidbody2D rb;
    private AudioSource sfxSource;

    private float stepTimer;
    private int lastClipIndex = -1;
    private TileBase lastLoggedTile;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.loop = false;
        sfxSource.spatialBlend = 0f;

        BuildLookup();
    }

    private void Start()
    {
        RefreshTilemaps();
    }

    private void Update()
    {
        if (Time.timeScale <= 0.0001f || rb == null)
            return;

#if UNITY_6000_0_OR_NEWER
        float speed = rb.linearVelocity.magnitude;
#else
        float speed = rb.velocity.magnitude;
#endif

        if (speed < minMoveSpeed)
        {
            stepTimer = 0f;
            return;
        }

        bool isRunning = speed >= runSpeedThreshold;
        float interval = isRunning ? runStepInterval : walkStepInterval;

        stepTimer -= Time.deltaTime;
        if (stepTimer <= 0f)
        {
            PlayStepSound(isRunning ? 1.15f : 1f);
            stepTimer = interval;
        }
    }

    /// <summary>Bisa juga dipanggil manual lewat Animation Event jika memakai animasi kaki.</summary>
    public void PlayFootstep()
    {
        PlayStepSound(1f);
    }

    private void PlayStepSound(float speedVolumeMult)
    {
        AudioClip[] chosenClips = defaultClips;
        float ruleMult = 1f;

        TileBase currentTile = GetTileUnderFoot();
        if (currentTile != null && lookup.TryGetValue(currentTile, out TileAssetRule matched))
        {
            chosenClips = matched.clips;
            ruleMult = matched.volumeMultiplier;
        }

        if (chosenClips == null || chosenClips.Length == 0)
            return;

        int index = Random.Range(0, chosenClips.Length);
        if (chosenClips.Length > 1 && index == lastClipIndex)
            index = (index + 1) % chosenClips.Length;

        lastClipIndex = index;
        AudioClip clip = chosenClips[index];
        if (clip == null)
            return;

        sfxSource.pitch = Random.Range(pitchRange.x, pitchRange.y);
        sfxSource.PlayOneShot(clip, Mathf.Clamp01(baseVolume * ruleMult * speedVolumeMult));
    }

    private TileBase GetTileUnderFoot()
    {
        if (sortedTilemaps == null || sortedTilemaps.Length == 0)
            RefreshTilemaps();

        Vector3 footPos = transform.position + (Vector3)footOffset;

        for (int i = 0; i < sortedTilemaps.Length; i++)
        {
            Tilemap tm = sortedTilemaps[i];
            if (tm == null || !tm.gameObject.activeInHierarchy)
                continue;

            TileBase tile = tm.GetTile(tm.WorldToCell(footPos));
            if (tile == null)
                continue;

            if (logTileAsset && tile != lastLoggedTile)
            {
                lastLoggedTile = tile;
                string status = lookup.ContainsKey(tile) ? lookup[tile].label : "Belum terdaftar";
                Debug.Log("[TileAssetFootstep] Aset Tile: '" + tile.name + "' (" + status + ")", this);
            }

            return tile;
        }

        return null;
    }

    private void BuildLookup()
    {
        lookup.Clear();
        if (rules == null)
            return;

        for (int i = 0; i < rules.Length; i++)
        {
            TileAssetRule r = rules[i];
            if (r == null || r.tileAssets == null || r.clips == null || r.clips.Length == 0)
                continue;

            for (int j = 0; j < r.tileAssets.Length; j++)
            {
                TileBase asset = r.tileAssets[j];
                if (asset != null && !lookup.ContainsKey(asset))
                    lookup.Add(asset, r);
            }
        }
    }

    private void RefreshTilemaps()
    {
        Tilemap[] found = FindObjectsByType<Tilemap>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        System.Array.Sort(found, (a, b) =>
        {
            TilemapRenderer ra = a.GetComponent<TilemapRenderer>();
            TilemapRenderer rbComp = b.GetComponent<TilemapRenderer>();

            int layerA = ra != null ? SortingLayer.GetLayerValueFromID(ra.sortingLayerID) : 0;
            int layerB = rbComp != null ? SortingLayer.GetLayerValueFromID(rbComp.sortingLayerID) : 0;
            if (layerA != layerB)
                return layerB.CompareTo(layerA);

            int orderA = ra != null ? ra.sortingOrder : 0;
            int orderB = rbComp != null ? rbComp.sortingOrder : 0;
            return orderB.CompareTo(orderA);
        });

        sortedTilemaps = found;
    }
}
