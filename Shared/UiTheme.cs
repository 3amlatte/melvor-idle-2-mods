using System;
using System.IO;
using System.Text.Json.Nodes;
using Godot;

namespace ThreeAm.Ui;

internal sealed record UiPalette(string Id, Color Panel, Color Accent, Color Text, Color Muted);

/// <summary>
/// Reads Mod Viewer's saved palette so standalone windows match it. When Mod Viewer is
/// not installed, uses the same neutral Dark palette Mod Viewer ships with.
/// </summary>
internal static class UiTheme
{
    static readonly UiPalette Fallback = new(
        "Dark",
        Hex("#0B0D10"),
        Hex("#8B949E"),
        Hex("#E6EDF3"),
        Hex("#8B949E"));

    public static UiPalette Load(string modsFolder)
    {
        try
        {
            string path = Path.Combine(modsFolder, "ModViewer-settings.json");
            if (!File.Exists(path)) return Fallback;

            JsonNode? root = JsonNode.Parse(File.ReadAllText(path));
            if (root == null) return Fallback;

            string id = root["Theme"]?.GetValue<string>() ?? "Dark";
            Color panel = Parse(root["PanelColor"]?.GetValue<string>(), Fallback.Panel);
            Color accent = Parse(root["AccentColor"]?.GetValue<string>(), Fallback.Accent);
            Color text = Parse(root["TextColor"]?.GetValue<string>(), Fallback.Text);
            Color muted = Parse(root["MutedColor"]?.GetValue<string>(), Fallback.Muted);
            return new UiPalette(id, panel, accent, text, muted);
        }
        catch
        {
            return Fallback;
        }
    }

    public static Theme BuildControls(UiPalette palette)
    {
        bool dark = Luminance(palette.Panel) < 0.5f;
        Color control = dark ? palette.Panel.Lightened(0.10f) : palette.Panel.Darkened(0.07f);
        Color hover = dark ? control.Lightened(0.06f) : control.Darkened(0.05f);
        Color pressed = control.Lerp(palette.Accent, 0.30f);
        Color disabled = control;
        disabled.A = 0.55f;

        Color border = palette.Muted;
        border.A = 0.35f;
        Color hoverBorder = palette.Accent;
        hoverBorder.A = 0.65f;
        Color focusBorder = palette.Accent;
        Color pressedText = Contrast(pressed);

        StyleBoxFlat normal = Box(control, border);
        StyleBoxFlat hoverBox = Box(hover, hoverBorder);
        StyleBoxFlat pressedBox = Box(pressed, hoverBorder);
        StyleBoxFlat disabledBox = Box(disabled, border);
        StyleBoxFlat focusBox = Box(new Color(0, 0, 0, 0), focusBorder);

        var theme = new Theme();
        theme.SetColor("font_color", "Label", palette.Text);

        StyleControls(theme, "Button", normal, hoverBox, pressedBox, disabledBox, focusBox,
            palette, pressedText);
        StyleControls(theme, "CheckBox", normal, hoverBox, pressedBox, disabledBox, focusBox,
            palette, pressedText);
        StyleControls(theme, "OptionButton", normal, hoverBox, pressedBox, disabledBox, focusBox,
            palette, pressedText);

        theme.SetColor("font_color", "LineEdit", palette.Text);
        theme.SetColor("font_placeholder_color", "LineEdit", palette.Muted);
        theme.SetColor("caret_color", "LineEdit", palette.Accent);
        Color selection = palette.Accent;
        selection.A = 0.35f;
        theme.SetColor("selection_color", "LineEdit", selection);
        theme.SetStylebox("normal", "LineEdit", Box(control, border));
        theme.SetStylebox("focus", "LineEdit", Box(control, focusBorder));
        theme.SetStylebox("read_only", "LineEdit", Box(disabled, border));

        return theme;
    }

    public static StyleBoxFlat PanelBox(UiPalette palette)
    {
        Color border = palette.Accent;
        border.A = 0.55f;
        var box = new StyleBoxFlat
        {
            BgColor = palette.Panel,
            BorderColor = border
        };
        box.SetBorderWidthAll(1);
        box.SetCornerRadiusAll(8);
        box.SetContentMarginAll(16);
        return box;
    }

    public static Color Hex(string hex)
    {
        if (hex.StartsWith('#')) hex = hex[1..];
        if (hex.Length != 6 || !uint.TryParse(hex, System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture, out uint rgb))
        {
            return new Color(0.07f, 0.08f, 0.11f);
        }

        return new Color(
            ((rgb >> 16) & 0xFF) / 255f,
            ((rgb >> 8) & 0xFF) / 255f,
            (rgb & 0xFF) / 255f);
    }

    static void StyleControls(Theme theme, string type,
        StyleBox normal, StyleBox hover, StyleBox pressed, StyleBox disabled, StyleBox focus,
        UiPalette palette, Color pressedText)
    {
        theme.SetStylebox("normal", type, normal);
        theme.SetStylebox("hover", type, hover);
        theme.SetStylebox("pressed", type, pressed);
        theme.SetStylebox("hover_pressed", type, pressed);
        theme.SetStylebox("disabled", type, disabled);
        theme.SetStylebox("focus", type, focus);

        theme.SetColor("font_color", type, palette.Text);
        theme.SetColor("font_hover_color", type, palette.Text);
        theme.SetColor("font_pressed_color", type, pressedText);
        theme.SetColor("font_disabled_color", type, palette.Muted);
        theme.SetColor("font_focus_color", type, palette.Text);
        theme.SetColor("icon_normal_color", type, palette.Text);
        theme.SetColor("icon_hover_color", type, palette.Text);
        theme.SetColor("icon_pressed_color", type, pressedText);
        theme.SetColor("icon_disabled_color", type, palette.Muted);
    }

    static StyleBoxFlat Box(Color background, Color border)
    {
        var box = new StyleBoxFlat { BgColor = background, BorderColor = border };
        box.SetBorderWidthAll(1);
        box.SetCornerRadiusAll(5);
        box.SetContentMarginAll(6);
        return box;
    }

    static float Luminance(Color color) =>
        0.2126f * color.R + 0.7152f * color.G + 0.0722f * color.B;

    static Color Contrast(Color background) =>
        Luminance(background) < 0.55f ? new Color(1, 1, 1) : new Color(0, 0, 0);

    static Color Parse(string? hex, Color fallback) =>
        string.IsNullOrWhiteSpace(hex) ? fallback : Hex(hex);
}
