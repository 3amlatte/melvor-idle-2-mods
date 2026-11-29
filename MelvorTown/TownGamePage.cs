using GamesByMalcs.Melvor2.Components.MasteryGuild;
using GamesByMalcs.Melvor2.Components.Milestones;
using GamesByMalcs.Melvor2.Components.Statistics;
using GamesByMalcs.Melvor2.Data;
using GamesByMalcs.Melvor2.GameMenus;
using GamesByMalcs.Melvor2.GameMenus.Footer;
using GamesByMalcs.Melvor2.GameMenus.Header;
using GamesByMalcs.Melvor2.GameMenus.Pages;
using GamesByMalcs.Melvor2.GameMenus.Widgets;
using Godot;

namespace MelvorTown;

/// <summary>
/// Makes the town a real game page: the town tab swaps the main view exactly like
/// Bank or Shop, instead of drawing an overlay on top of the current page.
/// </summary>
internal sealed class TownGamePage : GamePage
{
    static readonly DataNamespace TownNamespace = new("MelvorTown", "Melvor Town", true);

    readonly TownActivePage _active;

    public TownGamePage(TownPanel panel, Texture2D? icon)
        : base(TownNamespace, "Town")
    {
        _active = new TownActivePage(panel, icon);
    }

    public override ActiveGamePage GetActivePage() => _active;
}

internal static class TownBackground
{
    public static void MakeCrisp(GameView view)
    {
        Sprite2D? sprite = FindSprite(view.Background);
        if (sprite != null) sprite.TextureFilter = CanvasItem.TextureFilterEnum.Linear;
    }

    public static void Restore(GameView view)
    {
        Sprite2D? sprite = FindSprite(view.Background);
        if (sprite != null) sprite.TextureFilter = CanvasItem.TextureFilterEnum.Linear;
    }

    static Sprite2D? FindSprite(Node node)
    {
        foreach (Node child in node.GetChildren())
        {
            if (child is Sprite2D sprite) return sprite;
            Sprite2D? found = FindSprite(child);
            if (found != null) return found;
        }
        return null;
    }
}

internal sealed class TownActivePage : ActiveGamePage
{
    readonly TownPanel _panel;
    readonly Texture2D? _icon;

    public TownActivePage(TownPanel panel, Texture2D? icon)
    {
        _panel = panel;
        _icon = icon;
    }

    public override bool HasStatistics => false;

    public override bool HasTutorial => false;

    protected override void SetMainView(GameView gameView)
    {
        if (_panel.GetParent() != null && _panel.GetParent() != gameView.EntityViewContainer)
            _panel.GetParent().RemoveChild(_panel);

        if (_panel.GetParent() != gameView.EntityViewContainer)
            gameView.EntityViewContainer.AddChild(_panel);

        _panel.Open();
    }

    protected override void CleanupMainView(GameView gameView)
    {
        if (_panel.GetParent() == gameView.EntityViewContainer)
            gameView.EntityViewContainer.RemoveChild(_panel);

        _panel.Close();
    }

    protected override void SetHeader(GameHeader header)
    {
        header.SetTitle("Melvor Town");
        if (_icon != null) header.SetPageIcon(_icon);
        header.MilestonesButtonDisabled = true;
        header.MasteryButtonDisabled = true;
        header.StatisticsButtonDisabled = true;
        header.TutorialButtonDisabled = true;
    }

    protected override void CleanupHeader(GameHeader header) { }

    protected override void SetBackground(GameView gameView)
    {
        gameView.BlurPanel.Visible = false;

        Texture2D? background = _panel.BackgroundForTier(_panel.Tier);
        if (background != null)
        {
            gameView.Background.RequestStaticBackground(background);
            TownBackground.MakeCrisp(gameView);
        }
    }

    protected override void CleanupBackground(GameView gameView)
    {
        gameView.Background.RequestEmptyBackground();
        TownBackground.Restore(gameView);
    }

    protected override void SetWidgets(WidgetsView widgets) { }

    protected override void CleanupWidgets(WidgetsView widgets) { }

    protected override void SetFooter(GameFooter footer) { }

    protected override void CleanupFooter(GameFooter footer) { }

    protected override void SetMilestones(MilestonesMenu milestones) { }

    protected override void CleanupMilestones(MilestonesMenu milestones) { }

    protected override void SetMasteryGuild(MasteryGuildMenu masteryGuild) { }

    protected override void CleanupMasteryGuild(MasteryGuildMenu masteryGuild) { }

    public override void SetStatistics(StatisticsMenu statistics) { }

    public override void OpenTutorial() { }

    public override void CloseExclusiveModals() { }
}
