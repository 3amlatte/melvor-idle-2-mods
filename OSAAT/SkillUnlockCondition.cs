using GamesByMalcs.Melvor2.Conditions;

namespace OSAAT;

/// <summary>
/// Dynamic condition used on Shop categories/purchases for a skill that OSAAT has not
/// unlocked yet. IsMet reads current OSAAT state; Refresh raises the met/unmet event
/// when the player starts training (or completes) the skill.
/// </summary>
internal sealed class SkillUnlockCondition : Condition
{
    readonly Func<bool> _isUnlocked;
    readonly string _skillName;
    bool _last;

    public SkillUnlockCondition(string skillName, Func<bool> isUnlocked)
        : base(isOr: false)
    {
        _skillName = skillName;
        _isUnlocked = isUnlocked;
        _last = SafeUnlocked();
    }

    public override bool IsMet => SafeUnlocked();
    public override double ProgressPercent => IsMet ? 1.0 : 0.0;
    public override event EventHandler<ConditionMetEventArgs>? Met;
    public override event EventHandler? Progressed;

    bool SafeUnlocked()
    {
        try { return _isUnlocked(); }
        catch { return false; }
    }

    public void Refresh()
    {
        bool now = SafeUnlocked();
        if (now == _last) return;
        _last = now;
        Progressed?.Invoke(this, EventArgs.Empty);
        Met?.Invoke(this, new ConditionMetEventArgs(now));
    }

    protected override string GetDescriptionText() => $"{_skillName} unlocked in OSAAT";
}
