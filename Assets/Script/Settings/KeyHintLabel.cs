using TMPro;
using UnityEngine;

/// <summary>
/// Pasang di objek teks TMP mana pun (mis. "ControlsHint" di HUD) agar isinya selalu berupa
/// baris petunjuk kontrol sesuai keybinds saat ini dan mengikuti bahasa.
/// </summary>
[RequireComponent(typeof(TMP_Text))]
public class KeyHintLabel : MonoBehaviour
{
    private TMP_Text label;

    private void OnEnable()
    {
        KeyBindings.Changed += Refresh;
        GameSettings.LanguageChanged += Refresh;

        Refresh();
    }

    private void OnDisable()
    {
        KeyBindings.Changed -= Refresh;
        GameSettings.LanguageChanged -= Refresh;
    }

    private void Refresh()
    {
        if (label == null)
            label = GetComponent<TMP_Text>();

        label.text = KeyBindings.HintLine();
    }
}
