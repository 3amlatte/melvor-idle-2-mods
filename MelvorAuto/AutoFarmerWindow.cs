using System;
using System.IO;
using Godot;
using MelvorModLoader;
using ThreeAm.Ui;

namespace MelvorAuto;

/// <summary>
/// F3 window used when Mod Viewer is not installed. It shows the same settings page as
/// Mod Viewer's Melvor Auto page (both render MelvorAutoSettingsPage), inside a scrollable
/// panel with the same palette and controls.
/// </summary>
internal sealed class AutoFarmerWindow
{
    readonly CanvasLayer _layer;
    readonly VBoxContainer _content;
    readonly Label _status;
    readonly string _folder;
    readonly string _settingsPath;
    readonly UiPalette _palette;
    readonly Action<string> _log;

    public AutoFarmerWindow(ModContext ctx, string modsFolder, Action<string> log)
    {
        _folder = ctx.Directory;
        _settingsPath = Path.Combine(_folder, "settings.json");
        _log = log;
        _palette = UiTheme.Load(modsFolder);

        _layer = new CanvasLayer { Layer = 111, Visible = false };
        _layer.AddChild(new ColorRect
        {
            Color = new Color(0, 0, 0, 0.45f),
            MouseFilter = Control.MouseFilterEnum.Stop
        });
        var dim = _layer.GetChild<ColorRect>(0);
        dim.SetAnchorsPreset(Control.LayoutPreset.FullRect);

        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _layer.AddChild(center);

        var panel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(760, 660),
            Theme = UiTheme.BuildControls(_palette)
        };
        panel.AddThemeStyleboxOverride("panel", UiTheme.PanelBox(_palette));
        center.AddChild(panel);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 8);
        panel.AddChild(column);

        var titleRow = new HBoxContainer();
        titleRow.AddThemeConstantOverride("separation", 8);
        column.AddChild(titleRow);

        var title = new Label { Text = "Melvor Auto", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        title.AddThemeFontSizeOverride("font_size", 20);
        title.AddThemeColorOverride("font_color", _palette.Accent);
        titleRow.AddChild(title);

        var close = new Button { Text = "Close" };
        close.Pressed += Hide;
        titleRow.AddChild(close);

        var scroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0, 538),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        column.AddChild(scroll);

        _content = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        _content.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(_content);

        _status = new Label { Text = "" };
        _status.AddThemeFontSizeOverride("font_size", 11);
        _status.AddThemeColorOverride("font_color", _palette.Muted);
        _status.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        column.AddChild(_status);

        ctx.Tree.Root.AddChild(_layer);
    }

    public bool Visible => _layer.Visible;

    public void Toggle()
    {
        if (!_layer.Visible) Rebuild();
        _layer.Visible = !_layer.Visible;
    }

    public void Hide() => _layer.Visible = false;

    void Rebuild()
    {
        foreach (Node child in _content.GetChildren())
        {
            _content.RemoveChild(child);
            child.QueueFree();
        }

        _status.Text = "Changes are saved to settings.json.";
        try
        {
            MelvorAutoSettingsPage.Build(_content, _folder, _settingsPath, _palette, _log,
                message => _status.Text = message);
        }
        catch (Exception e)
        {
            _log($"Could not build the Melvor Auto settings page: {e.GetType().Name}: {e.Message}");
            _status.Text = "Could not build the settings page. See MelvorModLoader.log.";
        }
    }
}
