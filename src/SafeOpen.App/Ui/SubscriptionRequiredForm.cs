using System.ComponentModel;
using SafeOpen.App.Licensing;
using SafeOpen.Core.Abstractions;
using SafeOpen.Core.Licensing;

namespace SafeOpen.App.Ui;

/// <summary>
/// Simple gate UI when the Store subscription / trial is not active.
/// </summary>
internal sealed class SubscriptionRequiredForm : Form
{
    private readonly ILicenseService _license;
    private readonly Label _status;
    private readonly Label _detail;
    private readonly Button _monthlyButton;
    private readonly Button _yearlyButton;
    private readonly Button _refreshButton;
    private readonly Label _savings;
    private IReadOnlyList<SubscriptionPlanOffer> _offers =
        SubscriptionPlanCatalog.FallbackOffers();
    private LicenseEvaluation? _lastEvaluation;

    public SubscriptionRequiredForm(ILicenseService? license = null)
    {
        _license = license ?? LicenseServices.Current;

        Text = "SafeOpen — Subscription required";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(540, 340);
        ShowInTaskbar = true;

        var title = new Label
        {
            AutoSize = false,
            Dock = DockStyle.Top,
            Height = 40,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(12, 8, 12, 0),
            Font = new Font(Font.FontFamily, 11f, FontStyle.Bold),
            Text = "Subscribe to use SafeOpen"
        };

        _status = new Label
        {
            AutoSize = false,
            Dock = DockStyle.Top,
            Height = 32,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(12, 0, 12, 0),
            Text = "Checking license…"
        };

        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 108,
            Padding = new Padding(8, 4, 8, 8)
        };

        _savings = new Label
        {
            AutoSize = false,
            Dock = DockStyle.Top,
            Height = 24,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(4, 0, 4, 0),
            ForeColor = SystemColors.GrayText,
            Text = LicensePolicy.YearlySavingsNote
        };

        var planButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 40,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0),
            WrapContents = false
        };

        var actionButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(0, 4, 0, 0),
            WrapContents = false
        };

        var closeButton = new Button
        {
            Text = "Close",
            AutoSize = true,
            DialogResult = DialogResult.Cancel
        };

        _refreshButton = new Button
        {
            Text = "Restore / Refresh",
            AutoSize = true
        };
        _refreshButton.Click += async (_, _) => await RefreshAsync();

        _yearlyButton = new Button
        {
            Text = $"Yearly — {LicensePolicy.YearlyFallbackPriceLabel}",
            AutoSize = true
        };
        _yearlyButton.Click += async (_, _) => await SubscribeAsync(yearly: true);

        _monthlyButton = new Button
        {
            Text = $"Monthly — {LicensePolicy.MonthlyFallbackPriceLabel}",
            AutoSize = true
        };
        _monthlyButton.Click += async (_, _) => await SubscribeAsync(yearly: false);

        planButtons.Controls.Add(_monthlyButton);
        planButtons.Controls.Add(_yearlyButton);
        actionButtons.Controls.Add(closeButton);
        actionButtons.Controls.Add(_refreshButton);

        footer.Controls.Add(actionButtons);
        footer.Controls.Add(planButtons);
        footer.Controls.Add(_savings);

        _detail = new Label
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.TopLeft,
            Padding = new Padding(12, 8, 12, 8),
            Text =
                "SafeOpen Store builds require an active monthly or yearly subscription or free trial "
                + "for scanning, opening, sorting, and convert. Billing is through the Microsoft Store."
        };

        // Add fill content before top-docked controls so docking order is correct.
        Controls.Add(_detail);
        Controls.Add(footer);
        Controls.Add(_status);
        Controls.Add(title);

        CancelButton = closeButton;
        AcceptButton = _yearlyButton;
        Shown += async (_, _) => await RefreshAsync();
    }

    /// <summary>True when the user restored or purchased access during this dialog.</summary>
    public bool AccessGranted { get; private set; }

    public LicenseEvaluation? LastEvaluation => _lastEvaluation;

    private async Task RefreshAsync()
    {
        SetBusy(true);
        _status.Text = "Refreshing…";
        try
        {
            _offers = await _license.GetPlanOffersAsync().ConfigureAwait(true);
            ApplyOffers(_offers);
            var evaluation = await _license.EvaluateAsync().ConfigureAwait(true);
            ApplyEvaluation(evaluation);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task SubscribeAsync(bool yearly)
    {
        var offer = _offers.FirstOrDefault(o => o.IsYearly == yearly)
                    ?? (yearly
                        ? SubscriptionPlanCatalog.FallbackOffers().First(o => o.IsYearly)
                        : SubscriptionPlanCatalog.FallbackOffers().First(o => !o.IsYearly));

        SetBusy(true);
        _status.Text = $"Opening Microsoft Store purchase ({offer.DisplayName})…";
        try
        {
            var result = await _license.RequestPurchaseAsync(Handle, offer.StoreId).ConfigureAwait(true);
            _detail.Text = result.Message;
            if (result.Succeeded || result.AlreadyOwned)
            {
                var evaluation = await _license.EvaluateAsync().ConfigureAwait(true);
                ApplyEvaluation(evaluation);
            }
            else if (!result.CancelledByUser)
            {
                _status.Text = "Purchase failed.";
            }
            else
            {
                _status.Text = "Purchase cancelled.";
            }
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void ApplyOffers(IReadOnlyList<SubscriptionPlanOffer> offers)
    {
        var monthly = offers.FirstOrDefault(o => !o.IsYearly);
        var yearly = offers.FirstOrDefault(o => o.IsYearly);

        if (monthly is not null)
        {
            _monthlyButton.Text = $"Monthly — {monthly.PriceLabel}";
        }

        if (yearly is not null)
        {
            _yearlyButton.Text = $"Yearly — {yearly.PriceLabel}";
            _savings.Text = yearly.SavingsNote ?? LicensePolicy.YearlySavingsNote;
        }
    }

    private void ApplyEvaluation(LicenseEvaluation evaluation)
    {
        _lastEvaluation = evaluation;
        _status.Text = evaluation.State.ToString();
        _detail.Text = evaluation.Summary
                       + Environment.NewLine
                       + Environment.NewLine
                       + "Choose Monthly or Yearly. Prices load from the Microsoft Store when available; "
                       + $"otherwise {LicensePolicy.MonthlyFallbackPriceLabel} and "
                       + $"{LicensePolicy.YearlyFallbackPriceLabel}. "
                       + "Free trial length is set on each add-on in Partner Center.";

        if (evaluation.AllowsFeatures)
        {
            AccessGranted = true;
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    private void SetBusy(bool busy)
    {
        _refreshButton.Enabled = !busy;
        _monthlyButton.Enabled = !busy;
        _yearlyButton.Enabled = !busy;
    }

    /// <summary>
    /// Shows the gate when access is denied. Returns true if features may proceed.
    /// Always shows WinForms UI on an STA / UI thread (marshals when needed).
    /// </summary>
    public static async Task<bool> EnsureAccessAsync(
        IWin32Window? owner,
        ILicenseService? license = null,
        CancellationToken cancellationToken = default)
    {
        license ??= LicenseServices.Current;
        var evaluation = await license.EvaluateAsync(cancellationToken).ConfigureAwait(false);
        if (evaluation.AllowsFeatures)
        {
            return true;
        }

        return await ShowDialogOnUiThreadAsync(owner, license).ConfigureAwait(false);
    }

    private static Task<bool> ShowDialogOnUiThreadAsync(IWin32Window? owner, ILicenseService license)
    {
        if (owner is Control control && control.IsHandleCreated)
        {
            if (control.InvokeRequired)
            {
                return Task.FromResult((bool)control.Invoke(() => ShowDialogCore(owner, license)));
            }

            return Task.FromResult(ShowDialogCore(owner, license));
        }

        // Already on the WinForms UI thread (menu click before awaits, etc.).
        if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA
            && SynchronizationContext.Current is WindowsFormsSynchronizationContext)
        {
            return Task.FromResult(ShowDialogCore(owner, license));
        }

        // Tray / Application.Run is already pumping messages. Rejoin that UI thread —
        // never call ApplicationConfiguration.Initialize again (throws after first HWND).
        if (AsyncOperationManager.SynchronizationContext is WindowsFormsSynchronizationContext ui)
        {
            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            ui.Post(
                _ =>
                {
                    try
                    {
                        tcs.TrySetResult(ShowDialogCore(owner, license));
                    }
                    catch (Exception ex)
                    {
                        tcs.TrySetException(ex);
                    }
                },
                state: null);
            return tcs.Task;
        }

        // Cold CLI path: no WinForms message loop yet. Dedicated STA thread; do not call
        // ApplicationConfiguration.Initialize (caller / main already may have).
        return ShowDialogOnDedicatedStaThreadAsync(owner, license);
    }

    private static Task<bool> ShowDialogOnDedicatedStaThreadAsync(
        IWin32Window? owner,
        ILicenseService license)
    {
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                tcs.TrySetResult(ShowDialogCore(owner, license));
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }
        })
        {
            IsBackground = true,
            Name = "SafeOpen-SubscribeDialog"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return tcs.Task;
    }

    private static bool ShowDialogCore(IWin32Window? owner, ILicenseService license)
    {
        using var form = new SubscriptionRequiredForm(license);
        if (owner is not null)
        {
            form.ShowDialog(owner);
        }
        else
        {
            form.ShowDialog();
        }

        return form.AccessGranted;
    }
}
