using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuController : MonoBehaviour
{
    [Header("Scene Settings")]
    [Tooltip("Nama scene Settings (harus sama persis dan sudah ada di Build Settings).")]
    [SerializeField] private string settingsSceneName = "Settings";

    [Header("Settings Panel (lama, tidak dipakai tombol Option lagi)")]
    [SerializeField] private GameObject settingsPanel;

    [Header("Transisi (agar suara tombol tidak terpotong)")]
    [SerializeField, Min(0f)] private float startDelay = 0.25f;
    [SerializeField, Min(0f)] private float exitDelay = 0.3f;

    private bool leaving = false;

    // =====================================
    // START GAME
    // =====================================

    public void StartGame()
    {
        if (leaving)
            return;

        leaving = true;

        Time.timeScale = 1f;

        // Reset Global Gauge untuk permainan baru.
        ContaminationGaugeManager.ResetGlobalProgress();

        // Permainan baru: sektor awal akan dicatat saat pemain memilih sektor.
        GameProgress.BeginNewRun();

        StartCoroutine(LoadAfterDelay("SectorSelection"));
    }

    // Tunggu sebentar agar suara klik selesai, lalu muat scene tanpa membekukan layar.
    private IEnumerator LoadAfterDelay(string sceneName)
    {
        yield return new WaitForSecondsRealtime(startDelay);

        AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName);

        while (operation != null && !operation.isDone)
            yield return null;
    }

    // =====================================
    // OPEN SETTINGS (pindah ke scene Settings)
    // =====================================

    public void OpenSettings()
    {
        if (leaving)
            return;

        // Cek dulu supaya tombol tidak terkunci kalau nama scene salah
        // atau scene belum dimasukkan ke Build Settings.
        if (!Application.CanStreamedLevelBeLoaded(settingsSceneName))
        {
            Debug.LogError("[MainMenu] Scene '" + settingsSceneName +
                           "' tidak ditemukan. Periksa nama scene di Inspector " +
                           "dan pastikan sudah ada di File > Build Settings.");
            return;
        }

        leaving = true;

        Time.timeScale = 1f;

        StartCoroutine(LoadAfterDelay(settingsSceneName));
    }

    // =====================================
    // CLOSE SETTINGS (panel lama, dipertahankan agar OnClick lama tidak putus)
    // =====================================

    public void CloseSettings()
    {
        if (settingsPanel != null)
        {
            settingsPanel.SetActive(false);
        }
    }

    // =====================================
    // EXIT GAME
    // =====================================

    public void ExitGame()
    {
        if (leaving)
            return;

        leaving = true;

        StartCoroutine(QuitAfterDelay());
    }

    private IEnumerator QuitAfterDelay()
    {
        // Beri waktu suara klik selesai sebelum aplikasi ditutup.
        yield return new WaitForSecondsRealtime(exitDelay);

        Debug.Log("Keluar dari permainan.");

        #if UNITY_EDITOR
            // Hentikan Play Mode saat testing di Unity.
            UnityEditor.EditorApplication.isPlaying = false;
        #else
            // Tutup aplikasi ketika sudah di-build.
            Application.Quit();
        #endif
    }
}