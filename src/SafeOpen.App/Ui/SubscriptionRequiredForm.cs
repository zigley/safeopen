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
    private readonly Button _subscribeButton;
    private readonly Button _refreshButton;
    private readonly Label _detail;
    private LicenseEvaluation? _lastEvaluation;

    public SubscriptionRequiredForm(ILicenseService? license = null)
    {
        _license = license ?? LicenseServices.Current;

        Text = "SafeOpen — Subscription required";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Width = 460;
        Height = 260;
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
            Height = 36,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(12, 0, 12, 0),
            Text = "Checking license…"
        };

        _detail = new Label
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.TopLeft,
            Padding = new Padding(12, 8, 12, 8),
            Text =
                "SafeOpen Store builds require an active monthly subscription or free trial "
                + "for scanning, opening, and sorting. Billing is through the Microsoft Store."
        };

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 48,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(8)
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

        _subscribeButton = new Button
        {
            Text = "Subscribe",
            AutoSize = true
        };
        _subscribeButton.Click += async (_, _) => await SubscribeAsync();

        buttons.Controls.Add(closeButton);
        buttons.Controls.Add(_refreshButton);
        buttons.Controls.Add(_subscribeButton);

        Controls.Add(_detail);
        Controls.Add(_status);
        Controls.Add(title);
        Controls.Add(buttons);

        CancelButton = closeButton;
        AcceptButton = _subscribeButton;
        Shown += async (_, _) => await RefreshAsync();
    }

    /// <summary>True when the user restored or purchased access during this dialog.</summary>
    public bool AccessGranted { get; private set; }

    public LicenseEvaluation? LastEvaluation => _lastEvaluation;

    private async Task RefreshAsync()
    {
        _refreshButton.Enabled = false;
        _subscribeButton.Enabled = false;
        _status.Text = "Refreshing…";
        try
        {
            var evaluation = await _license.EvaluateAsync().ConfigureAwait(true);
            ApplyEvaluation(evaluation);
        }
        finally
        {
            _refreshButton.Enabled = true;
            _subscribeButton.Enabled = true;
        }
    }

    private async Task SubscribeAsync()
    {
        _subscribeButton.Enabled = false;
        _refreshButton.Enabled = false;
        _status.Text = "Opening Microsoft Store purchase…";
        try
        {
            var result = await _license.RequestPurchaseAsync(Handle).ConfigureAwait(true);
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
            _subscribeButton.Enabled = true;
            _refreshButton.Enabled = true;
        }
    }

    private void ApplyEvaluation(LicenseEvaluation evaluation)
    {
        _lastEvaluation = evaluation;
        _status.Text = evaluation.State.ToString();
        _detail.Text = evaluation.Summary
                       + Environment.NewLine
                       + Environment.NewLine
                       + "Price: nearest Store tier to $2.50/month is typically $2.49 USD "
                       + "(confirm in Partner Center). Free trial length is set on the add-on "
                       + "(Partner Center supports 1 week or 1 month, not 14 days).";

        if (evaluation.AllowsFeatures)
        {
            AccessGranted = true;
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    /// <summary>
    /// Shows the gate when access is denied. Returns true if features may proceed.
    /// </summary>
    public static async Task<bool> EnsureAccessAsync(
        IWin32Window? owner,
        ILicenseService? license = null,
        CancellationToken cancellationToken = default)
    {
        license ??= LicenseServices.Current;
        var evaluation = await license.EvaluateAsync(cancellationToken).ConfigureAwait(true);
        if (evaluation.AllowsFeatures)
        {
            return true;
        }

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
