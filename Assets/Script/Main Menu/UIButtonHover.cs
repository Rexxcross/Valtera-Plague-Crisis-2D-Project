using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Dipasang otomatis oleh UIAudioManager pada tombol jika Hover Clip diisi.
/// </summary>
[RequireComponent(typeof(Button))]
public class UIButtonHover : MonoBehaviour, IPointerEnterHandler
{
    private Button button;

    private void Awake()
    {
        button = GetComponent<Button>();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        // Tombol yang terkunci tidak berbunyi.
        if (button != null && button.interactable)
            UIAudioManager.PlayHover();
    }
}
