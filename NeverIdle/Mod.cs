using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Components.Actions;
using GamesByMalcs.Melvor2.Components.Experience;
using GamesByMalcs.Melvor2.Entities;
using Godot;
using MelvorModLoader;

namespace NeverIdle;

public sealed class NeverIdleMod : IMod
{
    internal sealed class ActivityOption
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Group { get; set; } = "";
        public int Level { get; set; }
    }

    internal sealed class SkillOption
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string GroupLabel { get; set; } = "Category";
        public List<ActivityOption> Activities { get; set; } = new();
    }

    internal sealed class Available
    {
        public List<SkillOption> Skills { get; set; } = new();
    }

    internal sealed class Settings
    {
        public bool Enabled { get; set; } = true;
        public string SkillId { get; set; } = "MelvorBase:Woodcutting";
        public string ActivityId { get; set; } = "";
    }

    static readonly JsonSerializerOptions s_json = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    static readonly (string Id, string Name)[] SkillIds =
    {
        ("MelvorBase:Woodcutting", "Woodcutting"),
        ("MelvorBase:Mining", "Mining"),
        ("MelvorBase:Cooking", "Cooking"),
        ("MelvorBase:Firemaking", "Firemaking"),
        ("MelvorBase:Smithing", "Smithing"),
        ("MelvorBase:Fletching", "Fletching"),
        ("MelvorBase:Crafting", "Crafting"),
        ("MelvorBase:Runecrafting", "Runecrafting"),
        ("MelvorBase:Beastcrafting", "Beastcrafting"),
        ("MelvorBase:Fishing", "Fishing"),
        ("MelvorBase:Astrology", "Astrology"),
        ("MelvorBase:Agility", "Agility"),
        ("MelvorBase:Hunting", "Hunting"),
        ("MelvorBase:Thieving", "Thieving"),
        ("MelvorBase:Herblore", "Herblore")
    };

    ModContext _ctx = null!;
    Game? _game;
    Settings _settings = new();
    Available _available = new();
    NeverIdleWindow? _window;
    int _frame;
    string _lastLog = "";
    DateTime _settingsStamp;
    bool _offlineRestartAttempted;

    internal string SettingsPath => Path.Combine(_ctx.Directory, "settings.json");
    internal string AvailablePath => Path.Combine(_ctx.Directory, "available.json");

    public void OnLoad(ModContext ctx)
    {
        _ctx = ctx;
        _settings = LoadJson<Settings>(SettingsPath) ?? new Settings();
        _settingsStamp = StampOf(SettingsPath);
        if (!File.Exists(SettingsPath)) SaveSettings();
        _available = LoadJson<Available>(AvailablePath) ?? new Available();

        ctx.Tree.NodeAdded += OnNodeAdded;
        ctx.Frame += OnFrame;

        string mods = Directory.GetParent(ctx.Directory)?.FullName ?? "";
        bool modViewer = File.Exists(Path.Combine(mods, "ModViewer", "ModViewer.dll"));
        if (!modViewer)
        {
            _window = new NeverIdleWindow(this, ctx);
            try
            {
                ctx.AddWindow("Never Idle", ToggleWindow, Key.F4);
            }
            catch (Exception e)
            {
                ctx.Log($"F4 window registration failed: {e.GetType().Name}: {e.Message}");
            }
        }

        ctx.Log("Loaded. " + (modViewer
            ? "Edit the skill and activity in Mod Viewer."
            : "Press F4 to choose the skill and activity."));
    }

    void ToggleWindow() => _window?.Toggle();

    void OnNodeAdded(Node node)
    {
        if (node is GamesByMalcs.Melvor2.GameMenus.GameView) TryBind();
    }

    void OnFrame()
    {
        if (++_frame % 30 != 0) return;
        TryBind();
        ReloadSettingsIfChanged();
        if (!GameAccess.IsComputingOffline)
        {
            _offlineRestartAttempted = false;
            EnsureAction();
        }
    }

    void TryBind()
    {
        Game? game = GameAccess.CurrentGame;
        if (game == null || ReferenceEquals(game, _game)) return;

        Detach();
        _game = game;
        try { game.SaveLoaded += OnSaveLoaded; } catch { }
        try { game.ActionManager.ActionStopped += OnActionStopped; } catch { }
        if (!game.IsSaveLoaded) return;

        BuildAvailable(game);
        EnsureAction();
    }

    void OnActionStopped(object? sender, ActionStoppedEventArgs e)
    {
        if (!GameAccess.IsComputingOffline)
        {
            _offlineRestartAttempted = false;
            return;
        }

        if (_offlineRestartAttempted) return;
        _offlineRestartAttempted = true;

        // Loader frames are paused during offline progress, so this is the only chance
        // to start the configured activity after the previous one stops mid-skip.
        EnsureAction();
    }

    void OnSaveLoaded(object? sender, EventArgs e)
    {
        if (_game == null) return;
        try
        {
            BuildAvailable(_game);
            // Start before the load-time offline calculation when nothing is active.
            EnsureAction();
        }
        catch (Exception ex)
        {
            _ctx.Log("Never Idle could not start before offline progress: " + ex.Message);
        }
    }

    void Detach()
    {
        if (_game != null)
        {
            try { _game.SaveLoaded -= OnSaveLoaded; } catch { }
            try { _game.ActionManager.ActionStopped -= OnActionStopped; } catch { }
        }
        _game = null;
    }

    internal Settings ReadSettings()
    {
        Settings loaded = LoadJson<Settings>(SettingsPath) ?? _settings;
        _settings = loaded;
        _settingsStamp = StampOf(SettingsPath);
        return loaded;
    }

    internal Available ReadAvailable()
    {
        Available loaded = LoadJson<Available>(AvailablePath) ?? _available;
        if (loaded.Skills.Count > 0) _available = loaded;
        return _available;
    }

    internal void SaveSettings()
    {
        try
        {
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(_settings, s_json));
            _settingsStamp = StampOf(SettingsPath);
        }
        catch (Exception e) { _ctx.Log("settings.json save failed: " + e.Message); }
    }

    internal void SaveSettings(Settings settings)
    {
        _settings = settings;
        SaveSettings();
    }

    internal void BuildAvailableNow()
    {
        Game? game = GameAccess.CurrentGame;
        if (game is { IsSaveLoaded: true }) BuildAvailable(game);
    }

    void BuildAvailable(Game game)
    {
        var available = new Available();
        foreach (var (id, display) in SkillIds)
        {
            try
            {
                if (!game.Entities.TryGetObjectById(id, out GameEntity? entity)) continue;
                object? action = GetAction(entity);
                if (action == null) continue;

                var activities = new List<ActivityOption>();
                string type = action.GetType().Name;
                if (type.Contains("WoodcuttingActionComponent"))
                    activities = ReadValues(action, "Trees");
                else if (type.Contains("MiningActionComponent"))
                    activities = ReadValues(action, "Rocks");
                else if (type.Contains("FishingActionComponent"))
                    activities = ReadActiveRecipes(action, "Recipes");
                else if (type.Contains("AstrologyActionComponent"))
                    activities = ReadActiveRecipes(action, "ActiveConstellations");
                else if (type.Contains("AgilityActionComponent"))
                    activities = ReadActiveRecipes(action, "Courses");
                else if (type.Contains("HuntingActionComponent"))
                    activities = ReadActiveRecipes(action, "Animals");
                else if (type.Contains("ThievingActionComponent"))
                    activities = ReadActiveRecipes(action);
                else
                    activities = ReadActiveRecipes(action);

                if (activities.Count == 0) continue;
                activities.Sort(CompareActivities);
                string groupLabel =
                    id is "MelvorBase:Fishing" or "MelvorBase:Hunting" or
                        "MelvorBase:Agility" or "MelvorBase:Thieving"
                        ? "Location"
                        : "Category";
                available.Skills.Add(new SkillOption
                {
                    Id = id,
                    Name = display,
                    GroupLabel = groupLabel,
                    Activities = activities
                });
            }
            catch (Exception e)
            {
                _ctx.Log($"Never Idle could not list {display}: {e.Message}");
            }
        }

        if (available.Skills.Count == 0) return;
        _available = available;
        try { File.WriteAllText(AvailablePath, JsonSerializer.Serialize(available, s_json)); }
        catch (Exception e) { _ctx.Log("available.json save failed: " + e.Message); }

        bool valid = available.Skills.Any(s =>
            string.Equals(s.Id, _settings.SkillId, StringComparison.OrdinalIgnoreCase) &&
            s.Activities.Any(a => string.Equals(a.Id, _settings.ActivityId, StringComparison.OrdinalIgnoreCase)));
        if (!valid)
        {
            SkillOption first = available.Skills[0];
            _settings.SkillId = first.Id;
            _settings.ActivityId = first.Activities[0].Id;
            SaveSettings();
        }
    }

    static DateTime StampOf(string path)
    {
        try { return File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue; }
        catch { return DateTime.MinValue; }
    }

    void ReloadSettingsIfChanged()
    {
        DateTime stamp = StampOf(SettingsPath);
        if (stamp == _settingsStamp) return;

        _settingsStamp = stamp;
        _settings = LoadJson<Settings>(SettingsPath) ?? _settings;
        _lastLog = "";
        _ctx.Log($"Settings reloaded: {_settings.SkillId} / {_settings.ActivityId}.");
    }

    /// <summary>Called by Time Skip before its offline calculation starts.</summary>
    public void StartConfiguredActivityNow()
    {
        ReloadSettingsIfChanged();
        EnsureAction();
    }

    void EnsureAction()
    {
        if (_game is not { IsSaveLoaded: true }) return;
        if (!_settings.Enabled) return;
        if (_game.ActionManager.HasActiveAction) return;
        if (_settings.ActivityId.Length == 0) return;

        try
        {
            if (!_game.Entities.TryGetObjectById(_settings.SkillId, out GameEntity? entity)) return;
            object? action = GetAction(entity);
            if (action == null) return;

            bool started;
            string type = action.GetType().Name;
            if (type.Contains("WoodcuttingActionComponent"))
                started = SelectValue(action, "Trees", "SelectTree", _settings.ActivityId);
            else if (type.Contains("MiningActionComponent"))
                started = SelectValue(action, "Rocks", "SelectRock", _settings.ActivityId);
            else if (type.Contains("FishingActionComponent"))
                started = StartFishing(action, _settings.ActivityId);
            else if (type.Contains("AstrologyActionComponent"))
                started = StartAstrology(action, _settings.ActivityId);
            else if (type.Contains("AgilityActionComponent"))
                started = StartAgility(action, _settings.ActivityId);
            else if (type.Contains("HuntingActionComponent"))
                started = StartHunting(action, _settings.ActivityId);
            else if (type.Contains("ThievingActionComponent"))
                started = StartThieving(action, _settings.ActivityId);
            else
                started = SelectRecipe(action, _settings.ActivityId);

            string message = started
                ? $"Started {_settings.ActivityId}."
                : $"Could not start {_settings.ActivityId} (requirements or materials missing).";
            if (message != _lastLog)
            {
                _lastLog = message;
                _ctx.Log(message);
            }
        }
        catch (Exception e)
        {
            _ctx.Log($"Never Idle start failed: {e.GetType().Name}: {e.Message}");
        }
    }

    void ResetAttempt() => _lastLog = "";

    static object? GetAction(GameEntity entity)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        for (Type? type = entity.GetType(); type != null; type = type.BaseType)
        {
            PropertyInfo? property = type.GetProperty("Action", flags);
            if (property != null && typeof(ActionComponent).IsAssignableFrom(property.PropertyType))
                return property.GetValue(entity);
        }

        foreach (PropertyInfo property in entity.GetType().GetProperties(flags))
        {
            if (typeof(ActionComponent).IsAssignableFrom(property.PropertyType))
                return property.GetValue(entity);
        }
        return null;
    }

    static List<ActivityOption> ReadValues(object action, string dictionaryName)
    {
        var result = new List<ActivityOption>();
        foreach (var (key, value) in Pairs(action, dictionaryName))
        {
            ActivityOption? option = Describe(key, value);
            if (option != null) result.Add(option);
        }
        return result;
    }

    static List<ActivityOption> ReadActiveRecipes(object action, string propertyName = "ActiveRecipes")
    {
        var result = new List<ActivityOption>();
        foreach (var (key, value) in Pairs(action, propertyName))
        {
            ActivityOption? option = Describe(key, value);
            if (option != null) result.Add(option);
        }
        return result;
    }

    static ActivityOption? Describe(object key, object? value)
    {
        string id = StringOf(key, "Id");
        string name = DisplayNameOf(key);
        if (id.Length == 0 || name.Length == 0) return null;

        string group = GroupOf(key, value);
        if (string.Equals(group, name, StringComparison.OrdinalIgnoreCase))
            group = "";

        int level = LevelOf(key);
        if (level == 0) level = LevelOf(value);

        string label = name;
        if (level > 0) label += $" (Lv {level})";

        return new ActivityOption { Id = id, Name = label, Group = group, Level = level };
    }

    static string GroupOf(object key, object? value)
    {
        object? group = GetProperty(key, "Location");
        if (group == null) group = GetProperty(key, "Category");
        if (group == null && value != null)
        {
            group = GetProperty(value, "Location");
            if (group == null) group = GetProperty(value, "Category");
        }

        return group == null ? "" : DisplayNameOf(group);
    }

    static int LevelOf(object? target)
    {
        if (target == null) return 0;

        if (GetProperty(target, "Level") is int direct && direct > 0)
            return direct;

        object? requirements = GetProperty(target, "Requirements");
        if (requirements != null &&
            GetProperty(requirements, "Conditions") is IEnumerable conditions)
        {
            foreach (object? condition in conditions)
            {
                if (condition is LevelCondition level && level.Level > 0)
                    return level.Level;
            }
        }

        object? recipe = GetProperty(target, "Recipe");
        if (recipe != null && !ReferenceEquals(recipe, target))
            return LevelOf(recipe);

        return 0;
    }

    static int CompareActivities(ActivityOption a, ActivityOption b)
    {
        if (a.Level != b.Level)
        {
            if (a.Level == 0) return 1;
            if (b.Level == 0) return -1;
            return a.Level.CompareTo(b.Level);
        }

        int byName = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        if (byName != 0) return byName;
        return string.Compare(a.Group, b.Group, StringComparison.OrdinalIgnoreCase);
    }

    static bool StartFishing(object action, string id)
    {
        foreach (var (key, value) in Pairs(action, "Recipes"))
        {
            if (!string.Equals(StringOf(key, "Id"), id, StringComparison.OrdinalIgnoreCase)) continue;
            object? location = GetProperty(value, "ActiveLocation");
            if (location != null) Invoke(action, "SetCurrentLocation", location);
            Invoke(action, "SelectRecipe", value);
            Invoke(action, "TryStart", null);
            return true;
        }
        return false;
    }

    static bool StartAstrology(object action, string id)
    {
        foreach (var (key, value) in Pairs(action, "ActiveConstellations"))
        {
            if (!string.Equals(StringOf(key, "Id"), id, StringComparison.OrdinalIgnoreCase)) continue;
            Invoke(action, "StudyConstellation", value);
            return true;
        }
        return false;
    }

    static bool StartAgility(object action, string id)
    {
        foreach (var (key, value) in Pairs(action, "Courses"))
        {
            if (!string.Equals(StringOf(key, "Id"), id, StringComparison.OrdinalIgnoreCase)) continue;
            Invoke(action, "SelectCourse", value);
            return true;
        }
        return false;
    }

    static bool StartHunting(object action, string id)
    {
        foreach (var (key, value) in Pairs(action, "Animals"))
        {
            if (!string.Equals(StringOf(key, "Id"), id, StringComparison.OrdinalIgnoreCase)) continue;
            object? location = GetProperty(value, "Location");
            if (location != null) Invoke(action, "SelectLocation", location);
            Invoke(action, "SelectAnimal", value);
            Invoke(action, "TryStart", null);
            return true;
        }
        return false;
    }

    static bool StartThieving(object action, string id)
    {
        foreach (var (key, value) in Pairs(action, "ActiveRecipes"))
        {
            if (!string.Equals(StringOf(key, "Id"), id, StringComparison.OrdinalIgnoreCase)) continue;
            Invoke(action, "JumpToRecipe", value);
            return true;
        }
        return false;
    }

    static bool SelectValue(object action, string dictionaryName, string methodName, string id)
    {
        foreach (var (key, value) in Pairs(action, dictionaryName))
        {
            if (!string.Equals(StringOf(key, "Id"), id, StringComparison.OrdinalIgnoreCase)) continue;
            return Invoke(action, methodName, value);
        }
        return false;
    }

    static bool SelectRecipe(object action, string id)
    {
        foreach (var (key, value) in Pairs(action, "ActiveRecipes"))
        {
            if (!string.Equals(StringOf(key, "Id"), id, StringComparison.OrdinalIgnoreCase)) continue;
            if (!Invoke(action, "SelectRecipe", value)) return false;
            Invoke(action, "TryStart", null);
            return (bool?)GetProperty(action, "IsStarted") == true;
        }
        return false;
    }

    static bool Invoke(object target, string name, object? argument)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        MethodInfo? method = target.GetType().GetMethod(name, flags);
        if (method == null) return false;
        object?[] args = argument == null ? Array.Empty<object?>() : new[] { argument };
        method.Invoke(target, args);
        return true;
    }

    static IEnumerable<(object Key, object Value)> Pairs(object target, string propertyName)
    {
        object? dict = GetProperty(target, propertyName);
        if (dict is IDictionary nonGeneric)
        {
            foreach (DictionaryEntry entry in nonGeneric)
            {
                if (entry.Key != null && entry.Value != null)
                    yield return (entry.Key, entry.Value);
            }
            yield break;
        }

        if (dict is IEnumerable enumerable)
        {
            foreach (object? entry in enumerable)
            {
                if (entry == null) continue;
                object? key = GetProperty(entry, "Key");
                object? value = GetProperty(entry, "Value");
                if (key != null && value != null) yield return (key, value);
            }
        }
    }

    static object? GetProperty(object target, string name)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        for (Type? type = target.GetType(); type != null; type = type.BaseType)
        {
            PropertyInfo? property = type.GetProperty(name, flags);
            if (property != null) return property.GetValue(target);
        }
        return null;
    }

    static string StringOf(object target, string propertyName) =>
        GetProperty(target, propertyName) as string ?? "";

    static string DisplayNameOf(object target)
    {
        object? display = GetProperty(target, "DisplayName");
        if (display == null) return StringOf(target, "Id");
        return GetProperty(display, "Text") as string
               ?? display.ToString()
               ?? StringOf(target, "Id");
    }

    static T? LoadJson<T>(string path) where T : class
    {
        try
        {
            if (!File.Exists(path)) return null;
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), s_json);
        }
        catch { return null; }
    }
}
