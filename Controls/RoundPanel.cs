namespace Ktx.Controls;

// Khung trắng bo góc chứa bộ lọc, bảng và các thẻ trên Trang chủ.
internal sealed class RoundPanel : Panel
{
    public RoundPanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? BackColor);
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        int radius = LogicalToDeviceUnits(14);
        using var brush = new SolidBrush(BackColor);
        e.Graphics.FillRoundedRectangle(brush, new Rectangle(0, 0, Width - 1, Height - 1), new Size(radius, radius));
    }
}
