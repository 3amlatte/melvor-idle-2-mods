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
        ("BankAutoRoute", "Auto sort new items",
            "Sort new items into their tab automatically."),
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

    static readonly (string Title, BankCategory[] Categories)[] SetupGroups =
    {
        ("Combat", new[]
        {
            BankCategory.CombatGear, BankCategory.MeleeGear,
            BankCategory.RangedGear, BankCategory.MagicGear
        }),
        ("Gathering", new[]
        {
            BankCategory.SkillTools, BankCategory.OresBars,
            BankCategory.WoodSeeds, BankCategory.FishFood,
            BankCategory.Astrology
        }),
        ("Production", new[]
        {
            BankCategory.Cooking,
            BankCategory.CraftFletch, BankCategory.Fletch, BankCategory.FarmHerbs,
            BankCategory.PotionsMagic
        }),
        ("Other", new[]
        {
            BankCategory.HuntingRanching, BankCategory.MonsterDrops,
            BankCategory.Bones, BankCategory.Misc, BankCategory.Collectables
        })
    };

    static readonly BankCategory[] AllCategories =
    {
        BankCategory.Inbox,
        BankCategory.CombatGear,
        BankCategory.MeleeGear,
        BankCategory.RangedGear,
        BankCategory.MagicGear,
        BankCategory.Astrology,
        BankCategory.SkillTools,
        BankCategory.OresBars,
        BankCategory.WoodSeeds,
        BankCategory.FishFood,
        BankCategory.Cooking,
        BankCategory.CraftFletch,
        BankCategory.Fletch,
        BankCategory.FarmHerbs,
        BankCategory.PotionsMagic,
        BankCategory.HuntingRanching,
        BankCategory.MonsterDrops,
        BankCategory.Bones,
        BankCategory.Misc,
        BankCategory.Collectables
    };

    readonly CanvasLayer _layer;
    readonly PanelContainer _panel;
    readonly CheckBox _enable;
    readonly VBoxContainer _tabList;
    readonly Button _quickSetup;
    readonly Button _setupPreview;
    readonly Label _setupSummary;
    readonly PopupPanel _setupPopup;
    readonly VBoxContainer _setupChecks;
    readonly Label _summary;
    readonly ScrollContainer _sampleScroll;
    readonly VBoxContainer _samples;
    readonly Button _apply;
    readonly Button _createTab;
    readonly Button _undo;
    readonly ConfirmationDialog _resetDialog;
    readonly Label _status;
    readonly List<(string Key, CheckBox Box)> _boxes = new();
    readonly List<Button> _tabButtons = new();
    readonly List<(BankCategory Category, CheckBox Box)> _setupBoxes = new();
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

        _panel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(840, 820),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        PanelContainer panel = _panel;
        panel.Theme = UiTheme.BuildControls(palette);
        panel.AddThemeStyleboxOverride("panel", UiTheme.PanelBox(palette));
        center.AddChild(panel);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 8);
        panel.AddChild(column);

        var titleRow = new HBoxContainer();
        titleRow.AddThemeConstantOverride("separation", 8);
        column.AddChild(titleRow);

        var title = new Label
        {
            Text = "Auto Sorter",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        title.AddThemeFontSizeOverride("font_size", 20);
        title.AddThemeColorOverride("font_color", _palette.Accent);
        titleRow.AddChild(title);

        var close = new Button
        {
            Text = "X",
            CustomMinimumSize = new Vector2(32, 32),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd,
            SizeFlagsVertical = Control.SizeFlags.ShrinkBegin
        };
        close.AddThemeFontSizeOverride("font_size", 16);
        close.Pressed += Hide;
        titleRow.AddChild(close);

        _enable = new CheckBox { Text = "Enable Auto Sorter" };
        _enable.Toggled += _ => OnSettingChanged();
        column.AddChild(_enable);

        _quickSetup = new Button { Text = "Quick setup" };
        _quickSetup.Pressed += OpenSetupPopup;
        column.AddChild(_quickSetup);

        column.AddChild(new HSeparator());

        column.AddChild(new Label { Text = "1. Bank tabs" });

        var tabScroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0, 220),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        column.AddChild(tabScroll);

        _tabList = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _tabList.AddThemeConstantOverride("separation", 3);
        tabScroll.AddChild(_tabList);

        _summary = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = ""
        };
        _summary.AddThemeFontSizeOverride("font_size", 13);
        _summary.AddThemeColorOverride("font_color", _palette.Accent);
        column.AddChild(_summary);

        _sampleScroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0, 100),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            Visible = false
        };
        column.AddChild(_sampleScroll);

        _samples = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _samples.AddThemeConstantOverride("separation", 2);
        _sampleScroll.AddChild(_samples);

        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 8);
        column.AddChild(buttons);

        _apply = new Button { Text = "Apply setup", Visible = false };
        _apply.Pressed += Apply;
        buttons.AddChild(_apply);

        _createTab = new Button { Text = "Sort" };
        _createTab.Pressed += AutoCreateSelectedTabs;
        buttons.AddChild(_createTab);

        _undo = new Button { Text = "Undo" };
        _undo.Pressed += Undo;
        buttons.AddChild(_undo);

        var reset = new Button { Text = "Reset" };
        reset.Pressed += OpenResetDialog;
        buttons.AddChild(reset);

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
            Size = new Vector2I(620, 700)
        };
        _setupPopup.AddThemeStyleboxOverride("panel", UiTheme.PanelBox(palette));

        var popupMargin = new MarginContainer();
        popupMargin.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        popupMargin.AddThemeConstantOverride("margin_left", 20);
        popupMargin.AddThemeConstantOverride("margin_top", 18);
        popupMargin.AddThemeConstantOverride("margin_right", 20);
        popupMargin.AddThemeConstantOverride("margin_bottom", 18);
        _setupPopup.AddChild(popupMargin);

        var popupColumn = new VBoxContainer { CustomMinimumSize = new Vector2(580, 0) };
        popupColumn.AddThemeConstantOverride("separation", 10);
        popupMargin.AddChild(popupColumn);

        var popupTitle = new Label { Text = "Quick setup" };
        popupTitle.AddThemeFontSizeOverride("font_size", 22);
        popupTitle.AddThemeColorOverride("font_color", _palette.Accent);
        popupColumn.AddChild(popupTitle);

        var popupHint = new Label
        {
            Text = "Choose the category tabs to create. Existing tabs with the same name are reused.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        popupHint.AddThemeFontSizeOverride("font_size", 12);
        popupHint.AddThemeColorOverride("font_color", _palette.Muted);
        popupColumn.AddChild(popupHint);

        var popupTools = new HBoxContainer();
        popupTools.AddThemeConstantOverride("separation", 8);
        popupColumn.AddChild(popupTools);

        var selectAll = new Button { Text = "Select all" };
        selectAll.Pressed += () => SetAllSetup(true);
        popupTools.AddChild(selectAll);

        var clearAll = new Button { Text = "Clear" };
        clearAll.Pressed += () => SetAllSetup(false);
        popupTools.AddChild(clearAll);

        _setupSummary = new Label
        {
            Text = "",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        _setupSummary.AddThemeFontSizeOverride("font_size", 12);
        _setupSummary.AddThemeColorOverride("font_color", _palette.Muted);
        popupTools.AddChild(_setupSummary);

        var setupScroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0, 360),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        popupColumn.AddChild(setupScroll);
        _setupChecks = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _setupChecks.AddThemeConstantOverride("separation", 6);
        setupScroll.AddChild(_setupChecks);

        var popupButtons = new HBoxContainer();
        popupButtons.AddThemeConstantOverride("separation", 8);
        popupColumn.AddChild(popupButtons);

        _setupPreview = new Button { Text = "Preview setup", CustomMinimumSize = new Vector2(150, 32) };
        var primary = new StyleBoxFlat
        {
            BgColor = _palette.Accent,
            BorderColor = _palette.Accent
        };
        primary.SetBorderWidthAll(1);
        primary.SetCornerRadiusAll(5);
        primary.SetContentMarginAll(6);
        var primaryHover = primary.Duplicate() as StyleBoxFlat;
        if (primaryHover != null)
        {
            primaryHover.BgColor = _palette.Accent.Lightened(0.12f);
            primaryHover.BorderColor = _palette.Accent.Lightened(0.12f);
        }
        _setupPreview.AddThemeStyleboxOverride("normal", primary);
        _setupPreview.AddThemeStyleboxOverride("hover", primaryHover ?? primary);
        _setupPreview.AddThemeStyleboxOverride("pressed", primary);
        _setupPreview.AddThemeStyleboxOverride("focus", primary);
        _setupPreview.AddThemeColorOverride("font_color", _palette.Panel);
        _setupPreview.AddThemeColorOverride("font_hover_color", _palette.Panel);
        _setupPreview.AddThemeColorOverride("font_pressed_color", _palette.Panel);
        _setupPreview.Pressed += () =>
        {
            _setupPopup.Hide();
            PreviewRecommended();
        };
        popupButtons.AddChild(_setupPreview);

        var popupClose = new Button { Text = "Close" };
        popupClose.Pressed += () => _setupPopup.Hide();
        popupButtons.AddChild(popupClose);

        _resetDialog = new ConfirmationDialog
        {
            Title = "Reset bank",
            DialogText = "Delete every tab except one and move all items into a single tab?\n\n" +
                         "This cannot be undone.",
            OkButtonText = "Reset bank",
            CancelButtonText = "Cancel",
            Theme = UiTheme.BuildControls(palette)
        };
        _resetDialog.Confirmed += ResetBank;

        ctx.Tree.Root.AddChild(_setupPopup);
        ctx.Tree.Root.AddChild(_resetDialog);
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
        if (!_layer.Visible)
        {
            FitPanel();
            Refresh();
        }
        _layer.Visible = !_layer.Visible;
    }

    void FitPanel()
    {
        Vector2 viewport = _layer.GetViewport().GetVisibleRect().Size;
        if (viewport.X <= 0 || viewport.Y <= 0) return;

        float width = Mathf.Min(840f, viewport.X - 48f);
        float height = Mathf.Min(820f, viewport.Y - 48f);
        _panel.CustomMinimumSize = new Vector2(
            Mathf.Max(520f, width), Mathf.Max(420f, height));
    }

    public void Hide()
    {
        _setupPopup.Hide();
        _resetDialog.Hide();
        _layer.Visible = false;
    }

    void SelectTab(int index)
    {
        _selectedTab = index;
        UpdateTabSelection();
        RefreshPreview();
    }

    void SortTab(int index)
    {
        _selectedTab = index;
        UpdateTabSelection();
        RefreshPreview();
        Apply();
    }

    void UpdateTabSelection()
    {
        for (int i = 0; i < _tabButtons.Count; i++)
        {
            _tabButtons[i].AddThemeColorOverride("font_color",
                i == _selectedTab ? _palette.Accent : _palette.Text);
        }
    }

    void OpenSetupPopup()
    {
        RebuildSetupChecks();
        UpdateSetupSummary();
        _setupPopup.PopupCentered(new Vector2I(620, 700));
        Callable.From(FitSetupPopup).CallDeferred();
    }

    void FitSetupPopup()
    {
        if (!_setupPopup.Visible) return;
        Vector2 viewport = _setupPopup.GetViewport().GetVisibleRect().Size;
        if (viewport.X <= 0 || viewport.Y <= 0) return;

        int width = Math.Min(620, Math.Max(480, (int)viewport.X - 64));
        int height = Math.Min(700, Math.Max(420, (int)viewport.Y - 64));
        _setupPopup.Size = new Vector2I(width, height);
        _setupPopup.Position = new Vector2I(
            Math.Max(0, ((int)viewport.X - width) / 2),
            Math.Max(0, ((int)viewport.Y - height) / 2));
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
        var available = new HashSet<BankCategory>(ChooserCategories(settings));
        bool firstGroup = true;

        foreach (var group in SetupGroups)
        {
            var categories = group.Categories.Where(available.Contains).ToList();
            if (categories.Count == 0) continue;

            if (!firstGroup)
                _setupChecks.AddChild(new HSeparator());
            firstGroup = false;

            var header = new Label { Text = group.Title.ToUpperInvariant() };
            header.AddThemeFontSizeOverride("font_size", 11);
            header.AddThemeColorOverride("font_color", _palette.Accent);
            _setupChecks.AddChild(header);

            var grid = new GridContainer
            {
                Columns = 2,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
            };
            grid.AddThemeConstantOverride("h_separation", 12);
            grid.AddThemeConstantOverride("v_separation", 2);
            _setupChecks.AddChild(grid);

            foreach (BankCategory category in categories)
            {
                var check = new CheckBox
                {
                    Text = BankOrganizer.Label(category, settings),
                    ButtonPressed = selected.Contains(category.ToString()),
                    CustomMinimumSize = new Vector2(0, 24),
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
                };
                check.AddThemeFontSizeOverride("font_size", 13);
                check.Toggled += _ => UpdateSetupCategories();
                _setupBoxes.Add((category, check));
                grid.AddChild(check);
            }
        }
    }

    void SetAllSetup(bool pressed)
    {
        foreach (var (_, box) in _setupBoxes)
            box.SetPressedNoSignal(pressed);
        UpdateSetupCategories();
    }

    static IEnumerable<BankCategory> ChooserCategories(Settings settings)
    {
        foreach (BankCategory category in AllCategories)
        {
            if (category == BankCategory.Inbox) continue;
            if (!settings.BankSplitGearByStyle &&
                (category == BankCategory.MeleeGear ||
                 category == BankCategory.RangedGear))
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
        int total = ChooserCategories(settings).Count();
        int count = ChooserCategories(settings).Count(category => selected.Contains(category.ToString()));
        _setupSummary.Text = count == 0
            ? "No tabs selected"
            : $"{count} of {total} tabs selected";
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
        _apply.Visible = true;
        _apply.Disabled = false;
        _undo.Disabled = !_organizer.HasUndo;
        _status.Text = "Preview only. Nothing has been moved yet.";
        FillSamples(_plan.Samples);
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
        RefreshPreview();
    }

    void Refresh(string? selectLabel = null)
    {
        SyncFromSettings();
        RefreshTabs(selectLabel);
        RefreshPreview();
    }

    int SelectedTabIndex()
    {
        if (_organizer.Bank == null || _organizer.Bank.InventoryTabs.Count == 0) return -1;
        return Math.Clamp(_selectedTab, 0, _organizer.Bank.InventoryTabs.Count - 1);
    }

    BankCategory? CategoryForTab(int tabIndex)
    {
        if (_organizer.Bank == null || tabIndex < 0 ||
            tabIndex >= _organizer.Bank.InventoryTabs.Count)
            return null;
        if (tabIndex == 0) return BankCategory.Inbox;

        string label = _organizer.Bank.InventoryTabs[tabIndex].Label;
        Settings settings = _settings();
        foreach (BankCategory category in AllCategories)
        {
            if (category == BankCategory.Inbox) continue;
            if (string.Equals(BankOrganizer.Label(category, settings), label,
                    StringComparison.OrdinalIgnoreCase))
                return category;
        }
        return null;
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
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 4);

            var button = new Button
            {
                Text = $"{tab.Label}  -  {tab.Stacks.Count} stacks",
                Alignment = HorizontalAlignment.Left,
                ClipText = true,
                CustomMinimumSize = new Vector2(0, 24),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
            };
            button.Pressed += () => SelectTab(index);
            row.AddChild(button);

            var sort = new Button
            {
                Text = "Sort this tab",
                ClipText = true,
                CustomMinimumSize = new Vector2(96, 24),
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd,
                TooltipText = "Move matching items into this tab and return the rest to Inbox.",
                Modulate = new Color(1, 1, 1, 0),
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            sort.AddThemeFontSizeOverride("font_size", 12);
            sort.Pressed += () => SortTab(index);
            row.AddChild(sort);

            void ShowSort()
            {
                sort.Modulate = new Color(1, 1, 1, 1);
                sort.MouseFilter = Control.MouseFilterEnum.Stop;
            }
            void HideSort()
            {
                sort.Modulate = new Color(1, 1, 1, 0);
                sort.MouseFilter = Control.MouseFilterEnum.Ignore;
            }
            row.MouseEntered += ShowSort;
            row.MouseExited += HideSort;
            button.MouseEntered += ShowSort;

            _tabList.AddChild(row);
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

    void RefreshPreview()
    {
        _recommendedPlan = false;
        _plan = null;
        ClearSamples();
        _apply.Visible = false;
        _apply.Disabled = true;
        _undo.Disabled = !_organizer.HasUndo;
        _createTab.Disabled = _organizer.Bank == null || _organizer.Conflict ||
                              (_settings().BankSetupCategories?.Count ?? 0) == 0;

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
        BankCategory? category = CategoryForTab(tabIndex);
        if (category == null)
        {
            _summary.Text = "";
            _status.Text = "This tab has no type yet. Use Quick setup or Sort to make a typed tab.";
            return;
        }

        _plan = _organizer.BuildPlanForTab(tabIndex, category.Value, out string error);

        if (_plan == null)
        {
            _summary.Text = "";
            _status.Text = error;
            return;
        }

        string target = _plan.RenameTo ?? BankOrganizer.Label(category.Value, settings);
        _summary.Text = string.Equals(_plan.RenameFrom, target, StringComparison.OrdinalIgnoreCase)
            ? ""
            : $"Turn \"{_plan.RenameFrom}\" into \"{target}\".";
        _summary.Text += $"{(_summary.Text.Length > 0 ? "\n" : "")}" +
                         $"{_plan.MovedIn} stack(s) move in, {_plan.MovedOut} move to Inbox, " +
                         $"{_plan.LockedSkipped} locked left in place.";

        _apply.Visible = false;
        _apply.Disabled = true;
        _undo.Disabled = !_organizer.HasUndo;
        _status.Text = "Preview only. Nothing has been moved yet.";
        FillSamples(_plan.Samples);
    }

    void FillSamples(IEnumerable<string> samples)
    {
        ClearSamples();
        var rows = samples.ToList();
        if (rows.Count == 0) return;

        _sampleScroll.Visible = true;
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
        _sampleScroll.Visible = false;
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
        BankCategory? category = CategoryForTab(tabIndex);
        if (category == null)
        {
            _status.Text = "This tab has no type yet. Use Quick setup or Sort to make a typed tab.";
            return;
        }

        BankPlan? plan = _organizer.BuildPlanForTab(tabIndex, category.Value, out string error);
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

    void AutoCreateSelectedTabs()
    {
        ReadSettings();
        BankPlan? plan = _organizer.BuildPlan(out string error);
        if (plan == null)
        {
            _status.Text = error;
            return;
        }

        if (_organizer.Apply(plan, out string message))
        {
            Refresh();
            _status.Text = message;
        }
        else
        {
            _status.Text = message;
        }
    }

    void OpenResetDialog()
    {
        _resetDialog.PopupCentered(new Vector2I(460, 200));
    }

    void ResetBank()
    {
        if (_organizer.ResetBank(out string message))
        {
            Refresh();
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
