using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Hashing;
using SafeOpen.Core.Models;

namespace SafeOpen.Core.Sorting;

/// <summary>
/// Plans collision-safe destination paths and moves files (with verified copy+delete fallback).
/// </summary>
public sealed class FileSorter : IFileSorter
{
    private readonly IFileHasher _hasher;
    private readonly Func<string, bool> _fileExists;
    private readonly Action<string> _createDirectory;
    private readonly Action<string, string> _moveFile;
    private readonly Action<string, string> _copyFile;
    private readonly Action<string> _deleteFile;
    private readonly Func<string, long> _getFileLength;

    public FileSorter(IFileHasher? hasher = null)
        : this(
            hasher ?? new Sha256FileHasher(),
            File.Exists,
            path => Directory.CreateDirectory(path),
            (src, dest) => File.Move(src, dest),
            (src, dest) => File.Copy(src, dest, overwrite: false),
            File.Delete,
            path => new FileInfo(path).Length)
    {
    }

    /// <summary>Test seam for filesystem operations.</summary>
    internal FileSorter(
        IFileHasher hasher,
        Func<string, bool> fileExists,
        Action<string> createDirectory,
        Action<string, string> moveFile,
        Action<string, string> copyFile,
        Action<string> deleteFile,
        Func<string, long> getFileLength)
    {
        _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
        _fileExists = fileExists ?? throw new ArgumentNullException(nameof(fileExists));
        _createDirectory = createDirectory ?? throw new ArgumentNullException(nameof(createDirectory));
        _moveFile = moveFile ?? throw new ArgumentNullException(nameof(moveFile));
        _copyFile = copyFile ?? throw new ArgumentNullException(nameof(copyFile));
        _deleteFile = deleteFile ?? throw new ArgumentNullException(nameof(deleteFile));
        _getFileLength = getFileLength ?? throw new ArgumentNullException(nameof(getFileLength));
    }

    public SortPlan PlanMove(
        string filePath,
        RouteDecision route,
        SafeOpenRules rules,
        bool sortEnabled = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(route);
        ArgumentNullException.ThrowIfNull(rules);

        var fullSource = Path.GetFullPath(filePath);
        var skip = SortEligibility.GetSkipReason(fullSource, route, rules, sortEnabled);
        if (skip is not null)
        {
            return new SortPlan
            {
                SourcePath = fullSource,
                DestinationPath = fullSource,
                ShouldMove = false,
                ReasonSkipped = skip
            };
        }

        var targetFolder = Path.GetFullPath(route.TargetFolder!);
        var fileName = Path.GetFileName(fullSource);
        var destination = CollisionNamer.AllocatePath(targetFolder, fileName, _fileExists);

        return new SortPlan
        {
            SourcePath = fullSource,
            DestinationPath = destination,
            ShouldMove = true,
            ReasonSkipped = null
        };
    }

    public async Task<MoveRecord?> ExecuteMoveAsync(
        SortPlan plan,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        cancellationToken.ThrowIfCancellationRequested();

        if (!plan.ShouldMove)
        {
            return null;
        }

        if (!_fileExists(plan.SourcePath))
        {
            throw new FileNotFoundException("Source file not found for sort.", plan.SourcePath);
        }

        if (_fileExists(plan.DestinationPath))
        {
            throw new IOException(
                $"Refusing to overwrite existing file: {plan.DestinationPath}");
        }

        var destDir = Path.GetDirectoryName(plan.DestinationPath);
        if (!string.IsNullOrEmpty(destDir))
        {
            _createDirectory(destDir);
        }

        var sha256 = await _hasher.ComputeSha256Async(plan.SourcePath, cancellationToken)
            .ConfigureAwait(false);
        var sourceLength = _getFileLength(plan.SourcePath);

        try
        {
            _moveFile(plan.SourcePath, plan.DestinationPath);
        }
        catch (Exception moveEx) when (moveEx is IOException or UnauthorizedAccessException)
        {
            // Cross-volume / locked / permission: try copy + verified delete.
            await CopyDeleteWithVerificationAsync(
                    plan.SourcePath,
                    plan.DestinationPath,
                    sourceLength,
                    sha256,
                    moveEx,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        return new MoveRecord
        {
            SourcePath = plan.SourcePath,
            DestinationPath = plan.DestinationPath,
            Sha256 = sha256,
            MovedAtUtc = DateTimeOffset.UtcNow,
            Undone = false
        };
    }

    private async Task CopyDeleteWithVerificationAsync(
        string sourcePath,
        string destinationPath,
        long expectedLength,
        string expectedSha256,
        Exception originalMoveError,
        CancellationToken cancellationToken)
    {
        try
        {
            _copyFile(sourcePath, destinationPath);
        }
        catch (Exception copyEx) when (copyEx is IOException or UnauthorizedAccessException)
        {
            throw new IOException(
                $"Move failed ({originalMoveError.Message}) and copy fallback also failed ({copyEx.Message}). Opening in place.",
                copyEx);
        }

        long copiedLength;
        string copiedHash;
        try
        {
            copiedLength = _getFileLength(destinationPath);
            copiedHash = await _hasher.ComputeSha256Async(destinationPath, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception verifyEx)
        {
            TryDelete(destinationPath);
            throw new IOException(
                $"Copy completed but verification failed ({verifyEx.Message}). Opening in place.",
                verifyEx);
        }

        if (copiedLength != expectedLength
            || !string.Equals(copiedHash, expectedSha256, StringComparison.OrdinalIgnoreCase))
        {
            TryDelete(destinationPath);
            throw new IOException(
                "Copy verification failed (size or SHA-256 mismatch). Opening in place; original file left untouched.");
        }

        try
        {
            _deleteFile(sourcePath);
        }
        catch (Exception deleteEx) when (deleteEx is IOException or UnauthorizedAccessException)
        {
            // Keep both copies rather than lose data; caller should still open the destination.
            throw new IOException(
                $"File was copied to the sort folder, but the original could not be deleted ({deleteEx.Message}).",
                deleteEx);
        }
    }

    private void TryDelete(string path)
    {
        try
        {
            if (_fileExists(path))
            {
                _deleteFile(path);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
