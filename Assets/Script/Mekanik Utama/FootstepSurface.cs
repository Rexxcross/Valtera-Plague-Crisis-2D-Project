using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Suara langkah menurut Tilemap di bawah kaki Player.
/// Satu baris = satu Tilemap + klip langkahnya. Urutan daftar = prioritas:
/// dicek dari atas, Tilemap pertama yang punya tile di bawah kaki menentukan suara.
/// Pasang di objek Player (di samping PlayerMovement).
/// </summary>
public class FootstepSurface : MonoBehaviour
{
    [System.Serializable]
    public class Surface
    {
        [Tooltip("Nama bebas, hanya untuk Anda dan Console")]
        public string label = "Ground";

        [Tooltip("Seret Tilemap dari Hierarchy (mis. Ground, -1Ground, Building)")]
        public Tilemap tilemap;

        [Tooltip("Cadangan jika Tilemap tidak bisa diseret (mis. Player berupa prefab). Ketik persis nama Tilemap.")]
        public string tilemapName;

        [Tooltip("Klip langkah (1-4 klip, dipilih acak). Kosongkan jika Tilemap ini tidak perlu suara.")]
        public AudioClip[] clips;

        [Range(0.1f, 2f)] public float volumeMultiplier = 1f;
    }

    [Tooltip("Urutan = prioritas. Disarankan: Building, Ground, -1Ground")]
    [SerializeField] private Surface[] surfaces;

    [Tooltip("Titik kaki relatif terhadap posisi Player. Turunkan (mis. -0.4) jika pivot Player di tengah badan.")]
    [SerializeField] private Vector2 footOffset = new Vector2(0f, -0.3f);

    [Tooltip("Tulis di Console Tilemap yang sedang diinjak")]
    [SerializeField] private bool logSurface = false;

    private string lastLog = "";

    private void Start()
    {
        if (surfaces == null)
            return;

        Tilemap[] all = null;

        foreach (Surface s in surfaces)
        {
            if (s == null || s.tilemap != null || string.IsNullOrWhiteSpace(s.tilemapName))
                continue;

            if (all == null)
                all = FindObjectsByType<Tilemap>(FindObjectsInactive.Exclude);

            string wanted = s.tilemapName.Trim();

            foreach (Tilemap t in all)
            {
                if (string.Equals(t.name, wanted, System.StringComparison.OrdinalIgnoreCase))
                {
                    s.tilemap = t;
                    break;
                }
            }

            if (s.tilemap == null)
                Debug.LogWarning("[Surface] Tilemap bernama '" + wanted + "' tidak ditemukan di scene.", this);
        }
    }

    /// <summary>Permukaan di bawah kaki, atau null jika tidak ada yang cocok.</summary>
    public Surface GetSurface(Vector3 worldPosition)
    {
        if (surfaces == null)
            return null;

        Vector3 foot = worldPosition + (Vector3)footOffset;

        foreach (Surface s in surfaces)
        {
            if (s == null || s.tilemap == null || s.clips == null || s.clips.Length == 0)
                continue;

            if (!s.tilemap.HasTile(s.tilemap.WorldToCell(foot)))
                continue;

            if (logSurface && s.label != lastLog)
            {
                lastLog = s.label;
                Debug.Log("[Surface] Tilemap='" + s.tilemap.name + "' -> " + s.label);
            }

            return s;
        }

        return null;
    }
}