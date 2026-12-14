using SafeOpen.App.Ui;
using SafeOpen.Core.Sponsorship;

namespace SafeOpen.App.Sponsorship;

/// <summary>
/// Records successful open/convert actions and optionally shows the donate prompt on the UI thread.
/// </summary>
internal sealed class DonatePromptCoordinator
{
    private readonly JsonDonateSettingsStore _store;
    private readonly object _gate = new();
    private DonatePromptSettings _settings;

    public DonatePromptCoordinator(JsonDonateSettingsStore? store = null)
    {
        _store = store ?? new JsonDonateSettingsStore();
        _settings = _store.Load();
    }

    public void RecordSuccessfulActionAndMaybePrompt(
        IWin32Window? owner,
        Func<string> getDonateUrl,
        bool isScanning = false)
    {
        ArgumentNullException.ThrowIfNull(getDonateUrl);

        try
        {
            bool shouldShow;
            lock (_gate)
            {
                DonatePromptPolicy.RecordSuccessfulAction(_settings);
                shouldShow = DonatePromptPolicy.ShouldShowPrompt(_settings, isScanning);
                if (shouldShow)
                {
                    // Claim the cadence slot before ShowDialog pumps the UI queue, so later
                    // files finishing in the same batch cannot queue another prompt.
                    DonatePromptPolicy.MarkPromptShown(_settings);
                }

                _store.Save(_settings);
            }

            if (!shouldShow)
            {
                return;
            }

            void Show()
            {
                try
                {
                    var donateUrl = getDonateUrl() ?? DonateUrls.FallbackPayPalDonateUrl;
                    using var dialog = new DonatePromptDialog(donateUrl);
                    dialog.ShowDialog(owner);

                    if (!dialog.DontShowAgainChecked)
                    {
                        return;
                    }

                    lock (_gate)
                    {
                        _settings.DontShowAgain = true;
                        _store.Save(_settings);
                    }
                }
                catch
                {
                    // Never break the open/convert path for prompt UI failures.
                }
            }

            if (owner is Control control)
            {
                if (control.IsDisposed)
                {
                    return;
                }

                if (control.InvokeRequired)
                {
                    control.BeginInvoke(Show);
                }
                else
                {
                    Show();
                }

                return;
            }

            var sync = SynchronizationContext.Current;
            if (sync is not null)
            {
                sync.Post(_ => Show(), state: null);
                return;
            }

            Show();
        }
        catch
        {
            // Best-effort.
        }
    }
}
