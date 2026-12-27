using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Components.Experience;
using GamesByMalcs.Melvor2.Entities;
using Godot;

namespace OSAAT;

internal sealed class SkillInfo
{
    public required string Id { get; init; }
    public required string LocalId { get; init; }
    public required string Name { get; init; }
    public required Texture2D? Icon { get; init; }
    public required ILeveledEntity<ExperienceComponent> Entity { get; init; }
    public bool IsCombat { get; init; }

    public int Level => Entity.Experience.Level;
    public bool IsAt99 => Level >= 99;
}

/// <summary>The 25 current game skills, read from the loaded game so names, icons and levels stay in sync.</summary>
internal sealed class SkillBook
{
    // Display order: combat skills first, then gathering and artisan skills.
    static readonly string[] Order =
    {
        "Attack", "Strength", "Defence", "Hitpoints", "Ranged", "Magic", "Prayer", "Slayer",
        "Woodcutting", "Fishing", "Mining", "Farming", "Ranching", "Hunting", "Agility",
        "Firemaking", "Cooking", "Smithing", "Fletching", "Crafting", "Runecrafting",
        "Herblore", "Beastcrafting", "Thieving", "Astrology",
    };

    static readonly HashSet<string> CombatSkills = new(StringComparer.OrdinalIgnoreCase)
    {
        "Attack", "Strength", "Defence", "Hitpoints", "Ranged", "Magic", "Prayer", "Slayer",
    };

    // Combat skills that are trained by fighting. Prayer is trained by burying bones instead.
    static readonly HashSet<string> CombatActionSkills = new(StringComparer.OrdinalIgnoreCase)
    {
        "Attack", "Strength", "Defence", "Hitpoints", "Ranged", "Magic", "Slayer",
    };

    public IReadOnlyList<SkillInfo> Skills { get; }
    readonly Dictionary<string, SkillInfo> _byId;

    public SkillBook(Game game)
    {
        var found = new Dictionary<string, SkillInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (ILeveledEntity<ExperienceComponent> entity in game.LeveledEntities)
        {
            string local = entity.LocalId;
            Texture2D? icon = null;
            try { icon = entity.Icon; } catch { }
            if (icon == null)
            {
                try { icon = ResourceLoader.Load<Texture2D>(entity.IconPath); } catch { }
            }
            found[local] = new SkillInfo
            {
                Id = entity.Id,
                LocalId = local,
                Name = entity.DisplayName.Message,
                Icon = icon,
                Entity = entity,
                IsCombat = CombatSkills.Contains(local),
            };
        }

        var ordered = new List<SkillInfo>();
        foreach (string local in Order)
        {
            if (!found.Remove(local, out SkillInfo? info)) continue;
            ordered.Add(info);
        }
        foreach (SkillInfo extra in found.Values.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase))
            ordered.Add(extra);

        Skills = ordered;
        _byId = ordered.ToDictionary(s => s.Id, StringComparer.OrdinalIgnoreCase);
    }

    public int Count => Skills.Count;
    public int CountAt99 => Skills.Count(s => s.IsAt99);
    public int Remaining => Skills.Count(s => !s.IsAt99);

    public SkillInfo? ById(string? id) =>
        !string.IsNullOrEmpty(id) && _byId.TryGetValue(id, out SkillInfo? info) ? info : null;

    public SkillInfo? ByLocalId(string? localId) =>
        Skills.FirstOrDefault(s => string.Equals(s.LocalId, localId, StringComparison.OrdinalIgnoreCase));

    public static bool IsCombatSkill(string? localId) =>
        !string.IsNullOrEmpty(localId) && CombatSkills.Contains(localId);

    public static bool CanUseCombatAction(string? localId) =>
        !string.IsNullOrEmpty(localId) && CombatActionSkills.Contains(localId);
}
