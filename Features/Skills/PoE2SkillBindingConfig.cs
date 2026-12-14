namespace ClickIt.Features.Skills;

// The game stores separate action bindings for WASD and mouse movement. Never assume a default key.
internal sealed class PoE2SkillBindingConfig(GameController gameController)
{
    private readonly string _path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        "My Games", "Path of Exile 2", "poe2_production_Config.ini");
    private string[]? _lines;
    private long _lastCheckMs;
    private DateTime _lastWriteUtc;
    private readonly Dictionary<(string Section, int Slot), (bool Valid, Keys Key)> _bindings = [];

    internal (bool Success, Keys Key, string Detail) Resolve(object entry, int index)
    {
        try
        {
            if (!DynamicAccess.TryGetDynamicValue(entry, static e => e.Skill, out object? skill)
                || !DynamicAccess.TryReadInt(skill, static s => s.SkillSlotIndex, out int slot) || slot != index)
                return (false, Keys.None, "skill slot is unavailable or does not match the skill bar");

            if (!DynamicAccess.TryGetDynamicValue(gameController.Game, static g => g.InputType, out object? inputType))
                return (false, Keys.None, "input mode is unavailable");
            string? section = inputType?.ToString() switch
            {
                "Wasd" => "WASD_ACTION_KEYS",
                "MouseAndKeyboard" => "ACTION_KEYS",
                _ => null
            };
            if (section == null)
                return (false, Keys.None, "input mode is not a supported keyboard mode");

            long now = Environment.TickCount64;
            if (_lines == null && _lastCheckMs != 0 && now - _lastCheckMs < 1000)
                return (false, Keys.None, "game action bindings file is unavailable");
            if (_lines == null || now - _lastCheckMs >= 1000)
            {
                _lastCheckMs = now;
                FileInfo file = new(_path);
                if (!file.Exists || file.Length > 1024 * 1024)
                {
                    _lines = null;
                    _bindings.Clear();
                    return (false, Keys.None, "game action bindings file is unavailable");
                }
                if (_lines == null || file.LastWriteTimeUtc != _lastWriteUtc)
                {
                    _lines = File.ReadAllLines(_path);
                    _lastWriteUtc = file.LastWriteTimeUtc;
                    _bindings.Clear();
                }
            }

            if (!_bindings.TryGetValue((section, slot), out var binding))
            {
                bool valid = TryResolveBinding(_lines, section, slot, out Keys parsed);
                binding = (valid, parsed);
                _bindings[(section, slot)] = binding;
            }
            if (!binding.Valid)
                return (false, Keys.None, $"{section} slot {slot + 1} has no supported keyboard binding");
            return (true, binding.Key, $"{section} slot {slot + 1} key {binding.Key}");
        }
        catch
        {
            _lines = null;
            _bindings.Clear();
            return (false, Keys.None, "game action bindings could not be read");
        }
    }

    internal static bool TryResolveBinding(IEnumerable<string> lines, string section, int slot, out Keys key)
    {
        key = Keys.None;
        if (slot < 0 || slot >= 13)
            return false;
        bool inSection = false;
        bool found = false;
        string name = $"use_bound_skill{slot + 1}";
        foreach (string raw in lines)
        {
            string line = raw.Trim();
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                inSection = line[1..^1].Equals(section, StringComparison.OrdinalIgnoreCase);
                continue;
            }
            if (!inSection)
                continue;
            int separator = line.IndexOf('=');
            if (separator < 0 || !line[..separator].Trim().Equals(name, StringComparison.OrdinalIgnoreCase))
                continue;
            string[] parts = line[(separator + 1)..].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (found || parts.Length is < 1 or > 2
                || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int value)
                || value < 8 || value > 255 || !Enum.IsDefined(typeof(Keys), value))
                return false;
            key = (Keys)value;
            if (key is Keys.ShiftKey or Keys.ControlKey or Keys.Menu or Keys.LWin or Keys.RWin)
                return false;
            if (parts.Length == 2)
            {
                // The host's action-key encoding uses 2 for Ctrl; reject unknown modifiers.
                if (parts[1] != "2")
                    return false;
                key |= Keys.Control;
            }
            found = true;
        }
        return found;
    }
}
