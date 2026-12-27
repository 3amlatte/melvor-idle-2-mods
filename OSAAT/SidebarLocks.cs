using System.Reflection;
using GamesByMalcs.Melvor2.CustomControls;
using GamesByMalcs.Melvor2.GameMenus.Pages;
using Godot;

namespace OSAAT;

/// <summary>
/// Greys out and locks every skill button that is not the current OSAAT skill. Works with
/// both the new sidebar (SkillNavigationButton) and the Legacy Sidebar buttons.
/// </summary>
internal sealed class SidebarLocks
{
    const string CopyNode = "OsaatCopy";
    const string BlurNode = "OsaatBlur";
    const string GlowNode = "OsaatGlow";

    static readonly Color LockedTint = new(0.48f, 0.48f, 0.48f, 0.85f);

    readonly SceneTree _tree;
    readonly Dictionary<Type, PropertyInfo?> _optionProps = new();
    readonly Dictionary<Type, PropertyInfo?> _entityProps = new();
    readonly Dictionary<ulong, Applied> _applied = new();

    sealed record Applied(bool Locked, bool Active, bool Done, bool CombatPage);

    public SidebarLocks(SceneTree tree)
    {
        _tree = tree;
    }

    public void Apply(SkillBook book, OsaatState state)
    {
        bool training = string.Equals(state.Phase, OsaatPhase.Training, StringComparison.OrdinalIgnoreCase);
        string activeId = training ? state.ActiveSkill : "";
        SkillInfo? active = book.ById(activeId);
        string activeLocal = active?.LocalId ?? "";
        bool combatAvailable = training && SkillBook.IsCombatSkill(activeLocal);
        bool finished = string.Equals(state.Phase, OsaatPhase.Complete, StringComparison.OrdinalIgnoreCase);

        Walk(_tree.Root, book, activeId, combatAvailable, finished);
    }

    public void Clear()
    {
        foreach (Node node in _tree.Root.FindChildren("*", "", true, false))
        {
            if (node.Name != CopyNode && node.Name != BlurNode && node.Name != GlowNode) continue;
            try
            {
                if (node is CanvasItem item) item.Visible = false;
                node.QueueFree();
            }
            catch { }
        }
        _applied.Clear();
    }

    void Walk(Node node, SkillBook book, string activeSkillId, bool combatAvailable, bool finished)
    {
        if (node.Name == "OSAATLayer") return;

        if (node is SkillNavigationButton || node is LegacySkillNavigationButton)
        {
            string? skillId = SkillIdOf(node);
            SkillInfo? info = skillId != null ? book.ById(skillId) : null;
            if (info != null && node is Control control)
            {
                bool active = string.Equals(skillId, activeSkillId, StringComparison.OrdinalIgnoreCase);
                bool done = info.IsAt99;
                bool locked = !(active || done);
                ApplyButton(control, locked, active, done && !active, false);
            }
        }
        else if (node is CombatNavigationButton && node is Control combatButton)
        {
            bool locked = !(combatAvailable || finished);
            ApplyButton(combatButton, locked, false, false, true);
        }

        foreach (Node child in node.GetChildren())
            Walk(child, book, activeSkillId, combatAvailable, finished);
    }

    void ApplyButton(Control button, bool locked, bool active, bool done, bool combatPage)
    {
        ulong id = button.GetInstanceId();
        var desired = new Applied(locked, active, done, combatPage);

        if (_applied.TryGetValue(id, out Applied? last) && last == desired)
        {
            // The game occasionally re-enables buttons when requirements refresh; reassert.
            SetDisabled(button, locked);
            button.Modulate = locked ? LockedTint : Colors.White;
            return;
        }

        // Unlocked skills simply keep their normal full-colour look; no glow or
        // border bubble is added around the active or completed skill.
        Panel? glow = button.GetNodeOrNull<Panel>(GlowNode);
        glow?.QueueFree();

        SetDisabled(button, locked);
        // Keep the icon visible but clearly greyed out and dimmed instead of
        // covering it with a screen-space blur that could render blank.
        button.Modulate = locked ? LockedTint : Colors.White;

        _applied[id] = desired;
    }

    static void SetDisabled(Control button, bool disabled)
    {
        if (button is IBaseButton custom) custom.Disabled = disabled;
        else if (button is BaseButton native) native.Disabled = disabled;
    }

    string? SkillIdOf(Node button)
    {
        try
        {
            PropertyInfo? optionProp = null;
            for (Type? type = button.GetType(); type != null; type = type.BaseType)
            {
                if (!_optionProps.TryGetValue(type, out optionProp))
                {
                    optionProp = type.GetProperty("NavigationOption",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                    _optionProps[type] = optionProp;
                }
                if (optionProp != null) break;
            }
            object? option = optionProp?.GetValue(button);
            if (option == null) return null;

            Type optionType = option.GetType();
            if (!_entityProps.TryGetValue(optionType, out PropertyInfo? entityProp))
            {
                entityProp = optionType.GetProperty("Entity", BindingFlags.Instance | BindingFlags.Public);
                _entityProps[optionType] = entityProp;
            }
            return (entityProp?.GetValue(option) as GamesByMalcs.Melvor2.Data.INamespacedObject)?.Id;
        }
        catch
        {
            return null;
        }
    }
}
