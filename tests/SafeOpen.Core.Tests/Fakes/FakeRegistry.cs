using SafeOpen.Core.Abstractions;

namespace SafeOpen.Core.Tests.Fakes;

/// <summary>
/// In-memory HKCU stand-in for context-menu installer tests.
/// </summary>
internal sealed class FakeRegistry : IRegistry
{
    private readonly Dictionary<string, Dictionary<string, string>> _keys =
        new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Snapshot =>
        _keys.ToDictionary(
            static kv => kv.Key,
            static kv => (IReadOnlyDictionary<string, string>)kv.Value,
            StringComparer.OrdinalIgnoreCase);

    public void SetStringValue(string relativeKeyPath, string? valueName, string value)
    {
        var name = valueName ?? string.Empty;
        if (!_keys.TryGetValue(relativeKeyPath, out var values))
        {
            values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            _keys[relativeKeyPath] = values;
        }

        values[name] = value;
    }

    public void DeleteKeyTree(string relativeKeyPath)
    {
        var prefix = relativeKeyPath.TrimEnd('\\') + "\\";
        var toRemove = _keys.Keys
            .Where(k =>
                string.Equals(k, relativeKeyPath, StringComparison.OrdinalIgnoreCase)
                || k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .ToList();

        foreach (var key in toRemove)
        {
            _keys.Remove(key);
        }
    }

    public bool KeyExists(string relativeKeyPath) =>
        _keys.ContainsKey(relativeKeyPath);

    public string? GetStringValue(string relativeKeyPath, string? valueName)
    {
        if (!_keys.TryGetValue(relativeKeyPath, out var values))
        {
            return null;
        }

        return values.TryGetValue(valueName ?? string.Empty, out var value) ? value : null;
    }

    public void DeleteValue(string relativeKeyPath, string valueName)
    {
        if (!_keys.TryGetValue(relativeKeyPath, out var values))
        {
            return;
        }

        values.Remove(valueName);
    }
}
