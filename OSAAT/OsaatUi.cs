using Godot;

namespace OSAAT;

/// <summary>
/// The full-screen OSAAT screens: welcome, skill selection and the level 99 celebration.
/// Uses the game's own popup panel, gamemode card and green action-button styles so the
/// flow looks like part of Melvor Idle 2 rather than a separate custom window.
/// </summary>
internal sealed class OsaatUi
{
    // Warm Melvor palette (brown/parchment/gold) instead of the old navy scheme.
    static readonly Color Gold = new("f0c66a");
    static readonly Color GoldBright = new("ffe6a6");
    static readonly Color GoldSoft = new("c49a58");
    static readonly Color TextColor = new("f2ead8");
    static readonly Color Muted = new("b9ab92");
    static readonly Color Dim = new("8c7d67");
    static readonly Color Good = new("8fd47a");
    static readonly Color PanelBg = new("201a13");
    static readonly Color CardBg = new("251e16");
    static readonly Color CardHover = new("30261a");
    static readonly Color CardBorder = new("6b5740");

    readonly Action _onWelcomeContinue;
    readonly Action _onWelcomeCancel;
    readonly Action<string> _onSkillChosen;
    readonly Action _onCelebrateContinue;

    readonly CanvasLayer _layer;
    readonly Control _root;
    readonly PanelContainer _panel;
    readonly VBoxContainer _body;
    readonly Texture2D? _banner;

    public OsaatUi(SceneTree tree, string modDirectory,
        Action onWelcomeContinue, Action onWelcomeCancel, Action<string> onSkillChosen, Action onCelebrateContinue)
    {
        _onWelcomeContinue = onWelcomeContinue;
        _onWelcomeCancel = onWelcomeCancel;
        _onSkillChosen = onSkillChosen;
        _onCelebrateContinue = onCelebrateContinue;
        _banner = LoadTexture(Path.Combine(modDirectory, "art", "banner.png"));

        _layer = new CanvasLayer { Layer = 210, Visible = false, Name = "OSAATLayer" };
        tree.Root.AddChild(_layer);

        _root = new Control
        {
            Name = "OSAATRoot",
            MouseFilter = Control.MouseFilterEnum.Stop,
            Visible = false,
        };
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _layer.AddChild(_root);

        var backdrop = new ColorRect
        {
            Color = new Color(0.035f, 0.028f, 0.02f, 0.78f),
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        backdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(backdrop);

        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(center);

        _panel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(984, 0),
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        _panel.AddThemeStyleboxOverride("panel", LoadPanelStyle());
        center.AddChild(_panel);

        var panelPad = new MarginContainer();
        panelPad.AddThemeConstantOverride("margin_left", 24);
        panelPad.AddThemeConstantOverride("margin_right", 24);
        panelPad.AddThemeConstantOverride("margin_top", 16);
        panelPad.AddThemeConstantOverride("margin_bottom", 16);
        _panel.AddChild(panelPad);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 10);
        panelPad.AddChild(column);

        _body = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        _body.AddThemeConstantOverride("separation", 12);
        column.AddChild(_body);
    }

    public void Hide()
    {
        _layer.Visible = false;
        _root.Visible = false;
        ClearBody();
    }

    public void ShowWelcome(SkillBook book)
    {
        ClearBody();

        if (_banner != null)
        {
            var banner = new TextureRect
            {
                Texture = _banner,
                CustomMinimumSize = new Vector2(0, 250),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            _body.AddChild(banner);
        }

        var title = LabelOf("Welcome to OSAAT", 27, Gold);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        _body.AddChild(title);

        var subtitle = LabelOf("One Skill at a Time", 15, TextColor);
        subtitle.HorizontalAlignment = HorizontalAlignment.Center;
        _body.AddChild(subtitle);

        var intro = WrapLabel("Your new character is locked to a single skill until it reaches level 99.", 14, Muted);
        intro.HorizontalAlignment = HorizontalAlignment.Center;
        _body.AddChild(intro);

        var infoPanel = new PanelContainer();
        infoPanel.AddThemeStyleboxOverride("panel", LoadInnerStyle());
        var infoMargin = new MarginContainer();
        infoMargin.AddThemeConstantOverride("margin_left", 18);
        infoMargin.AddThemeConstantOverride("margin_right", 18);
        infoMargin.AddThemeConstantOverride("margin_top", 12);
        infoMargin.AddThemeConstantOverride("margin_bottom", 12);
        infoPanel.AddChild(infoMargin);
        var infoColumn = new VBoxContainer();
        infoColumn.AddThemeConstantOverride("separation", 6);
        infoMargin.AddChild(infoColumn);
        infoColumn.AddChild(LabelOf("How an OSAAT run works", 15, Gold));
        infoColumn.AddChild(RichLabel(
            "• Only [b]one skill[/b] can be trained at a time. Every other skill stays locked and blurred until you reach 99 in your current skill.\n" +
            "• First you will choose your [b]first skill[/b]. When it reaches 99, you celebrate and choose the next one.\n" +
            "• Everything sells to the shop for [color=#ffe6a6][b]2.5x[/b][/color] the normal price.\n" +
            "• Skilling materials are now stocked in the Shop under Items & Materials, with a subcategory for each skill (logs and bushes, ores and gems, smelted bars and more) to help with early upgrades.",
            0));
        _body.AddChild(infoPanel);

        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        buttons.AddThemeConstantOverride("separation", 12);
        var cancel = ActionButton("Back to Main Menu", primary: false);
        cancel.Pressed += () => _onWelcomeCancel();
        buttons.AddChild(cancel);
        var go = ActionButton("Choose my first skill");
        go.Pressed += () => _onWelcomeContinue();
        buttons.AddChild(go);
        _body.AddChild(buttons);

        Show();
    }

    public void ShowChooser(SkillBook book, bool firstSkill)
    {
        ClearBody();

        var title = LabelOf(firstSkill ? "Choose your first skill" : "Choose your next skill", 26, Gold);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        _body.AddChild(title);

        if (!firstSkill)
        {
            int remaining = book.Remaining;
            var subtitle = WrapLabel(
                $"{book.CountAt99} of {book.Count} skills are at 99. {remaining} more 99{(remaining == 1 ? "" : "s")} to go until max level. Pick the next skill to unlock.",
                13, Muted);
            subtitle.HorizontalAlignment = HorizontalAlignment.Center;
            _body.AddChild(subtitle);
        }

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 540),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        _body.AddChild(scroll);

        var grid = new GridContainer
        {
            Columns = 5,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 10);
        scroll.AddChild(grid);

        foreach (SkillInfo skill in book.Skills)
        {
            bool done = skill.IsAt99;
            var card = new Button
            {
                CustomMinimumSize = new Vector2(174, 98),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                Disabled = done,
                FocusMode = Control.FocusModeEnum.None,
                MouseDefaultCursorShape = done ? Control.CursorShape.Arrow : Control.CursorShape.PointingHand,
            };
            StyleCard(card, done);

            var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            margin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            margin.AddThemeConstantOverride("margin_left", 8);
            margin.AddThemeConstantOverride("margin_right", 8);
            margin.AddThemeConstantOverride("margin_top", 6);
            margin.AddThemeConstantOverride("margin_bottom", 6);
            card.AddChild(margin);

            var content = new VBoxContainer
            {
                Alignment = BoxContainer.AlignmentMode.Center,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            };
            content.AddThemeConstantOverride("separation", 2);
            margin.AddChild(content);

            var icon = new TextureRect
            {
                Texture = skill.Icon,
                CustomMinimumSize = new Vector2(40, 40),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Modulate = done ? new Color(0.78f, 0.9f, 0.78f, 0.85f) : Colors.White,
            };
            content.AddChild(icon);

            var name = LabelOf(skill.Name, 12, done ? Good : TextColor);
            name.HorizontalAlignment = HorizontalAlignment.Center;
            name.ClipText = true;
            name.MouseFilter = Control.MouseFilterEnum.Ignore;
            content.AddChild(name);

            grid.AddChild(card);
            if (done) continue;
            string skillId = skill.Id;
            card.Pressed += () => _onSkillChosen(skillId);
        }

        Show();
    }

    public void ShowCelebration(SkillBook book, SkillInfo skill)
    {
        ClearBody();

        var icon = new TextureRect
        {
            Texture = skill.Icon,
            CustomMinimumSize = new Vector2(96, 96),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _body.AddChild(icon);

        var title = LabelOf("Level 99!", 34, Gold);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        _body.AddChild(title);

        var subtitle = LabelOf($"{skill.Name} is complete!", 19, TextColor);
        subtitle.HorizontalAlignment = HorizontalAlignment.Center;
        _body.AddChild(subtitle);

        int completed = book.CountAt99;
        int remaining = Math.Max(0, book.Count - completed);
        string remainingLine = remaining > 0
            ? $"[color=#ffe6a6][b]{remaining} more 99{(remaining == 1 ? "" : "s")}[/b][/color] to go until max level."
            : "You have reached [color=#ffe6a6][b]MAX LEVEL[/b][/color] — every skill at 99!";

        var summaryPanel = new PanelContainer();
        summaryPanel.AddThemeStyleboxOverride("panel", LoadInnerStyle());
        var summaryMargin = new MarginContainer();
        summaryMargin.AddThemeConstantOverride("margin_left", 18);
        summaryMargin.AddThemeConstantOverride("margin_right", 18);
        summaryMargin.AddThemeConstantOverride("margin_top", 12);
        summaryMargin.AddThemeConstantOverride("margin_bottom", 12);
        summaryPanel.AddChild(summaryMargin);
        summaryMargin.AddChild(RichLabel(
            "[center]" +
            $"You reached [color=#ffe6a6][b]99[/b][/color] in [b]{skill.Name}[/b].\n\n" +
            $"[font_size=17][b]{completed} of {book.Count}[/b] skills at 99.[/font_size]\n" +
            $"[font_size=16]{remainingLine}[/font_size]" +
            "[/center]",
            0));
        _body.AddChild(summaryPanel);

        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        var go = ActionButton(remaining > 0 ? "Choose next skill" : "Continue");
        go.Pressed += () => _onCelebrateContinue();
        buttons.AddChild(go);
        _body.AddChild(buttons);

        Show();
    }

    void Show()
    {
        _root.Visible = true;
        _layer.Visible = true;
    }

    void ClearBody()
    {
        foreach (Node child in _body.GetChildren().ToList())
        {
            _body.RemoveChild(child);
            child.QueueFree();
        }
    }

    static RichTextLabel RichLabel(string bbcode, int minHeight)
    {
        var label = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            Text = bbcode,
            CustomMinimumSize = new Vector2(0, minHeight),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        label.AddThemeFontSizeOverride("normal_font_size", 14);
        label.AddThemeFontSizeOverride("bold_font_size", 14);
        label.AddThemeColorOverride("default_color", TextColor);
        label.AddThemeConstantOverride("line_separation", 4);
        return label;
    }

    static StyleBox LoadPanelStyle()
    {
        StyleBox? native = LoadStyle("panel_textured_popup_16x.tres");
        if (native != null) return native;
        var style = new StyleBoxFlat
        {
            BgColor = PanelBg,
            BorderColor = GoldSoft,
            ShadowColor = new Color(0, 0, 0, 0.55f),
            ShadowSize = 14,
            AntiAliasing = true,
        };
        style.SetBorderWidthAll(2);
        style.SetCornerRadiusAll(8);
        style.SetContentMarginAll(12);
        return style;
    }

    static StyleBox LoadInnerStyle()
    {
        StyleBox? native = LoadStyle("panel_inner_1_8x.tres");
        if (native != null) return native;
        var style = new StyleBoxFlat
        {
            BgColor = new Color("17120d"),
            BorderColor = new Color("5c4c38"),
            AntiAliasing = true,
        };
        style.SetBorderWidthAll(1);
        style.SetCornerRadiusAll(5);
        style.SetContentMarginAll(8);
        return style;
    }

    static void StyleCard(Button card, bool done)
    {
        StyleBox? normal = LoadStyle("panel_textured_gamemode_default.tres");
        StyleBox? hover = LoadStyle("panel_textured_gamemode_selected.tres");
        if (normal == null)
        {
            normal = CardStyle(CardBg, CardBorder, 6, 1);
            hover = CardStyle(CardHover, Gold, 6, 2);
        }
        else if (hover == null)
        {
            hover = normal;
        }
        card.AddThemeStyleboxOverride("normal", normal);
        card.AddThemeStyleboxOverride("hover", hover);
        card.AddThemeStyleboxOverride("pressed", hover);
        card.AddThemeStyleboxOverride("disabled", normal);
        card.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        if (done) card.Modulate = new Color(1, 1, 1, 0.68f);
    }

    static StyleBoxFlat CardStyle(Color bg, Color border, int radius, int width)
    {
        var style = new StyleBoxFlat { BgColor = bg, BorderColor = border, AntiAliasing = true };
        style.SetBorderWidthAll(width);
        style.SetCornerRadiusAll(radius);
        style.ContentMarginLeft = 0;
        style.ContentMarginRight = 0;
        style.ContentMarginTop = 0;
        style.ContentMarginBottom = 0;
        return style;
    }

    static Button ActionButton(string text, bool primary = true)
    {
        var button = new Button
        {
            Text = text,
            CustomMinimumSize = new Vector2(primary ? 260 : 220, 48),
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            ThemeTypeVariation = primary ? "TexturedActionButtonGreen8x" : "TexturedButtonCancel8x",
        };
        button.AddThemeFontSizeOverride("font_size", 16);
        return button;
    }

    static StyleBox? LoadStyle(string fileName)
    {
        try
        {
            return ResourceLoader.Load<StyleBox>("res://Assets/UI/StyleBoxes/" + fileName);
        }
        catch
        {
            return null;
        }
    }

    static Texture2D? LoadTexture(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            Image? image = Image.LoadFromFile(path);
            return image == null ? null : ImageTexture.CreateFromImage(image);
        }
        catch
        {
            return null;
        }
    }

    static void ApplyLabelSettings(Label label, string path)
    {
        try
        {
            LabelSettings? settings = ResourceLoader.Load<LabelSettings>(path);
            if (settings != null) label.LabelSettings = settings;
        }
        catch { }
    }

    static Label LabelOf(string text, int size, Color color)
    {
        var label = new Label
        {
            Text = text,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    static Label WrapLabel(string text, int size, Color color)
    {
        Label label = LabelOf(text, size, color);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return label;
    }
}
