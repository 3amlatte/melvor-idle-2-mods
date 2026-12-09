using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GamesByMalcs.Melvor2.Components.CombatFood;
using GamesByMalcs.Melvor2.Components.CombatStats;
using GamesByMalcs.Melvor2.Components.Equipment;
using GamesByMalcs.Melvor2.Components.Inventories;
using GamesByMalcs.Melvor2.Components.ItemBurying;
using GamesByMalcs.Melvor2.Components.Toolbelt;
using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Data;
using GamesByMalcs.Melvor2.Data.Items;
using GamesByMalcs.Melvor2.Entities.Bank;
using GamesByMalcs.Melvor2.Entities.Combat;
using MelvorModLoader;

namespace MelvorAuto;

internal enum BankCategory
{
    Inbox,
    CombatGear,
    MeleeGear,
    RangedGear,
    MagicGear,
    Astrology,
    Slayer,
    SkillTools,
    OresBars,
    WoodSeeds,
    FishFood,
    Cooking,
    CraftFletch,
    Fletch,
    FarmHerbs,
    Ranching,
    PotionsMagic,
    HuntingRanching,
    MonsterDrops,
    Bones,
    Misc,
    Collectables
}

internal sealed class BankPlanTab
{
    public string Label = "";
    public int Count;
    public bool IsNew;
}

internal sealed class BankPlan
{
    public BankConfiguration Before = null!;
    public BankConfiguration Target = null!;
    public int Moves;
    public int NewTabs;
    public int LockedSkipped;
    public int MovedIn;
    public int MovedOut;
    public string? RenameFrom;
    public string? RenameTo;
    public List<BankPlanTab> Tabs = new();
    public List<string> Samples = new();
}

/// <summary>
/// Sorts the bank into category tabs and keeps new items in the right tab.
/// It only moves stacks; it never sells, deletes or changes quantities.
/// </summary>
internal sealed class BankOrganizer
{
    const int DebounceMilliseconds = 900;

    readonly Func<Settings> _settings;
    readonly Action<string> _log;
    BankInventoryComponent? _bank;
    BankConfiguration? _undo;
    List<string>? _undoAfterLabels;

    bool _busy;
    bool _routePending;
    DateTime _routeAt;
    readonly HashSet<Item> _pendingItems = new();

    public BankOrganizer(Func<Settings> settings, Action<string> log, string modsFolder)
    {
        _settings = settings;
        _log = log;

        // Easy Bank Setup and Bank Organizer both take over tab and sort behaviour.
        // Running more than one at once produces broken layouts.
        Conflict =
            Directory.Exists(Path.Combine(modsFolder, "EasyBankSetup")) ||
            Directory.Exists(Path.Combine(modsFolder, "BankOrganizer"));

        if (Conflict)
        {
            _log("Bank Organizer: Easy Bank Setup or Bank Organizer is installed; " +
                 "Melvor Auto's bank organizer will stay off until one is removed.");
        }
    }

    public bool Conflict { get; }
    public bool HasUndo => _undo != null;
    public BankInventoryComponent? Bank => _bank;

    public void Bind(BankInventoryComponent bank)
    {
        _bank = bank;
        _undo = null;
        _undoAfterLabels = null;
        _routePending = false;
        _pendingItems.Clear();
    }

    public void Unbind()
    {
        _bank = null;
        _undo = null;
        _undoAfterLabels = null;
        _routePending = false;
        _pendingItems.Clear();
        _busy = false;
    }

    public void NotifyItemChanged(Item item)
    {
        if (Conflict) return;
        Settings settings = _settings();
        if (!settings.BankOrganizerEnabled || !settings.BankAutoRoute) return;
        if (_busy || _bank == null || GameAccess.IsComputingOffline) return;

        _pendingItems.Add(item);
        _routePending = true;
        _routeAt = DateTime.UtcNow.AddMilliseconds(DebounceMilliseconds);
    }

    public void Tick()
    {
        if (!_routePending || _busy || _bank == null) return;
        if (GameAccess.IsComputingOffline) return;
        if (DateTime.UtcNow < _routeAt) return;

        _routePending = false;
        RouteInbox();
    }

    public BankPlan? BuildPlan(out string error)
    {
        error = "";

        Settings settings = _settings();
        if (Conflict)
        {
            error = "Disable Easy Bank Setup or Bank Organizer before using this.";
            return null;
        }
        if (!settings.BankOrganizerEnabled)
        {
            error = "Enable Bank Organizer first.";
            return null;
        }
        if (_bank == null)
        {
            error = "Load a character first.";
            return null;
        }

        BankConfiguration before = _bank.ExportConfiguration("Melvor Auto undo");
        BankConfiguration target = _bank.ExportConfiguration("Melvor Auto layout");
        List<BankCategory> setupCategories = SetupCategories(settings);
        if (setupCategories.Count == 0)
        {
            error = "Choose at least one category in Quick setup.";
            return null;
        }

        var setupLabels = new HashSet<string>(
            ManagedLabels(settings, setupCategories), StringComparer.OrdinalIgnoreCase);
        HashSet<string> knownLabels = KnownLabels(settings);

        if (target.BankTabsInOrder.Count == 0)
        {
            error = "The bank has no tabs.";
            return null;
        }

        // Keep the game's first tab label as-is. It is always the Inbox for
        // routing purposes, but renaming "Tab 1" confused players.

        var targetIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var targetLabels = new HashSet<string>(
            target.BankTabsInOrder.Select(t => t.Label), StringComparer.OrdinalIgnoreCase);
        var legacyLabels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Ranged Gear"] = "Ranged",
            ["Ammunition"] = "Ranged",
            ["Craft & Fletch"] = "Craft",
            ["Gems"] = "Craft",
            ["Farm & Herbs"] = "Farming",
            ["Wood & Seeds"] = "Wood",
            ["Magic Gear"] = "Magic",
            ["Runes"] = "Magic",
            ["Potions & Magic"] = "Potions",
            ["Hunting & Ranching"] = "Hunter",
            ["Skill Tools"] = "Skilling Items",
            ["Wood"] = "Woodcutting",
            ["Craft"] = "Craft / Beastcraft",
            ["Beastcrafting"] = "Craft / Beastcraft",
            ["Potions"] = "Herb"
        };
        foreach (BankConfiguration.BankTab tab in target.BankTabsInOrder)
        {
            if (!legacyLabels.TryGetValue(tab.Label, out string? newLabel)) continue;
            if (targetLabels.Contains(newLabel)) continue; // Already have the new tab.
            targetLabels.Remove(tab.Label);
            tab.Label = newLabel;
            targetLabels.Add(newLabel);
        }
        for (int i = 0; i < target.BankTabsInOrder.Count; i++)
            targetIndex[target.BankTabsInOrder[i].Label] = i;

        int EnsureTab(string label)
        {
            if (targetIndex.TryGetValue(label, out int existing)) return existing;

            target.BankTabsInOrder.Add(new BankConfiguration.BankTab { Label = label });
            int added = target.BankTabsInOrder.Count - 1;
            targetIndex[label] = added;
            return added;
        }

        foreach (string label in ManagedLabels(settings, setupCategories))
            EnsureTab(label);

        var managed = new HashSet<string>(setupLabels, StringComparer.OrdinalIgnoreCase);
        managed.Add("Inbox");

        var beforeLabels = before.BankTabsInOrder.Select(t => t.Label).ToList();
        var beforeLabelSet = new HashSet<string>(beforeLabels, StringComparer.OrdinalIgnoreCase);

        var originalOrder = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < before.ItemsInOrder.Count; i++)
            originalOrder[before.ItemsInOrder[i].Id] = i;

        var stacks = new Dictionary<Item, (IReadonlyItemStack Stack, int Tab)>();
        for (int i = 0; i < _bank.InventoryTabs.Count; i++)
        {
            foreach (IReadonlyItemStack stack in _bank.InventoryTabs[i].Stacks)
                stacks[stack.Item] = (stack, i);
        }

        var rows = new List<PlanRow>();
        foreach (BankConfiguration.BankItem itemRow in target.ItemsInOrder)
        {
            if (!_bank.ItemRegistry.TryGetObjectById(itemRow.Id, out Item? item) || item == null) continue;
            if (!stacks.TryGetValue(item, out var current)) continue;

            int oldTab = current.Tab;
            int destTab = oldTab;
            bool isManagedOld = oldTab == 0 ||
                knownLabels.Contains(beforeLabels.ElementAtOrDefault(oldTab) ?? "");
            bool leaveUserTab = !settings.BankSortOwnTabs && oldTab != 0 && !isManagedOld;
            string searchText = SearchText(item);

            BankCategory category = BankCategory.Inbox;
            if (!leaveUserTab)
            {
                category = Classify(item, settings, searchText);
                bool autoBuried = IsAutoBuried(item, settings, searchText);
                bool autoOpened = IsAutoOpened(item, settings);

                if (autoBuried || autoOpened)
                {
                    category = BankCategory.Inbox;
                    destTab = 0;
                }
                else if (category == BankCategory.Inbox)
                {
                    destTab = (oldTab == 0 || isManagedOld) ? 0 : oldTab;
                }
                else if (!setupCategories.Contains(category))
                {
                    // The player did not include this category, so keep it out of
                    // the managed tabs. Items already in a managed tab fall back
                    // to Inbox; items in the player's own tabs stay put.
                    destTab = (oldTab == 0 || isManagedOld) ? 0 : oldTab;
                }
                else
                {
                    destTab = EnsureTab(Label(category, settings));
                }

                if (current.Stack.IsLocked && !settings.BankMoveLockedItems)
                    destTab = oldTab;
                if (current.Stack.IsPlaceholder)
                    destTab = oldTab;
            }

            string oldLabel = beforeLabels.ElementAtOrDefault(oldTab) ?? "Inbox";
            string newLabel = target.BankTabsInOrder.ElementAtOrDefault(destTab)?.Label ?? "Inbox";
            bool destManaged = destTab == 0 || managed.Contains(newLabel);
            int subRank = destManaged ? SubRank(category, searchText) : 0;
            int gameOrder = destManaged
                ? (_bank.DefaultSortOrder.TryGetValue(item, out int order) ? order : int.MaxValue)
                : (originalOrder.TryGetValue(item.Id, out int original) ? original : int.MaxValue);

            itemRow.BankTabIndex = destTab;
            itemRow.IsLocked = current.Stack.IsLocked;
            itemRow.IsPlaceholder = current.Stack.IsPlaceholder;

            rows.Add(new PlanRow
            {
                Row = itemRow,
                Item = item,
                OldTab = oldTab,
                DestTab = destTab,
                SubRank = subRank,
                Tier = TierRank(searchText),
                GameOrder = gameOrder,
                StackValue = current.Stack.StackValue,
                OldLabel = oldLabel,
                NewLabel = newLabel,
                Locked = current.Stack.IsLocked
            });
        }

        if (settings.BankRemoveEmptyTabs)
        {
            for (int i = target.BankTabsInOrder.Count - 1; i >= 1; i--)
            {
                string tabLabel = target.BankTabsInOrder[i].Label;
                if (setupLabels.Contains(tabLabel)) continue;
                if (rows.Any(r => r.DestTab == i)) continue;

                target.BankTabsInOrder.RemoveAt(i);
                foreach (PlanRow row in rows)
                {
                    if (row.DestTab > i) row.DestTab--;
                    else if (row.DestTab == i) row.DestTab = 0;
                }
            }

            foreach (PlanRow row in rows)
            {
                row.Row.BankTabIndex = row.DestTab;
                row.NewLabel = target.BankTabsInOrder.ElementAtOrDefault(row.DestTab)?.Label ?? "Inbox";
            }
        }

        AssignTabIcons(target, rows, settings);

        rows.Sort((a, b) =>
        {
            int compare = a.DestTab.CompareTo(b.DestTab);
            if (compare != 0) return compare;
            compare = a.SubRank.CompareTo(b.SubRank);
            if (compare != 0) return compare;
            compare = a.Tier.CompareTo(b.Tier);
            if (compare != 0) return compare;
            compare = a.GameOrder.CompareTo(b.GameOrder);
            if (compare != 0) return compare;
            compare = b.StackValue.CompareTo(a.StackValue);
            if (compare != 0) return compare;
            return string.Compare(a.Item.Id, b.Item.Id, StringComparison.OrdinalIgnoreCase);
        });

        target.ItemsInOrder = rows.Select(r => r.Row).ToList();
        target.ItemSortingType = ItemSortingType.Custom;
        target.AutoSort = before.AutoSort;
        target.AutomaticItemPlaceholder = before.AutomaticItemPlaceholder;

        var plan = new BankPlan
        {
            Before = before,
            Target = target,
            Moves = rows.Count(r => r.OldTab != r.DestTab),
            NewTabs = Math.Max(0, target.BankTabsInOrder.Count - before.BankTabsInOrder.Count),
            LockedSkipped = rows.Count(r => r.Locked && !settings.BankMoveLockedItems)
        };

        for (int i = 0; i < target.BankTabsInOrder.Count; i++)
        {
            string label = target.BankTabsInOrder[i].Label;
            plan.Tabs.Add(new BankPlanTab
            {
                Label = label,
                Count = rows.Count(r => r.DestTab == i),
                IsNew = i >= before.BankTabsInOrder.Count || !beforeLabelSet.Contains(label)
            });
        }

        foreach (PlanRow row in rows.Where(r => r.OldTab != r.DestTab).Take(12))
            plan.Samples.Add($"{row.Item.DisplayName.GetPluralText(1)}: {row.OldLabel} -> {row.NewLabel}");

        return plan;
    }

    /// <summary>
    /// Turns one tab into the chosen category. Matching stacks are pulled in from
    /// the rest of the bank and non-matching stacks are moved back to the Inbox.
    /// A negative tab index creates a new tab instead.
    /// </summary>
    public BankPlan? BuildPlanForTab(int tabIndex, BankCategory category, out string error)
    {
        error = "";

        Settings settings = _settings();
        if (Conflict)
        {
            error = "Disable Easy Bank Setup or Bank Organizer before using this.";
            return null;
        }
        if (!settings.BankOrganizerEnabled)
        {
            error = "Enable Auto Sorter first.";
            return null;
        }
        if (_bank == null)
        {
            error = "Load a character first.";
            return null;
        }

        bool createNew = tabIndex < 0;
        BankConfiguration before = _bank.ExportConfiguration("Melvor Auto undo");
        BankConfiguration target = _bank.ExportConfiguration("Melvor Auto tab sort");

        if (target.BankTabsInOrder.Count == 0)
        {
            error = "The bank has no tabs.";
            return null;
        }
        if (!createNew && tabIndex >= target.BankTabsInOrder.Count)
        {
            error = "That tab no longer exists.";
            return null;
        }
        if (!createNew && tabIndex == 0 && category != BankCategory.Inbox)
        {
            error = "The first tab is always the Inbox. Pick another tab or create a new one.";
            return null;
        }
        if (createNew && category == BankCategory.Inbox)
        {
            error = "The Inbox tab already exists.";
            return null;
        }

        string label = Label(category, settings);
        if (!createNew && tabIndex == 0 && category == BankCategory.Inbox)
            label = target.BankTabsInOrder[0].Label;
        for (int i = 0; i < target.BankTabsInOrder.Count; i++)
        {
            if (createNew || i != tabIndex)
            {
                if (string.Equals(target.BankTabsInOrder[i].Label, label, StringComparison.OrdinalIgnoreCase))
                {
                    error = $"Another tab is already called \"{label}\".";
                    return null;
                }
            }
        }

        int destTab;
        string? renameFrom = null;
        if (createNew)
        {
            destTab = target.BankTabsInOrder.Count;
            target.BankTabsInOrder.Add(new BankConfiguration.BankTab { Label = label });
        }
        else
        {
            destTab = tabIndex;
            renameFrom = target.BankTabsInOrder[tabIndex].Label;
            target.BankTabsInOrder[tabIndex].Label = label;
        }

        var beforeLabels = before.BankTabsInOrder.Select(t => t.Label).ToList();
        var targetLabels = target.BankTabsInOrder.Select(t => t.Label).ToList();
        var beforeLabelSet = new HashSet<string>(beforeLabels, StringComparer.OrdinalIgnoreCase);

        var stacks = new Dictionary<Item, (IReadonlyItemStack Stack, int Tab)>();
        for (int i = 0; i < _bank.InventoryTabs.Count; i++)
        {
            foreach (IReadonlyItemStack stack in _bank.InventoryTabs[i].Stacks)
                stacks[stack.Item] = (stack, i);
        }

        var rows = new List<PlanRow>();
        int originalIndex = 0;
        foreach (BankConfiguration.BankItem itemRow in target.ItemsInOrder)
        {
            int rowIndex = originalIndex++;
            if (!_bank.ItemRegistry.TryGetObjectById(itemRow.Id, out Item? item) || item == null) continue;
            if (!stacks.TryGetValue(item, out var current)) continue;

            int oldTab = current.Tab;
            int destination = oldTab;
            bool inSelectedTab = !createNew && oldTab == destTab;
            bool movable = !current.Stack.IsPlaceholder &&
                           (!current.Stack.IsLocked || settings.BankMoveLockedItems);
            string searchText = SearchText(item);
            bool autoHandled = IsAutoBuried(item, settings, searchText) || IsAutoOpened(item, settings);
            bool matches = MatchesCategory(item, category, settings, searchText);

            if (movable)
            {
                if (autoHandled) destination = 0;
                else if (matches) destination = destTab;
                else if (inSelectedTab) destination = 0;
            }

            int subRank = destination == destTab ? SubRank(category, searchText) : 0;
            int gameOrder = destination == destTab
                ? (_bank.DefaultSortOrder.TryGetValue(item, out int order) ? order : int.MaxValue)
                : rowIndex;

            itemRow.BankTabIndex = destination;
            itemRow.IsLocked = current.Stack.IsLocked;
            itemRow.IsPlaceholder = current.Stack.IsPlaceholder;

            rows.Add(new PlanRow
            {
                Row = itemRow,
                Item = item,
                OldTab = oldTab,
                DestTab = destination,
                SubRank = subRank,
                Tier = TierRank(searchText),
                GameOrder = gameOrder,
                OriginalIndex = rowIndex,
                StackValue = current.Stack.StackValue,
                OldLabel = beforeLabels.ElementAtOrDefault(oldTab) ?? "Inbox",
                NewLabel = targetLabels.ElementAtOrDefault(destination) ?? "Inbox",
                Locked = current.Stack.IsLocked
            });
        }

        AssignTabIcons(target, rows, settings);

        rows.Sort((a, b) =>
        {
            int compare = a.DestTab.CompareTo(b.DestTab);
            if (compare != 0) return compare;

            if (a.DestTab == destTab)
            {
                compare = a.SubRank.CompareTo(b.SubRank);
                if (compare != 0) return compare;
                compare = a.Tier.CompareTo(b.Tier);
                if (compare != 0) return compare;
                compare = a.GameOrder.CompareTo(b.GameOrder);
                if (compare != 0) return compare;
                compare = b.StackValue.CompareTo(a.StackValue);
                if (compare != 0) return compare;
                return string.Compare(a.Item.Id, b.Item.Id, StringComparison.OrdinalIgnoreCase);
            }

            return a.OriginalIndex.CompareTo(b.OriginalIndex);
        });

        target.ItemsInOrder = rows.Select(r => r.Row).ToList();
        target.ItemSortingType = ItemSortingType.Custom;
        target.AutoSort = before.AutoSort;
        target.AutomaticItemPlaceholder = before.AutomaticItemPlaceholder;

        var plan = new BankPlan
        {
            Before = before,
            Target = target,
            Moves = rows.Count(r => r.OldTab != r.DestTab),
            NewTabs = createNew ? 1 : 0,
            LockedSkipped = rows.Count(r => r.Locked && !settings.BankMoveLockedItems),
            MovedIn = rows.Count(r => r.DestTab == destTab && r.OldTab != destTab),
            MovedOut = createNew ? 0 : rows.Count(r => r.OldTab == destTab && r.DestTab != destTab),
            RenameFrom = renameFrom,
            RenameTo = label
        };

        for (int i = 0; i < target.BankTabsInOrder.Count; i++)
        {
            string tabLabel = target.BankTabsInOrder[i].Label;
            plan.Tabs.Add(new BankPlanTab
            {
                Label = tabLabel,
                Count = rows.Count(r => r.DestTab == i),
                IsNew = i >= before.BankTabsInOrder.Count || !beforeLabelSet.Contains(tabLabel)
            });
        }

        foreach (PlanRow row in rows.Where(r => r.OldTab != r.DestTab).Take(12))
            plan.Samples.Add($"{row.Item.DisplayName.GetPluralText(1)}: {row.OldLabel} -> {row.NewLabel}");

        return plan;
    }

    /// <summary>
    /// Adds an empty bank tab at the end of the tab bar. The player can then give
    /// it a type from the Auto Sorter window.
    /// </summary>
    public bool AddTab(out string label, out string message)
    {
        label = "";
        message = "";
        if (_bank == null)
        {
            message = "Load a character first.";
            return false;
        }
        if (Conflict)
        {
            message = "Disable Easy Bank Setup or Bank Organizer first.";
            return false;
        }

        try
        {
            int beforeCount = _bank.InventoryTabs.Count;
            _bank.AddNewTab();
            if (_bank.InventoryTabs.Count <= beforeCount)
            {
                message = "The bank did not allow another tab.";
                return false;
            }

            label = _bank.InventoryTabs[^1].Label;
            message = $"Added bank tab \"{label}\".";
            _log(message);
            return true;
        }
        catch (Exception e)
        {
            message = "Could not add a bank tab: " + e.Message;
            _log(message);
            return false;
        }
    }

    /// <summary>
    /// Deletes every tab except the first and moves all stacks into it, returning
    /// the bank to its default one-tab layout.
    /// </summary>
    public bool ResetBank(out string message)
    {
        message = "";
        if (_bank == null)
        {
            message = "Load a character first.";
            return false;
        }
        if (Conflict)
        {
            message = "Disable Easy Bank Setup or Bank Organizer first.";
            return false;
        }

        _busy = true;
        try
        {
            for (int i = _bank.InventoryTabs.Count - 1; i >= 1; i--)
            {
                _bank.MoveAllTabStacksToTab(i, 0);
                _bank.RemoveTab(i);
            }

            if (_bank.InventoryTabs.Count > 0)
            {
                BankTabInventory first = _bank.InventoryTabs[0];
                first.Label = "Tab 1";
                first.IconItem = null;
                first.ClearAssociatedTags();
            }

            _bank.ItemSortingType = ItemSortingType.Default;
            _bank.IsConfigurationLocked = false;
            _undo = null;
            _undoAfterLabels = null;
            message = "Bank reset to a single tab. All items are back in Tab 1.";
            _log(message);
            return true;
        }
        catch (Exception e)
        {
            message = "Bank reset failed: " + e.Message;
            _log(message);
            return false;
        }
        finally
        {
            _busy = false;
        }
    }

    public bool RemoveEmptyTabs(out int removed, out string message)
    {
        removed = 0;
        message = "";
        if (_bank == null)
        {
            message = "Load a character first.";
            return false;
        }

        try
        {
            for (int i = _bank.InventoryTabs.Count - 1; i >= 1; i--)
            {
                if (_bank.InventoryTabs[i].StackCount == 0)
                {
                    _bank.RemoveTab(i);
                    removed++;
                }
            }
            message = removed == 0
                ? "There are no empty tabs to remove."
                : $"Removed {removed} empty tab(s).";
            _log(message);
            return true;
        }
        catch (Exception e)
        {
            message = "Could not remove empty tabs: " + e.Message;
            _log(message);
            return false;
        }
    }

    public bool Apply(BankPlan plan, out string message)
    {
        if (_bank == null)
        {
            message = "Load a character first.";
            return false;
        }
        if (Conflict)
        {
            message = "Disable Easy Bank Setup or Bank Organizer first.";
            return false;
        }

        _busy = true;
        try
        {
            _undo = plan.Before;
            _undoAfterLabels = plan.Target.BankTabsInOrder
                .Select(t => t.Label)
                .ToList();
            _bank.ImportConfiguration(plan.Target);
            _bank.IsConfigurationLocked = false;

            message = $"Bank Organizer: moved {plan.Moves} stacks into {plan.Target.BankTabsInOrder.Count} tabs" +
                      (plan.NewTabs > 0 ? $" ({plan.NewTabs} new)." : ".");
            _log(message);
            return true;
        }
        catch (Exception e)
        {
            // ImportConfiguration is not transactional. Put the snapshot back if it failed
            // part-way through, so the player is not left with a half-sorted bank.
            try
            {
                _bank.ImportConfiguration(plan.Before);
                _bank.IsConfigurationLocked = false;
            }
            catch { }

            _undo = null;
            _undoAfterLabels = null;
            message = "Bank Organizer failed: " + e.Message;
            _log(message);
            return false;
        }
        finally
        {
            _busy = false;
        }
    }

    public bool Undo(out string message)
    {
        if (_bank == null)
        {
            message = "Load a character first.";
            return false;
        }
        if (_undo == null)
        {
            message = "Nothing to undo. Undo is available until the game restarts.";
            return false;
        }

        // ImportConfiguration removes tabs that are not in the snapshot. If the player
        // added a tab after Apply, undo would delete it, so refuse in that case.
        if (_undoAfterLabels != null)
        {
            var currentLabels = _bank.InventoryTabs.Select(t => t.Label).ToList();
            if (currentLabels.Count != _undoAfterLabels.Count ||
                !currentLabels.SequenceEqual(_undoAfterLabels, StringComparer.OrdinalIgnoreCase))
            {
                message = "Bank tabs changed since Apply. Undo would remove new tabs, so it was not applied.";
                return false;
            }
        }

        _busy = true;
        try
        {
            BankConfiguration snapshot = _undo;
            _bank.ImportConfiguration(snapshot);
            _bank.IsConfigurationLocked = false;
            _undo = null;
            _undoAfterLabels = null;
            message = "Bank Organizer: restored the previous bank layout.";
            _log(message);
            return true;
        }
        catch (Exception e)
        {
            message = "Undo failed: " + e.Message;
            _log(message);
            return false;
        }
        finally
        {
            _busy = false;
        }
    }

    void RouteInbox()
    {
        if (_bank == null || Conflict)
        {
            _pendingItems.Clear();
            return;
        }

        Settings settings = _settings();
        if (!settings.BankOrganizerEnabled || !settings.BankAutoRoute)
        {
            _pendingItems.Clear();
            return;
        }

        var pending = _pendingItems.ToList();
        _pendingItems.Clear();
        if (pending.Count == 0) return;

        BankTabInventory inbox = _bank.InventoryTabs[0];
        var targets = new List<(Item Item, int Tab)>();
        var tabs = _bank.InventoryTabs;

        foreach (Item item in pending)
        {
            int index = -1;
            for (int i = 0; i < inbox.Stacks.Count; i++)
            {
                if (ReferenceEquals(inbox.Stacks[i].Item, item))
                {
                    index = i;
                    break;
                }
            }
            if (index < 0) continue;

            IReadonlyItemStack stack = inbox.Stacks[index];
            if (stack.Quantity <= 0 || stack.IsPlaceholder) continue;
            if (stack.IsLocked && !settings.BankMoveLockedItems) continue;

            string searchText = SearchText(item);
            if (IsAutoBuried(item, settings, searchText) || IsAutoOpened(item, settings)) continue;

            BankCategory category = Classify(item, settings, searchText);
            if (category == BankCategory.Inbox) continue;

            string label = Label(category, settings);
            int tab = -1;
            for (int i = 0; i < tabs.Count; i++)
            {
                if (string.Equals(tabs[i].Label, label, StringComparison.OrdinalIgnoreCase))
                {
                    tab = i;
                    break;
                }
            }
            if (tab > 0) targets.Add((item, tab));
        }

        if (targets.Count == 0) return;

        BankTabInventory? selected = _bank.SelectedTab;
        int selectedIndex = selected == null ? -1 : _bank.InventoryTabs.IndexOf(selected);
        _busy = true;
        try
        {
            _bank.SelectTabAt(0);
            foreach (var (item, tab) in targets)
            {
                int index = -1;
                for (int i = 0; i < inbox.Stacks.Count; i++)
                {
                    if (ReferenceEquals(inbox.Stacks[i].Item, item))
                    {
                        index = i;
                        break;
                    }
                }

                if (index >= 0) _bank.MoveStackToTab(index, tab);
            }

            foreach (int tab in targets.Select(t => t.Tab).Distinct())
            {
                if (tab >= 0 && tab < _bank.InventoryTabs.Count)
                    _bank.SortItemsInTab(_bank.InventoryTabs[tab]);
            }
        }
        catch (Exception e)
        {
            _log("Bank Organizer auto-route failed: " + e.Message);
        }
        finally
        {
            if (selectedIndex >= 0)
            {
                try { _bank.SelectTabAt(selectedIndex); } catch { }
            }
            _busy = false;
        }

        _log($"Bank Organizer: routed {targets.Count} new stacks.");
    }

    static readonly string[] TierNames =
    {
        "bronze", "iron", "steel", "black", "mithril", "adamant", "rune",
        "dragon", "corundum", "augite", "meteorite", "divinite"
    };

    static List<BankCategory> SetupCategories(Settings settings)
    {
        var result = new List<BankCategory>();
        foreach (string name in settings.BankSetupCategories ?? new List<string>())
        {
            if (Enum.TryParse(name, true, out BankCategory category) &&
                category != BankCategory.Inbox &&
                !result.Contains(category))
                result.Add(category);
        }

        if (!settings.BankSplitGearByStyle)
            result.RemoveAll(c => c == BankCategory.MeleeGear ||
                                  c == BankCategory.RangedGear ||
                                  c == BankCategory.MagicGear);

        result.Sort();
        return result;
    }

    static IEnumerable<string> ManagedLabels(Settings settings, List<BankCategory> categories)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (BankCategory category in categories)
        {
            string label = Label(category, settings);
            if (seen.Add(label)) yield return label;
        }
    }

    static HashSet<string> KnownLabels(Settings settings)
    {
        var labels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (BankCategory category in Enum.GetValues<BankCategory>())
        {
            if (category != BankCategory.Inbox)
                labels.Add(Label(category, settings));
        }
        return labels;
    }

    static int TierRank(string text)
    {
        for (int i = 0; i < TierNames.Length; i++)
        {
            if (text.Contains(TierNames[i], StringComparison.OrdinalIgnoreCase))
                return i;
        }
        return TierNames.Length;
    }

    internal static string Label(BankCategory category, Settings settings) => category switch
    {
        BankCategory.Inbox => "Inbox",
        BankCategory.CombatGear => "Combat Gear",
        BankCategory.MeleeGear => settings.BankSplitGearByStyle ? "Melee Gear" : "Combat Gear",
        BankCategory.RangedGear => settings.BankSplitGearByStyle ? "Ranged" : "Combat Gear",
        BankCategory.MagicGear => "Magic",
        BankCategory.Astrology => "Astrology",
        BankCategory.Slayer => "Slayer",
        BankCategory.SkillTools => "Skilling Items",
        BankCategory.OresBars => "Ores & Bars",
        BankCategory.WoodSeeds => "Woodcutting",
        BankCategory.FishFood => "Fish & Food",
        BankCategory.Cooking => "Cooking",
        BankCategory.CraftFletch => "Craft / Beastcraft",
        BankCategory.Fletch => "Fletch",
        BankCategory.FarmHerbs => "Farming",
        BankCategory.Ranching => "Ranching",
        BankCategory.PotionsMagic => "Herb",
        BankCategory.HuntingRanching => "Hunter",
        BankCategory.MonsterDrops => "Monster Drops",
        BankCategory.Bones => "Bones",
        BankCategory.Misc => "Misc",
        BankCategory.Collectables => "Collectables",
        _ => "Inbox"
    };

    static BankCategory Classify(Item item, Settings settings, string text)
    {
        if (Has(text, "lemon chest")) return BankCategory.Collectables;

        if (item.Capabilities.Contains<OpenableCapability>())
        {
            return settings.BankKeepOpenablesInInbox || IsAutoOpened(item, settings)
                ? BankCategory.Inbox
                : BankCategory.Collectables;
        }

        // Potions can have equipment capabilities (potion slot), so check them
        // before the generic gear split. Fletching materials are also caught
        // before the ammo check so headless arrows and arrow shafts stay here.
        if (Has(text, "potion")) return BankCategory.PotionsMagic;
        if (Has(text, "headless", "arrow shaft", "arrowshaft", "arrowtip", "arrow tip"))
            return BankCategory.Fletch;
        if (Has(text, "ranching", "milk", "wool", "manure", "fertiliser", "fertilizer",
                "beeswax", "honey"))
            return BankCategory.Ranching;
        if (Has(text, "egg") && !Has(text, "eggplant")) return BankCategory.Ranching;

        if (item.Capabilities.Contains<ToolbeltCapability>())
            return BankCategory.SkillTools;

        if (item.Capabilities.TryGet<EquipmentCapability>(out EquipmentCapability? equipment) &&
            equipment.AmmoType != null)
        {
            return settings.BankSplitGearByStyle ? BankCategory.RangedGear : BankCategory.CombatGear;
        }

        if (item.Capabilities.TryGet<WeaponCapability>(out WeaponCapability? weapon))
        {
            if (!settings.BankSplitGearByStyle) return BankCategory.CombatGear;

            // Weapon type is more reliable than DamageType: bows/crossbows can
            // report a generic damage type and were landing in Melee Gear.
            string type = (weapon.Type?.Id + " " + weapon.Type?.DisplayName.Text).ToLowerInvariant();
            if (type.Contains("bow") || type.Contains("crossbow") ||
                type.Contains("javelin") || type.Contains("dart") ||
                type.Contains("thrown") || type.Contains("sling"))
                return BankCategory.RangedGear;
            if (type.Contains("staff") || type.Contains("wand") || type.Contains("spell"))
                return BankCategory.MagicGear;

            IEnumerable<AttackStance> stances = weapon.Type != null
                ? weapon.Type.Stances
                : Enumerable.Empty<AttackStance>();
            foreach (AttackStance stance in stances)
            {
                string style = stance.CombatStyle.DisplayName.Text.ToLowerInvariant();
                if (style.Contains("ranged")) return BankCategory.RangedGear;
                if (style.Contains("magic")) return BankCategory.MagicGear;
            }

            string damage = ((weapon.DamageType?.Id ?? "") + " " +
                             (weapon.DamageType?.DisplayName.Text ?? "")).ToLowerInvariant();
            if (damage.Contains("ranged")) return BankCategory.RangedGear;
            if (damage.Contains("magic")) return BankCategory.MagicGear;
            return BankCategory.MeleeGear;
        }

        if (item.Capabilities.Contains<EquipmentCapability>())
        {
            if (settings.BankSplitGearByStyle &&
                item.Capabilities.TryGet<EquipmentCapability>(out EquipmentCapability? gear))
            {
                BankCategory? style = GearStyle(gear);
                if (style != null) return style.Value;
            }
            return BankCategory.CombatGear;
        }

        if (item.Capabilities.Contains<FoodCapability>())
            return Has(text, "raw") ? BankCategory.FishFood : BankCategory.Cooking;

        // Cooking ingredients and recipe bases are often tagged by the game but
        // are not food themselves (sweet dough, flour, batter, and so on). Do not
        // use a generic "cooking" tag here: logs also carry it as fuel.
        if (Has(text, "ore", "bar", "coal", "sulfur", "sulphur")) return BankCategory.OresBars;
        if (Has(text, "log", "plank", "ambervine")) return BankCategory.WoodSeeds;
        if (Has(text, "seed", "herb", "compost")) return BankCategory.FarmHerbs;
        if (Has(text, "rune", "essence")) return BankCategory.MagicGear;
        if (Has(text, "stardust", "meteorite", "constellation"))
            return BankCategory.Astrology;
        if (Has(text, "slayer")) return BankCategory.Slayer;
        if (Has(text, "beast", "claw", "fang", "tusk", "pelt", "mane"))
            return BankCategory.CraftFletch;
        if (Has(text, "arrow", "bolt", "javelin", "dart", "sling"))
            return BankCategory.RangedGear;
        if (Has(text, "string", "feather", "arrowtip", "bow"))
            return BankCategory.Fletch;
        if (Has(text, "leather", "hide", "glass", "gem"))
            return BankCategory.CraftFletch;
        if (Has(text, "bait", "fish", "meat", "raw"))
            return BankCategory.FishFood;
        if (Has(text, "cooked", "food", "meal", "dough", "flour", "batter",
                "pastry", "bread", "cake", "pie", "sauce", "stock", "broth",
                "custard", "cream", "jam", "honey", "syrup", "yeast", "watermelon"))
            return BankCategory.Cooking;
        if (Has(text, "trap", "feed", "ranch", "hunt"))
            return BankCategory.HuntingRanching;
        if (Has(text, "chest", "nest", "seaweed", "key"))
            return BankCategory.Collectables;
        if (Has(text, "bone")) return BankCategory.Bones;
        if (Has(text, "book", "blueprint", "token", "voucher", "quest", "ticket", "medal"))
            return BankCategory.Misc;
        if (Has(text, "monster", "demon", "dragon", "scale"))
            return BankCategory.MonsterDrops;

        return BankCategory.Misc;
    }

    static int SubRank(BankCategory category, string text)
    {
        switch (category)
        {
            case BankCategory.FishFood:
                if (Has(text, "bait")) return 0;
                if (Has(text, "raw") && Has(text, "fish")) return 1;
                if (Has(text, "cooked") && Has(text, "fish")) return 2;
                if (Has(text, "raw") && Has(text, "meat")) return 3;
                if (Has(text, "cooked")) return 5;
                return 4;

            case BankCategory.Fletch:
                if (Has(text, "string")) return 0;
                if (Has(text, "arrowtip")) return 1;
                if (Has(text, "feather")) return 2;
                if (Has(text, "arrow", "bolt", "javelin")) return 3;
                return 4;

            case BankCategory.CraftFletch:
                if (Has(text, "hide")) return 0;
                if (Has(text, "leather")) return 1;
                if (Has(text, "gem")) return 2;
                if (Has(text, "glass")) return 3;
                return 4;

            case BankCategory.OresBars:
                if (Has(text, "ore")) return 0;
                if (Has(text, "bar")) return 1;
                return 2;

            case BankCategory.WoodSeeds:
                if (Has(text, "log")) return 0;
                if (Has(text, "plank")) return 1;
                return 2;

            case BankCategory.FarmHerbs:
                if (Has(text, "seed")) return 0;
                if (Has(text, "herb")) return 1;
                if (Has(text, "compost")) return 2;
                return 3;

            default:
                return 0;
        }
    }

    static string SearchText(Item item)
    {
        string tags = string.Join(" ", item.BankTags.Select(t =>
            t.BankTag.Id + " " + t.BankTag.DisplayName.Text));
        return (item.Id + " " + item.DisplayName.GetPluralText(1) + " " + tags).ToLowerInvariant();
    }

    static bool Has(string text, params string[] words) =>
        words.Any(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));

    static bool MatchesCategory(Item item, BankCategory category, Settings settings, string text)
    {
        BankCategory actual = Classify(item, settings, text);
        if (category == BankCategory.CombatGear)
        {
            return actual == BankCategory.CombatGear ||
                   actual == BankCategory.MeleeGear ||
                   actual == BankCategory.RangedGear ||
                   actual == BankCategory.MagicGear;
        }
        return actual == category;
    }

    static BankCategory? GearStyle(EquipmentCapability gear)
    {
        bool melee = false;
        bool ranged = false;
        bool magic = false;

        foreach (DamageTypeStatValue rating in gear.Stats.ProtectionRatings)
            MarkGearStyle(rating.DamageType, ref melee, ref ranged, ref magic);
        foreach (DamageTypeStatValue rating in gear.Stats.PowerRatings)
            MarkGearStyle(rating.DamageType, ref melee, ref ranged, ref magic);

        int styles = (melee ? 1 : 0) + (ranged ? 1 : 0) + (magic ? 1 : 0);
        if (styles != 1) return null;
        if (ranged) return BankCategory.RangedGear;
        if (magic) return BankCategory.MagicGear;
        return BankCategory.MeleeGear;
    }

    static void MarkGearStyle(DamageType damageType, ref bool melee, ref bool ranged, ref bool magic)
    {
        string text = (damageType.Id + " " + damageType.DisplayName.Text).ToLowerInvariant();
        if (text.Contains("ranged")) ranged = true;
        else if (text.Contains("magic")) magic = true;
        else if (text.Contains("melee") || text.Contains("slash") ||
                 text.Contains("stab") || text.Contains("crush"))
            melee = true;
    }

    static BankCategory? CategoryForLabel(string label, Settings settings)
    {
        foreach (BankCategory category in Enum.GetValues<BankCategory>())
        {
            if (category == BankCategory.Inbox) continue;
            if (string.Equals(Label(category, settings), label, StringComparison.OrdinalIgnoreCase))
                return category;
        }
        return null;
    }

    void AssignTabIcons(BankConfiguration target, List<PlanRow> rows, Settings settings)
    {
        for (int i = 1; i < target.BankTabsInOrder.Count; i++)
        {
            BankConfiguration.BankTab tab = target.BankTabsInOrder[i];
            BankCategory? category = CategoryForLabel(tab.Label, settings);

            if (!string.IsNullOrWhiteSpace(tab.IconItemId))
            {
                // Keep a good icon, but drop stale ids and icons from a
                // different category (for example a magic item left on the
                // Potions tab by an older sort).
                bool valid = false;
                if (_bank != null &&
                    _bank.ItemRegistry.TryGetObjectById(tab.IconItemId, out Item? iconItem) &&
                    iconItem != null)
                {
                    valid = category == null ||
                            MatchesCategory(iconItem, category.Value, settings, SearchText(iconItem));
                }
                if (valid) continue;
                tab.IconItemId = null;
            }

            PlanRow? first = rows.FirstOrDefault(row => row.DestTab == i);
            if (first != null)
            {
                tab.IconItemId = first.Item.Id;
                continue;
            }

            if (category == null || _bank == null) continue;

            foreach (Item item in _bank.ItemRegistry.GetAllObjects())
            {
                string text = SearchText(item);
                if (MatchesCategory(item, category.Value, settings, text))
                {
                    tab.IconItemId = item.Id;
                    break;
                }
            }
        }
    }

    static bool IsAutoBuried(Item item, Settings settings, string text)
    {
        if (!settings.AutoBuryBones) return false;
        if (!item.Capabilities.Contains<BuryCapability>()) return false;
        if (!text.Contains("bone", StringComparison.OrdinalIgnoreCase)) return false;
        return !IsExcluded(item, settings.ExcludedBones);
    }

    static bool IsAutoOpened(Item item, Settings settings)
    {
        if (!settings.AutoOpenItems) return false;
        if (!item.Capabilities.Contains<OpenableCapability>()) return false;
        return !IsExcluded(item, settings.ExcludedOpenables);
    }

    static bool IsExcluded(Item item, List<string>? excluded) =>
        excluded != null && excluded.Any(id =>
            string.Equals(id, item.Id, StringComparison.OrdinalIgnoreCase));

    sealed class PlanRow
    {
        public BankConfiguration.BankItem Row = null!;
        public Item Item = null!;
        public int OldTab;
        public int DestTab;
        public int SubRank;
        public int Tier;
        public int GameOrder;
        public int OriginalIndex;
        public long StackValue;
        public string OldLabel = "";
        public string NewLabel = "";
        public bool Locked;
    }
}
