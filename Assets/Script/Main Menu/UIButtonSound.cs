using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Suara per tombol. Ditambahkan otomatis oleh UIAudioManager, tetapi bisa dipasang
/// sendiri agar jenis suaranya diubah (mis. tombol Option = Open, tombol Back = Back).
/// </summary>
[RequireComponent(typeof(Button))]
public class UIButtonSound : MonoBehaviour,
    IPointerEnterHandler, ISelectHandler, IPointerClickHandler
{
    [Tooltip("Suara saat tombol diklik")]
    [SerializeField] private UISound clickSound = UISound.Click;

    [Tooltip("Suara saat kursor menyentuh tombol / dipilih dengan keyboard")]
    [SerializeField] private bool playHoverSound = true;

    [Tooltip("Bunyi error saat tombol terkunci (tidak interaktif) diklik")]
    [SerializeField] private bool playErrorWhenLocked = true;

    private Button button;

    private void Awake()
    {
        button = GetComponent<Button>();
    }

    private void OnEnable()
    {
        if (button == null)
            button = GetComponent<Button>();

        button.onClick.AddListener(OnClicked);
    }

    private void OnDisable()
    {
        if (button != null)
            button.onClick.RemoveListener(OnClicked);
    }

    private void OnClicked()
    {
        UIAudioManager.Play(clickSound);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (playHoverSound && button != null && button.interactable)
            UIAudioManager.Play(UISound.Navigate);
    }

    // Hanya untuk navigasi keyboard / gamepad. Pilihan akibat klik mouse diabaikan
    // (hover sudah berbunyi saat kursor masuk).
    public void OnSelect(BaseEventData eventData)
    {
        if (eventData is PointerEventData)
            return;

        if (playHoverSound && button != null && button.interactable)
            UIAudioManager.Play(UISound.Navigate);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (playErrorWhenLocked && button != null && !button.interactable)
            UIAudioManager.Play(UISound.Error);
    }
}
