using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Components.CombatEffects;
using GamesByMalcs.Melvor2.Components.Inventories;
using GamesByMalcs.Melvor2.Components.ItemBurying;
using GamesByMalcs.Melvor2.Core;
using GamesByMalcs.Melvor2.Core.CostTracking;
using GamesByMalcs.Melvor2.Data;
using GamesByMalcs.Melvor2.Data.Items;
using GamesByMalcs.Melvor2.Entities;
using GamesByMalcs.Melvor2.Entities.Bank;
using GamesByMalcs.Melvor2.Entities.Combat;
using GamesByMalcs.Melvor2.Entities.Farming;
using GamesByMalcs.Melvor2.Entities.Shop;
using GamesByMalcs.Melvor2.Entities.Ranching;
using GamesByMalcs.Melvor2.Localization;
using GamesByMalcs.Melvor2.Modifiers;
using Godot;
using MelvorModLoader;

namespace MelvorAuto;

/// <summary>
/// Small conveniences in one mod:
///   - bones received in the bank are buried automatically (with per-bone exclusions);
///   - openable items received in the bank are opened automatically (with an exclusion list);
///   - Farming plots are automated for free, and the grain mill is stocked every 2 hours;
///   - Ranching enclosures are repaired and animals are petted automatically.
/// </summary>
public sealed class MelvorAutoMod : IMod
{
    const int MaxNesting = 8;
    const long MillIntervalSeconds = 2 * 60 * 60;   // 2 real hours = 2 in-game hours at 1:1 speed

    sealed class Source(string name) : INamedObject
    {
        public ILocalizedString DisplayName { get; } = new LocalizedString(name);
    }

    static readonly Source FreeSource = new("MelvorAuto: free farming automation");
    static ModifierValues? s_freeValues;
    static Game? s_freeFor;

    // The bank sorter is developed separately; published builds leave it out.
    // Local test builds can restore it with: dotnet build -p:BankSorter=true
#if BANK_SORTER
    static readonly bool BankSorterEnabled = true;
#else
    static readonly bool BankSorterEnabled = false;
#endif

    ModContext _ctx = null!;
    Settings _settings = null!;
    AutoFarmerWindow? _window;
    BankOrganizerWindow? _bankWindow;
    BankAllItemsWindow? _allItemsWindow;
    BankOrganizer? _bankOrganizer;
    AutoCombat? _autoCombat;
    AutoAurora? _autoAurora;
    BankInventoryComponentView? _bankView;
    CheckBox? _autoSellCheck;
    CheckBox? _autoSellKeepCheck;
    bool _autoSellSyncing;
    bool _wasOffline;
    bool _wineSweepQueued;
    string _settingsPath = "";
    string _availablePath = "";
    DateTime _settingsStamp;
    HashSet<string> _excludedBones = new(StringComparer.OrdinalIgnoreCase);
    HashSet<string> _excludedOpenables = new(StringComparer.OrdinalIgnoreCase);

    Game? _game;
    string _character = "";
    AutoSellProfile? _autoSellProfile;
    BankEntity? _bank;
    CombatEntity? _combat;
    FarmingEntity? _farming;
    FarmingPassiveComponent? _passive;
    FarmingGrainMillComponent? _mill;
    RanchingEntity? _ranching;
    RanchingPassiveComponent? _ranchPassive;
    ModifierSystem? _mods;

    int _frame;
    int _depth;
    long _lastMillRetry;
    long _lastOpenSweep;
    long _lastUiSweep;
    long _lastAutomationSweep;
    bool _millFailureLogged;
    bool _ranchRepairPending;
    bool _ranchPetPending;
    bool _inRanchPet;
    bool _osaatLogged;
    readonly HashSet<string> _logged = new();
    readonly HashSet<string> _loggedAutomation = new();

    public void OnLoad(ModContext ctx)
    {
        _ctx = ctx;
        OsaatGuard.OsaatBridge.Init(ctx);
        _settingsPath = Path.Combine(ctx.Directory, "settings.json");
        _availablePath = Path.Combine(ctx.Directory, "available.json");
        _settings = Settings.Load(_settingsPath, ctx.Log);
        _settingsStamp = File.Exists(_settingsPath) ? File.GetLastWriteTimeUtc(_settingsPath) : DateTime.MinValue;
        RebuildSets();

        string modsFolder = Directory.GetParent(ctx.Directory)?.FullName ?? "";
        bool modViewerInstalled = File.Exists(
            Path.Combine(modsFolder, "ModViewer", "ModViewer.dll"));

        _bankOrganizer = BankSorterEnabled
            ? new BankOrganizer(() => _settings, ctx.Log, modsFolder)
            : null;
        _autoCombat = new AutoCombat(() => _settings, ctx.Log);
        _autoAurora = new AutoAurora(() => _settings, ctx.Log);
        _bankWindow = BankSorterEnabled
            ? new BankOrganizerWindow(
                ctx,
                modsFolder,
                () => _settings,
                SaveSettings,
                _bankOrganizer!)
            : null;
        _allItemsWindow = new BankAllItemsWindow(
            ctx,
            modsFolder,
            () => _bank?.Inventory);

        if (!modViewerInstalled)
        {
            _window = new AutoFarmerWindow(ctx, modsFolder, ctx.Log);

            try
            {
                // No Mod Viewer: F3 opens the Auto Farmer settings, and the loader's Mods menu
                // lists the window too.
                ctx.AddWindow("Melvor Auto", Toggle, Key.F3);
            }
            catch (Exception e)
            {
                ctx.Log($"Loader window registration failed ({e.GetType().Name}); F3 is unavailable.");
            }
        }

        ctx.Tree.NodeAdded += OnNodeAdded;
        ctx.Frame += OnFrame;
        string sorterHint = BankSorterEnabled ? " Open the bank and click Auto Sorter." : "";
        ctx.Log(modViewerInstalled
            ? "Loaded. Mod Viewer is installed; edit settings there." + sorterHint
            : "Loaded. Press F3 for Auto Farmer settings." + sorterHint);
    }

    void Toggle()
    {
        _window?.Toggle();
    }

    void ToggleAutoSorter()
    {
        _bankWindow?.Toggle();
    }

    void ToggleAllItems()
    {
        _allItemsWindow?.Toggle();
    }

    void SaveSettings(Settings settings)
    {
        _settings = settings;
        _settings.Save(_settingsPath, _ctx.Log);
        _settingsStamp = File.Exists(_settingsPath)
            ? File.GetLastWriteTimeUtc(_settingsPath)
            : DateTime.MinValue;
        RebuildSets();
    }

    void OnNodeAdded(Node node)
    {
        // Before load-time offline progress, so bones/chests from offline drops are handled too.
        if (node is GamesByMalcs.Melvor2.GameMenus.GameView) TryBind();
        if (node is BankInventoryComponentView bankView)
        {
            _bankView = bankView;
            Callable.From(() => SetupAutoSorterButton(bankView)).CallDeferred();
        }
        if (node is SelectedItemView selectedItem)
        {
            Callable.From(() => SetupAutoSellOption(selectedItem)).CallDeferred();
        }
        if (node is ShopPurchaseView purchaseView)
        {
            Callable.From(() => HideWineShopCard(purchaseView)).CallDeferred();
        }
        if ((node is Label || node is RichTextLabel) &&
            _settings.NoWineCost && !_wineSweepQueued)
        {
            _wineSweepQueued = true;
            Callable.From(() =>
            {
                _wineSweepQueued = false;
                HideFreeAutomationCost();
            }).CallDeferred();
        }
    }

    void SetupAutoSorterButton(BankInventoryComponentView view)
    {
        if (!BankSorterEnabled) return;
        if (!GodotObject.IsInstanceValid(view)) return;
        if (view.HasMeta("melvor_auto_sorter_button")) return;

        Node? sortAll = view.FindChild("SortAllButton", true, false);
        if (sortAll == null) sortAll = FindButtonByText(view, "All Tabs");
        if (sortAll == null) return;   // retried from OnFrame once the bank scene is ready

        // Clone the game's own sort button so the theme, size and hover style
        // match "All Tabs" and "This Tab Only" exactly. Flags 0 avoids copying
        // the original button's signal connections.
        Button button = sortAll.Duplicate(0) as Button ?? new Button();
        button.Name = "MelvorAutoSorterButton";
        button.Text = "Auto Sorter";
        button.Icon = null;
        button.ExpandIcon = false;
        button.ToggleMode = false;
        button.ButtonPressed = false;
        button.ButtonGroup = null;
        button.Shortcut = null;
        button.UniqueNameInOwner = false;
        button.Disabled = false;
        button.Pressed += ToggleAutoSorter;

        Node? parent = sortAll.GetParent();
        if (parent is Container container)
        {
            container.AddChild(button);
            int index = sortAll.GetIndex();
            if (index >= 0) container.MoveChild(button, index + 1);
        }
        else
        {
            view.AddChild(button);
        }

        view.SetMeta("melvor_auto_sorter_button", true);
        _ctx.Log("Auto Sorter button added to the bank.");
    }

    void SetupAllItemsTab(BankInventoryComponentView view)
    {
        if (!GodotObject.IsInstanceValid(view)) return;

        Node? tabContainer = view.FindChild("TabButtonContainer", true, false);
        if (tabContainer == null || tabContainer.GetChildCount() == 0) return;
        if (tabContainer.FindChild("MelvorAutoAllItemsTab", true, false) != null) return;

        if (tabContainer.GetChild(tabContainer.GetChildCount() - 1) is not TabButton template)
            return;
        if (template.FindChild("Button", true, false) is not Button templateButton)
            return;

        Button? tab = templateButton.Duplicate(0) as Button;
        if (tab == null) return;

        tab.Name = "MelvorAutoAllItemsTab";
        if (tab.FindChild("TabLabel", true, false) is Label label)
            label.Text = "All Items";

        tab.Pressed += ToggleAllItems;
        tabContainer.AddChild(tab);
    }

    static Node? FindButtonByText(Node root, string text)
    {
        if (root is Button button && button.Text.Contains(text, StringComparison.OrdinalIgnoreCase))
            return button;

        foreach (Node child in root.GetChildren())
        {
            Node? found = FindButtonByText(child, text);
            if (found != null) return found;
        }
        return null;
    }

    void OnFrame()
    {
        if (++_frame % 30 != 0) return;   // twice a second
        TryBind();
        ReloadSettingsIfChanged();

        // Walking the whole UI tree twice a second is wasteful; the farming
        // strips only need rechecking when the page is shown or rebuilt.
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (now - _lastUiSweep >= 3)
        {
            _lastUiSweep = now;
            HideFreeAutomationCost();
        }

        SweepOpenables();
        _bankOrganizer?.Tick();

        bool osaat = _game != null && OsaatGuard.OsaatBridge.IsOsaatCharacter(_game);
        if (osaat)
        {
            if (!_osaatLogged)
            {
                _osaatLogged = true;
                _ctx.Log("OSAAT character detected; background farming, ranching and mill automation are disabled for this run.");
            }
        }
        else
        {
            _osaatLogged = false;
        }

        bool offline = GameAccess.IsComputingOffline;
        if (!offline)
        {
            // Events are skipped while offline progress / Time Skip is calculating, and
            // stacks loaded from a save can appear without ItemQuantityChanged. Reconcile
            // the bank on every online tick so existing stock, offline loot and missed
            // drops are still sold (or reduced to one with Keep 1).
            SweepAutoSellExisting();

            // Compost can arrive (or run out) long after the character loaded, and a plot
            // whose compost was empty at load never got a selection. Retry the per-plot
            // automation every few seconds so those plots catch up without a relaunch.
            if (now - _lastAutomationSweep >= 10)
            {
                _lastAutomationSweep = now;
                if (_settings.Automations) ApplyAutomation();
            }

            _autoCombat?.Tick();
            _autoAurora?.Tick();
            if (_wasOffline)
            {
                // Offline production has finished; Auto Combat re-evaluates the
                // current enemy/loadout (auto-sell is swept above every online tick).
                _autoCombat?.Wake();
            }
        }
        _wasOffline = offline;
        UpdateAutoSellCheck();

        if (_bankView != null)
        {
            if (!GodotObject.IsInstanceValid(_bankView)) _bankView = null;
            else
            {
                if (!_bankView.HasMeta("melvor_auto_sorter_button"))
                    SetupAutoSorterButton(_bankView);
                SetupAllItemsTab(_bankView);
            }
        }

        // The farming flags are applied once when a character opens. Plots bought later are
        // picked up on the next launch, as requested. The mill is checked against a real
        // two-hour timer while the game is open.
        TryStockMill();

        // The game blocks automation for some crops (for example herbs with unmet
        // automation requirements). When free automation is on, drive the plot actions
        // directly so those plots still harvest, replant and water.
        if (!GameAccess.IsComputingOffline) ForceFarmingAutomation();

        // Repairs and petting are event-driven, but are held back during offline progress and
        // applied once when the game is back online.
        if ((_ranchRepairPending || _ranchPetPending) && !GameAccess.IsComputingOffline)
        {
            _ranchRepairPending = false;
            _ranchPetPending = false;
            TryRepairRanch();
            TryPetRanchAnimals();
        }
    }

    void TryBind()
    {
        Game? game = GameAccess.CurrentGame;
        if (game is not { IsSaveLoaded: true }) return;
        if (ReferenceEquals(game, _game)) return;

        Detach();
        _game = game;
        _autoAurora?.Bind(game);

        if (!game.Entities.TryGetObjectById("MelvorBase:Bank", out GameEntity? bankEntity) || bankEntity is not BankEntity bank)
        {
            LogOnce("The Bank entity was not found; auto-bury/open are off for this character.");
            return;
        }
        if (!game.Entities.TryGetObjectById("MelvorBase:Farming", out GameEntity? farmEntity) || farmEntity is not FarmingEntity farming)
        {
            LogOnce("The Farming entity was not found; auto-farm is off for this character.");
            return;
        }

        _bank = bank;
        _bankOrganizer?.Bind(bank.Inventory);
        BindAutoSellProfile(game);

        CombatEntity? combat = null;
        if (game.Entities.TryGetObjectById("MelvorBase:Combat", out GameEntity? combatEntity) &&
            combatEntity is CombatEntity byId)
        {
            combat = byId;
        }
        else
        {
            // The entity id differs between game builds; fall back to the only
            // CombatEntity in the registry.
            combat = game.Entities.GetAllObjects().OfType<CombatEntity>().FirstOrDefault();
        }

        if (combat != null)
        {
            _combat = combat;
            _autoCombat?.Bind(bank.Inventory, combat);
            _ctx.Log($"Auto Combat bound to {combat.Id}.");
        }
        else
        {
            LogOnce("The Combat entity was not found; Auto Combat is off for this character.");
        }

        _farming = farming;
        _passive = farming.Passive;
        _mill = farming.GrainMill;
        _mods = Accessors.ModifiersOf(game);

        _bank.Inventory.ItemQuantityChanged += OnItemQuantityChanged;
        SweepAutoSellExisting();

        if (game.Entities.TryGetObjectById("MelvorBase:Ranching", out GameEntity? ranchEntity) &&
            ranchEntity is RanchingEntity ranching)
        {
            _ranching = ranching;
            _ranchPassive = ranching.Passive;
            _ranchPassive.MaintenanceUpdated += OnRanchMaintenanceUpdated;
            _ranchPassive.AnimalsWantingPetsChanged += OnRanchAnimalsWantingPets;

            TryRepairRanch();
            TryPetRanchAnimals();
        }
        else
        {
            LogOnce("The Ranching entity was not found; ranch maintenance and petting are off for this character.");
        }

        ApplyFreeAutomation(game);
        ApplyAutomation();
        TryStockMill();

        Available available = BuildAvailable(game);
        available.Save(_availablePath);
        ApplyBoneDefaults(available.Bones);

        _ctx.Log($"Ready. Auto-bury {_settings.AutoBuryBones}, auto-open {_settings.AutoOpenItems}, Farming automation loaded.");
    }

    void Detach()
    {
        if (_bank != null)
        {
            try { _bank.Inventory.ItemQuantityChanged -= OnItemQuantityChanged; } catch { }
        }
        if (_ranchPassive != null)
        {
            try { _ranchPassive.MaintenanceUpdated -= OnRanchMaintenanceUpdated; } catch { }
            try { _ranchPassive.AnimalsWantingPetsChanged -= OnRanchAnimalsWantingPets; } catch { }
        }
        _bankOrganizer?.Unbind();
        _autoCombat?.Unbind();
        _autoAurora?.Unbind();
        _bank = null;
        _character = "";
        _autoSellProfile = null;
        _combat = null;
        _autoSellCheck = null;
        _farming = null;
        _passive = null;
        _mill = null;
        _ranching = null;
        _ranchPassive = null;
        _ranchRepairPending = false;
        _ranchPetPending = false;
        _lastMillRetry = 0;
        _millFailureLogged = false;
        _lastOpenSweep = 0;
        _mods = null;
        _game = null;
    }

    void ReloadSettingsIfChanged()
    {
        try
        {
            if (!File.Exists(_settingsPath)) return;
            DateTime stamp = File.GetLastWriteTimeUtc(_settingsPath);
            if (stamp == _settingsStamp) return;
            _settings = Settings.Load(_settingsPath, _ctx.Log);
            _settingsStamp = File.GetLastWriteTimeUtc(_settingsPath);
            RebuildSets();
            if (_game != null) BindAutoSellProfile(_game, quiet: true);
            _ctx.Log("settings.json reloaded.");
            if (_game != null)
            {
                ApplyFreeAutomation(_game);
                ApplyAutomation();
            }

            // Settings may have turned on auto-sell or "keep 1"; sell any
            // matching stacks that are already in the bank.
            SweepAutoSellExisting();

            // A toggle may just have been switched on; apply it straight away.
            TryRepairRanch();
            TryPetRanchAnimals();
        }
        catch (Exception e)
        {
            LogOnce("settings reload failed: " + e.Message);
        }
    }

    void RebuildSets()
    {
        _excludedBones = new HashSet<string>(_settings.ExcludedBones ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
        _excludedOpenables = new HashSet<string>(_settings.ExcludedOpenables ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Auto-sell lists are per character. The old global list is migrated once into the
    /// first standard character that opens; new or OSAAT characters start with their own
    /// empty profile and never inherit another character's list.
    /// </summary>
    void BindAutoSellProfile(Game game, bool quiet = false)
    {
        string character = string.IsNullOrWhiteSpace(game.CharacterName)
            ? "default"
            : game.CharacterName!.Trim();
        bool isOsaat = OsaatGuard.OsaatBridge.IsOsaatCharacter(game);
        bool changed = false;
        AutoSellProfile? profile = _settings.FindAutoSellProfile(character);
        if (profile == null)
        {
            profile = _settings.CreateAutoSellProfile(character, isOsaat);
            changed = true;
        }
        profile.Items ??= new List<string>();
        profile.KeepOneItems ??= new List<string>();

        _character = character;
        _autoSellProfile = profile;
        if (!string.Equals(_settings.AutoSellActiveCharacter, character, StringComparison.Ordinal))
        {
            _settings.AutoSellActiveCharacter = character;
            changed = true;
        }
        if (changed)
        {
            _settings.Save(_settingsPath, _ctx.Log);
            _settingsStamp = File.Exists(_settingsPath)
                ? File.GetLastWriteTimeUtc(_settingsPath)
                : DateTime.MinValue;
        }
        if (!quiet)
        {
            _ctx.Log($"Auto-seller profile for {character}: {profile.Items.Count} item(s), " +
                     $"{profile.KeepOneItems.Count} keep-one.");
        }
    }

    AutoSellProfile CurrentAutoSellProfile()
    {
        if (_autoSellProfile != null) return _autoSellProfile;
        // No character bound yet (for example while still on the main menu): use the
        // legacy global lists so nothing breaks before a character profile is chosen.
        _settings.AutoSellItems ??= new List<string>();
        _settings.AutoSellKeepOneItems ??= new List<string>();
        _autoSellProfile = new AutoSellProfile
        {
            Items = _settings.AutoSellItems,
            KeepOneItems = _settings.AutoSellKeepOneItems
        };
        return _autoSellProfile;
    }

    // ------------------------------------------------------------------ bank additions

    void OnItemQuantityChanged(object? sender, ItemQuantityChangedEventArgs e)
    {
        if (e.QuantityChange <= 0) return;
        if (_depth > MaxNesting) return;

        try
        {
            Item item = e.Item;

            if (_settings.AutoBuryBones && IsBone(item) && !_excludedBones.Contains(item.Id))
            {
                Bury(item, e.QuantityChange);
                return;
            }

            if (_settings.AutoOpenItems && item.Capabilities.Contains<OpenableCapability>() && !_excludedOpenables.Contains(item.Id))
            {
                Open(item, e.QuantityChange);
            }

            if (TryAutoSell(item, e.QuantityChange)) return;

            _bankOrganizer?.NotifyItemChanged(item);
        }
        catch (Exception ex)
        {
            // Never let an item-event handler throw back into the game loop.
            LogOnce("Auto bank action failed: " + ex.Message);
        }
    }

    void Bury(Item item, int quantity)
    {
        if (_bank == null) return;
        _depth++;
        try
        {
            ItemBuryingStats stats = _bank.ItemBurying.GetItemStats(item);
            try { _bank.ItemBurying.BuryItem(item, stats, quantity); }
            finally { stats.Destroy(); }
        }
        catch (Exception e)
        {
            LogOnce($"Bury failed for {item.Id}: {e.Message}");
        }
        finally { _depth--; }
    }

    void Open(Item item, int quantity)
    {
        if (_bank == null) return;

        // Opening chests while the game is calculating offline progress is very expensive and
        // can make a long Time Skip look frozen. SweepOpenables opens them once it is done.
        if (GameAccess.IsComputingOffline) return;

        _depth++;
        try { _bank.ItemOpening.OpenItem(item, quantity); }
        catch (Exception e) { LogOnce($"Open failed for {item.Id}: {e.Message}"); }
        finally { _depth--; }
    }

    bool TryAutoSell(Item item, int quantity)
    {
        if (_bank == null || quantity <= 0 || GameAccess.IsComputingOffline) return false;
        if (!IsAutoSellItem(item)) return false;
        if (IsItemLocked(item)) return false;

        int available = _bank.Inventory.GetQuantity(item);
        AutoSellProfile profile = CurrentAutoSellProfile();
        bool keepOne = profile.KeepOneItems?.Contains(
            item.Id, StringComparer.OrdinalIgnoreCase) ?? false;
        // Auto-sell owns the whole stack, including any amount that was already in
        // the bank before the item was added to the list (for example the 100
        // Cheeseburgers left behind after an earlier/newer drop). Previously this
        // only sold Math.Min(newQuantity, available), so old stock was kept forever.
        int sell = keepOne
            ? Math.Max(0, available - 1)
            : available;
        if (sell <= 0) return false;

        _depth++;
        try
        {
            var stats = _bank.ItemSales.GetItemStats(item);
            try { _bank.ItemSales.SellItem(item, stats, sell); }
            finally { stats.Destroy(); }
            return true;
        }
        catch (Exception e)
        {
            LogOnce($"Auto-sell failed for {item.Id}: {e.Message}");
            return false;
        }
        finally { _depth--; }
    }

    bool IsAutoSellItem(Item item)
    {
        var list = CurrentAutoSellProfile().Items;
        if (list != null && list.Contains(item.Id, StringComparer.OrdinalIgnoreCase))
            return true;
        if (!_settings.AutoSellJunk) return false;

        string tags = string.Join(" ", item.BankTags.Select(tag =>
            tag.BankTag.Id + " " + tag.BankTag.DisplayName.Text));
        string text = (item.Id + " " + item.DisplayName.GetPluralText(1) + " " + tags)
            .ToLowerInvariant();
        return text.Contains("junk") || text.Contains("empty nest") ||
               text.Contains("worthless") || text.Contains("broken");
    }

    void SweepAutoSellExisting()
    {
        if (_bank == null || GameAccess.IsComputingOffline) return;

        var items = new HashSet<Item>();
        foreach (BankTabInventory tab in _bank.Inventory.InventoryTabs)
        {
            foreach (IReadonlyItemStack stack in tab.Stacks)
            {
                if (stack.Quantity <= 0 || stack.IsPlaceholder || stack.IsLocked) continue;
                if (IsAutoSellItem(stack.Item)) items.Add(stack.Item);
            }
        }

        foreach (Item item in items)
        {
            int quantity = _bank.Inventory.GetQuantity(item);
            if (quantity > 0) TryAutoSell(item, quantity);
        }
    }

    bool IsItemLocked(Item item)
    {
        if (_bank == null) return false;
        foreach (BankTabInventory tab in _bank.Inventory.InventoryTabs)
        {
            foreach (IReadonlyItemStack stack in tab.Stacks)
            {
                if (ReferenceEquals(stack.Item, item))
                    return stack.IsLocked;
            }
        }
        return false;
    }

    void SetupAutoSellOption(SelectedItemView view)
    {
        if (!GodotObject.IsInstanceValid(view)) return;
        if (view.HasMeta("melvor_auto_sell_option")) return;

        var check = new CheckBox
        {
            Text = "Auto-sell this item",
            TooltipText = "Sell the current stack and any new copies that reach the bank."
        };
        check.Toggled += pressed =>
        {
            if (_autoSellSyncing) return;
            ApplyAutoSellSelection(pressed, keepOne: false);
        };

        var keep = new CheckBox
        {
            Text = "Keep 1 when auto-selling",
            TooltipText = "Sell this item's stack and future drops, but always leave one. " +
                          "Ticking this also enables auto-sell for the item."
        };
        keep.Toggled += pressed =>
        {
            if (_autoSellSyncing) return;
            ApplyAutoSellSelection(pressed, keepOne: true);
        };

        view.AddChild(check);
        view.AddChild(keep);
        view.SetMeta("melvor_auto_sell_option", true);
        _autoSellCheck = check;
        _autoSellKeepCheck = keep;
        UpdateAutoSellCheck();
    }

    List<IReadonlyItemStack> SelectedStacks()
    {
        try
        {
            return _bank?.Inventory.SelectedTab?.SelectedItemStacks?.ToList()
                   ?? new List<IReadonlyItemStack>();
        }
        catch
        {
            return new List<IReadonlyItemStack>();
        }
    }

    void ApplyAutoSellSelection(bool pressed, bool keepOne)
    {
        var stacks = SelectedStacks();
        if (stacks.Count == 0) return;

        AutoSellProfile profile = CurrentAutoSellProfile();
        profile.Items ??= new List<string>();
        profile.KeepOneItems ??= new List<string>();

        var items = stacks.Select(stack => stack.Item).Distinct().ToList();
        foreach (Item item in items)
        {
            if (pressed)
            {
                if (!profile.Items.Contains(item.Id, StringComparer.OrdinalIgnoreCase))
                    profile.Items.Add(item.Id);

                if (keepOne &&
                    !profile.KeepOneItems.Contains(item.Id, StringComparer.OrdinalIgnoreCase))
                    profile.KeepOneItems.Add(item.Id);
            }
            else
            {
                if (!keepOne)
                {
                    profile.Items.RemoveAll(id =>
                        string.Equals(id, item.Id, StringComparison.OrdinalIgnoreCase));
                    profile.KeepOneItems.RemoveAll(id =>
                        string.Equals(id, item.Id, StringComparison.OrdinalIgnoreCase));
                }
                else
                {
                    // Turning Keep 1 off leaves auto-sell enabled.
                    profile.KeepOneItems.RemoveAll(id =>
                        string.Equals(id, item.Id, StringComparison.OrdinalIgnoreCase));
                }
            }
        }

        SaveSettings(_settings);
        UpdateAutoSellCheck();

        if (pressed)
        {
            foreach (Item item in items)
            {
                int quantity = _bank?.Inventory.GetQuantity(item) ?? 0;
                if (quantity > 0) TryAutoSell(item, quantity);
            }
        }
    }

    void UpdateAutoSellCheck()
    {
        if (_autoSellCheck == null) return;
        if (!GodotObject.IsInstanceValid(_autoSellCheck))
        {
            _autoSellCheck = null;
            _autoSellKeepCheck = null;
            return;
        }

        var stacks = SelectedStacks();
        AutoSellProfile profile = CurrentAutoSellProfile();
        bool hasSelection = stacks.Count > 0;
        bool allSell = hasSelection && stacks.All(stack =>
            profile.Items?.Contains(stack.Item.Id, StringComparer.OrdinalIgnoreCase) == true);
        bool allKeep = hasSelection && stacks.All(stack =>
            profile.KeepOneItems?.Contains(
                stack.Item.Id, StringComparer.OrdinalIgnoreCase) == true);
        bool hasKeep = _autoSellKeepCheck != null &&
                       GodotObject.IsInstanceValid(_autoSellKeepCheck);

        _autoSellSyncing = true;
        _autoSellCheck.Disabled = !hasSelection;
        _autoSellCheck.Visible = hasSelection;
        _autoSellCheck.ButtonPressed = allSell;
        if (hasKeep)
        {
            _autoSellKeepCheck!.Disabled = !hasSelection;
            _autoSellKeepCheck.Visible = hasSelection;
            _autoSellKeepCheck.ButtonPressed = allKeep;
        }
        _autoSellSyncing = false;
    }

    void HideFreeAutomationCost()
    {
        if (!_settings.NoWineCost) return;

        // Wine is free while Melvor Auto is active, so the game's "Estimated N wine
        // consumed per day" strip is misleading. There can be one strip per Farming view.
        if (HideWineStrips(_ctx.Tree.Root))
        {
            LogOnce("Hid the wine consumption estimate because Farming automation is free.");
        }

        HideWineShopCards(_ctx.Tree.Root);
    }

    static void HideWineShopCards(Node root)
    {
        if (root is ShopPurchaseView view)
        {
            HideWineShopCard(view);
            return;
        }

        foreach (Node child in root.GetChildren())
            HideWineShopCards(child);
    }

    static void HideWineShopCard(ShopPurchaseView view)
    {
        if (!GodotObject.IsInstanceValid(view)) return;
        if (view.HasMeta("melvor_auto_wine_shop_hidden")) return;

        if (view.FindChild("DisplayName", true, false) is not RichTextLabel name)
            return;

        string parsed = name.GetParsedText().Trim();
        string raw = name.Text.Trim();
        if (!parsed.StartsWith("Wine", StringComparison.OrdinalIgnoreCase) &&
            !raw.StartsWith("Wine", StringComparison.OrdinalIgnoreCase))
            return;

        view.Visible = false;
        view.SetMeta("melvor_auto_wine_shop_hidden", true);
    }

    bool HideWineStrips(Node root)
    {
        bool hid = false;

        string rootName = root.Name.ToString();
        if ((rootName.Contains("AutomationCost", StringComparison.OrdinalIgnoreCase) ||
             rootName.Contains("WineCost", StringComparison.OrdinalIgnoreCase)) &&
            root is Control container && container.Visible)
        {
            container.Visible = false;
            hid = true;
        }

        if (root is GamesByMalcs.Melvor2.Entities.Farming.FarmingCategorySelect)
        {
            Node? quickBuy = FindByName(root, "QuickBuyButton");
            if (quickBuy is Control button && button.Visible)
            {
                button.Visible = false;
                hid = true;
            }
        }

        foreach (Node child in root.GetChildren())
        {
            string? text = child switch
            {
                Label label => label.Text,
                RichTextLabel rich => rich.Text + " " + rich.GetParsedText(),
                _ => null
            };

            if (text != null && LooksLikeWineCost(text))
            {
                if (child.GetParent() is Control strip && strip.Visible)
                {
                    // Hide the row, not just a single text fragment. Stop before
                    // walking into the Farming page/category containers.
                    for (int depth = 0; depth < 2; depth++)
                    {
                        if (strip.GetParent() is not Control parent) break;
                        string parentName = parent.Name.ToString();
                        if (parentName.Contains("Farming", StringComparison.OrdinalIgnoreCase) ||
                            parentName.Contains("Category", StringComparison.OrdinalIgnoreCase) ||
                            parentName.Contains("Plot", StringComparison.OrdinalIgnoreCase) ||
                            parentName.Contains("Scroll", StringComparison.OrdinalIgnoreCase))
                            break;
                        strip = parent;
                    }
                    strip.Visible = false;
                    hid = true;
                    LogWinePathOnce(strip);
                }
                else if (child is Control labelControl && labelControl.Visible)
                {
                    labelControl.Visible = false;
                    hid = true;
                    LogWinePathOnce(labelControl);
                }
                continue;
            }

            if (HideWineStrips(child)) hid = true;
        }

        return hid;
    }

    static bool LooksLikeWineCost(string text)
    {
        string lower = text.ToLowerInvariant();
        if (lower.Contains("consumed per day")) return true;
        return lower.Contains("wine") &&
               (lower.Contains("estimated") || lower.Contains("consumed") ||
                lower.Contains("per day") || lower.Contains("automation"));
    }

    static bool s_winePathLogged;

    void LogWinePathOnce(Node node)
    {
        if (s_winePathLogged) return;
        s_winePathLogged = true;
        List<string> path = new();
        for (Node? n = node; n != null; n = n.GetParent())
        {
            path.Add(n.Name.ToString());
        }
        path.Reverse();
        _ctx.Log("Hid wine strip: " + string.Join("/", path));
    }

    static Node? FindByName(Node root, string name)
    {
        if (root.Name.ToString() == name) return root;
        foreach (Node child in root.GetChildren())
        {
            Node? found = FindByName(child, name);
            if (found != null) return found;
        }
        return null;
    }

    void SweepOpenables()
    {
        if (!_settings.AutoOpenItems || _bank == null || _game == null) return;
        if (GameAccess.IsComputingOffline) return;

        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (now - _lastOpenSweep < 5) return;
        _lastOpenSweep = now;

        try
        {
            foreach (Item item in _game.Data.GetDataRegistryOutput<Item>().GetAllObjects())
            {
                if (!item.Capabilities.Contains<OpenableCapability>()) continue;
                if (_excludedOpenables.Contains(item.Id)) continue;

                int quantity = _bank.Inventory.GetQuantity(item);
                if (quantity > 0) Open(item, quantity);
            }
        }
        catch (Exception e)
        {
            LogOnce("Openable sweep failed: " + e.Message);
        }
    }

    static bool IsBone(Item item)
    {
        if (!item.Capabilities.TryGet<BuryCapability>(out _)) return false;
        string text = item.Id + " " + item.DisplayName.GetPluralText(1);
        return text.Contains("bone", StringComparison.OrdinalIgnoreCase);
    }

    // ------------------------------------------------------------------ available lists

    // Curated rarest-first order for the openable card grid. Anything not listed sorts last,
    // alphabetically, so new items still appear without breaking the build.
    static readonly string[] OpenableRarityOrder =
    {
        "MelvorBase:BlackDragonChest",
        "MelvorBase:KrakenChest",
        "MelvorBase:WurmChest",
        "MelvorBase:VenomChest",
        "MelvorBase:BloodSanctumChest",
        "MelvorBase:BlightedScarChest",
        "MelvorBase:ShiftsandChest",
        "MelvorBase:MurkwoodChest",
        "MelvorBase:GlowsquidChest",
        "MelvorBase:BlackstoneChest",
        "MelvorBase:HobgolbinChest",
        "MelvorBase:HarvestFarmChest",
        "MelvorBase:MidnightEscapeRewardBox",
        "MelvorBase:MoonlightDashRewardBox",
        "MelvorBase:NightClimbRewardBox",
        "MelvorBase:CharitableGiftOfCeedyr",
        "MelvorBase:SimpleGiftOfCeedyr",
        "MelvorBase:EagleNest",
        "MelvorBase:BirdNest",
        "MelvorBase:LargeSurveyFindings",
        "MelvorBase:MediumSurveyFindings",
        "MelvorBase:SmallSurveyFindings",
        "MelvorBase:ScorchedGeode",
        "MelvorBase:Geode",
        "MelvorBase:ElementalRunePackII",
        "MelvorBase:SecondaryRunePackII",
        "MelvorBase:HerbSeedPackII",
        "MelvorBase:ElementalRunePackI",
        "MelvorBase:SecondaryRunePackI",
        "MelvorBase:HerbSeedPackI",
        "MelvorBase:SeaweedClump",
        "MelvorBase:BaitBox",
        "MelvorBase:AmmoPackIIArrows",
        "MelvorBase:AmmoPackIIBolts",
        "MelvorBase:AmmoPackIIBoomerangs",
        "MelvorBase:AmmoPackIArrows",
        "MelvorBase:AmmoPackIBolts",
        "MelvorBase:AmmoPackIBoomerangs"
    };

    Available BuildAvailable(Game game)
    {
        var available = new Available();

        foreach (Item item in game.Data.GetDataRegistryOutput<Item>().GetAllObjects())
        {
            available.Items.Add(new ItemInfo
            {
                Id = item.Id,
                Name = item.DisplayName.GetPluralText(1),
                IconPath = IconPathOf(item)
            });

            if (item.Capabilities.Contains<CompostCapability>())
            {
                available.Compost.Add(new ItemInfo
                {
                    Id = item.Id,
                    Name = item.DisplayName.GetPluralText(1),
                    IconPath = IconPathOf(item)
                });
            }

            if (item.Capabilities.TryGet<BuryCapability>(out BuryCapability? bury) && IsBone(item))
            {
                available.Bones.Add(new BoneInfo
                {
                    Id = item.Id,
                    Name = item.DisplayName.GetPluralText(1),
                    IconPath = IconPathOf(item),
                    Points = (int)bury.CurrencyGain.Quantity
                });
            }

            if (item.Capabilities.Contains<OpenableCapability>())
            {
                available.Openables.Add(new OpenableInfo
                {
                    Id = item.Id,
                    Name = item.DisplayName.GetPluralText(1),
                    IconPath = IconPathOf(item)
                });
            }
        }

        available.Bones.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        available.Items.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        available.Compost.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        available.Openables.Sort((a, b) =>
        {
            int rank = OpenableRank(a.Id).CompareTo(OpenableRank(b.Id));
            return rank != 0
                ? rank
                : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        });
        return available;
    }

    static int OpenableRank(string id)
    {
        for (int i = 0; i < OpenableRarityOrder.Length; i++)
        {
            if (string.Equals(OpenableRarityOrder[i], id, StringComparison.OrdinalIgnoreCase))
                return i;
        }

        return OpenableRarityOrder.Length;
    }

    static string IconPathOf(Item item)
    {
        string path = item.Icon.ResourcePath;
        if (path.Length > 0 &&
            !path.EndsWith("/missing_artwork.png", StringComparison.OrdinalIgnoreCase))
        {
            return path;
        }

        string local = item.Id;
        int colon = local.LastIndexOf(':');
        if (colon >= 0) local = local[(colon + 1)..];

        string guess = "res://Assets/Items/" + local + ".png";
        return guess;
    }

    void ApplyBoneDefaults(List<BoneInfo> bones)
    {
        if (!_settings.BoneDefaultsApplied)
        {
            // Big Bone is auto-buried by default; only better bones are excluded.
            _settings.ExcludedBones = bones
                .Where(b => b.Points > 6)
                .Select(b => b.Id)
                .ToList();
            _settings.BoneDefaultsApplied = true;
            _settings.BigBoneDefaultRestored = true;
            _settings.Save(_settingsPath, _ctx.Log);
            _settingsStamp = File.GetLastWriteTimeUtc(_settingsPath);
            RebuildSets();

            _ctx.Log("Default bone exclusions: " +
                     string.Join(", ", bones.Where(b => b.Points > 6).Select(b => b.Name)));
            return;
        }

        if (_settings.BigBoneDefaultRestored) return;

        // 0.2.2 excluded Big Bone by default. Restore the intended default once, while
        // leaving the checkbox available so it can still be disabled in Mod Viewer.
        if (_settings.BigBoneDefaultApplied)
        {
            BoneInfo? bigBone = bones.FirstOrDefault(b =>
                b.Id.Contains("BigBone", StringComparison.OrdinalIgnoreCase) ||
                b.Name.Equals("Big Bone", StringComparison.OrdinalIgnoreCase) ||
                b.Name.Equals("Big Bones", StringComparison.OrdinalIgnoreCase));

            if (bigBone != null)
            {
                _settings.ExcludedBones ??= new List<string>();
                _settings.ExcludedBones.RemoveAll(id =>
                    id.Equals(bigBone.Id, StringComparison.OrdinalIgnoreCase));
                _ctx.Log("Big Bone is auto-buried by default again.");
            }
        }

        _settings.BigBoneDefaultRestored = true;
        _settings.Save(_settingsPath, _ctx.Log);
        _settingsStamp = File.GetLastWriteTimeUtc(_settingsPath);
        RebuildSets();
    }

    // ------------------------------------------------------------------ farming automation

    static bool BackgroundAutomationBlocked(Game? game) =>
        game != null && OsaatGuard.OsaatBridge.IsOsaatCharacter(game);

    void ApplyFreeAutomation(Game game)
    {
        if (_mods == null) return;
        if (BackgroundAutomationBlocked(game)) return;

        try
        {
            if (_settings.NoWineCost)
            {
                _mods.AddOrUpdate(FreeSource, FreeValues(game), 1.0);
                LogOnce("Farming automation costs are now free (wine and any other automation cost).");
            }
            else
            {
                _mods.Remove(FreeSource);
            }
        }
        catch (Exception e)
        {
            LogOnce("Could not change the farming automation cost: " + e.Message);
        }
    }

    void ApplyAutomation()
    {
        if (_farming == null || _passive == null) return;
        if (BackgroundAutomationBlocked(_game)) return;

        int purchased = 0;
        Item? compost = FindCompost();

        foreach (ActiveFarmingPlot plot in _passive.ActivePlots.Values)
        {
            if (!plot.IsPurchased) continue;
            purchased++;

            bool on = _settings.Automations;
            if (plot.AutoPlant != on) plot.AutoPlant = on;
            if (plot.AutoHarvest != on) plot.AutoHarvest = on;
            if (plot.AutoWater != on) plot.AutoWater = on;
            if (plot.AutoCompost != on) plot.AutoCompost = on;

            ActiveFarmingRecipe? recipe = plot.SelectedRecipe ?? plot.PlantedRecipe;
            bool requirementsMet = !(recipe?.AutomationRequirements is { } reqCheck && !reqCheck.AreMet);

            if (on && compost != null)
            {
                try
                {
                    if (plot.SelectedCompost == null ||
                        _bank?.Inventory.GetQuantity(plot.SelectedCompost) <= 0)
                        plot.SelectCompost(compost);

                    // The game's AutoCompost only applies compost when it plants. A newly
                    // bought plot can already be planted (or sit outside the planting tick)
                    // before a compost is selected, so apply it directly when the plot can
                    // still be composted and has none.
                    if (requirementsMet && plot.CanCompost && plot.CurrentCompost == null)
                    {
                        plot.Compost();
                        _ctx.Log($"Auto Farmer: composted {plot.Plot.DisplayName.Text} with " +
                                 $"{plot.SelectedCompost?.DisplayName.GetPluralText(1) ?? "compost"}.");
                    }
                }
                catch (Exception e)
                {
                    LogOnce("Could not compost " + plot.Plot.DisplayName.Text + ": " + e.Message);
                }
            }
            else if (on)
            {
                LogOnce("No compost in the bank; plots without a selection will stay unfertilised until some arrives.");
            }

            if (recipe?.AutomationRequirements is { } requirements && !requirements.AreMet)
            {
                string key = plot.Plot.Id + "|" + recipe.Recipe.Id;
                if (_loggedAutomation.Add(key))
                {
                    _ctx.Log($"{plot.Plot.DisplayName.Text} ({recipe.Recipe.DisplayName.Text}): " +
                             "automation requirements are not met; this plot will not be automated yet.");
                }
            }
        }

    }

    Item? FindCompost()
    {
        if (_game == null || _bank == null) return null;

        string wanted = _settings.FarmingCompostItem;
        Item? fertiliser = null;
        Item? fallback = null;

        foreach (Item item in _game.Data.GetDataRegistryOutput<Item>().GetAllObjects())
        {
            if (!item.Capabilities.Contains<CompostCapability>()) continue;
            if (_bank.Inventory.GetQuantity(item) <= 0) continue;

            // The configured compost wins; stop scanning as soon as it is found.
            if (!string.IsNullOrWhiteSpace(wanted) &&
                string.Equals(item.Id, wanted, StringComparison.OrdinalIgnoreCase))
                return item;

            fallback ??= item;
            string text = (item.Id + " " + item.DisplayName.GetPluralText(1)).ToLowerInvariant();
            if (fertiliser == null &&
                (text.Contains("fertiliser") || text.Contains("fertilizer")))
                fertiliser = item;
        }

        return fertiliser ?? fallback;
    }

    void ForceFarmingAutomation()
    {
        if (!_settings.Automations || !_settings.NoWineCost || _passive == null) return;
        if (BackgroundAutomationBlocked(_game)) return;

        foreach (ActiveFarmingPlot plot in _passive.ActivePlots.Values)
        {
            if (!plot.IsPurchased) continue;

            try
            {
                if (plot.CanHarvest && plot.AutoHarvest) plot.Harvest();
                if (plot.CanPlant && plot.AutoPlant && plot.SelectedRecipe != null) plot.Plant();
                if (plot.CanWater && plot.AutoWater) plot.Water();
            }
            catch (Exception e)
            {
                LogOnce("Farming automation failed: " + e.Message);
            }
        }
    }

    void TryStockMill()
    {
        if (!_settings.AutoMill || _mill?.Data == null) return;
        if (BackgroundAutomationBlocked(_game)) return;

        string character = string.IsNullOrWhiteSpace(_game?.CharacterName) ? "default" : _game!.CharacterName!;
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        _settings.MillStockedAtUnix ??= new Dictionary<string, long>();
        bool hasLast = _settings.MillStockedAtUnix.TryGetValue(character, out long last);
        bool periodicDue = !hasLast || now - last >= MillIntervalSeconds;
        bool stopped = !_mill.IsActive;
        bool grainWaiting = MillGrainWaiting();

        // Feed the mill whenever usable grain is sitting in the bank, not only on the
        // two-hour timer. The two-hour check remains as a fallback for empty mills.
        if (!grainWaiting && !periodicDue && !stopped) return;
        if (now - _lastMillRetry < 30) return;

        _lastMillRetry = now;
        StockMill(character, now, periodicDue || stopped);
    }

    bool MillGrainWaiting()
    {
        if (_mill?.Data == null || _bank == null || _mill.SelectedRecipe == null) return false;
        foreach (Item item in MillRecipeItems())
        {
            if (_bank.Inventory.GetQuantity(item) <= 0) continue;
            if (_mill.GrainMillInventory.GetMaxStackQuantityAvailable(item) > 0) return true;
        }
        return false;
    }

    IEnumerable<Item> MillRecipeItems()
    {
        if (_mill?.SelectedRecipe == null) yield break;

        var seen = new HashSet<Item>();
        foreach (var cost in _mill.SelectedRecipe.Stats.ItemCost.Values)
        {
            Item? item = cost.Value.Item;
            if (item == null || IsMillFlax(item) || !seen.Add(item)) continue;
            yield return item;
        }
    }

    static bool IsMillFlax(Item item)
    {
        try
        {
            if (string.Equals(item.LocalId, "Flax", StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(item.Id, "MelvorBase:Flax", StringComparison.OrdinalIgnoreCase)) return true;
            return string.Equals(item.DisplayName.GetPluralText(1), "Flax", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    int MillStorageTotal()
    {
        if (_mill?.Data == null) return 0;
        int total = 0;
        foreach (Item item in _mill.Data.StorageItems)
            total += _mill.GrainMillInventory.GetQuantity(item);
        return total;
    }

    void StockMill(string character, long now, bool stockCheck)
    {
        if (_mill?.Data == null) return;

        try
        {
            int before = MillStorageTotal();
            if (_mill.SelectedRecipe != null)
            {
                foreach (Item item in MillRecipeItems())
                {
                    int quantity = _bank?.Inventory.GetQuantity(item) ?? 0;
                    if (quantity > 0 && _mill.GrainMillInventory.GetMaxStackQuantityAvailable(item) > 0)
                        _mill.DepositItemToGrainMill(item, quantity);
                }
            }
            bool deposited = MillStorageTotal() > before;

            // Only ever start the mill. If it is already running, leave it running: calling
            // ToggleGrainMillTimer(true) while active would restart its timer, and passing false
            // would stop it. Never change the selected recipe: if its ingredients run out, leave
            // the mill stopped and wait rather than hopping to another recipe.
            bool started = false;
            if (!_mill.IsActive)
            {
                if (_mill.SelectedRecipe != null && _mill.CanCreateRecipe(_mill.SelectedRecipe))
                    started = _mill.ToggleGrainMillTimer(true);
            }

            if (_mill.IsActive)
            {
                if (stockCheck || started || deposited)
                {
                    _settings.MillStockedAtUnix[character] = now;
                    _settings.Save(_settingsPath, _ctx.Log);
                    if (File.Exists(_settingsPath))
                        _settingsStamp = File.GetLastWriteTimeUtc(_settingsPath);
                }

                _millFailureLogged = false;
                if (started)
                    _ctx.Log($"Grain mill stocked and started for {character}.");
                else if (deposited && !stockCheck)
                    _ctx.Log($"Grain mill topped up for {character}.");
                else if (stockCheck)
                    _ctx.Log($"Grain mill stocked for {character}; it was already running, so it was left running.");
            }
            else if (!_millFailureLogged)
            {
                _millFailureLogged = true;
                _ctx.Log(_mill.SelectedRecipe == null
                    ? $"Grain mill could not be started for {character}; select a mill recipe."
                    : $"Grain mill is waiting for ingredients for " +
                      $"{_mill.SelectedRecipe.Recipe.DisplayName.Text} for {character}.");
            }
        }
        catch (Exception e)
        {
            LogOnce("Grain mill stocking failed: " + e.Message);
        }
    }

    // ------------------------------------------------------------------ ranching

    void OnRanchMaintenanceUpdated(object? sender, EventArgs e)
    {
        if (!_settings.AutoRanchMaintenance) return;
        if (GameAccess.IsComputingOffline)
        {
            _ranchRepairPending = true;
            return;
        }

        TryRepairRanch();
    }

    void OnRanchAnimalsWantingPets(object? sender, ValueChangedEventArgs<int> e)
    {
        if (!_settings.AutoRanchPets || e.NewValue <= 0) return;
        if (GameAccess.IsComputingOffline)
        {
            _ranchPetPending = true;
            return;
        }

        TryPetRanchAnimals();
    }

    void TryRepairRanch()
    {
        if (!_settings.AutoRanchMaintenance || _ranchPassive == null) return;
        if (BackgroundAutomationBlocked(_game)) return;
        if (GameAccess.IsComputingOffline)
        {
            _ranchRepairPending = true;
            return;
        }

        var worn = new List<(ActiveRanchingLand Land, ActiveRanchingEnclosure Enclosure)>();
        foreach (ActiveRanchingLand land in _ranchPassive.ActiveLand.Values)
        {
            if (!land.IsPurchased || land.ActiveEnclosure is not { } enclosure) continue;
            if (enclosure.Maintenance >= 1.0) continue;
            worn.Add((land, enclosure));
        }
        if (worn.Count == 0) return;

        try { _ranchPassive.RepairAllEnclosures(); }
        catch (Exception e)
        {
            LogOnce("Ranch repair failed: " + e.Message);
            return;
        }

        foreach (var (land, enclosure) in worn)
        {
            if (enclosure.Maintenance >= 1.0) continue;

            try
            {
                string missing = MissingRepairCosts(enclosure);
                if (missing.Length == 0) continue;

                _ctx.Log("Auto Ranching: could not repair " +
                         $"{land.Land.DisplayName.Text} ({enclosure.CurrentEnclosure.DisplayName.Text}, " +
                         $"{enclosure.Maintenance:P0}). Missing {missing}.");
            }
            catch (Exception e)
            {
                LogOnce("Ranch repair cost check failed: " + e.Message);
            }
        }
    }

    string MissingRepairCosts(ActiveRanchingEnclosure enclosure)
    {
        using CostTracker costs = _ranchPassive!.GetRepairCostTracker(
            enclosure.CurrentEnclosure.Costs, enclosure.Maintenance);

        var missing = new List<string>();
        foreach (ItemCostTracker item in costs.Items)
        {
            int shortfall = item.Quantity - item.CurrentQuantity;
            if (shortfall > 0)
                missing.Add($"{shortfall:N0}x {item.Item.DisplayName.GetPluralText(shortfall)} (have {item.CurrentQuantity:N0})");
        }

        foreach (CurrencyCostTracker currency in costs.Currencies)
        {
            long shortfall = currency.Quantity - currency.CurrentQuantity;
            if (shortfall > 0)
                missing.Add($"{shortfall:N0} {currency.Currency.DisplayName.Text} (have {currency.CurrentQuantity:N0})");
        }

        return string.Join(", ", missing);
    }

    void TryPetRanchAnimals()
    {
        if (!_settings.AutoRanchPets || _ranchPassive == null || _inRanchPet) return;
        if (BackgroundAutomationBlocked(_game)) return;
        if (GameAccess.IsComputingOffline)
        {
            _ranchPetPending = true;
            return;
        }

        int wanting = _ranchPassive.GetAnimalsRequiringPets();
        if (wanting <= 0) return;

        _inRanchPet = true;
        try
        {
            // Petting one animal changes the count, which raises the event again; the guard
            // above stops that from re-entering this method.
            _ranchPassive.PetAllAnimals();
            _ctx.Log($"Auto Ranching: petted the animals that wanted attention ({wanting}).");
        }
        catch (Exception e)
        {
            LogOnce("Ranch petting failed: " + e.Message);
        }
        finally { _inRanchPet = false; }
    }

    static ModifierValues FreeValues(Game game)
    {
        if (s_freeValues != null && ReferenceEquals(s_freeFor, game)) return s_freeValues;

        // FlatAutomationCost is subtracted from every recipe's automation cost and clamped at 0.
        // A component-wide context covers every farming recipe and plot.
        const string json = """
            {
              "Stat": { "StatsType": "MelvorBase:FarmingAction", "Name": "FlatAutomationCost" },
              "Value": -1000000,
              "LocalContext": { "Component": { "Entity": "MelvorBase:Farming", "Component": "Passive" } },
              "FromContext": null,
              "Condition": null,
              "Scaling": null
            }
            """;

        var value = new ComponentModifierValue(game.Data, JsonDocument.Parse(json).RootElement);
        s_freeValues = new ModifierValues(
            new List<GlobalModifierValue>(),
            new List<ComponentModifierValue> { value },
            new List<CombatEffectModifierValue>());
        s_freeFor = game;
        return s_freeValues;
    }

    void LogOnce(string message)
    {
        if (_logged.Add(message)) _ctx.Log(message);
    }
}

