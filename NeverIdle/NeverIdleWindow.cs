using System;
using System.Collections.Generic;
using Godot;
using MelvorModLoader;

namespace NeverIdle;

internal sealed class NeverIdleWindow
{
    readonly NeverIdleMod _mod;
    readonly CanvasLayer _layer;
    readonly OptionButton _skill;
    readonly OptionButton _activity;
    readonly CheckBox _enabled;
    readonly Label _status;
    NeverIdleMod.SkillOption? _selected;

    public NeverIdleWindow(NeverIdleMod mod, ModContext ctx)
    {
        _mod = mod;
        _layer = new CanvasLayer { Layer = 112, Visible = false };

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
            CustomMinimumSize = new Vector2(520, 300),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        var style = new StyleBoxFlat
        {
            BgColor = new Color(0.07f, 0.06f, 0.04f, 0.98f),
            BorderColor = new Color(0.37f, 0.27f, 0.16f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 8,
            CornerRadiusTopRight = 8,
            CornerRadiusBottomLeft = 8,
            CornerRadiusBottomRight = 8,
            ContentMarginLeft = 18,
            ContentMarginTop = 16,
            ContentMarginRight = 18,
            ContentMarginBottom = 16
        };
        panel.AddThemeStyleboxOverride("panel", style);
        center.AddChild(panel);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 10);
        panel.AddChild(column);

        var title = new Label { Text = "Never Idle" };
        title.AddThemeFontSizeOverride("font_size", 20);
        title.AddThemeColorOverride("font_color", new Color(0.91f, 0.76f, 0.42f));
        column.AddChild(title);

        column.AddChild(new Label
        {
            Text = "When no action is running, start this activity again.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });

        var skillRow = new HBoxContainer();
        skillRow.AddThemeConstantOverride("separation", 10);
        skillRow.AddChild(new Label { Text = "Skill", CustomMinimumSize = new Vector2(90, 0) });
        _skill = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _skill.ItemSelected += _ => OnSkillChanged();
        skillRow.AddChild(_skill);
        column.AddChild(skillRow);

        var activityRow = new HBoxContainer();
        activityRow.AddThemeConstantOverride("separation", 10);
        activityRow.AddChild(new Label { Text = "Activity", CustomMinimumSize = new Vector2(90, 0) });
        _activity = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        activityRow.AddChild(_activity);
        column.AddChild(activityRow);

        _enabled = new CheckBox { Text = "Enabled" };
        column.AddChild(_enabled);

        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 8);
        column.AddChild(buttons);

        var save = new Button { Text = "Save" };
        save.Pressed += Save;
        buttons.AddChild(save);

        var close = new Button { Text = "Close" };
        close.Pressed += Hide;
        buttons.AddChild(close);

        _status = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _status.AddThemeFontSizeOverride("font_size", 11);
        _status.AddThemeColorOverride("font_color", new Color(0.70f, 0.67f, 0.61f));
        column.AddChild(_status);

        ctx.Tree.Root.AddChild(_layer);
        Reload();
    }

    public void Toggle()
    {
        if (!_layer.Visible) Reload();
        _layer.Visible = !_layer.Visible;
    }

    public void Hide() => _layer.Visible = false;

    void Reload()
    {
        NeverIdleMod.Settings settings = _mod.ReadSettings();
        NeverIdleMod.Available available = _mod.ReadAvailable();

        _enabled.ButtonPressed = settings.Enabled;
        _skill.Clear();
        int skillIndex = 0;
        for (int i = 0; i < available.Skills.Count; i++)
        {
            NeverIdleMod.SkillOption option = available.Skills[i];
            _skill.AddItem(option.Name);
            if (string.Equals(option.Id, settings.SkillId, StringComparison.OrdinalIgnoreCase))
                skillIndex = i;
        }

        if (available.Skills.Count == 0)
        {
            _status.Text = "Open a character once so Never Idle can list activities.";
            return;
        }

        _skill.Selected = skillIndex;
        _selected = available.Skills[skillIndex];
        FillActivities(settings.ActivityId);
    }

    void OnSkillChanged()
    {
        NeverIdleMod.Available available = _mod.ReadAvailable();
        int index = Math.Clamp(_skill.Selected, 0, available.Skills.Count - 1);
        _selected = available.Skills[index];
        FillActivities("");
    }

    void FillActivities(string selectedId)
    {
        _activity.Clear();
        if (_selected == null) return;

        int index = 0;
        for (int i = 0; i < _selected.Activities.Count; i++)
        {
            NeverIdleMod.ActivityOption activity = _selected.Activities[i];
            _activity.AddItem(activity.Name);
            if (string.Equals(activity.Id, selectedId, StringComparison.OrdinalIgnoreCase))
                index = i;
        }
        if (_selected.Activities.Count > 0) _activity.Selected = index;
    }

    void Save()
    {
        if (_selected == null) return;

        var settings = new NeverIdleMod.Settings
        {
            Enabled = _enabled.ButtonPressed,
            SkillId = _selected.Id,
            ActivityId = ""
        };
        if (_selected.Activities.Count > 0)
        {
            int index = Math.Clamp(_activity.Selected, 0, _selected.Activities.Count - 1);
            settings.ActivityId = _selected.Activities[index].Id;
        }

        _mod.SaveSettings(settings);
        _status.Text = "Saved.";
    }
}
