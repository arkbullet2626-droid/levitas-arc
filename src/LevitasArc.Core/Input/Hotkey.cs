namespace LevitasArc.Core.Input;

/// <summary>Modifier keys, with the same values Windows' RegisterHotKey uses.</summary>
[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Alt = 0x1,
    Ctrl = 0x2,
    Shift = 0x4,
    Win = 0x8,
}

/// <summary>A key combination such as Ctrl+Alt+F9. Key is a Windows virtual-key code.</summary>
public readonly record struct Hotkey(HotkeyModifiers Modifiers, int Key)
{
    /// <summary>Keys a hotkey may use: letters, digits, F1 to F24 and the number pad.</summary>
    public static bool IsAllowedKey(int vk) =>
        vk is >= 0x41 and <= 0x5A    // A-Z
        or >= 0x30 and <= 0x39       // 0-9
        or >= 0x70 and <= 0x87       // F1-F24
        or >= 0x60 and <= 0x69;      // NumPad0-9

    private static bool IsLoneSafeKey(int vk) => vk is >= 0x7C and <= 0x87; // F13-F24 are free on most keyboards

    /// <summary>Why this combination can't be used, or null if it's fine.</summary>
    public string? Problem()
    {
        if (!IsAllowedKey(Key)) return "Use a letter, number or F key.";
        if (Modifiers == HotkeyModifiers.None && !IsLoneSafeKey(Key)) return "Hold Ctrl, Alt or Shift with the key, so it doesn't get in the way of typing or games.";
        if (Modifiers == HotkeyModifiers.Shift && Key is < 0x70 or > 0x87) return "Shift plus a letter or number is used for typing. Add Ctrl or Alt.";
        return null;
    }

    public static string KeyName(int vk) => vk switch
    {
        >= 0x41 and <= 0x5A => ((char)vk).ToString(),
        >= 0x30 and <= 0x39 => ((char)vk).ToString(),
        >= 0x70 and <= 0x87 => "F" + (vk - 0x6F),
        >= 0x60 and <= 0x69 => "NumPad" + (vk - 0x60),
        _ => $"Key{vk}",
    };

    public override string ToString()
    {
        var parts = new List<string>();
        if (Modifiers.HasFlag(HotkeyModifiers.Ctrl)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(HotkeyModifiers.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(HotkeyModifiers.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(HotkeyModifiers.Win)) parts.Add("Win");
        parts.Add(KeyName(Key));
        return string.Join("+", parts);
    }

    /// <summary>Reads text like "Ctrl+Alt+F9". Returns null for empty or unreadable text.</summary>
    public static Hotkey? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var mods = HotkeyModifiers.None;
        int? key = null;
        foreach (var raw in text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var p = raw.ToUpperInvariant();
            switch (p)
            {
                case "CTRL" or "CONTROL": mods |= HotkeyModifiers.Ctrl; continue;
                case "ALT": mods |= HotkeyModifiers.Alt; continue;
                case "SHIFT": mods |= HotkeyModifiers.Shift; continue;
                case "WIN": mods |= HotkeyModifiers.Win; continue;
            }
            if (key != null) return null;
            if (p.Length == 1 && (char.IsAsciiLetterUpper(p[0]) || char.IsAsciiDigit(p[0]))) key = p[0];
            else if (p.StartsWith('F') && int.TryParse(p[1..], out int f) && f is >= 1 and <= 24) key = 0x6F + f;
            else if (p.StartsWith("NUMPAD") && int.TryParse(p[6..], out int n) && n is >= 0 and <= 9) key = 0x60 + n;
            else return null;
        }
        return key is int k ? new Hotkey(mods, k) : null;
    }
}

/// <summary>The hotkeys Levitas Arc offers. Empty text means turned off.</summary>
public sealed record HotkeySettings
{
    public string Pause { get; set; } = "Ctrl+Alt+F9";
    public string NextScene { get; set; } = "Ctrl+Alt+F10";
    public string Open { get; set; } = "Ctrl+Alt+F11";
}
