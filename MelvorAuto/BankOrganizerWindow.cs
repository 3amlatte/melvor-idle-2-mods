using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MelvorModLoader;
using ThreeAm.Ui;

namespace MelvorAuto;

/// <summary>
/// Auto Sorter window: pick a bank tab, choose what it should hold, preview and apply.
/// </summary>
internal sealed class BankOrganizerWindow
{
    static readonly (string Key, string Label, string Hint)[] Options =
    {
        ("BankAutoRoute", "Auto-route new items",
            "Move new items from Inbox to their tab automatically."),
        ("BankSplitGearByStyle", "Split combat gear by style",
            "Allow separate Melee, Ranged and Magic Gear tabs."),
        ("BankSortOwnTabs", "Sort items in my own tabs",
            "Move items that belong in a managed tab out of your own tabs."),
        ("BankMoveLockedItems", "Move locked stacks",
            "Let the organizer move stacks you have locked. Off keeps them where they are."),
        ("BankKeepOpenablesInInbox", "Keep openables in Inbox",
            "Leave chests and nests in Inbox so Auto Opener can process them."),
        ("BankRemoveEmptyTabs", "Remove empty tabs",
            "Delete empty tabs when applying the recommended setup.")
    };

    static readonly BankCategory[] AllCategories =
    {
        BankCategory.Inbox,
        BankCategory.CombatGear,
        BankCategory.MeleeGear,
        BankCategory.RangedGear,
        BankCategory.MagicGear,
        BankCategory.SkillTools,
        BankCategory.OresBars,
        BankCategory.WoodSeeds,
        BankCategory.FishFood,
        BankCategory.CraftFletch,
        BankCategory.FarmHerbs,
        BankCategory.PotionsMagic,
        BankCategory.HuntingRanching,
        BankCategory.MonsterDrops,
        BankCategory.Collectables
    };

    readonly CanvasLayer _layer;
    readonly CheckBox _enable;
    readonly VBoxContainer _tabList;
    readonly Button _addTab;
    readonly Button _removeEmpty;
    readonly Button _setupButton;
    readonly Button _setupPreview;
    readonly Label _setupSummary;
    readonly PopupPanel _setupPopup;
    readonly VBoxContainer _setupChecks;
    readonly OptionButton _typePicker;
    readonly Label _summary;
    readonly VBoxContainer _samples;
    readonly Button _apply;
    readonly Button _createTab;
    readonly Button _undo;
    readonly Label _status;
    readonly List<(string Key, CheckBox Box)> _boxes = new();
    readonly List<Button> _tabButtons = new();
    readonly List<(BankCategory Category, CheckBox Box)> _setupBoxes = new();
    readonly List<BankCategory> _typeValues = new();
    int _selectedTab;
    readonly Func<Settings> _settings;
    readonly Action<Settings> _save;
    readonly BankOrganizer _organizer;
    readonly UiPalette _palette;

    BankPlan? _plan;
    bool _syncing;
    bool _recommendedPlan;

    public BankOrganizerWindow(
        ModContext ctx,
        string modsFolder,
        Func<Settings> settings,
        Action<Settings> save,
        BankOrganizer organizer)
    {
        UiPalette palette = UiTheme.Load(modsFolder);
        _palette = palette;
        _settings = settings;
        _save = save;
        _organizer = organizer;

        _layer = new CanvasLayer { Layer = 112, Visible = false };

        var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        margin.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 24);
        margin.AddThemeConstantOverride("margin_top", 24);
        margin.AddThemeConstantOverride("margin_right", 24);
        margin.AddThemeConstantOverride("margin_bottom", 24);
        _layer.AddChild(margin);

        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        margin.AddChild(center);

        var panel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(840, 720),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        panel.Theme = UiTheme.BuildControls(palette);
        panel.AddThemeStyleboxOverride("panel", UiTheme.PanelBox(palette));
        center.AddChild(panel);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 8);
        panel.AddChild(column);

        var title = new Label { Text = "Auto Sorter" };
        title.AddThemeFontSizeOverride("font_size", 20);
        title.AddThemeColorOverride("font_color", _palette.Accent);
        column.AddChild(title);

        var subtitle = new Label { Text = "Pick a bank tab, then choose what it should hold." };
        subtitle.AddThemeFontSizeOverride("font_size", 14);
        subtitle.AddThemeColorOverride("font_color", _palette.Text);
        column.AddChild(subtitle);

        var hint = new Label
        {
            Text = "Matching stacks move into the tab and everything else moves back to the Inbox. " +
                   "Preview first; Apply only moves stacks, and Undo lasts until the game restarts.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        hint.AddThemeFontSizeOverride("font_size", 10);
        hint.AddThemeColorOverride("font_color", _palette.Muted);
        column.AddChild(hint);

        _enable = new CheckBox { Text = "Enable Auto Sorter" };
        _enable.Toggled += _ => OnSettingChanged();
        column.AddChild(_enable);

        var quick = new HBoxContainer();
        quick.AddThemeConstantOverride("separation", 8);
        var quickLabel = new Label
        {
            Text = "Quick setup",
            CustomMinimumSize = new Vector2(90, 0)
        };
        quick.AddChild(quickLabel);

        _setupButton = new Button { Text = "Choose tabs..." };
        _setupButton.Pressed += OpenSetupPopup;
        quick.AddChild(_setupButton);

        _setupPreview = new Button { Text = "Preview setup" };
        _setupPreview.Pressed += PreviewRecommended;
        quick.AddChild(_setupPreview);

        _setupSummary = new Label
        {
            Text = "",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        _setupSummary.AddThemeFontSizeOverride("font_size", 11);
        _setupSummary.AddThemeColorOverride("font_color", _palette.Muted);
        quick.AddChild(_setupSummary);
        column.AddChild(quick);

        column.AddChild(new HSeparator());

        var tabHeader = new HBoxContainer();
        tabHeader.AddThemeConstantOverride("separation", 8);
        var tabHeaderLabel = new Label
        {
            Text = "1. Bank tabs",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        tabHeader.AddChild(tabHeaderLabel);

        _removeEmpty = new Button { Text = "Remove empty" };
        _removeEmpty.Pressed += RemoveEmptyTabsClicked;
        tabHeader.AddChild(_removeEmpty);

        _addTab = new Button { Text = "+ Add tab" };
        _addTab.Pressed += AddBankTab;
        tabHeader.AddChild(_addTab);
        column.AddChild(tabHeader);

        var tabScroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0, 120),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        column.AddChild(tabScroll);

        _tabList = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _tabList.AddThemeConstantOverride("separation", 3);
        tabScroll.AddChild(_tabList);

        _typePicker = new OptionButton
        {
            CustomMinimumSize = new Vector2(0, 28),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            TooltipText = "What this tab should hold. The tab is renamed to this type " +
                          "and matching items are moved into it."
        };
        _typePicker.ItemSelected += _ => OnTypeChanged();
        column.AddChild(Row("2. Tab type", _typePicker));

        _summary = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = ""
        };
        _summary.AddThemeFontSizeOverride("font_size", 13);
        _summary.AddThemeColorOverride("font_color", _palette.Accent);
        column.AddChild(_summary);

        var scroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0, 110),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        column.AddChild(scroll);

        _samples = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _samples.AddThemeConstantOverride("separation", 2);
        scroll.AddChild(_samples);

        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 8);
        column.AddChild(buttons);

        _apply = new Button { Text = "Sort this tab" };
        _apply.Pressed += Apply;
        buttons.AddChild(_apply);

        _createTab = new Button
        {
            Text = "Auto-create tab",
            TooltipText = "Create a new tab for the selected type and move matching items into it."
        };
        _createTab.Pressed += AutoCreateTab;
        buttons.AddChild(_createTab);

        _undo = new Button { Text = "Undo" };
        _undo.Pressed += Undo;
        buttons.AddChild(_undo);

        var close = new Button { Text = "Close" };
        close.Pressed += Hide;
        buttons.AddChild(close);

        column.AddChild(new HSeparator());

        var advanced = new Label { Text = "Advanced" };
        advanced.AddThemeFontSizeOverride("font_size", 13);
        advanced.AddThemeColorOverride("font_color", _palette.Accent);
        column.AddChild(advanced);

        var grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 16);
        grid.AddThemeConstantOverride("v_separation", 4);
        column.AddChild(grid);

        foreach (var (key, label, tooltip) in Options)
        {
            var check = new CheckBox
            {
                Text = label,
                TooltipText = tooltip,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
            };
            check.Toggled += _ => OnAdvancedToggled(key);
            _boxes.Add((key, check));
            grid.AddChild(check);
        }

        var footer = new HBoxContainer();
        footer.AddThemeConstantOverride("separation", 8);
        column.AddChild(footer);

        var saveButton = new Button { Text = "Save settings" };
        saveButton.Pressed += Save;
        footer.AddChild(saveButton);

        _status = new Label
        {
            Text = "Load a character first.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        _status.AddThemeFontSizeOverride("font_size", 11);
        _status.AddThemeColorOverride("font_color", _palette.Muted);
        footer.AddChild(_status);

        _setupPopup = new PopupPanel
        {
            Theme = UiTheme.BuildControls(palette),
            Size = new Vector2I(380, 520)
        };
        var popupMargin = new MarginContainer();
        popupMargin.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        popupMargin.AddThemeConstantOverride("margin_left", 14);
        popupMargin.AddThemeConstantOverride("margin_top", 14);
        popupMargin.AddThemeConstantOverride("margin_right", 14);
        popupMargin.AddThemeConstantOverride("margin_bottom", 14);
        _setupPopup.AddChild(popupMargin);

        var popupColumn = new VBoxContainer { CustomMinimumSize = new Vector2(350, 480) };
        popupColumn.AddThemeConstantOverride("separation", 8);
        popupMargin.AddChild(popupColumn);

        var popupTitle = new Label { Text = "Tabs to create" };
        popupTitle.AddThemeFontSizeOverride("font_size", 16);
        popupTitle.AddThemeColorOverride("font_color", _palette.Accent);
        popupColumn.AddChild(popupTitle);

        var popupHint = new Label
        {
            Text = "Choose the category tabs used by Quick setup.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        popupHint.AddThemeFontSizeOverride("font_size", 10);
        popupHint.AddThemeColorOverride("font_color", _palette.Muted);
        popupColumn.AddChild(popupHint);

        var setupScroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0, 350),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        popupColumn.AddChild(setupScroll);
        _setupChecks = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _setupChecks.AddThemeConstantOverride("separation", 2);
        setupScroll.AddChild(_setupChecks);

        var popupButtons = new HBoxContainer();
        popupButtons.AddThemeConstantOverride("separation", 8);
        popupColumn.AddChild(popupButtons);

        var popupPreview = new Button { Text = "Preview setup" };
        popupPreview.Pressed += () =>
        {
            _setupPopup.Hide();
            PreviewRecommended();
        };
        popupButtons.AddChild(popupPreview);

        var popupClose = new Button { Text = "Close" };
        popupClose.Pressed += () => _setupPopup.Hide();
        popupButtons.AddChild(popupClose);

        ctx.Tree.Root.AddChild(_setupPopup);
        ctx.Tree.Root.AddChild(_layer);
        SyncFromSettings();
    }

    static HBoxContainer Row(string text, Control field)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);

        var label = new Label
        {
            Text = text,
            CustomMinimumSize = new Vector2(140, 0)
        };
        row.AddChild(label);

        field.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row.AddChild(field);
        return row;
    }

    public bool Visible => _layer.Visible;

    public void Toggle()
    {
        if (!_layer.Visible) Refresh();
        _layer.Visible = !_layer.Visible;
    }

    public void Hide()
    {
        _setupPopup.Hide();
        _layer.Visible = false;
    }

    void SelectTab(int index)
    {
        _selectedTab = index;
        UpdateTabSelection();
        RefreshTypes();
        RefreshPreview();
    }

    void UpdateTabSelection()
    {
        for (int i = 0; i < _tabButtons.Count; i++)
        {
            _tabButtons[i].AddThemeColorOverride("font_color",
                i == _selectedTab ? _palette.Accent : _palette.Text);
        }
    }

    void AddBankTab()
    {
        if (_organizer.AddTab(out string label, out string message))
        {
            Refresh(label);
            _status.Text = message;
        }
        else
        {
            _status.Text = message;
        }
    }

    void RemoveEmptyTabsClicked()
    {
        if (_organizer.RemoveEmptyTabs(out _, out string message))
        {
            Refresh();
            _status.Text = message;
        }
        else
        {
            _status.Text = message;
        }
    }

    void OpenSetupPopup()
    {
        RebuildSetupChecks();
        UpdateSetupSummary();
        _setupPopup.PopupCentered(new Vector2I(380, 520));
    }

    void RebuildSetupChecks()
    {
        foreach (Node child in _setupChecks.GetChildren())
        {
            _setupChecks.RemoveChild(child);
            child.QueueFree();
        }
        _setupBoxes.Clear();

        Settings settings = _settings();
        var selected = new HashSet<string>(
            settings.BankSetupCategories ?? new List<string>(),
            StringComparer.OrdinalIgnoreCase);

        foreach (BankCategory category in ChooserCategories(settings))
        {
            var check = new CheckBox
            {
                Text = BankOrganizer.Label(category, settings),
                ButtonPressed = selected.Contains(category.ToString())
            };
            check.Toggled += _ => UpdateSetupCategories();
            _setupBoxes.Add((category, check));
            _setupChecks.AddChild(check);
        }
    }

    static IEnumerable<BankCategory> ChooserCategories(Settings settings)
    {
        foreach (BankCategory category in AllCategories)
        {
            if (category == BankCategory.Inbox) continue;
            if (!settings.BankSplitGearByStyle &&
                (category == BankCategory.MeleeGear ||
                 category == BankCategory.RangedGear ||
                 category == BankCategory.MagicGear))
                continue;
            yield return category;
        }
    }

    void UpdateSetupCategories()
    {
        Settings settings = _settings();
        settings.BankSetupCategories = _setupBoxes
            .Where(pair => pair.Box.ButtonPressed)
            .Select(pair => pair.Category.ToString())
            .ToList();
        _save(settings);
        UpdateSetupSummary();
    }

    void UpdateSetupSummary()
    {
        Settings settings = _settings();
        var selected = new HashSet<string>(
            settings.BankSetupCategories ?? new List<string>(),
            StringComparer.OrdinalIgnoreCase);
        int count = ChooserCategories(settings).Count(category => selected.Contains(category.ToString()));
        _setupSummary.Text = count == 0
            ? "No category tabs selected"
            : $"{count} category tab(s) selected";
        _setupPreview.Disabled = count == 0;
    }

    void PreviewRecommended()
    {
        ReadSettings();
        ClearSamples();
        _plan = _organizer.BuildPlan(out string error);
        _recommendedPlan = false;
        _apply.Disabled = true;

        if (_plan == null)
        {
            _summary.Text = "";
            _status.Text = error;
            return;
        }

        _recommendedPlan = true;
        _summary.Text = $"Recommended setup: {_plan.NewTabs} new tab(s), " +
                         $"{_plan.Moves} stack(s) move, {_plan.LockedSkipped} locked left in place.";
        _apply.Text = "Apply setup";
        _apply.Disabled = false;
        _undo.Disabled = !_organizer.HasUndo;
        _status.Text = "Preview only. Nothing has been moved yet.";
        FillSamples(_plan.Samples);
    }

    void OnTypeChanged()
    {
        if (_syncing) return;
        RefreshPreview();
    }

    void OnSettingChanged()
    {
        if (_syncing) return;
        _settings().BankOrganizerEnabled = _enable.ButtonPressed;
        RefreshPreview();
    }

    void OnAdvancedToggled(string key)
    {
        if (_syncing) return;
        ReadSettings();
        if (key == "BankSplitGearByStyle") RefreshTypes();
        RefreshPreview();
    }

    void Refresh(string? selectLabel = null)
    {
        SyncFromSettings();
        RefreshTabs(selectLabel);
        RefreshTypes();
        RefreshPreview();
    }

    int SelectedTabIndex()
    {
        if (_organizer.Bank == null || _organizer.Bank.InventoryTabs.Count == 0) return -1;
        return Math.Clamp(_selectedTab, 0, _organizer.Bank.InventoryTabs.Count - 1);
    }

    BankCategory SelectedCategory()
    {
        int selected = _typePicker.Selected;
        if (selected < 0 || selected >= _typeValues.Count) return BankCategory.Inbox;
        return _typeValues[selected];
    }

    void RefreshTabs(string? selectLabel)
    {
        int previous = SelectedTabIndex();
        string? previousLabel = _organizer.Bank != null && previous >= 0 &&
                                previous < _organizer.Bank.InventoryTabs.Count
            ? _organizer.Bank.InventoryTabs[previous].Label
            : null;

        foreach (Node child in _tabList.GetChildren())
        {
            _tabList.RemoveChild(child);
            child.QueueFree();
        }
        _tabButtons.Clear();

        int count = _organizer.Bank?.InventoryTabs.Count ?? 0;
        for (int i = 0; i < count; i++)
        {
            int index = i;
            var tab = _organizer.Bank!.InventoryTabs[i];
            var button = new Button
            {
                Text = $"{tab.Label}  -  {tab.Stacks.Count} stacks",
                Alignment = HorizontalAlignment.Left,
                CustomMinimumSize = new Vector2(0, 24),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
            };
            button.Pressed += () => SelectTab(index);
            _tabList.AddChild(button);
            _tabButtons.Add(button);
        }

        int choice = 0;
        string? wanted = selectLabel ?? previousLabel;
        if (!string.IsNullOrEmpty(wanted))
        {
            for (int i = 0; i < count; i++)
            {
                if (string.Equals(_organizer.Bank!.InventoryTabs[i].Label, wanted,
                        StringComparison.OrdinalIgnoreCase))
                {
                    choice = i;
                    break;
                }
            }
        }
        else if (previous >= 0 && previous < count)
        {
            choice = previous;
        }

        _selectedTab = count == 0 ? -1 : Math.Clamp(choice, 0, count - 1);
        UpdateTabSelection();
    }

    void RefreshTypes(string? preferredLabel = null)
    {
        Settings settings = _settings();
        int tabIndex = SelectedTabIndex();
        BankCategory? preferred = null;

        if (preferredLabel != null)
            preferred = MatchCategory(preferredLabel, settings);
        else if (tabIndex >= 0 && _organizer.Bank != null &&
                 tabIndex < _organizer.Bank.InventoryTabs.Count)
            preferred = MatchCategory(_organizer.Bank.InventoryTabs[tabIndex].Label, settings);

        _syncing = true;
        _typePicker.Clear();
        _typeValues.Clear();

        if (tabIndex == 0)
        {
            AddType(BankCategory.Inbox, settings);
            _typePicker.Disabled = true;
        }
        else
        {
            AddType(BankCategory.CombatGear, settings);
            if (settings.BankSplitGearByStyle)
            {
                AddType(BankCategory.MeleeGear, settings);
                AddType(BankCategory.RangedGear, settings);
                AddType(BankCategory.MagicGear, settings);
            }
            foreach (BankCategory category in AllCategories)
            {
                if (category == BankCategory.Inbox ||
                    category == BankCategory.CombatGear ||
                    category == BankCategory.MeleeGear ||
                    category == BankCategory.RangedGear ||
                    category == BankCategory.MagicGear)
                    continue;
                AddType(category, settings);
            }
            _typePicker.Disabled = false;
        }

        int choice = 0;
        if (preferred != null)
        {
            int found = _typeValues.IndexOf(preferred.Value);
            if (found >= 0) choice = found;
        }
        _typePicker.Selected = Math.Clamp(choice, 0, Math.Max(0, _typeValues.Count - 1));
        _syncing = false;
    }

    void AddType(BankCategory category, Settings settings)
    {
        _typePicker.AddItem(BankOrganizer.Label(category, settings));
        _typeValues.Add(category);
    }

    BankCategory? MatchCategory(string label, Settings settings)
    {
        foreach (BankCategory category in AllCategories)
        {
            if (string.Equals(BankOrganizer.Label(category, settings), label,
                    StringComparison.OrdinalIgnoreCase))
                return category;
        }
        return null;
    }

    void RefreshPreview()
    {
        _recommendedPlan = false;
        _plan = null;
        ClearSamples();
        _apply.Text = "Sort this tab";
        _apply.Disabled = true;
        _undo.Disabled = !_organizer.HasUndo;
        _addTab.Disabled = _organizer.Bank == null || _organizer.Conflict;
        _removeEmpty.Disabled = _organizer.Bank == null || _organizer.Conflict;
        _createTab.Disabled = _organizer.Bank == null || _organizer.Conflict ||
                              SelectedCategory() == BankCategory.Inbox;

        if (_organizer.Conflict)
        {
            _summary.Text = "";
            _status.Text = "Easy Bank Setup or Bank Organizer is installed. Disable one before using this.";
            return;
        }
        if (_organizer.Bank == null)
        {
            _summary.Text = "";
            _status.Text = "Load a character first.";
            return;
        }

        Settings settings = _settings();
        if (!settings.BankOrganizerEnabled)
        {
            _summary.Text = "";
            _status.Text = "Enable Auto Sorter, then pick a tab and a type.";
            return;
        }

        int tabIndex = SelectedTabIndex();
        BankCategory category = SelectedCategory();
        _plan = _organizer.BuildPlanForTab(tabIndex, category, out string error);

        if (_plan == null)
        {
            _summary.Text = "";
            _status.Text = error;
            return;
        }

        string target = _plan.RenameTo ?? BankOrganizer.Label(category, settings);
        _summary.Text = tabIndex < 0
            ? $"Create a new \"{target}\" tab."
            : $"Turn \"{_plan.RenameFrom}\" into \"{target}\".";
        _summary.Text += $"\n{_plan.MovedIn} stack(s) move in, {_plan.MovedOut} move to Inbox, " +
                         $"{_plan.LockedSkipped} locked left in place.";

        _apply.Text = tabIndex < 0 ? "Create tab and sort" : "Sort this tab";
        _apply.Disabled = false;
        _undo.Disabled = !_organizer.HasUndo;
        _status.Text = "Preview only. Nothing has been moved yet.";
        FillSamples(_plan.Samples);
    }

    void FillSamples(IEnumerable<string> samples)
    {
        ClearSamples();
        var rows = samples.ToList();
        if (rows.Count == 0)
        {
            var none = new Label { Text = "No stacks need to move." };
            none.AddThemeFontSizeOverride("font_size", 10);
            none.AddThemeColorOverride("font_color", _palette.Muted);
            _samples.AddChild(none);
            return;
        }

        foreach (string sample in rows)
        {
            var row = new Label
            {
                Text = sample,
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            row.AddThemeFontSizeOverride("font_size", 10);
            row.AddThemeColorOverride("font_color", _palette.Muted);
            _samples.AddChild(row);
        }
    }

    void ClearSamples()
    {
        foreach (Node child in _samples.GetChildren())
        {
            _samples.RemoveChild(child);
            child.QueueFree();
        }
    }

    void Apply()
    {
        if (_organizer.Bank == null) return;

        if (_recommendedPlan && _plan != null)
        {
            BankPlan recommended = _plan;
            if (_organizer.Apply(recommended, out string setupMessage))
            {
                _recommendedPlan = false;
                Refresh();
                _status.Text = setupMessage;
            }
            else
            {
                _status.Text = setupMessage;
            }
            return;
        }

        int tabIndex = SelectedTabIndex();
        BankCategory category = SelectedCategory();
        BankPlan? plan = _organizer.BuildPlanForTab(tabIndex, category, out string error);
        if (plan == null)
        {
            _status.Text = error;
            return;
        }

        if (_organizer.Apply(plan, out string message))
        {
            _status.Text = message;
            Refresh(plan.RenameTo);
            _status.Text = message;
        }
        else
        {
            _status.Text = message;
        }
    }

    void AutoCreateTab()
    {
        BankCategory category = SelectedCategory();
        if (category == BankCategory.Inbox)
        {
            _status.Text = "The Inbox tab already exists.";
            return;
        }

        BankPlan? plan = _organizer.BuildPlanForTab(-1, category, out string error);
        if (plan == null)
        {
            _status.Text = error;
            return;
        }

        if (_organizer.Apply(plan, out string message))
        {
            Refresh(plan.RenameTo);
            _status.Text = message;
        }
        else
        {
            _status.Text = message;
        }
    }

    void Undo()
    {
        _organizer.Undo(out string message);
        _status.Text = message;
        Refresh();
        _status.Text = message;
    }

    void ReadSettings()
    {
        Settings settings = _settings();
        settings.BankOrganizerEnabled = _enable.ButtonPressed;
        foreach (var (key, box) in _boxes)
            Apply(settings, key, box.ButtonPressed);
    }

    void Save()
    {
        ReadSettings();
        _save(_settings());
        RefreshPreview();
        _status.Text = "Auto Sorter settings saved.";
    }

    void SyncFromSettings()
    {
        Settings settings = _settings();
        _syncing = true;
        _enable.ButtonPressed = settings.BankOrganizerEnabled;
        foreach (var (key, box) in _boxes)
            box.ButtonPressed = Read(settings, key);
        _syncing = false;
        UpdateSetupSummary();
    }

    static bool Read(Settings settings, string key) => key switch
    {
        "BankAutoRoute" => settings.BankAutoRoute,
        "BankSplitGearByStyle" => settings.BankSplitGearByStyle,
        "BankSortOwnTabs" => settings.BankSortOwnTabs,
        "BankMoveLockedItems" => settings.BankMoveLockedItems,
        "BankKeepOpenablesInInbox" => settings.BankKeepOpenablesInInbox,
        "BankRemoveEmptyTabs" => settings.BankRemoveEmptyTabs,
        _ => false
    };

    static void Apply(Settings settings, string key, bool value)
    {
        switch (key)
        {
            case "BankAutoRoute": settings.BankAutoRoute = value; break;
            case "BankSplitGearByStyle": settings.BankSplitGearByStyle = value; break;
            case "BankSortOwnTabs": settings.BankSortOwnTabs = value; break;
            case "BankMoveLockedItems": settings.BankMoveLockedItems = value; break;
            case "BankKeepOpenablesInInbox": settings.BankKeepOpenablesInInbox = value; break;
            case "BankRemoveEmptyTabs": settings.BankRemoveEmptyTabs = value; break;
        }
    }
}
