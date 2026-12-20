using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Saves;
using MelvorModLoader;

namespace OsaatGuard;

/// <summary>
/// Detects whether the currently loaded character is an OSAAT ("One Skill at a Time")
/// save, so passive, worker and other multitasking mods can stay completely off during
/// an OSAAT run. Works whether OSAAT has attached yet or not: existing OSAAT runs have
/// an OSAAT/state/&lt;save-id&gt;.json file, and a brand-new run is recognised from the
/// gamemode id used to create it.
/// </summary>
public static class OsaatBridge
{
    public const int OsaatModeId = 1001;

    static string? s_stateDir;
    static Game? s_cachedGame;
    static bool s_cachedValue;
    static long s_cachedAtMs = long.MinValue;

    public static void Init(ModContext ctx)
    {
        try
        {
            string dir = ctx.Directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string? mods = Directory.GetParent(dir)?.FullName;
            if (!string.IsNullOrEmpty(mods))
                s_stateDir = Path.Combine(mods, "OSAAT", "state");
        }
        catch
        {
            s_stateDir = null;
        }
    }

    public static bool IsOsaatCharacter(Game? game = null)
    {
        game ??= GameAccess.CurrentGame;
        if (game == null || !game.IsSaveLoaded) return false;

        long now = Environment.TickCount64;
        if (ReferenceEquals(game, s_cachedGame) && now - s_cachedAtMs < 500)
            return s_cachedValue;

        bool result = Detect(game);
        s_cachedGame = game;
        s_cachedValue = result;
        s_cachedAtMs = now;
        return result;
    }

    static bool Detect(Game game)
    {
        try
        {
            // A newly created character has no state file until OSAAT writes it on its
            // first frames. Check the gamemode it was created with so passive/worker
            // mods stay off even during the initial load and offline calculation.
            if (game.LoadedSaveTimestamp == default &&
                SaveManager.NewConfig?.GamemodeId == OsaatModeId)
                return true;

            if (string.IsNullOrEmpty(s_stateDir) || !Directory.Exists(s_stateDir))
                return false;

            string path = Path.Combine(s_stateDir, SaveKey(game) + ".json");
            if (!File.Exists(path)) return false;

            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return false;
            foreach (JsonProperty prop in doc.RootElement.EnumerateObject())
            {
                if (!string.Equals(prop.Name, "Mode", StringComparison.OrdinalIgnoreCase)) continue;
                return prop.Value.ValueKind == JsonValueKind.String &&
                       string.Equals(prop.Value.GetString(), "OSAAT", StringComparison.OrdinalIgnoreCase);
            }
            return false;
        }
        catch
        {
            return false;
        }
    }

    static string SaveKey(Game game)
    {
        Guid id = ActiveSaveGuid();
        if (id != Guid.Empty) return id.ToString("N");

        string name = string.IsNullOrWhiteSpace(game.CharacterName) ? "default" : game.CharacterName;
        char[] invalid = Path.GetInvalidFileNameChars();
        return "char-" + new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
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
}
