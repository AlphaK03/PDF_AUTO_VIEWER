using System.Drawing.Drawing2D;

namespace PdfAutoViewer.UI;

/// <summary>Compact language selector with standard checkbox keyboard semantics.</summary>
internal sealed class InterfaceLanguageSwitch : CheckBox
{
    private bool _hovered;

    public InterfaceLanguageSwitch()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
    }

    protected override void OnCheckedChanged(EventArgs e)
    {
        base.OnCheckedChanged(e);
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hovered = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hovered = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.Clear(BackColor);
        float scale = DeviceDpi / 96f;
        var track = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        using var trackPath = Rounded(track, 8 * scale);
        using var trackBrush = new SolidBrush(Color.FromArgb(229, 234, 241));
        using var border = new Pen(_hovered ? Color.FromArgb(160, 181, 209) : Color.FromArgb(213, 221, 232));
        graphics.FillPath(trackBrush, trackPath);
        graphics.DrawPath(border, trackPath);

        float inset = 3 * scale;
        float half = Width / 2f;
        var selected = new RectangleF(Checked ? half : inset, inset,
            half - inset, Height - 2 * inset);
        using var selectedPath = Rounded(selected, 5 * scale);
        using var selectedBrush = new SolidBrush(Color.White);
        graphics.FillPath(selectedBrush, selectedPath);

        var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
        var active = Enabled ? Color.FromArgb(30, 90, 160) : SystemColors.GrayText;
        var inactive = Enabled ? Color.FromArgb(111, 123, 140) : SystemColors.GrayText;
        TextRenderer.DrawText(graphics, "ES", Font, new Rectangle(0, 0, Width / 2, Height),
            Checked ? inactive : active, flags);
        TextRenderer.DrawText(graphics, "EN", Font, new Rectangle(Width / 2, 0, Width - Width / 2, Height),
            Checked ? active : inactive, flags);

        if (Focused && ShowFocusCues)
            ControlPaint.DrawFocusRectangle(graphics, Rectangle.Round(selected), active, Color.White);
    }

    private static GraphicsPath Rounded(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        float diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}
