using System.Text.Json;
using System.Text.Json.Serialization;

namespace BigText;

public sealed class Settings
{
    /// <summary>Text size in percent. 100 keeps the normal size.</summary>
    [JsonPropertyName("Big Text (%)")]
    public double BigTextPercent { get; set; } = 100;

    [JsonIgnore]
    public double Scale => Math.Clamp(BigTextPercent, 100, 300) / 100.0;

    static readonly JsonSerializerOptions s_options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static Settings Load(string path, Action<string> log)
    {
        try
        {
            if (File.Exists(path))
            {
                Settings? loaded = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path), s_options);
                if (loaded != null) return loaded;
            }
        }
        catch (Exception e)
        {
            log($"settings.json could not be read, using normal text size: {e.Message}");
        }

        var fresh = new Settings();
        fresh.Save(path, log);
        return fresh;
    }

    public void Save(string path, Action<string> log)
    {
        try { File.WriteAllText(path, JsonSerializer.Serialize(this, s_options)); }
        catch (Exception e) { log($"settings.json could not be saved: {e.Message}"); }
    }
}
