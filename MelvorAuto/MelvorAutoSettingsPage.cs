using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using Godot;
using ThreeAm.Ui;

namespace MelvorAuto;

/// <summary>
/// Public entry point so Mod Viewer can render the same page from this assembly.
/// Only BCL and Godot types cross the assembly boundary; Mod Viewer calls it by reflection.
/// </summary>
public static class MelvorAutoSettings
{
    public static void Build(Control column, string folder, string path, Action<string> log, Action<string> status)
    {
        if (column is not VBoxContainer box) return;
        string modsFolder = Directory.GetParent(folder)?.FullName ?? "";
        UiPalette palette = UiTheme.Load(modsFolder);
        MelvorAutoSettingsPage.Build(box, folder, path, palette, log, status);
    }
}

/// <summary>
/// The Melvor Auto settings page. The standalone F3 window and Mod Viewer's Melvor Auto page
/// both render it, so users without Mod Viewer get the same options.
/// </summary>
internal static class MelvorAutoSettingsPage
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

    // Special defenders only; regular tier defenders are handled by "Best in slot".
    static readonly (string Id, string Name)[] DefenderChoices =
    {
        ("MelvorBase:MantisDefender", "Mantis Defender"),
        ("MelvorBase:ShockingNovaDefender", "Shocking Nova Defender"),
        ("MelvorBase:DrownedDefender", "Drowned Defender")
    };

    static readonly string[] RanchKeys =
    {
        "AutoRanchMaintenance", "AutoRanchPets"
    };

    internal static void Build(VBoxContainer column, string folder, string path, UiPalette palette,
        Action<string> log, Action<string> status)
    {
        JsonObject settings = LoadObject(path, log);

        var toggles = new List<(string Key, CheckBox Box)>();
        AddToggle(column, toggles, settings, "AutoBuryBones");
        AddToggle(column, toggles, settings, "AutoOpenItems");
        AddToggle(column, toggles, settings, "AutoAurora", false);

        var farmerBody = new VBoxContainer();
        farmerBody.AddThemeConstantOverride("separation", 6);
        AddSectionHeader(column, "Auto Farmer", farmerBody,
            "Show or hide the Farming automation options.", palette);
        foreach (string key in FarmerKeys)
            AddToggle(farmerBody, toggles, settings, key);

        var ranchBody = new VBoxContainer();
        ranchBody.AddThemeConstantOverride("separation", 6);
        AddSectionHeader(column, "Auto Ranching", ranchBody,
            "Show or hide the Ranching options.", palette);
        foreach (string key in RanchKeys)
            AddToggle(ranchBody, toggles, settings, key);

        var combatBody = new VBoxContainer();
        combatBody.AddThemeConstantOverride("separation", 6);
        AddSectionHeader(column, "Auto Combat", combatBody,
            "Show or hide the automatic stance, weapon and gear options.", palette);
        AddToggle(combatBody, toggles, settings, "AutoCombatWeaponUpgrade", true);
        AddToggle(combatBody, toggles, settings, "AutoCombatArmourUpgrade", true);
        AddToggle(combatBody, toggles, settings, "AutoCombatMelee", false);

        var defenderIds = new List<string> { "BestInSlot" };
        var defenderNames = new List<string> { "Best in slot" };
        foreach (var (id, name) in DefenderChoices)
        {
            defenderIds.Add(id);
            defenderNames.Add(name);
        }
        var defenderRow = new HBoxContainer();
        defenderRow.AddThemeConstantOverride("separation", 10);
        var defenderLabel = TextLabel("Defender", palette);
        defenderLabel.CustomMinimumSize = new Vector2(160, 0);
        defenderRow.AddChild(defenderLabel);
        var defenderPicker = new OptionButton
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            TooltipText = "Which defender Auto Combat equips: Best in slot picks the best defender for your Defence level (same tier as your armour), or choose a special defender to override it."
        };
        foreach (string name in defenderNames) defenderPicker.AddItem(name);
        string wantedDefender = String(settings, "AutoCombatDefender");
        int defenderSelected = defenderIds.FindIndex(id =>
            string.Equals(id, wantedDefender, StringComparison.OrdinalIgnoreCase));
        if (defenderSelected < 0) defenderSelected = 0;
        defenderPicker.Selected = defenderSelected;
        defenderRow.AddChild(defenderPicker);
        combatBody.AddChild(defenderRow);

        var sellBody = new VBoxContainer();
        sellBody.AddThemeConstantOverride("separation", 6);
        AddSectionHeader(column, "Auto Seller", sellBody,
            "Show or hide the automatic selling options.", palette);
        AddToggle(sellBody, toggles, settings, "AutoSellJunk", true);
        var sellHint = TextLabel("Tick 'Auto-sell this item' in the bank to sell the current stack and future drops. Tick 'Keep 1 when auto-selling' to leave one behind.", palette);
        sellHint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        sellHint.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        sellBody.AddChild(sellHint);

        column.AddChild(new HSeparator());
        column.AddChild(TextLabel("Do not bury", palette));

        var boneChecks = new List<(string Id, CheckBox Box)>();
        var openChecks = new List<(string Id, CheckBox Box)>();
        OptionButton? compostPicker = null;
        var compostIds = new List<string>();

        string availablePath = Path.Combine(folder, "available.json");
        if (!File.Exists(availablePath))
        {
            column.AddChild(TextLabel("Open a character once so Melvor Auto can write its bone/openable list.", palette));
        }
        else
        {
            JsonObject available = LoadObject(availablePath, log);

            if (available["Compost"] is JsonArray composts && composts.Count > 0)
            {
                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 10);
                var label = TextLabel("Default compost", palette);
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
            string activeCharacter = String(settings, "AutoSellActiveCharacter");
            JsonObject? sellProfile = AutoSellProfileObject(settings, activeCharacter);
            string listTitle = sellProfile != null && activeCharacter.Length > 0
                ? $"Items on the auto-sell list for {activeCharacter}"
                : "Items on the auto-sell list";
            sellBody.AddChild(TextLabel(listTitle, palette));
            var sellIds = StringSet(sellProfile ?? settings, sellProfile != null ? "Items" : "AutoSellItems")
                .OrderBy(id => id, StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (sellIds.Count == 0)
            {
                sellBody.AddChild(TextLabel("No items are on the auto-sell list.", palette));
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
                            if (sellProfile != null)
                            {
                                RemoveString(sellProfile, "Items", id);
                                RemoveString(sellProfile, "KeepOneItems", id);
                            }
                            else
                            {
                                RemoveString(settings, "AutoSellItems", id);
                                RemoveString(settings, "AutoSellKeepOneItems", id);
                            }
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
                        $"Do not bury {name} ({points} points).", palette);
                    boneChecks.Add((id, check));
                }
            }

            column.AddChild(new HSeparator());
            column.AddChild(TextLabel("Do not open", palette));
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
                        $"Do not open {name}.", palette);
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
                if (defenderIds.Count > 0)
                {
                    int index = Math.Clamp(defenderPicker.Selected, 0, defenderIds.Count - 1);
                    settings["AutoCombatDefender"] = JsonValue.Create(defenderIds[index]);
                }
                settings["BoneDefaultsApplied"] = JsonValue.Create(true);
                settings.Remove("AutoFarm");

                File.WriteAllText(path, settings.ToJsonString(WriteOptions));
                status(message);
                log("Melvor Auto: settings saved from the settings page.");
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
        defenderPicker.ItemSelected += _ => Commit("Saved. Defender choice applies live.");

        var save = new Button { Text = "Save", SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd };
        save.Pressed += () =>
            Commit("Saved. Bone/open changes apply live; farming flags apply when a character next opens.");
        column.AddChild(save);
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
        string tooltip, UiPalette palette)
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
        header.AddThemeColorOverride("font_color", palette.Accent);
        header.AddThemeColorOverride("font_hover_color", palette.Accent.Lightened(0.16f));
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
        "AutoAurora" => "Auto Aurora",
        "NoWineCost" => "No wine cost",
        "Automations" => "Automations",
        "AutoMill" => "Grain mill stocking",
        "AutoRanchMaintenance" => "Repair all enclosures",
        "AutoRanchPets" => "Pet all animals",
        "AutoSellJunk" => "Auto-sell junk",
        "AutoCombatWeaponUpgrade" => "Upgrade weapons",
        "AutoCombatArmourUpgrade" => "Upgrade armour",
        "AutoCombatMelee" => "Melee",
        _ => key
    };

    static string Description(string key) => key switch
    {
        "AutoBuryBones" => "Bury every bone that reaches the bank, except the exclusions below.",
        "AutoOpenItems" => "Open chests and other openables as soon as they arrive.",
        "AutoAurora" => "Automatically activate Aurora rare events when they appear.",
        "NoWineCost" => "Remove the wine cost from Farming automation.",
        "Automations" => "Turn on auto-plant, auto-harvest, auto-water and auto-compost for every purchased plot.",
        "AutoMill" => "Stock the grain mill from the bank and start it if stopped.",
        "AutoRanchMaintenance" => "Repair all enclosures after each hourly maintenance tick.",
        "AutoRanchPets" => "Pet animals as soon as they want attention.",
        "AutoSellJunk" => "Sell junk items as they arrive.",
        "AutoCombatWeaponUpgrade" => "Equip better weapons from the bank.",
        "AutoCombatArmourUpgrade" => "Equip higher-tier armour from the bank.",
        "AutoCombatMelee" => "Allow melee weapons and stances.",
        _ => ""
    };

    static Label TextLabel(string text, UiPalette palette)
    {
        var label = new Label { Text = text };
        label.AddThemeColorOverride("font_color", palette.Text);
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
        string tooltip, UiPalette palette)
    {
        var card = new PanelContainer
        {
            CustomMinimumSize = new Vector2(120, 100),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            TooltipText = name
        };
        card.AddThemeStyleboxOverride("panel", CardStyle(palette));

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
        label.AddThemeColorOverride("font_color", palette.Text);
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

    static StyleBoxFlat CardStyle(UiPalette palette)
    {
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

    static JsonObject? AutoSellProfileObject(JsonObject settings, string character)
    {
        if (string.IsNullOrWhiteSpace(character)) return null;
        if (settings["AutoSellProfiles"] is not JsonObject profiles) return null;
        foreach (var pair in profiles)
        {
            if (string.Equals(pair.Key, character, StringComparison.OrdinalIgnoreCase) &&
                pair.Value is JsonObject profile)
                return profile;
        }
        return null;
    }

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
