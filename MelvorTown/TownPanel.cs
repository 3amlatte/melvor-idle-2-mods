using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Data.Currencies;
using GamesByMalcs.Melvor2.GameMenus;
using GamesByMalcs.Melvor2.Entities.Bank;
using Godot;
using MelvorModLoader;

namespace MelvorTown;

internal sealed class TownPanel : Control
{
    readonly TownState _state;
    readonly Dictionary<string, Texture2D?> _art = new();

    readonly Button _nameButton;
    readonly Button _townButton;
    readonly Label _merchantLabel;
    readonly PanelContainer _townPanel;
    readonly VBoxContainer _townList;
    readonly Label _rateLabel;
    readonly Label _hintLabel;
    readonly TownView _view;
    readonly Button _moveButton;
    readonly Button _rotateLeft;
    readonly Button _rotateRight;

    readonly PanelContainer _statTip;
    readonly Label _statTitle;
    readonly Label _statBody;

    readonly Button _relicButton;
    readonly PanelContainer _relicPanel;
    readonly VBoxContainer _relicList;

    readonly Button _upgradesButton;
    readonly Button _buildButton;
    readonly Button _buildingsButton;
    readonly PanelContainer _buildingsPanel;
    readonly VBoxContainer _buildingsList;

    readonly Button _resourcesButton;
    readonly PanelContainer _resourcesPanel;
    readonly VBoxContainer _resourcesList;

    readonly Control _popupHost;
    readonly CenterContainer _popupCenter;
    PanelContainer? _popupPanel;

    string _signature = "";
    int _shownTier;
    bool _namePrompted;
    double _refresh;
    double _save;

    public int Tier => _state.Tier;

    public Texture2D? BackgroundForTier(int tier) =>
        _art.GetValueOrDefault("bg" + Math.Clamp(tier, 1, 4));

    public TownPanel(ModContext ctx, TownState state)
    {
        _state = state;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        foreach (string name in new[]
        {
            "bar1", "bar2", "bar3", "bar4",
            "townhall1", "townhall2", "townhall3", "townhall4",
            "house1", "house2", "house3", "farm", "merchant", "quarry",
            "trees", "school", "balloon", "tab", "pop", "worker", "smiley",
            "settlement", "population", "workers",
        })
        {
            _art[name] = Ui.Texture(ctx.Directory, name);
        }
        // The town fills the whole page, like the Quests page does.
        for (int tier = 1; tier <= 4; tier++)
            _art["bg" + tier] = Ui.Texture(ctx.Directory, "bg-tier" + tier);

        _view = new TownView(_art, null, ctx.Directory);
        _view.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _view.SetState(_state);
        _view.SetGroundVisible(false);
        _view.Clicked += OpenBuilding;
        _state.MerchantArrived += () => MerchantStock.Roll(_state);
        AddChild(_view);

        // Top HUD floats over the town instead of framing it.
        var top = new PanelContainer { MouseFilter = MouseFilterEnum.Stop };
        top.AddThemeStyleboxOverride("panel", HudBox());
        top.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
        top.OffsetLeft = 10;
        top.OffsetRight = -10;
        top.OffsetTop = 8;
        AddChild(top);

        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 10);
        top.AddChild(header);

        _nameButton = Ui.Button("Name your town", OpenRenameTown, 16);
        _nameButton.AddThemeColorOverride("font_color", Ui.Accent);
        _nameButton.TooltipText = "Click to rename the town.";
        header.AddChild(_nameButton);
        header.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

        _merchantLabel = Ui.Label("", 13, Ui.Muted);
        Stat(header, "merchant", _merchantLabel, "Travelling Merchant",
            () => _state.MerchantHere
                ? $"In town now, leaves in {Duration(_state.MerchantLeft)}.\nFresh stock each visit."
                : $"On the road. Next arrival in about {Duration(_state.MerchantTimer)}.");

        _townButton = Ui.Button("Town", ToggleTownStats);
        header.AddChild(_townButton);

        _relicButton = Ui.Button("Relics", ToggleRelics);
        header.AddChild(_relicButton);
        _buildingsButton = Ui.Button("Buildings", ToggleBuildings);
        header.AddChild(_buildingsButton);
        _resourcesButton = Ui.Button("Resources", ToggleResources);
        header.AddChild(_resourcesButton);
        _upgradesButton = Ui.Button("Upgrades available", OpenUpgrades);
        header.AddChild(_upgradesButton);
        _buildButton = Ui.Button("Build", OpenBuild);
        header.AddChild(_buildButton);
        _moveButton = Ui.Button("Move", ToggleEdit);
        header.AddChild(_moveButton);

        var cog = new CogButton();
        cog.CustomMinimumSize = new Vector2(34, 34);
        cog.TooltipText = "Town settings";
        cog.Pressed += OpenSettings;
        header.AddChild(cog);

        // Bottom HUD.
        var bottom = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        bottom.AddThemeStyleboxOverride("panel", HudBox());
        bottom.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        bottom.OffsetLeft = 10;
        bottom.OffsetRight = -10;
        bottom.OffsetBottom = -8;
        AddChild(bottom);

        var footer = new HBoxContainer();
        footer.AddThemeConstantOverride("separation", 10);
        bottom.AddChild(footer);

        _hintLabel = Ui.Label("Click a building to open it. The town grows as you build.", 12, Ui.Muted);
        footer.AddChild(_hintLabel);

        _rotateLeft = Ui.Button("Rotate left", () => _view.RotateHovered(-15), 12);
        _rotateRight = Ui.Button("Rotate right", () => _view.RotateHovered(15), 12);
        _rotateLeft.Visible = false;
        _rotateRight.Visible = false;
        footer.AddChild(_rotateLeft);
        footer.AddChild(_rotateRight);
        footer.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _rateLabel = Ui.Label("", 12, Ui.Muted);
        footer.AddChild(_rateLabel);

        _statTip = new PanelContainer { Visible = false, MouseFilter = MouseFilterEnum.Ignore };
        var tipStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.16f, 0.10f, 0.06f, 0.97f),
            BorderColor = new Color("6b4526"),
        };
        tipStyle.SetBorderWidthAll(1);
        tipStyle.SetCornerRadiusAll(4);
        tipStyle.ContentMarginLeft = 10;
        tipStyle.ContentMarginRight = 10;
        tipStyle.ContentMarginTop = 8;
        tipStyle.ContentMarginBottom = 8;
        _statTip.AddThemeStyleboxOverride("panel", tipStyle);
        AddChild(_statTip);

        var tipColumn = new VBoxContainer();
        tipColumn.AddThemeConstantOverride("separation", 3);
        _statTip.AddChild(tipColumn);

        _statTitle = Ui.Label("", 14, Ui.Accent);
        tipColumn.AddChild(_statTitle);

        _statBody = Ui.Label("", 12, Ui.Text);
        _statBody.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _statBody.CustomMinimumSize = new Vector2(280, 0);
        tipColumn.AddChild(_statBody);

        _relicPanel = new PanelContainer { Visible = false, MouseFilter = MouseFilterEnum.Stop };
        var relicStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.16f, 0.10f, 0.06f, 0.97f),
            BorderColor = new Color("6b4526"),
        };
        relicStyle.SetBorderWidthAll(1);
        relicStyle.SetCornerRadiusAll(4);
        relicStyle.ContentMarginLeft = 10;
        relicStyle.ContentMarginRight = 10;
        relicStyle.ContentMarginTop = 8;
        relicStyle.ContentMarginBottom = 8;
        _relicPanel.AddThemeStyleboxOverride("panel", relicStyle);
        AddChild(_relicPanel);

        _relicList = new VBoxContainer();
        _relicList.AddThemeConstantOverride("separation", 6);
        _relicPanel.AddChild(_relicList);

        _buildingsPanel = new PanelContainer { Visible = false, MouseFilter = MouseFilterEnum.Stop };
        var buildingStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.10f, 0.09f, 0.07f, 0.97f),
            BorderColor = new Color(0.24f, 0.21f, 0.16f),
        };
        buildingStyle.SetBorderWidthAll(1);
        buildingStyle.SetCornerRadiusAll(4);
        buildingStyle.ContentMarginLeft = 10;
        buildingStyle.ContentMarginRight = 10;
        buildingStyle.ContentMarginTop = 8;
        buildingStyle.ContentMarginBottom = 8;
        _buildingsPanel.AddThemeStyleboxOverride("panel", buildingStyle);
        AddChild(_buildingsPanel);

        _buildingsList = new VBoxContainer();
        _buildingsList.AddThemeConstantOverride("separation", 5);
        _buildingsPanel.AddChild(_buildingsList);

        _resourcesPanel = new PanelContainer { Visible = false, MouseFilter = MouseFilterEnum.Stop };
        var resourceStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.10f, 0.09f, 0.07f, 0.97f),
            BorderColor = new Color(0.24f, 0.21f, 0.16f),
        };
        resourceStyle.SetBorderWidthAll(1);
        resourceStyle.SetCornerRadiusAll(4);
        resourceStyle.ContentMarginLeft = 10;
        resourceStyle.ContentMarginRight = 10;
        resourceStyle.ContentMarginTop = 8;
        resourceStyle.ContentMarginBottom = 8;
        _resourcesPanel.AddThemeStyleboxOverride("panel", resourceStyle);
        AddChild(_resourcesPanel);

        _resourcesList = new VBoxContainer();
        _resourcesList.AddThemeConstantOverride("separation", 5);
        _resourcesPanel.AddChild(_resourcesList);

        _townPanel = new PanelContainer { Visible = false, MouseFilter = MouseFilterEnum.Stop };
        var townStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.16f, 0.10f, 0.06f, 0.97f),
            BorderColor = new Color("6b4526"),
        };
        townStyle.SetBorderWidthAll(1);
        townStyle.SetCornerRadiusAll(4);
        townStyle.ContentMarginLeft = 10;
        townStyle.ContentMarginRight = 10;
        townStyle.ContentMarginTop = 8;
        townStyle.ContentMarginBottom = 8;
        _townPanel.AddThemeStyleboxOverride("panel", townStyle);
        AddChild(_townPanel);

        _townList = new VBoxContainer();
        _townList.AddThemeConstantOverride("separation", 5);
        _townPanel.AddChild(_townList);

        _popupHost = new Control { Visible = false, MouseFilter = MouseFilterEnum.Stop };
        _popupHost.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_popupHost);

        var popDim = new ColorRect { Color = new Color(0, 0, 0, 0.45f) };
        popDim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        popDim.GuiInput += ev =>
        {
            if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
                CloseWindow();
        };
        _popupHost.AddChild(popDim);

        _popupCenter = new CenterContainer();
        _popupCenter.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _popupHost.AddChild(_popupCenter);

    }

    void Stat(HBoxContainer row, string art, Label label, string title, Func<string> body)
    {
        var group = new HBoxContainer { MouseFilter = MouseFilterEnum.Stop };
        group.AddThemeConstantOverride("separation", 4);

        var icon = Ui.Icon(_art.GetValueOrDefault(art), 20);
        icon.MouseFilter = MouseFilterEnum.Ignore;
        group.AddChild(icon);

        label.MouseFilter = MouseFilterEnum.Ignore;
        group.AddChild(label);

        group.MouseEntered += () => ShowStatTip(group, title, body());
        group.MouseExited += () => _statTip.Visible = false;

        row.AddChild(group);
    }

    void ShowStatTip(Control owner, string title, string body)
    {
        _statTitle.Text = title;
        _statBody.Text = body;
        _statTip.Visible = true;
        _statTip.ResetSize();

        Vector2 origin = owner.GlobalPosition - GlobalPosition;
        float x = Math.Clamp(origin.X, 8f, Math.Max(8f, Size.X - 320f));
        _statTip.Position = new Vector2(x, origin.Y + owner.Size.Y + 6f);
    }

    static StyleBoxFlat HudBox()
    {
        var style = new StyleBoxFlat
        {
            BgColor = new Color(0.16f, 0.10f, 0.06f, 0.86f),
            BorderColor = new Color("6b4526"),
        };
        style.SetBorderWidthAll(1);
        style.SetCornerRadiusAll(5);
        style.ContentMarginLeft = 10;
        style.ContentMarginRight = 10;
        style.ContentMarginTop = 4;
        style.ContentMarginBottom = 4;
        return style;
    }

    void ApplyGameFont()
    {
        if (!IsInsideTree()) return;
        Label? donor = null;
        Control? bank = GetTree().Root.FindChild("BankNavigationButton", true, false) as Control;
        if (bank != null) donor = bank.FindChild("Title", true, false) as Label;
        Font? font = donor?.LabelSettings?.Font;
        if (font == null) return;

        var theme = new Theme();
        theme.SetFont("font", "Label", font);
        theme.SetFont("font", "Button", font);
        theme.SetFont("font", "CheckButton", font);
        Theme = theme;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Visible) return;
        if (!@event.IsActionPressed("ui_cancel")) return;

        if (_popupHost.Visible)
        {
            CloseWindow();
            GetViewport().SetInputAsHandled();
        }
    }

    public void Open()
    {
        Visible = true;
        _shownTier = _state.Tier;
        Refresh();
        if (_state.TownName.Length == 0 && !_namePrompted)
        {
            _namePrompted = true;
            OpenRenameTown();
        }
        if (_state.Offers.Count == 0 ||
            _state.Offers.Any(o => !MerchantStock.IsKnown(o)) ||
            (_state.AlwaysMerchant && _state.Offers.All(o => o.Bought >= o.Quantity)))
            MerchantStock.Roll(_state);
        ApplyGameFont();
        CloseWindow();
        Refresh();
        _view.Rebuild();
    }

    public void Close()
    {
        Visible = false;
        _statTip.Visible = false;
        _relicPanel.Visible = false;
        _buildingsPanel.Visible = false;
        _resourcesPanel.Visible = false;
        _townPanel.Visible = false;
        _townPanel.Visible = false;
        _resourcesPanel.Visible = false;
        CloseWindow();
        _state.Save();
    }

    public override void _Process(double delta)
    {
        _save += delta;
        if (_save >= 10)
        {
            _save = 0;
            _state.Save();
        }

        if (!Visible) return;
        _refresh += delta;
        if (_refresh >= 0.4)
        {
            _refresh = 0;
            Refresh();
        }
    }

    void Refresh()
    {
        _nameButton.Text = _state.TownName.Length > 0 ? _state.TownName : "Name your town";

        _merchantLabel.Text = _state.MerchantHere
            ? $"Merchant - leaves in {Duration(_state.MerchantLeft)}"
            : $"Merchant arrives in {Duration(_state.MerchantTimer)}";
        _merchantLabel.AddThemeColorOverride("font_color", _state.MerchantHere ? Ui.Accent : Ui.Muted);

        if (_townPanel.Visible) FillTownStats();
        _rateLabel.Text = (_state.FoodPerMinute >= 0 ? "+" : "") + $"{_state.FoodPerMinute:0} food/min";
        _rateLabel.Visible = _state.ShowRates;

        string signature = string.Join(",",
            _state.Owned.Where(p => p.Value > 0).Select(p => p.Key),
            _state.MerchantHere ? "merchant" : "",
            _state.Farms, _state.Groves, _state.Tier);

        if (signature != _signature)
        {
            _signature = signature;
            _view.Rebuild();
        }

        _moveButton.Text = _view.Editing ? "Done" : "Move";
        _rotateLeft.Visible = _view.Editing;
        _rotateRight.Visible = _view.Editing;
        _upgradesButton.Visible = TownState.Upgrades.Any(def => _state.CanBuy(def, out _));
        _buildButton.Visible = TownState.Upgrades.Any(def => _state.Count(def.Id) < def.Max);

        if (_state.Tier != _shownTier)
        {
            _shownTier = _state.Tier;
            if (IsInsideTree())
            {
                GameView? view = GameAccess.FindGameView();
                if (view != null)
                {
                    Texture2D? background = BackgroundForTier(_state.Tier);
                    if (background != null)
                    {
                        view.Background.RequestStaticBackground(background);
                        TownBackground.MakeCrisp(view);
                    }
                }
            }
        }

        _hintLabel.Text = _view.Editing
            ? "drag to move - handle to resize - rotate buttons or Q/E"
            : _state.MerchantHere
                ? "A travelling merchant is in town."
                : "Click a building to open it. The town grows as you build.";
    }

    void OpenRenameTown()
    {
        bool first = _state.TownName.Length == 0;
        OpenWindow(first ? "Welcome to your town" : "Rename town", body =>
        {
            body.AddChild(Ui.Label(
                first
                    ? "Give your new town a name. You can change it any time by clicking its name in the top bar."
                    : "Enter a new name for your town.",
                13, Ui.Muted));

            var input = new LineEdit
            {
                Text = _state.TownName,
                MaxLength = 24,
                CustomMinimumSize = new Vector2(320, 36),
            };
            input.AddThemeFontSizeOverride("font_size", 16);
            var inputStyle = new StyleBoxFlat
            {
                BgColor = Ui.Panel,
                BorderColor = Ui.Border,
            };
            inputStyle.SetBorderWidthAll(2);
            inputStyle.SetCornerRadiusAll(4);
            inputStyle.ContentMarginLeft = 8;
            inputStyle.ContentMarginRight = 8;
            inputStyle.ContentMarginTop = 4;
            inputStyle.ContentMarginBottom = 4;
            input.AddThemeStyleboxOverride("normal", inputStyle);
            input.AddThemeStyleboxOverride("focus", inputStyle);
            input.AddThemeColorOverride("font_color", Ui.Text);
            input.AddThemeColorOverride("caret_color", Ui.Accent);
            body.AddChild(input);

            var save = Ui.Button("Save name", () =>
            {
                string name = input.Text.Trim();
                if (name.Length == 0) return;
                _state.TownName = name;
                _state.Save();
                Refresh();
                CloseWindow();
            });
            body.AddChild(save);

            input.GuiInput += ev =>
            {
                if (ev is InputEventKey { Pressed: true, Keycode: Key.Enter })
                {
                    string name = input.Text.Trim();
                    if (name.Length == 0) return;
                    _state.TownName = name;
                    _state.Save();
                    Refresh();
                    CloseWindow();
                }
            };
        });
    }

    void ToggleTownStats()
    {
        if (_townPanel.Visible)
        {
            _townPanel.Visible = false;
            return;
        }

        _relicPanel.Visible = false;
        _buildingsPanel.Visible = false;
        _resourcesPanel.Visible = false;
        FillTownStats();
        _townPanel.Visible = true;
        _townPanel.ResetSize();
        Vector2 origin = _townButton.GlobalPosition - GlobalPosition;
        _townPanel.Position = new Vector2(
            Math.Clamp(origin.X, 8f, Math.Max(8f, Size.X - 360f)),
            origin.Y + _townButton.Size.Y + 6f);
    }

    void FillTownStats()
    {
        Clear(_townList);

        var title = Ui.Label("Town", 15, Ui.Accent);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _townList.AddChild(title);

        TownRow("settlement", "Settlement", $"{_state.Tier} - {_state.TierName}", Ui.Accent);
        TownRow("house1", "Buildings", $"{_state.BuildingCount}", Ui.Text);
        TownRow("population", "Population", $"{_state.Population} / {_state.Capacity}", Ui.Text);
        TownRow("workers", "Workers", $"{_state.Workers}", Ui.Text);
        TownRow("smiley", "Happiness", $"{_state.Happiness} / 100", _state.Happiness >= 60 ? Ui.Good : Ui.Muted);
    }

    void TownRow(string art, string name, string value, Color color)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);

        row.AddChild(Ui.Icon(_art.GetValueOrDefault(art), 18));

        var label = Ui.Label(name, 13, Ui.Text);
        label.CustomMinimumSize = new Vector2(100, 0);
        row.AddChild(label);
        row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        row.AddChild(Ui.Label(value, 12, color));

        _townList.AddChild(row);
    }

    void ToggleRelics()
    {
        if (_relicPanel.Visible)
        {
            _relicPanel.Visible = false;
            return;
        }

        _buildingsPanel.Visible = false;

        FillRelics();
        _relicPanel.Visible = true;
        _relicPanel.ResetSize();
        Vector2 origin = _relicButton.GlobalPosition - GlobalPosition;
        _relicPanel.Position = new Vector2(
            Math.Clamp(origin.X - 240f, 8f, Math.Max(8f, Size.X - 420f)),
            origin.Y + _relicButton.Size.Y + 6f);
    }

    void FillRelics()
    {
        Clear(_relicList);
        var relicTitle = Ui.Label("Relics", 15, Ui.Accent);
        relicTitle.HorizontalAlignment = HorizontalAlignment.Center;
        relicTitle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _relicList.AddChild(relicTitle);

        foreach (MerchantStock.TownItem relic in MerchantStock.TownItems)
        {
            bool owned = _state.HasPerk(relic.Id);
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 10);

            var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            text.AddThemeConstantOverride("separation", 1);
            text.AddChild(Ui.Label(relic.Name, 13, owned ? Ui.Good : Ui.Text));

            var desc = Ui.Label(relic.Description, 11, Ui.Muted);
            desc.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            desc.CustomMinimumSize = new Vector2(260, 0);
            text.AddChild(desc);
            row.AddChild(text);

            row.AddChild(Ui.Label(owned ? "Owned" : "Unowned", 12, owned ? Ui.Good : Ui.Muted));
            _relicList.AddChild(row);
        }
    }

    void ToggleBuildings()
    {
        if (_buildingsPanel.Visible)
        {
            _buildingsPanel.Visible = false;
            return;
        }

        _relicPanel.Visible = false;
        _resourcesPanel.Visible = false;
        _townPanel.Visible = false;
        FillBuildings();
        _buildingsPanel.Visible = true;
        _buildingsPanel.ResetSize();
        Vector2 origin = _buildingsButton.GlobalPosition - GlobalPosition;
        _buildingsPanel.Position = new Vector2(
            Math.Clamp(origin.X - 240f, 8f, Math.Max(8f, Size.X - 420f)),
            origin.Y + _buildingsButton.Size.Y + 6f);
    }

    void FillBuildings()
    {
        Clear(_buildingsList);
        var buildingTitle = Ui.Label("Buildings", 15, Ui.Accent);
        buildingTitle.HorizontalAlignment = HorizontalAlignment.Center;
        buildingTitle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _buildingsList.AddChild(buildingTitle);

        BuildingRow("Tavern", $"Tier {_state.Tier}", true);
        BuildingRow("Town Hall", $"Tier {_state.TownHallLevel}", true);
        TierRow("Cottage", _state.Has("cottage") ? 1 : 0);
        TierRow("Timber House", _state.Has("timber") ? 1 : 0);
        TierRow("Manor", _state.Has("manor") ? 1 : 0);
        TierRow("Farm", _state.Farms > 0 ? 1 : 0);
        TierRow("Tree Grove", _state.Groves > 0 ? 1 : 0);
        TierRow("School", _state.HasSchool ? 1 : 0);
        TierRow("Hot Air Balloon", _state.HasBalloon ? 1 : 0);
        BuildingRow("Travelling Merchant", _state.MerchantHere ? "In town" : "On the road", _state.MerchantHere);
    }

    void ResourceRow(string name, string value, bool active)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);

        var label = Ui.Label(name, 13, Ui.Text);
        label.CustomMinimumSize = new Vector2(160, 0);
        row.AddChild(label);
        row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        row.AddChild(Ui.Label(value, 12, active ? Ui.Good : Ui.Muted));

        _resourcesList.AddChild(row);
    }

    void TierRow(string name, int tier) =>
        BuildingRow(name, tier > 0 ? $"Tier {tier}" : "Not built", tier > 0);

    void BuildingRow(string name, string value, bool active)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);

        var label = Ui.Label(name, 13, Ui.Text);
        label.CustomMinimumSize = new Vector2(160, 0);
        row.AddChild(label);
        row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        row.AddChild(Ui.Label(value, 12, active ? Ui.Good : Ui.Muted));

        _buildingsList.AddChild(row);
    }

    void ToggleResources()
    {
        if (_resourcesPanel.Visible)
        {
            _resourcesPanel.Visible = false;
            return;
        }

        _relicPanel.Visible = false;
        _buildingsPanel.Visible = false;
        _townPanel.Visible = false;
        FillResources();
        _resourcesPanel.Visible = true;
        _resourcesPanel.ResetSize();
        Vector2 origin = _resourcesButton.GlobalPosition - GlobalPosition;
        _resourcesPanel.Position = new Vector2(
            Math.Clamp(origin.X - 220f, 8f, Math.Max(8f, Size.X - 400f)),
            origin.Y + _resourcesButton.Size.Y + 6f);
    }

    void FillResources()
    {
        Clear(_resourcesList);
        var resourceTitle = Ui.Label("Resources", 15, Ui.Accent);
        resourceTitle.HorizontalAlignment = HorizontalAlignment.Center;
        resourceTitle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _resourcesList.AddChild(resourceTitle);
        ResourceRow("Food", $"{_state.Food:0}", _state.Food > 0);
        ResourceRow("Stone", $"{_state.Stone:0}", _state.Stone > 0);
        ResourceRow("Logs", $"{_state.Logs:0}", _state.Logs > 0);
    }

    void ToggleEdit()
    {
        MelvorModLoader.Log.Write("[MelvorTown] Move pressed, was " + _view.Editing);
        _view.SetEditing(!_view.Editing);
        _moveButton.Text = _view.Editing ? "Done" : "Move";
        Refresh();
    }

    void OpenBuilding(string key)
    {
        switch (key)
        {
            case "house1": OpenHouse("Cottage", 2, "cottage"); break;
            case "house2": OpenHouse("Timber House", 4, "timber"); break;
            case "house3": OpenHouse("Manor", 8, "manor"); break;
            case "farm1":
            case "farm2": OpenFarm(); break;
            case "merchant": OpenMerchant(); break;
            case "trees1":
            case "trees2": OpenGrove(); break;
            case "townhall": OpenTownHall(); break;
            case "quarry": OpenQuarry(); break;
            case "school": OpenSchool(); break;
            case "balloon": OpenBalloon(); break;
        }
    }

    void OpenHouse(string name, int capacity, string upgradeId)
    {
        OpenWindow(name, body =>
        {
            void Render()
            {
                Clear(body);
                body.AddChild(Ui.Label($"+{capacity} population capacity", 15));
                body.AddChild(Ui.Label($"Population: {_state.Population} / {_state.Capacity}", 14, Ui.Text));
                body.AddChild(Ui.Label("Houses raise the population the town can support. Food and schools decide how fast it fills.", 13, Ui.Muted));
                AddUpgradeButton(body, upgradeId, Render);
            }
            Render();
        });
    }

    void AddUpgradeButton(VBoxContainer body, string id, Action render)
    {
        UpgradeDef? def = TownState.Upgrades.FirstOrDefault(u => u.Id == id);
        if (def == null) return;

        if (_state.Count(id) >= def.Max)
        {
            body.AddChild(Ui.Label("Fully built", 12, Ui.Muted));
            return;
        }

        bool can = _state.CanBuy(def, out string reason);
        var button = Ui.Button($"Build {def.Name} - {def.FoodCost} food", () =>
        {
            if (!_state.Buy(id, out _)) return;
            _state.Save();
            render();
        });
        button.Disabled = !can;
        body.AddChild(button);

        if (!can) body.AddChild(Ui.Label(reason, 11, Ui.Muted));
    }

    void OpenFarm()
    {
        OpenWindow("Farm", body =>
        {
            void Render()
            {
                Clear(body);
                body.AddChild(Ui.Label($"Farms: {_state.Farms}    Food: {_state.Food:0}", 15));
                body.AddChild(Ui.Label("Each farm grows carrots every 8 seconds. Chickens add a little food on their own.", 13, Ui.Muted));

                var harvest = Ui.Button(
                    _state.HarvestCooldown > 0
                        ? $"Harvest in {_state.HarvestCooldown:0}s"
                        : "Harvest now (+4 food per farm)",
                    () =>
                    {
                        _state.Food += _state.Farms * 4;
                        _state.HarvestCooldown = 20;
                        _state.Save();
                        Render();
                    });
                harvest.Disabled = _state.HarvestCooldown > 0;
                body.AddChild(harvest);
                AddUpgradeButton(body, "farm", Render);
            }
            Render();
        });
    }

    void OpenMerchant()
    {
        OpenWindow("Travelling Merchant", body =>
        {
            void Render()
            {
                Clear(body);
                if (!_state.MerchantHere)
                {
                    body.AddChild(Ui.Label($"The merchant is on the road. Back in about {Duration(_state.MerchantTimer)}.", 14));
                    return;
                }

                body.AddChild(Ui.Label($"The cart leaves in {Duration(_state.MerchantLeft)}.", 14, Ui.Accent));
                body.AddChild(Ui.Label("Six items, limited stock. New stock every visit.", 13, Ui.Muted));

                if (_state.Offers.Count == 0) MerchantStock.Roll(_state);

                foreach (MerchantOffer offer in _state.Offers)
                {
                    var row = new HBoxContainer();
                    row.AddThemeConstantOverride("separation", 8);

                    Texture2D? icon = offer.TownItem ? _art.GetValueOrDefault("tab") : MerchantStock.IconFor(offer);
                    row.AddChild(Ui.Icon(icon, 34));

                    var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
                    text.AddThemeConstantOverride("separation", 1);
                    text.AddChild(Ui.Label(offer.Name, 14));
                    if (offer.Description.Length > 0)
                        text.AddChild(Ui.Label(offer.Description, 12, Ui.Muted));
                    int left = offer.Quantity - offer.Bought;
                    string leftText = left <= 0
                        ? "Sold out"
                        : offer.PackSize > 1 ? $"{left} pack(s) left" : $"{left} left";
                    text.AddChild(Ui.Label(leftText, 11, left > 0 ? Ui.Muted : Ui.Bad));
                    row.AddChild(text);

                    long price = MerchantStock.PriceOf(_state, offer);
                    var buy = Ui.Button($"{price:N0} GP", () =>
                    {
                        MerchantStock.Buy(_state, offer, out _);
                        Render();
                    });
                    buy.Disabled = left <= 0 || MerchantStock.GoldAmount() < price;
                    buy.CustomMinimumSize = new Vector2(110, 0);
                    row.AddChild(buy);

                    body.AddChild(row);
                }

                var refresh = Ui.Button("Refresh stock (test)", () =>
                {
                    MerchantStock.Roll(_state);
                    Render();
                });
                refresh.AddThemeColorOverride("font_color", Ui.Muted);
                body.AddChild(refresh);
            }
            Render();
        });
    }

    void OpenQuarry()
    {
        OpenWindow("Quarry", body =>
        {
            void Render()
            {
                Clear(body);
                body.AddChild(Ui.Label($"Stone: {_state.Stone:0}", 15));
                body.AddChild(Ui.Label("Break out stone blocks for the town's building work.", 13, Ui.Muted));
                var mine = Ui.Button(
                    _state.QuarryCooldown > 0 ? $"Mine in {_state.QuarryCooldown:0}s" : "Mine stone (+5)",
                    () =>
                    {
                        _state.Stone += 5;
                        _state.QuarryCooldown = 60;
                        _state.Save();
                        Render();
                    });
                mine.Disabled = _state.QuarryCooldown > 0;
                body.AddChild(mine);
            }
            Render();
        });
    }

    void OpenTownHall()
    {
        OpenWindow("Town Hall", body =>
        {
            void Render()
            {
                Clear(body);
                body.AddChild(Ui.Label($"Town Hall - Level {_state.TownHallLevel}", 18, Ui.Accent));
                body.AddChild(Ui.Label($"Town tier: {_state.Tier} - {_state.TierName}", 14));
                body.AddChild(Ui.Label($"Population: {_state.Population} / {_state.Capacity}", 14));
                body.AddChild(Ui.Label(NextTownHallText(), 13, Ui.Muted));

                if (_state.TownHallLevel < 4)
                {
                    int cost = _state.TownHallCost;
                    var upgrade = Ui.Button(
                        $"Upgrade to level {_state.TownHallLevel + 1} - {cost:N0} GP",
                        () =>
                        {
                            if (!_state.CanUpgradeTownHall || !MerchantStock.Spend(cost)) return;
                            _state.TownHallLevel += 1;
                            _state.Save();
                            Render();
                        });
                    upgrade.Disabled = !_state.CanUpgradeTownHall || MerchantStock.GoldAmount() < cost;
                    body.AddChild(upgrade);
                }

                body.AddChild(Ui.Label("Buildings", 14, Ui.Accent));
                foreach (UpgradeDef def in TownState.Upgrades)
                {
                    if (!_state.Has(def.Id)) continue;
                    body.AddChild(Ui.Label($"{def.Name} x{_state.Count(def.Id)}", 13, Ui.Text));
                }
            }
            Render();
        });
    }

    string NextTownHallText()
    {
        if (_state.TownHallLevel >= 4) return "The town hall is fully upgraded.";

        string requirement = _state.TownHallLevel switch
        {
            1 => "population 6, cottage and farm",
            2 => "population 12, timber house and school",
            3 => "population 20, manor and hot air balloon",
            _ => "",
        };

        return _state.RequirementTier > _state.TownHallLevel
            ? $"Ready to upgrade. The next tier also requires {requirement}."
            : $"Next tier requires {requirement}.";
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

    void OpenGrove()
    {
        OpenWindow("Tree Grove", body =>
        {
            void Render()
            {
                Clear(body);
                body.AddChild(Ui.Label($"Grove plots: {_state.Groves}", 15));
                body.AddChild(Ui.Label("Forage the grove for mushrooms, berries and firewood.", 13, Ui.Muted));
                var forage = Ui.Button(
                    _state.ForageCooldown > 0 ? $"Forage in {_state.ForageCooldown:0}s" : "Forage (+4 food)",
                    () =>
                    {
                        _state.Food += 4;
                        _state.ForageCooldown = 60;
                        _state.Save();
                        Render();
                    });
                forage.Disabled = _state.ForageCooldown > 0;
                body.AddChild(forage);

                var chop = Ui.Button(
                    _state.LogsCooldown > 0 ? $"Chop in {_state.LogsCooldown:0}s" : "Gather logs (+5)",
                    () =>
                    {
                        _state.Logs += 5;
                        _state.LogsCooldown = 60;
                        _state.Save();
                        Render();
                    });
                chop.Disabled = _state.LogsCooldown > 0;
                body.AddChild(chop);
                AddUpgradeButton(body, "grove", Render);
            }
            Render();
        });
    }

    void OpenSchool()
    {
        OpenWindow("School", body =>
        {
            void Render()
            {
                Clear(body);
                body.AddChild(Ui.Label($"Lessons funded: {_state.Lessons} / 3", 15));
                body.AddChild(Ui.Label($"Population grows {15 * (1 - 0.1 * _state.Lessons):0}% faster than an unschooled town.", 13, Ui.Muted));

                var fund = Ui.Button("Fund a lesson - 80 food", () =>
                {
                    if (_state.Food < 80 || _state.Lessons >= 3) return;
                    _state.Food -= 80;
                    _state.Lessons += 1;
                    _state.Save();
                    Render();
                });
                fund.Disabled = _state.Food < 80 || _state.Lessons >= 3;
                body.AddChild(fund);
                AddUpgradeButton(body, "school", Render);
            }
            Render();
        });
    }

    void OpenBalloon()
    {
        OpenWindow("Hot Air Balloon", body =>
        {
            void Render()
            {
                Clear(body);
                body.AddChild(Ui.Label("The balloon watches the roads for merchants.", 14));
                body.AddChild(Ui.Label("\"A speck on the horizon!\" it says, mostly to itself.", 13, Ui.Muted));
                var scout = Ui.Button(
                    _state.ScoutCooldown > 0 ? $"Scout in {_state.ScoutCooldown:0}s" : "Scout for a merchant",
                    () =>
                    {
                        _state.MerchantHere = true;
                        _state.MerchantLeft = Math.Max(_state.MerchantLeft, 30);
                        _state.ScoutCooldown = 120;
                        _state.Save();
                        Render();
                    });
                scout.Disabled = _state.ScoutCooldown > 0 || _state.MerchantHere;
                body.AddChild(scout);
                AddUpgradeButton(body, "balloon", Render);
            }
            Render();
        });
    }

    void OpenBuild()
    {
        OpenWindow("Buildings to build", body =>
        {
            void Render()
            {
                Clear(body);

                List<UpgradeDef> pending = TownState.Upgrades
                    .Where(def => _state.Count(def.Id) < def.Max)
                    .ToList();

                if (pending.Count == 0)
                {
                    body.AddChild(Ui.Label("Every building is already built.", 13, Ui.Muted));
                    return;
                }

                body.AddChild(Ui.Label(
                    $"Population {_state.Population} / {_state.Capacity}    Food {_state.Food:0}",
                    14, Ui.Muted));

                foreach (UpgradeDef def in pending)
                {
                    var row = new HBoxContainer();
                    row.AddThemeConstantOverride("separation", 10);

                    var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
                    text.AddThemeConstantOverride("separation", 1);
                    text.AddChild(Ui.Label(def.Name, 15));

                    var desc = Ui.Label(def.Description, 12, Ui.Muted);
                    desc.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                    desc.CustomMinimumSize = new Vector2(320, 0);
                    text.AddChild(desc);

                    bool can = _state.CanBuy(def, out string reason);
                    if (!can) text.AddChild(Ui.Label(reason, 11, Ui.Bad));
                    row.AddChild(text);

                    var buy = Ui.Button($"{def.FoodCost} food", () =>
                    {
                        if (!_state.Buy(def.Id, out _)) return;
                        _state.Save();
                        Render();
                    });
                    buy.Disabled = !can;
                    buy.CustomMinimumSize = new Vector2(120, 0);
                    row.AddChild(buy);

                    body.AddChild(row);
                }
            }
            Render();
        });
    }

    void OpenUpgrades()
    {
        OpenWindow("Upgrades available", body =>
        {
            void Render()
            {
                Clear(body);
                List<UpgradeDef> available = TownState.Upgrades
                    .Where(def => _state.CanBuy(def, out _))
                    .ToList();

                if (available.Count == 0)
                {
                    body.AddChild(Ui.Label("Nothing is available right now. Grow the town or gather more food.", 13, Ui.Muted));
                    return;
                }

                body.AddChild(Ui.Label($"Population {_state.Population} / {_state.Capacity}    Food {_state.Food:0}", 14, Ui.Muted));

                foreach (UpgradeDef def in available)
                {
                    var row = new HBoxContainer();
                    row.AddThemeConstantOverride("separation", 10);

                    var name = Ui.Label(def.Name, 15);
                    name.CustomMinimumSize = new Vector2(120, 0);
                    row.AddChild(name);

                    var desc = Ui.Label(def.Description, 12, Ui.Muted);
                    desc.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                    desc.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                    row.AddChild(desc);

                    var buy = Ui.Button($"{def.FoodCost} food", () =>
                    {
                        _state.Buy(def.Id, out _);
                        _state.Save();
                        Render();
                    });
                    buy.CustomMinimumSize = new Vector2(120, 0);
                    row.AddChild(buy);

                    body.AddChild(row);
                }
            }
            Render();
        });
    }

    void OpenSettings()
    {
        OpenWindow("Town Settings", body =>
        {
            void Render()
            {
                Clear(body);

                var rates = new CheckButton { Text = "Show food per minute", ButtonPressed = _state.ShowRates };
                rates.AddThemeFontSizeOverride("font_size", 14);
                rates.Toggled += on =>
                {
                    _state.ShowRates = on;
                    _state.Save();
                };
                body.AddChild(rates);

                var pause = new CheckButton { Text = "Pause the town", ButtonPressed = _state.Paused };
                pause.AddThemeFontSizeOverride("font_size", 14);
                pause.Toggled += on =>
                {
                    _state.Paused = on;
                    _state.Save();
                };
                body.AddChild(pause);

                body.AddChild(Ui.Label("The town keeps growing while this page is closed, and catches up on time spent offline (up to 8 hours).", 12, Ui.Muted));

                bool confirming = false;
                Button reset = null!;
                reset = Ui.Button("Reset the town", () =>
                {
                    if (!confirming)
                    {
                        confirming = true;
                        reset.Text = "Click again to confirm reset";
                        return;
                    }
                    _state.Reset();
                    _state.Save();
                    Render();
                });
                reset.AddThemeColorOverride("font_color", Ui.Bad);
                body.AddChild(reset);
            }
            Render();
        });
    }

    static void Clear(Node node)
    {
        foreach (Node child in node.GetChildren())
        {
            node.RemoveChild(child);
            child.QueueFree();
        }
    }

    void OpenWindow(string title, Action<VBoxContainer> build)
    {
        CloseWindow();
        _relicPanel.Visible = false;
        _buildingsPanel.Visible = false;
        _resourcesPanel.Visible = false;
        _popupHost.Visible = true;

        _popupPanel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(560, 0),
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        _popupPanel.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel, Ui.Border, 6, 2));
        _popupCenter.AddChild(_popupPanel);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 16);
        margin.AddThemeConstantOverride("margin_right", 16);
        margin.AddThemeConstantOverride("margin_top", 12);
        margin.AddThemeConstantOverride("margin_bottom", 14);
        _popupPanel.AddChild(margin);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 10);
        margin.AddChild(column);

        var header = new HBoxContainer();
        header.AddChild(new Control { CustomMinimumSize = new Vector2(34, 0) });

        var titleLabel = Ui.Label(title, 20, Ui.Accent);
        titleLabel.HorizontalAlignment = HorizontalAlignment.Center;
        titleLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        header.AddChild(titleLabel);

        var close = Ui.Button("X", CloseWindow, 14);
        close.CustomMinimumSize = new Vector2(34, 30);
        header.AddChild(close);
        column.AddChild(header);

        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", 8);
        column.AddChild(body);

        build(body);
    }

    void CloseWindow()
    {
        if (_popupPanel != null && GodotObject.IsInstanceValid(_popupPanel))
        {
            _popupCenter.RemoveChild(_popupPanel);
            _popupPanel.QueueFree();
        }
        _popupPanel = null;
        _popupHost.Visible = false;
    }

    sealed class CogButton : Button
    {
        public CogButton()
        {
            Flat = true;
            FocusMode = FocusModeEnum.None;
            MouseDefaultCursorShape = CursorShape.PointingHand;
            AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
            AddThemeStyleboxOverride("hover", Ui.Box(new Color(1, 1, 1, 0.08f), Colors.Transparent, 4, 0));
            AddThemeStyleboxOverride("pressed", Ui.Box(new Color(1, 1, 1, 0.12f), Colors.Transparent, 4, 0));
            AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
            Resized += QueueRedraw;
        }

        public override void _Draw()
        {
            Vector2 center = Size / 2f;
            float r = Mathf.Min(Size.X, Size.Y) * 0.24f;
            Color color = new(0.886f, 0.859f, 0.804f);

            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.Pi / 4f;
                var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                DrawLine(center + dir * r * 0.9f, center + dir * r * 1.45f, color, 3f);
            }
            DrawCircle(center, r, color);
            DrawCircle(center, r * 0.45f, new Color(0.11f, 0.10f, 0.09f));
        }
    }
}
