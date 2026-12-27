using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using Godot;
using GamesByMalcs.Melvor2;
using MelvorModLoader;

namespace ModViewer;

internal static class SettingsPage
{
    static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver()
    };

    static readonly string[] FarmerKeys =
    {
        "NoWineCost", "Automations", "AutoMill"
    };

    static readonly string[] RanchKeys =
    {
        "AutoRanchMaintenance", "AutoRanchPets"
    };

    static readonly double[] Multipliers =
    {
        1.0, 1.5, 2.0, 2.5, 3.0, 3.5, 4.0, 4.5, 5.0, 6.0, 7.0, 8.0, 9.0, 10.0
    };

    public static Control Build(ModEntry entry, Action<string> log, Action<string> status)
    {
        var column = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", 6);

        string folder = Directory.Exists(entry.Path)
            ? entry.Path
            : Path.GetDirectoryName(entry.Path) ?? entry.Path;
        string path = Path.Combine(folder, "settings.json");

        if (!File.Exists(path))
        {
            column.AddChild(TextLabel("This mod has no settings.json."));
            return column;
        }

        if (entry.Name.Equals("BetterAstrology", StringComparison.OrdinalIgnoreCase))
            BuildBetterAstrology(path, column, status);
        else if (entry.Name.Equals("BiggerPastures", StringComparison.OrdinalIgnoreCase))
            BuildBiggerPastures(path, column, status);
        else if (entry.Name.Equals("NeverIdle", StringComparison.OrdinalIgnoreCase))
            BuildNeverIdle(folder, path, column, status);
        else if (entry.Name.Equals("MelvorAuto", StringComparison.OrdinalIgnoreCase))
            BuildMelvorAuto(folder, path, column, log, status);
        else if (entry.Name.Equals("MorePets", StringComparison.OrdinalIgnoreCase))
            BuildMorePets(path, column, log, status);
        else
            BuildGeneric(path, column, log, status);

        return column;
    }

    static JsonObject LoadObject(string path, Action<string> log)
    {
        try { return JsonNode.Parse(File.ReadAllText(path)) as JsonObject ?? new JsonObject(); }
        catch (Exception e)
        {
            log($"Could not read {Path.GetFileName(path)}: {e.Message}");
            return new JsonObject();
        }
    }

    static void BuildBetterAstrology(string path, VBoxContainer column, Action<string> status)
    {
        JsonObject settings = LoadObject(path, _ => { });

        var knowledge = AddMultiplierRow(column, "Knowledge multiplier", settings,
            "Astrology Knowledge Multiplier");
        var xp = AddMultiplierRow(column, "Astrology XP multiplier", settings,
            "Astrology XP Multiplier");
        var sighting = AddMultiplierRow(column, "Sighting gain multiplier", settings,
            "Astrology Sighting Multiplier");

        string currentPetArt = String(settings, "Astrology Pet Art");
        // Missing Pet Art means the game's own Shooty icon; old files without it used
        // the custom owl only because the game used to ship no Shooty artwork.
        bool customPetOn = !string.IsNullOrEmpty(currentPetArt) &&
                           !currentPetArt.Equals("Game", StringComparison.OrdinalIgnoreCase);

        var customPet = new CheckBox
        {
            Text = "Custom pet",
            ButtonPressed = customPetOn,
            TooltipText = "Use the included owl art instead of the game's Shooty icon."
        };

        string[] petArtLabels = { "Flat", "Storybook" };
        string[] petArtValues = { "Flat", "Storybook" };

        var petArtRow = new HBoxContainer { Visible = customPetOn };
        petArtRow.AddThemeConstantOverride("separation", 10);

        var petArtLabel = TextLabel("Art");
        petArtLabel.CustomMinimumSize = new Vector2(230, 0);
        petArtRow.AddChild(petArtLabel);

        var petArt = new OptionButton { CustomMinimumSize = new Vector2(170, 0) };
        petArt.AddItem(petArtLabels[0]);
        petArt.AddItem(petArtLabels[1]);
        petArt.Selected = currentPetArt.Equals("Storybook", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        petArtRow.AddChild(petArt);
        petArtRow.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        customPet.Toggled += pressed => petArtRow.Visible = pressed;

        string currentColour = String(settings, "Astrology Constellation Colour");
        if (string.IsNullOrEmpty(currentColour)) currentColour = "Gold";

        string[] colours = { "Gold", "Blue", "Purple", "Green", "Red", "White", "Original" };
        var colourRow = new HBoxContainer();
        colourRow.AddThemeConstantOverride("separation", 10);

        var colourLabel = TextLabel("Constellation colour");
        colourLabel.CustomMinimumSize = new Vector2(230, 0);
        colourRow.AddChild(colourLabel);

        var colour = new OptionButton { CustomMinimumSize = new Vector2(170, 0) };
        int colourSelected = 0;
        for (int i = 0; i < colours.Length; i++)
        {
            colour.AddItem(colours[i]);
            if (colours[i].Equals(currentColour, StringComparison.OrdinalIgnoreCase))
                colourSelected = i;
        }
        colour.Selected = colourSelected;
        colourRow.AddChild(colour);
        colourRow.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        column.AddChild(colourRow);

        column.AddChild(new HSeparator());

        column.AddChild(customPet);
        column.AddChild(petArtRow);

        var gold = new CheckBox
        {
            Text = "Gold drops while studying",
            ButtonPressed = Bool(settings, "Astrology Gold Drops", true),
            TooltipText = "Random GP drops while studying Astrology."
        };
        column.AddChild(gold);

        var shootyBonus = new CheckBox
        {
            Text = "Shooty bonus: +20% knowledge/speed",
            ButtonPressed = Bool(settings, "Astrology Shooty Bonus", true)
        };
        column.AddChild(shootyBonus);

        var save = new Button { Text = "Save", SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd };
        save.Pressed += () =>
        {
            try
            {
                settings["Astrology Knowledge Multiplier"] = JsonValue.Create(knowledge.Value());
                settings["Astrology XP Multiplier"] = JsonValue.Create(xp.Value());
                settings["Astrology Sighting Multiplier"] = JsonValue.Create(sighting.Value());
                settings["Astrology Gold Drops"] = JsonValue.Create(gold.ButtonPressed);
                if (customPet.ButtonPressed)
                {
                    int petArtIndex = Math.Clamp(petArt.Selected, 0, petArtValues.Length - 1);
                    settings["Astrology Pet Art"] = JsonValue.Create(petArtValues[petArtIndex]);
                    settings["Astrology Custom Pet Icon"] = JsonValue.Create(true);
                }
                else
                {
                    settings["Astrology Pet Art"] = JsonValue.Create("Game");
                    settings["Astrology Custom Pet Icon"] = JsonValue.Create(false);
                }
                settings["Astrology Shooty Bonus"] = JsonValue.Create(shootyBonus.ButtonPressed);
                int colourIndex = Math.Clamp(colour.Selected, 0, colours.Length - 1);
                settings["Astrology Constellation Colour"] = JsonValue.Create(colours[colourIndex]);
                File.WriteAllText(path, settings.ToJsonString(WriteOptions));
                status("Saved. Better Astrology applies the changes immediately.");
            }
            catch (Exception e) { status("Could not save: " + e.Message); }
        };
        column.AddChild(save);
    }

    static (OptionButton Button, List<double> Values, Func<double> Value) AddMultiplierRow(
        VBoxContainer column, string labelText, JsonObject settings, string key,
        Action<double>? onChanged = null)
    {
        double current = Math.Clamp(Number(settings, key, 1.0), 1.0, 10.0);
        var values = new List<double>(Multipliers);
        if (!values.Any(value => Math.Abs(value - current) < 0.0001))
            values.Add(current);
        values.Sort();

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);

        var label = TextLabel(labelText);
        label.CustomMinimumSize = new Vector2(230, 0);
        row.AddChild(label);

        var button = new OptionButton { CustomMinimumSize = new Vector2(170, 0) };
        int selected = 0;
        for (int i = 0; i < values.Count; i++)
        {
            button.AddItem(MultiplierLabel(values[i]));
            if (Math.Abs(values[i] - current) < 0.0001) selected = i;
        }
        button.Selected = selected;
        row.AddChild(button);

        var preview = TextLabel("");
        preview.AddThemeFontSizeOverride("font_size", 12);
        preview.AddThemeColorOverride("font_color", ViewerTheme.Current.Muted);
        row.AddChild(preview);

        row.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        column.AddChild(row);

        void UpdatePreview()
        {
            double value = values[Math.Clamp(button.Selected, 0, values.Count - 1)];
            preview.Text = value <= 1.0001 ? "1x (normal)" : $"{value:0.#}x";
        }

        button.ItemSelected += _ =>
        {
            UpdatePreview();
            onChanged?.Invoke(values[Math.Clamp(button.Selected, 0, values.Count - 1)]);
        };
        UpdatePreview();

        return (button, values, () => values[Math.Clamp(button.Selected, 0, values.Count - 1)]);
    }

    static string MultiplierLabel(double value)
    {
        string text = value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
        return $"{text}x";
    }

    static double Number(JsonObject obj, string key, double fallback) =>
        obj[key] is JsonValue value && value.TryGetValue(out double number) ? number : fallback;

    static void BuildBiggerPastures(string path, VBoxContainer column, Action<string> status)
    {
        JsonObject settings = LoadObject(path, _ => { });

        var title = TextLabel("Pasture size");
        title.AddThemeFontSizeOverride("font_size", 16);
        title.AddThemeColorOverride("font_color", ViewerTheme.Current.Accent);
        column.AddChild(title);

        column.AddChild(TextLabel("How many times the normal animal limit each Ranching enclosure gets."));

        int[] values = { 2, 3, 4, 5 };
        int current = Int(settings, "AnimalLimitMultiplier");
        int selected = 0;
        for (int i = 0; i < values.Length; i++)
        {
            if (values[i] == current) selected = i;
        }

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        var label = TextLabel("Animal limit");
        label.CustomMinimumSize = new Vector2(220, 0);
        row.AddChild(label);

        var option = new OptionButton { CustomMinimumSize = new Vector2(170, 0) };
        for (int i = 0; i < values.Length; i++)
        {
            option.AddItem(values[i] == 2 ? "2x (default)" : $"{values[i]}x");
        }
        option.Selected = selected;
        row.AddChild(option);
        row.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        column.AddChild(row);

        var note = TextLabel("2x is the original default. Changes apply immediately.");
        note.AddThemeFontSizeOverride("font_size", 11);
        note.AddThemeColorOverride("font_color", ViewerTheme.Current.Muted);
        column.AddChild(note);

        var save = new Button { Text = "Save", SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd };
        save.Pressed += () =>
        {
            try
            {
                int index = Math.Clamp(option.Selected, 0, values.Length - 1);
                int multiplier = values[index];
                settings["AnimalLimitMultiplier"] = JsonValue.Create(multiplier);
                File.WriteAllText(path, settings.ToJsonString(WriteOptions));
                status($"Saved. Pastures now hold {multiplier}x the normal animals.");
            }
            catch (Exception e) { status("Could not save: " + e.Message); }
        };
        column.AddChild(save);
    }

    static string CurrentCharacterName()
    {
        try
        {
            Game? game = GameAccess.CurrentGame;
            if (game is { IsSaveLoaded: true })
            {
                string name = (game.CharacterName ?? "").Trim();
                if (name.Length > 0) return name;
            }
        }
        catch { }
        return "";
    }

    static JsonObject CharacterSettingsFor(JsonObject root, JsonObject? characters, string character)
    {
        if (characters != null)
        {
            if (characters[character] is JsonObject direct) return direct;
            foreach (var pair in characters)
            {
                if (pair.Value is JsonObject obj &&
                    string.Equals(pair.Key, character, StringComparison.OrdinalIgnoreCase))
                    return obj;
            }
        }
        // Older single-character settings file: use top-level fields.
        return root;
    }

    static void BuildNeverIdle(string folder, string path, VBoxContainer column,
        Action<string> status)
    {
        JsonObject settings = LoadObject(path, _ => { });
        string availablePath = Path.Combine(folder, "available.json");
        if (!File.Exists(availablePath))
        {
            column.AddChild(TextLabel("Open a character once so Never Idle can list skills and activities."));
            return;
        }

        JsonObject available = LoadObject(availablePath, _ => { });
        var skills = new List<JsonObject>();
        if (available["Skills"] is JsonArray array)
        {
            foreach (JsonNode? node in array)
                if (node is JsonObject skill) skills.Add(skill);
        }

        if (skills.Count == 0)
        {
            column.AddChild(TextLabel("No supported activities were found."));
            return;
        }

        JsonObject characters = settings["Characters"] as JsonObject ?? new JsonObject();
        string currentCharacter = CurrentCharacterName();
        var characterNames = new List<string>();
        if (currentCharacter.Length > 0) characterNames.Add(currentCharacter);
        foreach (var pair in characters)
        {
            if (pair.Value is not JsonObject) continue;
            if (!characterNames.Any(n => string.Equals(n, pair.Key, StringComparison.OrdinalIgnoreCase)))
                characterNames.Add(pair.Key);
        }
        characterNames.Sort(StringComparer.OrdinalIgnoreCase);
        if (currentCharacter.Length > 0)
        {
            characterNames.RemoveAll(n => string.Equals(n, currentCharacter, StringComparison.OrdinalIgnoreCase));
            characterNames.Insert(0, currentCharacter);
        }
        if (characterNames.Count == 0) characterNames.Add("Default");

        string selectedCharacter = currentCharacter.Length > 0 ? currentCharacter : characterNames[0];
        JsonObject characterSettings = CharacterSettingsFor(settings, characters, selectedCharacter);

        var characterRow = new HBoxContainer();
        characterRow.AddThemeConstantOverride("separation", 10);
        var characterLabel = TextLabel("Character");
        characterLabel.CustomMinimumSize = new Vector2(90, 0);
        characterRow.AddChild(characterLabel);
        var characterButton = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        characterRow.AddChild(characterButton);
        column.AddChild(characterRow);
        foreach (string name in characterNames)
        {
            string display = currentCharacter.Length > 0 &&
                             string.Equals(name, currentCharacter, StringComparison.OrdinalIgnoreCase)
                ? name + " (current)"
                : name;
            characterButton.AddItem(display);
        }
        int characterIndex = Math.Max(0, characterNames.FindIndex(n =>
            string.Equals(n, selectedCharacter, StringComparison.OrdinalIgnoreCase)));
        characterButton.Selected = characterIndex;

        var enabled = new CheckBox
        {
            Text = "Enabled",
            ButtonPressed = Bool(characterSettings, "Enabled", true)
        };
        column.AddChild(enabled);

        var intro = TextLabel(
            "When the character is idle, starts that character's selected fallback activity, including before offline progress.");
        intro.AddThemeFontSizeOverride("font_size", 11);
        intro.AddThemeColorOverride("font_color", ViewerTheme.Current.Muted);
        column.AddChild(intro);

        var skillRow = new HBoxContainer();
        skillRow.AddThemeConstantOverride("separation", 10);
        var skillLabel = TextLabel("Skill");
        skillLabel.CustomMinimumSize = new Vector2(90, 0);
        skillRow.AddChild(skillLabel);
        var skillButton = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        skillRow.AddChild(skillButton);
        column.AddChild(skillRow);

        var groupRow = new HBoxContainer { Visible = false };
        groupRow.AddThemeConstantOverride("separation", 10);
        var groupLabel = TextLabel("Category");
        groupLabel.CustomMinimumSize = new Vector2(90, 0);
        groupRow.AddChild(groupLabel);
        var groupButton = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        groupRow.AddChild(groupButton);
        column.AddChild(groupRow);

        var activityRow = new HBoxContainer();
        activityRow.AddThemeConstantOverride("separation", 10);
        var activityLabel = TextLabel("Activity");
        activityLabel.CustomMinimumSize = new Vector2(90, 0);
        activityRow.AddChild(activityLabel);
        var activityButton = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        activityRow.AddChild(activityButton);
        column.AddChild(activityRow);

        var activities = new List<JsonObject>();
        var groups = new List<string>();
        var shownActivities = new List<JsonObject>();
        string selectedSkill = String(characterSettings, "SkillId");
        string selectedActivity = String(characterSettings, "ActivityId");

        JsonObject CurrentSkill()
        {
            int index = Math.Clamp(skillButton.Selected, 0, skills.Count - 1);
            return skills[index];
        }

        void LoadActivities()
        {
            activities.Clear();
            if (CurrentSkill()["Activities"] is JsonArray list)
            {
                foreach (JsonNode? node in list)
                    if (node is JsonObject activity) activities.Add(activity);
            }
        }

        void BuildGroups()
        {
            groups.Clear();
            var lowestLevel = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (JsonObject activity in activities)
            {
                string group = String(activity, "Group");
                if (group.Length == 0) continue;
                int level = Int(activity, "Level");
                if (!lowestLevel.TryGetValue(group, out int current) || level < current)
                    lowestLevel[group] = level;
            }

            groups.AddRange(lowestLevel
                .OrderBy(pair => pair.Value)
                .ThenBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
                .Select(pair => pair.Key));
        }

        void FillActivities(string selectedId)
        {
            activityButton.Clear();
            shownActivities.Clear();
            string group = groupRow.Visible && groups.Count > 0
                ? groups[Math.Clamp(groupButton.Selected, 0, groups.Count - 1)]
                : "";

            int selected = 0;
            foreach (JsonObject activity in activities)
            {
                if (group.Length > 0 &&
                    !string.Equals(String(activity, "Group"), group, StringComparison.OrdinalIgnoreCase))
                    continue;

                string name = String(activity, "Name");
                activityButton.AddItem(name.Length > 0 ? name : String(activity, "Id"));
                if (string.Equals(String(activity, "Id"), selectedId, StringComparison.OrdinalIgnoreCase))
                    selected = shownActivities.Count;
                shownActivities.Add(activity);
            }
            if (shownActivities.Count > 0) activityButton.Selected = selected;
        }

        void FillGroups(string selectedId)
        {
            LoadActivities();
            BuildGroups();

            JsonObject skill = CurrentSkill();
            string label = String(skill, "GroupLabel");
            groupLabel.Text = label.Length > 0 ? label : "Category";

            groupRow.Visible = groups.Count > 1;
            groupButton.Clear();
            int groupIndex = 0;
            if (groups.Count > 0)
            {
                string wanted = "";
                foreach (JsonObject activity in activities)
                {
                    if (!string.Equals(String(activity, "Id"), selectedId,
                            StringComparison.OrdinalIgnoreCase))
                        continue;
                    wanted = String(activity, "Group");
                    break;
                }

                for (int i = 0; i < groups.Count; i++)
                {
                    groupButton.AddItem(groups[i]);
                    if (wanted.Length > 0 &&
                        string.Equals(groups[i], wanted, StringComparison.OrdinalIgnoreCase))
                        groupIndex = i;
                }
                groupButton.Selected = Math.Clamp(groupIndex, 0, groups.Count - 1);
            }

            FillActivities(selectedId);
        }

        void ApplyCharacter(string character)
        {
            selectedCharacter = character;
            characterSettings = CharacterSettingsFor(settings, characters, character);
            enabled.ButtonPressed = Bool(characterSettings, "Enabled", true);
            selectedSkill = String(characterSettings, "SkillId");
            selectedActivity = String(characterSettings, "ActivityId");

            int skillIndex = 0;
            for (int i = 0; i < skills.Count; i++)
            {
                if (string.Equals(String(skills[i], "Id"), selectedSkill,
                        StringComparison.OrdinalIgnoreCase))
                {
                    skillIndex = i;
                    break;
                }
            }
            skillButton.Selected = skillIndex;
            FillGroups(selectedActivity);
        }

        for (int i = 0; i < skills.Count; i++)
        {
            string name = String(skills[i], "Name");
            skillButton.AddItem(name.Length > 0 ? name : String(skills[i], "Id"));
        }
        skillButton.ItemSelected += _ =>
        {
            selectedActivity = "";
            FillGroups("");
        };
        groupButton.ItemSelected += _ => FillActivities("");
        characterButton.ItemSelected += _ =>
        {
            int index = Math.Clamp(characterButton.Selected, 0, characterNames.Count - 1);
            ApplyCharacter(characterNames[index]);
        };
        ApplyCharacter(selectedCharacter);

        var save = new Button { Text = "Save", SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd };
        save.Pressed += () =>
        {
            try
            {
                int s = Math.Clamp(skillButton.Selected, 0, skills.Count - 1);
                string skillId = String(skills[s], "Id");
                string activityId = "";
                if (shownActivities.Count > 0)
                {
                    int a = Math.Clamp(activityButton.Selected, 0, shownActivities.Count - 1);
                    activityId = String(shownActivities[a], "Id");
                }

                int c = Math.Clamp(characterButton.Selected, 0, characterNames.Count - 1);
                string character = characterNames[c];
                if (settings["Characters"] is not JsonObject chars)
                {
                    chars = new JsonObject();
                    settings["Characters"] = chars;
                }
                var entry = new JsonObject
                {
                    ["Enabled"] = JsonValue.Create(enabled.ButtonPressed),
                    ["SkillId"] = JsonValue.Create(skillId),
                    ["ActivityId"] = JsonValue.Create(activityId)
                };
                chars[character] = entry;
                // Keep legacy top-level fields in sync for older builds.
                settings["Enabled"] = JsonValue.Create(enabled.ButtonPressed);
                settings["SkillId"] = JsonValue.Create(skillId);
                settings["ActivityId"] = JsonValue.Create(activityId);
                File.WriteAllText(path, settings.ToJsonString(WriteOptions));
                status($"Saved Never Idle for {character}. Applies the next time that character is idle.");
            }
            catch (Exception e) { status("Could not save: " + e.Message); }
        };
        column.AddChild(save);
    }

    static void BuildMorePets(string path, VBoxContainer column, Action<string> log, Action<string> status)
    {
        JsonObject settings = LoadObject(path, log);

        var custom = new CheckBox
        {
            Text = "Custom skilling pets",
            ButtonPressed = Bool(settings, "Custom Skilling Pets", false),
            TooltipText = "Use the included art for the skill pets instead of the game's icons."
        };
        column.AddChild(custom);

        string currentStyle = String(settings, "Custom Skilling Pet Style");
        var styleRow = new HBoxContainer { Visible = custom.ButtonPressed };
        styleRow.AddThemeConstantOverride("separation", 10);
        var styleLabel = TextLabel("Art");
        styleLabel.CustomMinimumSize = new Vector2(230, 0);
        styleRow.AddChild(styleLabel);

        var style = new OptionButton { CustomMinimumSize = new Vector2(170, 0) };
        style.AddItem("Flat");
        style.AddItem("Storybook");
        style.Selected = currentStyle.Equals("Storybook", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        styleRow.AddChild(style);
        styleRow.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        column.AddChild(styleRow);
        custom.Toggled += pressed => styleRow.Visible = pressed;

        var hint = TextLabel(
            "When Better Astrology is installed, it controls Shooty's art. Storybook uses the storybook owl for Shooty and the flat art for the other skill pets.");
        hint.AddThemeFontSizeOverride("font_size", 11);
        hint.AddThemeColorOverride("font_color", ViewerTheme.Current.Muted);
        hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        column.AddChild(hint);

        column.AddChild(new HSeparator());
        column.AddChild(TextLabel("Permanent pet buffs"));

        var toggles = new List<(string Key, CheckBox Box)>();
        foreach (var pair in settings.ToList())
        {
            if (pair.Key is "Custom Skilling Pets" or "Custom Skilling Pet Style") continue;
            if (pair.Value is JsonValue value && value.TryGetValue(out bool _))
                AddToggle(column, toggles, settings, pair.Key);
        }

        var save = new Button { Text = "Save", SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd };
        save.Pressed += () =>
        {
            try
            {
                settings["Custom Skilling Pets"] = JsonValue.Create(custom.ButtonPressed);
                settings["Custom Skilling Pet Style"] = JsonValue.Create(style.Selected == 1 ? "Storybook" : "Flat");
                foreach (var (key, box) in toggles)
                    settings[key] = JsonValue.Create(box.ButtonPressed);
                File.WriteAllText(path, settings.ToJsonString(WriteOptions));
                status("Saved. More Pets applies the changes live.");
            }
            catch (Exception e) { status("Could not save: " + e.Message); }
        };
        column.AddChild(save);
    }

    static void BuildGeneric(string path, VBoxContainer column, Action<string> log, Action<string> status)
    {
        JsonObject settings = LoadObject(path, log);

        foreach (var pair in settings.ToList())
        {
            string key = pair.Key;
            if (pair.Value is not JsonValue value)
            {
                column.AddChild(TextLabel($"{key}: lists/objects are not editable here."));
                continue;
            }

            if (value.TryGetValue<bool>(out bool b))
            {
                var check = new CheckBox { Text = key, ButtonPressed = b };
                check.Toggled += pressed => settings[key] = JsonValue.Create(pressed);
                column.AddChild(check);
            }
            else if (value.TryGetValue<string>(out string? text))
            {
                var row = new HBoxContainer();
                var label = TextLabel(key);
                label.CustomMinimumSize = new Vector2(220, 0);
                row.AddChild(label);
                var edit = new LineEdit { Text = text, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
                edit.TextChanged += changed => settings[key] = JsonValue.Create(changed);
                row.AddChild(edit);
                column.AddChild(row);
            }
            else if (value.TryGetValue<double>(out double number))
            {
                if (key.EndsWith("Multiplier", StringComparison.OrdinalIgnoreCase))
                {
                    AddMultiplierRow(column, key, settings, key,
                        picked => settings[key] = JsonValue.Create(picked));
                    continue;
                }

                var row = new HBoxContainer();
                var label = TextLabel(key);
                label.CustomMinimumSize = new Vector2(220, 0);
                row.AddChild(label);
                var edit = new LineEdit
                {
                    Text = number.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
                };
                edit.TextChanged += changed =>
                {
                    if (double.TryParse(changed, System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out double parsed))
                        settings[key] = JsonValue.Create(parsed);
                };
                row.AddChild(edit);
                column.AddChild(row);
            }
            else
            {
                column.AddChild(TextLabel($"{key}: {value.ToJsonString()}"));
            }
        }

        var save = new Button { Text = "Save", SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd };
        save.Pressed += () =>
        {
            try
            {
                File.WriteAllText(path, settings.ToJsonString(WriteOptions));
                status("Saved. Mods that read settings at startup need a restart.");
            }
            catch (Exception e) { status("Could not save: " + e.Message); }
        };
        column.AddChild(save);
    }

    static void BuildMelvorAuto(string folder, string path, VBoxContainer column, Action<string> log, Action<string> status)
    {
        // Melvor Auto carries its own copy of this page for the F3 window (no Mod Viewer).
        // When its assembly is loaded, render that page so Mod Viewer and F3 are the same UI.
        if (TryBuildMelvorAutoPage(column, folder, path, log, status)) return;

        JsonObject settings = LoadObject(path, log);

        var toggles = new List<(string Key, CheckBox Box)>();
        AddToggle(column, toggles, settings, "AutoBuryBones");
        AddToggle(column, toggles, settings, "AutoOpenItems");

        var farmerBody = new VBoxContainer();
        farmerBody.AddThemeConstantOverride("separation", 6);
        AddSectionHeader(column, "Auto Farmer", farmerBody,
            "Show or hide the Farming automation options.");
        foreach (string key in FarmerKeys)
            AddToggle(farmerBody, toggles, settings, key);

        var ranchBody = new VBoxContainer();
        ranchBody.AddThemeConstantOverride("separation", 6);
        AddSectionHeader(column, "Auto Ranching", ranchBody,
            "Show or hide the Ranching options.");
        foreach (string key in RanchKeys)
            AddToggle(ranchBody, toggles, settings, key);

        var combatBody = new VBoxContainer();
        combatBody.AddThemeConstantOverride("separation", 6);
        AddSectionHeader(column, "Auto Combat", combatBody,
            "Show or hide the automatic stance, weapon and gear options.");
        AddToggle(combatBody, toggles, settings, "AutoCombatWeaponUpgrade", true);
        AddToggle(combatBody, toggles, settings, "AutoCombatArmourUpgrade", true);
        AddToggle(combatBody, toggles, settings, "AutoCombatMelee", false);

        var sellBody = new VBoxContainer();
        sellBody.AddThemeConstantOverride("separation", 6);
        AddSectionHeader(column, "Auto Seller", sellBody,
            "Show or hide the automatic selling options.");
        AddToggle(sellBody, toggles, settings, "AutoSellJunk", true);
        var sellHint = TextLabel("Tick 'Auto-sell this item' in the bank to sell the current stack and future drops. Tick 'Keep 1 when auto-selling' to leave one behind.");
        sellHint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        sellHint.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        sellBody.AddChild(sellHint);

        column.AddChild(new HSeparator());
        column.AddChild(TextLabel("Do not bury"));

        var boneChecks = new List<(string Id, CheckBox Box)>();
        var openChecks = new List<(string Id, CheckBox Box)>();
        OptionButton? compostPicker = null;
        var compostIds = new List<string>();

        string availablePath = Path.Combine(folder, "available.json");
        if (!File.Exists(availablePath))
        {
            column.AddChild(TextLabel("Open a character once so Melvor Auto can write its bone/openable list."));
        }
        else
        {
            JsonObject available = LoadObject(availablePath, log);

            if (available["Compost"] is JsonArray composts && composts.Count > 0)
            {
                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 10);
                var label = TextLabel("Default compost");
                label.CustomMinimumSize = new Vector2(160, 0);
                row.AddChild(label);

                var picker = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
                string wanted = String(settings, "FarmingCompostItem");
                int selected = 0;
                for (int i = 0; i < composts.Count; i++)
                {
                    if (composts[i] is not JsonObject compost) continue;
                    string id = String(compost, "Id");
                    string name = String(compost, "Name");
                    compostIds.Add(id);
                    picker.AddItem(name.Length > 0 ? name : id);
                    if (string.Equals(id, wanted, StringComparison.OrdinalIgnoreCase))
                        selected = compostIds.Count - 1;
                    else if (wanted.Length == 0 &&
                             name.Contains("Fertiliser", StringComparison.OrdinalIgnoreCase))
                        selected = compostIds.Count - 1;
                }
                if (compostIds.Count > 0) picker.Selected = selected;
                row.AddChild(picker);
                farmerBody.AddChild(row);
                compostPicker = picker;
            }

            var itemLookup = new Dictionary<string, (string Name, string Icon)>(
                StringComparer.OrdinalIgnoreCase);
            if (available["Items"] is JsonArray itemArray)
            {
                foreach (JsonNode? node in itemArray)
                {
                    if (node is not JsonObject info) continue;
                    string infoId = String(info, "Id");
                    if (infoId == "") continue;
                    itemLookup[infoId] = (String(info, "Name"), String(info, "IconPath"));
                }
            }

            sellBody.AddChild(new HSeparator());
            sellBody.AddChild(TextLabel("Items on the auto-sell list"));
            var sellIds = StringSet(settings, "AutoSellItems")
                .OrderBy(id => id, StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (sellIds.Count == 0)
            {
                sellBody.AddChild(TextLabel("No items are on the auto-sell list."));
            }
            else
            {
                var sellList = new VBoxContainer
                {
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
                };
                sellList.AddThemeConstantOverride("separation", 2);
                sellBody.AddChild(sellList);

                foreach (string id in sellIds)
                {
                    string itemName = itemLookup.TryGetValue(id, out var info)
                        ? info.Name
                        : id;
                    string iconPath = itemLookup.TryGetValue(id, out var iconInfo)
                        ? iconInfo.Icon
                        : "";

                    var row = new HBoxContainer();
                    row.AddThemeConstantOverride("separation", 8);

                    var icon = new TextureRect
                    {
                        Texture = LoadIcon(iconPath),
                        CustomMinimumSize = new Vector2(24, 24),
                        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered
                    };
                    row.AddChild(icon);

                    var label = new Label
                    {
                        Text = itemName,
                        ClipText = true,
                        TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                        SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    row.AddChild(label);

                    var remove = new Button { Text = "Remove" };
                    remove.Pressed += () =>
                    {
                        try
                        {
                            RemoveString(settings, "AutoSellItems", id);
                            RemoveString(settings, "AutoSellKeepOneItems", id);
                            File.WriteAllText(path, settings.ToJsonString(WriteOptions));
                            row.QueueFree();
                            status($"Removed {itemName} from the auto-sell list.");
                        }
                        catch (Exception e)
                        {
                            status("Could not save: " + e.Message);
                        }
                    };
                    row.AddChild(remove);

                    sellList.AddChild(row);
                }
            }

            var excludedBones = StringSet(settings, "ExcludedBones");
            var excludedOpen = StringSet(settings, "ExcludedOpenables");

            if (available["Bones"] is JsonArray bones)
            {
                var grid = NewCardGrid();
                column.AddChild(grid);

                foreach (JsonNode? node in bones)
                {
                    if (node is not JsonObject bone) continue;
                    string id = String(bone, "Id");
                    string name = String(bone, "Name");
                    string icon = String(bone, "IconPath");
                    int points = Int(bone, "Points");
                    if (id == "" || points < 6) continue;

                    CheckBox check = AddItemCard(grid, name, icon, excludedBones.Contains(id),
                        $"Do not bury {name} ({points} points).");
                    boneChecks.Add((id, check));
                }
            }

            column.AddChild(new HSeparator());
            column.AddChild(TextLabel("Do not open"));
            if (available["Openables"] is JsonArray openables)
            {
                var grid = NewCardGrid();
                column.AddChild(grid);

                foreach (JsonNode? node in openables)
                {
                    if (node is not JsonObject openable) continue;
                    string id = String(openable, "Id");
                    string name = String(openable, "Name");
                    string icon = String(openable, "IconPath");
                    if (id == "") continue;

                    CheckBox check = AddItemCard(grid, name, icon, excludedOpen.Contains(id),
                        $"Do not open {name}.");
                    openChecks.Add((id, check));
                }
            }
        }

        void Commit(string message)
        {
            try
            {
                foreach (var (key, box) in toggles)
                    settings[key] = JsonValue.Create(box.ButtonPressed);

                settings["ExcludedBones"] = ArrayOf(boneChecks.Where(x => x.Box.ButtonPressed).Select(x => x.Id));
                settings["ExcludedOpenables"] = ArrayOf(openChecks.Where(x => x.Box.ButtonPressed).Select(x => x.Id));
                if (compostPicker != null && compostIds.Count > 0)
                {
                    int index = Math.Clamp(compostPicker.Selected, 0, compostIds.Count - 1);
                    settings["FarmingCompostItem"] = JsonValue.Create(compostIds[index]);
                }
                settings["BoneDefaultsApplied"] = JsonValue.Create(true);
                settings.Remove("AutoFarm");

                File.WriteAllText(path, settings.ToJsonString(WriteOptions));
                status(message);
                log("Melvor Auto: settings saved from Mod Viewer.");
            }
            catch (Exception e)
            {
                status("Could not save: " + e.Message);
                log("Melvor Auto: settings save failed: " + e.Message);
            }
        }

        // Toggles apply as soon as they are clicked, so this page never needs scrolling
        // to the bottom just to turn something on (Auto Combat's Melee toggle in particular).
        foreach (var (_, box) in toggles)
            box.Toggled += _ => Commit("Saved. Melvor Auto reloads settings within a second; farming flags apply when a character next opens.");
        foreach (var (_, box) in boneChecks)
            box.Toggled += _ => Commit("Saved. Bone exclusions apply live.");
        foreach (var (_, box) in openChecks)
            box.Toggled += _ => Commit("Saved. Openable exclusions apply live.");
        if (compostPicker != null)
            compostPicker.ItemSelected += _ => Commit("Saved. Default compost applies live.");

        var save = new Button { Text = "Save", SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd };
        save.Pressed += () =>
            Commit("Saved. Bone/open changes apply live; farming flags apply when a character next opens.");
        column.AddChild(save);
    }

    static bool TryBuildMelvorAutoPage(Control column, string folder, string path, Action<string> log, Action<string> status)
    {
        try
        {
            Type? page = null;
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                page = assembly.GetType("MelvorAuto.MelvorAutoSettings", false);
                if (page != null) break;
            }
            MethodInfo? build = page?.GetMethod("Build", BindingFlags.Public | BindingFlags.Static);
            if (build == null)
            {
                log("Melvor Auto shared settings page not found; using Mod Viewer's own Melvor Auto page.");
                return false;
            }
            build.Invoke(null, new object[] { column, folder, path, log, status });
            log("Melvor Auto shared settings page in use.");
            return true;
        }
        catch (Exception e)
        {
            log($"Melvor Auto settings page failed to load: {e.GetType().Name}: {e.Message}");
            return false;
        }
    }

    static void AddToggle(VBoxContainer parent, List<(string Key, CheckBox Box)> toggles,
        JsonObject settings, string key, bool fallback = true)
    {
        var check = new CheckBox
        {
            Text = Label(key),
            ButtonPressed = Bool(settings, key, fallback),
            TooltipText = Description(key)
        };
        toggles.Add((key, check));
        parent.AddChild(check);
    }

    static void AddSectionHeader(VBoxContainer column, string title, VBoxContainer body,
        string tooltip)
    {
        var header = new Button
        {
            Text = title,
            Flat = true,
            Alignment = HorizontalAlignment.Left,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            TooltipText = tooltip
        };
        header.AddThemeFontSizeOverride("font_size", 14);
        header.AddThemeColorOverride("font_color", ViewerTheme.Current.Accent);
        header.AddThemeColorOverride("font_hover_color", ViewerTheme.Current.Accent.Lightened(0.16f));
        header.Pressed += () =>
        {
            body.Visible = !body.Visible;
        };

        column.AddChild(header);
        column.AddChild(body);
    }

    static bool Bool(JsonObject obj, string key, bool fallback) =>
        obj[key] is JsonValue value && value.TryGetValue(out bool b) ? b : fallback;

    static string Label(string key) => key switch
    {
        "AutoBuryBones" => "Auto Burial",
        "AutoOpenItems" => "Auto Opener",
        "NoWineCost" => "No wine cost",
        "Automations" => "Automations",
        "AutoMill" => "Grain mill stocking",
        "AutoRanchMaintenance" => "Repair all enclosures",
        "AutoRanchPets" => "Pet all animals",
        "BankOrganizerEnabled" => "Enable Auto Sorter",
        "BankAutoRoute" => "Auto sort new items",
        "BankSplitGearByStyle" => "Split combat gear by style",
        "BankSortOwnTabs" => "Sort items in my own tabs",
        "BankMoveLockedItems" => "Move locked stacks",
        "BankKeepOpenablesInInbox" => "Keep openables in Inbox",
        "AutoSellJunk" => "Auto-sell junk",
        "AutoCombatWeaponUpgrade" => "Upgrade weapons",
        "AutoCombatArmourUpgrade" => "Upgrade armour",
        "AutoCombatMelee" => "Melee",
        "AutoCombatRanged" => "Ranged",
        "AutoCombatMagic" => "Magic",
        _ => key
    };

    static string Description(string key) => key switch
    {
        "AutoBuryBones" => "Bury every bone that reaches the bank, except the exclusions below.",
        "AutoOpenItems" => "Open chests and other openables as soon as they arrive.",
        "NoWineCost" => "Remove the wine cost from Farming automation.",
        "Automations" => "Turn on auto-plant, auto-harvest, auto-water and auto-compost for every purchased plot.",
        "AutoMill" => "Stock the grain mill from the bank and start it if stopped.",
        "AutoRanchMaintenance" => "Repair all enclosures after each hourly maintenance tick.",
        "AutoRanchPets" => "Pet animals as soon as they want attention.",
        "BankOrganizerEnabled" => "Build category tabs and sort the bank. Off by default.",
        "BankAutoRoute" => "Sort new items into their category tab automatically.",
        "BankSplitGearByStyle" => "Create separate Melee, Ranged and Magic Gear tabs.",
        "BankSortOwnTabs" => "Move items that belong in a managed tab out of your own tabs.",
        "BankMoveLockedItems" => "Let the organizer move stacks you have locked. Off keeps them in place.",
        "BankKeepOpenablesInInbox" => "Leave chests and nests in Inbox so Auto Opener can process them.",
        "AutoSellJunk" => "Sell junk items as they arrive.",
        "AutoCombatWeaponUpgrade" => "Equip better weapons from the bank.",
        "AutoCombatArmourUpgrade" => "Equip higher-tier armour from the bank.",
        "AutoCombatMelee" => "Allow melee weapons and stances.",
        "AutoCombatRanged" => "Allow ranged weapons and stances.",
        "AutoCombatMagic" => "Allow magic weapons and stances.",
        _ => ""
    };

    static Label TextLabel(string text)
    {
        var label = new Label { Text = text };
        label.AddThemeColorOverride("font_color", ViewerTheme.Current.Text);
        return label;
    }

    static GridContainer NewCardGrid()
    {
        var grid = new GridContainer { Columns = 5, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 6);
        grid.AddThemeConstantOverride("v_separation", 6);
        return grid;
    }

    static CheckBox AddItemCard(GridContainer grid, string name, string iconPath, bool excluded,
        string tooltip)
    {
        var card = new PanelContainer
        {
            CustomMinimumSize = new Vector2(120, 100),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            TooltipText = name
        };
        card.AddThemeStyleboxOverride("panel", CardStyle());

        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 2);
        card.AddChild(content);

        var icon = new TextureRect
        {
            Texture = LoadIcon(iconPath),
            CustomMinimumSize = new Vector2(48, 48),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter
        };
        content.AddChild(icon);

        var label = new Label
        {
            Text = name,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            HorizontalAlignment = HorizontalAlignment.Center,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        label.AddThemeFontSizeOverride("font_size", 10);
        label.AddThemeColorOverride("font_color", ViewerTheme.Current.Text);
        content.AddChild(label);

        var check = new CheckBox
        {
            ButtonPressed = excluded,
            TooltipText = tooltip,
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter
        };
        content.AddChild(check);

        grid.AddChild(card);
        return check;
    }

    static StyleBoxFlat CardStyle()
    {
        ViewerPalette palette = ViewerTheme.Current;
        float luminance = 0.2126f * palette.Panel.R
                          + 0.7152f * palette.Panel.G
                          + 0.0722f * palette.Panel.B;
        Color background = luminance < 0.5f
            ? palette.Panel.Lightened(0.07f)
            : palette.Panel.Darkened(0.05f);
        Color border = palette.Muted;
        border.A = 0.35f;

        var style = new StyleBoxFlat { BgColor = background, BorderColor = border };
        style.SetBorderWidthAll(1);
        style.SetCornerRadiusAll(6);
        style.SetContentMarginAll(5);
        return style;
    }

    static Texture2D? LoadIcon(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;

        try { return ResourceLoader.Load<Texture2D>(path); }
        catch { return null; }
    }

    static string String(JsonObject obj, string key) =>
        obj[key] is JsonValue value && value.TryGetValue(out string? text) ? text : "";

    static int Int(JsonObject obj, string key) =>
        obj[key] is JsonValue value && value.TryGetValue(out int number) ? number : 0;

    static HashSet<string> StringSet(JsonObject obj, string key)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (obj[key] is JsonArray array)
            foreach (JsonNode? node in array)
                if (node is JsonValue value && value.TryGetValue(out string? text) && !string.IsNullOrEmpty(text))
                    set.Add(text);
        return set;
    }

    static JsonArray ArrayOf(IEnumerable<string> ids)
    {
        var array = new JsonArray();
        foreach (string id in ids) array.Add(JsonValue.Create(id));
        return array;
    }

    static void RemoveString(JsonObject obj, string key, string id)
    {
        if (obj[key] is not JsonArray array) return;
        for (int i = array.Count - 1; i >= 0; i--)
        {
            if (array[i] is JsonValue value &&
                value.TryGetValue(out string? text) &&
                string.Equals(text, id, StringComparison.OrdinalIgnoreCase))
                array.RemoveAt(i);
        }
    }
}



