namespace SafeOpen.App;

/// <summary>
/// Placeholder window for milestone 1. Drag-and-drop arrives in milestone 5.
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
            Text = "SafeOpen scaffold\n\n" +
                   "Detect, scan, route, and sort land in later milestones.\n" +
                   "Drag-and-drop UI: milestone 5.",
            Padding = new Padding(16)
        };

        Controls.Add(label);
    }
}
