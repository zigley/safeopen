using System.IO.Compression;
using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Extensions;
using SafeOpen.Core.Models;

namespace SafeOpen.Core.Detection;

/// <summary>
/// Reads leading bytes (and light ZIP inspection) to identify common SafeOpen file types.
/// </summary>
public sealed class FileSignatureDetector : IFileSignatureDetector
{
    private const int HeaderSize = 512;

    private static readonly byte[] PdfMagic = "%PDF"u8.ToArray();
    private static readonly byte[] JpegMagic = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] PngMagic = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] Gif87Magic = "GIF87a"u8.ToArray();
    private static readonly byte[] Gif89Magic = "GIF89a"u8.ToArray();
    private static readonly byte[] RiffMagic = "RIFF"u8.ToArray();
    private static readonly byte[] WebpMagic = "WEBP"u8.ToArray();
    private static readonly byte[] ZipLocalMagic = [0x50, 0x4B, 0x03, 0x04];
    private static readonly byte[] ZipEmptyMagic = [0x50, 0x4B, 0x05, 0x06];
    private static readonly byte[] ZipSpannedMagic = [0x50, 0x4B, 0x07, 0x08];
    private static readonly byte[] MzMagic = "MZ"u8.ToArray();
    private static readonly byte[] OleMagic = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1];
    private static readonly byte[] ElfMagic = [0x7F, (byte)'E', (byte)'L', (byte)'F'];
    private static readonly byte[] LnkMagic = [0x4C, 0x00, 0x00, 0x00];
    private static readonly byte[] SolidAscii = "solid"u8.ToArray();

    public Task<FileSignatureResult> DetectAsync(string filePath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        var extension = ExtensionNormalizer.Normalize(Path.GetExtension(filePath));
        var claimedType = DetectedFileTypes.ClaimedTypeFromExtension(extension);

        if (!File.Exists(filePath))
        {
            return Task.FromResult(BuildResult(
                filePath,
                extension,
                claimedType,
                DetectedFileTypes.Unknown,
                "File does not exist."));
        }

        cancellationToken.ThrowIfCancellationRequested();

        var fileInfo = new FileInfo(filePath);
        var length = fileInfo.Length;
        var header = ReadHeader(filePath, HeaderSize);

        var detected = DetectFromContent(filePath, header, length, extension);
        return Task.FromResult(BuildResult(filePath, extension, claimedType, detected, warningOverride: null));
    }

    internal static string DetectFromContent(string filePath, byte[] header, long length, string extension)
    {
        if (header.Length == 0)
        {
            return DetectedFileTypes.Unknown;
        }

        if (StartsWith(header, PdfMagic))
        {
            return DetectedFileTypes.Pdf;
        }

        if (StartsWith(header, JpegMagic))
        {
            return DetectedFileTypes.Jpeg;
        }

        if (StartsWith(header, PngMagic))
        {
            return DetectedFileTypes.Png;
        }

        if (StartsWith(header, Gif87Magic) || StartsWith(header, Gif89Magic))
        {
            return DetectedFileTypes.Gif;
        }

        if (StartsWith(header, RiffMagic) && header.Length >= 12 && MatchesAt(header, 8, WebpMagic))
        {
            return DetectedFileTypes.Webp;
        }

        if (StartsWith(header, MzMagic))
        {
            return DetectedFileTypes.Exe;
        }

        if (StartsWith(header, OleMagic))
        {
            return DetectedFileTypes.Ole;
        }

        if (StartsWith(header, ElfMagic))
        {
            return DetectedFileTypes.Elf;
        }

        if (StartsWith(header, LnkMagic))
        {
            return DetectedFileTypes.Lnk;
        }

        if (StartsWith(header, ZipLocalMagic)
            || StartsWith(header, ZipEmptyMagic)
            || StartsWith(header, ZipSpannedMagic))
        {
            return DetectZipFamily(filePath);
        }

        if (IsBinaryStl(header, length))
        {
            return DetectedFileTypes.Stl;
        }

        if (IsAsciiStl(header, filePath, length))
        {
            return DetectedFileTypes.Stl;
        }

        var scriptType = DetectedFileTypes.ScriptTypeFromExtension(extension);
        if (scriptType is not null)
        {
            return scriptType;
        }

        if (LooksLikeText(header))
        {
            return DetectedFileTypes.Text;
        }

        return DetectedFileTypes.Unknown;
    }

    private static string DetectZipFamily(string filePath)
    {
        try
        {
            using var stream = File.OpenRead(filePath);
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: false);

            var names = archive.Entries
                .Select(e => e.FullName.Replace('\\', '/'))
                .ToList();

            if (names.Any(n => n.Equals("3D/3dmodel.model", StringComparison.OrdinalIgnoreCase)
                               || n.EndsWith("/3D/3dmodel.model", StringComparison.OrdinalIgnoreCase)))
            {
                return DetectedFileTypes.ThreeMf;
            }

            if (names.Any(n => n.StartsWith("word/", StringComparison.OrdinalIgnoreCase)))
            {
                return DetectedFileTypes.Docx;
            }

            if (names.Any(n => n.StartsWith("xl/", StringComparison.OrdinalIgnoreCase)))
            {
                return DetectedFileTypes.Xlsx;
            }

            if (names.Any(n => n.StartsWith("ppt/", StringComparison.OrdinalIgnoreCase)))
            {
                return DetectedFileTypes.Pptx;
            }

            return DetectedFileTypes.Zip;
        }
        catch (InvalidDataException)
        {
            return DetectedFileTypes.Zip;
        }
        catch (IOException)
        {
            return DetectedFileTypes.Zip;
        }
    }

    private static bool IsBinaryStl(byte[] header, long length)
    {
        if (length < 84 || header.Length < 84)
        {
            return false;
        }

        var triangleCount = BitConverter.ToUInt32(header, 80);
        if (triangleCount == 0 && length == 84)
        {
            // Empty mesh is valid binary STL; still require that ASCII "solid"+"facet" did not win.
            // Prefer binary when length formula matches exactly.
            return length == 84L + (50L * triangleCount);
        }

        var expected = 84L + (50L * triangleCount);
        return length == expected;
    }

    private static bool IsAsciiStl(byte[] header, string filePath, long length)
    {
        if (!StartsWithAsciiIgnoreCase(header, SolidAscii))
        {
            return false;
        }

        // Binary STL can also begin with "solid" in the 80-byte header. Prefer binary when size matches.
        if (IsBinaryStl(header, length))
        {
            return false;
        }

        // Search header first; fall back to a bounded read of the file.
        if (ContainsAsciiIgnoreCase(header, "facet"u8))
        {
            return true;
        }

        try
        {
            var sampleSize = (int)Math.Min(length, 64 * 1024);
            var sample = new byte[sampleSize];
            using var stream = File.OpenRead(filePath);
            var read = stream.Read(sample, 0, sample.Length);
            return ContainsAsciiIgnoreCase(sample.AsSpan(0, read), "facet"u8);
        }
        catch (IOException)
        {
            return false;
        }
    }

    private static bool LooksLikeText(byte[] header)
    {
        if (header.Length == 0)
        {
            return false;
        }

        var sample = header.AsSpan(0, Math.Min(header.Length, HeaderSize));

        // UTF-8 BOM
        if (sample.Length >= 3 && sample[0] == 0xEF && sample[1] == 0xBB && sample[2] == 0xBF)
        {
            sample = sample[3..];
        }

        if (sample.Length == 0)
        {
            return true;
        }

        var weird = 0;
        foreach (var b in sample)
        {
            if (b == 0)
            {
                return false;
            }

            // Allow common whitespace and printable ASCII; tolerate high UTF-8 bytes.
            if (b is < 7 or 11 or 12 or (> 13 and < 32))
            {
                weird++;
            }
        }

        return weird * 20 < sample.Length; // <5% control chars
    }

    private static FileSignatureResult BuildResult(
        string filePath,
        string extension,
        string claimedType,
        string detectedType,
        string? warningOverride)
    {
        var matches = DetectedFileTypes.TypesMatch(detectedType, claimedType, extension);
        var isMismatch = !matches
                         && !string.Equals(detectedType, DetectedFileTypes.Unknown, StringComparison.OrdinalIgnoreCase);

        // Unknown content with a claimed script extension was already mapped to the script type.
        // Unknown with a non-script claimed type is not a mismatch by itself.
        if (string.Equals(detectedType, DetectedFileTypes.Unknown, StringComparison.OrdinalIgnoreCase)
            && string.Equals(claimedType, DetectedFileTypes.Unknown, StringComparison.OrdinalIgnoreCase))
        {
            isMismatch = false;
        }

        var isHighRisk = isMismatch
                         && DetectedFileTypes.IsDangerous(detectedType)
                         && DetectedFileTypes.IsDocumentImageOr3dExtension(extension);

        string? warning = warningOverride;
        if (warning is null && isHighRisk)
        {
            warning =
                $"High-risk mismatch: detected {detectedType} content behind .{extension} (claimed {claimedType}).";
        }
        else if (warning is null && isMismatch)
        {
            warning = $"Type mismatch: detected {detectedType}, claimed {claimedType} (.{extension}).";
        }

        return new FileSignatureResult
        {
            FilePath = filePath,
            Extension = extension,
            ClaimedType = claimedType,
            DetectedType = detectedType,
            IsMismatch = isMismatch,
            IsHighRiskMismatch = isHighRisk,
            WarningMessage = warning
        };
    }

    private static byte[] ReadHeader(string filePath, int size)
    {
        using var stream = File.OpenRead(filePath);
        var buffer = new byte[size];
        var read = stream.Read(buffer, 0, buffer.Length);
        if (read == buffer.Length)
        {
            return buffer;
        }

        return buffer.AsSpan(0, read).ToArray();
    }

    private static bool StartsWith(byte[] data, byte[] magic)
    {
        if (data.Length < magic.Length)
        {
            return false;
        }

        return data.AsSpan(0, magic.Length).SequenceEqual(magic);
    }

    private static bool MatchesAt(byte[] data, int offset, byte[] magic)
    {
        if (data.Length < offset + magic.Length)
        {
            return false;
        }

        return data.AsSpan(offset, magic.Length).SequenceEqual(magic);
    }

    private static bool StartsWithAsciiIgnoreCase(byte[] data, byte[] asciiLower)
    {
        if (data.Length < asciiLower.Length)
        {
            return false;
        }

        for (var i = 0; i < asciiLower.Length; i++)
        {
            var b = data[i];
            if (b >= 'A' && b <= 'Z')
            {
                b = (byte)(b + 32);
            }

            if (b != asciiLower[i])
            {
                return false;
            }
        }

        return true;
    }

    private static bool ContainsAsciiIgnoreCase(ReadOnlySpan<byte> data, ReadOnlySpan<byte> asciiLower)
    {
        if (data.Length < asciiLower.Length)
        {
            return false;
        }

        for (var i = 0; i <= data.Length - asciiLower.Length; i++)
        {
            var match = true;
            for (var j = 0; j < asciiLower.Length; j++)
            {
                var b = data[i + j];
                if (b >= 'A' && b <= 'Z')
                {
                    b = (byte)(b + 32);
                }

                if (b != asciiLower[j])
                {
                    match = false;
                    break;
                }
            }

            if (match)
            {
                return true;
            }
        }

        return false;
    }
}
