using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Components.Inventories;
using GamesByMalcs.Melvor2.Data.Currencies;
using GamesByMalcs.Melvor2.Data.Items;
using GamesByMalcs.Melvor2.Entities.Bank;
using Godot;
using MelvorModLoader;

namespace MelvorTown;

internal static class MerchantStock
{
    internal sealed record TownItem(string Id, string Name, string Description, long Price);

    internal sealed record PlaceholderItem(string Id, string Name, string Description, long Price);

    internal static readonly TownItem[] TownItems =
    {
        new("sickle", "Golden Sickle", "Farms produce 25% more food.", 750),
        new("charter", "Town Charter", "+3 population capacity.", 900),
        new("banner", "Festival Banner", "Population grows 20% faster.", 850),
        new("ledger", "Merchant's Ledger", "10% off everything the merchant sells.", 1100),
        new("horseshoe", "Lucky Horseshoe", "Merchants visit 25% more often.", 650),
        new("quarrydeed", "Quarry Deed", "+1 food from every farm.", 1000),
    };

    static Game? CurrentGame => GameAccess.CurrentGame;

    static BankEntity? Bank() =>
        CurrentGame?.Entities.GetAllObjects().OfType<BankEntity>().FirstOrDefault();

    static Currency? Gold()
    {
        Game? game = CurrentGame;
        return game != null && game.Data.TryGetObject<Currency>("MelvorBase:GoldPieces", out Currency? gold)
            ? gold
            : null;
    }

    public static long GoldAmount()
    {
        BankEntity? bank = Bank();
        Currency? gold = Gold();
        return bank == null || gold == null ? 0 : bank.Wallet.GetQuantity(gold);
    }

    public static bool Spend(long amount)
    {
        BankEntity? bank = Bank();
        Currency? gold = Gold();
        if (bank == null || gold == null || bank.Wallet.GetQuantity(gold) < amount) return false;
        bank.Wallet.RemoveQuantity(gold, amount);
        return true;
    }

    static Dictionary<string, Item>? _itemsByName;

    static Dictionary<string, Item> ItemIndex()
    {
        if (_itemsByName != null) return _itemsByName;

        _itemsByName = new Dictionary<string, Item>(StringComparer.OrdinalIgnoreCase);
        Game? game = CurrentGame;
        if (game == null) return _itemsByName;

        foreach (Item item in game.Data.GetDataRegistryOutput<Item>().GetAllObjects())
        {
            if (item == Item.Placeholder) continue;
            string name = item.DisplayName.ToString();
            if (name.Length > 0 && !_itemsByName.ContainsKey(name))
                _itemsByName[name] = item;
        }
        return _itemsByName;
    }

    static Item? FindItemForOffer(MerchantOffer offer)
    {
        if (offer.TownItem) return null;
        if (ItemIndex().TryGetValue(offer.Name, out Item? exact)) return exact;

        // Fall back to the first word of the id ("penril-herb-seed" -> "penril")
        // so display-name differences between the database and the game do not
        // stop the item from being found.
        string core = offer.Id.Split('-')[0];
        return ItemIndex().Values.FirstOrDefault(i =>
        {
            string name = i.DisplayName.ToString();
            return name.Contains(core, StringComparison.OrdinalIgnoreCase) &&
                   name.Contains("seed", StringComparison.OrdinalIgnoreCase);
        });
    }

    public static Texture2D? IconFor(MerchantOffer offer) => FindItemForOffer(offer)?.Icon;

    public static long PriceOf(TownState state, MerchantOffer offer) =>
        state.HasPerk("ledger") ? (long)Math.Ceiling(offer.Price * 0.9) : offer.Price;

    public static bool IsKnown(MerchantOffer offer)
    {
        if (offer.TownItem) return TownItems.Any(t => t.Id == offer.Id);
        MerchantDatabase.Entry? entry = MerchantDatabase.Items.FirstOrDefault(e => e.Id == offer.Id);
        return entry != null && offer.Quantity == entry.Limit && offer.PackSize == entry.PackSize;
    }

    public static void Roll(TownState state)
    {
        var offers = new List<MerchantOffer>();

        foreach (TownItem town in TownItems
                     .Where(t => !state.HasPerk(t.Id))
                     .OrderBy(_ => Random.Shared.Next())
                     .Take(2))
        {
            offers.Add(new MerchantOffer
            {
                Id = town.Id,
                Name = town.Name,
                Description = town.Description,
                Price = town.Price,
                Quantity = 1,
                TownItem = true,
            });
        }

        int target = state.MerchantSlots;

        foreach (MerchantDatabase.Entry entry in MerchantDatabase.Items.OrderBy(_ => Random.Shared.Next()))
        {
            if (offers.Count >= target) break;
            offers.Add(new MerchantOffer
            {
                Id = entry.Id,
                Name = entry.Name,
                Description = entry.Description,
                Price = entry.Price,
                Quantity = entry.Limit,
                PackSize = entry.PackSize,
            });
        }

        state.Offers = offers.Take(target).ToList();
        state.Save();
    }

    public static bool Buy(TownState state, MerchantOffer offer, out string message)
    {
        if (offer.Bought >= offer.Quantity) { message = "Sold out."; return false; }

        long price = PriceOf(state, offer);
        if (!Spend(price)) { message = "Not enough gold."; return false; }

        if (offer.TownItem)
        {
            state.Perks.Add(offer.Id);
            message = "Relic acquired.";
        }
        else
        {
            BankEntity? bank = Bank();
            Item? item = FindItemForOffer(offer);
            if (bank != null && item != null)
            {
                int added = bank.Inventory.AddQuantity(item, offer.PackSize, AddItemFlags.Found);
                MelvorModLoader.Log.Write($"[MelvorTown] merchant add {item.Id} x{offer.PackSize} -> {added}");
                message = $"Bought {offer.PackSize} x {item.DisplayName}.";
            }
            else
            {
                string core = offer.Id.Split('-')[0];
                string candidates = string.Join(", ", ItemIndex().Values
                    .Where(i => i.DisplayName.ToString().Contains(core, StringComparison.OrdinalIgnoreCase))
                    .Take(6)
                    .Select(i => $"{i.Id}={i.DisplayName}"));
                MelvorModLoader.Log.Write($"[MelvorTown] merchant no item for {offer.Id} ({offer.Name}); candidates: {candidates}");
                message = "Placeholder purchase recorded.";
            }
        }

        offer.Bought += 1;
        state.Save();
        return true;
    }
}
