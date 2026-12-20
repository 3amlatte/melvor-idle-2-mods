using System;
using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Components.RareEvents;
using GamesByMalcs.Melvor2.Entities;
using GamesByMalcs.Melvor2.Entities.Astrology;
using GamesByMalcs.Melvor2.Localization;

namespace MelvorAuto;

/// <summary>
/// Automatically activates Aurora rare events when they appear (the Activate Now
/// button on the Rare Events panel), including skill/combat Auroras and the global
/// Astrology Aurora. Blue Moon and Blood Moon are left for the player.
/// </summary>
internal sealed class AutoAurora
{
    readonly Func<Settings> _settings;
    readonly Action<string> _log;
    Game? _game;
    bool _failureLogged;

    public AutoAurora(Func<Settings> settings, Action<string> log)
    {
        _settings = settings;
        _log = log;
    }

    public void Bind(Game game)
    {
        _game = game;
        _failureLogged = false;
    }

    public void Unbind()
    {
        _game = null;
        _failureLogged = false;
    }

    public void Tick()
    {
        if (_game == null || !_settings().AutoAurora) return;
        try
        {
            foreach (GameEntity entity in _game.Entities.GetAllObjects())
            {
                if (entity is IRareEventsEntity rareEntity)
                {
                    ActiveRareBonusesEvent? active = rareEntity.RareEvents?.ActiveBonuses;
                    if (active is { IsActivated: false } && IsAurora(active.Event?.Id, active.Event?.DisplayName))
                    {
                        active.Activate();
                        if (active.IsActivated)
                            _log($"Auto Aurora: activated {NameOf(active.Event?.DisplayName)}.");
                    }
                }

                foreach (var component in entity.Components.Values)
                {
                    if (component is not AstrologyActionComponent astrology) continue;
                    ActiveBonusesEvent? active = astrology.ActiveBonuses;
                    if (active is { IsActivated: false } && IsAurora(active.Event?.Id, active.Event?.DisplayName))
                    {
                        active.Activate();
                        if (active.IsActivated)
                            _log($"Auto Aurora: activated {NameOf(active.Event?.DisplayName)}.");
                    }
                }
            }
        }
        catch (Exception e)
        {
            if (!_failureLogged)
            {
                _failureLogged = true;
                _log("Auto Aurora failed: " + e.Message);
            }
        }
    }

    static bool IsAurora(string? id, PluralString? displayName)
    {
        string text = (id ?? "") + " " + NameOf(displayName);
        return text.Contains("aurora", StringComparison.OrdinalIgnoreCase);
    }

    static string NameOf(PluralString? displayName)
    {
        try { return displayName?.GetPluralText(1) ?? "Aurora"; }
        catch { return "Aurora"; }
    }
}
