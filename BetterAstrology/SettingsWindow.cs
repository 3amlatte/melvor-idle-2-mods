using Godot;
using MelvorModLoader;
using ThreeAm.Ui;

namespace BetterAstrology;

/// <summary>Small settings window used when Mod Viewer is not installed.</summary>
internal sealed class SettingsWindow
{
    internal static readonly string[] Colours = { "Gold", "Blue", "Purple", "Green", "Red", "White", "Original" };

    static readonly UiPalette ConstellationPalette = new(
        "ConstellationPurple",
        UiTheme.Hex("#160F2A"),
        UiTheme.Hex("#D8B65A"),
        UiTheme.Hex("#F3EAD2"),
        UiTheme.Hex("#A99BC4"));

    readonly CanvasLayer _layer;
    readonly Control _content;
    readonly OptionButton _knowledge;
    readonly OptionButton _xp;
    readonly OptionButton _sighting;
    readonly Label _knowledgePreview;
    readonly Label _xpPreview;
    readonly Label _sightingPreview;
    readonly List<double> _knowledgeValues;
    readonly List<double> _xpValues;
    readonly List<double> _sightingValues;
    readonly CheckBox _gold;
    readonly CheckBox _shootyBonus;
    readonly CheckBox _customPet;
    readonly HBoxContainer _petArtRow;
    readonly OptionButton _petArt;
    readonly OptionButton _colour;
    readonly Label _status;
    readonly Func<Settings> _settings;
    readonly Action<Settings> _save;
    readonly Action<string> _log;

    public SettingsWindow(ModContext ctx, string modsFolder,
        Func<Settings> settings, Action<Settings> save, Action<string> log)
    {
        UiPalette palette = ConstellationPalette;
        _settings = settings;
        _save = save;
        _log = log;

        _layer = new CanvasLayer { Layer = 112 };

        var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        margin.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 12);
        margin.AddThemeConstantOverride("margin_top", 170);
        margin.AddThemeConstantOverride("margin_right", 12);
        margin.AddThemeConstantOverride("margin_bottom", 8);
        _content = margin;
        _content.Visible = false;
        _layer.AddChild(margin);

        var top = new VBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Begin,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        margin.AddChild(top);

        var right = new HBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.End,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        top.AddChild(right);

        var panel = new PanelContainer { CustomMinimumSize = new Vector2(360, 0) };
        panel.Theme = UiTheme.BuildControls(palette);
        panel.AddThemeStyleboxOverride("panel", LoadConstellationPanel() ?? UiTheme.PanelBox(palette));
        right.AddChild(panel);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 5);
        panel.AddChild(column);

        var title = new Label { Text = "Better Astrology" };
        title.AddThemeFontSizeOverride("font_size", 16);
        title.AddThemeColorOverride("font_color", palette.Accent);
        column.AddChild(title);

        (_knowledge, _knowledgePreview, _knowledgeValues) =
            AddMultiplierRow(column, "Knowledge", 1.0, palette.Muted);
        (_xp, _xpPreview, _xpValues) =
            AddMultiplierRow(column, "Astrology XP", 1.0, palette.Muted);
        (_sighting, _sightingPreview, _sightingValues) =
            AddMultiplierRow(column, "Sighting gain", 1.0, palette.Muted);
        StyleDropDown(_knowledge, palette);
        StyleDropDown(_xp, palette);
        StyleDropDown(_sighting, palette);

        _gold = new CheckBox { Text = "Gold drops while studying", ButtonPressed = true };

        _customPet = new CheckBox
        {
            Text = "Custom pet",
            TooltipText = "Use the included owl art instead of the game's Shooty icon."
        };

        _petArtRow = new HBoxContainer { Visible = false };
        _petArtRow.AddThemeConstantOverride("separation", 8);
        var petArtLabel = new Label { Text = "Art", CustomMinimumSize = new Vector2(105, 0) };
        _petArtRow.AddChild(petArtLabel);
        _petArt = new OptionButton
        {
            CustomMinimumSize = new Vector2(0, 24),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        _petArt.AddItem("Flat");
        _petArt.AddItem("Storybook");
        _petArtRow.AddChild(_petArt);
        StyleDropDown(_petArt, palette);
        _customPet.Toggled += pressed => _petArtRow.Visible = pressed;

        _shootyBonus = new CheckBox
        {
            Text = "Shooty bonus: +20% knowledge/speed"
        };

        var colourRow = new HBoxContainer();
        colourRow.AddThemeConstantOverride("separation", 8);
        var colourLabel = new Label { Text = "Colour", CustomMinimumSize = new Vector2(105, 0) };
        colourRow.AddChild(colourLabel);
        _colour = new OptionButton
        {
            CustomMinimumSize = new Vector2(0, 24),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        foreach (string colour in Colours) _colour.AddItem(colour);
        colourRow.AddChild(_colour);
        StyleDropDown(_colour, palette);
        column.AddChild(colourRow);

        column.AddChild(new HSeparator());
        column.AddChild(_customPet);
        column.AddChild(_petArtRow);
        column.AddChild(_gold);
        column.AddChild(_shootyBonus);

        var hint = new Label
        {
            Text = "Applies immediately, including offline progress.",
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

    static readonly double[] Multipliers =
    {
        1.0, 1.5, 2.0, 2.5, 3.0, 3.5, 4.0, 4.5, 5.0, 6.0, 7.0, 8.0, 9.0, 10.0
    };

    static (OptionButton Picker, Label Preview, List<double> Values) AddMultiplierRow(
        VBoxContainer column, string labelText, double current, Color muted)
    {
        var values = new List<double>(Multipliers);
        if (!values.Any(value => Math.Abs(value - current) < 0.0001))
            values.Add(current);
        values.Sort();

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);

        var label = new Label { Text = labelText, CustomMinimumSize = new Vector2(95, 0) };
        row.AddChild(label);

        var picker = new OptionButton
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 24)
        };
        int selected = 0;
        for (int i = 0; i < values.Count; i++)
        {
            picker.AddItem($"{values[i]:0.#}x");
            if (Math.Abs(values[i] - current) < 0.0001) selected = i;
        }
        picker.Selected = selected;
        row.AddChild(picker);

        var preview = new Label
        {
            Text = $"{current:0.##}x ({current * 100:0}%)",
            CustomMinimumSize = new Vector2(78, 0),
            HorizontalAlignment = HorizontalAlignment.Right
        };
        preview.AddThemeFontSizeOverride("font_size", 10);
        preview.AddThemeColorOverride("font_color", muted);
        row.AddChild(preview);

        picker.ItemSelected += _ => UpdateMultiplierPreview(picker, preview, values);
        column.AddChild(row);
        return (picker, preview, values);
    }

    static void UpdateMultiplierPreview(OptionButton picker, Label preview, List<double> values)
    {
        if (picker.Selected < 0 || picker.Selected >= values.Count) return;
        double value = values[picker.Selected];
        preview.Text = value <= 1.0001 ? "1x (normal)" : $"{value:0.##}x";
    }

    static void StyleDropDown(OptionButton option, UiPalette palette)
    {
        Color control = palette.Panel.Lightened(0.10f);
        Color hover = control.Lightened(0.06f);
        Color pressed = control.Lerp(palette.Accent, 0.30f);
        Color border = palette.Muted;
        border.A = 0.35f;
        Color goldBorder = palette.Accent;
        goldBorder.A = 0.70f;

        option.AddThemeStyleboxOverride("normal", FieldBox(control, border));
        option.AddThemeStyleboxOverride("hover", FieldBox(hover, goldBorder));
        option.AddThemeStyleboxOverride("pressed", FieldBox(pressed, goldBorder));
        option.AddThemeStyleboxOverride("focus", FieldBox(new Color(0, 0, 0, 0), palette.Accent));
        option.AddThemeColorOverride("font_color", palette.Text);
        option.AddThemeColorOverride("font_hover_color", palette.Text);
        option.AddThemeColorOverride("font_pressed_color", palette.Text);
        option.AddThemeColorOverride("font_focus_color", palette.Text);

        PopupMenu popup = option.GetPopup();
        var popupPanel = new StyleBoxFlat
        {
            BgColor = palette.Panel,
            BorderColor = palette.Accent
        };
        popupPanel.SetBorderWidthAll(1);
        popupPanel.SetCornerRadiusAll(6);
        popupPanel.SetContentMarginAll(4);
        popup.AddThemeStyleboxOverride("panel", popupPanel);
        popup.AddThemeStyleboxOverride("hover",
            FieldBox(palette.Accent.Darkened(0.35f), palette.Accent));
        popup.AddThemeColorOverride("font_color", palette.Text);
        popup.AddThemeColorOverride("font_hover_color", palette.Text);
        popup.AddThemeColorOverride("font_disabled_color", palette.Muted);
        popup.AddThemeConstantOverride("v_separation", 2);
    }

    static StyleBoxFlat FieldBox(Color background, Color border)
    {
        var box = new StyleBoxFlat { BgColor = background, BorderColor = border };
        box.SetBorderWidthAll(1);
        box.SetCornerRadiusAll(5);
        box.SetContentMarginAll(6);
        return box;
    }

    public bool Visible => _content.Visible;

    public string LayerDebug =>
        $"parent={_layer.GetParent()?.Name} offset={_layer.Offset} transform={_layer.Transform}";

    public void AddOverlay(Node overlay) => _layer.AddChild(overlay);

    static StyleBox? LoadConstellationPanel()
    {
        try
        {
            Texture2D? texture = GD.Load<Texture2D>(
                "res://Assets/UI/Textures/Astrology/TEX_Astrology_Constellation_Unlocked.png");
            if (texture == null) return null;

            var box = new StyleBoxTexture { Texture = texture };
            box.ModulateColor = new Color(0.82f, 0.62f, 1.0f);
            box.SetTextureMarginAll(16);
            box.SetContentMarginAll(18);
            return box;
        }
        catch
        {
            return null;
        }
    }

    public void Toggle()
    {
        if (!_content.Visible) Sync();
        _content.Visible = !_content.Visible;
    }

    public void ToggleUnder(Rect2 anchor, Vector2 viewport)
    {
        if (_content.Visible)
        {
            _content.Visible = false;
            return;
        }

        int top = Math.Max(0, Math.Min((int)Math.Ceiling(anchor.End.Y) + 6,
            (int)viewport.Y - 380));
        int right = Math.Max(12, (int)Math.Ceiling(viewport.X - anchor.End.X));
        _content.AddThemeConstantOverride("margin_top", top);
        _content.AddThemeConstantOverride("margin_right", right);
        Sync();
        _content.Visible = true;
    }

    public void Hide() => _content.Visible = false;

    static void SelectValue(OptionButton picker, List<double> values, double value)
    {
        int index = values.FindIndex(candidate => Math.Abs(candidate - value) < 0.0001);
        picker.Selected = index >= 0 ? index : 0;
    }

    static int PetArtIndex(string art) => art.Equals("Storybook", StringComparison.OrdinalIgnoreCase) ? 1 : 0;

    static string PetArtValue(int index) => index == 1 ? "Storybook" : "Flat";

    public void Sync()
    {
        Settings settings = _settings();
        SelectValue(_knowledge, _knowledgeValues, settings.KnowledgeMultiplier);
        SelectValue(_xp, _xpValues, settings.XpMultiplier);
        SelectValue(_sighting, _sightingValues, settings.SightingMultiplier);
        UpdateMultiplierPreview(_knowledge, _knowledgePreview, _knowledgeValues);
        UpdateMultiplierPreview(_xp, _xpPreview, _xpValues);
        UpdateMultiplierPreview(_sighting, _sightingPreview, _sightingValues);
        _gold.ButtonPressed = settings.GoldDrops;
        _customPet.ButtonPressed = settings.UseCustomPet;
        _petArt.Selected = PetArtIndex(settings.EffectivePetArt);
        _petArtRow.Visible = settings.UseCustomPet;
        _shootyBonus.ButtonPressed = settings.ShootyBonus;

        int colourIndex = Array.FindIndex(Colours,
            colour => colour.Equals(settings.ConstellationColour, StringComparison.OrdinalIgnoreCase));
        _colour.Selected = colourIndex < 0 ? 0 : colourIndex;
        _status.Text = "Changes are saved to settings.json.";
    }

    void Save()
    {
        double knowledge = _knowledgeValues[Math.Clamp(_knowledge.Selected, 0, _knowledgeValues.Count - 1)];
        double xp = _xpValues[Math.Clamp(_xp.Selected, 0, _xpValues.Count - 1)];
        double sighting = _sightingValues[Math.Clamp(_sighting.Selected, 0, _sightingValues.Count - 1)];

        Settings settings = _settings();
        settings.KnowledgeMultiplier = Math.Clamp(knowledge, 1.0, 10.0);
        settings.XpMultiplier = Math.Clamp(xp, 1.0, 10.0);
        settings.SightingMultiplier = Math.Clamp(sighting, 1.0, 10.0);
        settings.GoldDrops = _gold.ButtonPressed;
        if (_customPet.ButtonPressed)
        {
            settings.PetArt = PetArtValue(_petArt.Selected);
            settings.CustomPetIcon = true;
        }
        else
        {
            settings.PetArt = "Game";
            settings.CustomPetIcon = false;
        }
        settings.ShootyBonus = _shootyBonus.ButtonPressed;
        int colourIndex = Math.Clamp(_colour.Selected, 0, Colours.Length - 1);
        settings.ConstellationColour = Colours[colourIndex];
        _save(settings);
        Sync();
        _status.Text = "Saved.";
        _log($"Settings saved: knowledge x{settings.KnowledgeMultiplier:0.##}, XP x{settings.XpMultiplier:0.##}, sighting x{settings.SightingMultiplier:0.##}.");
    }
}

