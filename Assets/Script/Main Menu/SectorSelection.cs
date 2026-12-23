using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SectorSelection : MonoBehaviour
{
    [System.Serializable]
    public class SectorEntry
    {
        [Tooltip("Nama scene sektor (harus ada di Build Settings)")]
        public string sceneName = "Scn_Sector1";

        [Tooltip("Komponen SectorHover pada objek sektor")]
        public SectorHover hover;

        [Tooltip("Opsional: komponen Button jika memakai tombol UI standar")]
        public Button button;

        [Tooltip("Opsional: gambar gembok terpisah jika tidak memakai SectorHover")]
        public GameObject lockIcon;
    }

    [SerializeField] private string mainMenuSceneName = "Scn_MainMenu";

    [Header("Transisi (agar suara tombol tidak terpotong)")]
    [SerializeField, Min(0f)] private float transitionDelay = 0.2f;

    private bool leaving = false;

    [Header("Daftar Sektor (gembok otomatis sesuai GameProgress)")]
    [SerializeField] private SectorEntry[] sectors;


    // =====================================
    // START
    // =====================================

    private void Start()
    {
        Time.timeScale = 1f;
        RefreshSectors();
    }

    public void RefreshSectors()
    {
        if (sectors == null)
            return;

        foreach (SectorEntry entry in sectors)
        {
            if (entry == null)
                continue;

            int index = GameProgress.IndexOf(entry.sceneName);
            bool unlocked = index < 0 || GameProgress.IsUnlocked(index);

            SectorHover targetHover = entry.hover != null
                ? entry.hover
                : (entry.button != null ? entry.button.GetComponent<SectorHover>() : null);

            if (targetHover != null)
            {
                targetHover.SetLocked(!unlocked, true);

                if (targetHover.onEnterSector.GetPersistentEventCount() == 0)
                {
                    string scene = entry.sceneName;
                    targetHover.onEnterSector.AddListener(() => SelectSector(scene));
                }
            }

            if (entry.button != null)
            {
                entry.button.interactable = unlocked;

                if (entry.button.onClick.GetPersistentEventCount() == 0)
                {
                    string scene = entry.sceneName;
                    entry.button.onClick.AddListener(() => SelectSector(scene));
                }
            }

            if (entry.lockIcon != null)
                entry.lockIcon.SetActive(!unlocked);
        }
    }


    // =====================================
    // PILIH SEKTOR
    // =====================================

    public void SelectSector(string sceneName)
    {
        if (leaving)
            return;

        int index = GameProgress.IndexOf(sceneName);

        if (index >= 0 && !GameProgress.IsUnlocked(index))
        {
            Debug.Log("Sektor masih terkunci: " + sceneName);
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogWarning(
                "Scene '" + sceneName +
                "' belum ada di Build Settings."
            );
            return;
        }

        GameProgress.RegisterSectorSelected(sceneName);

        leaving = true;

        StartCoroutine(LoadAfterDelay(sceneName));
    }

    public void BackToMainMenu()
    {
        if (leaving)
            return;

        leaving = true;

        StartCoroutine(LoadAfterDelay(mainMenuSceneName));
    }

    private IEnumerator LoadAfterDelay(string sceneName)
    {
        yield return new WaitForSecondsRealtime(transitionDelay);

        AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName);

        while (operation != null && !operation.isDone)
            yield return null;
    }
}
