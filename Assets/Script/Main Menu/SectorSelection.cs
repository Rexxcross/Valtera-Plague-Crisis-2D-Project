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

        public Button button;

        [Tooltip("Opsional: gambar gembok, disembunyikan jika sektor sudah terbuka")]
        public GameObject lockIcon;

        [Tooltip("Opsional: SectorHover pada Sector01/Sector02 untuk efek hover, " +
                 "gembok, dan getar saat terkunci")]
        public SectorHover hover;
    }

    [SerializeField] private string mainMenuSceneName = "Scn_MainMenu";

    [Header("Daftar Sektor (opsional, untuk gembok otomatis)")]
    [SerializeField] private SectorEntry[] sectors;


    // =====================================
    // START
    // =====================================

    private void Start()
    {
        Time.timeScale = 1f;

        RefreshSectors();
    }


    // =====================================
    // REFRESH STATUS SEKTOR
    // (dipanggil otomatis di Start, jadi setiap scene ini dibuka
    //  sektor yang baru terbuka langsung kehilangan gemboknya)
    // =====================================

    public void RefreshSectors()
    {
        if (sectors == null)
            return;

        foreach (SectorEntry entry in sectors)
        {
            if (entry == null)
                continue;

            int index = GameProgress.IndexOf(entry.sceneName);

            bool unlocked =
                index < 0 || GameProgress.IsUnlocked(index);

            if (index < 0)
            {
                Debug.LogWarning(
                    "[SectorSelection] Scene '" + entry.sceneName +
                    "' TIDAK terdaftar di GameProgress, jadi dianggap TERBUKA. " +
                    "Cek ejaan sceneName atau daftar scene di GameProgress."
                );
            }
            else
            {
                Debug.Log(
                    "[SectorSelection] " + entry.sceneName +
                    " | index=" + index +
                    " | unlocked=" + unlocked
                );
            }

            // Efek visual hover + gembok
            if (entry.hover != null)
                entry.hover.SetLocked(!unlocked);

            if (entry.button != null)
            {
                // Jika memakai SectorHover, tombol dibiarkan interactable
                // supaya klik pada sektor terkunci tetap terdeteksi
                // (untuk efek getar) dan warna "Disabled" bawaan Button
                // tidak membuat sektor tampak transparan.
                // SelectSector() tetap menolak sektor yang terkunci.
                entry.button.interactable =
                    entry.hover != null ? true : unlocked;

                // Pasang klik otomatis hanya jika tombol belum punya OnClick
                // dari Inspector (agar tidak terpanggil dua kali).
                if (entry.button.onClick.GetPersistentEventCount() == 0)
                {
                    string scene = entry.sceneName;

                    entry.button.onClick.RemoveAllListeners();
                    entry.button.onClick.AddListener(
                        () => SelectSector(scene));
                }
            }

            if (entry.lockIcon != null)
                entry.lockIcon.SetActive(!unlocked);
        }
    }


    // =====================================
    // PILIH SEKTOR
    // (nama fungsi sama dengan script lama, jadi OnClick lama tetap jalan)
    // =====================================

    public void SelectSector(string sceneName)
    {
        int index = GameProgress.IndexOf(sceneName);

        if (index >= 0 && !GameProgress.IsUnlocked(index))
        {
            Debug.Log("Sektor masih terkunci: " + sceneName);

            SectorEntry locked = FindEntry(sceneName);
            if (locked != null && locked.hover != null)
                locked.hover.PlayLockedFeedback();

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

        // Sektor pertama yang dipilih = awal permainan ("Ulang dari Awal").
        GameProgress.RegisterSectorSelected(sceneName);

        SceneManager.LoadScene(sceneName);
    }

    public void BackToMainMenu()
    {
        SceneManager.LoadScene(mainMenuSceneName);
    }

    private SectorEntry FindEntry(string sceneName)
    {
        if (sectors == null)
            return null;

        foreach (SectorEntry entry in sectors)
        {
            if (entry != null && entry.sceneName == sceneName)
                return entry;
        }

        return null;
    }
}