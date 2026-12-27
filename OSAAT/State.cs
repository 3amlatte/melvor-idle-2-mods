using System.Text.Json;
using System.Text.Json.Serialization;

namespace OSAAT;

internal static class OsaatPhase
{
    public const string Welcome = "Welcome";
    public const string Choose = "Choose";
    public const string Training = "Training";
    public const string Celebrate = "Celebrate";
    public const string Complete = "Complete";
}

/// <summary>Per-save OSAAT run state. Stored next to the mod, never in the save file.</summary>
internal sealed class OsaatState
{
    static readonly JsonSerializerOptions s_json = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    public string Mode { get; set; } = "OSAAT";
    public string Phase { get; set; } = OsaatPhase.Welcome;
    public string ActiveSkill { get; set; } = "";

    [JsonIgnore]
    public bool IsOsaat => string.Equals(Mode, "OSAAT", StringComparison.OrdinalIgnoreCase);

    public static OsaatState? Load(string path, Action<string> log)
    {
        try
        {
            if (!File.Exists(path)) return null;
            return JsonSerializer.Deserialize<OsaatState>(File.ReadAllText(path), s_json);
        }
        catch (Exception e)
        {
            log($"OSAAT state could not be read ({e.Message}); treating this as a standard character.");
            return null;
        }
    }

    public void Save(string path, Action<string> log)
    {
        try
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(path, JsonSerializer.Serialize(this, s_json));
        }
        catch (Exception e)
        {
            log($"OSAAT state could not be saved: {e.Message}");
        }
    }
}
