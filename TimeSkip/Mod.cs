using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;
using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Components.CombatEffects;
using GamesByMalcs.Melvor2.Data;
using GamesByMalcs.Melvor2.Localization;
using GamesByMalcs.Melvor2.Modifiers;
using GamesByMalcs.Melvor2.OfflineProgress;
using Godot;
using MelvorModLoader;

namespace TimeSkip;

/// <summary>
/// A window that skips the character forward by a chosen amount of time. When Mod Viewer is
/// installed it has no hotkey and opens from there; without Mod Viewer, F4 opens it.
/// The skip goes through the game's own offline progress: it pauses, simulates the ticks,
/// and shows the normal offline summary. A temporary FlatOfflineTime bonus raises the cap
/// just long enough for the requested duration to be accepted, then it is removed.
/// </summary>
public sealed class TimeSkipMod : IMod
{
    sealed class Source(string name) : INamedObject
    {
        public ILocalizedString DisplayName { get; } = new LocalizedString(name);
    }

    static readonly Source CapSource = new("TimeSkip: skip cap");

    ModContext _ctx = null!;
    TimeSkipWindow _window = null!;
    Godot.Timer? _pulse;
    int _frame;

    string _status = "Open a character first.";
    bool _capActive;
    bool _offlineFlagSet;
    bool _progressWarned;
    bool _recovering;
    double _skipStartedMs;
    double _lastProgressMs;
    double _lastProgress = -1;
    ModifierSystem? _mods;
    Game? _game;
    object? _state;
    ProgressCounter? _counter;
    double _skipHours;

    static readonly PropertyInfo? s_stateProperty = typeof(Main).GetProperty(
        "InternalState", BindingFlags.Instance | BindingFlags.NonPublic);

    static ModifierValues? s_values;
    static Game? s_valuesFor;

    public void OnLoad(ModContext ctx)
    {
        _ctx = ctx;
        string modsFolder = Directory.GetParent(ctx.Directory)?.FullName ?? "";
        TimeSkipTheme.Initialize(modsFolder, ctx.Directory);
        _window = new TimeSkipWindow(ctx, Skip);

        bool modViewerInstalled = File.Exists(
            Path.Combine(modsFolder, "ModViewer", "ModViewer.dll"));

        if (!modViewerInstalled)
        {
            try
            {
                // No Mod Viewer: F4 opens it, and the loader's Mods menu lists it too.
                ctx.AddWindow("Time Skip", Toggle, Key.F4);
            }
            catch (Exception e)
            {
                ctx.Log($"Loader window registration failed ({e.GetType().Name}); TimeSkip will not have a window.");
            }
        }

        ctx.Frame += OnFrame;

        // Timers keep processing while the SceneTree is paused, unlike the loader's frame
        // callback. Use one to report elapsed time and progress during the offline simulation.
        _pulse = new Godot.Timer
        {
            WaitTime = 1.0,
            Autostart = true,
            OneShot = false,
            ProcessMode = Node.ProcessModeEnum.Always
        };
        _pulse.Timeout += OnPulse;
        ctx.Tree.Root.AddChild(_pulse);

        ctx.Log(modViewerInstalled
            ? "Loaded. Mod Viewer is installed; open TimeSkip by clicking its name there."
            : "Loaded. Press F4 to open TimeSkip.");
    }

    void Toggle()
    {
        _window.Toggle();
        if (_window.Visible) UpdateWindow();
    }

    void OnFrame()
    {
        if (++_frame % 30 != 0) return;   // twice a second

        Game? now = GameAccess.CurrentGame;
        if (_game != null && !ReferenceEquals(_game, now))
        {
            // The old character is gone; its modifier values went with it.
            _capActive = false;
            _offlineFlagSet = false;
            _mods = null;
            _game = null;
            _state = null;
            _counter = null;
        }

        if (_capActive && !GameAccess.IsComputingOffline)
        {
            double seconds = ElapsedSeconds();
            RemoveCap();
            _offlineFlagSet = false;
            _status = $"Finished skipping {Duration.Format(_skipHours)}.";
            _ctx.Log($"Skip {Duration.Format(_skipHours)} finished in {FormatElapsed(seconds)}.");
        }
        else if (_offlineFlagSet && !_capActive && !GameAccess.IsComputingOffline)
        {
            // Safety net: never leave the game marked offline after a skip that was refused.
            ClearOfflineFlag(_game);
            _offlineFlagSet = false;
        }

        if (_window.Visible)
        {
            _window.RefreshTheme();
            UpdateWindow();
        }
    }

    void OnPulse()
    {
        if (!_capActive || _recovering || !GameAccess.IsComputingOffline) return;

        double seconds = ElapsedSeconds();
        (double Current, double Max)? progress = ReadProgress();
        string? percent = null;

        if (progress is { } value && value.Max > 0)
        {
            double current = value.Current;
            double max = value.Max;
            percent = (Math.Clamp(current / max * 100.0, 0.0, 100.0)).ToString("0") + "%";

            if (current > _lastProgress + 0.0001 || _lastProgress < 0)
            {
                _lastProgress = current;
                _lastProgressMs = Time.GetTicksMsec();
            }
            else if (seconds >= 120 && Time.GetTicksMsec() - _lastProgressMs >= 90_000)
            {
                // The game's tick loop has stopped advancing. It has no error handling of its
                // own, so an exception there leaves the offline screen up forever.
                ForceFinish();
                return;
            }
        }
        else if (!_progressWarned)
        {
            _progressWarned = true;
            _ctx.Log("Could not read the offline progress counter; the skip will still finish normally.");
        }

        string detail = FormatElapsed(seconds);
        string status = percent == null
            ? $"Skipping {Duration.Format(_skipHours)}... {detail} elapsed"
            : $"Skipping {Duration.Format(_skipHours)}... {percent} ({detail})";

        _status = status;
        _window.SetStatus(status);
    }

    double ElapsedSeconds() =>
        Math.Max(0, (Time.GetTicksMsec() - _skipStartedMs) / 1000.0);

    static string FormatElapsed(double seconds)
    {
        if (seconds < 60) return $"{seconds:0}s";
        if (seconds < 3600) return $"{(int)(seconds / 60)}m {seconds % 60:00}s";
        return $"{(int)(seconds / 3600)}h {(int)(seconds % 3600 / 60)}m";
    }

    bool ResolveOffline()
    {
        try
        {
            Main? main = GameAccess.FindNode<Main>();
            _state = main == null ? null : s_stateProperty?.GetValue(main);
            _counter = _state?.GetType()
                .GetProperty("OfflineCounter", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.GetValue(_state) as ProgressCounter;
            return _counter != null;
        }
        catch
        {
            _state = null;
            _counter = null;
            return false;
        }
    }

    (double Current, double Max)? ReadProgress()
    {
        if (_counter == null && !ResolveOffline()) return null;

        try { return _counter?.GetProgress(); }
        catch { return null; }
    }

    void ForceFinish()
    {
        _recovering = true;
        _ctx.Log("Offline progress stopped advancing for 90 seconds; finishing the skip and restoring the game.");
        try
        {
            if ((_state == null || _counter == null) && !ResolveOffline())
            {
                _ctx.Log("Could not find the game state to finish the stalled skip.");
                return;
            }

            (double _, double max) = _counter!.GetProgress();
            _counter.SetProgress(max);

            _state!.GetType()
                .GetMethod("ExitOfflineMode", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.Invoke(_state, null);

            _status = $"Finished skipping {Duration.Format(_skipHours)} (the calculation stalled).";
            _window.SetStatus(_status);
        }
        catch (Exception e)
        {
            _ctx.Log("Could not finish the stalled skip: " + (e.InnerException?.Message ?? e.Message));
        }
        finally
        {
            _recovering = false;
        }
    }

    void UpdateWindow()
    {
        Game? game = GameAccess.CurrentGame;
        bool loaded = game is { IsSaveLoaded: true };
        bool offline = GameAccess.IsComputingOffline;

        if (!loaded) _status = "Open a character first.";
        else if (offline) _status = "Skipping...";
        else if (!_capActive && _status.StartsWith("Open a character")) _status = "Ready.";

        _window.SetStatus(_status);
        _window.SetSkipEnabled(loaded && !offline && !_capActive);
    }

    void Skip(double hours)
    {
        Game? game = GameAccess.CurrentGame;
        if (game is not { IsSaveLoaded: true })
        {
            _status = "Open a character first.";
            UpdateWindow();
            return;
        }

        if (_capActive || GameAccess.IsComputingOffline)
        {
            _status = "A skip is already running.";
            UpdateWindow();
            return;
        }

        try
        {
            _game = game;
            _mods = Accessors.ModifiersOf(game);
            _skipStartedMs = Time.GetTicksMsec();
            _lastProgressMs = _skipStartedMs;
            _lastProgress = -1;
            _progressWarned = false;

            // One extra hour of headroom over the requested skip.
            _mods.AddOrUpdate(CapSource, Values(game), (hours + 1) * 3_600_000);
            _capActive = true;
            _skipHours = hours;
            ResolveOffline();

            double capHours = game.OfflineProgress.Component.MaxOfflineTime / 3_600_000.0;
            _ctx.Log($"Skip {Duration.Format(hours)}: temporary offline cap is {capHours:N0} hours.");

            _status = $"Skipping {Duration.Format(hours)}...";
            _window.SetStatus(_status);
            _window.SetSkipEnabled(false);

            // Never Idle only runs between frames, and the tree is paused for the whole
            // skip. Ask it to start its configured action before the offline calculation.
            StartNeverIdleBeforeSkip();

            // The game's manual offline request path does not set the offline flag the way
            // the sleep/wake path does. Set it so the skipped time is treated as offline, but
            // only keep it if the game actually accepts the request.
            if (!GameAccess.IsComputingOffline)
            {
                game.OnOfflineProgressStart();
                _offlineFlagSet = true;
            }

            // The game copies MaxOfflineTime into its progress counter synchronously before
            // it starts the background tick loop, so the temporary cap does its job here.
            game.RequestOfflineHours(hours);

            if (!GameAccess.IsComputingOffline)
            {
                // The game only accepts a manual request while it is in its normal process
                // state. Clear the flag so a refused request cannot leave the game stuck.
                if (_offlineFlagSet)
                {
                    ClearOfflineFlag(game);
                    _offlineFlagSet = false;
                }
                RemoveCap();
                _status = "Could not start the skip. Try again once the game is back on the normal screen.";
                _ctx.Log("Skip refused: the game was not in a state that accepts offline progress.");
                UpdateWindow();
            }
            else
            {
                _ctx.Log($"Skip {Duration.Format(hours)}: offline simulation started; " +
                         "combat skips run every fight and can take several minutes.");
            }
        }
        catch (Exception e)
        {
            if (_offlineFlagSet) ClearOfflineFlag(_game);
            _offlineFlagSet = false;
            RemoveCap();
            _status = $"Could not skip: {e.Message}";
            _ctx.Log("Skip failed: " + e.Message);
            UpdateWindow();
        }
    }

    void StartNeverIdleBeforeSkip()
    {
        try
        {
            FieldInfo? field = typeof(Loader).GetField(
                "s_frame", BindingFlags.NonPublic | BindingFlags.Static);
            if (field?.GetValue(null) is not IEnumerable handlers) return;

            foreach (object item in handlers)
            {
                Type itemType = item.GetType();
                if (itemType.GetField("Item1")?.GetValue(item) is not ModContext owner) continue;
                if (!string.Equals(owner.Name, "NeverIdle", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (itemType.GetField("Item2")?.GetValue(item) is not Action handler) continue;

                object? target = handler.Target;
                if (target == null) continue;

                MethodInfo? start = target.GetType().GetMethod(
                    "StartConfiguredActivityNow",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null, Type.EmptyTypes, null);
                if (start != null)
                {
                    start.Invoke(target, null);
                    _ctx.Log("Started the Never Idle activity before the skip.");
                }
                return;
            }
        }
        catch (Exception e)
        {
            _ctx.Log("Could not start Never Idle before the skip: " + e.Message);
        }
    }

    void ClearOfflineFlag(Game? game)
    {
        if (game == null) return;

        try
        {
            PropertyInfo? property = game.Flags.GetType().GetProperty("IsOffline");
            if (property is { CanWrite: true })
                property.SetValue(game.Flags, false);
        }
        catch (Exception e)
        {
            _ctx.Log("Could not clear the offline flag: " + e.Message);
        }
    }

    void RemoveCap()
    {
        if (!_capActive) return;
        if (GameAccess.IsComputingOffline) return;   // never touch the game during its offline thread

        try { _mods?.Remove(CapSource); }
        catch { /* the game may already be gone */ }

        _capActive = false;
        _mods = null;
    }

    static ModifierValues Values(Game game)
    {
        if (s_values != null && ReferenceEquals(s_valuesFor, game)) return s_values;

        const string json = """
            {
              "Stat": { "StatsType": "MelvorBase:OfflineProgress", "Name": "FlatOfflineTime" },
              "Value": 1,
              "LocalContext": { "Component": { "Entity": "MelvorBase:OfflineProgress", "Component": "Component" } },
              "FromContext": null,
              "Condition": null,
              "Scaling": null
            }
            """;

        var value = new ComponentModifierValue(game.Data, JsonDocument.Parse(json).RootElement);
        s_values = new ModifierValues(
            new List<GlobalModifierValue>(),
            new List<ComponentModifierValue> { value },
            new List<CombatEffectModifierValue>());
        s_valuesFor = game;
        return s_values;
    }
}
