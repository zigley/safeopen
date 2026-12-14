using SafeOpen.App.Sponsorship;
using SafeOpen.Core.Sponsorship;

namespace SafeOpen.App.Ui;

/// <summary>
/// Compact 320×60 sponsor/affiliate spot with FTC disclosure label.
/// </summary>
internal sealed class SponsorSpotControl : UserControl
{
    private readonly Label _disclosure;
    private readonly Label _text;
    private readonly PictureBox _image;
    private string? _linkUrl;

    public SponsorSpotControl()
    {
        Width = 320;
        Height = 60;
        Visible = false;
        Cursor = Cursors.Hand;
        BorderStyle = BorderStyle.FixedSingle;

        _disclosure = new Label
        {
            AutoSize = false,
            Left = 4,
            Top = 2,
            Width = 250,
            Height = 16,
            Font = new Font(Font.FontFamily, 7.5f, FontStyle.Regular),
            ForeColor = SystemColors.GrayText,
            Text = "Sponsored"
        };

        _text = new Label
        {
            AutoSize = false,
            Left = 4,
            Top = 18,
            Width = 250,
            Height = 38,
            Text = string.Empty
        };

        _image = new PictureBox
        {
            Left = 258,
            Top = 4,
            Width = 54,
            Height = 50,
            SizeMode = PictureBoxSizeMode.Zoom,
            Visible = false
        };

        Controls.Add(_disclosure);
        Controls.Add(_text);
        Controls.Add(_image);

        Click += OnActivate;
        _disclosure.Click += OnActivate;
        _text.Click += OnActivate;
        _image.Click += OnActivate;
    }

    public void Apply(SponsorSpot? spot, Image? image)
    {
        if (spot is null
            || !HttpsUrlValidator.TryValidateHttpsUrl(spot.LinkUrl, out _, out _))
        {
            _linkUrl = null;
            _text.Text = string.Empty;
            _disclosure.Text = string.Empty;
            ClearImage();
            Visible = false;
            return;
        }

        _linkUrl = spot.LinkUrl.Trim();
        _disclosure.Text = string.IsNullOrWhiteSpace(spot.Label) ? "Sponsored" : spot.Label;
        _text.Text = spot.Text ?? string.Empty;

        if (image is not null)
        {
            // Copy into a Bitmap so we never keep a GDI+ image bound to a disposed stream.
            var previous = _image.Image;
            _image.Image = new Bitmap(image);
            previous?.Dispose();
            _image.Visible = true;
            _text.Width = 250;
        }
        else
        {
            ClearImage();
            _text.Width = 308;
        }

        Visible = true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            ClearImage();
        }

        base.Dispose(disposing);
    }

    private void ClearImage()
    {
        var previous = _image.Image;
        _image.Image = null;
        previous?.Dispose();
        _image.Visible = false;
    }

    private void OnActivate(object? sender, EventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(_linkUrl))
        {
            SponsorConfigClient.OpenUrlInBrowser(_linkUrl);
        }
    }
}
