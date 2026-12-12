using System.Text.Json;
using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Extensions;
using SafeOpen.Core.Models;
using SafeOpen.Core.Paths;

namespace SafeOpen.Core.Rules;

/// <summary>
/// Loads and saves %AppData%\SafeOpen\rules.json, writing defaults on first run.
/// Invalid JSON falls back to defaults without throwing.
/// </summary>
public sealed class JsonRulesStore : IRulesStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private readonly string _rulesPath;
    private readonly Func<SafeOpenRules> _defaultsFactory;

    public JsonRulesStore(string? dataDirectory = null, Func<SafeOpenRules>? defaultsFactory = null)
    {
        var root = string.IsNullOrWhiteSpace(dataDirectory)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                SafeOpenPaths.AppFolderName)
            : dataDirectory;

        _rulesPath = Path.Combine(root, SafeOpenPaths.RulesFileName);
        _defaultsFactory = defaultsFactory ?? (() => DefaultRulesFactory.Create());
    }

    public string RulesPath => _rulesPath;

    public Task<RulesLoadResult> LoadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var directory = Path.GetDirectoryName(_rulesPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        if (!File.Exists(_rulesPath))
        {
            var defaults = _defaultsFactory();
            WriteRules(_rulesPath, defaults);
            return Task.FromResult(new RulesLoadResult
            {
                Rules = defaults,
                UsedDefaults = true,
                WroteDefaults = true,
                Error = null
            });
        }

        try
        {
            var json = File.ReadAllText(_rulesPath);
            var parsed = TryParseAndValidate(json, out var error);
            if (parsed is null)
            {
                return Task.FromResult(CreateFallbackResult(error ?? "Invalid rules.json."));
            }

            return Task.FromResult(new RulesLoadResult
            {
                Rules = parsed,
                UsedDefaults = false,
                WroteDefaults = false,
                Error = null
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return Task.FromResult(CreateFallbackResult($"Failed to read rules.json: {ex.Message}"));
        }
        catch (Exception ex)
        {
            // Never crash the app on a bad rules file (e.g. unexpected null shapes).
            return Task.FromResult(CreateFallbackResult($"Failed to read rules.json: {ex.Message}"));
        }
    }

    private RulesLoadResult CreateFallbackResult(string error)
    {
        return new RulesLoadResult
        {
            Rules = _defaultsFactory(),
            UsedDefaults = true,
            WroteDefaults = false,
            Error = error
        };
    }

    public Task SaveAsync(SafeOpenRules rules, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rules);
        cancellationToken.ThrowIfCancellationRequested();

        var directory = Path.GetDirectoryName(_rulesPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        WriteRules(_rulesPath, rules);
        return Task.CompletedTask;
    }

    internal static SafeOpenRules? TryParseAndValidate(string json, out string? error)
    {
        error = null;

        if (string.IsNullOrWhiteSpace(json))
        {
            error = "rules.json is empty.";
            return null;
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(
                json,
                new JsonDocumentOptions
                {
                    CommentHandling = JsonCommentHandling.Skip,
                    AllowTrailingCommas = true
                });
        }
        catch (JsonException ex)
        {
            error = $"Invalid JSON in rules.json: {ex.Message}";
            return null;
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                error = "rules.json root must be a JSON object.";
                return null;
            }

            if (document.RootElement.TryGetProperty("extensions", out var extensionsElement))
            {
                if (extensionsElement.ValueKind is not (JsonValueKind.Array or JsonValueKind.Null))
                {
                    error = "rules.json \"extensions\" must be an array.";
                    return null;
                }

                if (extensionsElement.ValueKind == JsonValueKind.Array)
                {
                    var index = 0;
                    foreach (var item in extensionsElement.EnumerateArray())
                    {
                        if (item.ValueKind != JsonValueKind.Object)
                        {
                            error = $"rules.json extensions[{index}] must be an object.";
                            return null;
                        }

                        if (!item.TryGetProperty("extension", out var ext)
                            || ext.ValueKind != JsonValueKind.String
                            || string.IsNullOrWhiteSpace(ext.GetString()))
                        {
                            error = $"rules.json extensions[{index}] requires a non-empty \"extension\" string.";
                            return null;
                        }

                        if (item.TryGetProperty("applicationPath", out var app)
                            && app.ValueKind is not (JsonValueKind.String or JsonValueKind.Null))
                        {
                            error = $"rules.json extensions[{index}].applicationPath must be a string or null.";
                            return null;
                        }

                        if (item.TryGetProperty("targetFolder", out var folder)
                            && folder.ValueKind is not (JsonValueKind.String or JsonValueKind.Null))
                        {
                            error = $"rules.json extensions[{index}].targetFolder must be a string or null.";
                            return null;
                        }

                        index++;
                    }
                }
            }

            if (document.RootElement.TryGetProperty("autoSort", out var autoSortElement)
                && autoSortElement.ValueKind is not (JsonValueKind.True or JsonValueKind.False or JsonValueKind.Null))
            {
                error = "rules.json \"autoSort\" must be a boolean.";
                return null;
            }
        }

        try
        {
            var rules = JsonSerializer.Deserialize<SafeOpenRules>(json, SerializerOptions);
            if (rules is null)
            {
                error = "rules.json deserialized to null.";
                return null;
            }

            var normalized = Normalize(rules);
            return normalized;
        }
        catch (JsonException ex)
        {
            error = $"Invalid rules.json shape: {ex.Message}";
            return null;
        }
    }

    private static SafeOpenRules Normalize(SafeOpenRules rules)
    {
        // System.Text.Json can leave Extensions null when the JSON property is null.
        var source = rules.Extensions ?? Array.Empty<ExtensionRule>();
        var extensions = source
            .Select(r => new ExtensionRule
            {
                Extension = ExtensionNormalizer.Normalize(r.Extension),
                ApplicationPath = NormalizeOpener(r.ApplicationPath),
                TargetFolder = string.IsNullOrWhiteSpace(r.TargetFolder) ? null : r.TargetFolder.Trim()
            })
            .Where(r => !string.IsNullOrEmpty(r.Extension))
            .ToList();

        // Missing autoSort in older rules.json → default true (JsonSerializer already does this
        // for bool, but keep the intent explicit when callers construct rules manually).
        return new SafeOpenRules
        {
            BambuStudioPath = string.IsNullOrWhiteSpace(rules.BambuStudioPath)
                ? null
                : rules.BambuStudioPath.Trim(),
            AutoSort = rules.AutoSort, // null → AutoSortEnabled treats as true
            Extensions = extensions
        };
    }

    internal static string? NormalizeOpener(string? applicationPath)
    {
        if (string.IsNullOrWhiteSpace(applicationPath))
        {
            return null;
        }

        var trimmed = applicationPath.Trim();
        if (string.Equals(trimmed, DefaultRulesFactory.ShellDefaultOpener, StringComparison.OrdinalIgnoreCase))
        {
            return DefaultRulesFactory.ShellDefaultOpener;
        }

        return trimmed;
    }

    private static void WriteRules(string path, SafeOpenRules rules)
    {
        var json = JsonSerializer.Serialize(rules, SerializerOptions);
        File.WriteAllText(path, json);
    }
}
