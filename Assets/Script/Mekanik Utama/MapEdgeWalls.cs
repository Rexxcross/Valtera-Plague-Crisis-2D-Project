using UnityEngine;

/// <summary>
/// OPSIONAL. Membuat dinding tak terlihat di sekeliling peta supaya Player benar-benar
/// tertahan di ujung (collider pembatas kamera saja TIDAK menahan Player).
/// Pemakaian: pasang di objek kosong (posisi 0,0 dan skala 1), lalu klik kanan judul
/// komponen > "Buat dinding tepi dari area peta". Dindingnya menjadi objek anak biasa
/// yang bisa Anda edit.
/// </summary>
public class MapEdgeWalls : MonoBehaviour
{
    [Tooltip("Collider pembatas peta. Kosong = cari objek bernama MapBounds.")]
    [SerializeField] private Collider2D boundsCollider;

    [SerializeField, Min(0.5f)] private float thickness = 2f;

    [ContextMenu("Buat dinding tepi dari area peta")]
    private void Build()
    {
        if (boundsCollider == null)
        {
            GameObject found = GameObject.Find("MapBounds");

            if (found != null)
                boundsCollider = found.GetComponent<Collider2D>();
        }

        if (boundsCollider == null)
        {
            Debug.LogWarning("[MapEdgeWalls] Collider batas peta tidak ditemukan. Isi 'Bounds Collider'.");
            return;
        }

        if (transform.lossyScale != Vector3.one)
        {
            Debug.LogWarning("[MapEdgeWalls] Skala objek ini harus (1,1,1) agar ukuran dinding tepat.");
        }

        // Hapus hasil sebelumnya.
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform child = transform.GetChild(i);

            if (child.name.StartsWith("EdgeWall_"))
                DestroyImmediate(child.gameObject);
        }

        Bounds b = boundsCollider.bounds;
        float t = thickness;

        Make("EdgeWall_Top", new Vector2(b.center.x, b.max.y + t * 0.5f), new Vector2(b.size.x + t * 2f, t));
        Make("EdgeWall_Bottom", new Vector2(b.center.x, b.min.y - t * 0.5f), new Vector2(b.size.x + t * 2f, t));
        Make("EdgeWall_Left", new Vector2(b.min.x - t * 0.5f, b.center.y), new Vector2(t, b.size.y));
        Make("EdgeWall_Right", new Vector2(b.max.x + t * 0.5f, b.center.y), new Vector2(t, b.size.y));

        Debug.Log("[MapEdgeWalls] 4 dinding tepi dibuat di sekeliling area peta.");

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
    }

    private void Make(string objectName, Vector2 center, Vector2 size)
    {
        GameObject go = new GameObject(objectName);

        go.transform.SetParent(transform, false);
        go.transform.position = center;

        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
        box.size = size;

#if UNITY_EDITOR
        UnityEditor.Undo.RegisterCreatedObjectUndo(go, "Buat dinding tepi");
#endif
    }
}
