using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Data.Items;
using MelvorModLoader;

namespace FeatherValue;

/// <summary>
/// A very simple mod: Feathers sell for 4 GP, the price they had in the demo.
/// With Mod Viewer installed, the value can be changed in this mod's settings.
/// </summary>
public sealed class FeatherValueMod : IMod
{
    const string FeatherId = "MelvorBase:Feathers";

    ModContext _ctx = null!;
    Settings _settings = new();
    string _settingsPath = "";
    DateTime _settingsStamp;
    Game? _game;
    long _appliedPrice = -1;
    int _frame;

    public void OnLoad(ModContext ctx)
    {
        _ctx = ctx;
        _settingsPath = Path.Combine(ctx.Directory, "settings.json");
        _settings = Settings.Load(_settingsPath, ctx.Log);
        _settingsStamp = File.GetLastWriteTimeUtc(_settingsPath);

        ctx.Frame += OnFrame;
        ctx.Log($"Loaded. Feathers sell for {_settings.Price} GP.");
    }

    void OnFrame()
    {
        if (++_frame % 30 != 0) return;   // twice a second
        ReloadSettingsIfChanged();
        TryApply();
    }

    void ReloadSettingsIfChanged()
    {
        try
        {
            DateTime stamp = File.GetLastWriteTimeUtc(_settingsPath);
            if (stamp == _settingsStamp) return;

            _settingsStamp = stamp;
            Settings loaded = Settings.Load(_settingsPath, _ctx.Log);
            if (loaded.Price == _settings.Price) return;

            _settings = loaded;
            _ctx.Log($"Feather sale price changed to {_settings.Price} GP.");
        }
        catch (Exception e)
        {
            _ctx.Log($"Could not reload settings.json: {e.Message}");
        }
    }

    void TryApply()
    {
        Game? game = GameAccess.CurrentGame;
        if (game is not { IsSaveLoaded: true }) return;

        long price = _settings.Price;
        if (ReferenceEquals(game, _game) && price == _appliedPrice) return;

        try
        {
            if (!game.Data.TryGetObject<Item>(FeatherId, out Item? feathers))
            {
                _ctx.Log("The Feathers item was not found; the sale price was not changed.");
                return;
            }

            Accessors.SetQuantity(feathers.SellsFor, price);
            _game = game;
            _appliedPrice = price;
            _ctx.Log($"Feathers now sell for {price} GP.");
        }
        catch (Exception e)
        {
            _ctx.Log($"Could not change the Feathers sale price: {e.GetType().Name}: {e.Message}");
        }
    }
}
