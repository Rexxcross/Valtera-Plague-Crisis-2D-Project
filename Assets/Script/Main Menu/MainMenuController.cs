using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuController : MonoBehaviour
{
    [Header("Settings Panel")]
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
    // OPEN SETTINGS
    // =====================================

    public void OpenSettings()
    {
        if (settingsPanel != null)
        {
            settingsPanel.SetActive(true);
        }
    }

    // =====================================
    // CLOSE SETTINGS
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