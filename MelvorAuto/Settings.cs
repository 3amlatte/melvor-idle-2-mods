using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MelvorAuto;

public sealed class AutoSellProfile
{
    /// <summary>Item ids auto-sold for this character.</summary>
    public List<string> Items { get; set; } = new();
    /// <summary>Item ids that leave one in the bank when auto-sold for this character.</summary>
    public List<string> KeepOneItems { get; set; } = new();
}

public sealed class Settings
{
    public bool AutoBuryBones { get; set; } = true;
    /// <summary>True once the default "skip bones better than Big Bone" list has been filled in.</summary>
    public bool BoneDefaultsApplied { get; set; }
    /// <summary>Set by 0.2.2 when it added Big Bone to the exclusions.</summary>
    public bool BigBoneDefaultApplied { get; set; }
    /// <summary>True once 0.2.3 restored Big Bone to auto-bury by default.</summary>
    public bool BigBoneDefaultRestored { get; set; }
    public List<string> ExcludedBones { get; set; } = new();
    public bool AutoOpenItems { get; set; } = true;
    public List<string> ExcludedOpenables { get; set; } = new();
    /// <summary>Removes the wine cost from Farming automation.</summary>
    public bool NoWineCost { get; set; } = true;
    /// <summary>Turns on auto-plant, auto-harvest, auto-water and auto-compost together.</summary>
    public bool Automations { get; set; } = true;
    public bool AutoMill { get; set; } = true;
    public bool AutoRanchMaintenance { get; set; } = true;
    public bool AutoRanchPets { get; set; } = true;
    /// <summary>Automatically activate Aurora rare events when they appear.</summary>
    public bool AutoAurora { get; set; }

    /// <summary>Automatically pick the best melee stance and matching weapon against the current enemy.
    /// Ranged and Magic are disabled until their gear handling is reworked, and melee starts off.</summary>
    public bool AutoCombatMelee { get; set; }
    public bool AutoCombatRanged { get; set; }
    public bool AutoCombatMagic { get; set; }
    /// <summary>Equip better weapons from the bank when a matching stance is available.</summary>
    public bool AutoCombatWeaponUpgrade { get; set; } = true;
    /// <summary>Equip higher-tier armour from the bank.</summary>
    public bool AutoCombatArmourUpgrade { get; set; } = true;
    /// <summary>"BestInSlot" or a specific defender item id such as MelvorBase:MantisDefender.</summary>
    public string AutoCombatDefender { get; set; } = "BestInSlot";

    /// <summary>Sell junk items as they arrive.</summary>
    public bool AutoSellJunk { get; set; } = true;
    /// <summary>Legacy global option; migrated into AutoSellKeepOneItems.</summary>
    public bool AutoSellKeepOne { get; set; }
    /// <summary>Item ids that leave one in the bank when auto-sold.</summary>
    public List<string> AutoSellKeepOneItems { get; set; } = new();
    /// <summary>Legacy global list; migrated into the first standard character's profile.</summary>
    public List<string> AutoSellItems { get; set; } = new();
    /// <summary>Per-character auto-sell lists keyed by character name.</summary>
    public Dictionary<string, AutoSellProfile> AutoSellProfiles { get; set; } = new();
    /// <summary>Last character whose auto-sell profile was loaded; used by settings outside a game.</summary>
    public string AutoSellActiveCharacter { get; set; } = "";
    /// <summary>True once the old global list has been copied to a standard character's profile.</summary>
    public bool AutoSellLegacyMigrated { get; set; }

    /// <summary>Opt-in bank organizer. Off by default so existing saves are untouched.</summary>
    public bool BankOrganizerEnabled { get; set; }
    /// <summary>Move new stacks from Inbox to their category tab automatically.</summary>
    public bool BankAutoRoute { get; set; } = true;
    /// <summary>Create separate Melee, Ranged and Magic Gear tabs.</summary>
    public bool BankSplitGearByStyle { get; set; } = true;
    /// <summary>Move items out of the player's own tabs when they belong in a managed tab.</summary>
    public bool BankSortOwnTabs { get; set; }
    /// <summary>Move stacks the player has locked. Off keeps locked stacks where they are.</summary>
    public bool BankMoveLockedItems { get; set; }
    /// <summary>Leave openables in Inbox so Auto Opener can process them first.</summary>
    public bool BankKeepOpenablesInInbox { get; set; } = true;
    /// <summary>Category tabs created by the recommended setup. Stored as BankCategory names.</summary>
    public List<string> BankSetupCategories { get; set; } = new()
    {
        "CombatGear",
        "MeleeGear",
        "RangedGear",
        "MagicGear",
        "Astrology",
        "Slayer",
        "SkillTools",
        "OresBars",
        "WoodSeeds",
        "FishFood",
        "Cooking",
        "CraftFletch",
        "Fletch",
        "FarmHerbs",
        "Ranching",
        "PotionsMagic",
        "HuntingRanching",
        "MonsterDrops",
        "Bones",
        "Misc",
        "Collectables"
    };
    /// <summary>Version used to keep older category tabs up to date.</summary>
    public int BankSetupVersion { get; set; } = 10;
    /// <summary>Delete empty tabs when applying the recommended setup.</summary>
    public bool BankRemoveEmptyTabs { get; set; }

    /// <summary>Item id used as the default compost. Empty means Fertiliser.</summary>
    public string FarmingCompostItem { get; set; } = "";
    public Dictionary<string, long> MillStockedAtUnix { get; set; } = new();

    static readonly JsonSerializerOptions s_options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static Settings Load(string path, Action<string> log)
    {
        try
        {
            if (File.Exists(path))
            {
                Settings? settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path), s_options);
                if (settings != null)
                {
                    settings.AutoSellProfiles ??= new Dictionary<string, AutoSellProfile>();
                    foreach (AutoSellProfile profile in settings.AutoSellProfiles.Values)
                    {
                        profile.Items ??= new List<string>();
                        profile.KeepOneItems ??= new List<string>();
                    }
                    bool changed = settings.MigrateBankSetup();
                    changed |= settings.MigrateAutoSell();
                    if (changed) settings.Save(path, log);
                    return settings;
                }
            }
        }
        catch (Exception e)
        {
            log($"settings.json could not be read, using defaults: {e.Message}");
        }

        var fresh = new Settings();
        fresh.Save(path, log);
        return fresh;
    }

    bool MigrateAutoSell()
    {
        if (!AutoSellKeepOne) return false;

        AutoSellKeepOneItems ??= new List<string>();
        foreach (string id in AutoSellItems ?? new List<string>())
        {
            if (!AutoSellKeepOneItems.Exists(existing =>
                    string.Equals(existing, id, StringComparison.OrdinalIgnoreCase)))
                AutoSellKeepOneItems.Add(id);
        }

        AutoSellKeepOne = false;
        return true;
    }

    public AutoSellProfile? FindAutoSellProfile(string character)
    {
        if (string.IsNullOrWhiteSpace(character) || AutoSellProfiles == null) return null;
        foreach (var pair in AutoSellProfiles)
        {
            if (string.Equals(pair.Key, character, StringComparison.OrdinalIgnoreCase))
            {
                pair.Value.Items ??= new List<string>();
                pair.Value.KeepOneItems ??= new List<string>();
                return pair.Value;
            }
        }
        return null;
    }

    public AutoSellProfile CreateAutoSellProfile(string character, bool isOsaat)
    {
        AutoSellProfiles ??= new Dictionary<string, AutoSellProfile>();
        var profile = new AutoSellProfile();
        // The old global list belonged to the existing standard characters; copy it
        // once to the first standard character that opens. New/OSAAT characters start
        // with their own empty list.
        if (!isOsaat && !AutoSellLegacyMigrated)
        {
            profile.Items = (AutoSellItems ?? new List<string>())
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            profile.KeepOneItems = (AutoSellKeepOneItems ?? new List<string>())
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            AutoSellLegacyMigrated = true;
            AutoSellItems = new List<string>();
            AutoSellKeepOneItems = new List<string>();
        }
        AutoSellProfiles[character] = profile;
        return profile;
    }

    bool MigrateBankSetup()
    {
        BankSetupCategories ??= new List<string>();

        bool changed = false;
        if (BankSetupVersion < 8)
        {
            foreach (string removed in new[]
                     { "Ammunition", "Gems", "Runes", "Slayer", "Beastcrafting" })
            {
                changed |= BankSetupCategories.RemoveAll(existing =>
                    string.Equals(existing, removed, StringComparison.OrdinalIgnoreCase)) > 0;
            }

            // Older builds stored only a partial category list. From this version
            // on, Quick setup starts with every category enabled.
            foreach (BankCategory category in Enum.GetValues<BankCategory>())
            {
                if (category == BankCategory.Inbox) continue;
                string name = category.ToString();
                if (!BankSetupCategories.Exists(existing =>
                        string.Equals(existing, name, StringComparison.OrdinalIgnoreCase)))
                {
                    BankSetupCategories.Add(name);
                    changed = true;
                }
            }

            BankSetupVersion = 8;
            changed = true;
        }

        if (BankSetupVersion < 9)
        {
            if (!BankSetupCategories.Exists(existing =>
                    string.Equals(existing, "Ranching", StringComparison.OrdinalIgnoreCase)))
            {
                BankSetupCategories.Add("Ranching");
                changed = true;
            }
            BankSetupVersion = 9;
            changed = true;
        }

        if (BankSetupVersion < 10)
        {
            if (!BankSetupCategories.Exists(existing =>
                    string.Equals(existing, "Slayer", StringComparison.OrdinalIgnoreCase)))
            {
                BankSetupCategories.Add("Slayer");
                changed = true;
            }
            BankSetupVersion = 10;
            changed = true;
        }
        return changed;
    }

    public void Save(string path, Action<string> log)
    {
        try { File.WriteAllText(path, JsonSerializer.Serialize(this, s_options)); }
        catch (Exception e) { log($"settings.json could not be saved: {e.Message}"); }
    }
}
