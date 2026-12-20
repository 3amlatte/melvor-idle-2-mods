using System;
using System.Collections.Generic;
using System.Linq;
using GamesByMalcs.Melvor2.Components.Characters;
using GamesByMalcs.Melvor2.Components.CombatStats;
using GamesByMalcs.Melvor2.Components.Equipment;
using GamesByMalcs.Melvor2.Components.Experience;
using GamesByMalcs.Melvor2.Components.Inventories;
using GamesByMalcs.Melvor2.Conditions;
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
        "copper", "bronze", "iron", "steel", "black", "mithril", "adamant", "rune",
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
            .ThenBy(c => c.Preference)
            .ThenByDescending(c => c.AccuracyBonus)
            .ThenBy(c => c.IntervalMs)
            .ThenByDescending(c => c.Item.SellsFor.Quantity)
            .ThenBy(c => c.Id, StringComparer.OrdinalIgnoreCase)
            .First();

        // Keep the current weapon/stance only when the alternatives are really equal:
        // same tier, evasion and weapon preference, and no better stance accuracy or
        // faster interval (so a Rune Sword does not stay equipped over a Rune Scimitar
        // for Slash, and a 2H sword never replaces the Slash scimitar).
        Candidate? currentCandidate = currentItem == null
            ? null
            : candidates.FirstOrDefault(c =>
                ReferenceEquals(c.Item, currentItem) &&
                ReferenceEquals(c.Stance, currentStance));
        if (currentCandidate != null &&
            best.Evasion == currentCandidate.Evasion &&
            best.Tier == currentCandidate.Tier &&
            best.Preference == currentCandidate.Preference &&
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
                Preference = WeaponPreference(weapon, stance),
                AccuracyBonus = accuracyBonus,
                IntervalMs = intervalMs
            });
        }
    }

    void UpgradeArmour(Settings settings)
    {
        var bankGear = new List<(Item Item, EquipmentCapability Gear)>();
        foreach (BankTabInventory tab in _bank!.InventoryTabs)
        {
            foreach (IReadonlyItemStack stack in tab.Stacks)
            {
                if (stack.Quantity <= 0 || stack.IsPlaceholder) continue;
                if (!stack.Item.Capabilities.TryGet<EquipmentCapability>(out EquipmentCapability? gear))
                    continue;
                bankGear.Add((stack.Item, gear));
            }
        }

        var bestByType = new Dictionary<EquipmentType, Item>();
        foreach (var (item, gear) in bankGear)
        {
            // Only melee gear, plus defenders (which list no protection/power ratings).
            if (!IsDefender(item) && !IsMeleeGear(gear)) continue;
            if (!RequirementsMet(gear)) continue;

            string typeText = gear.Type.DisplayName.Text.ToLowerInvariant();
            if (typeText.Contains("weapon") || typeText.Contains("ammo")) continue;
            if (IsOffhandType(gear.Type)) continue;

            int tier = TierRank(item);
            if (tier < 0) continue;
            if (!bestByType.TryGetValue(gear.Type, out Item? current) ||
                TierRank(current) < tier)
            {
                bestByType[gear.Type] = item;
            }
        }

        foreach (var (type, candidate) in bestByType)
        {
            List<IActiveEquipmentSlot> equippedSlots = _combat!.Equipment.GetSlotsForType(type);
            if (equippedSlots.Count == 0) continue;

            int candidateTier = TierRank(candidate);
            var equipped = equippedSlots.Where(slot => slot.Equipped != null).ToList();
            int equippedTier = equipped
                .Select(slot => TierRank(slot.Equipped!.Item))
                .DefaultIfEmpty(-1)
                .Max();

            if (candidateTier < equippedTier) continue;
            if (candidateTier == equippedTier)
            {
                // At the same tier, only swap offhands for a better one (e.g. a
                // Rune Defender over a Rune Shield).
                if (!IsOffhandType(type.DisplayName.Text) && !IsOffhandType(type.Id)) continue;
                int candidatePref = OffhandPreference(candidate);
                int equippedPref = equipped
                    .Select(slot => OffhandPreference(slot.Equipped!.Item))
                    .DefaultIfEmpty(-1)
                    .Max();
                if (candidatePref <= equippedPref) continue;
            }

            var slots = _combat.Equipment.GetAvailableSlotsForItem(candidate);
            if (slots.Count == 0) continue;

            _combat.ItemEquipping.EquipItem(candidate, 1, slots[0].Slot.Slot);
            _log($"Auto Combat: upgraded {type.DisplayName.Text} to " +
                 $"{candidate.DisplayName.GetPluralText(1)}.");
        }

        UpgradeOffhand(settings, bankGear);
    }

    void UpgradeOffhand(Settings settings, List<(Item Item, EquipmentCapability Gear)> bankGear)
    {
        EquipmentType? offhandType = null;
        Item? equippedItem = null;
        EquipmentCapability? equippedGear = null;

        foreach (Item item in _combat!.Equipment.EquippedItems)
        {
            if (!item.Capabilities.TryGet<EquipmentCapability>(out EquipmentCapability? gear)) continue;
            if (!IsOffhandType(gear.Type)) continue;
            offhandType = gear.Type;
            equippedItem = item;
            equippedGear = gear;
            break;
        }
        if (offhandType == null)
        {
            foreach (var (_, gear) in bankGear)
            {
                if (!IsOffhandType(gear.Type)) continue;
                offhandType = gear.Type;
                break;
            }
        }
        if (offhandType == null) return;

        if (CurrentWeaponBlocksOffhand()) return;

        List<IActiveEquipmentSlot> equippedSlots = _combat.Equipment.GetSlotsForType(offhandType);
        if (equippedSlots.Count == 0) return;
        // A two-handed weapon occupies the offhand slot; equipping an offhand here
        // would replace the weapon and start a weapon/defender swap loop.
        if (equippedSlots.Any(slot => slot.IsOccupied)) return;
        if (equippedItem == null)
        {
            var occupied = equippedSlots.FirstOrDefault(slot => slot.Equipped != null);
            if (occupied?.Equipped != null)
            {
                equippedItem = occupied.Equipped.Item;
                if (!equippedItem.Capabilities.TryGet<EquipmentCapability>(out equippedGear))
                    equippedGear = null;
            }
        }

        string wanted = (settings.AutoCombatDefender ?? "").Trim();
        bool bestInSlot = wanted.Length == 0 ||
                          wanted.Equals("BestInSlot", StringComparison.OrdinalIgnoreCase) ||
                          !IsSpecialDefenderId(wanted);

        if (!bestInSlot)
        {
            Item? target = null;
            EquipmentCapability? targetGear = null;
            foreach (var (item, gear) in bankGear)
            {
                if (!string.Equals(item.Id, wanted, StringComparison.OrdinalIgnoreCase)) continue;
                target = item;
                targetGear = gear;
                break;
            }
            if (target == null)
            {
                // The requested defender may already be equipped; otherwise leave the
                // current offhand alone rather than silently using a different one.
                return;
            }
            if (targetGear == null || !IsOffhandType(targetGear.Type) || !RequirementsMet(targetGear)) return;
            if (_combat.Equipment.IsItemEquipped(target)) return;
            EquipOffhandItem(target);
            _log($"Auto Combat: equipped defender {target.DisplayName.GetPluralText(1)}.");
            return;
        }

        // Best in slot: the best defender this character can use, ranked by the
        // Defence level it requires (the same tier progression as armour).
        Item? bestDefender = null;
        EquipmentCapability? bestDefenderGear = null;
        bool bestDefenderEquipped = false;
        int bestTier = -1;
        double bestScore = double.MinValue;

        void ConsiderDefender(Item item, EquipmentCapability gear, bool equipped)
        {
            if (!IsDefender(item) || !IsOffhandType(gear.Type) || !RequirementsMet(gear)) return;
            int tier = OffhandTier(item, gear);
            double score = DefenderScore(gear);
            if (tier > bestTier || (tier == bestTier && score > bestScore))
            {
                bestDefender = item;
                bestDefenderGear = gear;
                bestDefenderEquipped = equipped;
                bestTier = tier;
                bestScore = score;
            }
        }

        foreach (var (item, gear) in bankGear)
            ConsiderDefender(item, gear, false);
        if (equippedItem != null && equippedGear != null)
            ConsiderDefender(equippedItem, equippedGear, true);

        if (bestDefender != null && bestDefenderGear != null)
        {
            if (bestDefenderEquipped || _combat.Equipment.IsItemEquipped(bestDefender)) return;
            int currentTier = equippedItem != null && equippedGear != null
                ? OffhandTier(equippedItem, equippedGear)
                : -1;
            bool currentIsDefender = equippedItem != null && IsDefender(equippedItem);
            // A same-tier defender replaces a shield; never downgrade a higher-tier shield.
            if (equippedItem != null && !currentIsDefender && currentTier > bestTier) return;
            EquipOffhandItem(bestDefender);
            _log($"Auto Combat: equipped defender {bestDefender.DisplayName.GetPluralText(1)}.");
            return;
        }

        // No defender available: fall back to upgrading a shield/other melee offhand.
        Item? bestShield = null;
        EquipmentCapability? bestShieldGear = null;
        int shieldTier = -1;
        double shieldScore = double.MinValue;
        foreach (var (item, gear) in bankGear)
        {
            if (!IsOffhandType(gear.Type) || IsDefender(item)) continue;
            if (!IsMeleeGear(gear) || !RequirementsMet(gear)) continue;
            int tier = OffhandTier(item, gear);
            double score = DefenderScore(gear);
            if (tier > shieldTier || (tier == shieldTier && score > shieldScore))
            {
                bestShield = item;
                bestShieldGear = gear;
                shieldTier = tier;
                shieldScore = score;
            }
        }
        if (bestShield == null || bestShieldGear == null || _combat.Equipment.IsItemEquipped(bestShield)) return;
        int equippedTier = equippedItem != null && equippedGear != null
            ? OffhandTier(equippedItem, equippedGear)
            : -1;
        if (shieldTier < equippedTier) return;
        if (shieldTier == equippedTier && equippedItem != null)
        {
            int candidatePref = OffhandPreference(bestShield);
            int equippedPref = OffhandPreference(equippedItem);
            double candidateScore = DefenderScore(bestShieldGear);
            double equippedScore = equippedGear != null ? DefenderScore(equippedGear) : double.MinValue;
            if (candidatePref < equippedPref ||
                (candidatePref == equippedPref && candidateScore <= equippedScore)) return;
        }
        EquipOffhandItem(bestShield);
        _log($"Auto Combat: upgraded {offhandType.DisplayName.Text} to " +
             $"{bestShield.DisplayName.GetPluralText(1)}.");
    }

    void EquipOffhandItem(Item item)
    {
        if (CurrentWeaponBlocksOffhand()) return;
        if (item.Capabilities.TryGet<EquipmentCapability>(out EquipmentCapability? gear))
        {
            var offhandSlots = _combat!.Equipment.GetSlotsForType(gear.Type);
            if (offhandSlots.Any(slot => slot.IsOccupied)) return;
        }
        var slots = _combat!.Equipment.GetAvailableSlotsForItem(item);
        if (slots.Count == 0) return;
        _combat.ItemEquipping.EquipItem(item, 1, slots[0].Slot.Slot);
    }

    bool CurrentWeaponBlocksOffhand()
    {
        Item? weaponItem = _combat?.Equipment.CurrentWeapon?.Item;
        if (weaponItem == null) return false;
        if (!weaponItem.Capabilities.TryGet<EquipmentCapability>(out EquipmentCapability? gear)) return false;

        if (gear.OccupiesSlots != null)
        {
            foreach (EquipmentSlot slot in gear.OccupiesSlots)
            {
                if (IsOffhandType(slot.Id) || IsOffhandType(slot.DisplayName?.Text ?? ""))
                    return true;
            }
        }
        return false;
    }

    static bool IsDefender(Item item)
    {
        string text = ((item.Id ?? "") + " " + item.DisplayName.GetPluralText(1)).ToLowerInvariant();
        return text.Contains("defender");
    }

    static bool IsSpecialDefenderId(string id)
    {
        string local = ShortName(id ?? "");
        return local.Equals("MantisDefender", StringComparison.OrdinalIgnoreCase) ||
               local.Equals("ShockingNovaDefender", StringComparison.OrdinalIgnoreCase) ||
               local.Equals("DrownedDefender", StringComparison.OrdinalIgnoreCase);
    }

    static bool RequirementsMet(EquipmentCapability gear)
    {
        try { return gear.Requirements == null || gear.Requirements.AreMet; }
        catch { return false; }
    }

    static int RequiredDefenceLevel(EquipmentCapability gear)
    {
        int level = 0;
        try
        {
            if (gear.Requirements == null) return 0;
            foreach (Condition condition in gear.Requirements.Conditions)
            {
                if (condition is not LevelCondition levelCondition) continue;
                string entity = "";
                try { entity = levelCondition.Component?.Entity?.Id ?? ""; } catch { }
                if (!entity.EndsWith(":Defence", StringComparison.OrdinalIgnoreCase) &&
                    !entity.Equals("Defence", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (levelCondition.Level > level) level = levelCondition.Level;
            }
        }
        catch { }
        return level;
    }

    static int OffhandTier(Item item, EquipmentCapability gear)
    {
        int level = RequiredDefenceLevel(gear);
        if (level > 0) return level;
        int rank = TierRank(item);
        return rank >= 0 ? (rank + 1) * 10 : 0;
    }

    static double DefenderScore(EquipmentCapability gear)
    {
        double score = 0;
        try
        {
            foreach (CombatStatValue stat in gear.Stats.Stats)
            {
                string id = stat.Stat?.Id ?? "";
                if (id.EndsWith("AttackBonus", StringComparison.OrdinalIgnoreCase) ||
                    id.EndsWith("DefenceBonus", StringComparison.OrdinalIgnoreCase) ||
                    id.EndsWith("MeleeStrengthBonus", StringComparison.OrdinalIgnoreCase))
                    score += stat.Value;
            }
        }
        catch { }
        return score;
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

    static bool IsOffhandType(EquipmentType type) =>
        IsOffhandType(type.DisplayName.Text) || IsOffhandType(type.Id);

    static bool IsOffhandType(string text)
    {
        text = (text ?? "").ToLowerInvariant();
        return text.Contains("offhand") || text.Contains("shield");
    }

    static int OffhandPreference(Item item)
    {
        string text = ((item.Id ?? "") + " " + item.DisplayName.GetPluralText(1)).ToLowerInvariant();
        if (text.Contains("defender")) return 2;
        if (text.Contains("shield")) return 1;
        return 0;
    }

    /// <summary>
    /// Preferred weapon class for each melee stance at the same tier and evasion.
    /// Slash favours the scimitar (and its free offhand defender) over a 2H sword;
    /// Block favours 2H swords; Crush favours mallets; Stab favours swords.
    /// </summary>
    static int WeaponPreference(WeaponCapability weapon, AttackStance stance)
    {
        string type = ShortName(weapon?.Type?.Id ?? weapon?.Type?.DisplayName?.Text ?? "");
        string stanceName = ShortName(stance?.Id ?? stance?.DisplayName?.Text ?? "");
        bool twoHanded = type.Equals("Sword2H", StringComparison.OrdinalIgnoreCase) ||
                         type.Equals("Greatsword", StringComparison.OrdinalIgnoreCase);

        switch (stanceName.ToLowerInvariant())
        {
            case "slash":
                if (type.Equals("Scimitar", StringComparison.OrdinalIgnoreCase)) return 0;
                return twoHanded ? 3 : 1;
            case "stab":
                if (type.Equals("Sword", StringComparison.OrdinalIgnoreCase)) return 0;
                return twoHanded ? 3 : 1;
            case "crush":
                if (type.Equals("Mallet", StringComparison.OrdinalIgnoreCase)) return 0;
                return twoHanded ? 3 : 1;
            case "block":
                return twoHanded ? 0 : 1;
            default:
                return twoHanded ? 2 : 1;
        }
    }

    static string ShortName(string id)
    {
        int colon = id.LastIndexOf(':');
        return colon >= 0 ? id[(colon + 1)..] : id;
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
        public int Preference;
        public double AccuracyBonus;
        public double IntervalMs;
        public string Id => (Item.Id ?? "") + "|" + (Weapon.Type?.Id ?? "") + "|" +
                            (Stance.Id ?? "");
    }
}



