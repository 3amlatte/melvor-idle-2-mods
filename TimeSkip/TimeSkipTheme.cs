using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Godot;

namespace TimeSkip;

/// <summary>
/// Mirrors Mod Viewer's palette when it is installed, and keeps its own theme selection in
/// TimeSkip/settings.json when Mod Viewer is not available.
/// </summary>
internal static class TimeSkipTheme
{
    internal sealed record Palette(
        string Id, string Name, Color Panel, Color Accent, Color Text, Color Muted);

    public static readonly IReadOnlyList<Palette> All = new[]
    {
        new Palette("AI", "AI", Hex("#12141C"), Hex("#EDBF59"), Hex("#FFFFFF"), Hex("#B0B0B0")),
        new Palette("Dark", "Dark", Hex("#0B0D10"), Hex("#8B949E"), Hex("#E6EDF3"), Hex("#8B949E")),
        new Palette("Light", "Light", Hex("#F4F1EA"), Hex("#8A5A00"), Hex("#211F1B"), Hex("#6B665C")),
        new Palette("Midnight", "Midnight", Hex("#0A1020"), Hex("#7AA2FF"), Hex("#DCE6FF"), Hex("#8A9BC4")),
        new Palette("Forest", "Forest", Hex("#0F1A14"), Hex("#7BD88F"), Hex("#E3F0E6"), Hex("#93A89B")),
        new Palette("Sakura", "Sakura", Hex("#20141C"), Hex("#F3A6C8"), Hex("#F7E9F0"), Hex("#B99AA9")),
        new Palette("Contrast", "Contrast", Hex("#000000"), Hex("#FFD400"), Hex("#FFFFFF"), Hex("#C8C8C8"))
    };

    public static Color Accent { get; private set; } = Hex("#8B949E");
    public static Color Panel { get; private set; } = Hex("#0B0D10");
    public static Color Text { get; private set; } = Hex("#E6EDF3");
    public static Color Muted { get; private set; } = Hex("#8B949E");
    public static bool UsesOwnPicker => !_modViewer;
    public static string CurrentId => _currentId;

    static string _modViewerPath = "";
    static string _legacyPath = "";
    static string _ownPath = "";
    static bool _modViewer;
    static string _currentId = "Dark";
    static DateTime _stamp = DateTime.MinValue;

    static readonly JsonSerializerOptions s_json = new() { WriteIndented = true };

    public static void Initialize(string modsFolder, string modFolder)
    {
        _modViewer = File.Exists(Path.Combine(modsFolder, "ModViewer", "ModViewer.dll"));
        _modViewerPath = Path.Combine(modsFolder, "ModViewer-settings.json");
        _legacyPath = Path.Combine(modsFolder, "ModViewer", "settings.json");
        _ownPath = Path.Combine(modFolder, "settings.json");
        RefreshIfChanged();
    }

    public static bool RefreshIfChanged()
    {
        string source = SourcePath();
        DateTime stamp = DateTime.MinValue;
        try
        {
            if (source.Length > 0) stamp = File.GetLastWriteTimeUtc(source);
        }
        catch { stamp = DateTime.MinValue; }

        if (stamp == _stamp) return false;

        string themeId = _currentId;
        Color accent = Accent;
        Color panel = Panel;
        Color text = Text;
        Color muted = Muted;
        bool hasColours = false;

        if (stamp != DateTime.MinValue)
        {
            try
            {
                JsonNode? root = JsonNode.Parse(File.ReadAllText(source));
                if (root?["Theme"] is JsonValue value && value.TryGetValue(out string? id))
                    themeId = id;
                if (root?["AccentColor"] != null)
                {
                    accent = Read(root, "AccentColor", accent);
                    panel = Read(root, "PanelColor", panel);
                    text = Read(root, "TextColor", text);
                    muted = Read(root, "MutedColor", muted);
                    hasColours = true;
                }
            }
            catch
            {
                return false;
            }
        }

        Palette palette = Find(themeId) ?? All.FirstOrDefault(p => p.Id == "Dark") ?? All[0];
        if (!hasColours)
        {
            accent = palette.Accent;
            panel = palette.Panel;
            text = palette.Text;
            muted = palette.Muted;
        }

        _stamp = stamp;
        _currentId = palette.Id;
        if (accent == Accent && panel == Panel && text == Text && muted == Muted)
            return false;

        Accent = accent;
        Panel = panel;
        Text = text;
        Muted = muted;
        return true;
    }

    public static void SelectTheme(string id)
    {
        Palette palette = Find(id) ?? All[0];
        _currentId = palette.Id;
        Accent = palette.Accent;
        Panel = palette.Panel;
        Text = palette.Text;
        Muted = palette.Muted;
        SaveOwn();
    }

    static void SaveOwn()
    {
        if (_modViewer || _ownPath.Length == 0) return;
        try
        {
            var root = new JsonObject
            {
                ["Theme"] = _currentId,
                ["AccentColor"] = ToHex(Accent),
                ["PanelColor"] = ToHex(Panel),
                ["TextColor"] = ToHex(Text),
                ["MutedColor"] = ToHex(Muted)
            };
            File.WriteAllText(_ownPath, root.ToJsonString(s_json));
        }
        catch { /* the mod folder may be read-only; keep the live palette */ }
    }

    public static Theme BuildControlTheme()
    {
        Palette palette = Find(_currentId) ?? All[0];
        bool dark = Luminance(palette.Panel) < 0.5f;
        bool neutralGrey = string.Equals(palette.Id, "Dark", StringComparison.OrdinalIgnoreCase);

        Color control = neutralGrey
            ? Hex("#2A2E35")
            : dark ? palette.Panel.Lightened(0.10f) : palette.Panel.Darkened(0.07f);
        Color hover = neutralGrey
            ? Hex("#3A3F48")
            : dark ? control.Lightened(0.06f) : control.Darkened(0.05f);
        Color pressed = neutralGrey
            ? Hex("#4A505B")
            : control.Lerp(palette.Accent, 0.30f);
        Color disabled = control;
        disabled.A = 0.55f;
        Color border = neutralGrey ? Hex("#434850") : palette.Muted;
        if (!neutralGrey) border.A = 0.35f;
        Color hoverBorder = neutralGrey ? Hex("#6A707A") : palette.Accent;
        if (!neutralGrey) hoverBorder.A = 0.65f;
        Color focusBorder = neutralGrey ? Hex("#8A909A") : palette.Accent;
        Color pressedText = Contrast(pressed);

        var theme = new Theme();
        theme.SetColor("font_color", "Label", palette.Text);
        StyleControls(theme, "Button", Box(control, border), Box(hover, hoverBorder),
            Box(pressed, hoverBorder), Box(disabled, border), Box(new Color(0, 0, 0, 0), focusBorder),
            palette, pressedText);
        StyleControls(theme, "CheckBox", Box(control, border), Box(hover, hoverBorder),
            Box(pressed, hoverBorder), Box(disabled, border), Box(new Color(0, 0, 0, 0), focusBorder),
            palette, pressedText);
        StyleControls(theme, "OptionButton", Box(control, border), Box(hover, hoverBorder),
            Box(pressed, hoverBorder), Box(disabled, border), Box(new Color(0, 0, 0, 0), focusBorder),
            palette, pressedText);
        return theme;
    }

    static void StyleControls(Theme theme, string type,
        StyleBox normal, StyleBox hover, StyleBox pressed, StyleBox disabled, StyleBox focus,
        Palette palette, Color pressedText)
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
    }

    static string SourcePath()
    {
        if (_modViewer)
            return File.Exists(_modViewerPath) ? _modViewerPath
                : File.Exists(_legacyPath) ? _legacyPath : "";
        return File.Exists(_ownPath) ? _ownPath : "";
    }

    static StyleBoxFlat Box(Color background, Color border)
    {
        var box = new StyleBoxFlat { BgColor = background, BorderColor = border };
        box.SetBorderWidthAll(1);
        box.SetCornerRadiusAll(5);
        box.SetContentMarginAll(6);
        return box;
    }

    static Palette? Find(string id) =>
        All.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));

    static Color Read(JsonNode? root, string key, Color fallback) =>
        root?[key] is JsonValue value && value.TryGetValue(out string? hex)
            ? Parse(hex, fallback)
            : fallback;

    static Color Parse(string hex, Color fallback)
    {
        if (hex.StartsWith('#')) hex = hex[1..];
        if (hex.Length != 6 ||
            !uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb))
            return fallback;
        return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
    }

    static string ToHex(Color color) =>
        $"#{Byte(color.R):X2}{Byte(color.G):X2}{Byte(color.B):X2}";

    static int Byte(float value) => Math.Clamp((int)MathF.Round(value * 255f), 0, 255);
    static float Luminance(Color color) => 0.2126f * color.R + 0.7152f * color.G + 0.0722f * color.B;
    static Color Contrast(Color background) => Luminance(background) < 0.55f ? new Color(1, 1, 1) : new Color(0, 0, 0);
    static Color Hex(string hex) => Parse(hex, new Color(0.07f, 0.08f, 0.11f));
}
