namespace MelvorTown;

/// <summary>
/// The merchant's regular stock. Prices are per pack for now; real item grants
/// and balanced prices come later.
/// </summary>
internal static class MerchantDatabase
{
    internal sealed record Entry(string Id, string Name, string Description, int PackSize, long Price, int Limit);

    internal static readonly Entry[] Items =
    {
        new("penril-herb-seed", "Penril Herb Seed", "Pack of 2 herb seeds.", 2, 1, 2),
        new("sourweed-herb-seed", "Sourweed Herb Seed", "Pack of 2 herb seeds.", 2, 1, 2),
        new("mantalyme-herb-seed", "Mantalyme Herb Seed", "Pack of 2 herb seeds.", 2, 1, 2),
        new("nomel-herb-seed", "Nomel Herb Seed", "Pack of 2 herb seeds.", 2, 1, 2),
        new("oxilyme-herb-seed", "Oxilyme Herb Seed", "Pack of 2 herb seeds.", 2, 1, 1),
        new("sporlyle-herb-seed", "Sporlyle Herb Seed", "Pack of 2 herb seeds.", 2, 1, 1),
        new("larx-herb-seed", "Larx Herb Seed", "Pack of 2 herb seeds.", 2, 1, 1),
        new("barrentoe-herb-seed", "Barrentoe Herb Seed", "Pack of 2 herb seeds.", 2, 1, 1),

        new("banana-tree-seed", "Banana Tree Seed", "Single tree seed.", 1, 1, 1),
        new("apple-tree-seed", "Apple Tree Seed", "Single tree seed.", 1, 1, 1),
        new("cherry-tree-seed", "Cherry Tree Seed", "Single tree seed.", 1, 1, 1),
        new("peach-tree-seed", "Peach Tree Seed", "Single tree seed.", 1, 1, 1),
        new("orange-tree-seed", "Orange Tree Seed", "Single tree seed.", 1, 1, 1),
        new("mango-tree-seed", "Mango Tree Seed", "Single tree seed.", 1, 1, 1),
    };
}
