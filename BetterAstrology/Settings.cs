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

    /// <summary>Legacy switch kept in settings.json. Custom art now lives in PetArt; missing PetArt means the game's own Shooty art.</summary>
    [JsonPropertyName("Astrology Custom Pet Icon")]
    public bool CustomPetIcon { get; set; }

    /// <summary>"Flat" or "Storybook" for the included owl art; "Game" (or absent) uses the game's own Shooty icon.</summary>
    [JsonPropertyName("Astrology Pet Art")]
    public string? PetArt { get; set; }

    [JsonIgnore]
    public string EffectivePetArt
    {
        get
        {
            if (string.IsNullOrWhiteSpace(PetArt) ||
                PetArt.Equals("Game", StringComparison.OrdinalIgnoreCase))
                return "Game";
            return PetArt.Equals("Storybook", StringComparison.OrdinalIgnoreCase) ? "Storybook" : "Flat";
        }
    }

    [JsonIgnore]
    public bool UseCustomPet => !EffectivePetArt.Equals("Game", StringComparison.OrdinalIgnoreCase);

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
