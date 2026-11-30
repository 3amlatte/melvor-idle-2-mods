using System.Text.Json;
using System.Text.Json.Serialization;

namespace MelvorTown;

public sealed record UpgradeDef(
    string Id, string Name, string Description, int PopRequired, int FoodCost,
    string? Requires = null, int Max = 1);

public sealed class MerchantOffer
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public long Price { get; set; }
    public int Quantity { get; set; }
    public int Bought { get; set; }
    public int PackSize { get; set; } = 1;
    public bool TownItem { get; set; }
}

public sealed class TownState
{
    public static readonly UpgradeDef[] Upgrades =
    {
        new("cottage", "Cottage", "+2 population capacity. A thatched cottage joins the town.", 3, 30),
        new("grove", "Tree Grove", "+1 tree plot. Forage food from the grove.", 2, 20),
        new("farm", "New Farm", "+1 farm plot. More carrots and chickens.", 4, 60),
        new("quarry", "Quarry", "Automatically gathers stone over time.", 5, 120, "farm"),
        new("timber", "Timber House", "+4 population capacity. A two-storey house.", 8, 150, "cottage"),
        new("school", "School", "Population grows faster and lessons can be funded.", 12, 260, "timber"),
        new("manor", "Manor", "+8 population capacity. A stone manor for a growing town.", 16, 400, "school"),
        new("balloon", "Hot Air Balloon", "Scout the roads; merchants visit twice as often.", 20, 650, "manor"),
    };

    public double Food { get; set; } = 28;
    public string TownName { get; set; } = "";
    public double Stone { get; set; }
    public double Logs { get; set; }
    public int Population { get; set; } = 2;
    public int Workers { get; set; }
    public int TownHallLevel { get; set; } = 1;
    public int Lessons { get; set; }
    public bool Paused { get; set; }
    public bool AlwaysMerchant { get; set; } = true;
    public bool ShowRates { get; set; } = true;
    public bool MerchantHere { get; set; }
    public double MerchantTimer { get; set; } = 10800;
    public double MerchantLeft { get; set; }

    public const double MerchantVisitSeconds = 15 * 60;     // 15 real minutes in town
    public const double MerchantIntervalSeconds = 3 * 3600; // arrives every 3 real hours
    public const double FoodPerPersonPerMinute = 1.5;       // every resident eats this much
    public List<MerchantOffer> Offers { get; set; } = new();
    public HashSet<string> Perks { get; set; } = new();
    public Dictionary<string, int> Owned { get; set; } = new()
    {
        ["cottage"] = 1,
        ["farm"] = 1,
        ["grove"] = 1,
    };
    public long LastMs { get; set; }

    [JsonIgnore] public double HarvestCooldown { get; set; }
    [JsonIgnore] public double ForageCooldown { get; set; }
    [JsonIgnore] public double ScoutCooldown { get; set; }
    [JsonIgnore] double _stoneAcc;
    [JsonIgnore] public double LogsCooldown { get; set; }
    [JsonIgnore] double _farmAcc;
    [JsonIgnore] double _growthAcc;
    [JsonIgnore] double _starveAcc;
    [JsonIgnore] string _path = "";

    public event Action? MerchantArrived;

    public bool HasPerk(string id) => Perks.Contains(id);

    public int RequirementTier =>
        Population >= 20 && Has("manor") && HasBalloon ? 4 :
        Population >= 12 && Has("timber") && HasSchool ? 3 :
        Population >= 6 && Has("cottage") && Has("farm") ? 2 : 1;

    public int Tier => Math.Min(TownHallLevel, RequirementTier);

    public int TownHallCost => TownHallLevel switch
    {
        1 => 500,
        2 => 2000,
        3 => 6000,
        _ => 0,
    };

    public bool CanUpgradeTownHall => TownHallLevel < 4 && RequirementTier > TownHallLevel;

    public string TierName => Tier switch
    {
        2 => "Village",
        3 => "Town",
        4 => "Borough",
        _ => "Camp",
    };

    public string TierRequirement => TownHallLevel switch
    {
        1 => RequirementTier >= 2
            ? "Upgrade the Town Hall to level 2 (500 GP) to unlock tier 2."
            : "Next tier: population 6, cottage and farm.",
        2 => RequirementTier >= 3
            ? "Upgrade the Town Hall to level 3 (2,000 GP) to unlock tier 3."
            : "Next tier: population 12, timber house and school.",
        3 => RequirementTier >= 4
            ? "Upgrade the Town Hall to level 4 (6,000 GP) to unlock tier 4."
            : "Next tier: population 20, manor and hot air balloon.",
        _ => "The town is fully grown.",
    };

    public int MerchantSlots => 6 + (Tier - 1) * 2;

    // Tavern and town hall always exist; everything else comes from upgrades.
    public int BuildingCount => 2 + Upgrades.Sum(u => Count(u.Id));

    // Tavern tier drives the baseline mood; food per person shifts it up or down.
    // More modifiers (school, relics, events) will feed in later.
    public int Happiness
    {
        get
        {
            int baseline = 40 + (Tier - 1) * 15;
            double perPerson = Food / Math.Max(1, Population);
            int food = perPerson switch
            {
                >= 5.0 => 10,
                >= 3.0 => 5,
                >= 1.5 => 0,
                >= 0.75 => -10,
                _ => -20,
            };
            return Math.Clamp(baseline + food, 0, 100);
        }
    }

    public int Count(string id) => Owned.TryGetValue(id, out int n) ? n : 0;

    public bool Has(string id) => Count(id) > 0;

    public int Farms => Math.Max(1, Count("farm"));
    public int Groves => Math.Max(1, Count("grove"));
    public bool HasSchool => Has("school");
    public bool HasBalloon => Has("balloon");
    public bool HasQuarry => Has("quarry");

    public int Capacity =>
        4 + Count("cottage") * 2 + Count("timber") * 4 + Count("manor") * 8 +
        (HasPerk("charter") ? 3 : 0);

    public double GrowthInterval =>
        (HasSchool ? 15.0 : 25.0) * (1 - 0.1 * Lessons) * (HasPerk("banner") ? 0.8 : 1.0) *
        (1.2 - Happiness / 250.0);

    public int FarmYield => 4 + (HasPerk("sickle") ? 1 : 0) + (HasPerk("quarrydeed") ? 1 : 0);

    public double FoodProductionPerMinute => Farms * FarmYield * 7.5;

    // More people means a larger drain on the stores.
    public double FoodConsumptionPerMinute => Population * FoodPerPersonPerMinute;

    public double FoodPerMinute => FoodProductionPerMinute - FoodConsumptionPerMinute;

    public void Tick(double dt)
    {
        if (dt <= 0 || Paused) return;
        dt = Math.Min(dt, 2.0);

        HarvestCooldown = Math.Max(0, HarvestCooldown - dt);
        ForageCooldown = Math.Max(0, ForageCooldown - dt);
        ScoutCooldown = Math.Max(0, ScoutCooldown - dt);
        LogsCooldown = Math.Max(0, LogsCooldown - dt);

        // A built quarry keeps producing stone on its own.
        if (HasQuarry)
        {
            _stoneAcc += dt;
            while (_stoneAcc >= 15.0)
            {
                _stoneAcc -= 15.0;
                Stone += 1;
            }
        }

        // Farms: carrots every 8 seconds; chickens add a little anyway.
        _farmAcc += dt;
        while (_farmAcc >= 8.0)
        {
            _farmAcc -= 8.0;
            Food += FarmYield;
        }

        // People eat. A larger population drains the food stores faster.
        Food -= FoodConsumptionPerMinute / 60.0 * dt;

        // Growth.
        if (Population < Capacity && Food > 6 + Population * 2)
        {
            _growthAcc += dt;
            if (_growthAcc >= GrowthInterval)
            {
                _growthAcc = 0;
                Population += 1;
                Food = Math.Max(0, Food - 4);
                if (Population >= Capacity) _growthAcc = 0;
            }
        }
        else
        {
            _growthAcc = 0;
        }

        // Starvation.
        if (Food <= 0)
        {
            Food = 0;
            _starveAcc += dt;
            if (_starveAcc >= 25 && Population > 1)
            {
                _starveAcc = 0;
                Population -= 1;
            }
        }
        else
        {
            _starveAcc = 0;
        }

        // Merchant visits.
        if (AlwaysMerchant)
        {
            if (!MerchantHere)
            {
                MerchantHere = true;
                MerchantArrived?.Invoke();
            }
            MerchantLeft = MerchantVisitSeconds;
        }
        else if (MerchantHere)
        {
            MerchantLeft -= dt;
            if (MerchantLeft <= 0)
            {
                MerchantHere = false;
                MerchantLeft = 0;
                MerchantTimer = MerchantIntervalSeconds *
                                 (HasBalloon ? 0.5 : 1.0) *
                                 (HasPerk("horseshoe") ? 0.75 : 1.0);
            }
        }
        else
        {
            MerchantTimer -= dt;
            if (MerchantTimer <= 0)
            {
                MerchantHere = true;
                MerchantLeft = MerchantVisitSeconds;
                MerchantArrived?.Invoke();
            }
        }
    }

    public bool CanBuy(UpgradeDef def, out string reason)
    {
        if (Count(def.Id) >= def.Max) { reason = "Already built."; return false; }
        if (def.Requires != null && !Has(def.Requires)) { reason = "Needs " + NameOf(def.Requires) + "."; return false; }
        if (Population < def.PopRequired) { reason = $"Needs {def.PopRequired} population."; return false; }
        if (Food < def.FoodCost) { reason = $"Needs {def.FoodCost} food."; return false; }
        reason = "";
        return true;
    }

    public bool Buy(string id, out string message)
    {
        UpgradeDef? def = Upgrades.FirstOrDefault(u => u.Id == id);
        if (def == null) { message = "Unknown upgrade."; return false; }
        if (!CanBuy(def, out string reason)) { message = reason; return false; }

        Food -= def.FoodCost;
        Owned[id] = Count(id) + 1;
        message = def.Name + " built.";
        return true;
    }

    public void Reset()
    {
        Food = 28;
        Stone = 0;
        Logs = 0;
        Population = 2;
        Workers = 0;
        TownHallLevel = 1;
        Lessons = 0;
        Paused = false;
        AlwaysMerchant = true;
        MerchantHere = false;
        MerchantTimer = MerchantIntervalSeconds;
        MerchantLeft = 0;
        Offers = new List<MerchantOffer>();
        Perks = new HashSet<string>();
        Owned = new Dictionary<string, int>
        {
            ["cottage"] = 1,
            ["farm"] = 1,
            ["grove"] = 1,
        };
    }

    public static string NameOf(string id) =>
        Upgrades.FirstOrDefault(u => u.Id == id)?.Name ?? id;

    public void Save()
    {
        if (_path.Length == 0) return;
        try
        {
            LastMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            File.WriteAllText(_path, JsonSerializer.Serialize(this));
        }
        catch { }
    }

    public static TownState Load(string directory)
    {
        string path = Path.Combine(directory, "town.json");
        TownState state;
        try
        {
            state = File.Exists(path)
                ? JsonSerializer.Deserialize<TownState>(File.ReadAllText(path)) ?? new TownState()
                : new TownState();
        }
        catch
        {
            state = new TownState();
        }

        state._path = path;
        state.UpgradesSetup();

        // Catch up while the game was closed, capped at 8 hours.
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        if (state.LastMs > 0)
        {
            double seconds = Math.Clamp((now - state.LastMs) / 1000.0, 0, 8 * 3600);
            while (seconds > 0)
            {
                double step = Math.Min(2, seconds);
                state.Tick(step);
                seconds -= step;
            }
        }
        state.LastMs = now;
        return state;
    }

    void UpgradesSetup()
    {
        Owned ??= new Dictionary<string, int>();
        Offers ??= new List<MerchantOffer>();
        Perks ??= new HashSet<string>();
        if (Owned.Count == 0)
        {
            Owned["cottage"] = 1;
            Owned["farm"] = 1;
            Owned["grove"] = 1;
        }
        TownHallLevel = Math.Clamp(TownHallLevel, 1, 4);
        Population = Math.Clamp(Population, 1, Math.Max(1, Capacity));
        Food = Math.Max(0, Food);
        Stone = Math.Max(0, Stone);
        Logs = Math.Max(0, Logs);
    }
}
