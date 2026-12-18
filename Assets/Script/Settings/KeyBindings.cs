using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Daftar aksi yang tombolnya bisa diubah pemain.</summary>
public enum GameAction
{
    MoveUp,
    MoveDown,
    MoveLeft,
    MoveRight,
    Run,
    Clean,
    StunRat,
    Trap,
    Skill
}

/// <summary>Hasil usaha memasang tombol ke sebuah aksi.</summary>
public enum BindResult
{
    Unchanged,          // tombol yang sama, tidak ada perubahan
    Assigned,           // terpasang biasa
    Swapped,            // tombol itu dipakai aksi lain, keduanya bertukar
    TookFromAlternate,  // tombol itu dipakai slot alternatif aksi lain, slot itu dikosongkan
    Reserved,           // tombol terlarang (ESC, Tab, Enter, dll.)
    InUse               // dipakai sebagai tombol UTAMA aksi lain dan tidak ada tombol untuk ditukar
}

/// <summary>
/// Penyimpanan dan pembacaan keybinds (Input System baru). Tiap aksi punya dua slot:
/// 0 = utama, 1 = alternatif (boleh kosong). Tersimpan di PlayerPrefs.
///
/// Dipakai script game, contoh:
///   KeyBindings.IsHeld(GameAction.Clean)              menggantikan Keyboard.current.eKey.isPressed
///   KeyBindings.WasPressed(GameAction.Trap)           menggantikan Keyboard.current.qKey.wasPressedThisFrame
///   KeyBindings.Move                                  menggantikan pembacaan W A S D (Vector2)
/// </summary>
public static class KeyBindings
{
    public const int SlotCount = 2;

    private const string Prefix = "Valtera.Key.";

    private static readonly int Count = Enum.GetValues(typeof(GameAction)).Length;

    // Tombol yang tidak boleh dipasang ke aksi mana pun (dipakai menu atau sistem).
    private static readonly HashSet<Key> Reserved = new HashSet<Key>
    {
        Key.None, Key.Escape, Key.Tab, Key.Enter, Key.NumpadEnter,
        Key.Backspace, Key.Delete, Key.LeftMeta, Key.RightMeta,
        Key.ContextMenu, Key.PrintScreen, Key.ScrollLock, Key.Pause, Key.IMESelected
    };

    private static Key[,] keys;

    /// <summary>Dipanggil setiap tombol berubah (untuk memperbarui label petunjuk).</summary>
    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        keys = null;
        Changed = null;
    }


    // =====================================
    // BAWAAN
    // =====================================

    public static Key DefaultKey(GameAction action, int slot)
    {
        switch (action)
        {
            case GameAction.MoveUp:    return slot == 0 ? Key.W : Key.UpArrow;
            case GameAction.MoveDown:  return slot == 0 ? Key.S : Key.DownArrow;
            case GameAction.MoveLeft:  return slot == 0 ? Key.A : Key.LeftArrow;
            case GameAction.MoveRight: return slot == 0 ? Key.D : Key.RightArrow;
            case GameAction.Run:       return slot == 0 ? Key.LeftShift : Key.RightShift;
            case GameAction.Clean:     return slot == 0 ? Key.E : Key.None;
            case GameAction.StunRat:   return slot == 0 ? Key.Space : Key.None;
            case GameAction.Trap:      return slot == 0 ? Key.Q : Key.None;
            case GameAction.Skill:     return slot == 0 ? Key.R : Key.None;
        }

        return Key.None;
    }

    public static bool IsReserved(Key key)
    {
        return Reserved.Contains(key);
    }


    // =====================================
    // MEMUAT DAN MENYIMPAN
    // =====================================

    private static string PrefKey(int action, int slot)
    {
        return Prefix + ((GameAction)action) + "." + slot;
    }

    private static void EnsureLoaded()
    {
        if (keys != null)
            return;

        keys = new Key[Count, SlotCount];

        for (int a = 0; a < Count; a++)
        {
            for (int s = 0; s < SlotCount; s++)
            {
                Key value = DefaultKey((GameAction)a, s);
                string pref = PrefKey(a, s);

                if (PlayerPrefs.HasKey(pref))
                {
                    string saved = PlayerPrefs.GetString(pref);
                    Key parsed;

                    if (saved == "None")
                    {
                        // Slot alternatif boleh kosong, tombol utama tidak.
                        if (s == 1)
                            value = Key.None;
                    }
                    else if (Enum.TryParse(saved, out parsed) && parsed != Key.None && !IsReserved(parsed))
                    {
                        value = parsed;
                    }
                }

                keys[a, s] = value;
            }
        }
    }

    private static void SaveAndNotify()
    {
        for (int a = 0; a < Count; a++)
        {
            for (int s = 0; s < SlotCount; s++)
                PlayerPrefs.SetString(PrefKey(a, s), keys[a, s].ToString());
        }

        PlayerPrefs.Save();

        if (Changed != null)
            Changed();
    }


    // =====================================
    // MEMBACA INPUT (untuk script game)
    // =====================================

    public static Key Get(GameAction action, int slot = 0)
    {
        EnsureLoaded();
        return keys[(int)action, Mathf.Clamp(slot, 0, SlotCount - 1)];
    }

    public static bool IsHeld(GameAction action)
    {
        Keyboard kb = Keyboard.current;

        if (kb == null)
            return false;

        EnsureLoaded();

        for (int s = 0; s < SlotCount; s++)
        {
            Key k = keys[(int)action, s];

            if (k != Key.None && kb[k].isPressed)
                return true;
        }

        return false;
    }

    public static bool WasPressed(GameAction action)
    {
        Keyboard kb = Keyboard.current;

        if (kb == null)
            return false;

        EnsureLoaded();

        for (int s = 0; s < SlotCount; s++)
        {
            Key k = keys[(int)action, s];

            if (k != Key.None && kb[k].wasPressedThisFrame)
                return true;
        }

        return false;
    }

    public static bool WasReleased(GameAction action)
    {
        Keyboard kb = Keyboard.current;

        if (kb == null)
            return false;

        EnsureLoaded();

        for (int s = 0; s < SlotCount; s++)
        {
            Key k = keys[(int)action, s];

            if (k != Key.None && kb[k].wasReleasedThisFrame)
                return true;
        }

        return false;
    }

    /// <summary>Arah gerak dari empat tombol gerak (diagonal sudah dinormalkan).</summary>
    public static Vector2 Move
    {
        get
        {
            float x = (IsHeld(GameAction.MoveRight) ? 1f : 0f) - (IsHeld(GameAction.MoveLeft) ? 1f : 0f);
            float y = (IsHeld(GameAction.MoveUp) ? 1f : 0f) - (IsHeld(GameAction.MoveDown) ? 1f : 0f);

            Vector2 v = new Vector2(x, y);

            return v.sqrMagnitude > 1f ? v.normalized : v;
        }
    }


    // =====================================
    // MENGUBAH TOMBOL
    // =====================================

    /// <summary>
    /// Memasang tombol ke slot sebuah aksi. Jika tombol itu sudah dipakai, keduanya ditukar
    /// (tidak pernah ada dua aksi dengan tombol sama). Tombol utama tidak pernah dibiarkan kosong.
    /// </summary>
    public static BindResult Assign(GameAction action, int slot, Key key, out GameAction other, out int otherSlot)
    {
        EnsureLoaded();

        other = action;
        otherSlot = slot;
        slot = Mathf.Clamp(slot, 0, SlotCount - 1);

        if (key == Key.None || IsReserved(key))
            return BindResult.Reserved;

        int ai = (int)action;
        Key old = keys[ai, slot];

        if (old == key)
            return BindResult.Unchanged;

        for (int a = 0; a < Count; a++)
        {
            for (int s = 0; s < SlotCount; s++)
            {
                if (a == ai && s == slot)
                    continue;

                if (keys[a, s] != key)
                    continue;

                other = (GameAction)a;
                otherSlot = s;

                if (old != Key.None)
                {
                    keys[a, s] = old;
                    keys[ai, slot] = key;
                    SaveAndNotify();
                    return BindResult.Swapped;
                }

                if (s == 1)
                {
                    keys[a, s] = Key.None;
                    keys[ai, slot] = key;
                    SaveAndNotify();
                    return BindResult.TookFromAlternate;
                }

                return BindResult.InUse;
            }
        }

        keys[ai, slot] = key;
        SaveAndNotify();
        return BindResult.Assigned;
    }

    /// <summary>Mengosongkan slot alternatif. Slot utama tidak bisa dikosongkan.</summary>
    public static bool Clear(GameAction action, int slot)
    {
        EnsureLoaded();

        if (slot <= 0 || slot >= SlotCount)
            return false;

        keys[(int)action, slot] = Key.None;
        SaveAndNotify();
        return true;
    }

    public static void ResetAll()
    {
        keys = new Key[Count, SlotCount];

        for (int a = 0; a < Count; a++)
        {
            for (int s = 0; s < SlotCount; s++)
                keys[a, s] = DefaultKey((GameAction)a, s);
        }

        SaveAndNotify();
    }


    // =====================================
    // TEKS (label tombol, nama aksi, baris petunjuk)
    // =====================================

    public static string ActionName(GameAction action)
    {
        switch (action)
        {
            case GameAction.MoveUp:    return GameSettings.Tr("Gerak Atas", "Move Up");
            case GameAction.MoveDown:  return GameSettings.Tr("Gerak Bawah", "Move Down");
            case GameAction.MoveLeft:  return GameSettings.Tr("Gerak Kiri", "Move Left");
            case GameAction.MoveRight: return GameSettings.Tr("Gerak Kanan", "Move Right");
            case GameAction.Run:       return GameSettings.Tr("Lari", "Run");
            case GameAction.Clean:     return GameSettings.Tr("Bersihkan", "Clean");
            case GameAction.StunRat:   return GameSettings.Tr("Stun Tikus", "Stun Rat");
            case GameAction.Trap:      return GameSettings.Tr("Pasang Perangkap", "Place Trap");
            case GameAction.Skill:     return GameSettings.Tr("Skill", "Skill");
        }

        return action.ToString();
    }

    /// <summary>Teks tombol. compact = true untuk baris petunjuk HUD (SHIFT, bukan SHIFT KIRI).</summary>
    public static string KeyLabel(Key key, bool compact = false)
    {
        switch (key)
        {
            case Key.None:       return "-";
            case Key.Space:      return GameSettings.Tr("SPASI", "SPACE");
            case Key.LeftShift:  return compact ? "SHIFT" : GameSettings.Tr("SHIFT KIRI", "LEFT SHIFT");
            case Key.RightShift: return compact ? "SHIFT" : GameSettings.Tr("SHIFT KANAN", "RIGHT SHIFT");
            case Key.LeftCtrl:   return compact ? "CTRL" : GameSettings.Tr("CTRL KIRI", "LEFT CTRL");
            case Key.RightCtrl:  return compact ? "CTRL" : GameSettings.Tr("CTRL KANAN", "RIGHT CTRL");
            case Key.LeftAlt:    return compact ? "ALT" : GameSettings.Tr("ALT KIRI", "LEFT ALT");
            case Key.RightAlt:   return compact ? "ALT" : GameSettings.Tr("ALT KANAN", "RIGHT ALT");
            case Key.UpArrow:    return GameSettings.Tr("PANAH ATAS", "UP ARROW");
            case Key.DownArrow:  return GameSettings.Tr("PANAH BAWAH", "DOWN ARROW");
            case Key.LeftArrow:  return GameSettings.Tr("PANAH KIRI", "LEFT ARROW");
            case Key.RightArrow: return GameSettings.Tr("PANAH KANAN", "RIGHT ARROW");
            case Key.CapsLock:   return "CAPS LOCK";
            case Key.Backquote:  return "`";
            case Key.Minus:      return "-";
            case Key.Equals:     return "=";
            case Key.Comma:      return ",";
            case Key.Period:     return ".";
            case Key.Slash:      return "/";
            case Key.Backslash:  return "\\";
            case Key.Semicolon:  return ";";
            case Key.Quote:      return "'";
            case Key.LeftBracket:  return "[";
            case Key.RightBracket: return "]";
        }

        string name = key.ToString();

        if (name.StartsWith("Digit"))
            return name.Substring(5);

        if (name.StartsWith("Numpad"))
            return "NUM " + name.Substring(6).ToUpperInvariant();

        return name.ToUpperInvariant();
    }

    /// <summary>Tombol utama sebuah aksi, ringkas (untuk petunjuk).</summary>
    public static string Label(GameAction action)
    {
        return KeyLabel(Get(action, 0), true);
    }

    /// <summary>"WASD" jika gerak masih bawaan, selain itu empat tombol dipisah garis miring.</summary>
    public static string MoveLabel()
    {
        Key up = Get(GameAction.MoveUp), left = Get(GameAction.MoveLeft);
        Key down = Get(GameAction.MoveDown), right = Get(GameAction.MoveRight);

        if (up == Key.W && left == Key.A && down == Key.S && right == Key.D)
            return "WASD";

        return KeyLabel(up, true) + "/" + KeyLabel(left, true) + "/" + KeyLabel(down, true) + "/" + KeyLabel(right, true);
    }

    /// <summary>Satu baris petunjuk kontrol sesuai tombol saat ini.</summary>
    public static string HintLine()
    {
        const string sep = "     ·     ";

        return MoveLabel() + "  " + GameSettings.Tr("Gerak", "Move") +
               sep + Label(GameAction.Run) + "  " + GameSettings.Tr("Lari", "Run") +
               sep + Label(GameAction.Clean) + "  " + GameSettings.Tr("Tahan untuk membersihkan", "Hold to clean") +
               sep + Label(GameAction.StunRat) + "  " + GameSettings.Tr("Stun tikus", "Stun rats") +
               sep + Label(GameAction.Trap) + "  " + GameSettings.Tr("Perangkap", "Trap") +
               sep + Label(GameAction.Skill) + "  " + GameSettings.Tr("Skill", "Skill");
    }
}
