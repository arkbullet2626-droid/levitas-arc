using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using LevitasArc.Core.Color;

namespace LevitasArc.Core.Presets;

/// <summary>
/// Turns a preset into a short code people can paste in chat (e.g. "LA1.eyJu..."), and back.
/// The code holds only numbers and a name: nothing that can run or point anywhere.
/// </summary>
public static class PresetCode
{
    public const string Prefix = "LA1.";
    private const int MaxCodeLength = 400;

    internal sealed class Payload
    {
        [JsonPropertyName("n")] public string? Name { get; set; }
        [JsonPropertyName("f")] public bool Filter { get; set; } = true;
        [JsonPropertyName("s")] public int Saturation { get; set; } = 100;
        [JsonPropertyName("b")] public int Brightness { get; set; }
        [JsonPropertyName("c")] public int Contrast { get; set; } = 100;
        [JsonPropertyName("w")] public int Warmth { get; set; }
        [JsonPropertyName("v")] public int? Vibrance { get; set; }
        [JsonPropertyName("g")] public double? Gamma { get; set; }
    }

    public static string Encode(Preset preset)
    {
        var p = preset.Clamped();
        var payload = new Payload
        {
            Name = p.Name,
            Filter = p.FilterEnabled,
            Saturation = p.Color.SaturationPercent,
            Brightness = p.Color.Brightness,
            Contrast = p.Color.ContrastPercent,
            Warmth = p.Color.Warmth,
            Vibrance = p.Vibrance,
            Gamma = p.Gamma,
        };
        var json = JsonSerializer.SerializeToUtf8Bytes(payload, PresetCodeJson.Default.Payload);
        return Prefix + Convert.ToBase64String(json).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    /// <summary>Reads a code. On failure, error says why in plain words.</summary>
    public static bool TryDecode(string? code, out Preset? preset, out string? error)
    {
        preset = null;
        error = null;
        var s = new string((code ?? "").Where(c => !char.IsWhiteSpace(c)).ToArray());
        if (s.Length == 0) { error = "Paste a preset code first."; return false; }
        if (s.Length > MaxCodeLength) { error = "That code is too long to be a Levitas Arc preset."; return false; }
        if (!s.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) { error = "Levitas Arc preset codes start with LA1."; return false; }

        try
        {
            var b64 = s[Prefix.Length..].Replace('-', '+').Replace('_', '/');
            b64 = b64.PadRight(b64.Length + (4 - b64.Length % 4) % 4, '=');
            var payload = JsonSerializer.Deserialize(Convert.FromBase64String(b64), PresetCodeJson.Default.Payload);
            if (payload == null) throw new FormatException();
            preset = new Preset
            {
                Name = payload.Name ?? "",
                FilterEnabled = payload.Filter,
                Color = new ColorSettings
                {
                    SaturationPercent = payload.Saturation,
                    Brightness = payload.Brightness,
                    ContrastPercent = payload.Contrast,
                    Warmth = payload.Warmth,
                },
                Vibrance = payload.Vibrance,
                Gamma = payload.Gamma,
            }.Clamped();
            return true;
        }
        catch (Exception)
        {
            error = "That code is damaged or incomplete. Ask for it again and copy all of it.";
            return false;
        }
    }
}

[JsonSerializable(typeof(PresetCode.Payload))]
internal partial class PresetCodeJson : JsonSerializerContext { }
