using System;
using System.Collections.Generic;
using System.Linq;
using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Components.Milestones;
using GamesByMalcs.Melvor2.Core;
using GamesByMalcs.Melvor2.Core.QueuedTimers;
using GamesByMalcs.Melvor2.Data.Items;
using GamesByMalcs.Melvor2.Data.Recipes;
using GamesByMalcs.Melvor2.Entities;
using GamesByMalcs.Melvor2.Entities.Farming;
using Godot;
using MelvorModLoader;

namespace SeedReturnStandard;

/// <summary>
/// Every successful harvest rolls for seeds of the crop that was planted. The chance scales
/// with Farming level (see <see cref="Chance"/>). The number of seeds returned depends on the
/// crop category: allotment 3, herb 2, tree/flower/orchard 1, mill farm 2, compost 0.
/// Flowers have no harvest; their seed is returned when the flower's bonus ends.
/// </summary>
public sealed class SeedReturnMod : IMod
{
    ModContext _ctx = null!;
    MilestonesSection _section = null!;
    Game? _game;
    FarmingEntity? _farming;
    FarmingPassiveComponent? _passive;
    EventHandler<ValueChangedEventArgs<IRecipeCategory?>>? _categoryChanged;
    int _frame;
    readonly HashSet<string> _unknownCategories = new();
    readonly HashSet<string> _loggedOddSeeds = new();
    readonly HashSet<ActiveFarmingPlot> _trackedPlots = new();
    readonly Dictionary<QueuedTimer, (ActiveFarmingPlot Plot, FarmingRecipe Recipe)> _bonusTimers = new();
    readonly Dictionary<QueuedTimer, FarmingRecipe> _pendingBonus = new();
    readonly HashSet<QueuedTimer> _firedBonus = new();

    public void OnLoad(ModContext ctx)
    {
        _ctx = ctx;
        _section = new MilestonesSection(ctx);
        ctx.Tree.NodeAdded += OnNodeAdded;
        ctx.Frame += OnFrame;
        ctx.Log("Loaded.");
    }

    void OnNodeAdded(Node node)
    {
        // Catch the game view before offline progress is computed, so seeds are returned
        // for harvests that happen during the offline calculation too.
        if (node is GamesByMalcs.Melvor2.GameMenus.GameView) TryAttach();

        // The Milestones window is created once and rebound per skill; track it so the
        // Seed Return section can be shown when Farming is the skill on display.
        if (node is MilestonesView) _section.Track(node);
    }

    void OnFrame()
    {
        if (++_frame % 30 != 0) return;   // twice a second
        TryAttach();
        ProcessPendingBonus();
        if (_farming != null) _section.Update(_farming);
    }

    void TryAttach()
    {
        Game? game = GameAccess.CurrentGame;
        if (game is not { IsSaveLoaded: true }) return;
        if (ReferenceEquals(game, _game)) return;

        Detach();
        _game = game;

        if (!game.Entities.TryGetObjectById("MelvorBase:Farming", out GameEntity? entity) || entity is not FarmingEntity farming)
        {
            _ctx.Log("The Farming entity was not found; seed returns are off for this character.");
            return;
        }

        _farming = farming;
        _passive = farming.Passive;
        _passive.RecipeHarvested += OnRecipeHarvested;
        foreach (ActiveFarmingPlot plot in _passive.ActivePlots.Values)
            TrackPlot(plot);

        // Choosing a real milestone category brings the list back from the Seed Return table.
        _categoryChanged = (_, _) => _section.ShowList();
        farming.Milestones.SelectedCategoryChanged += _categoryChanged;

        _ctx.Log("Farming categories: " + string.Join(", ",
            _passive.ActiveCategories.Keys.Select(c => $"{c.Id} ({c.DisplayName.Text})")));
        _ctx.Log($"Ready. Farming level {_passive.Experience.Level} -> {Chance.Percent(_passive.Experience.Level)}% seed return chance.");
    }

    void Detach()
    {
        if (_passive != null)
        {
            try { _passive.RecipeHarvested -= OnRecipeHarvested; }
            catch { /* the old game may already be disposed */ }
            _passive = null;
        }
        if (_farming != null && _categoryChanged != null)
        {
            try { _farming.Milestones.SelectedCategoryChanged -= _categoryChanged; }
            catch { /* the old game may already be disposed */ }
        }
        foreach (ActiveFarmingPlot plot in _trackedPlots)
        {
            try { plot.StateChanged -= OnPlotStateChanged; }
            catch { /* the old game may already be disposed */ }
        }
        _trackedPlots.Clear();

        foreach (QueuedTimer timer in _bonusTimers.Keys.Concat(_pendingBonus.Keys))
        {
            try { timer.Fired -= OnBonusTimerFired; }
            catch { /* the old game may already be disposed */ }
        }
        _bonusTimers.Clear();
        _pendingBonus.Clear();
        _firedBonus.Clear();

        _categoryChanged = null;
        _farming = null;
        _game = null;
    }

    void OnRecipeHarvested(object? sender, FarmingRecipeHarvestedEventArgs e)
    {
        ReturnSeeds(e.Recipe, null);
    }

    void TrackPlot(ActiveFarmingPlot plot)
    {
        if (!_trackedPlots.Add(plot)) return;
        plot.StateChanged += OnPlotStateChanged;
        TrackBonusTimer(plot);
    }

    void OnPlotStateChanged(object? sender, ValueChangedEventArgs<IFarmingPlotState> e)
    {
        if (sender is not ActiveFarmingPlot plot) return;

        if (IsProvidingBonus(e.NewValue))
        {
            TrackBonusTimer(plot);
            return;
        }

        if (!IsProvidingBonus(e.OldValue)) return;

        // The flower stopped providing its bonus. It either finished naturally or the player
        // cleared it early; only the timer's Fired event can tell them apart, so decide on the
        // next frame after both events have run.
        QueuedTimer? timer = e.OldValue.Timer;
        if (timer == null) return;
        if (_bonusTimers.Remove(timer, out var entry))
            _pendingBonus[timer] = entry.Recipe;
    }

    void TrackBonusTimer(ActiveFarmingPlot plot)
    {
        IFarmingPlotState state = plot.State;
        if (!IsProvidingBonus(state)) return;

        QueuedTimer? timer = state.Timer;
        ActiveFarmingRecipe? active = state.Recipe;
        if (timer == null || active == null) return;
        if (_bonusTimers.ContainsKey(timer) || _pendingBonus.ContainsKey(timer)) return;

        // Flowers do not produce a harvest: they provide a bonus for a while and then the
        // plot clears. Their seed is returned when that bonus timer runs out.
        _bonusTimers.Add(timer, (plot, active.Recipe));
        timer.Fired += OnBonusTimerFired;
    }

    void OnBonusTimerFired(object? sender, EventArgs e)
    {
        if (sender is QueuedTimer timer) _firedBonus.Add(timer);
    }

    void ProcessPendingBonus()
    {
        if (_pendingBonus.Count == 0) return;

        foreach (var (timer, recipe) in _pendingBonus.ToList())
        {
            _pendingBonus.Remove(timer);
            timer.Fired -= OnBonusTimerFired;
            if (_firedBonus.Remove(timer))
                ReturnSeeds(recipe, "bonus ended");
        }

        foreach (QueuedTimer timer in _firedBonus.ToList())
        {
            if (!_bonusTimers.ContainsKey(timer))
                _firedBonus.Remove(timer);
        }
    }

    static bool IsProvidingBonus(IFarmingPlotState state) =>
        state.Recipe != null &&
        state.Products == null &&
        state.Timer != null &&
        !state.CanHarvest &&
        !state.CanWater &&
        !state.CanPlant &&
        state.CanReset;

    void ReturnSeeds(FarmingRecipe recipe, string? source)
    {
        if (_passive == null) return;

        int percent = Chance.Percent(_passive.Experience.Level);

        int count = SeedCountFor(recipe.Category);
        if (count <= 0) return;

        // The seed is normally the ingredient whose name contains "Seed". Some recipes
        // (flowers, for example) list another ingredient first, so do not rely on order.
        Item? seed = recipe.Ingredients.Items
            .Select(entry => entry.Item)
            .FirstOrDefault(item => item.DisplayName.ToString()
                .Contains("seed", StringComparison.OrdinalIgnoreCase));
        seed ??= recipe.Ingredients.Items.FirstOrDefault()?.Item;

        if (seed == null)
        {
            _ctx.Log($"No seed ingredient found for {recipe.DisplayName.Text}; nothing returned.");
            return;
        }

        if (!seed.DisplayName.ToString().Contains("seed", StringComparison.OrdinalIgnoreCase) && _loggedOddSeeds.Add(recipe.Id))
        {
            _ctx.Log($"{recipe.DisplayName.Text}: using '{seed.DisplayName}' as the seed (no ingredient name contained 'Seed').");
        }

        // Below 100%: one roll. At or above 100%: one guaranteed batch per 100%, with the
        // remainder as a chance for one more batch.
        int guaranteed = percent / 100;
        int remainder = percent % 100;
        int added = 0;

        for (int i = 0; i < guaranteed; i++)
            added += _passive.Inventory.AddQuantity(seed, count);

        if (remainder > 0 && Random.Shared.Next(100) < remainder)
            added += _passive.Inventory.AddQuantity(seed, count);

        if (added > 0)
        {
            string from = source == null ? recipe.DisplayName.Text : $"{recipe.DisplayName.Text}, {source}";
            _ctx.Log($"+{added} {seed.DisplayName.GetPluralText(added)} from {from} " +
                     $"({recipe.Category.DisplayName.Text}, {percent}% chance).");
        }
    }

    int SeedCountFor(FarmingCategory category)
    {
        string key = (category.Id + " " + category.DisplayName.Text).ToLowerInvariant();

        if (key.Contains("compost")) return 0;
        if (key.Contains("allotment")) return 3;
        if (key.Contains("herb")) return 2;
        if (key.Contains("mill") || key.Contains("grain")) return 2;
        if (key.Contains("tree") || key.Contains("orchard") || key.Contains("flower")) return 1;

        if (_unknownCategories.Add(category.Id))
            _ctx.Log($"Unknown farming category '{category.Id}' ({category.DisplayName.Text}); no seeds returned for it yet.");
        return 0;
    }
}
