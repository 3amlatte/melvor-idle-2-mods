using System.Text.Json;
using System.Text.Json.Serialization;

namespace FeatherValue;

public sealed class Settings
{
    /// <summary>Sale price of one Feathers item, in gold. 4 matches the demo.</summary>
    [JsonPropertyName("Feather Sale Price")]
    public double SalePrice { get; set; } = 4;

    [JsonIgnore]
    public long Price => Math.Clamp(
        (long)Math.Round(SalePrice, MidpointRounding.AwayFromZero),
        0,
        long.MaxValue);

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
            log($"settings.json could not be read, using 4 GP: {e.Message}");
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
