using System.Reflection;
using System.Text.Json;
using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Components.CombatEffects;
using GamesByMalcs.Melvor2.Components.Experience;
using GamesByMalcs.Melvor2.Components.Pets;
using GamesByMalcs.Melvor2.Components.PetsCompletion;
using GamesByMalcs.Melvor2.Conditions;
using GamesByMalcs.Melvor2.Core;
using GamesByMalcs.Melvor2.Data;
using GamesByMalcs.Melvor2.Data.Currencies;
using GamesByMalcs.Melvor2.Entities;
using GamesByMalcs.Melvor2.Entities.Astrology;
using GamesByMalcs.Melvor2.GameMenus;
using GamesByMalcs.Melvor2.Localization;
using GamesByMalcs.Melvor2.Modifiers;
using GamesByMalcs.Melvor2.Random;
using Godot;
using MelvorModLoader;

namespace BetterAstrology;

/// <summary>
/// Astrology quality-of-life: configurable knowledge/XP multipliers, next-unlock ETA,
/// and a needs-attention marker on constellations with a node ready to unlock.
/// </summary>
public sealed class BetterAstrologyMod : IMod
{
    sealed class Source(string name) : INamedObject
    {
        public ILocalizedString DisplayName { get; } = new LocalizedString(name);
    }

    static readonly Source KnowledgeSource = new("Better Astrology: knowledge multiplier");
    static readonly Source XpSource = new("Better Astrology: XP multiplier");
    static readonly Source ShootyPetSource = new("Better Astrology: Shooty pet bonus");

    static readonly FieldInfo? s_minorThresholds = typeof(AstrologyConstellation)
        .GetField("_minorNodeUnlockKnowledge", BindingFlags.Instance | BindingFlags.NonPublic);

    static readonly PropertyInfo? s_unlockedMinorNodes = typeof(ActiveAstrologyConstellation)
        .GetProperty("UnlockedMinorNodes", BindingFlags.Instance | BindingFlags.NonPublic);

    static readonly PropertyInfo? s_unlockedMajorNodes = typeof(ActiveAstrologyConstellation)
        .GetProperty("UnlockedMajorNodes", BindingFlags.Instance | BindingFlags.NonPublic);

    static readonly MethodInfo s_sightingBase =
        typeof(AstrologyItemEvent).GetProperty("BaseQuantity")!.GetSetMethod(true)!;
    static readonly MethodInfo s_sightingScaling =
        typeof(AstrologyItemEvent).GetProperty("LevelScalingQuantity")!.GetSetMethod(true)!;

    static readonly Dictionary<string, (int Base, int Scaling)> s_sightingOriginals = new();

    ModContext _ctx = null!;
    Settings _settings = new();
    string _settingsPath = "";
    DateTime _settingsStamp;
    Game? _game;
    Game? _earlyGame;
    AstrologyEntity? _astrology;
    AstrologyActionComponent? _subscribedAction;
    AstrologyActiveView? _astrologyView;
    ModifierSystem? _mods;
    ModifierValues? _knowledgeValues;
    ModifierValues? _xpValues;
    ModifierValues? _shootyPetValues;
    ActivePet? _shootyActivePet;
    int _frame;
    bool _modViewerInstalled;
    bool _petIconLoaded;
    bool _headerDiagLogged;

    SettingsWindow? _window;
    Button? _headerColour;
    PopupPanel? _headerColourMenu;
    Button? _headerSettings;
    Control? _headerRoot;
    CheckBox? _headerCheck;
    Control? _headerFrame;
    bool _headerAligned;
    Texture2D? _exclamation;
    Texture2D? _petIcon;
    Texture2D? _customPetTexture;
    Texture2D? _shootyDefaultIcon;
    Pet? _shootyPet;
    TextureRect? _panelPet;
    Label? _panelEta;
    CurrentConstellationView? _panelView;
    readonly List<SelectConstellationView> _selectViews = new();
    readonly List<(SelectConstellationView View, TextureRect Badge)> _badges = new();

    public void OnLoad(ModContext ctx)
    {
        _ctx = ctx;
        try
        {
            if (ctx.Tree.Root.GetNodeOrNull("BetterAstrologyLoaded") == null)
            {
                ctx.Tree.Root.AddChild(new Node { Name = "BetterAstrologyLoaded" });
            }
        }
        catch { }
        _settingsPath = Path.Combine(ctx.Directory, "settings.json");
        _settings = Settings.Load(_settingsPath, ctx.Log);
        _settingsStamp = File.GetLastWriteTimeUtc(_settingsPath);
        ctx.Log($"Settings loaded (constellation colour {_settings.ConstellationColour}).");

        string modsFolder = Directory.GetParent(ctx.Directory)?.FullName ?? "";
        _modViewerInstalled = File.Exists(Path.Combine(modsFolder, "ModViewer", "ModViewer.dll"));

        try { _exclamation = GD.Load<Texture2D>("res://Assets/ExclamationMark.png"); }
        catch { _exclamation = null; }
        if (_exclamation == null)
            _ctx.Log("The Farming needs-attention icon could not be loaded; constellation markers are off.");

        _window = new SettingsWindow(ctx, modsFolder, () => _settings, SaveSettings, ctx.Log);

        ctx.Tree.NodeAdded += OnNodeAdded;
        ctx.Frame += OnFrame;
        ctx.Frame += SubscribeSaveLoaded;
        ctx.Log(_modViewerInstalled
            ? "Loaded. Settings are in Mod Viewer, or use the gear next to Show Star Minimaps."
            : "Loaded. Use the gear next to Show Star Minimaps for settings.");
    }

    void OnNodeAdded(Node node)
    {
        if (node is GameView) TryBind();
        if (node is AstrologyActiveView astrologyView)
        {
            _astrologyView = astrologyView;
            Callable.From(() => AttachHeaderControls(astrologyView)).CallDeferred();
        }
        if (node is SelectConstellationView view)
            Callable.From(() => AddBadge(view)).CallDeferred();
        if (node is CurrentConstellationView current)
            Callable.From(() => SetupCurrentConstellation(current)).CallDeferred();
    }

    void SetupCurrentConstellation(CurrentConstellationView view)
    {
        if (!GodotObject.IsInstanceValid(view)) return;
        WidenPanel(view);
        AddResetButton(view);
        AddPanelEta(view);
        ApplyConstellationColour(view);
        RenameKnowledgeLabel(view);
    }

    static void RenameKnowledgeLabel(Node node)
    {
        if (node is Label label && label.Text == "Current Knowledge")
            label.Text = "Knowledge";

        foreach (Node child in node.GetChildren())
            RenameKnowledgeLabel(child);
    }

    void WidenPanel(CurrentConstellationView view)
    {
        if (view.HasMeta("better_astrology_widened")) return;

        try
        {
            VBoxContainer? info = Accessors.InfoContainerOf(view);
            if (info == null) return;

            foreach (Node child in info.GetChildren())
            {
                if (child is SelectConstellationView) continue;

                if (child is PanelContainer panel)
                {
                    Vector2 min = panel.CustomMinimumSize;
                    panel.CustomMinimumSize = new Vector2(400, min.Y);
                }
                else if (child is ScrollContainer scroll)
                {
                    Vector2 min = scroll.CustomMinimumSize;
                    scroll.CustomMinimumSize = new Vector2(400, min.Y);
                }
            }

            view.SetMeta("better_astrology_widened", true);
        }
        catch (Exception e)
        {
            _ctx.Log($"Could not widen the Astrology panel: {e.GetType().Name}: {e.Message}");
        }
    }

    void AddResetButton(CurrentConstellationView view)
    {
        if (view.HasMeta("better_astrology_reset")) return;

        try
        {
            Node? majorButton = FindFirst(view, "MajorNodeButton", "MajorNodesButton");
            Node? minorButton = FindFirst(view, "MinorNodeButton", "MinorNodesButton");
            Node? row = minorButton?.GetParent() ?? majorButton?.GetParent();
            if (row == null)
            {
                _ctx.Log("Could not find the Major/Minor Nodes row to add the reset button.");
                return;
            }

            var button = new Button
            {
                Name = "BetterAstrologyResetNodes",
                Text = "Reset",
                TooltipText = "Reset all unlocked minor nodes in this constellation",
                CustomMinimumSize = new Vector2(64, 28),
                FocusMode = Control.FocusModeEnum.None,
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd
            };
            button.AddThemeFontSizeOverride("font_size", 11);
            StyleLikeDefaultButton(button, view);
            button.Pressed += () => ResetNodes(view);
            row.AddChild(button);

            if (majorButton is BaseButton major) major.Pressed += () => UpdateResetButton(view);
            if (minorButton is BaseButton minor) minor.Pressed += () => UpdateResetButton(view);

            view.SetMeta("better_astrology_reset", true);
            UpdateResetButton(view);
            _ctx.Log($"Added a node reset button beside the Major/Minor tabs ({row.Name}).");
        }
        catch (Exception e)
        {
            _ctx.Log($"Could not add the Astrology reset button: {e.GetType().Name}: {e.Message}");
        }
    }

    static Node? FindFirst(Node root, params string[] names)
    {
        foreach (string name in names)
        {
            Node? found = root.FindChild(name, true, false);
            if (found != null) return found;
        }
        return null;
    }

    void StyleLikeDefaultButton(Button button, CurrentConstellationView view)
    {
        try
        {
            Button? reference = FindFirst(
                view, "SelectConstellationButton", "ChangeConstellationButton",
                "ConstellationSelectButton") as Button;

            if (reference != null)
            {
                button.ThemeTypeVariation = reference.ThemeTypeVariation;
                button.AddThemeColorOverride("font_color", reference.GetThemeColor("font_color"));
                button.AddThemeColorOverride("font_hover_color", reference.GetThemeColor("font_hover_color"));
                button.AddThemeColorOverride("font_pressed_color", reference.GetThemeColor("font_pressed_color"));
                button.AddThemeColorOverride("font_disabled_color", reference.GetThemeColor("font_disabled_color"));
            }
            else
            {
                button.ThemeTypeVariation = "TexturedButton4x";
            }

            foreach (string state in new[] { "normal", "hover", "pressed", "disabled", "focus" })
            {
                StyleBox? style = reference?.GetThemeStylebox(state);
                if (style != null)
                    button.AddThemeStyleboxOverride(state, style);
            }
        }
        catch (Exception e)
        {
            _ctx.Log("Could not style the Astrology reset button: " + e.Message);
        }
    }

    void UpdateResetButton(CurrentConstellationView? view)
    {
        if (view == null || !GodotObject.IsInstanceValid(view)) return;

        Button? button = view.FindChild("BetterAstrologyResetNodes", true, false) as Button;
        if (button == null || !GodotObject.IsInstanceValid(button)) return;

        CanvasItem? majorMain = FindFirst(view, "MajorNodeMainContainer", "MajorNodesMainContainer")
            as CanvasItem;
        CanvasItem? minorMain = FindFirst(view, "MinorNodeMainContainer", "MinorNodesMainContainer")
            as CanvasItem;
        bool major = majorMain != null && GodotObject.IsInstanceValid(majorMain) && majorMain.Visible;
        bool minor = minorMain != null && GodotObject.IsInstanceValid(minorMain) && minorMain.Visible;

        button.Visible = major || minor;
        button.Text = "Reset";
        button.TooltipText = major
            ? "Reset all unlocked major nodes in this constellation"
            : "Reset all unlocked minor nodes in this constellation";
    }

    void ResetNodes(CurrentConstellationView view)
    {
        if (GameAccess.IsComputingOffline || _mods == null) return;

        CanvasItem? majorMain = FindFirst(view, "MajorNodeMainContainer", "MajorNodesMainContainer")
            as CanvasItem;
        CanvasItem? minorMain = FindFirst(view, "MinorNodeMainContainer", "MinorNodesMainContainer")
            as CanvasItem;
        bool major = majorMain != null && GodotObject.IsInstanceValid(majorMain) && majorMain.Visible;
        bool minor = !major && minorMain != null && GodotObject.IsInstanceValid(minorMain) && minorMain.Visible;
        if (!major && !minor) return;

        try
        {
            ActiveAstrologyConstellation? constellation;
            try { constellation = Accessors.ConstellationOf(view); }
            catch { constellation = null; }
            if (constellation == null) return;

            PropertyInfo? property = major ? s_unlockedMajorNodes : s_unlockedMinorNodes;
            if (property?.GetValue(constellation) is not HashSet<AstrologyNode> unlocked ||
                unlocked.Count == 0)
                return;

            int count = unlocked.Count;
            foreach (AstrologyNode node in unlocked)
                _mods.Remove(constellation.Constellation, node.Bonuses);

            unlocked.Clear();

            if (minor && constellation.Constellation.PerMinorNodeBonuses != null)
                _mods.Remove(constellation.Constellation, constellation.Constellation.PerMinorNodeBonuses);

            // Force a UI refresh even when the available count recomputes to the same value.
            Accessors.SetAvailableMinorNodeCount(constellation, 0);
            Accessors.SetAvailableMajorNodeCount(constellation, 0);
            view.Update();
            RefreshNodeViews(view);
            ApplySharedNodePoints();
            UpdateResetButton(view);

            _ctx.Log($"Reset {count} { (major ? "major" : "minor") } node(s) for " +
                     $"{constellation.Constellation.DisplayName.Text}.");
        }
        catch (Exception e)
        {
            _ctx.Log($"Could not reset Astrology nodes: {e.GetType().Name}: {e.Message}");
        }
    }

    static void RefreshNodeViews(Node node)
    {
        if (node is MinorNodeView minor) minor.Update();
        if (node is MajorNodeView major) major.Update();

        foreach (Node child in node.GetChildren())
            RefreshNodeViews(child);
    }

    void AddPanelEta(CurrentConstellationView view)
    {
        if (view.HasMeta("better_astrology_eta")) return;

        try
        {
            Node? nextMinor = view.FindChild("NextMinorNodeCost", true, false);
            if (nextMinor?.GetParent() is not VBoxContainer column) return;

            var etaRow = new HBoxContainer { Name = "BetterAstrologyEtaRow" };
            etaRow.AddThemeConstantOverride("separation", 4);

            _panelPet = new TextureRect
            {
                Texture = _petIcon,
                Visible = _petIcon != null,
                CustomMinimumSize = new Vector2(14, 14),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            etaRow.AddChild(_panelPet);

            _panelEta = new Label
            {
                Name = "BetterAstrologyEta",
                Text = "",
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            };
            _panelEta.AddThemeFontSizeOverride("font_size", 11);
            _panelEta.AddThemeColorOverride("font_color", new Color(0.86f, 0.78f, 0.56f));
            etaRow.AddChild(_panelEta);

            column.AddChild(etaRow);
            view.SetMeta("better_astrology_eta", etaRow);
            _panelView = view;
            UpdatePanelEta();
        }
        catch (Exception e)
        {
            _ctx.Log($"Could not add the Astrology ETA line: {e.GetType().Name}: {e.Message}");
        }
    }

    static Color ConstellationTint(string name) => name switch
    {
        "Blue" => new Color(0.55f, 0.78f, 1.00f),
        "Purple" => new Color(0.78f, 0.60f, 1.00f),
        "Green" => new Color(0.60f, 1.00f, 0.70f),
        "Red" => new Color(1.00f, 0.55f, 0.55f),
        "White" => Colors.White,
        "Original" => Colors.White,
        _ => new Color(1.00f, 0.88f, 0.62f),
    };

    static ConstellationMiniMapView? FindMiniMap(Node node)
    {
        foreach (Node child in node.GetChildren())
        {
            if (child is ConstellationMiniMapView miniMap) return miniMap;
            ConstellationMiniMapView? found = FindMiniMap(child);
            if (found != null) return found;
        }
        return null;
    }

    void ApplyConstellationColour(SelectConstellationView view)
    {
        if (!GodotObject.IsInstanceValid(view)) return;
        ConstellationMiniMapView? miniMap = FindMiniMap(view);
        if (miniMap != null)
            miniMap.Modulate = ConstellationTint(_settings.ConstellationColour);
    }

    void ApplyConstellationColour(CurrentConstellationView view)
    {
        if (!GodotObject.IsInstanceValid(view)) return;
        Node? stars = view.FindChild("ConstellationStarContainer", true, false);
        if (stars is CanvasItem canvasItem)
            canvasItem.Modulate = ConstellationTint(_settings.ConstellationColour);
    }

    void ApplyAllConstellationColours()
    {
        for (int i = _selectViews.Count - 1; i >= 0; i--)
        {
            SelectConstellationView view = _selectViews[i];
            if (!GodotObject.IsInstanceValid(view))
            {
                _selectViews.RemoveAt(i);
                continue;
            }
            ApplyConstellationColour(view);
        }

        if (_panelView != null)
            ApplyConstellationColour(_panelView);
    }

    void SubscribeSaveLoaded()
    {
        Game? game = GameAccess.CurrentGame;
        if (game == null || ReferenceEquals(game, _earlyGame)) return;

        try { if (_earlyGame != null) _earlyGame.SaveLoaded -= OnGameSaveLoaded; } catch { }
        _earlyGame = game;
        try { game.SaveLoaded += OnGameSaveLoaded; } catch { }
    }

    void OnGameSaveLoaded(object? sender, EventArgs e)
    {
        // Apply the multipliers before load-time offline ticks so offline study uses them.
        _game = null;
        TryBind();
    }

    static CheckBox? FindCheckBox(Node node, string text)
    {
        if (node is CheckBox check && check.Text.Contains(text)) return check;

        foreach (Node child in node.GetChildren())
        {
            CheckBox? found = FindCheckBox(child, text);
            if (found != null) return found;
        }

        return null;
    }

    void AttachHeaderControls(AstrologyActiveView view)
    {
        if (!GodotObject.IsInstanceValid(view)) return;
        if (_headerRoot != null && GodotObject.IsInstanceValid(_headerRoot) &&
            _headerColour != null && GodotObject.IsInstanceValid(_headerColour))
        {
            return;
        }

        if (_headerRoot != null && GodotObject.IsInstanceValid(_headerRoot))
            _headerRoot.QueueFree();
        _headerRoot = null;
        _headerColour = null;
        _headerColourMenu = null;
        _headerSettings = null;

        try
        {
            foreach (Node stale in _ctx.Tree.Root.FindChildren(
                         "BetterAstrologyHeaderControls", "", true, false))
            {
                stale.QueueFree();
            }
        }
        catch { }

        try { RemoveStaleHeaderButtons(_ctx.Tree.Root); }
        catch { }

        try
        {
            Vector2 viewport = _ctx.Tree.Root.Size;

            CheckBox? starCheck = FindCheckBox(view, "Show Star Minimaps");
            Node? parent = starCheck?.GetParent();
            if (starCheck == null || !GodotObject.IsInstanceValid(starCheck) ||
                parent is not Container container)
            {
                _ctx.Log("Could not find the Show Star Minimaps row; header controls are off.");
                return;
            }

            int index = starCheck.GetIndex();
            container.RemoveChild(starCheck);

            var pageRow = new HBoxContainer
            {
                Name = "BetterAstrologyMinimapRow",
                Alignment = BoxContainer.AlignmentMode.Center
            };
            pageRow.AddThemeConstantOverride("separation", 10);
            pageRow.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            container.AddChild(pageRow);
            container.MoveChild(pageRow, index);

            // Keep the checkbox in the same centred spot; add the controls to its right.
            pageRow.AddChild(new Control { CustomMinimumSize = new Vector2(58, 0) });
            pageRow.AddChild(starCheck);

            var controls = new Control
            {
                Name = "BetterAstrologyHeaderControls",
                MouseFilter = Control.MouseFilterEnum.Stop,
                CustomMinimumSize = new Vector2(58, 22),
                Size = new Vector2(58, 22)
            };
            pageRow.AddChild(controls);

            var row = new HBoxContainer
            {
                MouseFilter = Control.MouseFilterEnum.Stop,
                Alignment = BoxContainer.AlignmentMode.End
            };
            row.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            row.AddThemeConstantOverride("separation", 4);
            controls.AddChild(row);
            _headerRoot = controls;
            _headerCheck = null;
            _headerFrame = null;
            _headerAligned = true;
            _ctx.Log($"Astrology header controls tied to the Show Star Minimaps row " +
                     $"({container.Name}/{container.GetType().Name}).");

            _headerColour = new Button
            {
                CustomMinimumSize = new Vector2(38, 14),
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                FocusMode = Control.FocusModeEnum.None
            };
            _headerColour.Pressed += () =>
            {
                if (_headerColourMenu == null ||
                    !GodotObject.IsInstanceValid(_headerColourMenu)) return;
                Rect2 buttonRect = _headerColour.GetGlobalRect();
                float x = buttonRect.Position.X +
                          (buttonRect.Size.X - _headerColourMenu.Size.X) * 0.5f;
                Vector2 pos = new(x, buttonRect.Position.Y + buttonRect.Size.Y + 1);
                _headerColourMenu.Popup(
                    new Rect2I((Vector2I)pos, _headerColourMenu.Size));
            };
            _headerColour.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
            row.AddChild(_headerColour);

            _headerColourMenu = new PopupPanel { WrapControls = true, Transparent = true };
            var popupStyle = new StyleBoxFlat
            {
                BgColor = new Color(0, 0, 0, 0f)
            };
            popupStyle.SetBorderWidthAll(0);
            popupStyle.SetContentMarginAll(0);
            _headerColourMenu.AddThemeStyleboxOverride("panel", popupStyle);

            var swatchColumn = new VBoxContainer();
            swatchColumn.AddThemeConstantOverride("separation", 4);
            _headerColourMenu.AddChild(swatchColumn);

            foreach (string colour in SettingsWindow.Colours)
            {
                string selectedColour = colour;
                Color tint = ConstellationTint(colour);
                var swatch = new Button
                {
                    CustomMinimumSize = new Vector2(38, 18),
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                    FocusMode = Control.FocusModeEnum.None,
                    MouseDefaultCursorShape = Control.CursorShape.PointingHand
                };
                swatch.AddThemeStyleboxOverride("normal", SwatchBox(tint, 3));
                swatch.AddThemeStyleboxOverride("hover", SwatchBox(tint.Lightened(0.12f), 3));
                swatch.AddThemeStyleboxOverride("pressed", SwatchBox(tint.Lightened(0.18f), 3));
                swatch.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
                swatch.Pressed += () =>
                {
                    Settings settings = _settings;
                    settings.ConstellationColour = selectedColour;
                    SaveSettings(settings);
                    if (_headerColourMenu != null &&
                        GodotObject.IsInstanceValid(_headerColourMenu))
                    {
                        _headerColourMenu.Hide();
                    }
                };
                swatchColumn.AddChild(swatch);
            }
            _window!.AddOverlay(_headerColourMenu);
            Vector2 content = swatchColumn.GetCombinedMinimumSize();
            if (content.X > 0 && content.Y > 0)
            {
                var popupSize = new Vector2I((int)content.X, (int)content.Y);
                _headerColourMenu.MinSize = popupSize;
                _headerColourMenu.MaxSize = popupSize;
                _headerColourMenu.Size = popupSize;
            }
            else
            {
                _headerColourMenu.ResetSize();
            }

            _headerSettings = new Button
            {
                TooltipText = "Better Astrology settings",
                Flat = true,
                CustomMinimumSize = new Vector2(16, 16),
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                FocusMode = Control.FocusModeEnum.None,
                Modulate = new Color(1, 1, 1, 0.9f)
            };
            try
            {
                Texture2D? icon = GD.Load<Texture2D>("res://Assets/Icons/Settings_64.png");
                if (icon != null)
                {
                    Image image = icon.GetImage();
                    if (!image.IsEmpty())
                    {
                        image.Resize(14, 14, Image.Interpolation.Lanczos);
                        _headerSettings.Icon = ImageTexture.CreateFromImage(image);
                    }
                    else _headerSettings.Text = "⚙";
                }
                else _headerSettings.Text = "⚙";
            }
            catch
            {
                _headerSettings.Text = "⚙";
            }
            _headerSettings.Pressed += () =>
            {
                if (_window == null || _headerSettings == null) return;
                _window.ToggleUnder(_headerSettings.GetGlobalRect(),
                    _headerSettings.GetViewportRect().Size);
            };
            row.AddChild(_headerSettings);

            SyncHeaderColour();
            Callable.From(LogHeaderDiagnostics).CallDeferred();
        }
        catch (Exception e)
        {
            _ctx.Log($"Could not add the Astrology colour picker: {e.GetType().Name}: {e.Message}");
        }
    }

    void PinHeaderRow()
    {
        if (_headerRoot == null || !GodotObject.IsInstanceValid(_headerRoot)) return;

        // The Astrology page scroll transform can leak into the overlay; correct the
        // vertical offset every frame so the row stays at the same screen height.
        Vector2 screen = _headerRoot.GetScreenTransform().Origin;
        float dy = screen.Y - 145f;
        if (Math.Abs(dy) > 0.5f)
        {
            _headerRoot.OffsetTop -= dy;
            _headerRoot.OffsetBottom -= dy;
        }
    }

    static void RemoveStaleHeaderButtons(Node node)
    {
        if (node is Button button && button.TooltipText == "Better Astrology settings")
            button.QueueFree();

        foreach (Node child in node.GetChildren())
            RemoveStaleHeaderButtons(child);
    }

    static void CollectHeaderButtons(Node node, List<string> output)
    {
        if (node is Button button && button.TooltipText == "Better Astrology settings")
        {
            output.Add($"{button.GetGlobalRect()} " +
                       $"parent={button.GetParent()?.Name}/{button.GetParent()?.GetType().Name} " +
                       $"vis={button.IsVisibleInTree()}");
        }

        foreach (Node child in node.GetChildren())
            CollectHeaderButtons(child, output);
    }

    void LogHeaderDiagnostics()
    {
        if (_headerRoot == null || !GodotObject.IsInstanceValid(_headerRoot)) return;

        try
        {
            int count = 0;
            try
            {
                count = _ctx.Tree.Root.FindChildren(
                    "BetterAstrologyHeaderControls", "", true, false).Count;
            }
            catch { }

            string colour = _headerColour != null && GodotObject.IsInstanceValid(_headerColour)
                ? $"{_headerColour.GetGlobalRect()} / {_headerColour.GetScreenTransform().Origin}"
                : "n/a";

            var gears = new List<string>();
            try { CollectHeaderButtons(_ctx.Tree.Root, gears); }
            catch { }

            _ctx.Log($"Header overlay: count={count} row={_headerRoot.GetGlobalRect()} " +
                     $"screen={_headerRoot.GetScreenTransform().Origin} colour={colour} " +
                     $"gears={gears.Count} [{string.Join(" | ", gears)}] " +
                     $"parent={_headerRoot.GetParent()?.GetType().Name} " +
                     $"canvas={_headerRoot.GetViewport()?.CanvasTransform}. " +
                     $"Settings overlay: {_window?.LayerDebug}");
        }
        catch (Exception e)
        {
            _ctx.Log($"Header overlay diagnostic failed: {e.GetType().Name}: {e.Message}");
        }
    }

    void SyncHeaderColour()
    {
        if (_headerColour == null || !GodotObject.IsInstanceValid(_headerColour)) return;

        int index = Array.FindIndex(SettingsWindow.Colours, colour =>
            colour.Equals(_settings.ConstellationColour, StringComparison.OrdinalIgnoreCase));
        string name = index >= 0 ? SettingsWindow.Colours[index] : _settings.ConstellationColour;
        Color tint = ConstellationTint(name);

        _headerColour.AddThemeStyleboxOverride("normal", SwatchBox(tint));
        _headerColour.AddThemeStyleboxOverride("hover", SwatchBox(tint.Lightened(0.12f)));
        _headerColour.AddThemeStyleboxOverride("pressed", SwatchBox(tint.Lightened(0.18f)));
    }

    static StyleBoxFlat SwatchBox(Color color, int radius = 4)
    {
        var box = new StyleBoxFlat { BgColor = color };
        box.SetBorderWidthAll(0);
        box.SetContentMarginAll(0);
        box.SetCornerRadiusAll(radius);
        return box;
    }

    void OnFrame()
    {
        // Never touch the Astrology UI while the game is calculating offline progress.
        if (GameAccess.IsComputingOffline) return;

        // Close the standalone settings window as soon as Astrology is no longer on screen.
        if (_window is { Visible: true } &&
            (_astrologyView == null ||
             !GodotObject.IsInstanceValid(_astrologyView) ||
             !_astrologyView.IsVisibleInTree()))
        {
            _window.Hide();
        }

        if (_headerRoot != null && GodotObject.IsInstanceValid(_headerRoot) &&
            (_astrologyView == null ||
             !GodotObject.IsInstanceValid(_astrologyView) ||
             !_astrologyView.IsVisibleInTree()))
        {
            _headerRoot.Visible = false;
            if (_headerColourMenu != null &&
                GodotObject.IsInstanceValid(_headerColourMenu))
            {
                _headerColourMenu.Hide();
            }
        }

        if (!_headerAligned &&
            _headerRoot != null && GodotObject.IsInstanceValid(_headerRoot) &&
            _headerCheck != null && GodotObject.IsInstanceValid(_headerCheck) &&
            _astrologyView != null && GodotObject.IsInstanceValid(_astrologyView) &&
            _astrologyView.IsVisibleInTree())
        {
            float frameTop = _headerFrame != null && GodotObject.IsInstanceValid(_headerFrame)
                ? _headerFrame.GetGlobalRect().Position.Y
                : 0f;
            float checkY = _headerCheck.GetGlobalRect().Position.Y;
            if (checkY > frameTop + 30f)
            {
                _headerRoot.GlobalPosition =
                    new Vector2(_headerRoot.GlobalPosition.X, checkY + 18f);
                _headerAligned = true;
            }
        }

        if (++_frame % 30 != 0) return;   // twice a second
        TryBind();
        ReloadSettingsIfChanged();

        if (_astrologyView != null && !GodotObject.IsInstanceValid(_astrologyView))
            _astrologyView = null;

        bool astrologyVisible = _game is { IsSaveLoaded: true }
                                && _astrologyView != null
                                && _astrologyView.IsVisibleInTree();

        if (_headerRoot != null)
        {
            if (!GodotObject.IsInstanceValid(_headerRoot))
            {
                _headerRoot = null;
            }
            else if (_headerRoot != null)
            {
                _headerRoot.Visible = astrologyVisible;
            }
        }

        if (!astrologyVisible) return;

        UpdateResetButton(_panelView);

        if (!_headerDiagLogged)
        {
            _headerDiagLogged = true;
            LogHeaderDiagnostics();
        }

        UpdateBadges();
        UpdateSharedKnowledgeLabels();
        UpdatePanelEta();
        ApplySharedNodePoints();
    }

    double SharedKnowledgeTotal()
    {
        try
        {
            return _astrology?.Action.ActiveConstellations.Values.Sum(c => c.Knowledge) ?? 0;
        }
        catch { return 0; }
    }

    void UpdateSharedKnowledgeLabels()
    {
        double shared = SharedKnowledgeTotal();
        for (int i = _selectViews.Count - 1; i >= 0; i--)
        {
            SelectConstellationView view = _selectViews[i];
            if (!GodotObject.IsInstanceValid(view))
            {
                _selectViews.RemoveAt(i);
                continue;
            }

            try
            {
                DoubleLabel? label = Accessors.CurrentKnowledgeOf(view);
                if (label != null) label.Value = shared;
            }
            catch { }
        }
    }

    void TryBind()
    {
        // Stay completely out of the game while offline progress is being calculated.
        if (GameAccess.IsComputingOffline) return;

        Game? game = GameAccess.CurrentGame;
        if (game is not { IsSaveLoaded: true }) return;
        if (ReferenceEquals(game, _game)) return;

        DetachShootyPet();
        _game = game;
        _astrology = null;
        _mods = null;

        if (!game.Entities.TryGetObjectById("MelvorBase:Astrology", out GameEntity? entity) ||
            entity is not AstrologyEntity astrology)
        {
            _ctx.Log("The Astrology entity was not found; Better Astrology is inactive for this character.");
            return;
        }

        _astrology = astrology;
        _petIconLoaded = false;
        LoadPetIcon(astrology);
        SubscribeAstrologyEvents(astrology.Action);

        try
        {
            _mods = Accessors.ModifiersOf(game);
            // Keep these instances alive: the modifier system keys values by object identity,
            // so rebuilding them on every settings change would stack duplicate bonuses.
            _knowledgeValues = BuildKnowledgeValues(game);
            _xpValues = BuildXpValues(game);
            try { _shootyPetValues = BuildShootyPetValues(game); }
            catch (Exception e)
            {
                _ctx.Log($"Shooty pet bonus values could not be built: {e.GetType().Name}: {e.Message}");
            }
            BindShootyPet(astrology);
            ApplyModifiers();
            ApplySightingMultiplier();
            ApplyShootyBonus();
        }
        catch (Exception e)
        {
            _ctx.Log($"Could not apply Astrology modifiers: {e.GetType().Name}: {e.Message}");
        }
    }

    void SubscribeAstrologyEvents(AstrologyActionComponent action)
    {
        if (ReferenceEquals(_subscribedAction, action)) return;

        if (_subscribedAction != null)
        {
            try
            {
                _subscribedAction.ConstellationStudied -= OnConstellationStudied;
                _subscribedAction.MinorNodeUnlocked -= OnNodeUnlocked;
                _subscribedAction.MajorNodeUnlocked -= OnNodeUnlocked;
            }
            catch { }
        }

        _subscribedAction = action;
        action.ConstellationStudied += OnConstellationStudied;
        action.MinorNodeUnlocked += OnNodeUnlocked;
        action.MajorNodeUnlocked += OnNodeUnlocked;
    }

    void OnConstellationStudied(object? sender, ConstellationStudiedEventArgs e)
    {
        RollGoldDrop();
    }

    void OnNodeUnlocked(object? sender, NodeUnlockedEventArgs e)
    {
        ApplySharedNodePoints();
    }

    void RollGoldDrop()
    {
        if (GameAccess.IsComputingOffline) return;
        if (!_settings.GoldDrops || _astrology == null || _game == null) return;

        ActiveAstrologyConstellation? studied = _astrology.Action.StudiedConstellation;
        if (studied == null) return;

        int level = _astrology.Experience.Level;
        double targetPerHour = level <= 25 ? 15_000
            : level <= 50 ? 35_000
            : level <= 79 ? 55_000
            : 70_000;

        double intervalMs = Math.Max(1.0, studied.Stats.Interval.Value);
        double expectedPerTick = targetPerHour * intervalMs / 3_600_000.0;
        double chance = Math.Clamp(expectedPerTick / 100.0, 0.0, 1.0);
        if (!_astrology.Action.RNG.RollChance(chance)) return;

        if (!_game.Data.TryGetObject<Currency>("MelvorBase:GoldPieces", out Currency? gold) || gold == null)
            return;

        int amount = _astrology.Action.RNG.NextInclusiveInt32(50, 150);
        _astrology.Action.Wallet.AddQuantity(gold, amount);
    }

    void ApplySightingMultiplier()
    {
        if (_game == null) return;

        double multiplier = _settings.SightingMultiplierValue;
        int updated = 0;

        try
        {
            foreach (AstrologyItemEvent itemEvent in
                     _game.Data.GetDataRegistryOutput<AstrologyItemEvent>().GetAllObjects())
            {
                string id = itemEvent.Id;
                if (!s_sightingOriginals.TryGetValue(id, out var original))
                {
                    original = (itemEvent.BaseQuantity, itemEvent.LevelScalingQuantity);
                    s_sightingOriginals[id] = original;
                }

                int baseQuantity = Math.Max(1, (int)Math.Round(original.Base * multiplier));
                int scalingQuantity = Math.Max(0, (int)Math.Round(original.Scaling * multiplier));
                s_sightingBase.Invoke(itemEvent, new object[] { baseQuantity });
                s_sightingScaling.Invoke(itemEvent, new object[] { scalingQuantity });
                updated++;
            }

            _ctx.Log($"Sighting gain x{multiplier:0.##} applied to {updated} events.");
        }
        catch (Exception e)
        {
            _ctx.Log($"Could not apply the sighting multiplier: {e.GetType().Name}: {e.Message}");
        }
    }

    void ApplySharedNodePoints()
    {
        if (GameAccess.IsComputingOffline) return;
        if (_astrology == null) return;

        try
        {
            var constellations = _astrology.Action.ActiveConstellations.Values;
            int globalMinor = 0;
            int globalMajor = 0;

            foreach (ActiveAstrologyConstellation constellation in constellations)
                EnsureMinorThresholds(constellation.Constellation);

            foreach (ActiveAstrologyConstellation constellation in constellations)
            {
                int baseMinor = constellation.Constellation.ComputeAvailableMinorNodeCount(
                    constellation.Knowledge);
                globalMinor += Math.Max(0, baseMinor - constellation.MinorNodeUnlockCount);

                int perMajor = Math.Max(1, constellation.Constellation.MinorNodesPerMajorNode);
                int baseMajor = constellation.MinorNodeUnlockCount / perMajor;
                globalMajor += Math.Max(0, baseMajor - constellation.MajorNodeUnlockCount);
            }

            foreach (ActiveAstrologyConstellation constellation in constellations)
            {
                // The game's panel treats AvailableMinorNodeCount as an index into the
                // knowledge-threshold list, so it must never exceed that list's size.
                int maxMinor = constellation.Constellation.MinorNodeUnlockKnowledge.Count;
                int sharedMinor = Math.Min(
                    maxMinor, constellation.MinorNodeUnlockCount + globalMinor);
                Accessors.SetAvailableMinorNodeCount(constellation, sharedMinor);

                int perMajor = Math.Max(1, constellation.Constellation.MinorNodesPerMajorNode);
                int maxMajor = constellation.Constellation.MinorNodes.Count / perMajor;
                int sharedMajor = Math.Min(
                    maxMajor, constellation.MajorNodeUnlockCount + globalMajor);
                Accessors.SetAvailableMajorNodeCount(constellation, sharedMajor);
            }
        }
        catch (Exception e)
        {
            _ctx.Log($"Could not share Astrology node points: {e.GetType().Name}: {e.Message}");
        }
    }

    void EnsureMinorThresholds(AstrologyConstellation constellation)
    {
        try
        {
            if (s_minorThresholds?.GetValue(constellation) is not List<int> thresholds) return;

            int nodes = constellation.MinorNodes.Count;
            if (thresholds.Count == 0 || thresholds.Count >= nodes) return;

            int original = thresholds.Count;
            int last = thresholds[^1];
            for (int i = original; i < nodes; i++)
                thresholds.Add(last + (i - original + 1));

            _ctx.Log($"{constellation.DisplayName.Text}: added {nodes - original} minor-node thresholds " +
                     $"(the data has {nodes} nodes but only {original} thresholds).");
        }
        catch (Exception e)
        {
            _ctx.Log($"Could not extend minor-node thresholds for {constellation.Id}: {e.Message}");
        }
    }

    void ReloadPetIcon()
    {
        _petIconLoaded = false;
        _petIcon = null;
        if (_panelPet != null)
        {
            _panelPet.Texture = null;
            _panelPet.Visible = false;
        }
        if (_astrology != null) LoadPetIcon(_astrology);
    }

    void LoadPetIcon(AstrologyEntity astrology)
    {
        if (_petIconLoaded) return;

        try
        {
            Pet? shooty = astrology.Pets.Config.Pets.FirstOrDefault(pet => pet.LocalId == "Shooty");

            Texture2D? gameIcon = null;
            bool shootyGraphic = false;
            if (ResourceLoader.Exists("res://Assets/Pets/Shooty.png"))
            {
                try
                {
                    gameIcon = ResourceLoader.Load<Texture2D>("res://Assets/Pets/Shooty.png");
                    shootyGraphic = gameIcon != null;
                }
                catch { gameIcon = null; }
            }

            _customPetTexture = LoadPetArtTexture(_settings.EffectivePetArt);
            bool useCustom = _customPetTexture != null;

            if (shooty != null)
                ApplyPetIconOverride(shooty, useCustom);

            Texture2D? icon = useCustom ? _customPetTexture : gameIcon;
            if (icon == null && ResourceLoader.Exists("res://Assets/Icons/Astrology.png"))
            {
                try { icon = ResourceLoader.Load<Texture2D>("res://Assets/Icons/Astrology.png"); }
                catch { icon = null; }
            }

            _petIcon = icon;
            if (_panelPet != null)
            {
                _panelPet.Texture = icon;
                _panelPet.Visible = icon != null;
            }
            _petIconLoaded = true;

            _ctx.Log(shooty == null
                ? "Astrology pet data was not found; the ETA icon is hidden."
                : shootyGraphic
                    ? "Astrology pet graphic found (Shooty)."
                    : "Shooty is in the data, but its pet graphic is missing from this game build; using the Astrology icon instead.");
        }
        catch (Exception e)
        {
            _ctx.Log($"Could not read the Astrology pet icon yet: {e.GetType().Name}: {e.Message}");
        }
    }

    Texture2D? LoadPetArtTexture(string art)
    {
        if (art.Equals("Game", StringComparison.OrdinalIgnoreCase)) return null;

        string file = art.Equals("Storybook", StringComparison.OrdinalIgnoreCase)
            ? "pet-storybook.png"
            : "pet.png";
        string customPath = Path.Combine(_ctx.Directory, file);
        if (!File.Exists(customPath) && file == "pet-storybook.png")
            customPath = Path.Combine(_ctx.Directory, "pet.png");
        if (!File.Exists(customPath)) return null;

        try
        {
            Image image = Image.LoadFromFile(customPath);
            if (image.IsEmpty()) return null;
            _ctx.Log($"Loaded {Path.GetFileName(customPath)} for the Astrology pet icon.");
            return ImageTexture.CreateFromImage(image);
        }
        catch (Exception e)
        {
            _ctx.Log($"Custom pet art {file} could not be used: {e.GetType().Name}: {e.Message}");
            return null;
        }
    }

    void ApplyPetIconOverride(Pet pet, bool useCustom)
    {
        if (!ReferenceEquals(_shootyPet, pet))
        {
            _shootyPet = pet;
            _shootyDefaultIcon = pet.Icon;
        }

        Texture2D? target = useCustom ? _customPetTexture : _shootyDefaultIcon;
        if (target == null || ReferenceEquals(pet.Icon, target)) return;

        try
        {
            Accessors.SetPetIcon(pet, target);
            Callable.From(RefreshPetViews).CallDeferred();
            _ctx.Log(useCustom
                ? "Custom pet.png applied to Shooty in the Pets tab."
                : "Restored the game's Shooty icon in the Pets tab.");
        }
        catch (Exception e)
        {
            _ctx.Log($"Could not update the Shooty icon: {e.GetType().Name}: {e.Message}");
        }
    }

    void RefreshPetViews()
    {
        try
        {
            Node? root = _ctx.Tree.Root;
            if (root != null) RefreshPetViews(root);
        }
        catch (Exception e)
        {
            _ctx.Log($"Could not refresh the Pets tab: {e.GetType().Name}: {e.Message}");
        }
    }

    void RefreshPetViews(Node node)
    {
        foreach (Node child in node.GetChildren())
        {
            if (child is PetsCompletionBreakdownView view)
            {
                try
                {
                    PetsComponent? pets = Accessors.PetsOf(view);
                    PetsCompletionComponent? completion = Accessors.PetsCompletionOf(view);
                    if (pets != null && completion != null)
                        view.Bind(pets, completion);
                }
                catch { }
            }

            RefreshPetViews(child);
        }
    }

    void ReloadSettingsIfChanged()
    {
        try
        {
            DateTime stamp = File.GetLastWriteTimeUtc(_settingsPath);
            if (stamp == _settingsStamp) return;

            _settingsStamp = stamp;
            _settings = Settings.Load(_settingsPath, _ctx.Log);
            ApplyModifiers();
            ApplySightingMultiplier();
            ApplyShootyBonus();
            ApplyAllConstellationColours();
            SyncHeaderColour();
            ReloadPetIcon();
            _window?.Sync();
        }
        catch (Exception e)
        {
            _ctx.Log($"Could not reload settings.json: {e.Message}");
        }
    }

    void SaveSettings(Settings settings)
    {
        _settings = settings;
        _settings.Save(_settingsPath, _ctx.Log);
        _settingsStamp = File.GetLastWriteTimeUtc(_settingsPath);
        _ctx.Log($"Settings saved (constellation colour {_settings.ConstellationColour}).");
        ApplyModifiers();
        ApplySightingMultiplier();
        ApplyShootyBonus();
        ApplyAllConstellationColours();
        SyncHeaderColour();
        ReloadPetIcon();
    }

    void ApplyModifiers()
    {
        if (_mods == null || _game == null || _knowledgeValues == null || _xpValues == null) return;

        try
        {
            if (_settings.KnowledgeBonus > 0.0001)
                _mods.AddOrUpdate(KnowledgeSource, _knowledgeValues, _settings.KnowledgeBonus);
            else
                _mods.Remove(KnowledgeSource);

            if (_settings.XpBonus > 0.0001)
                _mods.AddOrUpdate(XpSource, _xpValues, _settings.XpBonus);
            else
                _mods.Remove(XpSource);

            _ctx.Log($"Astrology multipliers: knowledge x{_settings.KnowledgeMultiplier:0.##}, XP x{_settings.XpMultiplier:0.##}.");
        }
        catch (Exception e)
        {
            _ctx.Log($"Astrology modifier update failed: {e.GetType().Name}: {e.Message}");
        }
    }

    static ModifierValues BuildKnowledgeValues(Game game)
    {
        const string context =
            "{\"Component\": {\"Entity\": \"MelvorBase:Astrology\", \"Component\": \"Action\"}}";
        string json =
            "{\"Stat\": {\"StatsType\": \"MelvorBase:AstrologyAction\", \"Name\": \"PercentKnowledge\"}, " +
            "\"Value\": 1, \"LocalContext\": " + context + ", " +
            "\"FromContext\": null, \"Condition\": null, \"Scaling\": null}";
        var value = new ComponentModifierValue(game.Data, JsonDocument.Parse(json).RootElement);
        return new ModifierValues(
            new List<GlobalModifierValue>(),
            new List<ComponentModifierValue> { value },
            new List<CombatEffectModifierValue>());
    }

    static ModifierValues BuildXpValues(Game game)
    {
        const string context =
            "{\"Component\": {\"Entity\": \"MelvorBase:Astrology\", \"Component\": \"Experience\"}}";
        string json =
            "{\"Stat\": {\"StatsType\": \"MelvorBase:Experience\", \"Name\": \"PercentXPGained\"}, " +
            "\"Value\": 1, \"LocalContext\": " + context + ", " +
            "\"FromContext\": null, \"Condition\": null, \"Scaling\": null}";
        var value = new ComponentModifierValue(game.Data, JsonDocument.Parse(json).RootElement);
        return new ModifierValues(
            new List<GlobalModifierValue>(),
            new List<ComponentModifierValue> { value },
            new List<CombatEffectModifierValue>());
    }

    static ModifierValues BuildShootyPetValues(Game game)
    {
        const string context =
            "{\"Component\": {\"Entity\": \"MelvorBase:Astrology\", \"Component\": \"Action\"}}";

        static ComponentModifierValue Value(Game game, string context, string stat, string value)
        {
            string json =
                "{\"Stat\": {\"StatsType\": \"MelvorBase:AstrologyAction\", \"Name\": \"" + stat + "\"}, " +
                "\"Value\": " + value + ", \"LocalContext\": " + context + ", " +
                "\"FromContext\": null, \"Condition\": null, \"Scaling\": null}";
            return new ComponentModifierValue(game.Data, JsonDocument.Parse(json).RootElement);
        }

        return new ModifierValues(
            new List<GlobalModifierValue>(),
            new List<ComponentModifierValue>
            {
                Value(game, context, "PercentKnowledge", "1"),
                Value(game, context, "PercentInterval", "-1")
            },
            new List<CombatEffectModifierValue>());
    }

    void BindShootyPet(AstrologyEntity astrology)
    {
        try
        {
            ActivePet? shooty = null;
            foreach (var pair in astrology.Pets.ActivePets)
            {
                if (pair.Key.LocalId == "Shooty")
                {
                    shooty = pair.Value;
                    break;
                }
            }

            _shootyActivePet = shooty;
            if (shooty != null) shooty.IsUnlockedChanged += OnShootyUnlockedChanged;

            _ctx.Log(shooty == null
                ? "Shooty pet state was not found; the pet bonus is inactive."
                : shooty.IsUnlocked
                    ? "Shooty is obtained; the pet bonus is active."
                    : "Shooty is not obtained yet; the pet bonus will start when it unlocks.");
        }
        catch (Exception e)
        {
            _ctx.Log($"Could not read the Shooty pet state: {e.GetType().Name}: {e.Message}");
        }
    }

    void DetachShootyPet()
    {
        if (_shootyActivePet == null) return;
        try { _shootyActivePet.IsUnlockedChanged -= OnShootyUnlockedChanged; } catch { }
        _shootyActivePet = null;
    }

    void OnShootyUnlockedChanged(object? sender, ValueChangedEventArgs<bool> e)
    {
        if (GameAccess.IsComputingOffline) return;
        ApplyShootyBonus();
    }

    void ApplyShootyBonus()
    {
        if (_mods == null || _shootyPetValues == null) return;

        try
        {
            if (_settings.ShootyBonus && _shootyActivePet is { IsUnlocked: true })
            {
                _mods.AddOrUpdate(ShootyPetSource, _shootyPetValues, 0.2);
                _ctx.Log("Shooty bonus applied: +20% Astrology knowledge and study speed.");
            }
            else
            {
                _mods.Remove(ShootyPetSource);
            }
        }
        catch (Exception e)
        {
            _ctx.Log($"Could not apply the Shooty pet bonus: {e.GetType().Name}: {e.Message}");
        }
    }

    void UpdatePanelEta()
    {
        if (_panelEta == null || !GodotObject.IsInstanceValid(_panelEta)) return;
        if (_panelView == null || !GodotObject.IsInstanceValid(_panelView)) return;

        ActiveAstrologyConstellation? constellation;
        try
        {
            constellation = Accessors.ConstellationOf(_panelView);
        }
        catch
        {
            return;
        }

        DoubleFormattedRichTextLabel? defaultCost = null;
        try { defaultCost = Accessors.NextMinorNodeCostOf(_panelView); } catch { }

        DoubleLabel? currentLabel = null;
        try { currentLabel = Accessors.CurrentKnowledgeOf(_panelView); } catch { }

        if (constellation == null)
        {
            _panelEta.Text = "";
            _panelEta.TooltipText = "";
            if (_panelPet != null) _panelPet.Visible = false;
            if (defaultCost != null) defaultCost.Visible = false;
            return;
        }

        if (_panelPet != null) _panelPet.Visible = _petIcon != null;

        double sharedKnowledge = constellation.Knowledge;
        try
        {
            if (_astrology != null)
                sharedKnowledge = _astrology.Action.ActiveConstellations.Values.Sum(c => c.Knowledge);
        }
        catch { }

        if (currentLabel != null)
            currentLabel.Value = sharedKnowledge;

        var thresholds = constellation.Constellation.MinorNodeUnlockKnowledge;
        int? next = null;
        foreach (int threshold in thresholds)
        {
            if (threshold > sharedKnowledge)
            {
                next = threshold;
                break;
            }
        }

        if (next == null)
        {
            string? missing = MissingMinorRequirement(constellation);
            if (missing != null)
            {
                _panelEta.Text = missing;
                _panelEta.TooltipText = "";
                if (defaultCost != null) defaultCost.Visible = false;
                return;
            }

            bool ready = constellation.Constellation.MinorNodes.Any(node =>
                !constellation.IsMinorNodeUnlocked(node) && node.UnlockRequirements.AreMet);
            _panelEta.Text = ready ? "Ready to unlock" : "All unlocks complete";
            _panelEta.TooltipText = "";
            if (defaultCost != null) defaultCost.Visible = false;
            return;
        }

        // Shared unlock points can make the game hide this line; keep the normal
        // "Next unlock at X Knowledge" row visible above the ETA row.
        if (defaultCost != null)
        {
            defaultCost.Visible = true;
            defaultCost.Value = next.Value;
        }

        double perStudy = constellation.Stats.Knowledge.Value;
        if (perStudy <= 0)
        {
            _panelEta.Text = "No knowledge per study";
            _panelEta.TooltipText = "";
            return;
        }

        double interval = constellation.Stats.Interval.Value / 1000.0;
        double remaining = next.Value - sharedKnowledge;
        double studies = remaining / perStudy;

        double progress = 0;
        if (_astrology != null &&
            ReferenceEquals(_astrology.Action.StudiedConstellation, constellation))
        {
            progress = _astrology.Action.ActionTimer.Progress;
        }

        double eta = Math.Max(0, studies * interval - Math.Clamp(progress, 0, 1) * interval);
        _panelEta.Text = $"Next unlock in {Duration(eta)}";
        _panelEta.TooltipText = $"{remaining:N0} knowledge to go";
    }

    void AddBadge(SelectConstellationView view)
    {
        if (!GodotObject.IsInstanceValid(view)) return;

        if (!view.HasMeta("better_astrology_colour"))
        {
            view.SetMeta("better_astrology_colour", true);
            _selectViews.Add(view);
        }
        ApplyConstellationColour(view);
        RenameKnowledgeLabel(view);
        try
        {
            DoubleLabel? label = Accessors.CurrentKnowledgeOf(view);
            if (label != null) label.Value = SharedKnowledgeTotal();
        }
        catch { }

        if (view.HasMeta("better_astrology_badge") || _exclamation == null) return;

        try
        {
            var button = Accessors.SelectButtonOf(view);
            if (button == null || !GodotObject.IsInstanceValid(button)) return;

            var badge = new TextureRect
            {
                Texture = _exclamation,
                CustomMinimumSize = new Vector2(24, 24),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Visible = false,
            };
            badge.SetAnchorsPreset(Control.LayoutPreset.TopRight);
            badge.OffsetLeft = -30;
            badge.OffsetTop = 4;
            badge.OffsetRight = -6;
            badge.OffsetBottom = 28;
            button.AddChild(badge);

            view.SetMeta("better_astrology_badge", badge);
            _badges.Add((view, badge));
        }
        catch (Exception e)
        {
            _ctx.Log($"Could not add the constellation upgrade marker: {e.GetType().Name}");
        }
    }

    string? MissingMinorRequirement(ActiveAstrologyConstellation constellation)
    {
        var levels = new List<string>();
        bool other = false;

        foreach (AstrologyNode node in constellation.Constellation.MinorNodes)
        {
            if (constellation.IsMinorNodeUnlocked(node)) continue;

            ConditionGroup requirements = node.UnlockRequirements;
            if (requirements == null || requirements.AreMet) continue;

            foreach (Condition condition in requirements.Conditions)
            {
                if (condition.IsMet) continue;
                if (condition is LevelCondition level && level.Component?.Entity != null)
                {
                    string skill = level.Component.Entity.DisplayName.Text;
                    string text = $"{skill} Level {level.Level}";
                    if (!levels.Contains(text)) levels.Add(text);
                }
                else
                {
                    other = true;
                }
            }
        }

        if (levels.Count > 0) return string.Join(", ", levels) + " required";
        if (other) return "Requirements not met";
        return null;
    }

    void UpdateBadges()
    {
        for (int i = _badges.Count - 1; i >= 0; i--)
        {
            var (view, badge) = _badges[i];
            if (!GodotObject.IsInstanceValid(view) || !GodotObject.IsInstanceValid(badge))
            {
                _badges.RemoveAt(i);
                continue;
            }

            try
            {
                ActiveAstrologyConstellation? active = Accessors.ConstellationOf(view);
                AstrologyNode? upgrade = FindUpgrade(active);
                bool visible = upgrade != null;
                if (visible != badge.Visible && active != null)
                {
                    _ctx.Log($"{active.Constellation.DisplayName.Text} upgrade marker " +
                             (visible ? $"shown for {upgrade!.LocalId}." : "hidden."));
                }
                badge.Visible = visible;
            }
            catch
            {
                badge.Visible = false;
            }
        }
    }

    static AstrologyNode? FindUpgrade(ActiveAstrologyConstellation? active)
    {
        if (active == null) return null;

        // Only mark a constellation when it is actually unlocked: both its primary
        // Astrology level and its secondary skill requirements must be met.
        if (!active.Constellation.Requirements.AreMet) return null;
        if (!active.Constellation.SecondaryRequirements.AreMet) return null;

        if (active.AvailableMinorNodeCount > active.MinorNodeUnlockCount)
        {
            foreach (AstrologyNode node in active.Constellation.MinorNodes)
            {
                if (!active.IsMinorNodeUnlocked(node) && node.UnlockRequirements.AreMet)
                    return node;
            }
        }

        if (active.AvailableMajorNodeCount > active.MajorNodeUnlockCount)
        {
            foreach (AstrologyNode node in active.Constellation.MajorNodes)
            {
                if (!active.IsMajorNodeUnlocked(node) && node.UnlockRequirements.AreMet)
                    return node;
            }
        }

        return null;
    }

    static string Duration(double seconds)
    {
        int total = Math.Max(0, (int)Math.Ceiling(seconds));
        int hours = total / 3600;
        int minutes = (total % 3600) / 60;
        if (hours > 0) return $"{hours}h {minutes}m";
        if (minutes > 0) return $"{minutes}m {total % 60}s";
        return $"{total}s";
    }
}



