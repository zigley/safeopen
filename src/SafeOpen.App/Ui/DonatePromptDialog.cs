using SafeOpen.App.Sponsorship;
using SafeOpen.Core.Sponsorship;

namespace SafeOpen.App.Ui;

/// <summary>
/// Occasional post-success prompt inviting a PayPal donation.
/// </summary>
internal sealed class DonatePromptDialog : Form
{
    private readonly CheckBox _dontShowAgain;
    private readonly string _donateUrl;

    public DonatePromptDialog(string donateUrl)
    {
        _donateUrl = string.IsNullOrWhiteSpace(donateUrl)
            ? DonateUrls.FallbackPayPalDonateUrl
            : donateUrl;

        Text = "SafeOpen — Support development";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        Width = 460;
        Height = 220;
        Padding = new Padding(12);

        var message = new Label
        {
            Left = 16,
            Top = 16,
            Width = 410,
            Height = 72,
            Text =
                "SafeOpen is free and open source (MIT). If it helps you, please consider supporting " +
                "development with a PayPal donation — it keeps the project going."
        };

        var donate = new Button
        {
            Text = "Donate with PayPal",
            Left = 16,
            Top = 100,
            Width = 160,
            Height = 28
        };
        donate.Click += (_, _) =>
        {
            SponsorConfigClient.OpenUrlInBrowser(_donateUrl);
        };

        _dontShowAgain = new CheckBox
        {
            Text = "Don't show again",
            Left = 16,
            Top = 140,
            AutoSize = true
        };

        var close = new Button
        {
            Text = "Close",
            DialogResult = DialogResult.Cancel,
            Left = 340,
            Top = 136,
            Width = 85
        };

        CancelButton = close;
        Controls.Add(message);
        Controls.Add(donate);
        Controls.Add(_dontShowAgain);
        Controls.Add(close);
    }

    public bool DontShowAgainChecked => _dontShowAgain.Checked;
}
