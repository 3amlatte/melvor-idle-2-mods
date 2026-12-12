using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Components.CombatEffects;
using GamesByMalcs.Melvor2.Data;
using GamesByMalcs.Melvor2.Entities;
using GamesByMalcs.Melvor2.Entities.Farming;
using GamesByMalcs.Melvor2.Localization;
using GamesByMalcs.Melvor2.Modifiers;
using Godot;
using MelvorModLoader;

namespace FarmingMultipliers;

/// <summary>
/// Two Farming bonuses in one private mod:
///   - the grain mill runs 5x faster, the same 5x interval cut Speedy Mill uses;
///   - crops yield a configurable multiple of their normal produce.
/// Both are normal game modifiers, so the mill screen, harvest results and offline progress
/// all see them. Nothing is written to the save.
/// </summary>
public sealed class FarmingMultipliersMod : IMod
{
    sealed class Source(string name) : INamedObject
    {
        public ILocalizedString DisplayName { get; } = new LocalizedString(name);
    }

    static readonly Source MillSource = new("Farming Multipliers: 400% faster mill");
    static readonly Source CropSource = new("Farming Multipliers: crop output");

    // 400% faster production means the interval is one fifth of normal (5x throughput).
    const double MillIntervalMultiplier = 1.0 / 5.0 - 1.0;

    const string SettingKey = "CropOutputMultiplier";

    ModContext _ctx = null!;
    Game? _game;
    ModifierSystem? _mods;
    ModifierValues? _millValues;
    ModifierValues? _cropValues;
    FarmingGrainMillComponent? _mill;
    Game? _earlyGame;
    string _settingsPath = "";
    DateTime _settingsStamp;
    double _cropMultiplier = 1.0;
    string _loggedRecipeId = "";
    int _frame;

    public void OnLoad(ModContext ctx)
    {
        _ctx = ctx;
        _settingsPath = Path.Combine(ctx.Directory, "settings.json");
        EnsureSettings();
        LoadSettings();

        ctx.Tree.NodeAdded += OnNodeAdded;
        ctx.Frame += OnFrame;
        ctx.Frame += SubscribeSaveLoaded;

        _ctx.Log($"Loaded. Mill 5x faster; crop output x{_cropMultiplier:0.##}.");
    }

    void EnsureSettings()
    {
        try
        {
            if (File.Exists(_settingsPath)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(_settingsPath) ?? ".");
            var defaults = new JsonObject { [SettingKey] = 1.0 };
            File.WriteAllText(_settingsPath, defaults.ToJsonString(new JsonSerializerOptions
            {
                WriteIndented = true
            }));
        }
        catch (Exception e)
        {
            _ctx.Log($"Could not write settings.json: {e.Message}");
        }
    }

    void LoadSettings()
    {
        try
        {
            _settingsStamp = File.Exists(_settingsPath)
                ? File.GetLastWriteTimeUtc(_settingsPath)
                : DateTime.MinValue;

            if (!File.Exists(_settingsPath))
            {
                _cropMultiplier = 1.0;
                return;
            }

            JsonNode? root = JsonNode.Parse(File.ReadAllText(_settingsPath));
            double value = root?[SettingKey] is JsonValue node && node.TryGetValue(out double parsed)
                ? parsed
                : 1.0;
            _cropMultiplier = Math.Clamp(value, 1.0, 10.0);
        }
        catch (Exception e)
        {
            _cropMultiplier = 1.0;
            _ctx.Log($"Could not read settings.json: {e.Message}");
        }
    }

    void SubscribeSaveLoaded()
    {
        Game? game = GameAccess.CurrentGame;
        if (game == null || ReferenceEquals(game, _earlyGame)) return;

        try { if (_earlyGame != null) _earlyGame.SaveLoaded -= OnGameSaveLoaded; } catch { }
        _earlyGame = game;
        try { game.SaveLoaded += OnGameSaveLoaded; } catch { }
    }

    void OnGameSaveLoaded(object? sender, EventArgs e)
    {
        // Fires before the game runs load-time offline ticks, so the mill and the crop
        // multiplier are already in place for offline progress.
        _game = null;
        TryBind();
    }

    void OnNodeAdded(Node node)
    {
        if (node is GamesByMalcs.Melvor2.GameMenus.GameView) TryBind();
    }

    void OnFrame()
    {
        if (++_frame % 30 != 0) return;   // twice a second

        if (File.Exists(_settingsPath))
        {
            DateTime stamp = File.GetLastWriteTimeUtc(_settingsPath);
            if (stamp != _settingsStamp)
            {
                LoadSettings();
                Reapply();
            }
        }

        TryBind();
        LogInterval();
    }

    void Reapply()
    {
        Detach();
        TryBind();
        _ctx.Log($"Crop output multiplier is now x{_cropMultiplier:0.##}.");
    }

    void TryBind()
    {
        Game? game = GameAccess.CurrentGame;
        if (game is not { IsSaveLoaded: true }) return;
        if (ReferenceEquals(game, _game)) return;

        Detach();
        _game = game;

        if (!game.Entities.TryGetObjectById("MelvorBase:Farming", out GameEntity? entity) ||
            entity is not FarmingEntity farming)
        {
            _ctx.Log("The Farming entity was not found; the Farming bonuses are off for this character.");
            return;
        }

        _mill = farming.GrainMill;
        _mods = Accessors.ModifiersOf(game);

        bool speedyMillInstalled = SpeedyMillInstalled();

        try
        {
            if (speedyMillInstalled)
            {
                // Speedy Mill already applies the same mill modifier; adding ours too would
                // multiply the speed again (5x x 5x), so only the crop bonus is applied.
                _ctx.Log("Speedy Mill is installed, so Farming Multipliers leaves the mill speed to it.");
            }
            else
            {
                _millValues = BuildMillValues(game);
                _mods.AddOrUpdate(MillSource, _millValues, MillIntervalMultiplier);
                _ctx.Log($"Grain mill speed applied: interval x{MillIntervalMultiplier:0.###} " +
                         $"(base {_mill.BaseGrainMillInterval:N0} ms).");
            }

            if (_cropMultiplier > 1.0001)
            {
                _cropValues = BuildCropValues(game);
                _mods.AddOrUpdate(CropSource, _cropValues, _cropMultiplier - 1.0);
                _ctx.Log($"Crop output applied: x{_cropMultiplier:0.##}.");
            }
            else
            {
                _ctx.Log("Crop output multiplier is 1x (normal).");
            }
        }
        catch (Exception e)
        {
            _millValues = null;
            _cropValues = null;
            _ctx.Log($"Farming Multipliers could not apply a modifier: {e.GetType().Name}: {e.Message}");
        }
    }

    bool SpeedyMillInstalled()
    {
        string? modsRoot = Directory.GetParent(_ctx.Directory)?.FullName;
        if (string.IsNullOrEmpty(modsRoot)) return false;
        return File.Exists(Path.Combine(modsRoot, "SpeedyMill", "SpeedyMill.dll"));
    }

    void LogInterval()
    {
        if (_mill?.SelectedRecipe is not { } selected) return;
        if (selected.Recipe.Id == _loggedRecipeId) return;

        _loggedRecipeId = selected.Recipe.Id;
        try
        {
            _ctx.Log($"Grain mill interval for {selected.Recipe.DisplayName.Text}: " +
                     $"{selected.Stats.Interval.Value:N0} ms (base {_mill.BaseGrainMillInterval:N0} ms).");
        }
        catch
        {
            _loggedRecipeId = "";
        }
    }

    void Detach()
    {
        if (_millValues != null || _cropValues != null)
        {
            try { _mods?.Remove(MillSource); } catch { /* old game */ }
            try { _mods?.Remove(CropSource); } catch { /* old game */ }
        }

        _millValues = null;
        _cropValues = null;
        _mods = null;
        _mill = null;
        _game = null;
        _loggedRecipeId = "";
    }

    static ModifierValues BuildMillValues(Game game)
    {
        // Component-only context: every recipe of the Farming grain mill.
        const string context =
            "{\"Component\": {\"Entity\": \"MelvorBase:Farming\", \"Component\": \"GrainMill\"}}";

        string json =
            "{\"Stat\": {\"StatsType\": \"MelvorBase:GrainMill\", \"Name\": \"PercentInterval\"}, " +
            "\"Value\": 1, \"LocalContext\": " + context + ", " +
            "\"FromContext\": null, \"Condition\": null, \"Scaling\": null}";

        return Values(game, json);
    }

    static ModifierValues BuildCropValues(Game game)
    {
        // Every Farming harvest: allotments, herbs, trees, flowers and orchard fruit.
        const string context =
            "{\"Component\": {\"Entity\": \"MelvorBase:Farming\", \"Component\": \"Passive\"}}";

        string json =
            "{\"Stat\": {\"StatsType\": \"MelvorBase:FarmingAction\", \"Name\": \"PercentProductQuantity\"}, " +
            "\"Value\": 1, \"LocalContext\": " + context + ", " +
            "\"FromContext\": null, \"Condition\": null, \"Scaling\": null}";

        return Values(game, json);
    }

    static ModifierValues Values(Game game, string json)
    {
        var value = new ComponentModifierValue(game.Data, JsonDocument.Parse(json).RootElement);
        return new ModifierValues(
            new List<GlobalModifierValue>(),
            new List<ComponentModifierValue> { value },
            new List<CombatEffectModifierValue>());
    }
}
