using System;
using System.Collections.Generic;
using Godot;
using MelvorModLoader;

namespace MasteryEta;

/// <summary>
/// Compact mastery readout that sits inside the game's action footer, to the right of the
/// item-depletion timer. One cell is shown per active skill that has a matching mastery task.
/// </summary>
internal sealed class MasteryBar
{
    public sealed record Entry(Texture2D? ItemIcon, string Text, double Current, double Max, string Eta, Action? OnClick = null);

    static readonly Color Accent = new(0.929f, 0.749f, 0.349f);
    static readonly Color Text = new(0.92f, 0.92f, 0.94f);
    static readonly Color Track = new(0.18f, 0.19f, 0.24f);

    const float BaseHeight = 30f;
    const int BaseFontSize = 11;
    // The game's footer is slightly muted; dim the cell so it does not stand out.
    static readonly Color Dim = new(0.92f, 0.92f, 0.92f);
    const int MaxCells = 4;
    const float SingleRightMargin = 590f;
    const float MultiRightMargin = 300f;

    sealed class Cell
    {
        public required VBoxContainer Root;
        public required HBoxContainer Row;
        public required TextureRect Icon;
        public required Label Task;
        public required Label Eta;
        public required ProgressBar Progress;
        public Action? OnClick;

        public void Set(Entry entry)
        {
            OnClick = entry.OnClick;
            Icon.Texture = entry.ItemIcon;
            Task.Text = entry.Text;
            Eta.Text = entry.Eta;
            Progress.Value = entry.Max > 0 ? Math.Clamp(entry.Current / entry.Max, 0, 1) : 0;
            Root.Visible = true;
        }
    }

    readonly CanvasLayer _layer;
    readonly PanelContainer _panel;
    readonly HBoxContainer _content;
    readonly List<Cell> _cells = new();
    readonly List<Control> _separators = new();

    float _dimAlpha = -1f;
    int _dimFrame;
    string _lastDimSource = "";

    Font? _font;
    int _fontSize = BaseFontSize;
    int _donorSize = BaseFontSize;
    Color _fontColor = Text;
    float _height = BaseHeight;

    float Scale => _fontSize / (float)BaseFontSize;

    public MasteryBar(ModContext ctx)
    {
        _layer = new CanvasLayer { Layer = 200, Visible = false };

        _panel = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Pass
        };
        _panel.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        _layer.AddChild(_panel);

        _content = new HBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Modulate = Dim
        };
        _content.AddThemeConstantOverride("separation", 8);
        _panel.AddChild(_content);

        var masteryIcon = new TextureRect
        {
            CustomMinimumSize = new Vector2(16, 16),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        try { masteryIcon.Texture = GD.Load<Texture2D>("res://Assets/Icons/Mastery_Icon.png"); }
        catch { /* texture missing */ }
        _content.AddChild(masteryIcon);

        ctx.Tree.Root.AddChild(_layer);
    }

    public string LastPlacement { get; private set; } = "";

    public string DonorInfo { get; private set; } = "";

    public void Show(Control? footer, IReadOnlyList<Entry> entries, string? donorText = null)
    {
        CopyFooterStyle(footer, donorText);
        ApplyDim();
        Vector2 viewport = _panel.GetViewportRect().Size;
        if (viewport.X < 200 || entries.Count == 0) { Hide(); return; }

        Rect2 footerRect = footer != null && GodotObject.IsInstanceValid(footer)
            ? footer.GetGlobalRect()
            : new Rect2();

        float x, y, width;
        float desiredWidth = (entries.Count <= 1
            ? 300f
            : Math.Min(520f, 220f + 150f * entries.Count)) * 0.767f * Scale;

        if (footerRect.Size.X >= 200)
        {
            width = desiredWidth;
            y = footerRect.End.Y - _height + 4f;

            // Sit just after the item-rate section (the rates end at the orange separator),
            // so growing numbers push the cell right instead of overlapping them.
            Control? divider = footer != null && GodotObject.IsInstanceValid(footer)
                ? FindOrangeDivider(footer)
                : null;
            Control? rate = footer != null && GodotObject.IsInstanceValid(footer)
                ? FindRightmostRate(footer)
                : null;

            if (divider != null)
            {
                x = divider.GetGlobalRect().End.X + 14f;
                // Keep clear of the buttons pinned to the right edge.
                x = Math.Min(x, footerRect.End.X - width - 70f);
                // Never let the cell slide back over the orange divider; trim instead.
                if (x < divider.GetGlobalRect().End.X + 8f)
                {
                    x = divider.GetGlobalRect().End.X + 8f;
                    width = Math.Min(width, Math.Max(120f, viewport.X - x - 8f));
                }
            }
            else if (rate != null)
            {
                Rect2 rr = rate.GetGlobalRect();
                x = rr.End.X + 48f;
                x = (float)(Math.Ceiling(x / 10.0) * 10.0);
                // Keep it out of the far-right music/New buttons.
                x = Math.Min(x, footerRect.End.X - width - 70f);
            }
            else
            {
                Control? depleted = footer != null && GodotObject.IsInstanceValid(footer)
                    ? FindDepletionLabel(footer)
                    : null;
                if (depleted != null)
                {
                    x = depleted.GetGlobalRect().End.X + 48f;
                }
                else
                {
                    x = footerRect.End.X - width - (entries.Count <= 1 ? 420f : MultiRightMargin);
                }
            }
        }
        else
        {
            width = Math.Min(desiredWidth, viewport.X - 32f);
            x = (viewport.X - width) / 2f;
            y = viewport.Y - _height - 150f;
        }

        if (footerRect.Size.X >= 200)
        {
            (x, y, width) = AvoidFooterContent(footer!, footerRect, x, y, width);
        }

        x = Math.Clamp(x, 8f, Math.Max(8f, viewport.X - width - 8f));
        y = Math.Clamp(y, 8f, Math.Max(8f, viewport.Y - _height - 8f));

        EnsureCells(entries.Count);

        for (int i = 0; i < _cells.Count; i++)
        {
            bool used = i < entries.Count;
            _cells[i].Root.Visible = used;
            if (i > 0) _separators[i - 1].Visible = used;
            if (used)
            {
                Cell cell = _cells[i];
                cell.Set(entries[i]);
                StyleLabel(cell.Task, _fontColor);
                StyleLabel(cell.Eta, Accent);
                cell.Task.CustomMinimumSize = new Vector2(130f * Scale, 0);
                cell.Eta.CustomMinimumSize = new Vector2(55f * Scale, 0);
                float iconSize = Math.Clamp(16f * Scale, 16f, 22f);
                cell.Icon.CustomMinimumSize = new Vector2(iconSize, iconSize);
                cell.Progress.CustomMinimumSize = new Vector2(0, Math.Clamp(3f * Scale, 3f, 5f));
                cell.Row.AddThemeConstantOverride("separation", Mathf.RoundToInt(5f * Scale));
            }
        }

        _panel.Position = new Vector2(x, y);
        _panel.Size = new Vector2(width, _height);

        LastPlacement = $"footer {footerRect.Position:0}/{footerRect.Size:0} -> panel {x:0},{y:0} {width:0}x{_height:0}, {entries.Count} task(s), font {_fontSize} (donor {_donorSize}, {DonorInfo})";

        _layer.Visible = true;
    }

    /// <summary>
    /// The footer's right side is not always empty: on the Combat page with another skill
    /// running (parallel actions), the item-depletion timer and extra trackers sit in the
    /// same space the readout used to take after the rate divider. Slide the readout past
    /// any footer text it would cover, or use a free gap, or sit just above the footer.
    /// </summary>
    (float X, float Y, float Width) AvoidFooterContent(Control footer, Rect2 footerRect,
        float x, float y, float width)
    {
        float left = footerRect.Position.X + 4f;
        float rightLimit = footerRect.End.X - 70f;
        if (rightLimit - left < 80f) return (x, y, width);

        var blocks = new List<Rect2>();
        CollectFooterContent(footer, footerRect, blocks);

        blocks.Sort((a, b) => a.Position.X.CompareTo(b.Position.X));
        var merged = new List<Rect2>();
        foreach (Rect2 block in blocks)
        {
            if (merged.Count > 0 && block.Position.X <= merged[^1].End.X + 2f)
            {
                Rect2 last = merged[^1];
                merged[^1] = new Rect2(last.Position.X, last.Position.Y,
                    Math.Max(last.End.X, block.End.X) - last.Position.X,
                    Math.Max(last.Size.Y, block.Size.Y));
            }
            else
            {
                merged.Add(block);
            }
        }

        const float pad = 8f;

        // Preferred: the old anchor, slid right past anything it would cover.
        float candidate = x;
        for (int pass = 0; pass <= merged.Count + 1; pass++)
        {
            bool moved = false;
            foreach (Rect2 block in merged)
            {
                if (candidate < block.End.X + pad && candidate + width > block.Position.X - pad)
                {
                    candidate = block.End.X + pad;
                    moved = true;
                    break;
                }
            }
            if (!moved) break;
        }
        if (candidate >= left && candidate + width <= rightLimit)
            return (candidate, y, width);

        // Otherwise use the rightmost gap wide enough for the whole readout.
        float gapStart = left;
        float bestStart = float.NaN;
        foreach (Rect2 block in merged)
        {
            float gapEnd = block.Position.X - pad;
            if (gapEnd - gapStart >= width)
                bestStart = gapEnd - width;
            gapStart = Math.Max(gapStart, block.End.X + pad);
        }
        if (rightLimit - gapStart >= width)
            bestStart = rightLimit - width;
        if (!float.IsNaN(bestStart))
            return (bestStart, y, width);

        // No gap: sit just above the footer rather than over its text.
        float fallbackX = Math.Clamp(x, left, Math.Max(left, rightLimit - width));
        return (fallbackX, footerRect.Position.Y - _height - 4f, width);
    }

    static void CollectFooterContent(Node node, Rect2 footerRect, List<Rect2> blocks)
    {
        foreach (Node child in node.GetChildren())
        {
            if (child is Control control && control.IsVisibleInTree())
            {
                bool content = control is Label or RichTextLabel or BaseButton or TextureRect
                    or ProgressBar or LineEdit;
                if (content)
                {
                    Rect2 rect = control.GetGlobalRect();
                    bool hasSize = rect.Size.X > 2f && rect.Size.Y > 2f;
                    bool intersects = rect.Intersects(footerRect);
                    bool notBackground = rect.Size.X < footerRect.Size.X * 0.6f;
                    bool notEmpty = !(control is Label label && string.IsNullOrWhiteSpace(label.Text));
                    if (hasSize && intersects && notBackground && notEmpty)
                        blocks.Add(rect);
                }
            }
            CollectFooterContent(child, footerRect, blocks);
        }
    }

    public void Hide()
    {
        _layer.Visible = false;
    }

    void EnsureCells(int count)
    {
        for (int i = _cells.Count; i < Math.Min(count, MaxCells); i++)
        {
            if (i > 0)
            {
                var separator = new ColorRect
                {
                    Color = new Color(0.55f, 0.58f, 0.66f, 0.28f),
                    CustomMinimumSize = new Vector2(1, 18),
                    SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                _content.AddChild(separator);
                _separators.Add(separator);
            }

            var root = new VBoxContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Stop,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand
            };
            root.GuiInput += ev =>
            {
                if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
                {
                    _cells.FirstOrDefault(c => ReferenceEquals(c.Root, root))?.OnClick?.Invoke();
                }
            };
            root.AddThemeConstantOverride("separation", 2);
            _content.AddChild(root);

            var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", 5);
            root.AddChild(row);

            var icon = new TextureRect
            {
                CustomMinimumSize = new Vector2(16, 16),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            row.AddChild(icon);

            var task = new Label
            {
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
                CustomMinimumSize = new Vector2(130, 0),
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            StyleLabel(task, _fontColor);
            row.AddChild(task);

            var eta = new Label
            {
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
                CustomMinimumSize = new Vector2(55, 0),
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            StyleLabel(eta, Accent);
            row.AddChild(eta);

            var progress = new ProgressBar
            {
                MinValue = 0,
                MaxValue = 1,
                Value = 0,
                ShowPercentage = false,
                Step = 0.001,
                CustomMinimumSize = new Vector2(0, 3),
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            var trackStyle = new StyleBoxFlat { BgColor = Track };
            trackStyle.SetCornerRadiusAll(1);
            var fillStyle = new StyleBoxFlat { BgColor = Accent };
            fillStyle.SetCornerRadiusAll(1);
            progress.AddThemeStyleboxOverride("background", trackStyle);
            progress.AddThemeStyleboxOverride("fill", fillStyle);
            root.AddChild(progress);

            _cells.Add(new Cell
            {
                Root = root,
                Row = row,
                Icon = icon,
                Task = task,
                Eta = eta,
                Progress = progress
            });
        }
    }

    void ApplyDim()
    {
        string info;
        if (++_dimFrame % 10 == 0 || _dimAlpha < 0) _dimAlpha = ScanDim(out info);
        else info = _lastDimSource;

        float factor = 1f - Math.Clamp(_dimAlpha, 0f, 1f);
        _content.Modulate = new Color(Dim.R * factor, Dim.G * factor, Dim.B * factor, Dim.A);

        if (info != _lastDimSource)
        {
            _lastDimSource = info;
            DimInfo = info;
            LastDim = _dimAlpha;
            LastDimFound = _dimAlpha > 0.02f;
        }
    }

    float ScanDim(out string source)
    {
        Node root = _panel.GetTree()!.Root;
        Control? blur = FindControl(root, "blur");

        if (blur != null && blur.IsVisibleInTree())
        {
            source = $"blur {blur.Name} visible -> no dim";
            return 0f;
        }

        // BlurPanel is also hidden for custom full-page menus, which are not dimmed.
        // Do not assume a hidden blur means dim; scan for an actual dark full-screen
        // overlay instead.
        Vector2 viewport = _panel.GetViewportRect().Size;
        float best = 0f;
        string bestInfo = "none";
        var dump = new List<string>();

        void Walk(Node node)
        {
            foreach (Node child in node.GetChildren())
            {
                if (child is Control control && control.IsVisibleInTree() &&
                    control.Name.ToString().Contains("DimLights", StringComparison.OrdinalIgnoreCase) == false &&
                    control.Size.X >= viewport.X * 0.85f && control.Size.Y >= viewport.Y * 0.85f)
                {
                    if (dump.Count < 4)
                    {
                        string extra = control is Panel p && p.GetThemeStylebox("panel") is StyleBoxFlat f
                            ? f.BgColor.ToHtml(true)
                            : control is ColorRect cr ? cr.Color.ToHtml(true) : "-";
                        dump.Add($"{control.Name}:{control.GetType().Name}:{extra}:sm{control.SelfModulate.A:0.00}:m{control.Modulate.A:0.00}");
                    }

                    float alpha = 0f;
                    if (control is ColorRect rect)
                    {
                        Color c = rect.Color;
                        if (Math.Max(c.R, Math.Max(c.G, c.B)) < 0.3f) alpha = c.A;
                    }
                    else if (control is Panel panel && panel.GetThemeStylebox("panel") is StyleBoxFlat flat)
                    {
                        Color c = flat.BgColor;
                        if (Math.Max(c.R, Math.Max(c.G, c.B)) < 0.3f) alpha = c.A;
                    }

                    if (alpha > 0.02f)
                    {
                        float modulate = 1f;
                        for (Node? n = control; n != null; n = n.GetParent())
                            if (n is CanvasItem item) modulate *= item.SelfModulate.A * item.Modulate.A;
                        alpha = Math.Clamp(alpha * modulate, 0f, 1f);
                        if (alpha > 0.02f && alpha < 0.95f && alpha > best)
                        {
                            best = alpha;
                            bestInfo = $"{control.Name} ({control.GetType().Name}) dim {alpha:0.00}";
                        }
                    }
                }

                Walk(child);
            }
        }

        Walk(root);
        source = best > 0.02f ? bestInfo : "none [" + string.Join(", ", dump) + "]";
        return best;
    }

    static Control? FindControl(Node node, string fragment)
    {
        foreach (Node child in node.GetChildren())
        {
            if (child is Control control &&
                control.Name.ToString().Contains(fragment, StringComparison.OrdinalIgnoreCase))
                return control;
            Control? found = FindControl(child, fragment);
            if (found != null) return found;
        }
        return null;
    }

    public float LastDim { get; private set; } = -1f;

    public bool LastDimFound { get; private set; }

    public string DimInfo { get; private set; } = "";

    void CopyFooterStyle(Control? footer, string? donorText)
    {
        Label? donor = footer != null && GodotObject.IsInstanceValid(footer)
            ? FindDonorLabel(footer, donorText)
            : null;

        if (donor == null)
        {
            _font = null;
            _fontSize = BaseFontSize;
            _donorSize = BaseFontSize;
            _fontColor = Text;
            _height = BaseHeight;
            return;
        }

        // The game styles most footer labels with a LabelSettings resource, which wins
        // over the theme font/colour. Copy that first, then fall back to the theme.
        LabelSettings? settings = donor.LabelSettings;
        if (settings != null)
        {
            _font = settings.Font ?? donor.GetThemeFont("font");
            _fontSize = settings.FontSize > 0 ? settings.FontSize : donor.GetThemeFontSize("font_size");
            _fontColor = settings.FontColor;
        }
        else
        {
            _font = donor.GetThemeFont("font");
            _fontSize = donor.GetThemeFontSize("font_size");
            _fontColor = donor.GetThemeColor("font_color");
        }

        // The rendered colour also includes the node's modulate chain.
        Color tint = Colors.White;
        for (Node? n = donor; n != null && n != footer; n = n.GetParent())
        {
            if (n is CanvasItem item) tint *= item.Modulate * item.SelfModulate;
        }
        _fontColor *= tint;

        // The bar's label colour is a warm cream; if the donor resolved to the theme's
        // plain white, use the bar cream so the cell still blends in.
        if (_fontColor.R > 0.97f && _fontColor.G > 0.97f && _fontColor.B > 0.97f)
            _fontColor = new Color(0.886f, 0.859f, 0.804f);

        if (_fontSize <= 0) _fontSize = BaseFontSize;
        _donorSize = _fontSize;

        // Match the footer text, but keep the cell inside the space next to the divider.
        _fontSize = Math.Clamp(_fontSize, BaseFontSize, 13);
        _height = Math.Max(BaseHeight, _fontSize * 1.2f + 10f);

        DonorInfo = $"{donor.Name} '{donor.Text.Trim()}' {(settings != null ? "settings" : "theme")} {_fontColor.ToHtml(false)}";
    }

    void StyleLabel(Label label, Color color)
    {
        if (_font != null) label.AddThemeFontOverride("font", _font);
        label.AddThemeFontSizeOverride("font_size", _fontSize);
        label.AddThemeColorOverride("font_color", color);
    }

    static Label? FindDonorLabel(Node node, string? text)
    {
        Label? named = null;
        Label? exact = null;
        Label? widest = null;
        float widestWidth = 0;

        void Walk(Node root)
        {
            foreach (Node child in root.GetChildren())
            {
                if (child is Label label && label.IsVisibleInTree() && label.Text.Length > 2)
                {
                    string name = label.Name.ToString();
                    string value = label.Text.Trim();

                    if (name.Contains("CurrentAction", StringComparison.OrdinalIgnoreCase))
                        named ??= label;

                    if (text != null && value.Equals(text, StringComparison.OrdinalIgnoreCase))
                        exact ??= label;

                    bool numeric = value.All(c => char.IsDigit(c) || char.IsPunctuation(c) || char.IsWhiteSpace(c));
                    bool rate = value.Contains("/hr", StringComparison.OrdinalIgnoreCase) ||
                                value.Contains("Show all", StringComparison.OrdinalIgnoreCase);
                    if (!numeric && !rate && label.Size.X > widestWidth)
                    {
                        widestWidth = label.Size.X;
                        widest = label;
                    }
                }

                Walk(child);
            }
        }

        Walk(node);
        return named ?? exact ?? widest;
    }

    static Control? FindOrangeDivider(Node node)
    {
        Control? best = null;
        float bestX = float.MinValue;

        void Walk(Node root)
        {
            foreach (Node child in root.GetChildren())
            {
                if (child is Control control && control.IsVisibleInTree() &&
                    control.Size.X > 0 && control.Size.X <= 8 && control.Size.Y >= 18)
                {
                    // Any narrow vertical divider; the orange one is the rightmost in the
                    // footer, and may be a texture rather than a coloured ColorRect.
                    float x = control.GetGlobalRect().Position.X;
                    if (x > bestX) { bestX = x; best = control; }
                }
                Walk(child);
            }
        }

        Walk(node);
        return best;
    }

    static Control? FindRightmostRate(Node node)
    {
        Control? best = null;
        float bestX = float.MinValue;

        void Walk(Node root)
        {
            foreach (Node child in root.GetChildren())
            {
                if (child is Label label &&
                    label.IsVisibleInTree() &&
                    (label.Text.Contains("/hr", StringComparison.OrdinalIgnoreCase) ||
                     label.Text.Contains("Show all", StringComparison.OrdinalIgnoreCase)) &&
                    label.Size.X > 10)
                {
                    float x = label.GetGlobalRect().End.X;
                    if (x > bestX) { bestX = x; best = label; }
                }
                Walk(child);
            }
        }

        Walk(node);
        return best;
    }

    static Control? FindDepletionLabel(Node node)
    {
        foreach (Node child in node.GetChildren())
        {
            if (child is Label label && label.Text.Contains("depleted", StringComparison.OrdinalIgnoreCase) &&
                label.IsVisibleInTree() && label.Size.X > 10)
            {
                return label;
            }
            if (child is RichTextLabel rich && rich.Text.Contains("depleted", StringComparison.OrdinalIgnoreCase) &&
                rich.IsVisibleInTree() && rich.Size.X > 10)
            {
                return rich;
            }

            Control? found = FindDepletionLabel(child);
            if (found != null) return found;
        }
        return null;
    }
}
