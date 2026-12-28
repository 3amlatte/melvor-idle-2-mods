using System.Reflection;
using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Components.ArtisanAction;
using GamesByMalcs.Melvor2.Components.Experience;
using GamesByMalcs.Melvor2.Components.Shop;
using GamesByMalcs.Melvor2.Conditions;
using GamesByMalcs.Melvor2.Data;
using GamesByMalcs.Melvor2.Data.Currencies;
using GamesByMalcs.Melvor2.Data.Items;
using GamesByMalcs.Melvor2.Data.Recipes;
using GamesByMalcs.Melvor2.DataStructures;
using GamesByMalcs.Melvor2.Entities;
using GamesByMalcs.Melvor2.Entities.Cooking;
using GamesByMalcs.Melvor2.Entities.Farming;
using GamesByMalcs.Melvor2.Entities.Firemaking;
using GamesByMalcs.Melvor2.Entities.Fishing;
using GamesByMalcs.Melvor2.Entities.Herblore;
using GamesByMalcs.Melvor2.Entities.Hunting;
using GamesByMalcs.Melvor2.Entities.Mining;
using GamesByMalcs.Melvor2.Entities.Ranching;
using GamesByMalcs.Melvor2.Entities.Shop;
using GamesByMalcs.Melvor2.Entities.Woodcutting;
using GamesByMalcs.Melvor2.Localization;
using Godot;

namespace OSAAT;

/// <summary>
/// Adds OSAAT material shops under the Shop's "Items & Materials" category, with one
/// subcategory per skill. Only materials needed directly or indirectly for Shop
/// upgrades (tools, stations, farming/mill/hunting upgrades and other Shop purchase
/// upgrades) are stocked, without selling unrelated goods or gear.
/// </summary>
internal static class ShopAdditions
{
    sealed record Stock(string SkillLocalId, string CategoryLocalId, string Label, string Blurb, IReadOnlyList<Item> Items);

    sealed class FillJob
    {
        public required ulong Id;
        public required ShopSubcategoryView View;
        public required ShopSubcategory Subcategory;
        public GridContainer? Grid;
        public PackedScene? Scene;
        public int Index;
    }

    sealed class CategoryLock
    {
        public required string SkillKey;
        public required SkillUnlockCondition Condition;
        public readonly List<ShopCategoryButton> Buttons = new();
    }

    const double MaterialMarkup = 1.30;
    // 0.1.26 raised the previous marked-up price by 25%; 0.1.27 trims that
    // final price by 12%.
    const double MaterialPriceIncrease = 1.25;
    const double MaterialPriceReduction = 0.88;
    const long MaterialFrameBudgetMs = 6;

    static readonly FieldInfo? s_configSubcategories = typeof(ShopEntityConfig)
        .GetField("_subcategories", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly FieldInfo? s_configPurchases = typeof(ShopEntityConfig)
        .GetField("_purchases", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly FieldInfo? s_bySubcategory = typeof(ShopComponent)
        .GetField("_purchasesBySubcategory", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly FieldInfo? s_byCategory = typeof(ShopComponent)
        .GetField("_purchasesByCategory", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly FieldInfo? s_purchases = typeof(ShopComponent)
        .GetField("_purchases", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly FieldInfo? s_purchaseable = typeof(ShopComponent)
        .GetField("_purchaseableItems", BindingFlags.Instance | BindingFlags.NonPublic);

    static readonly PropertyInfo? s_viewSubcategory = typeof(ShopSubcategoryView)
        .GetProperty("Subcategory", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly PropertyInfo? s_viewGrid = typeof(ShopSubcategoryView)
        .GetProperty("PurchaseGridContainer", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly PropertyInfo? s_viewScene = typeof(ShopSubcategoryView)
        .GetProperty("PurchaseViewScene", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly PropertyInfo? s_categoryButtonCategory = typeof(ShopCategoryButton)
        .GetProperty("Category", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly FieldInfo? s_conditionList = typeof(ConditionGroup)
        .GetField("_conditions", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly FieldInfo? s_conditionAndList = typeof(ConditionGroup)
        .GetField("_andConditions", BindingFlags.Instance | BindingFlags.NonPublic);

    static readonly Dictionary<ShopSubcategory, List<ShopPurchase>> s_ourPurchases = new();
    static readonly List<CategoryLock> s_categoryLocks = new();
    static readonly Dictionary<ShopCategory, CategoryLock> s_lockByCategory = new();
    static readonly Queue<FillJob> s_fillQueue = new();
    static readonly HashSet<ulong> s_queuedViews = new();
    static ShopComponent? s_shop;
    static Func<string?, ShopSkillLookup>? s_lookupSkill;

    internal readonly record struct ShopSkillLookup(bool Known, bool Unlocked, string Name);

    public static void Inject(Game game, Func<string?, ShopSkillLookup> lookupSkill, Action<string> log)
    {
        Clear();
        s_lookupSkill = lookupSkill;
        try
        {
            if (!game.Entities.TryGetObjectById("MelvorBase:Shop", out GameEntity? raw) || raw is not ShopEntity entity)
            {
                log("Shop additions skipped: the Shop entity was not found.");
                return;
            }
            if (!game.Data.TryGetObject<Currency>("MelvorBase:GoldPieces", out Currency? gold))
            {
                log("Shop additions skipped: Gold Pieces were not found.");
                return;
            }
            if (s_configSubcategories == null || s_configPurchases == null || s_bySubcategory == null ||
                s_byCategory == null || s_purchases == null || s_purchaseable == null)
            {
                log("Shop additions skipped: the shop data layout is unknown for this game version.");
                return;
            }

            ShopEntityConfig config = entity.Config;
            ShopComponent shop = entity.Shop;
            s_shop = shop;
            var dataNamespace = new DataNamespace("OSAAT", "One Skill at a Time", true);
            var categoryList = s_configSubcategories.GetValue(config) as PriorityList<ShopSubcategory>;
            var purchaseList = s_configPurchases.GetValue(config) as PriorityList<ShopPurchase>;
            var purchasesBySubcategory = s_bySubcategory.GetValue(shop) as Dictionary<ShopSubcategory, IEnumerable<ShopPurchase>>;
            var purchasesByCategory = s_byCategory.GetValue(shop) as Dictionary<ShopCategory, IEnumerable<ShopPurchase>>;
            var flatPurchases = s_purchases.GetValue(shop) as List<ShopPurchase>;
            var purchaseableItems = s_purchaseable.GetValue(shop) as Dictionary<Item, List<ShopPurchase>>;
            if (categoryList == null || purchaseList == null || purchasesBySubcategory == null ||
                purchasesByCategory == null || flatPurchases == null || purchaseableItems == null)
            {
                log("Shop additions skipped: the shop component layout is unknown for this game version.");
                return;
            }

            ApplySkillLocks(config, lookupSkill, log);

            int inserted = 0;
            ShopCategory? materialsCategory = FindMaterialsCategory(config, log);
            foreach (Stock stock in BuildStock(game, log))
            {
                // All added materials live under the game's "Items and Materials"
                // category, with one subcategory per skill. Fall back to the skill's
                // own category only if that shared category cannot be found.
                ShopCategory? category = materialsCategory ?? config.Categories.FirstOrDefault(
                    c => string.Equals(c.LocalId, stock.CategoryLocalId, StringComparison.OrdinalIgnoreCase));
                if (category == null)
                {
                    log($"Shop additions: no category for {stock.SkillLocalId}.");
                    continue;
                }
                if (stock.Items.Count == 0)
                {
                    log($"Shop additions: no items for {stock.SkillLocalId}.");
                    continue;
                }

                string subLocalId = stock.SkillLocalId + "Resources";
                Texture2D? icon = stock.Items[0].Icon ?? category.Icon;
                ShopSubcategory subcategory;
                try
                {
                    subcategory = new ShopSubcategory(
                        new LocalizedString(stock.SkillLocalId),
                        icon,
                        new LocalizedString(stock.Blurb),
                        category,
                        dataNamespace,
                        subLocalId);
                    game.Data.Database.GetRegistry<ShopSubcategory>().RegisterObject(subcategory);
                }
                catch (Exception e)
                {
                    log($"Shop additions: could not create {stock.SkillLocalId} materials subcategory: {e.Message}");
                    continue;
                }
                categoryList.Insert(100_000 + inserted, subcategory);

                var ours = new List<ShopPurchase>();
                int perSkill = 0;
                foreach (Item item in stock.Items)
                {
                    try
                    {
                        string localId = stock.SkillLocalId + item.LocalId;
                        long basePrice = Math.Max(1, item.SellsFor?.Quantity ?? 1);
                        long markedUpPrice = Math.Max(1, (long)Math.Ceiling(basePrice * MaterialMarkup));
                        long increasedPrice = Math.Max(1, (long)Math.Ceiling(markedUpPrice * MaterialPriceIncrease));
                        long price = Math.Max(1, (long)Math.Ceiling(increasedPrice * MaterialPriceReduction));
                        var purchase = new ShopPurchase(
                            new LocalizedString(item.DisplayName.Singular),
                            item.Icon ?? icon,
                            new LocalizedString($"Stock {item.DisplayName.Singular} for your OSAAT run. Bought with gold."),
                            new ShopPurchaseProvides(
                                new List<ItemQuantity> { new(item, 1) },
                                new List<CurrencyQuantity>(),
                                null),
                            subcategory,
                            allowBulkPurchase: true,
                            defaultBuyLimit: 0,
                            showBuyLimit: false,
                            showPurchasedIndicator: false,
                            new ConditionGroup(Array.Empty<Condition>()),
                            new ConditionGroup(Array.Empty<Condition>()),
                            new RecipeIngredients(
                                new List<ItemQuantity>(),
                                new List<CurrencyQuantity> { new(gold, price) }),
                            dataNamespace,
                            localId);
                        game.Data.Database.GetRegistry<ShopPurchase>().RegisterObject(purchase);
                        purchaseList.Insert(100_000 + inserted * 1000 + perSkill, purchase);
                        ours.Add(purchase);
                        perSkill++;
                    }
                    catch (Exception e)
                    {
                        log($"Shop additions: skipped {item.LocalId} under {stock.SkillLocalId}: {e.Message}");
                    }
                }
                if (ours.Count == 0) continue;

                flatPurchases.AddRange(ours);
                s_ourPurchases[subcategory] = ours;
                // Let the game's ShopSubcategoryView open instantly with no heavy purchase
                // cards; our Tick fills the grid a few cards per frame instead of stalling.
                purchasesBySubcategory[subcategory] = Array.Empty<ShopPurchase>();
                purchasesByCategory[category] = config.Purchases.Where(p => p.Category == category).ToList();
                foreach (ShopPurchase purchase in ours)
                {
                    foreach (ItemQuantity provided in purchase.Provides.Items)
                    {
                        if (!purchaseableItems.TryGetValue(provided.Item, out List<ShopPurchase>? list))
                        {
                            list = new List<ShopPurchase>();
                            purchaseableItems[provided.Item] = list;
                        }
                        if (!list.Contains(purchase)) list.Add(purchase);
                    }
                }
                inserted++;
                log($"Shop additions: {stock.SkillLocalId} -> {category.DisplayName.Text} / {stock.SkillLocalId} ({ours.Count} items).");
            }
            log($"Shop additions complete: {inserted} subcategories stocked.");
        }
        catch (Exception e)
        {
            log($"Shop additions failed: {e.GetType().Name}: {e.Message}");
        }
    }

    public static void Clear()
    {
        s_ourPurchases.Clear();
        s_categoryLocks.Clear();
        s_lockByCategory.Clear();
        s_fillQueue.Clear();
        s_queuedViews.Clear();
        s_shop = null;
        s_lookupSkill = null;
    }

    static void ApplySkillLocks(ShopEntityConfig config, Func<string?, ShopSkillLookup> lookupSkill,
        Action<string> log)
    {
        int lockedCategories = 0;
        int lockedPurchases = 0;
        foreach (ShopCategory category in config.Categories)
        {
            string? key = category.Skill?.Id;
            ShopSkillLookup info = lookupSkill(key);
            if (!info.Known)
            {
                key = category.LocalId;
                info = lookupSkill(key);
            }
            if (!info.Known)
            {
                key = category.DisplayName?.Text ?? "";
                info = lookupSkill(key);
            }
            if (!info.Known || string.IsNullOrWhiteSpace(key)) continue;

            string capturedKey = key!;
            var condition = new SkillUnlockCondition(info.Name, () => lookupSkill(capturedKey).Unlocked);
            var entry = new CategoryLock { SkillKey = capturedKey, Condition = condition };
            s_categoryLocks.Add(entry);
            s_lockByCategory[category] = entry;
            AddRequirement(category.Requirements, condition);
            lockedCategories++;

            foreach (ShopPurchase purchase in config.Purchases.Where(p => p.Category == category).ToList())
            {
                AddRequirement(purchase.Requirements, condition);
                lockedPurchases++;
            }
        }
        log($"Shop skill locks: {lockedCategories} categories and {lockedPurchases} purchases follow OSAAT unlocks.");
    }

    public static void RefreshSkillLocks()
    {
        Func<string?, ShopSkillLookup>? lookup = s_lookupSkill;
        if (lookup == null) return;
        foreach (CategoryLock entry in s_categoryLocks)
        {
            entry.Condition.Refresh();
            bool unlocked = lookup(entry.SkillKey).Unlocked;
            for (int i = entry.Buttons.Count - 1; i >= 0; i--)
            {
                ShopCategoryButton button = entry.Buttons[i];
                if (!GodotObject.IsInstanceValid(button))
                {
                    entry.Buttons.RemoveAt(i);
                    continue;
                }
                try
                {
                    button.Disabled = !unlocked;
                    button.Modulate = unlocked ? Colors.White : new Color(0.62f, 0.62f, 0.62f, 0.9f);
                }
                catch { }
            }
        }
    }

    public static void ObserveNode(Node node)
    {
        try
        {
            if (node is ShopCategoryButton button)
            {
                if (s_categoryButtonCategory?.GetValue(button) is not ShopCategory category ||
                    !s_lockByCategory.TryGetValue(category, out CategoryLock? entry))
                    return;
                if (!entry.Buttons.Contains(button)) entry.Buttons.Add(button);
                bool unlocked = entry.Condition.IsMet;
                button.Disabled = !unlocked;
                button.Modulate = unlocked ? Colors.White : new Color(0.62f, 0.62f, 0.62f, 0.9f);
            }
            else if (node is ShopSubcategoryView view && s_shop != null && s_ourPurchases.Count > 0)
            {
                if (s_viewSubcategory?.GetValue(view) is not ShopSubcategory subcategory) return;
                if (!s_ourPurchases.TryGetValue(subcategory, out List<ShopPurchase>? purchases) ||
                    purchases.Count == 0)
                    return;
                ulong id = view.GetInstanceId();
                if (!s_queuedViews.Add(id)) return;
                s_fillQueue.Enqueue(new FillJob { Id = id, View = view, Subcategory = subcategory });
            }
        }
        catch { }
    }

    public static void Tick()
    {
        if (s_fillQueue.Count == 0) return;
        ShopComponent? shop = s_shop;
        if (shop == null)
        {
            s_fillQueue.Clear();
            s_queuedViews.Clear();
            return;
        }

        ulong start = Time.GetTicksMsec();
        while (s_fillQueue.Count > 0)
        {
            FillJob job = s_fillQueue.Peek();
            if (!GodotObject.IsInstanceValid(job.View) ||
                !s_ourPurchases.TryGetValue(job.Subcategory, out List<ShopPurchase>? purchases))
            {
                s_fillQueue.Dequeue();
                s_queuedViews.Remove(job.Id);
                continue;
            }
            if (job.Index >= purchases.Count)
            {
                s_fillQueue.Dequeue();
                s_queuedViews.Remove(job.Id);
                continue;
            }
            if (Time.GetTicksMsec() - start >= (ulong)MaterialFrameBudgetMs) break;

            try
            {
                job.Grid ??= s_viewGrid?.GetValue(job.View) as GridContainer;
                job.Scene ??= s_viewScene?.GetValue(job.View) as PackedScene;
                if (job.Grid == null || job.Scene == null ||
                    !GodotObject.IsInstanceValid(job.Grid) || !GodotObject.IsInstanceValid(job.Scene))
                {
                    s_fillQueue.Dequeue();
                    s_queuedViews.Remove(job.Id);
                    continue;
                }
                ShopPurchaseView card = job.Scene.Instantiate<ShopPurchaseView>(PackedScene.GenEditState.Disabled);
                card.Bind(shop, purchases[job.Index]);
                job.Grid.AddChild(card);
            }
            catch
            {
                s_fillQueue.Dequeue();
                s_queuedViews.Remove(job.Id);
                continue;
            }

            job.Index++;
            if (job.Index >= purchases.Count)
            {
                s_fillQueue.Dequeue();
                s_queuedViews.Remove(job.Id);
            }
        }
    }

    static void AddRequirement(ConditionGroup group, Condition condition)
    {
        if (s_conditionList?.GetValue(group) is List<Condition> conditions)
            conditions.Add(condition);
        if (s_conditionAndList?.GetValue(group) is List<ICondition> andConditions)
            andConditions.Add(condition);
    }

    static ShopCategory? FindMaterialsCategory(ShopEntityConfig config, Action<string> log)
    {
        ShopCategory? exact = config.Categories.FirstOrDefault(c =>
            string.Equals(c.DisplayName?.Text, "Items and Materials", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(c.DisplayName?.Text, "Items & Materials", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(c.DisplayName?.Text, "Items And Materials", StringComparison.OrdinalIgnoreCase));
        if (exact != null) return exact;

        ShopCategory? contains = config.Categories.FirstOrDefault(c =>
        {
            string text = c.DisplayName?.Text ?? c.LocalId ?? "";
            return text.Contains("Item", StringComparison.OrdinalIgnoreCase) &&
                   text.Contains("Material", StringComparison.OrdinalIgnoreCase);
        });
        if (contains != null) return contains;

        ShopCategory? material = config.Categories.FirstOrDefault(c =>
            (c.DisplayName?.Text ?? "").Contains("Material", StringComparison.OrdinalIgnoreCase) ||
            (c.LocalId ?? "").Contains("Material", StringComparison.OrdinalIgnoreCase));
        if (material != null) return material;

        log("Shop additions: Items and Materials category not found. Categories: " +
            string.Join(", ", config.Categories.Select(c => $"{c.LocalId}='{c.DisplayName?.Text}'")));
        return null;
    }

    static List<Stock> BuildStock(Game game, Action<string> log)
    {
        var stock = new List<Stock>();
        try
        {
            // Woodcutting: every tree log and bush harvest.
            var woodcutting = new List<Item>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (WoodcuttingRecipe recipe in game.Data.GetDataRegistryOutput<WoodcuttingRecipe>().GetAllObjects())
            {
                string cat = recipe.Category?.LocalId ?? "";
                if (!cat.Equals("Trees", StringComparison.OrdinalIgnoreCase) &&
                    !cat.Equals("Bushes", StringComparison.OrdinalIgnoreCase)) continue;
                Add(woodcutting, seen, recipe.Product?.Item);
            }
            stock.Add(new Stock("Woodcutting", "WoodcuttingUpgrades", "Logs",
                "Logs used for upgrades, Firemaking and Farming.", woodcutting));
        }
        catch (Exception e) { log("Shop additions (Woodcutting): " + e.Message); }

        try
        {
            // Mining: every ore, essence and gem produced by a rock.
            var mining = new List<Item>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (MiningRecipe recipe in game.Data.GetDataRegistryOutput<MiningRecipe>().GetAllObjects())
            {
                string cat = recipe.Category?.LocalId ?? "";
                if (!cat.Equals("Ore", StringComparison.OrdinalIgnoreCase) &&
                    !cat.Equals("Essence", StringComparison.OrdinalIgnoreCase) &&
                    !cat.Equals("Gem", StringComparison.OrdinalIgnoreCase)) continue;
                Add(mining, seen, recipe.Product?.Item);
            }
            stock.Add(new Stock("Mining", "MiningUpgrades", "Ores, Essences & Gems",
                "Ores, essences and gems used by upgrades.", mining));
        }
        catch (Exception e) { log("Shop additions (Mining): " + e.Message); }

        try
        {
            // Smithing: just the smelted bars.
            var bars = new List<Item>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ArtisanRecipe recipe in game.Data.GetDataRegistryOutput<ArtisanRecipe>().GetAllObjects())
            {
                if (!string.Equals(recipe.Category?.LocalId, "Smelting", StringComparison.OrdinalIgnoreCase)) continue;
                foreach (ItemQuantity product in recipe.Products)
                {
                    Item? item = product.Item;
                    if (item == null || !item.LocalId.EndsWith("Bar", StringComparison.OrdinalIgnoreCase)) continue;
                    Add(bars, seen, item);
                }
            }
            stock.Add(new Stock("Smithing", "SmithingUpgrades", "Smelted Bars",
                "Smelted bars used by upgrades.", bars));
        }
        catch (Exception e) { log("Shop additions (Smithing): " + e.Message); }

        try
        {
            // Fishing: raw fish.
            var fish = new List<Item>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (FishingRecipe recipe in game.Data.GetDataRegistryOutput<FishingRecipe>().GetAllObjects())
            {
                if (recipe.RandomProducts?.Items == null) continue;
                foreach (FishingProduct product in recipe.RandomProducts.Items)
                {
                    Item? item = product?.Item;
                    if (item == null) continue;
                    if (!item.LocalId.StartsWith("Raw", StringComparison.OrdinalIgnoreCase) &&
                        !item.LocalId.Equals("Seaweed", StringComparison.OrdinalIgnoreCase)) continue;
                    Add(fish, seen, item);
                }
            }
            stock.Add(new Stock("Fishing", "FishingUpgrades", "Fish",
                "Raw fish used in upgrade recipes.", fish));
        }
        catch (Exception e) { log("Shop additions (Fishing): " + e.Message); }

        try
        {
            // Cooking: cooked food.
            var food = new List<Item>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (CookingRecipe recipe in game.Data.GetDataRegistryOutput<CookingRecipe>().GetAllObjects())
            {
                foreach (ItemQuantityChance product in recipe.Products)
                    Add(food, seen, product.Item);
            }
            stock.Add(new Stock("Cooking", "CookingUpgrades", "Cooked Food",
                "Cooked foods used in upgrade recipes.", food));
        }
        catch (Exception e) { log("Shop additions (Cooking): " + e.Message); }

        try
        {
            // Firemaking products (ashes, charcoal, soot, cinder and similar).
            var firemaking = new List<Item>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (FiremakingRecipe recipe in game.Data.GetDataRegistryOutput<FiremakingRecipe>().GetAllObjects())
            {
                foreach (ItemQuantityChance product in recipe.Products)
                    Add(firemaking, seen, product.Item);
            }
            stock.Add(new Stock("Firemaking", "FiremakingUpgrades", "Firemaking Products",
                "Firemaking by-products used by upgrades.", firemaking));
        }
        catch (Exception e) { log("Shop additions (Firemaking): " + e.Message); }

        try
        {
            // Farming: crops, herbs and produce (not trees/logs, which belong to Woodcutting).
            var farming = new List<Item>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (FarmingRecipe recipe in game.Data.GetDataRegistryOutput<FarmingRecipe>().GetAllObjects())
            {
                if (string.Equals(recipe.Category?.LocalId, "Trees", StringComparison.OrdinalIgnoreCase))
                    continue;
                ItemQuantity? productQuantity = recipe.Product;
                Item? product = productQuantity?.Item;
                if (product == null || productQuantity == null || productQuantity.Quantity <= 0) continue;
                if (product.LocalId.EndsWith("Log", StringComparison.OrdinalIgnoreCase))
                    continue;
                Add(farming, seen, product);
            }
            stock.Add(new Stock("Farming", "FarmingUpgrades", "Crops & Herbs",
                "Harvested crops and herbs used by upgrades.", farming));
        }
        catch (Exception e) { log("Shop additions (Farming): " + e.Message); }

        try
        {
            // Ranching: animal products (eggs, milk, hides, wool, feathers...).
            var ranching = new List<Item>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (RanchingAnimal animal in game.Data.GetDataRegistryOutput<RanchingAnimal>().GetAllObjects())
            {
                foreach (ItemQuantity product in animal.Products)
                    Add(ranching, seen, product.Item);
            }
            stock.Add(new Stock("Ranching", "RanchingUpgrades", "Animal Products",
                "Animal products used by upgrades.", ranching));
        }
        catch (Exception e) { log("Shop additions (Ranching): " + e.Message); }

        try
        {
            // Hunting: animal products.
            var hunting = new List<Item>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (HuntingAnimal animal in game.Data.GetDataRegistryOutput<HuntingAnimal>().GetAllObjects())
            {
                foreach (ItemQuantityChance product in animal.Products)
                    Add(hunting, seen, product.Item);
            }
            stock.Add(new Stock("Hunting", "HuntingUpgrades", "Hunted Pelts & Meat",
                "Hunting catches used by upgrades.", hunting));
        }
        catch (Exception e) { log("Shop additions (Hunting): " + e.Message); }

        try
        {
            // Fletching: arrow shafts, headless arrows, arrows and bolts (not bows/crossbows).
            var fletching = new List<Item>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ArtisanRecipe recipe in game.Data.GetDataRegistryOutput<ArtisanRecipe>().GetAllObjects())
            {
                string cat = recipe.Category?.LocalId ?? "";
                if (!cat.Equals("Arrows", StringComparison.OrdinalIgnoreCase) &&
                    !cat.Equals("Bolts", StringComparison.OrdinalIgnoreCase)) continue;
                foreach (ItemQuantity product in recipe.Products)
                    Add(fletching, seen, product.Item);
            }
            stock.Add(new Stock("Fletching", "FletchingUpgrades", "Shafts, Arrows & Bolts",
                "Shafts, arrows and bolts used by upgrades.", fletching));
        }
        catch (Exception e) { log("Shop additions (Fletching): " + e.Message); }

        try
        {
            // Crafting: gemstones, strings, leathers and tanning materials (not gear).
            var crafting = new List<Item>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ArtisanRecipe recipe in game.Data.GetDataRegistryOutput<ArtisanRecipe>().GetAllObjects())
            {
                string cat = recipe.Category?.LocalId ?? "";
                if (!cat.Equals("Resources", StringComparison.OrdinalIgnoreCase) &&
                    !cat.Equals("LeatherTanning", StringComparison.OrdinalIgnoreCase)) continue;
                foreach (ItemQuantity product in recipe.Products)
                    Add(crafting, seen, product.Item);
            }
            stock.Add(new Stock("Crafting", "CraftingUpgrades", "Crafting Materials",
                "Crafting materials used by upgrades.", crafting));
        }
        catch (Exception e) { log("Shop additions (Crafting): " + e.Message); }

        try
        {
            // Runecrafting: runes.
            var runes = new List<Item>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ArtisanRecipe recipe in game.Data.GetDataRegistryOutput<ArtisanRecipe>().GetAllObjects())
            {
                if (!string.Equals(recipe.Category?.LocalId, "StandardRunes", StringComparison.OrdinalIgnoreCase)) continue;
                foreach (ItemQuantity product in recipe.Products)
                    Add(runes, seen, product.Item);
            }
            stock.Add(new Stock("Runecrafting", "RunecraftingUpgrades", "Runes",
                "Runes used by upgrades.", runes));
        }
        catch (Exception e) { log("Shop additions (Runecrafting): " + e.Message); }

        try
        {
            // Herblore: potions.
            var potions = new List<Item>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var potionCategories = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "NonCombatPotions", "SuperNonCombatPotions", "CombatPotions", "SuperCombatPotions",
                "MiscellaneousPotions",
            };
            foreach (ArtisanRecipe recipe in game.Data.GetDataRegistryOutput<ArtisanRecipe>().GetAllObjects())
            {
                if (!potionCategories.Contains(recipe.Category?.LocalId ?? "")) continue;
                foreach (ItemQuantity product in recipe.Products)
                    Add(potions, seen, product.Item);
            }
            stock.Add(new Stock("Herblore", "HerbloreUpgrades", "Potions",
                "Potions used by upgrades.", potions));
        }
        catch (Exception e) { log("Shop additions (Herblore): " + e.Message); }

        HashSet<string> upgradeItems = CollectUpgradeMaterials(game, log);
        Dictionary<string, int> itemLevels = CollectMinimumLevels(game, log);
        var filtered = new List<Stock>(stock.Count);
        int kept = 0;
        int removed = 0;
        int highLevelRemoved = 0;
        int uncutGemRemoved = 0;
        foreach (Stock entry in stock)
        {
            var items = new List<Item>();
            foreach (Item item in entry.Items)
            {
                if (item == null || !upgradeItems.Contains(item.Id))
                {
                    removed++;
                    continue;
                }
                if (itemLevels.TryGetValue(item.Id, out int level) && level >= 70)
                {
                    highLevelRemoved++;
                    continue;
                }
                if (item.LocalId.StartsWith("Uncut", StringComparison.OrdinalIgnoreCase) &&
                    !item.LocalId.Equals("UncutTopaz", StringComparison.OrdinalIgnoreCase))
                {
                    uncutGemRemoved++;
                    continue;
                }
                items.Add(item);
            }
            if (items.Count > 0)
                filtered.Add(entry with { Items = items });
        }

        // Keep each item in one subcategory only. Most items stay in the first
        // subcategory that stocks them; EmptyVial is kept under Crafting rather
        // than Firemaking.
        var preferredOwner = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["EmptyVial"] = "Crafting",
        };
        var owner = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Stock entry in filtered)
        {
            foreach (Item item in entry.Items)
            {
                if (preferredOwner.TryGetValue(item.LocalId, out string? wanted) &&
                    string.Equals(entry.SkillLocalId, wanted, StringComparison.OrdinalIgnoreCase))
                {
                    owner[item.Id] = entry.SkillLocalId;
                }
            }
        }

        int duplicateRemoved = 0;
        var deduped = new List<Stock>(filtered.Count);
        foreach (Stock entry in filtered)
        {
            var items = new List<Item>();
            foreach (Item item in entry.Items)
            {
                if (owner.TryGetValue(item.Id, out string? existing))
                {
                    if (!string.Equals(existing, entry.SkillLocalId, StringComparison.OrdinalIgnoreCase))
                    {
                        duplicateRemoved++;
                        continue;
                    }
                }
                else
                {
                    owner[item.Id] = entry.SkillLocalId;
                }
                items.Add(item);
            }
            kept += items.Count;
            if (items.Count > 0)
                deduped.Add(entry with { Items = items });
        }
        log($"Shop additions: keeping {kept} Shop-upgrade material(s); removing {removed} unrelated, {highLevelRemoved} level 70+, {uncutGemRemoved} non-Topaz uncut gem and {duplicateRemoved} duplicate item(s).");
        return deduped;
    }

    /// <summary>
    /// Minimum skill level needed to obtain each item across all skilling recipes.
    /// An item that has any source below level 70 stays; an item whose easiest
    /// source requires level 70 or higher is removed from the shop.
    /// </summary>
    static Dictionary<string, int> CollectMinimumLevels(Game game, Action<string> log)
    {
        var levels = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        void Note(Item? item, int level)
        {
            if (item == null || level <= 0) return;
            if (!levels.TryGetValue(item.Id, out int current) || level < current)
                levels[item.Id] = level;
        }

        try
        {
            foreach (WoodcuttingRecipe recipe in game.Data.GetDataRegistryOutput<WoodcuttingRecipe>().GetAllObjects())
                Note(recipe.Product?.Item, RequiredLevel(recipe.Requirements));
        }
        catch (Exception e) { log("Shop additions (woodcutting levels): " + e.Message); }

        try
        {
            foreach (MiningRecipe recipe in game.Data.GetDataRegistryOutput<MiningRecipe>().GetAllObjects())
                Note(recipe.Product?.Item, RequiredLevel(recipe.Requirements));
        }
        catch (Exception e) { log("Shop additions (mining levels): " + e.Message); }

        try
        {
            foreach (ArtisanRecipe recipe in game.Data.GetDataRegistryOutput<ArtisanRecipe>().GetAllObjects())
            {
                int level = RequiredLevel(recipe.Requirements);
                foreach (ItemQuantity product in recipe.Products)
                    Note(product.Item, level);
            }
        }
        catch (Exception e) { log("Shop additions (artisan levels): " + e.Message); }

        try
        {
            foreach (FishingRecipe recipe in game.Data.GetDataRegistryOutput<FishingRecipe>().GetAllObjects())
            {
                int level = RequiredLevel(recipe.Requirements);
                foreach (FishingProduct product in recipe.RandomProducts.Items)
                    Note(product?.Item, level);
            }
        }
        catch (Exception e) { log("Shop additions (fishing levels): " + e.Message); }

        try
        {
            foreach (CookingRecipe recipe in game.Data.GetDataRegistryOutput<CookingRecipe>().GetAllObjects())
            {
                int level = RequiredLevel(recipe.Requirements);
                foreach (ItemQuantityChance product in recipe.Products)
                    Note(product.Item, level);
            }
        }
        catch (Exception e) { log("Shop additions (cooking levels): " + e.Message); }

        try
        {
            foreach (FiremakingRecipe recipe in game.Data.GetDataRegistryOutput<FiremakingRecipe>().GetAllObjects())
            {
                int level = RequiredLevel(recipe.Requirements);
                foreach (ItemQuantityChance product in recipe.Products)
                    Note(product.Item, level);
            }
        }
        catch (Exception e) { log("Shop additions (firemaking levels): " + e.Message); }

        try
        {
            foreach (FarmingRecipe recipe in game.Data.GetDataRegistryOutput<FarmingRecipe>().GetAllObjects())
                Note(recipe.Product?.Item, RequiredLevel(recipe.Requirements));
        }
        catch (Exception e) { log("Shop additions (farming levels): " + e.Message); }

        try
        {
            foreach (RanchingAnimal animal in game.Data.GetDataRegistryOutput<RanchingAnimal>().GetAllObjects())
            {
                int level = RequiredLevel(animal.Requirements);
                foreach (ItemQuantity product in animal.Products)
                    Note(product.Item, level);
            }
        }
        catch (Exception e) { log("Shop additions (ranching levels): " + e.Message); }

        try
        {
            foreach (HuntingAnimal animal in game.Data.GetDataRegistryOutput<HuntingAnimal>().GetAllObjects())
            {
                int level = RequiredLevel(animal.Requirements);
                foreach (ItemQuantityChance product in animal.Products)
                    Note(product.Item, level);
            }
        }
        catch (Exception e) { log("Shop additions (hunting levels): " + e.Message); }

        return levels;
    }

    static int RequiredLevel(ConditionGroup? requirements)
    {
        if (requirements == null) return 0;
        int level = 0;
        foreach (Condition condition in requirements.Conditions)
        {
            if (condition is LevelCondition levelCondition && levelCondition.Level > level)
                level = levelCondition.Level;
        }
        return level;
    }

    /// <summary>
    /// Collects every item that is needed for a Shop purchase upgrade (tools,
    /// stations, farming/mill/hunting upgrades and other Shop upgrades), directly
    /// or through the recipe chain for those items. Bank item upgrades and Ranching
    /// enclosure upgrades are intentionally excluded.
    /// </summary>
    static HashSet<string> CollectUpgradeMaterials(Game game, Action<string> log)
    {
        var needed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var recipes = new Dictionary<string, List<RecipeIngredients>>(StringComparer.OrdinalIgnoreCase);

        void AddRecipe(Item? product, RecipeIngredients? ingredients)
        {
            if (product == null || ingredients == null) return;
            if (!recipes.TryGetValue(product.Id, out var list))
                recipes[product.Id] = list = new List<RecipeIngredients>();
            list.Add(ingredients);
        }

        try
        {
            foreach (ShopPurchase purchase in game.Data.GetDataRegistryOutput<ShopPurchase>().GetAllObjects())
                foreach (ItemQuantity cost in purchase.Costs.Items)
                    if (cost.Item != null) needed.Add(cost.Item.Id);
        }
        catch (Exception e) { log("Shop additions (shop upgrade requirements): " + e.Message); }

        try
        {
            foreach (ArtisanRecipe recipe in game.Data.GetDataRegistryOutput<ArtisanRecipe>().GetAllObjects())
                foreach (ItemQuantity product in recipe.Products)
                    AddRecipe(product.Item, recipe.Ingredients);
        }
        catch (Exception e) { log("Shop additions (artisan recipes): " + e.Message); }

        try
        {
            foreach (HerbloreRecipe recipe in game.Data.GetDataRegistryOutput<HerbloreRecipe>().GetAllObjects())
                foreach (ItemQuantityChance product in recipe.Products)
                    AddRecipe(product.Item, recipe.Ingredients);
        }
        catch (Exception e) { log("Shop additions (herblore recipes): " + e.Message); }

        try
        {
            foreach (CookingRecipe recipe in game.Data.GetDataRegistryOutput<CookingRecipe>().GetAllObjects())
                foreach (ItemQuantityChance product in recipe.Products)
                    AddRecipe(product.Item, recipe.Ingredients);
        }
        catch (Exception e) { log("Shop additions (cooking recipes): " + e.Message); }

        try
        {
            foreach (FiremakingRecipe recipe in game.Data.GetDataRegistryOutput<FiremakingRecipe>().GetAllObjects())
                foreach (ItemQuantityChance product in recipe.Products)
                    AddRecipe(product.Item, recipe.Ingredients);
        }
        catch (Exception e) { log("Shop additions (firemaking recipes): " + e.Message); }

        try
        {
            foreach (FarmingRecipe recipe in game.Data.GetDataRegistryOutput<FarmingRecipe>().GetAllObjects())
                AddRecipe(recipe.Product?.Item, recipe.Ingredients);
        }
        catch (Exception e) { log("Shop additions (farming recipes): " + e.Message); }

        // Walk the full recipe tree for every required item, including materials
        // stocked directly by the shop (for example uncut gems -> cut gems -> rings).
        var queue = new Queue<string>(needed);
        var expanded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (queue.Count > 0)
        {
            string id = queue.Dequeue();
            if (!expanded.Add(id)) continue;
            if (!recipes.TryGetValue(id, out var ingredientSets)) continue;
            foreach (RecipeIngredients ingredients in ingredientSets)
            {
                foreach (ItemQuantity ingredient in ingredients.Items)
                {
                    if (ingredient.Item == null) continue;
                    if (needed.Add(ingredient.Item.Id)) queue.Enqueue(ingredient.Item.Id);
                }
            }
        }
        return needed;
    }

    static void Add(List<Item> list, HashSet<string> seen, Item? item)
    {
        if (item == null) return;
        if (!seen.Add(item.Id)) return;
        list.Add(item);
    }
}
