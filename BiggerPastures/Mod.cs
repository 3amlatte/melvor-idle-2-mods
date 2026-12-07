using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Data;
using GamesByMalcs.Melvor2.Entities.Ranching;
using Godot;
using MelvorModLoader;

namespace BiggerPastures;

/// <summary>
/// Multiplies RanchingEnclosure.AnimalLimit for every enclosure type in the game's data.
/// The limit is read live by the enclosure logic and the Ranching UI, so no game code is
/// patched; nothing is written to the save.
/// </summary>
public sealed class BiggerPasturesMod : IMod
{
    sealed class ModSettings
    {
        public int AnimalLimitMultiplier { get; set; } = 2;
    }

    static readonly JsonSerializerOptions s_json = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    ModContext _ctx = null!;
    Game? _applied;
    int _frame;
    int _multiplier = 2;
    DateTime _settingsStamp;
    string _settingsPath = "";
    readonly Dictionary<RanchingEnclosure, int> _baseLimits = new();

    public void OnLoad(ModContext ctx)
    {
        _ctx = ctx;
        _settingsPath = Path.Combine(ctx.Directory, "settings.json");
        LoadSettings(createIfMissing: true);
        ctx.Tree.NodeAdded += OnNodeAdded;
        ctx.Frame += OnFrame;
        ctx.Log($"Loaded. Animal limit multiplier: {_multiplier}x.");
    }

    void OnNodeAdded(Node node)
    {
        if (node is GamesByMalcs.Melvor2.GameMenus.GameView) TryApply();
    }

    void OnFrame()
    {
        if (++_frame % 30 != 0) return;   // twice a second
        ReloadSettingsIfChanged();
        TryApply();
    }

    void LoadSettings(bool createIfMissing)
    {
        try
        {
            if (!File.Exists(_settingsPath))
            {
                if (createIfMissing)
                {
                    File.WriteAllText(_settingsPath,
                        JsonSerializer.Serialize(new ModSettings(), s_json));
                }
                _multiplier = 2;
            }
            else
            {
                ModSettings? settings = JsonSerializer.Deserialize<ModSettings>(
                    File.ReadAllText(_settingsPath), s_json);
                _multiplier = Math.Clamp(settings?.AnimalLimitMultiplier ?? 2, 1, 10);
            }

            _settingsStamp = File.Exists(_settingsPath)
                ? File.GetLastWriteTimeUtc(_settingsPath)
                : DateTime.MinValue;
        }
        catch (Exception e)
        {
            _ctx.Log("settings.json could not be read: " + e.Message);
            _multiplier = 2;
        }
    }

    void ReloadSettingsIfChanged()
    {
        try
        {
            if (!File.Exists(_settingsPath)) return;
            DateTime stamp = File.GetLastWriteTimeUtc(_settingsPath);
            if (stamp == _settingsStamp) return;

            _settingsStamp = stamp;
            int previous = _multiplier;
            LoadSettings(createIfMissing: false);
            if (_multiplier != previous)
            {
                _applied = null;
                _ctx.Log($"Animal limit multiplier changed to {_multiplier}x.");
            }
        }
        catch (Exception e)
        {
            _ctx.Log("settings.json could not be reloaded: " + e.Message);
        }
    }

    void TryApply()
    {
        Game? game = GameAccess.CurrentGame;
        if (game is not { IsSaveLoaded: true }) return;
        if (ReferenceEquals(game, _applied)) return;

        _applied = game;
        try
        {
            IReadOnlyDataRegistry<RanchingEnclosure> registry =
                game.Data.GetDataRegistryOutput<RanchingEnclosure>();
            int changed = 0;

            foreach (RanchingEnclosure enclosure in registry.GetAllObjects())
            {
                if (!_baseLimits.TryGetValue(enclosure, out int baseLimit))
                {
                    baseLimit = enclosure.AnimalLimit;
                    if (baseLimit <= 0) continue;
                    _baseLimits[enclosure] = baseLimit;
                }

                int newLimit = Math.Max(1, baseLimit * _multiplier);
                int current = enclosure.AnimalLimit;
                if (current == newLimit) continue;

                Accessors.SetAnimalLimit(enclosure, newLimit);
                _ctx.Log($"{enclosure.DisplayName.Text}: {current} -> {newLimit} animals");
                changed++;
            }

            _ctx.Log($"Applied {_multiplier}x animal limits to {changed} enclosure type(s).");
        }
        catch (Exception e)
        {
            _ctx.Log($"Could not apply the enclosure limits: {e.GetType().Name}: {e.Message}");
        }
    }
}
