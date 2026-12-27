using System.Reflection;
using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Data.Currencies;
using GamesByMalcs.Melvor2.Data.Items;

namespace OSAAT;

/// <summary>
/// OSAAT characters sell everything to the shop for 2.5x the normal price.
/// The boost is applied to item sell values while an OSAAT save is active and restored on detach.
/// </summary>
internal sealed class PriceBoost
{
    public const double Multiplier = 2.5;

    static readonly PropertyInfo? s_sellsFor = typeof(Item).GetProperty("SellsFor",
        BindingFlags.Public | BindingFlags.Instance);

    readonly Dictionary<Item, CurrencyQuantity> _original = new();

    public static long Boosted(long normal) =>
        normal <= 0 ? 0 : (long)Math.Round(normal * Multiplier, MidpointRounding.AwayFromZero);

    public void Apply(Game game, Action<string> log)
    {
        try
        {
            foreach (Item item in game.Data.GetDataRegistryOutput<Item>().GetAllObjects())
            {
                CurrencyQuantity sellsFor = item.SellsFor;
                if (sellsFor == null || sellsFor.Quantity <= 0) continue;
                if (_original.ContainsKey(item)) continue;

                long boosted = Boosted(sellsFor.Quantity);
                if (SetSellsFor(item, new CurrencyQuantity(sellsFor.Currency, boosted)))
                    _original[item] = sellsFor;
                else
                    log($"Could not boost the sell price of {item.DisplayName.Singular}.");
            }
            log($"Applied the 2.5x shop sell price to {_original.Count} items.");
        }
        catch (Exception e)
        {
            log("Price boost failed: " + e.Message);
        }
    }

    public void Restore()
    {
        foreach (var (item, original) in _original)
        {
            try { SetSellsFor(item, original); } catch { }
        }
        _original.Clear();
    }

    static bool SetSellsFor(Item item, CurrencyQuantity value)
    {
        if (s_sellsFor == null) return false;
        try
        {
            s_sellsFor.SetValue(item, value);
            return true;
        }
        catch
        {
            FieldInfo? field = typeof(Item).GetField("<SellsFor>k__BackingField",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null) return false;
            field.SetValue(item, value);
            return true;
        }
    }
}
