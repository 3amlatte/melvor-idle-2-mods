using System;
using System.Collections.Generic;
using System.Linq;
using GamesByMalcs.Melvor2.Components.CombatStats;
using GamesByMalcs.Melvor2.Components.Equipment;
using GamesByMalcs.Melvor2.Components.Inventories;
using GamesByMalcs.Melvor2.Data.Items;
using GamesByMalcs.Melvor2.Entities.Bank;
using GamesByMalcs.Melvor2.Entities.Combat;

namespace MelvorAuto;

/// <summary>
/// Picks the stance and weapon that best match the current enemy's weakness,
/// and optionally equips better weapon/armour tiers from the bank.
/// </summary>
internal sealed class AutoCombat
{
    static readonly string[] TierNames =
    {
        "bronze", "iron", "steel", "black", "mithril", "adamant", "rune",
        "dawnsteel", "dragonrune", "dragon", "meteorite", "corundum",
        "augite", "divinite"
    };

    static readonly string[] WeaponTypes =
    {
        "sword", "scimitar", "mallet", "2h", "two-handed", "greatsword",
        "bow", "crossbow", "staff", "wand"
    };

    readonly Func<Settings> _settings;
    readonly Action<string> _log;
    BankInventoryComponent? _bank;
    CombatEntity? _combat;
    DateTime _next;
    bool _busy;
    Enemy? _debugEnemy;

    public AutoCombat(Func<Settings> settings, Action<string> log)
    {
        _settings = settings;
        _log = log;
    }

    public void Bind(BankInventoryComponent bank, CombatEntity combat)
    {
        _bank = bank;
        _combat = combat;
        _next = DateTime.MinValue;
    }

    public void Unbind()
    {
        _bank = null;
        _combat = null;
        _busy = false;
    }

    /// <summary>Run again as soon as possible, e.g. after offline progress ends.</summary>
    public void Wake()
    {
        _next = DateTime.MinValue;
    }

    public void Tick()
    {
        if (_busy || _bank == null || _combat == null) return;
        if (DateTime.UtcNow < _next) return;
        _next = DateTime.UtcNow.AddSeconds(2);

        Settings settings = _settings();
        if (!AnyStyleEnabled(settings)) return;

        Enemy? enemy = _combat.Enemy.Enemy;
        if (enemy == null) return;

        _busy = true;
        try
        {
            ChooseStanceAndWeapon(enemy, settings);
            if (settings.AutoCombatArmourUpgrade)
                UpgradeArmour(settings);
        }
        catch (Exception e)
        {
            _log("Auto Combat failed: " + e.Message);
        }
        finally
        {
            _busy = false;
        }
    }

    void ChooseStanceAndWeapon(Enemy enemy, Settings settings)
    {
        string weakness = EnemyWeakness(enemy);
        var candidates = new List<Candidate>();

        if (settings.AutoCombatWeaponUpgrade)
        {
            foreach (BankTabInventory tab in _bank!.InventoryTabs)
            {
                foreach (IReadonlyItemStack stack in tab.Stacks)
                {
                    if (stack.Quantity <= 0 || stack.IsPlaceholder) continue;
                    if (!stack.Item.Capabilities.TryGet<WeaponCapability>(out WeaponCapability? weapon))
                        continue;
                    AddCandidates(candidates, stack.Item, weapon, enemy, weakness, settings);
                }
            }
        }
        else
        {
            var current = _combat!.Equipment.CurrentWeapon;
            if (current == null) return;
            AddCandidates(candidates, current.Item, current.Weapon, enemy, weakness, settings);
        }

        Item? currentItem = _combat!.Equipment.CurrentWeapon?.Item;
        WeaponCapability? currentWeapon = _combat.Equipment.CurrentWeapon?.Weapon;
        AttackStance? currentStance = currentWeapon != null
            ? _combat.Player.GetSelectedStance(currentWeapon.Type)
            : null;

        // Equipped weapons leave the bank, so add the current one back to the
        // candidate list. Without it, a character whose only weapon is equipped
        // cannot change stance at all.
        if (currentItem != null && currentWeapon != null &&
            !candidates.Any(c => ReferenceEquals(c.Item, currentItem)))
        {
            AddCandidates(candidates, currentItem, currentWeapon, enemy, weakness, settings);
        }

        if (candidates.Count == 0) return;

        Candidate best = candidates
            .OrderByDescending(c => c.Match)
            .ThenBy(c => c.Protection)
            .ThenByDescending(c => c.Tier)
            .ThenByDescending(c => c.Item.SellsFor.Quantity)
            .ThenBy(c => c.Id, StringComparer.OrdinalIgnoreCase)
            .First();

        // Keep the current weapon/stance when the alternatives are equal. The
        // deterministic tie-break above still applies when there is no current
        // candidate (for example on the first tick after equipping).
        Candidate? currentCandidate = currentItem == null
            ? null
            : candidates.FirstOrDefault(c =>
                ReferenceEquals(c.Item, currentItem) &&
                ReferenceEquals(c.Stance, currentStance));
        if (currentCandidate != null &&
            best.Match == currentCandidate.Match &&
            best.Protection == currentCandidate.Protection &&
            best.Tier == currentCandidate.Tier)
        {
            best = currentCandidate;
        }

        if (!ReferenceEquals(_debugEnemy, enemy))
        {
            _debugEnemy = enemy;
            _log($"Auto Combat: {enemy.Id}, weakness {weakness}, candidates {candidates.Count}, " +
                 $"current {currentItem?.Id ?? "-"}/{currentStance?.Id ?? "-"}, " +
                 $"best {best.Item.Id}/{best.Stance.Id} " +
                 $"(match {best.Match}, protection {best.Protection}).");
        }

        bool sameWeapon = currentItem != null && ReferenceEquals(currentItem, best.Item);
        if (settings.AutoCombatWeaponUpgrade && !sameWeapon)
        {
            var slots = _combat.Equipment.GetAvailableSlotsForItem(best.Item);
            if (slots.Count == 0) return;

            _combat.ItemEquipping.EquipItem(best.Item, 1, slots[0].Slot.Slot);
            _log($"Auto Combat: equipped {best.Item.DisplayName.GetPluralText(1)} " +
                 $"({best.Weapon.Type.DisplayName.Text}, {best.Stance.DisplayName.Text}).");
        }

        if (_combat.Player.GetSelectedStance(best.Weapon.Type) != best.Stance)
        {
            _combat.Player.SetSelectedStance(best.Weapon.Type, best.Stance);
            _log($"Auto Combat: stance {best.Stance.DisplayName.Text} selected.");
        }
    }

    void AddCandidates(List<Candidate> candidates, Item item, WeaponCapability weapon,
        Enemy enemy, string weakness, Settings settings)
    {
        if (!IsAutoWeapon(weapon.Type)) return;

        foreach (AttackStance stance in weapon.Type.Stances)
        {
            if (!StyleEnabled(stance.CombatStyle.DisplayName.Text, settings)) continue;

            string stanceText = (stance.Id + " " + stance.DisplayName.Text).ToLowerInvariant();
            string styleText = stance.CombatStyle.DisplayName.Text.ToLowerInvariant();
            bool stanceMatch = Matches(stanceText, weakness);
            bool styleMatch = Matches(styleText, weakness);

            candidates.Add(new Candidate
            {
                Item = item,
                Weapon = weapon,
                Stance = stance,
                Match = stanceMatch ? 2 : styleMatch ? 1 : 0,
                Protection = ProtectionFor(enemy, stanceText, styleText, weakness),
                Tier = TierRank(item)
            });
        }
    }

    void UpgradeArmour(Settings settings)
    {
        var bestByType = new Dictionary<EquipmentType, Item>();

        foreach (BankTabInventory tab in _bank!.InventoryTabs)
        {
            foreach (IReadonlyItemStack stack in tab.Stacks)
            {
                if (stack.Quantity <= 0 || stack.IsPlaceholder) continue;
                if (!stack.Item.Capabilities.TryGet<EquipmentCapability>(out EquipmentCapability? gear))
                    continue;

                string typeText = gear.Type.DisplayName.Text.ToLowerInvariant();
                if (typeText.Contains("weapon") || typeText.Contains("ammo")) continue;

                int tier = TierRank(stack.Item);
                if (tier < 0) continue;

                if (!bestByType.TryGetValue(gear.Type, out Item? current) ||
                    TierRank(current) < tier)
                {
                    bestByType[gear.Type] = stack.Item;
                }
            }
        }

        foreach (var (type, candidate) in bestByType)
        {
            List<IActiveEquipmentSlot> equippedSlots = _combat!.Equipment.GetSlotsForType(type);
            if (equippedSlots.Count == 0) continue;

            int equippedTier = equippedSlots
                .Where(slot => slot.Equipped != null)
                .Select(slot => TierRank(slot.Equipped!.Item))
                .DefaultIfEmpty(-1)
                .Max();

            if (TierRank(candidate) <= equippedTier) continue;

            var slots = _combat.Equipment.GetAvailableSlotsForItem(candidate);
            if (slots.Count == 0) continue;

            _combat.ItemEquipping.EquipItem(candidate, 1, slots[0].Slot.Slot);
            _log($"Auto Combat: upgraded {type.DisplayName.Text} to " +
                 $"{candidate.DisplayName.GetPluralText(1)}.");
        }
    }

    static bool AnyStyleEnabled(Settings settings) =>
        settings.AutoCombatMelee || settings.AutoCombatRanged || settings.AutoCombatMagic;

    static bool StyleEnabled(string style, Settings settings)
    {
        string text = style.ToLowerInvariant();
        if (text.Contains("ranged")) return settings.AutoCombatRanged;
        if (text.Contains("magic")) return settings.AutoCombatMagic;
        return settings.AutoCombatMelee;
    }

    static bool IsAutoWeapon(WeaponType type)
    {
        string text = (type.Id + " " + type.DisplayName.Text).ToLowerInvariant();
        return WeaponTypes.Any(word => text.Contains(word));
    }

    static string EnemyWeakness(Enemy enemy)
    {
        DamageTypeStatValue? lowest = enemy.Stats.ProtectionRatings
            .OrderBy(rating => rating.Value)
            .FirstOrDefault();

        if (lowest != null)
        {
            string text = (lowest.DamageType.Id + " " +
                           lowest.DamageType.DisplayName.Text).ToLowerInvariant();
            if (text.Contains("stab")) return "stab";
            if (text.Contains("slash")) return "slash";
            if (text.Contains("crush")) return "crush";
            if (text.Contains("block")) return "block";
            if (text.Contains("ranged")) return "ranged";
            if (text.Contains("magic")) return "magic";
        }
        return "melee";
    }

    static int ProtectionFor(Enemy enemy, string stanceText, string styleText, string weakness)
    {
        int stanceBest = int.MaxValue;
        int styleBest = int.MaxValue;
        bool stanceFound = false;
        bool styleFound = false;

        foreach (DamageTypeStatValue rating in enemy.Stats.ProtectionRatings)
        {
            string text = (rating.DamageType.Id + " " +
                           rating.DamageType.DisplayName.Text).ToLowerInvariant();

            if (StanceMatches(text, stanceText))
            {
                stanceBest = Math.Min(stanceBest, rating.Value);
                stanceFound = true;
            }

            if (Matches(text, styleText))
            {
                styleBest = Math.Min(styleBest, rating.Value);
                styleFound = true;
            }
        }

        // Prefer the rating for this exact stance (slash, crush, stab, block).
        // If the enemy only has a generic melee/ranged/magic rating, fall back
        // to that, which still lets equal styles keep the current stance.
        if (stanceFound) return stanceBest;
        if (styleFound) return styleBest;
        return int.MaxValue;
    }

    static bool StanceMatches(string ratingText, string stanceText)
    {
        foreach (string word in new[] { "stab", "slash", "crush", "block", "ranged", "magic" })
        {
            if (stanceText.Contains(word) && ratingText.Contains(word))
                return true;
        }
        return false;
    }

    static bool Matches(string text, string weakness)
    {
        if (text.Contains(weakness)) return true;
        if (weakness == "melee" &&
            (text.Contains("slash") || text.Contains("stab") || text.Contains("crush")))
            return true;
        return false;
    }

    static int TierRank(Item item)
    {
        string text = (item.Id + " " + item.DisplayName.GetPluralText(1)).ToLowerInvariant();
        for (int i = 0; i < TierNames.Length; i++)
        {
            if (text.Contains(TierNames[i])) return i;
        }
        return -1;
    }

    sealed class Candidate
    {
        public Item Item = null!;
        public WeaponCapability Weapon = null!;
        public AttackStance Stance = null!;
        public int Match;
        public int Protection;
        public int Tier;
        public string Id => (Item.Id ?? "") + "|" + (Weapon.Type?.Id ?? "") + "|" +
                            (Stance.Id ?? "");
    }
}



