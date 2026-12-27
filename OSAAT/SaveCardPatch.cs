using System.Reflection;
using GamesByMalcs.Melvor2.MainMenu;
using GamesByMalcs.Melvor2.Saves;
using Godot;

namespace OSAAT;

/// <summary>
/// The vanilla main menu save card always shows its scene-default "Standard Mode"
/// label and Combat icon. For saves owned by OSAAT (tracked by the per-save state
/// file), swap both for an OSAAT label and the OSAAT emblem.
/// </summary>
internal sealed class SaveCardPatch
{
    const string ModeLabel = "OSAAT Mode";
    const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    readonly string _stateDir;
    readonly Action<string> _log;
    readonly Texture2D? _icon;
    readonly Dictionary<Guid, bool> _isOsaat = new();
    readonly Dictionary<ulong, (string Text, Node.AutoTranslateModeEnum Translate)> _patched = new();
    bool _missingIconLogged;
    bool _failedLogged;
    bool _patchedLogged;

    public SaveCardPatch(string modDirectory, Action<string> log)
    {
        _stateDir = Path.Combine(modDirectory, "state");
        _log = log;
        _icon = LoadTexture(Path.Combine(modDirectory, "art", "save-icon.png"));
    }

    public void Apply(Node root)
    {
        if (root is SaveInfoView view)
        {
            Patch(view);
            return;
        }
        foreach (Node child in root.GetChildren())
            Apply(child);
    }

    void Patch(SaveInfoView view)
    {
        if (!GodotObject.IsInstanceValid(view) || !view.IsInsideTree()) return;

        SaveHeader? header = ReadHeader(view);
        ulong id = view.GetInstanceId();
        if (header == null || header.IsCorrupt || !IsOsaatSave(header.UUID))
        {
            RestoreLabel(view, id);
            return;
        }

        Label? name = view.GetNodeOrNull<Label>("Center/InfoContainer/GamemodeName");
        if (name != null)
        {
            if (!_patched.ContainsKey(id))
            {
                _patched[id] = (name.Text, name.AutoTranslateMode);
                if (!_patchedLogged)
                {
                    _patchedLogged = true;
                    _log("Main menu save card badge switched to OSAAT for OSAAT saves.");
                }
            }
            if (name.AutoTranslateMode != Node.AutoTranslateModeEnum.Disabled)
                name.AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled;
            if (name.Text != ModeLabel)
                name.Text = ModeLabel;
        }

        TextureRect? icon = view.GetNodeOrNull<TextureRect>("GamemodeIcon");
        if (icon != null && _icon != null && icon.Texture != _icon)
            icon.Texture = _icon;

        if (_icon == null && !_missingIconLogged)
        {
            _missingIconLogged = true;
            _log("Save card patch: art/save-icon.png could not be loaded; showing the OSAAT label only.");
        }
    }

    void RestoreLabel(SaveInfoView view, ulong id)
    {
        if (!_patched.TryGetValue(id, out var original)) return;
        _patched.Remove(id);
        Label? name = view.GetNodeOrNull<Label>("Center/InfoContainer/GamemodeName");
        if (name == null) return;
        // The game restores the standard/corrupted icon itself whenever it calls SetHeader.
        name.AutoTranslateMode = original.Translate;
        name.Text = original.Text;
    }

    bool IsOsaatSave(Guid uuid)
    {
        if (uuid == Guid.Empty) return false;
        if (_isOsaat.TryGetValue(uuid, out bool cached)) return cached;

        bool result = false;
        try
        {
            string path = Path.Combine(_stateDir, uuid.ToString("N") + ".json");
            if (File.Exists(path))
            {
                OsaatState? state = OsaatState.Load(path, _ => { });
                result = state != null && state.IsOsaat;
            }
        }
        catch (Exception e)
        {
            if (!_failedLogged)
            {
                _failedLogged = true;
                _log("Save card patch could not read OSAAT state: " + e.Message);
            }
        }
        _isOsaat[uuid] = result;
        return result;
    }

    static SaveHeader? ReadHeader(SaveInfoView view)
    {
        try
        {
            PropertyInfo? property = typeof(SaveInfoView).GetProperty("Header", AnyInstance);
            if (property != null) return property.GetValue(view) as SaveHeader;
            FieldInfo? field = typeof(SaveInfoView).GetField("<Header>k__BackingField", AnyInstance);
            return field?.GetValue(view) as SaveHeader;
        }
        catch
        {
            return null;
        }
    }

    static Texture2D? LoadTexture(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            Image? image = Image.LoadFromFile(path);
            return image == null ? null : ImageTexture.CreateFromImage(image);
        }
        catch
        {
            return null;
        }
    }
}
