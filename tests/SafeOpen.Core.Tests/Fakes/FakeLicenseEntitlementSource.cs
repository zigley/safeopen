using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Licensing;

namespace SafeOpen.Core.Tests.Fakes;

/// <summary>
/// Fixed entitlement for Core tests (mirrors App fake modes without WinRT).
/// </summary>
internal sealed class FakeLicenseEntitlementSource : ILicenseEntitlementSource
{
    private readonly LicenseEntitlement _entitlement;

    public FakeLicenseEntitlementSource(LicenseEntitlement entitlement, string sourceName = "Fake")
    {
        _entitlement = entitlement;
        SourceName = sourceName;
    }

    public string SourceName { get; }

    public Task<LicenseEntitlement> GetEntitlementAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(_entitlement);
}
