using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Menu Editor untuk menaruh koin bonus eksplorasi di titik tertentu pada Sektor 2.</summary>
public static class BonusCoinPlacer
{
    [MenuItem("Valtera/Koin Bonus (Sektor 2)/Tambah Koin di Tengah Layar Scene")]
    private static void AddCoinAtSceneView()
    {
        Vector3 spawnPos = Vector3.zero;
        if (SceneView.lastActiveSceneView != null)
        {
            spawnPos = SceneView.lastActiveSceneView.pivot;
            spawnPos.z = 0f;
        }

        Transform parent = GetOrCreateContainer();
        int number = parent.childCount + 1;

        GameObject coin = new GameObject("BonusCoin_" + number.ToString("00"));
        Undo.RegisterCreatedObjectUndo(coin, "Tambah Koin Bonus");

        coin.transform.SetParent(parent, false);
        coin.transform.position = spawnPos;
        coin.AddComponent<BonusCoin>();

        EditorSceneManager.MarkSceneDirty(coin.scene);
        Selection.activeGameObject = coin;
    }

    [MenuItem("Valtera/Koin Bonus (Sektor 2)/Reset Semua Status Koin Bonus (Tes)")]
    private static void ResetAllBonusCoins()
    {
        TrapProgress.ResetAll();
        Debug.Log("[BonusCoin] Koin dan status pengambilan koin bonus berhasil direset.");
    }

    private static Transform GetOrCreateContainer()
    {
        GameObject container = GameObject.Find("BonusCoins_Sector2");
        if (container == null)
        {
            container = new GameObject("BonusCoins_Sector2");
            Undo.RegisterCreatedObjectUndo(container, "Buat Wadah BonusCoins_Sector2");
        }
        return container.transform;
    }
}
