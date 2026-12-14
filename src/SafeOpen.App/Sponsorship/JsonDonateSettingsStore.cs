using System.Text.Json;
using SafeOpen.Core.Paths;
using SafeOpen.Core.Sponsorship;

namespace SafeOpen.App.Sponsorship;

/// <summary>
/// Best-effort load/save of donate prompt cadence under %AppData%\SafeOpen\donate-settings.json.
/// </summary>
internal sealed class JsonDonateSettingsStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private readonly string _settingsPath;

    public JsonDonateSettingsStore(string? dataDirectory = null)
    {
        var root = string.IsNullOrWhiteSpace(dataDirectory)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                SafeOpenPaths.AppFolderName)
            : dataDirectory;

        _settingsPath = Path.Combine(root, SafeOpenPaths.DonateSettingsFileName);
    }

    public string SettingsPath => _settingsPath;

    public DonatePromptSettings Load()
    {
        try
        {
            if (!File.Exists(_settingsPath))
            {
                return new DonatePromptSettings();
            }

            var json = File.ReadAllText(_settingsPath);
            if (string.IsNullOrWhiteSpace(json))
            {
                return new DonatePromptSettings();
            }

            var settings = JsonSerializer.Deserialize<DonatePromptSettings>(json, SerializerOptions);
            return settings ?? new DonatePromptSettings();
        }
        catch
        {
            return new DonatePromptSettings();
        }
    }

    public void Save(DonatePromptSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        try
        {
            var directory = Path.GetDirectoryName(_settingsPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var json = JsonSerializer.Serialize(settings, SerializerOptions);
            File.WriteAllText(_settingsPath, json);
        }
        catch
        {
            // Best-effort: never throw to callers.
        }
    }
}
