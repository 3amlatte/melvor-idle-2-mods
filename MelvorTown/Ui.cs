using Godot;

namespace MelvorTown;

internal static class Ui
{
    // Warm Stardew-ish wood and parchment palette.
    public static readonly Color Page = new("1d130c");
    public static readonly Color Panel = new("3a2516");
    public static readonly Color PanelLight = new("5b3b24");
    public static readonly Color Border = new("24140c");
    public static readonly Color Text = new("f4e4c1");
    public static readonly Color Muted = new("c9b08a");
    public static readonly Color Accent = new("ffcf5a");
    public static readonly Color Good = new("8fd06a");
    public static readonly Color Bad = new("e06a5a");

    public static StyleBoxFlat Box(Color bg, Color border, int radius = 4, int width = 1)
    {
        var box = new StyleBoxFlat { BgColor = bg, BorderColor = border };
        box.SetBorderWidthAll(width);
        box.SetCornerRadiusAll(radius);
        box.ContentMarginLeft = 10;
        box.ContentMarginRight = 10;
        box.ContentMarginTop = 6;
        box.ContentMarginBottom = 6;
        return box;
    }

    public static Label Label(string text, int size = 14, Color? color = null)
    {
        var label = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color ?? Text);
        return label;
    }

    public static Button Button(string text, Action pressed, int size = 14)
    {
        var button = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        button.AddThemeFontSizeOverride("font_size", size);
        button.AddThemeStyleboxOverride("normal", Wood(PanelLight, Border));
        button.AddThemeStyleboxOverride("hover", Wood(new Color("74502f"), Accent));
        button.AddThemeStyleboxOverride("pressed", Wood(new Color("8a5c34"), Accent));
        button.AddThemeStyleboxOverride("disabled", Wood(new Color("2b1d13"), new Color("3a2616")));
        button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        button.AddThemeColorOverride("font_color", Text);
        button.AddThemeColorOverride("font_hover_color", Colors.White);
        button.AddThemeColorOverride("font_pressed_color", Accent);
        button.AddThemeColorOverride("font_disabled_color", new Color("8d7a60"));
        button.Pressed += pressed;
        return button;
    }

    static StyleBoxFlat Wood(Color bg, Color border)
    {
        var box = new StyleBoxFlat { BgColor = bg, BorderColor = border };
        box.SetBorderWidthAll(2);
        box.SetCornerRadiusAll(4);
        box.ContentMarginLeft = 10;
        box.ContentMarginRight = 10;
        box.ContentMarginTop = 5;
        box.ContentMarginBottom = 5;
        return box;
    }

    public static Texture2D? Texture(string directory, string name)
    {
        foreach (string extension in new[] { ".png", ".jpg", ".webp" })
        {
            string path = Path.Combine(directory, "art", name + extension);
            if (!File.Exists(path)) continue;
            try
            {
                Image? image = Image.LoadFromFile(path);
                return image == null ? null : ImageTexture.CreateFromImage(image);
            }
            catch { return null; }
        }
        return null;
    }

    public static TextureRect Icon(Texture2D? texture, float size)
    {
        return new TextureRect
        {
            Texture = texture,
            CustomMinimumSize = new Vector2(size, size),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
    }
}
