namespace SafeOpen.Core.Licensing;

/// <summary>
/// Kind of Store entitlement currently associated with the user.
/// </summary>
public enum LicenseKind
{
    /// <summary>No matching subscription / trial add-on license.</summary>
    None = 0,

    /// <summary>Active free-trial SKU for the subscription add-on.</summary>
    Trial = 1,

    /// <summary>Active paid subscription SKU.</summary>
    Subscription = 2
}
