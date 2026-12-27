using System.Reflection;
using GamesByMalcs.Melvor2.MainMenu;
using Godot;

namespace OSAAT;

/// <summary>
/// Adds an OSAAT card to the "Create Character" gamemode selection screen, beside
/// the standard mode. Clicking Select on the card starts a new OSAAT save.
/// </summary>
internal static class GameModeCard
{
    public const int ModeId = 1001;
    const string PanelName = "OSAATGamemodePanel";
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    const string RulesPlain =
        "• Only one skill can be trained at a time.\n" +
        "• Pick the first skill. When it reaches 99, pick the next.\n" +
        "• Everything sells to the shop for 2.5x the normal price.\n" +
        "• Skilling materials are stocked in the shop to help with early upgrades.";

    static bool s_failedLogged;
    static bool s_iconFailedLogged;
    static Texture2D? s_icon;

    public static void TryInject(Node root, string modDirectory, Action<string> log)
    {
        try
        {
            GamemodeSelectionView? view = FindView(root);
            if (view == null || !view.IsVisibleInTree()) return;

            Dictionary<int, GamemodePanelView>? panels = GetFieldOrProperty<Dictionary<int, GamemodePanelView>>(view, "GamemodePanels");
            if (panels == null) return;
            if (panels.ContainsKey(ModeId))
            {
                GamemodePanelView? existing = panels[ModeId];
                if (existing != null && GodotObject.IsInstanceValid(existing) && existing.IsInsideTree()) return;
                panels.Remove(ModeId);
            }
            if (!panels.ContainsKey(0)) return;

            HBoxContainer? container = GetFieldOrProperty<HBoxContainer>(view, "GamemodesContainer");
            PackedScene? scene = GetFieldOrProperty<PackedScene>(view, "GamemodePanelScene");
            if (container == null || scene == null) return;

            foreach (Node child in container.GetChildren().ToList())
            {
                if (child.Name == PanelName) child.QueueFree();
            }

            GamemodePanelView panel = scene.Instantiate<GamemodePanelView>(PackedScene.GenEditState.Disabled);
            panel.Name = PanelName;
            Customize(panel, modDirectory, log);
            container.AddChild(panel);
            panels[ModeId] = panel;
            EqualizeCardHeights(container);
            panel.SelectButton.Pressed += () =>
            {
                if (panel.SkipOnboardingCheckBox != null)
                    panel.SkipOnboardingCheckBox.ButtonPressed = true;
                Select(view, log);
            };
            log("OSAAT gamemode card added to character creation.");
        }
        catch (Exception e)
        {
            if (!s_failedLogged)
            {
                s_failedLogged = true;
                log($"Could not add the OSAAT gamemode card: {e.GetType().Name}: {e.Message}");
            }
        }
    }

    static void EqualizeCardHeights(HBoxContainer container)
    {
        // Make Standard, OSAAT and the Coming Soon cards stretch to the same height
        // as the tallest card in the row.
        container.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        foreach (Control child in ControlsOf(container))
            child.SizeFlagsVertical = Control.SizeFlags.ExpandFill;

        if (container.GetParent() is HBoxContainer outer)
        {
            outer.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
            foreach (Control sibling in ControlsOf(outer))
            {
                if (ReferenceEquals(sibling, container)) continue;
                sibling.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
                if (sibling is BoxContainer siblingBox)
                {
                    foreach (Control grandChild in ControlsOf(siblingBox))
                        grandChild.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
                }
            }
        }
    }

    static IEnumerable<Control> ControlsOf(Node node)
    {
        foreach (Node child in node.GetChildren())
            if (child is Control control) yield return control;
    }

    static void Select(GamemodeSelectionView view, Action<string> log)
    {
        try
        {
            MethodInfo? select = typeof(GamemodeSelectionView).GetMethod("SelectButtonPressedHandler", Private);
            if (select == null)
            {
                log("OSAAT gamemode select handler was not found.");
                return;
            }
            select.Invoke(view, new object[] { ModeId });
        }
        catch (Exception e)
        {
            log($"Could not select OSAAT gamemode: {e.InnerException?.Message ?? e.Message}");
        }
    }

    static void Customize(GamemodePanelView panel, string modDirectory, Action<string> log)
    {
        // This mode always replaces the normal tutorial: OSAAT supplies its own lock and unlock flow.
        try
        {
            CheckBox? skip = panel.SkipOnboardingCheckBox;
            if (skip != null)
            {
                // Keep the row in the layout (fully transparent) so the card's content
                // height matches Standard Mode and both green Select buttons line up
                // exactly. Hiding it shortens this card and lifts its button by one row.
                // Onboarding is skipped by default for every OSAAT character.
                skip.ButtonPressed = true;
                skip.Disabled = true;
                skip.FocusMode = Control.FocusModeEnum.None;
                skip.MouseFilter = Control.MouseFilterEnum.Ignore;
                skip.Modulate = new Color(1, 1, 1, 0);
            }
            if (panel.SelectButton != null) panel.SelectButton.Text = "Select";
        }
        catch (Exception e)
        {
            log("OSAAT card setup warning: " + e.Message);
        }

        CustomizeNode(panel, LoadIcon(modDirectory, log), log);
    }

    static Texture2D? LoadIcon(string modDirectory, Action<string> log)
    {
        if (s_icon != null && GodotObject.IsInstanceValid(s_icon)) return s_icon;
        try
        {
            string path = Path.Combine(modDirectory, "art", "save-icon.png");
            if (!File.Exists(path)) return null;
            Image? image = Image.LoadFromFile(path);
            if (image == null) return null;
            s_icon = ImageTexture.CreateFromImage(image);
            return s_icon;
        }
        catch (Exception e)
        {
            if (!s_iconFailedLogged)
            {
                s_iconFailedLogged = true;
                log("OSAAT card icon could not be loaded: " + e.Message);
            }
            return null;
        }
    }

    static void CustomizeNode(Node node, Texture2D? icon, Action<string> log)
    {
        // The only RichTextLabel in the card lives inside SelectButton and is hidden;
        // the visible rules use the card's Label, so leave embedded rich text alone.
        if (node is TextureRect rect && icon != null)
        {
            // The card's top-left mode icon is a TextureRect using the Combat icon.
            // Keep its original 64x64 footprint; IgnoreSize needs an explicit minimum
            // size or the HBox collapses the control to zero width.
            Vector2 iconSize = rect.CustomMinimumSize;
            if (iconSize.X <= 0 || iconSize.Y <= 0)
            {
                Vector2 native = rect.Texture?.GetSize() ?? Vector2.Zero;
                iconSize = native.X > 0 && native.Y > 0 ? native : new Vector2(64, 64);
            }
            rect.CustomMinimumSize = iconSize;
            rect.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
            rect.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
            rect.Texture = icon;
        }
        if (node is Label label)
        {
            string text = label.Text ?? "";
            if (text.Contains("Standard Mode", StringComparison.OrdinalIgnoreCase))
            {
                label.Text = "OSAAT";
            }
            else if (text.Contains("intended way", StringComparison.OrdinalIgnoreCase))
            {
                label.Text = "One Skill at a Time";
            }
            else if (text.Contains("Gamemode Rules", StringComparison.OrdinalIgnoreCase))
            {
                label.Text = "OSAAT Rules";
            }
            else if (text.Contains("Coming Soon", StringComparison.OrdinalIgnoreCase))
            {
                log($"OSAAT card label was: {Shorten(text)}");
                label.Text = RulesPlain;
                // Keep the rules inside the same 400px-wide card as the other modes.
                // Without wrapping, the longest rule line makes this card 100px wider,
                // which also makes its Select button wider and misaligned.
                label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                label.CustomMinimumSize = new Vector2(0, label.CustomMinimumSize.Y);
            }
            else if (!string.IsNullOrWhiteSpace(text))
            {
                log($"OSAAT card label kept: {Shorten(text)}");
            }
        }

        foreach (Node child in node.GetChildren())
            CustomizeNode(child, icon, log);
    }

    static GamemodeSelectionView? FindView(Node root)
    {
        if (root is GamemodeSelectionView view) return view;
        foreach (Node child in root.GetChildren())
        {
            GamemodeSelectionView? found = FindView(child);
            if (found != null) return found;
        }
        return null;
    }

    static T? GetFieldOrProperty<T>(object target, string name) where T : class
    {
        Type type = target.GetType();
        for (Type? t = type; t != null; t = t.BaseType)
        {
            PropertyInfo? prop = t.GetProperty(name, AnyInstance | BindingFlags.DeclaredOnly);
            if (prop != null) return prop.GetValue(target) as T;
            FieldInfo? field = t.GetField(name, Private | BindingFlags.DeclaredOnly);
            if (field != null) return field.GetValue(target) as T;
            field = t.GetField($"<{name}>k__BackingField", Private | BindingFlags.DeclaredOnly);
            if (field != null) return field.GetValue(target) as T;
        }
        return null;
    }

    static string Shorten(string text)
    {
        text = text.Replace("\r", " ").Replace("\n", " ");
        return text.Length <= 120 ? text : text[..117] + "...";
    }
}
