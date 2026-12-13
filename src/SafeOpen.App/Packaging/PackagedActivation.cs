using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;

namespace SafeOpen.App.Packaging;

/// <summary>
/// Detects MSIX activation kinds that arrive with an empty argv (e.g. startupTask).
/// </summary>
internal static class PackagedActivation
{
    public static bool IsStartupTaskActivation()
    {
        try
        {
            var args = AppInstance.GetActivatedEventArgs();
            return args?.Kind == ActivationKind.StartupTask;
        }
        catch (Exception)
        {
            // Unpackaged processes, missing WinRT projection, or older hosts.
            return false;
        }
    }
}
