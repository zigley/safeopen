using SafeOpen.Core.Conversion;
using SafeOpen.Core.Extensions;

namespace SafeOpen.App.Ui;

/// <summary>
/// Simple target-format picker for Convert when <c>--to</c> is omitted.
/// </summary>
internal sealed class ConvertDialog : Form
{
    private readonly ComboBox _format;
    private readonly CheckBox _keepMetadata;
    private readonly Button _ok;
    private readonly Button _cancel;

    public ConvertDialog(IReadOnlyList<string> outputExtensions)
    {
        Text = "SafeOpen — Convert to…";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        Width = 420;
        Height = 200;

        var label = new Label
        {
            Text = "Convert selected file(s) to:",
            Left = 16,
            Top = 16,
            AutoSize = true
        };

        _format = new ComboBox
        {
            Left = 16,
            Top = 44,
            Width = 370,
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        foreach (var ext in outputExtensions)
        {
            _format.Items.Add("." + ExtensionNormalizer.Normalize(ext));
        }

        if (_format.Items.Count > 0)
        {
            _format.SelectedIndex = 0;
        }

        _keepMetadata = new CheckBox
        {
            Text = "Keep image metadata (EXIF/GPS)",
            Left = 16,
            Top = 80,
            AutoSize = true
        };

        _ok = new Button
        {
            Text = "Convert",
            DialogResult = DialogResult.OK,
            Left = 210,
            Top = 120,
            Width = 85
        };
        _cancel = new Button
        {
            Text = "Cancel",
            DialogResult = DialogResult.Cancel,
            Left = 301,
            Top = 120,
            Width = 85
        };

        AcceptButton = _ok;
        CancelButton = _cancel;
        Controls.Add(label);
        Controls.Add(_format);
        Controls.Add(_keepMetadata);
        Controls.Add(_ok);
        Controls.Add(_cancel);

        _ok.Enabled = _format.Items.Count > 0;
    }

    public string? SelectedExtension =>
        _format.SelectedItem is string s
            ? ExtensionNormalizer.Normalize(s)
            : null;

    public bool KeepMetadata => _keepMetadata.Checked;

    public static (string? Extension, bool KeepMetadata, bool Ok) Prompt(
        IWin32Window? owner,
        IReadOnlyList<string> outputExtensions)
    {
        using var dialog = new ConvertDialog(outputExtensions);
        var result = owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
        if (result != DialogResult.OK)
        {
            return (null, false, false);
        }

        return (dialog.SelectedExtension, dialog.KeepMetadata, true);
    }
}
