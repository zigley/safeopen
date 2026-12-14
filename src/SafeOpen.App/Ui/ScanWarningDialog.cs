using SafeOpen.Core.Models;

namespace SafeOpen.App.Ui;

/// <summary>
/// Modal warning for Warn / Block verdicts. Block never offers "Open anyway".
/// </summary>
internal static class ScanWarningDialog
{
    public static DialogResult Show(IWin32Window? owner, ScanResult scan)
    {
        ArgumentNullException.ThrowIfNull(scan);

        var allowOpenAnyway = scan.Verdict == OpenVerdict.Warn;
        var title = scan.Verdict == OpenVerdict.Block
            ? "SafeOpen — blocked"
            : "SafeOpen — warning";

        var reasons = scan.Reasons.Count == 0
            ? "(no details)"
            : string.Join(Environment.NewLine, scan.Reasons.Select(r => "• " + r));

        var text =
            $"""
            Verdict: {scan.Verdict}
            (Scanned by Microsoft Defender on this device. Clean does not mean guaranteed harmless.)

            Reasons:
            {reasons}

            SHA-256:
            {scan.Sha256}

            File:
            {scan.FilePath}
            """;

        using var form = new Form
        {
            Text = title,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterScreen,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = true,
            Width = 560,
            Height = 360,
            Padding = new Padding(12)
        };

        var label = new Label
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            Text = text,
            Font = new Font(FontFamily.GenericMonospace, 9f),
            Padding = new Padding(4)
        };

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.RightToLeft,
            Height = 44,
            Padding = new Padding(0, 8, 0, 0),
            WrapContents = false
        };

        var doNotOpen = new Button
        {
            Text = "Do not open",
            DialogResult = DialogResult.Cancel,
            AutoSize = true,
            Padding = new Padding(12, 4, 12, 4)
        };

        buttons.Controls.Add(doNotOpen);
        form.CancelButton = doNotOpen;
        form.AcceptButton = doNotOpen;

        if (allowOpenAnyway)
        {
            var openAnyway = new Button
            {
                Text = "Open anyway",
                DialogResult = DialogResult.Yes,
                AutoSize = true,
                Padding = new Padding(12, 4, 12, 4)
            };
            buttons.Controls.Add(openAnyway);
        }

        form.Controls.Add(label);
        form.Controls.Add(buttons);

        return owner is null ? form.ShowDialog() : form.ShowDialog(owner);
    }
}
