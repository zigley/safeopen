using SafeOpen.App.Sponsorship;
using SafeOpen.Core.Sponsorship;
using SafeOpen.Core.Versioning;

namespace SafeOpen.App.Ui;

/// <summary>
/// Simple About dialog with version and Donate action.
/// </summary>
internal sealed class AboutForm : Form
{
    private readonly Func<string> _getDonateUrl;

    public AboutForm(Func<string>? getDonateUrl = null)
    {
        _getDonateUrl = getDonateUrl ?? (() => DonateUrls.FallbackPayPalDonateUrl);

        Text = "About SafeOpen";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        Width = 420;
        Height = 240;

        var title = new Label
        {
            Left = 16,
            Top = 16,
            Width = 370,
            Height = 28,
            Font = new Font(Font.FontFamily, 12f, FontStyle.Bold),
            Text = "SafeOpen"
        };

        var body = new Label
        {
            Left = 16,
            Top = 52,
            Width = 370,
            Height = 88,
            Text =
                $"Version {SafeOpenVersion.GetDisplayVersion()}\n\n" +
                "Free and open source under the MIT License.\n" +
                "Detect, scan with Microsoft Defender, sort, and open carefully."
        };

        var donate = new Button
        {
            Text = "Donate…",
            Left = 16,
            Top = 160,
            Width = 100
        };
        donate.Click += (_, _) =>
        {
            SponsorConfigClient.OpenUrlInBrowser(_getDonateUrl());
        };

        var ok = new Button
        {
            Text = "OK",
            DialogResult = DialogResult.OK,
            Left = 290,
            Top = 160,
            Width = 95
        };

        AcceptButton = ok;
        Controls.Add(title);
        Controls.Add(body);
        Controls.Add(donate);
        Controls.Add(ok);
    }
}
