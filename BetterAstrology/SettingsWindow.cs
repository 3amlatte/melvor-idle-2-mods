using Godot;
using MelvorModLoader;
using ThreeAm.Ui;

namespace BetterAstrology;

/// <summary>Small settings window used when Mod Viewer is not installed.</summary>
internal sealed class SettingsWindow
{
    internal static readonly string[] Colours = { "Gold", "Blue", "Purple", "Green", "Red", "White", "Original" };

    readonly CanvasLayer _layer;
    readonly LineEdit _knowledge;
    readonly LineEdit _xp;
    readonly LineEdit _sighting;
    readonly CheckBox _gold;
    readonly CheckBox _customPet;
    readonly OptionButton _colour;
    readonly Label _status;
    readonly Func<Settings> _settings;
    readonly Action<Settings> _save;
    readonly Action<string> _log;

    public SettingsWindow(ModContext ctx, string modsFolder,
        Func<Settings> settings, Action<Settings> save, Action<string> log)
    {
        UiPalette palette = UiTheme.Load(modsFolder);
        _settings = settings;
        _save = save;
        _log = log;

        _layer = new CanvasLayer { Layer = 112, Visible = false };

        var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        margin.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 20);
        margin.AddThemeConstantOverride("margin_top", 20);
        margin.AddThemeConstantOverride("margin_right", 20);
        margin.AddThemeConstantOverride("margin_bottom", 20);
        _layer.AddChild(margin);

        var bottom = new VBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.End,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        margin.AddChild(bottom);

        var right = new HBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.End,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        bottom.AddChild(right);

        var panel = new PanelContainer { CustomMinimumSize = new Vector2(380, 0) };
        panel.Theme = UiTheme.BuildControls(palette);
        panel.AddThemeStyleboxOverride("panel", UiTheme.PanelBox(palette));
        right.AddChild(panel);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 8);
        panel.AddChild(column);

        var title = new Label { Text = "Better Astrology" };
        title.AddThemeFontSizeOverride("font_size", 18);
        title.AddThemeColorOverride("font_color", palette.Accent);
        column.AddChild(title);

        column.AddChild(new Label { Text = "Knowledge multiplier" });
        _knowledge = new LineEdit { Text = "1", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        column.AddChild(_knowledge);

        column.AddChild(new Label { Text = "Astrology XP multiplier" });
        _xp = new LineEdit { Text = "1", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        column.AddChild(_xp);

        column.AddChild(new Label { Text = "Sighting gain multiplier" });
        _sighting = new LineEdit { Text = "1", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        column.AddChild(_sighting);

        _gold = new CheckBox { Text = "Gold drops while studying", ButtonPressed = true };
        column.AddChild(_gold);

        _customPet = new CheckBox
        {
            Text = "Use custom pet icon",
            TooltipText = "Use the included owl art in the ETA row when Shooty's graphic is missing."
        };
        column.AddChild(_customPet);

        var colourRow = new HBoxContainer();
        colourRow.AddThemeConstantOverride("separation", 8);
        var colourLabel = new Label { Text = "Constellation colour" };
        colourLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        colourRow.AddChild(colourLabel);
        _colour = new OptionButton { CustomMinimumSize = new Vector2(150, 0) };
        foreach (string colour in Colours) _colour.AddItem(colour);
        colourRow.AddChild(_colour);
        column.AddChild(colourRow);

        var hint = new Label
        {
            Text = "1 = normal. 2 = double. Applies immediately, including offline progress.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        hint.AddThemeFontSizeOverride("font_size", 10);
        hint.AddThemeColorOverride("font_color", palette.Muted);
        column.AddChild(hint);

        _status = new Label { Text = "Changes are saved to settings.json." };
        _status.AddThemeFontSizeOverride("font_size", 10);
        _status.AddThemeColorOverride("font_color", palette.Muted);
        column.AddChild(_status);

        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        buttons.AddThemeConstantOverride("separation", 8);
        column.AddChild(buttons);

        var close = new Button { Text = "Close" };
        close.Pressed += Hide;
        buttons.AddChild(close);

        var saveButton = new Button { Text = "Save" };
        saveButton.Pressed += Save;
        buttons.AddChild(saveButton);

        ctx.Tree.Root.AddChild(_layer);
        Sync();
    }

    public bool Visible => _layer.Visible;

    public void Toggle()
    {
        if (!_layer.Visible) Sync();
        _layer.Visible = !_layer.Visible;
    }

    public void Hide() => _layer.Visible = false;

    public void Sync()
    {
        Settings settings = _settings();
        _knowledge.Text = settings.KnowledgeMultiplier.ToString("0.##");
        _xp.Text = settings.XpMultiplier.ToString("0.##");
        _sighting.Text = settings.SightingMultiplier.ToString("0.##");
        _gold.ButtonPressed = settings.GoldDrops;
        _customPet.ButtonPressed = settings.CustomPetIcon;

        int colourIndex = Array.FindIndex(Colours,
            colour => colour.Equals(settings.ConstellationColour, StringComparison.OrdinalIgnoreCase));
        _colour.Selected = colourIndex < 0 ? 0 : colourIndex;
        _status.Text = "Changes are saved to settings.json.";
    }

    void Save()
    {
        if (!double.TryParse(_knowledge.Text.Trim(), out double knowledge) ||
            !double.TryParse(_xp.Text.Trim(), out double xp) ||
            !double.TryParse(_sighting.Text.Trim(), out double sighting))
        {
            _status.Text = "Enter three numbers.";
            return;
        }

        Settings settings = _settings();
        settings.KnowledgeMultiplier = Math.Clamp(knowledge, 1.0, 10.0);
        settings.XpMultiplier = Math.Clamp(xp, 1.0, 10.0);
        settings.SightingMultiplier = Math.Clamp(sighting, 1.0, 10.0);
        settings.GoldDrops = _gold.ButtonPressed;
        settings.CustomPetIcon = _customPet.ButtonPressed;
        int colourIndex = Math.Clamp(_colour.Selected, 0, Colours.Length - 1);
        settings.ConstellationColour = Colours[colourIndex];
        _save(settings);
        Sync();
        _status.Text = "Saved.";
        _log($"Settings saved: knowledge x{settings.KnowledgeMultiplier:0.##}, XP x{settings.XpMultiplier:0.##}, sighting x{settings.SightingMultiplier:0.##}.");
    }
}

