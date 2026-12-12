namespace SafeOpen.App;

/// <summary>
/// Placeholder window. Drag-and-drop arrives in milestone 5.
/// </summary>
public sealed class MainForm : Form
{
    public MainForm()
    {
        Text = "SafeOpen";
        Width = 420;
        Height = 220;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        AllowDrop = false;

        var label = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Text = "SafeOpen\n\n" +
                   "CLI: SafeOpen.exe [--dry-run] <file>\n" +
                   "Scanning, sorting, and drag-drop arrive in later milestones.",
            Padding = new Padding(16)
        };

        Controls.Add(label);
    }
}
