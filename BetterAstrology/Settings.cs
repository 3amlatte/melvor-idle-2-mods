using System.Text.Json;
using System.Text.Json.Serialization;

namespace BetterAstrology;

public sealed class Settings
{
    [JsonPropertyName("Astrology Knowledge Multiplier")]
    public double KnowledgeMultiplier { get; set; } = 1.0;

    [JsonPropertyName("Astrology XP Multiplier")]
    public double XpMultiplier { get; set; } = 1.0;

    [JsonPropertyName("Astrology Sighting Multiplier")]
    public double SightingMultiplier { get; set; } = 1.0;

    [JsonPropertyName("Astrology Gold Drops")]
    public bool GoldDrops { get; set; } = true;

    [JsonPropertyName("Astrology Shooty Bonus")]
    public bool ShootyBonus { get; set; } = true;

    [JsonPropertyName("Astrology Constellation Colour")]
    public string ConstellationColour { get; set; } = "Gold";

    [JsonPropertyName("Astrology Custom Pet Icon")]
    public bool CustomPetIcon { get; set; } = true;

    /// <summary>Flat (default), Storybook (original detailed owl) or Game.</summary>
    [JsonPropertyName("Astrology Pet Art")]
    public string? PetArt { get; set; }

    [JsonIgnore]
    public string EffectivePetArt =>
        string.IsNullOrWhiteSpace(PetArt)
            ? (CustomPetIcon ? "Flat" : "Game")
            : PetArt!;

    [JsonIgnore]
    public double KnowledgeBonus => Math.Clamp(KnowledgeMultiplier, 1.0, 10.0) - 1.0;

    [JsonIgnore]
    public double XpBonus => Math.Clamp(XpMultiplier, 1.0, 10.0) - 1.0;

    [JsonIgnore]
    public double SightingMultiplierValue => Math.Clamp(SightingMultiplier, 1.0, 10.0);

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
            log($"settings.json could not be read, using 1x multipliers: {e.Message}");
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
