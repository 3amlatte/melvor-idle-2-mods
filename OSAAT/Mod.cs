using System.Reflection;
using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Components.Actions;
using GamesByMalcs.Melvor2.Components.Experience;
using GamesByMalcs.Melvor2.Core;
using GamesByMalcs.Melvor2.Core.SleepDetection;
using GamesByMalcs.Melvor2.Entities;
using GamesByMalcs.Melvor2.Entities.OfflineProgress;
using GamesByMalcs.Melvor2.GameMenus;
using GamesByMalcs.Melvor2.GameMenus.Pages;
using GamesByMalcs.Melvor2.Modals;
using GamesByMalcs.Melvor2.Saves;
using Godot;
using MelvorModLoader;

namespace OSAAT;

public sealed class OsaatMod : IMod
{
    ModContext _ctx = null!;
    OsaatUi _ui = null!;
    SidebarLocks _locks = null!;
    SaveCardPatch _saveCards = null!;
    readonly PriceBoost _priceBoost = new();

    Game? _game;
    Game? _canceledGame;
    SkillBook? _book;
    OsaatState? _state;
    HashSet<string> _skillIds = new(StringComparer.OrdinalIgnoreCase);
    bool _attached;
    bool _gameEventsHooked;
    ExperienceComponent? _watchedOfflineXp;
    bool _offlineLevel99Hit;
    string _statePath = "";
    string _lastShopLockSignature = "";
    string _pendingOpenSkillId = "";
    int _frame;

    public void OnLoad(ModContext ctx)
    {
        _ctx = ctx;
        _ui = new OsaatUi(ctx.Tree, ctx.Directory, OnWelcomeContinue, OnWelcomeCancel, OnSkillChosen, OnCelebrateContinue);
        _locks = new SidebarLocks(ctx.Tree);
        _saveCards = new SaveCardPatch(ctx.Directory, ctx.Log);
        ctx.Tree.NodeAdded += OnNodeAdded;
        ctx.Frame += OnFrame;
        ctx.Log("Loaded.");
    }

    void OnNodeAdded(Node node)
    {
        if (node is GameView)
        {
            TryBind();
        }
        ShopAdditions.ObserveNode(node);
    }

    void OnFrame()
    {
        _frame++;

        if (_frame % 10 == 0)
        {
            GameModeCard.TryInject(_ctx.Tree.Root, _ctx.Directory, _ctx.Log);
            _saveCards.Apply(_ctx.Tree.Root);
        }

        Game? current = GameAccess.CurrentGame;
        if (_canceledGame != null && (current == null || !ReferenceEquals(current, _canceledGame)))
            _canceledGame = null;
        if (_game != null && (current == null || !ReferenceEquals(current, _game) || !current.IsSaveLoaded))
            Detach();

        if (!_attached)
        {
            if (_frame % 15 == 0) TryBind();
            return;
        }

        TickAttached();
        ShopAdditions.Tick();
        if (_pendingOpenSkillId.Length > 0 && _attached && _book != null && _state != null &&
            string.Equals(_state.Phase, OsaatPhase.Training, StringComparison.OrdinalIgnoreCase))
        {
            string pendingId = _pendingOpenSkillId;
            _pendingOpenSkillId = "";
            SkillInfo? pendingSkill = _book.ById(pendingId);
            if (pendingSkill != null) NavigateToSkill(pendingSkill);
        }
    }

    void TryBind()
    {
        if (_attached) return;
        Game? game = GameAccess.CurrentGame;
        if (game == null || !game.IsSaveLoaded) return;
        if (ReferenceEquals(game, _canceledGame)) return;
        if (ReferenceEquals(game, _game)) return;

        Detach();
        _game = game;

        Guid saveId = ActiveSaveGuid();
        string key = saveId != Guid.Empty
            ? saveId.ToString("N")
            : "char-" + SafeFileName(game.CharacterName);
        _statePath = Path.Combine(_ctx.Directory, "state", key + ".json");

        bool isNewSave = game.LoadedSaveTimestamp == default;
        OsaatState? state;
        if (isNewSave)
        {
            int modeId = SaveManager.NewConfig?.GamemodeId ?? -1;
            if (modeId != GameModeCard.ModeId)
            {
                // Standard character: leave the game completely untouched.
                return;
            }
            try
            {
                if (SaveManager.NewConfig != null)
                    SaveManager.NewConfig.SkipOnboarding = true;
            }
            catch { }
            state = new OsaatState
            {
                Mode = "OSAAT",
                Phase = OsaatPhase.Welcome,
                ActiveSkill = "",
            };
            state.Save(_statePath, _ctx.Log);
            _ctx.Log($"New OSAAT run started for {game.CharacterName}.");
        }
        else
        {
            state = OsaatState.Load(_statePath, _ctx.Log);
            if (state == null || !state.IsOsaat)
            {
                return;
            }
        }

        _book = new SkillBook(game);
        _skillIds = _book.Skills.Select(s => s.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _state = state;
        _attached = true;

        // OSAAT replaces the vanilla onboarding and skill unlock gates.
        try { game.OnboardingSkipped = true; } catch { }
        game.ActionManager.ActionStarted += OnActionStarted;
        HookGameEvents(game);

        _priceBoost.Apply(game, _ctx.Log);
        ShopAdditions.Inject(game, LookupShopSkill, _ctx.Log);

        NormalizeAndOpen();
        _ctx.Log($"Mode active for {game.CharacterName}: phase={_state.Phase}, active={_state.ActiveSkill}, " +
                 $"skillsAt99={_book.CountAt99}/{_book.Count}.");
    }

    void NormalizeAndOpen()
    {
        if (_game == null || _book == null || _state == null) return;

        string phase = _state.Phase ?? OsaatPhase.Choose;
        if (!string.Equals(phase, OsaatPhase.Welcome, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(phase, OsaatPhase.Choose, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(phase, OsaatPhase.Training, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(phase, OsaatPhase.Celebrate, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(phase, OsaatPhase.Complete, StringComparison.OrdinalIgnoreCase))
        {
            phase = OsaatPhase.Choose;
        }

        if (string.Equals(phase, OsaatPhase.Welcome, StringComparison.OrdinalIgnoreCase))
        {
            _state.Phase = OsaatPhase.Welcome;
            _state.ActiveSkill = "";
            _state.Save(_statePath, _ctx.Log);
            ApplyGating();
            _locks.Apply(_book, _state);
            _ui.ShowWelcome(_book);
            return;
        }

        if (string.Equals(phase, OsaatPhase.Training, StringComparison.OrdinalIgnoreCase))
        {
            SkillInfo? active = _book.ById(_state.ActiveSkill);
            if (active == null)
            {
                phase = OsaatPhase.Choose;
                _state.ActiveSkill = "";
            }
            else if (active.IsAt99)
            {
                phase = OsaatPhase.Celebrate;
            }
            else
            {
                _state.Phase = OsaatPhase.Training;
                _state.Save(_statePath, _ctx.Log);
                ApplyGating();
                _locks.Apply(_book, _state);
                _ui.Hide();
                // The game opens on its default skill page (Woodcutting) when no
                // action is active. Send the player to the skill they are actually
                // training instead of leaving a locked skill page open.
                _pendingOpenSkillId = active.Id;
                return;
            }
        }

        if (string.Equals(phase, OsaatPhase.Celebrate, StringComparison.OrdinalIgnoreCase))
        {
            SkillInfo? active = _book.ById(_state.ActiveSkill);
            if (active == null)
            {
                if (_book.Remaining == 0)
                {
                    _state.Phase = OsaatPhase.Complete;
                    _state.ActiveSkill = "";
                    _state.Save(_statePath, _ctx.Log);
                    ApplyGating();
                    _locks.Apply(_book, _state);
                    _ui.Hide();
                }
                else
                {
                    _state.Phase = OsaatPhase.Choose;
                    _state.ActiveSkill = "";
                    _state.Save(_statePath, _ctx.Log);
                    ApplyGating();
                    _locks.Apply(_book, _state);
                    _ui.ShowChooser(_book, firstSkill: false);
                }
                return;
            }

            _state.Phase = OsaatPhase.Celebrate;
            _state.Save(_statePath, _ctx.Log);
            ApplyGating();
            _locks.Apply(_book, _state);
            _ui.ShowCelebration(_book, active);
            return;
        }

        if (string.Equals(phase, OsaatPhase.Complete, StringComparison.OrdinalIgnoreCase))
        {
            _state.Phase = OsaatPhase.Complete;
            _state.ActiveSkill = "";
            _state.Save(_statePath, _ctx.Log);
            ApplyGating();
            _locks.Apply(_book, _state);
            _ui.Hide();
            return;
        }

        // Choose (first skill or next skill after a 99)
        _state.Phase = OsaatPhase.Choose;
        _state.ActiveSkill = "";
        _state.Save(_statePath, _ctx.Log);
        ApplyGating();
        _locks.Apply(_book, _state);
        _ui.ShowChooser(_book, firstSkill: _book.CountAt99 == 0);
    }

    void HookGameEvents(Game game)
    {
        if (_gameEventsHooked) return;
        _gameEventsHooked = true;
        try { game.OfflineRequested += OnOfflineRequested; } catch { }
        try { game.OfflineProgress.SnapshotModalRequested += OnOfflineSnapshotRequested; } catch { }
    }

    void UnhookGameEvents()
    {
        if (!_gameEventsHooked || _game == null) return;
        _gameEventsHooked = false;
        try { _game.OfflineRequested -= OnOfflineRequested; } catch { }
        try { _game.OfflineProgress.SnapshotModalRequested -= OnOfflineSnapshotRequested; } catch { }
    }

    void OnOfflineRequested(object? sender, SleepWakeEventArgs e)
    {
        if (!_attached || _game == null || _state == null) return;
        // Time Skip (and any other manual offline request) runs the game's offline
        // ticks without frame updates. Reassert OSAAT's locks right before it starts.
        ApplyXpGating();
        StopDisallowedActions();
    }

    void OnOfflineSnapshotRequested(object? sender, ModalRequestedEventArgs e)
    {
        if (!_attached || _game == null || _state == null) return;
        // Offline progress / Time Skip finished; keep every non-active skill (and a
        // skill that just reached 99) gated while the welcome-back summary is open.
        ApplyXpGating();
        StopDisallowedActions();
        if (_offlineLevel99Hit)
        {
            _offlineLevel99Hit = false;
            SkillInfo? active = _book?.ById(_state.ActiveSkill);
            if (active != null && active.IsAt99 &&
                string.Equals(_state.Phase, OsaatPhase.Training, StringComparison.OrdinalIgnoreCase))
            {
                _ctx.Log($"{active.Name} reached 99 during offline progress / Time Skip; completed skills keep gaining XP.");
            }
        }
    }

    void WatchOfflineSkill(SkillInfo? skill)
    {
        ExperienceComponent? next = skill?.Entity?.Experience;
        if (ReferenceEquals(next, _watchedOfflineXp)) return;
        if (_watchedOfflineXp != null)
        {
            try { _watchedOfflineXp.LevelChanged -= OnWatchedOfflineLevelChanged; } catch { }
        }
        _watchedOfflineXp = next;
        if (_watchedOfflineXp != null)
        {
            try { _watchedOfflineXp.LevelChanged += OnWatchedOfflineLevelChanged; } catch { }
        }
    }

    void OnWatchedOfflineLevelChanged(object? sender, ValueChangedEventArgs<int> e)
    {
        if (!_attached || _state == null || _game == null) return;
        if (e.NewValue < 99 || e.OldValue >= 99) return;
        if (!string.Equals(_state.Phase, OsaatPhase.Training, StringComparison.OrdinalIgnoreCase)) return;
        // The chosen skill reached 99 during an offline skip / Time Skip. Do NOT
        // disable its XP gain: the user may keep training completed skills past 99
        // (e.g. fishing at 99 to supply Cooking). The celebration screen still opens
        // after the skip finishes, and completed skills remain usable and XP-enabled.
        _offlineLevel99Hit = true;
    }

    void TickAttached()
    {
        if (_game == null || _book == null || _state == null) return;

        // Reassert XP gating and stop any action that is not for the current skill.
        ApplyXpGating();
        StopDisallowedActions();

        if (string.Equals(_state.Phase, OsaatPhase.Training, StringComparison.OrdinalIgnoreCase))
        {
            SkillInfo? active = _book.ById(_state.ActiveSkill);
            if (active != null && active.IsAt99)
            {
                EnterCelebration(active);
                return;
            }
        }

        if (_frame % 6 == 0)
        {
            _locks.Apply(_book, _state);
        }
    }

    void OnActionStarted(object? sender, ActionStartedEventArgs e)
    {
        if (!_attached || _state == null) return;
        if (e.Action == null || IsActionAllowed(e.Action)) return;
        try { e.Action.TryStop(force: true); } catch { }
    }

    bool IsActionAllowed(ActionComponent action)
    {
        if (_game == null || _state == null) return true;
        string entityId = "";
        try { entityId = action.Entity?.Id ?? ""; } catch { }
        if (entityId.Length == 0) return true;

        bool isSkillEntity = _skillIds.Contains(entityId);
        bool isCombatEntity = string.Equals(entityId, "MelvorBase:Combat", StringComparison.OrdinalIgnoreCase);
        if (!isSkillEntity && !isCombatEntity) return true; // non-skill actions (bank etc.) are unaffected

        // Completed skills stay unlocked for gathering/production and keep gaining
        // XP past 99, so the player can still fish at 99 after choosing the next skill
        // (for example to supply Cooking). Only the currently chosen skill gains XP
        // before it reaches 99.
        SkillInfo? directSkill = isSkillEntity ? _book?.ById(entityId) : null;
        if (directSkill != null && directSkill.IsAt99) return true;
        if (isCombatEntity &&
            (string.Equals(_state.Phase, OsaatPhase.Complete, StringComparison.OrdinalIgnoreCase) ||
             _book?.Skills.Any(s => s.IsAt99 && SkillBook.IsCombatSkill(s.LocalId)) == true))
            return true;

        if (!string.Equals(_state.Phase, OsaatPhase.Training, StringComparison.OrdinalIgnoreCase)) return false;

        if (string.Equals(entityId, _state.ActiveSkill, StringComparison.OrdinalIgnoreCase)) return true;

        if (isCombatEntity)
        {
            SkillInfo? active = _book?.ById(_state.ActiveSkill);
            return active != null && SkillBook.CanUseCombatAction(active.LocalId);
        }

        return false;
    }

    void StopDisallowedActions()
    {
        if (_game == null || _state == null) return;
        try
        {
            foreach (ActionComponent action in _game.ActionManager.ActiveActions.ToList())
            {
                if (IsActionAllowed(action)) continue;
                try { action.TryStop(force: true); } catch { }
            }
        }
        catch { }
    }

    void ApplyGating()
    {
        ApplyXpGating();
        StopDisallowedActions();
    }

    void ApplyXpGating()
    {
        if (_book == null || _state == null) return;
        bool training = string.Equals(_state.Phase, OsaatPhase.Training, StringComparison.OrdinalIgnoreCase);
        SkillInfo? active = training ? _book.ById(_state.ActiveSkill) : null;
        foreach (SkillInfo skill in _book.Skills)
        {
            // Completed 99+ skills keep XP gain enabled so they can be trained past 99
            // while gathering/production continues (e.g. 99 Fishing feeding Cooking).
            // Unfinished locked skills stay XP-disabled; the active skill trains.
            bool allow = skill.IsAt99 ||
                         (training && active != null &&
                          string.Equals(skill.Id, active.Id, StringComparison.OrdinalIgnoreCase));
            try { skill.Entity.Experience.ToggleXpGain(allow); } catch { }
        }
        WatchOfflineSkill(active != null && !active.IsAt99 ? active : null);
        RefreshShopSkillLocks();
    }

    ShopAdditions.ShopSkillLookup LookupShopSkill(string? key)
    {
        if (_book == null || _state == null || string.IsNullOrWhiteSpace(key))
            return new ShopAdditions.ShopSkillLookup(false, false, "");
        string raw = key.Trim();
        SkillInfo? info = _book.ById(raw);
        if (info == null)
        {
            string local = raw;
            int colon = local.LastIndexOf(':');
            if (colon >= 0 && colon + 1 < local.Length) local = local[(colon + 1)..];
            info = _book.ByLocalId(local);
        }
        if (info == null)
            info = _book.Skills.FirstOrDefault(s =>
                string.Equals(s.Name, raw, StringComparison.OrdinalIgnoreCase));
        if (info == null) return new ShopAdditions.ShopSkillLookup(false, false, "");
        bool unlocked = info.IsAt99 ||
            (string.Equals(_state.Phase, OsaatPhase.Training, StringComparison.OrdinalIgnoreCase) &&
             string.Equals(_state.ActiveSkill, info.Id, StringComparison.OrdinalIgnoreCase));
        return new ShopAdditions.ShopSkillLookup(true, unlocked, info.Name);
    }

    void RefreshShopSkillLocks()
    {
        if (_book == null || _state == null) return;
        string signature = (_state.Phase ?? "") + "|" + (_state.ActiveSkill ?? "") + "|" + _book.CountAt99;
        if (string.Equals(signature, _lastShopLockSignature, StringComparison.Ordinal)) return;
        _lastShopLockSignature = signature;
        ShopAdditions.RefreshSkillLocks();
    }

    async void OnWelcomeCancel()
    {
        if (!_attached || _game == null || _state == null) return;
        if (!string.Equals(_state.Phase, OsaatPhase.Welcome, StringComparison.OrdinalIgnoreCase)) return;

        string path = _statePath;
        Game game = _game;
        Guid saveId = ActiveSaveGuid();
        _canceledGame = game;
        try
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path)) File.Delete(path);
        }
        catch (Exception e)
        {
            _ctx.Log("Could not remove canceled OSAAT run state: " + e.Message);
        }
        // The game may already have auto-saved the freshly created character; remove it so
        // canceling never leaves a blank save slot behind on the main menu.
        await RemoveBlankSaveAsync(saveId);
        Detach();

        try
        {
            GameView? view = GameAccess.FindGameView();
            MethodInfo? method = typeof(ApplicationView).GetMethod("OnModeChangeRequested",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (view != null && method != null)
            {
                method.Invoke(view, new object[] { new ApplicationModeEventArgs(ApplicationMode.MainMenu) });
                _ctx.Log("Canceled character creation from the OSAAT welcome screen; returning to main menu.");
            }
            else
            {
                _ctx.Log("Could not return to main menu: navigation method not found.");
            }
        }
        catch (Exception e)
        {
            _ctx.Log("Could not return to main menu: " + e.Message);
        }

        // Wait for the game view to unload, then clear the save again in case an auto-save
        // fired while the main menu was loading.
        if (saveId != Guid.Empty)
        {
            for (int i = 0; i < 600; i++)
            {
                await _ctx.Tree.ToSignal(_ctx.Tree, SceneTree.SignalName.ProcessFrame);
                Game? current = GameAccess.CurrentGame;
                if (current == null || !ReferenceEquals(current, game)) break;
            }
            await RemoveBlankSaveAsync(saveId);
        }
    }

    async Task RemoveBlankSaveAsync(Guid saveId)
    {
        if (saveId == Guid.Empty) return;
        try
        {
            List<SaveException> errors = await SaveManager.DeleteSaveWithIdAsync(saveId, backup: true);
            if (errors.Count > 0)
                _ctx.Log("Canceled run save cleanup reported errors: " + errors.Count);
        }
        catch (Exception e)
        {
            _ctx.Log("Could not remove canceled run save: " + e.Message);
        }
    }

    void OnWelcomeContinue()
    {
        if (!_attached || _state == null || _book == null) return;
        if (!string.Equals(_state.Phase, OsaatPhase.Welcome, StringComparison.OrdinalIgnoreCase)) return;
        _state.Phase = OsaatPhase.Choose;
        _state.ActiveSkill = "";
        _state.Save(_statePath, _ctx.Log);
        ApplyGating();
        _locks.Apply(_book, _state);
        _ui.ShowChooser(_book, firstSkill: _book.CountAt99 == 0);
    }

    void OnSkillChosen(string skillId)
    {
        if (!_attached || _state == null || _book == null || _game == null) return;
        if (!string.Equals(_state.Phase, OsaatPhase.Choose, StringComparison.OrdinalIgnoreCase)) return;
        SkillInfo? skill = _book.ById(skillId);
        if (skill == null || skill.IsAt99) return;

        _state.ActiveSkill = skill.Id;
        _state.Phase = OsaatPhase.Training;
        _state.Save(_statePath, _ctx.Log);
        _ui.Hide();
        ApplyGating();
        _locks.Apply(_book, _state);
        _ctx.Log($"Chosen skill: {skill.Name}.");
        NavigateToSkill(skill);
    }

    void EnterCelebration(SkillInfo skill)
    {
        if (_state == null || _book == null) return;
        _state.Phase = OsaatPhase.Celebrate;
        _state.Save(_statePath, _ctx.Log);
        ApplyGating();
        _locks.Apply(_book, _state);
        _ui.ShowCelebration(_book, skill);
        _ctx.Log($"{skill.Name} reached 99 ({_book.CountAt99}/{_book.Count} at 99).");
    }

    void OnCelebrateContinue()
    {
        if (!_attached || _state == null || _book == null) return;
        if (!string.Equals(_state.Phase, OsaatPhase.Celebrate, StringComparison.OrdinalIgnoreCase)) return;

        if (_book.Remaining > 0)
        {
            _state.Phase = OsaatPhase.Choose;
            _state.ActiveSkill = "";
            _state.Save(_statePath, _ctx.Log);
            ApplyGating();
            _locks.Apply(_book, _state);
            _ui.ShowChooser(_book, firstSkill: false);
        }
        else
        {
            _state.Phase = OsaatPhase.Complete;
            _state.ActiveSkill = "";
            _state.Save(_statePath, _ctx.Log);
            ApplyGating();
            _locks.Apply(_book, _state);
            _ui.Hide();
            _ctx.Log("OSAAT run complete: every skill is at 99 (max level).");
        }
    }

    void NavigateToSkill(SkillInfo skill)
    {
        try
        {
            PageNavigationOption? option = _game!.Data.GetDataRegistryOutput<PageNavigationOption>()
                .GetAllObjects()
                .FirstOrDefault(o => o.Entity != null &&
                                     string.Equals(o.Entity.Id, skill.Id, StringComparison.OrdinalIgnoreCase) &&
                                     o.Page != null);
            GamePage? page = option?.Page;
            if (page == null) return;
            GameView? view = GameAccess.FindGameView();
            if (view != null) view.SetCurrentPage(page);
        }
        catch (Exception e)
        {
            _ctx.Log("Could not open the chosen skill page: " + e.Message);
        }
    }

    void Detach()
    {
        UnhookGameEvents();
        WatchOfflineSkill(null);
        _offlineLevel99Hit = false;
        if (_game != null)
        {
            try { _game.ActionManager.ActionStarted -= OnActionStarted; } catch { }
            if (_book != null)
            {
                foreach (SkillInfo skill in _book.Skills)
                {
                    try { skill.Entity.Experience.ToggleXpGain(true); } catch { }
                }
            }
        }
        _priceBoost.Restore();
        ShopAdditions.Clear();
        _lastShopLockSignature = "";
        _pendingOpenSkillId = "";
        try { _ui.Hide(); } catch { }
        try { _locks.Clear(); } catch { }
        _game = null;
        _book = null;
        _state = null;
        _skillIds.Clear();
        _attached = false;
        _statePath = "";
    }

    static Guid ActiveSaveGuid()
    {
        try
        {
            PropertyInfo? prop = typeof(SaveManager).GetProperty("ActiveSaveId",
                BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (prop?.GetValue(null) is Guid fromProp && fromProp != Guid.Empty) return fromProp;
            FieldInfo? field = typeof(SaveManager).GetField("ActiveSaveId__BackingField",
                BindingFlags.Static | BindingFlags.NonPublic);
            if (field?.GetValue(null) is Guid fromField) return fromField;
        }
        catch { }
        return Guid.Empty;
    }

    static string SafeFileName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "default";
        char[] invalid = Path.GetInvalidFileNameChars();
        return new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
    }
}
