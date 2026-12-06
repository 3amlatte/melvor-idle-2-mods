using GamesByMalcs.Melvor2.Settings;
using Godot;
using MelvorModLoader;

namespace BigText;

/// <summary>
/// Scales font sizes across the interface without changing icon or layout scale.
/// The setting is injected into Settings -> UI and is also available in Mod Viewer.
/// </summary>
public sealed class BigTextMod : IMod
{
    static readonly StringName FontSize = new("font_size");
    static readonly StringName NormalFontSize = new("normal_font_size");
    static readonly StringName BoldFontSize = new("bold_font_size");
    static readonly StringName ItalicFontSize = new("italics_font_size");
    static readonly StringName BoldItalicFontSize = new("bold_italics_font_size");
    static readonly StringName MonoFontSize = new("mono_font_size");

    ModContext _ctx = null!;
    Settings _settings = new();
    string _settingsPath = "";
    DateTime _settingsStamp;
    int _frame;
    double _appliedScale = 1.0;
    readonly List<SpinBox> _spinBoxes = new();

    public void OnLoad(ModContext ctx)
    {
        _ctx = ctx;
        _settingsPath = Path.Combine(ctx.Directory, "settings.json");
        _settings = Settings.Load(_settingsPath, ctx.Log);
        _settingsStamp = File.GetLastWriteTimeUtc(_settingsPath);
        _appliedScale = _settings.Scale;

        ctx.Tree.NodeAdded += OnNodeAdded;
        ctx.Frame += OnFrame;
        ctx.Log($"Loaded. Big Text is {_settings.BigTextPercent:0}%.");
    }

    void OnNodeAdded(Node node)
    {
        if (node.HasMeta("bigtext_ignore")) return;

        if (node is DisplaySettingsView view)
        {
            Callable.From(() => InjectSettingsRow(view)).CallDeferred();
        }

        // At 100% there is nothing to scale, and applying overrides to every new
        // node only adds work. New nodes already use the game's default sizes.
        if (_appliedScale > 1.001) ApplyNode(node, _appliedScale);
    }

    void OnFrame()
    {
        _frame++;

        if (_frame % 60 == 0)
            ReloadSettingsIfChanged();

        // A full-tree pass is only needed while text is actually enlarged, and
        // even then NodeAdded covers new nodes. Keep a slow fallback for UI that
        // rebuilds itself in place.
        if (_appliedScale > 1.001 && _frame % 300 == 0)
            ScanTree(_ctx.Tree.Root);
    }

    void ReloadSettingsIfChanged()
    {
        try
        {
            DateTime stamp = File.GetLastWriteTimeUtc(_settingsPath);
            if (stamp == _settingsStamp) return;

            _settingsStamp = stamp;
            Settings loaded = Settings.Load(_settingsPath, _ctx.Log);
            if (Math.Abs(loaded.Scale - _appliedScale) < 0.001)
            {
                _settings = loaded;
                return;
            }

            _settings = loaded;
            SetScale(_settings.Scale, save: false);
        }
        catch (Exception e)
        {
            _ctx.Log($"Could not reload settings.json: {e.Message}");
        }
    }

    void SetScale(double scale, bool save)
    {
        _appliedScale = Math.Clamp(scale, 1.0, 3.0);
        ScanTree(_ctx.Tree.Root);

        for (int i = _spinBoxes.Count - 1; i >= 0; i--)
        {
            SpinBox box = _spinBoxes[i];
            if (!GodotObject.IsInstanceValid(box))
            {
                _spinBoxes.RemoveAt(i);
                continue;
            }
            box.SetValueNoSignal(_appliedScale * 100.0);
        }

        if (save)
        {
            _settings.BigTextPercent = _appliedScale * 100.0;
            _settings.Save(_settingsPath, _ctx.Log);
            _settingsStamp = File.GetLastWriteTimeUtc(_settingsPath);
        }
    }

    void ScanTree(Node node)
    {
        if (node.HasMeta("bigtext_ignore")) return;

        if (node is DisplaySettingsView view)
            InjectSettingsRow(view);

        ApplyNode(node, _appliedScale);
        foreach (Node child in node.GetChildren()) ScanTree(child);
    }

    void ApplyNode(Node node, double scale)
    {
        if (node is RichTextLabel rich)
        {
            ApplySize(rich, NormalFontSize, scale);
            ApplySize(rich, BoldFontSize, scale);
            ApplySize(rich, ItalicFontSize, scale);
            ApplySize(rich, BoldItalicFontSize, scale);
            ApplySize(rich, MonoFontSize, scale);
            return;
        }

        if (node is Control control)
        {
            ApplySize(control, FontSize, scale);
            return;
        }

        if (node is PopupMenu menu)
        {
            ApplyPopupSize(menu, scale);
        }
    }

    static void ApplySize(Control control, StringName name, double scale)
    {
        string baseKey = "bigtext_base_" + name;
        string hadKey = "bigtext_had_" + name;

        int baseSize;
        bool hadOverride;
        if (control.HasMeta(baseKey))
        {
            baseSize = (int)control.GetMeta(baseKey);
            hadOverride = (bool)control.GetMeta(hadKey);
        }
        else
        {
            baseSize = control.GetThemeFontSize(name);
            if (baseSize <= 0) return;
            hadOverride = control.HasThemeFontSizeOverride(name);
            control.SetMeta(baseKey, baseSize);
            control.SetMeta(hadKey, hadOverride);
        }

        if (baseSize <= 0) return;

        if (Math.Abs(scale - 1.0) < 0.001)
        {
            if (hadOverride) control.AddThemeFontSizeOverride(name, baseSize);
            else control.RemoveThemeFontSizeOverride(name);
            return;
        }

        control.AddThemeFontSizeOverride(name, Math.Max(1, (int)Math.Round(baseSize * scale)));
    }

    static void ApplyPopupSize(PopupMenu menu, double scale)
    {
        const string key = "bigtext_base_font_size";
        const string hadKey = "bigtext_had_font_size";
        int baseSize;
        bool hadOverride;
        if (menu.HasMeta(key))
        {
            baseSize = (int)menu.GetMeta(key);
            hadOverride = (bool)menu.GetMeta(hadKey);
        }
        else
        {
            baseSize = menu.GetThemeFontSize("font_size");
            if (baseSize <= 0) return;
            hadOverride = menu.HasThemeFontSizeOverride("font_size");
            menu.SetMeta(key, baseSize);
            menu.SetMeta(hadKey, hadOverride);
        }

        if (Math.Abs(scale - 1.0) < 0.001)
        {
            if (hadOverride) menu.AddThemeFontSizeOverride("font_size", baseSize);
            else menu.RemoveThemeFontSizeOverride("font_size");
            return;
        }

        menu.AddThemeFontSizeOverride("font_size", Math.Max(1, (int)Math.Round(baseSize * scale)));
    }

    void InjectSettingsRow(DisplaySettingsView view)
    {
        if (!GodotObject.IsInstanceValid(view) || view.HasMeta("bigtext_injected")) return;

        SpinBox? anchor = null;
        try { anchor = Accessors.WindowScaleOf(view); }
        catch (Exception e)
        {
            _ctx.Log($"Could not find the Display settings rows: {e.GetType().Name}");
            return;
        }

        Control? list = FindRowContainer(anchor);
        if (list == null)
        {
            _ctx.Log("Could not find where to add the Big Text setting.");
            return;
        }

        view.SetMeta("bigtext_injected", true);

        var row = new HBoxContainer { Name = "BigTextRow" };
        row.SetMeta("bigtext_ignore", true);
        row.AddThemeConstantOverride("separation", 8);

        var label = new Label { Text = "Big Text", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        label.TooltipText = "Scales text only. Icons, buildings and layout stay the same size.";
        row.AddChild(label);

        var spin = new SpinBox
        {
            MinValue = 100,
            MaxValue = 300,
            Step = 10,
            Value = _settings.BigTextPercent,
            CustomMinimumSize = new Vector2(110, 0),
            TooltipText = "100% = normal text. 300% = three times larger.",
        };
        spin.ValueChanged += value =>
        {
            SetScale(value / 100.0, save: true);
            _ctx.Log($"Big Text set to {value:0}%.");
        };
        row.AddChild(spin);

        row.AddChild(new Label { Text = "%" });
        list.AddChild(row);
        _spinBoxes.Add(spin);
    }

    static Control? FindRowContainer(Control anchor)
    {
        if (!GodotObject.IsInstanceValid(anchor)) return null;

        Node? node = anchor;
        for (int depth = 0; depth < 5 && node != null; depth++)
        {
            node = node.GetParent();
            if (node is VBoxContainer or GridContainer)
                return (Control)node;
        }

        Node? parent = anchor.GetParent()?.GetParent();
        return parent as Control;
    }
}
