using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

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
    private bool settingsOpen = false;
    private readonly List<Selectable> disabledSelectables = new List<Selectable>();

    // =====================================
    // START GAME
    // =====================================

    public void StartGame()
    {
        if (leaving || settingsOpen)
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
    // OPEN SETTINGS (muat additive agar musik Main Menu tetap berjalan)
    // =====================================

    public void OpenSettings()
    {
        if (leaving || settingsOpen)
            return;

        if (!Application.CanStreamedLevelBeLoaded(settingsSceneName))
        {
            Debug.LogError("[MainMenu] Scene '" + settingsSceneName +
                           "' tidak ditemukan. Periksa nama scene di Inspector " +
                           "dan pastikan sudah ada di File > Build Settings.");
            return;
        }

        Time.timeScale = 1f;
        StartCoroutine(OpenSettingsAdditiveRoutine());
    }

    private IEnumerator OpenSettingsAdditiveRoutine()
    {
        settingsOpen = true;
        SetMainMenuInteractable(false);

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        AsyncOperation operation = null;
        if (!SceneManager.GetSceneByName(settingsSceneName).isLoaded)
            operation = SceneManager.LoadSceneAsync(settingsSceneName, LoadSceneMode.Additive);

        while (operation != null && !operation.isDone)
            yield return null;

        // Tunggu sampai scene Settings ditutup (tombol Kembali atau ESC).
        while (SceneManager.GetSceneByName(settingsSceneName).isLoaded)
            yield return null;

        SetMainMenuInteractable(true);
        settingsOpen = false;
    }

    private void SetMainMenuInteractable(bool interactable)
    {
        if (!interactable)
        {
            disabledSelectables.Clear();
            Scene menuScene = gameObject.scene;

            foreach (GameObject root in menuScene.GetRootGameObjects())
            {
                foreach (Selectable sel in root.GetComponentsInChildren<Selectable>(true))
                {
                    if (sel != null && sel.interactable)
                    {
                        sel.interactable = false;
                        disabledSelectables.Add(sel);
                    }
                }
            }
        }
        else
        {
            for (int i = 0; i < disabledSelectables.Count; i++)
            {
                if (disabledSelectables[i] != null)
                    disabledSelectables[i].interactable = true;
            }
            disabledSelectables.Clear();
        }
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
        if (leaving || settingsOpen)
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
