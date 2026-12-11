using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public enum ButtonSoundMode
{
    Auto,   // otomatis: tombol kembali/tutup = Close, tombol lain = Open
    Open,
    Close,
    None
}

/// <summary>
/// Suara per tombol. Dipasang otomatis oleh UIAudioManager di semua tombol.
/// Mode Auto memberi suara Close pada tombol "Back / Kembali / Close / Tutup"
/// (dikenali dari nama objek atau nama fungsi OnClick, mis. BackToMainMenu).
/// Ubah Click Sound secara manual jika ingin mengecualikan.
/// </summary>
[RequireComponent(typeof(Button))]
public class UIButtonSound : MonoBehaviour, IPointerEnterHandler, ISelectHandler
{
    [Tooltip("Auto = tombol Back / Kembali / Close / Tutup memakai suara Close, tombol lain memakai Open.")]
    [SerializeField] private ButtonSoundMode clickSound = ButtonSoundMode.Auto;

    [Tooltip("Suara Navigate saat kursor menyentuh tombol / dipilih dengan keyboard")]
    [SerializeField] private bool playHoverSound = true;

    [Tooltip("Kata kunci (nama objek atau nama fungsi OnClick) yang dianggap tombol kembali / tutup. Huruf besar kecil diabaikan.")]
    [SerializeField] private string[] closeKeywords = { "back", "close", "kembali", "tutup" };

    private Button button;
    private UISound resolved = UISound.Open;
    private bool hasResolved = false;
    private bool silent = false;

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
        if (!hasResolved)
            Resolve();

        if (!silent)
            UIAudioManager.Play(resolved);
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


    // =====================================
    // TENTUKAN SUARA KLIK
    // =====================================

    private void Resolve()
    {
        hasResolved = true;

        switch (clickSound)
        {
            case ButtonSoundMode.None:
                silent = true;
                return;

            case ButtonSoundMode.Open:
                resolved = UISound.Open;
                return;

            case ButtonSoundMode.Close:
                resolved = UISound.Close;
                return;
        }

        resolved = LooksLikeCloseButton() ? UISound.Close : UISound.Open;
    }

    // Cek nama objek dan nama fungsi OnClick (mis. BackToMainMenu, CloseSettings).
    private bool LooksLikeCloseButton()
    {
        if (ContainsKeyword(gameObject.name))
            return true;

        int count = button.onClick.GetPersistentEventCount();

        for (int i = 0; i < count; i++)
        {
            if (ContainsKeyword(button.onClick.GetPersistentMethodName(i)))
                return true;
        }

        return false;
    }

    private bool ContainsKeyword(string text)
    {
        if (string.IsNullOrEmpty(text) || closeKeywords == null)
            return false;

        string lower = text.ToLowerInvariant();

        foreach (string keyword in closeKeywords)
        {
            if (!string.IsNullOrEmpty(keyword) &&
                lower.Contains(keyword.ToLowerInvariant()))
                return true;
        }

        return false;
    }
}