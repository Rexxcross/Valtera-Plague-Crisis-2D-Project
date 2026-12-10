using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Suara per tombol. Dipasang otomatis oleh UIAudioManager.
/// Hover / pindah tombol = Navigate. Klik = Open atau Close.
/// </summary>
[RequireComponent(typeof(Button))]
public class UIButtonSound : MonoBehaviour,
    IPointerEnterHandler,
    ISelectHandler
{
    public enum ClickKind
    {
        [Tooltip("Otomatis: nama tombol berisi back/close/exit/kembali/tutup/cancel/quit = Close, selain itu Open.")]
        Auto,
        Open,
        Close
    }

    public ClickKind clickKind = ClickKind.Auto;

    [Tooltip("Mainkan suara Navigate saat hover / berpindah tombol.")]
    public bool playNavigateSound = true;

    [Tooltip("Hover mouse otomatis memilih tombol, sehingga hanya satu tombol yang menyala.")]
    public bool selectOnHover = false;

    [Tooltip("Abaikan Navigate sebentar setelah tombol aktif (pilihan otomatis saat panel muncul).")]
    [Min(0f)] public float silentAfterEnable = 0.3f;

    private static readonly string[] CloseWords =
        { "back", "close", "exit", "kembali", "tutup", "cancel", "quit" };

    private Button button;
    private float enabledTime;

    private void Awake()
    {
        button = GetComponent<Button>();
    }

    private void OnEnable()
    {
        enabledTime = Time.unscaledTime;
        button.onClick.AddListener(OnButtonClicked);
    }

    private void OnDisable()
    {
        button.onClick.RemoveListener(OnButtonClicked);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!button.interactable)
            return;

        EventSystem es = EventSystem.current;

        if (selectOnHover && es != null)
        {
            // Memilih memicu OnSelect -> Navigate (sekali).
            if (es.currentSelectedGameObject != gameObject)
                es.SetSelectedGameObject(gameObject);
        }
        else if (playNavigateSound)
        {
            UIAudioManager.Play(UISound.Navigate);
        }
    }

    public void OnSelect(BaseEventData eventData)
    {
        if (!playNavigateSound || !button.interactable)
            return;

        if (Time.unscaledTime - enabledTime < silentAfterEnable)
            return;

        UIAudioManager.Play(UISound.Navigate);
    }

    private void OnButtonClicked()
    {
        UIAudioManager.Play(IsCloseButton() ? UISound.Close : UISound.Open);
    }

    private bool IsCloseButton()
    {
        if (clickKind == ClickKind.Close) return true;
        if (clickKind == ClickKind.Open) return false;

        string n = gameObject.name.ToLowerInvariant();

        for (int i = 0; i < CloseWords.Length; i++)
        {
            if (n.Contains(CloseWords[i]))
                return true;
        }

        return false;
    }
}