using System;
using System.Collections.Generic;
using Godot;
using MelvorModLoader;

namespace MelvorAuto;

/// <summary>
/// F8 window for the bank organizer: settings, preview, apply and undo.
/// </summary>
internal sealed class BankOrganizerWindow
{
    static readonly (string Key, string Label, string Hint)[] Options =
    {
        ("BankOrganizerEnabled", "Enable bank organizer",
            "Allow the bank organizer to build tabs and move stacks."),
        ("BankAutoRoute", "Auto-route new items",
            "Move new items from Inbox to their tab automatically."),
        ("BankSplitGearByStyle", "Split combat gear by style",
            "Create separate Melee, Ranged and Magic Gear tabs."),
        ("BankSortOwnTabs", "Sort items in my own tabs",
            "Move items that belong in a managed tab out of your own tabs."),
        ("BankMoveLockedItems", "Move locked stacks",
            "Let the organizer move stacks you have locked. Off keeps them where they are."),
        ("BankKeepOpenablesInInbox", "Keep openables in Inbox",
            "Leave chests and nests in Inbox so Auto Opener can process them.")
    };

    static readonly Color Accent = new(0.929f, 0.749f, 0.349f);
    static readonly Color Panel = new(0.071f, 0.078f, 0.110f);
    static readonly Color Muted = new(0.690f, 0.690f, 0.690f);

    readonly CanvasLayer _layer;
    readonly Label _status;
    readonly Label _summary;
    readonly VBoxContainer _tabList;
    readonly Button _apply;
    readonly Button _undo;
    readonly List<(string Key, CheckBox Box)> _boxes = new();
    readonly Func<Settings> _settings;
    readonly Action<Settings> _save;
    readonly BankOrganizer _organizer;

    BankPlan? _plan;

    public BankOrganizerWindow(
        ModContext ctx,
        Func<Settings> settings,
        Action<Settings> save,
        BankOrganizer organizer)
    {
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
            CustomMinimumSize = new Vector2(760, 600),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        var panelStyle = new StyleBoxFlat { BgColor = Panel, BorderColor = Accent };
        panelStyle.SetBorderWidthAll(1);
        panelStyle.SetCornerRadiusAll(6);
        panelStyle.SetContentMarginAll(16);
        panel.AddThemeStyleboxOverride("panel", panelStyle);
        center.AddChild(panel);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 8);
        panel.AddChild(column);

        var title = new Label { Text = "Melvor Auto" };
        title.AddThemeFontSizeOverride("font_size", 20);
        title.AddThemeColorOverride("font_color", Accent);
        column.AddChild(title);

        var subtitle = new Label { Text = "Bank Organizer" };
        subtitle.AddThemeFontSizeOverride("font_size", 14);
        column.AddChild(subtitle);

        var hint = new Label
        {
            Text = "Preview the plan first. Apply only moves stacks; it never sells or deletes anything. " +
                   "Undo is available until the game restarts.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        hint.AddThemeFontSizeOverride("font_size", 10);
        hint.AddThemeColorOverride("font_color", Muted);
        column.AddChild(hint);

        foreach (var (key, label, tooltip) in Options)
        {
            var check = new CheckBox { Text = label, TooltipText = tooltip };
            _boxes.Add((key, check));
            column.AddChild(check);
        }

        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 8);
        column.AddChild(buttons);

        var saveButton = new Button { Text = "Save settings" };
        saveButton.Pressed += Save;
        buttons.AddChild(saveButton);

        var preview = new Button { Text = "Preview" };
        preview.Pressed += BuildPreview;
        buttons.AddChild(preview);

        _apply = new Button { Text = "Apply" };
        _apply.Pressed += Apply;
        buttons.AddChild(_apply);

        _undo = new Button { Text = "Undo" };
        _undo.Pressed += Undo;
        buttons.AddChild(_undo);

        var close = new Button { Text = "Close" };
        close.Pressed += Hide;
        buttons.AddChild(close);

        _status = new Label
        {
            Text = "Load a character first.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _status.AddThemeFontSizeOverride("font_size", 11);
        _status.AddThemeColorOverride("font_color", Muted);
        column.AddChild(_status);

        _summary = new Label { Text = "" };
        _summary.AddThemeFontSizeOverride("font_size", 12);
        _summary.AddThemeColorOverride("font_color", Accent);
        column.AddChild(_summary);

        var scroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0, 300),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        column.AddChild(scroll);

        _tabList = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _tabList.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(_tabList);

        ctx.Tree.Root.AddChild(_layer);
        SyncFromSettings();
    }

    public bool Visible => _layer.Visible;

    public void Toggle()
    {
        if (!_layer.Visible) Refresh();
        _layer.Visible = !_layer.Visible;
    }

    public void Hide() => _layer.Visible = false;

    void Refresh()
    {
        SyncFromSettings();

        if (_organizer.Conflict)
        {
            _status.Text = "Easy Bank Setup or Bank Organizer is installed. Disable one before using this.";
            _summary.Text = "";
            _apply.Disabled = true;
            _undo.Disabled = !_organizer.HasUndo;
            ClearTabs();
            return;
        }

        if (_organizer.Bank == null)
        {
            _status.Text = "Load a character first.";
            _summary.Text = "";
            _apply.Disabled = true;
            _undo.Disabled = !_organizer.HasUndo;
            ClearTabs();
            return;
        }

        if (!_settings().BankOrganizerEnabled)
        {
            _status.Text = "Enable Bank Organizer, then preview the plan.";
            _summary.Text = "";
            _apply.Disabled = true;
            _undo.Disabled = !_organizer.HasUndo;
            ClearTabs();
            return;
        }

        BuildPreview();
    }

    void BuildPreview()
    {
        ReadChecksIntoSettings();
        _plan = _organizer.BuildPlan(out string error);
        ClearTabs();

        if (_plan == null)
        {
            _status.Text = error;
            _summary.Text = "";
            _apply.Disabled = true;
            _undo.Disabled = !_organizer.HasUndo;
            return;
        }

        _status.Text = "Preview only. Nothing has been moved yet.";
        _summary.Text = $"{_plan.Moves} moves  •  {_plan.NewTabs} new tabs  •  " +
                         $"{_plan.LockedSkipped} locked left in place";
        _apply.Disabled = false;
        _undo.Disabled = !_organizer.HasUndo;

        foreach (BankPlanTab tab in _plan.Tabs)
        {
            var row = new HBoxContainer();
            var name = new Label { Text = tab.Label + (tab.IsNew ? "  (new)" : "") };
            name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            name.AddThemeColorOverride("font_color", tab.IsNew ? Accent : new Color(0.86f, 0.86f, 0.86f));
            row.AddChild(name);

            var count = new Label { Text = $"{tab.Count} stacks" };
            count.AddThemeColorOverride("font_color", Muted);
            row.AddChild(count);
            _tabList.AddChild(row);
        }

        if (_plan.Samples.Count > 0)
        {
            _tabList.AddChild(new HSeparator());
            var sampleTitle = new Label { Text = "Example moves" };
            sampleTitle.AddThemeColorOverride("font_color", Muted);
            _tabList.AddChild(sampleTitle);

            foreach (string sample in _plan.Samples)
            {
                var label = new Label { Text = sample, AutowrapMode = TextServer.AutowrapMode.WordSmart };
                label.AddThemeFontSizeOverride("font_size", 10);
                label.AddThemeColorOverride("font_color", Muted);
                _tabList.AddChild(label);
            }
        }
    }

    void Apply()
    {
        ReadChecksIntoSettings();
        _plan = _organizer.BuildPlan(out string error);
        if (_plan == null)
        {
            _status.Text = error;
            return;
        }

        if (_organizer.Apply(_plan, out string message))
        {
            _status.Text = message;
            _plan = null;
            BuildPreview();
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
        BuildPreview();
    }

    void ReadChecksIntoSettings()
    {
        Settings settings = _settings();
        foreach (var (key, box) in _boxes)
            Apply(settings, key, box.ButtonPressed);
    }

    void Save()
    {
        ReadChecksIntoSettings();
        Settings settings = _settings();
        _save(settings);
        _status.Text = "Bank Organizer settings saved.";
        BuildPreview();
    }

    void SyncFromSettings()
    {
        Settings settings = _settings();
        foreach (var (key, box) in _boxes)
            box.ButtonPressed = Read(settings, key);
    }

    void ClearTabs()
    {
        foreach (Node child in _tabList.GetChildren())
        {
            _tabList.RemoveChild(child);
            child.QueueFree();
        }
    }

    static bool Read(Settings settings, string key) => key switch
    {
        "BankOrganizerEnabled" => settings.BankOrganizerEnabled,
        "BankAutoRoute" => settings.BankAutoRoute,
        "BankSplitGearByStyle" => settings.BankSplitGearByStyle,
        "BankSortOwnTabs" => settings.BankSortOwnTabs,
        "BankMoveLockedItems" => settings.BankMoveLockedItems,
        "BankKeepOpenablesInInbox" => settings.BankKeepOpenablesInInbox,
        _ => false
    };

    static void Apply(Settings settings, string key, bool value)
    {
        switch (key)
        {
            case "BankOrganizerEnabled": settings.BankOrganizerEnabled = value; break;
            case "BankAutoRoute": settings.BankAutoRoute = value; break;
            case "BankSplitGearByStyle": settings.BankSplitGearByStyle = value; break;
            case "BankSortOwnTabs": settings.BankSortOwnTabs = value; break;
            case "BankMoveLockedItems": settings.BankMoveLockedItems = value; break;
            case "BankKeepOpenablesInInbox": settings.BankKeepOpenablesInInbox = value; break;
        }
    }
}
