using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Detection;
using SafeOpen.Core.Extensions;
using SafeOpen.Core.Models;
using SafeOpen.Core.Rules;

namespace SafeOpen.Core.Routing;

/// <summary>
/// Pure routing: given detection + rules, decide opener and sort target.
/// </summary>
public sealed class FileRouter : IFileRouter
{
    private readonly Func<string, bool> _fileExists;

    public FileRouter(Func<string, bool>? fileExists = null)
    {
        _fileExists = fileExists ?? File.Exists;
    }

    public Task<RouteDecision> DecideAsync(
        string filePath,
        FileSignatureResult signature,
        SafeOpenRules rules,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Decide(filePath, signature, rules, _fileExists));
    }

    /// <summary>
    /// Testable routing decision with no process launch side effects.
    /// </summary>
    public static RouteDecision Decide(
        string filePath,
        FileSignatureResult signature,
        SafeOpenRules rules,
        Func<string, bool>? applicationExists = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(signature);
        ArgumentNullException.ThrowIfNull(rules);

        var exists = applicationExists ?? File.Exists;
        var extension = ExtensionNormalizer.Normalize(
            string.IsNullOrEmpty(signature.Extension)
                ? Path.GetExtension(filePath)
                : signature.Extension);

        if (ShouldBlockAutoOpen(signature, extension))
        {
            return new RouteDecision
            {
                FilePath = filePath,
                Kind = RouteKind.DoNotOpen,
                ApplicationPath = null,
                TargetFolder = null,
                AllowAutoOpen = false,
                AllowAutoSort = false,
                Reason = signature.IsHighRiskMismatch
                    ? signature.WarningMessage ?? "High-risk type mismatch; auto-open and auto-sort disabled."
                    : "Executables and scripts are never auto-opened or auto-sorted."
            };
        }

        var rule = FindRule(rules, extension);
        var targetFolder = string.IsNullOrWhiteSpace(rule?.TargetFolder) ? null : rule!.TargetFolder;

        var opener = ResolveOpener(rule, rules, exists);
        if (opener is null)
        {
            return new RouteDecision
            {
                FilePath = filePath,
                Kind = RouteKind.ShellDefault,
                ApplicationPath = null,
                TargetFolder = targetFolder,
                AllowAutoOpen = true,
                AllowAutoSort = targetFolder is not null,
                Reason = rule?.ApplicationPath is not null
                         && !IsShellDefault(rule.ApplicationPath)
                         && !exists(rule.ApplicationPath)
                    ? $"Configured opener not found; falling back to shell default."
                    : "Open with the Windows shell default association."
            };
        }

        return new RouteDecision
        {
            FilePath = filePath,
            Kind = RouteKind.ConfiguredApplication,
            ApplicationPath = opener,
            TargetFolder = targetFolder,
            AllowAutoOpen = true,
            AllowAutoSort = targetFolder is not null,
            Reason = $"Open with configured application: {opener}"
        };
    }

    private static bool ShouldBlockAutoOpen(FileSignatureResult signature, string extension)
    {
        if (signature.IsHighRiskMismatch)
        {
            return true;
        }

        // Block PE/scripts/ELF/LNK by content. Legacy OLE Office (.doc/.xls/.ppt) is allowed
        // when the extension matches; .msi is blocked via executable-extension list below.
        if (DetectedFileTypes.BlocksAutoOpenByContent(signature.DetectedType))
        {
            return true;
        }

        if (DetectedFileTypes.IsScriptExtension(extension)
            || DetectedFileTypes.IsExecutableExtension(extension))
        {
            return true;
        }

        return false;
    }

    private static ExtensionRule? FindRule(SafeOpenRules rules, string extension)
    {
        if (string.IsNullOrEmpty(extension))
        {
            return null;
        }

        return rules.Extensions.FirstOrDefault(r =>
            string.Equals(
                ExtensionNormalizer.Normalize(r.Extension),
                extension,
                StringComparison.OrdinalIgnoreCase));
    }

    private static string? ResolveOpener(
        ExtensionRule? rule,
        SafeOpenRules rules,
        Func<string, bool> exists)
    {
        if (rule is null || IsShellDefault(rule.ApplicationPath))
        {
            return null;
        }

        var configured = rule.ApplicationPath!.Trim();

        // Allow rules to reference the shared Bambu path without duplicating the string awkwardly.
        if (string.Equals(configured, "bambu", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(rules.BambuStudioPath))
        {
            configured = rules.BambuStudioPath!;
        }

        if (!exists(configured))
        {
            return null;
        }

        return configured;
    }

    private static bool IsShellDefault(string? applicationPath) =>
        string.IsNullOrWhiteSpace(applicationPath)
        || string.Equals(
            applicationPath.Trim(),
            DefaultRulesFactory.ShellDefaultOpener,
            StringComparison.OrdinalIgnoreCase);
}
