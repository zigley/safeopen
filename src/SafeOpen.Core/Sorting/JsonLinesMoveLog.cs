using System.Text.Json;
using System.Text.Json.Serialization;
using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Hashing;
using SafeOpen.Core.Models;
using SafeOpen.Core.Paths;

namespace SafeOpen.Core.Sorting;

/// <summary>
/// Append-only JSON-lines move log at %AppData%\SafeOpen\moves.log.
/// Undone entries are marked in place; lines are never deleted.
/// </summary>
public sealed class JsonLinesMoveLog : IMoveLog
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false
    };

    private readonly string _logPath;
    private readonly IFileHasher _hasher;
    private readonly Func<string, bool> _fileExists;
    private readonly Action<string, string> _moveFile;
    private readonly object _gate = new();

    public JsonLinesMoveLog(string? dataDirectory = null, IFileHasher? hasher = null)
        : this(
            ResolveLogPath(dataDirectory),
            hasher ?? new Sha256FileHasher(),
            File.Exists,
            (src, dest) => File.Move(src, dest))
    {
    }

    internal JsonLinesMoveLog(
        string logPath,
        IFileHasher hasher,
        Func<string, bool> fileExists,
        Action<string, string> moveFile)
    {
        _logPath = logPath ?? throw new ArgumentNullException(nameof(logPath));
        _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
        _fileExists = fileExists ?? throw new ArgumentNullException(nameof(fileExists));
        _moveFile = moveFile ?? throw new ArgumentNullException(nameof(moveFile));
    }

    public string LogPath => _logPath;

    public Task AppendAsync(MoveRecord record, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        cancellationToken.ThrowIfCancellationRequested();

        var line = Serialize(record);
        lock (_gate)
        {
            var directory = Path.GetDirectoryName(_logPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.AppendAllText(_logPath, line + Environment.NewLine);
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<MoveRecord>> ListRecentAsync(
        int count = 20,
        CancellationToken cancellationToken = default)
    {
        if (count < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(count), "Count must be at least 1.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        var all = ReadAllEntries();
        var recent = all
            .AsEnumerable()
            .Reverse()
            .Take(count)
            .ToList();

        return Task.FromResult<IReadOnlyList<MoveRecord>>(recent);
    }

    public async Task<UndoResult> UndoLastAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var entries = ReadAllEntries();
        var index = MoveLogSelector.FindLastUndoableIndex(entries);
        if (index < 0)
        {
            return UndoResult.Fail("No moves available to undo.");
        }

        var record = entries[index];
        if (!_fileExists(record.DestinationPath))
        {
            return UndoResult.Fail(
                $"Cannot undo: sorted file is missing at '{record.DestinationPath}'.",
                record);
        }

        if (_fileExists(record.SourcePath))
        {
            return UndoResult.Fail(
                $"Cannot undo: something already exists at the original path '{record.SourcePath}'.",
                record);
        }

        string currentHash;
        try
        {
            currentHash = await _hasher.ComputeSha256Async(record.DestinationPath, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return UndoResult.Fail($"Cannot undo: failed to hash the sorted file ({ex.Message}).", record);
        }

        if (!string.Equals(currentHash, record.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            return UndoResult.Fail(
                "Cannot undo: the file's SHA-256 has changed since it was moved "
                + $"(expected {record.Sha256}, found {currentHash}).",
                record);
        }

        var originalDir = Path.GetDirectoryName(record.SourcePath);
        if (!string.IsNullOrEmpty(originalDir))
        {
            Directory.CreateDirectory(originalDir);
        }

        try
        {
            _moveFile(record.DestinationPath, record.SourcePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return UndoResult.Fail($"Cannot undo: move back failed ({ex.Message}).", record);
        }

        var undone = new MoveRecord
        {
            SourcePath = record.SourcePath,
            DestinationPath = record.DestinationPath,
            Sha256 = record.Sha256,
            MovedAtUtc = record.MovedAtUtc,
            Undone = true
        };

        entries[index] = undone;
        RewriteAll(entries);
        return UndoResult.Ok(undone);
    }

    /// <summary>Parses JSON-lines content into move records (skips blank/invalid lines).</summary>
    public static IReadOnlyList<MoveRecord> ParseLines(string content) =>
        MoveLogSelector.ParseLines(content);

    private List<MoveRecord> ReadAllEntries()
    {
        lock (_gate)
        {
            if (!File.Exists(_logPath))
            {
                return [];
            }

            var content = File.ReadAllText(_logPath);
            return MoveLogSelector.ParseLines(content).ToList();
        }
    }

    private void RewriteAll(IReadOnlyList<MoveRecord> entries)
    {
        lock (_gate)
        {
            var directory = Path.GetDirectoryName(_logPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            using var writer = new StreamWriter(_logPath, append: false);
            foreach (var entry in entries)
            {
                writer.WriteLine(Serialize(entry));
            }
        }
    }

    private static string ResolveLogPath(string? dataDirectory)
    {
        var root = string.IsNullOrWhiteSpace(dataDirectory)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                SafeOpenPaths.AppFolderName)
            : dataDirectory;

        return Path.Combine(root, SafeOpenPaths.MoveLogFileName);
    }

    private static string Serialize(MoveRecord record)
    {
        var dto = new MoveLogDto
        {
            Timestamp = record.MovedAtUtc.UtcDateTime.ToString("O"),
            From = record.SourcePath,
            To = record.DestinationPath,
            Sha256 = record.Sha256,
            Undone = record.Undone
        };

        return JsonSerializer.Serialize(dto, SerializerOptions);
    }

    private sealed class MoveLogDto
    {
        [JsonPropertyName("timestamp")]
        public string Timestamp { get; init; } = string.Empty;

        [JsonPropertyName("from")]
        public string From { get; init; } = string.Empty;

        [JsonPropertyName("to")]
        public string To { get; init; } = string.Empty;

        [JsonPropertyName("sha256")]
        public string Sha256 { get; init; } = string.Empty;

        [JsonPropertyName("undone")]
        public bool Undone { get; init; }
    }
}

/// <summary>
/// Pure undo selection and JSON-lines parsing (no IO).
/// </summary>
public static class MoveLogSelector
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Index of the most recent not-yet-undone entry, or -1 when none.
    /// </summary>
    public static int FindLastUndoableIndex(IReadOnlyList<MoveRecord> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        for (var i = entries.Count - 1; i >= 0; i--)
        {
            if (!entries[i].Undone)
            {
                return i;
            }
        }

        return -1;
    }

    public static IReadOnlyList<MoveRecord> ParseLines(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return Array.Empty<MoveRecord>();
        }

        var results = new List<MoveRecord>();
        using var reader = new StringReader(content);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            MoveLogLineDto? dto;
            try
            {
                dto = JsonSerializer.Deserialize<MoveLogLineDto>(line, SerializerOptions);
            }
            catch (JsonException)
            {
                continue;
            }

            if (dto is null
                || string.IsNullOrWhiteSpace(dto.From)
                || string.IsNullOrWhiteSpace(dto.To)
                || string.IsNullOrWhiteSpace(dto.Sha256))
            {
                continue;
            }

            if (!DateTimeOffset.TryParse(dto.Timestamp, out var timestamp))
            {
                timestamp = DateTimeOffset.UnixEpoch;
            }

            results.Add(new MoveRecord
            {
                SourcePath = dto.From,
                DestinationPath = dto.To,
                Sha256 = dto.Sha256.Trim().ToLowerInvariant(),
                MovedAtUtc = timestamp.ToUniversalTime(),
                Undone = dto.Undone
            });
        }

        return results;
    }

    private sealed class MoveLogLineDto
    {
        [JsonPropertyName("timestamp")]
        public string? Timestamp { get; init; }

        [JsonPropertyName("from")]
        public string? From { get; init; }

        [JsonPropertyName("to")]
        public string? To { get; init; }

        [JsonPropertyName("sha256")]
        public string? Sha256 { get; init; }

        [JsonPropertyName("undone")]
        public bool Undone { get; init; }
    }
}
