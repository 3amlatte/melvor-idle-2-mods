using System;
using System.Collections.Generic;
using System.Linq;
using GamesByMalcs.Melvor2.Components.Inventories;
using GamesByMalcs.Melvor2.Entities.Bank;
using Godot;
using MelvorModLoader;
using ThreeAm.Ui;

namespace MelvorAuto;

/// <summary>
/// Read-only list of every stack in the bank, across all tabs. Nothing is
/// moved, sold or duplicated; this is only a viewer.
/// </summary>
internal sealed class BankAllItemsWindow
{
    readonly CanvasLayer _layer;
    readonly Func<BankInventoryComponent?> _bank;
    readonly LineEdit _search;
    readonly GridContainer _grid;
    readonly Label _count;
    readonly UiPalette _palette;
    readonly StyleBox _cellStyle;
    readonly List<(IReadonlyItemStack Stack, string Tab)> _entries = new();

    public BankAllItemsWindow(ModContext ctx, string modsFolder, Func<BankInventoryComponent?> bank)
    {
        _bank = bank;
        _palette = UiTheme.Load(modsFolder);
        _cellStyle = UiTheme.PanelBox(_palette);

        _layer = new CanvasLayer { Layer = 113, Visible = false };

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
            CustomMinimumSize = new Vector2(920, 720),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        panel.Theme = UiTheme.BuildControls(_palette);
        panel.AddThemeStyleboxOverride("panel", UiTheme.PanelBox(_palette));
        center.AddChild(panel);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 8);
        panel.AddChild(column);

        var title = new Label { Text = "All Items" };
        title.AddThemeFontSizeOverride("font_size", 20);
        title.AddThemeColorOverride("font_color", _palette.Accent);
        column.AddChild(title);

        var hint = new Label
        {
            Text = "Read-only view of every stack in the bank, across all tabs. Nothing is moved."
        };
        hint.AddThemeFontSizeOverride("font_size", 11);
        hint.AddThemeColorOverride("font_color", _palette.Muted);
        column.AddChild(hint);

        var toolbar = new HBoxContainer();
        toolbar.AddThemeConstantOverride("separation", 8);
        column.AddChild(toolbar);

        _search = new LineEdit
        {
            PlaceholderText = "Search all items...",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        _search.TextChanged += _ => Render();
        toolbar.AddChild(_search);

        _count = new Label { Text = "" };
        _count.AddThemeFontSizeOverride("font_size", 11);
        _count.AddThemeColorOverride("font_color", _palette.Muted);
        toolbar.AddChild(_count);

        var refresh = new Button { Text = "Refresh" };
        refresh.Pressed += Reload;
        toolbar.AddChild(refresh);

        var close = new Button { Text = "Close" };
        close.Pressed += Hide;
        toolbar.AddChild(close);

        var scroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0, 600),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        column.AddChild(scroll);

        _grid = new GridContainer { Columns = 14, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _grid.AddThemeConstantOverride("h_separation", 4);
        _grid.AddThemeConstantOverride("v_separation", 4);
        scroll.AddChild(_grid);

        ctx.Tree.Root.AddChild(_layer);
    }

    public bool Visible => _layer.Visible;

    public void Toggle()
    {
        if (!_layer.Visible) Reload();
        _layer.Visible = !_layer.Visible;
    }

    public void Hide() => _layer.Visible = false;

    void Reload()
    {
        _entries.Clear();
        BankInventoryComponent? bank = _bank();
        if (bank != null)
        {
            foreach (BankTabInventory tab in bank.InventoryTabs)
            {
                foreach (IReadonlyItemStack stack in tab.Stacks)
                {
                    if (stack.Quantity <= 0 || stack.IsPlaceholder) continue;
                    _entries.Add((stack, tab.Label));
                }
            }
        }
        Render();
    }

    void Render()
    {
        foreach (Node child in _grid.GetChildren())
        {
            _grid.RemoveChild(child);
            child.QueueFree();
        }

        string filter = _search.Text.Trim();
        int shown = 0;

        foreach (var (stack, tab) in _entries)
        {
            string name = stack.Item.DisplayName.GetPluralText(1);
            if (filter.Length > 0 &&
                !name.Contains(filter, StringComparison.OrdinalIgnoreCase))
                continue;

            var cell = new PanelContainer
            {
                CustomMinimumSize = new Vector2(54, 62),
                TooltipText = $"{name}\n{tab}\nQuantity: {stack.Quantity:N0}"
            };
            cell.AddThemeStyleboxOverride("panel", _cellStyle);

            var box = new VBoxContainer();
            box.AddThemeConstantOverride("separation", 0);
            cell.AddChild(box);

            var icon = new TextureRect
            {
                Texture = stack.Item.Icon,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                CustomMinimumSize = new Vector2(48, 44),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
            };
            box.AddChild(icon);

            var quantity = new Label
            {
                Text = stack.Quantity.ToString("N0"),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            quantity.AddThemeFontSizeOverride("font_size", 9);
            quantity.AddThemeColorOverride("font_color", _palette.Text);
            box.AddChild(quantity);

            _grid.AddChild(cell);
            shown++;
        }

        _count.Text = filter.Length == 0
            ? $"{_entries.Count} stacks"
            : $"{shown} / {_entries.Count} stacks";
    }
}
