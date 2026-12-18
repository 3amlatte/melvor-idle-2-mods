using System;
using System.Collections.Generic;
using System.Linq;
using GamesByMalcs.Melvor2.Components.Characters;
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
            if (settings.AutoCombatArmourUpgrade && MeleeStanceSelected())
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
        var candidates = new List<Candidate>();
        CharacterStats? enemyStats = _combat!.Enemy.Stats;

        if (settings.AutoCombatWeaponUpgrade)
        {
            foreach (BankTabInventory tab in _bank!.InventoryTabs)
            {
                foreach (IReadonlyItemStack stack in tab.Stacks)
                {
                    if (stack.Quantity <= 0 || stack.IsPlaceholder) continue;
                    if (!stack.Item.Capabilities.TryGet<WeaponCapability>(out WeaponCapability? weapon))
                        continue;
                    AddCandidates(candidates, stack.Item, weapon, enemyStats, settings);
                }
            }
        }
        else
        {
            var current = _combat!.Equipment.CurrentWeapon;
            if (current == null) return;
            AddCandidates(candidates, current.Item, current.Weapon, enemyStats, settings);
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
            AddCandidates(candidates, currentItem, currentWeapon, enemyStats, settings);
        }

        if (candidates.Count == 0) return;

        Candidate best = candidates
            .OrderByDescending(c => c.Tier)
            .ThenBy(c => c.Evasion)
            .ThenByDescending(c => c.AccuracyBonus)
            .ThenBy(c => c.IntervalMs)
            .ThenByDescending(c => c.Item.SellsFor.Quantity)
            .ThenBy(c => c.Id, StringComparer.OrdinalIgnoreCase)
            .First();

        // Keep the current weapon/stance only when the alternatives are really equal:
        // same tier and evasion, and no better stance accuracy or faster interval
        // (so a Rune Sword does not stay equipped over a Rune Scimitar for Slash).
        Candidate? currentCandidate = currentItem == null
            ? null
            : candidates.FirstOrDefault(c =>
                ReferenceEquals(c.Item, currentItem) &&
                ReferenceEquals(c.Stance, currentStance));
        if (currentCandidate != null &&
            best.Evasion == currentCandidate.Evasion &&
            best.Tier == currentCandidate.Tier &&
            best.AccuracyBonus <= currentCandidate.AccuracyBonus + 0.001 &&
            best.IntervalMs >= currentCandidate.IntervalMs - 0.001)
        {
            best = currentCandidate;
        }

        if (!ReferenceEquals(_debugEnemy, enemy))
        {
            _debugEnemy = enemy;
            _log($"Auto Combat: {enemy.Id}, candidates {candidates.Count}, " +
                 $"current {currentItem?.Id ?? "-"}/{currentStance?.Id ?? "-"}, " +
                 $"best {best.Item.Id}/{best.Stance.Id} (evasion {best.Evasion}).");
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
        CharacterStats? enemyStats, Settings settings)
    {
        if (!IsAutoWeapon(weapon.Type)) return;

        foreach (AttackStance stance in weapon.Type.Stances)
        {
            if (!StyleEnabled(stance.CombatStyle.DisplayName.Text, settings)) continue;

            int evasion = int.MaxValue;
            if (enemyStats != null)
            {
                var ratings = enemyStats.EvasionRatings.Dict;
                if (ratings.TryGetValue(stance, out var evasionNode))
                {
                    evasion = evasionNode.Value;
                }
                else
                {
                    foreach (var pair in ratings)
                    {
                        if (string.Equals(pair.Key.Id, stance.Id, StringComparison.OrdinalIgnoreCase))
                        {
                            evasion = pair.Value.Value;
                            break;
                        }
                    }
                }
            }

            double accuracyBonus = 0;
            double intervalMs = 0;
            if (item.Capabilities.TryGet<EquipmentCapability>(out EquipmentCapability? gear))
            {
                try
                {
                    accuracyBonus = gear.Stats.GetCombatStatTotal(stance.AccuracyStat);
                    intervalMs = gear.Stats.GetCombatStatTotal(stance.CombatStyle.AttackIntervalStat);
                }
                catch { /* stat lookup unavailable: leave neutral */ }
            }

            candidates.Add(new Candidate
            {
                Item = item,
                Weapon = weapon,
                Stance = stance,
                Evasion = evasion,
                Tier = TierRank(item),
                AccuracyBonus = accuracyBonus,
                IntervalMs = intervalMs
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

                // Only melee gear: a magic or ranged piece next to a melee weapon
                // makes every attack miss.
                if (!IsMeleeGear(gear)) continue;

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

    static bool AnyStyleEnabled(Settings settings) => settings.AutoCombatMelee;

    static bool StyleEnabled(string style, Settings settings)
    {
        // Ranged and Magic are disabled until their gear/spell handling is reworked.
        if (!IsMeleeStyle(style)) return false;
        return settings.AutoCombatMelee;
    }

    static bool IsMeleeStyle(string style)
    {
        string text = style.ToLowerInvariant();
        return !text.Contains("ranged") && !text.Contains("magic");
    }

    bool MeleeStanceSelected()
    {
        WeaponCapability? weapon = _combat?.Equipment.CurrentWeapon?.Weapon;
        if (weapon == null) return false;

        AttackStance? stance = _combat!.Player.GetSelectedStance(weapon.Type);
        return stance != null && IsMeleeStyle(stance.CombatStyle.DisplayName.Text);
    }

    static bool IsMeleeGear(EquipmentCapability gear)
    {
        bool melee = false;
        bool ranged = false;
        bool magic = false;

        foreach (DamageTypeStatValue rating in gear.Stats.ProtectionRatings)
            MarkGearStyle(rating.DamageType, ref melee, ref ranged, ref magic);
        foreach (DamageTypeStatValue rating in gear.Stats.PowerRatings)
            MarkGearStyle(rating.DamageType, ref melee, ref ranged, ref magic);

        return melee && !ranged && !magic;
    }

    static void MarkGearStyle(DamageType damageType, ref bool melee, ref bool ranged, ref bool magic)
    {
        string text = (damageType.Id + " " + damageType.DisplayName.Text).ToLowerInvariant();
        if (text.Contains("ranged")) ranged = true;
        else if (text.Contains("magic")) magic = true;
        else if (text.Contains("melee") || text.Contains("slash") ||
                 text.Contains("stab") || text.Contains("crush"))
            melee = true;
    }

    static bool IsAutoWeapon(WeaponType type)
    {
        string text = (type.Id + " " + type.DisplayName.Text).ToLowerInvariant();
        return WeaponTypes.Any(word => text.Contains(word));
    }

    static int TierRank(Item item)
    {
        string text = (item.Id + " " + item.DisplayName.GetPluralText(1)).ToLowerInvariant();
        int rank = -1;
        for (int i = 0; i < TierNames.Length; i++)
        {
            // Take the highest matching tier: "Dawnsteel" also contains "steel".
            if (text.Contains(TierNames[i])) rank = i;
        }
        return rank;
    }

    sealed class Candidate
    {
        public Item Item = null!;
        public WeaponCapability Weapon = null!;
        public AttackStance Stance = null!;
        public int Evasion;
        public int Tier;
        public double AccuracyBonus;
        public double IntervalMs;
        public string Id => (Item.Id ?? "") + "|" + (Weapon.Type?.Id ?? "") + "|" +
                            (Stance.Id ?? "");
    }
}



