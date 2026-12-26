namespace Ktx.Controls;

// Nút bo góc. Vẫn là Button nên Click, Tab, Space, Enter hoạt động như nút thường.
internal sealed class RoundButton : Button
{
    private bool _hover;

    public RoundButton()
    {
        DoubleBuffered = true;
        MouseEnter += (_, _) => { _hover = true; Invalidate(); };
        MouseLeave += (_, _) => { _hover = false; Invalidate(); };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? BackColor); // Bốn góc lộ ra màu nền phía sau nút.
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        int radius = LogicalToDeviceUnits(12);
        var corner = new Size(radius, radius);
        var box = new Rectangle(0, 0, Width - 1, Height - 1);

        bool highContrast = SystemInformation.HighContrast;
        var back = !Enabled && !highContrast ? Color.FromArgb(229, 234, 239) :
            _hover && Enabled ? FlatAppearance.MouseOverBackColor : BackColor;
        var fore = Enabled ? ForeColor : highContrast ? SystemColors.GrayText : Color.FromArgb(108, 124, 140);
        using var brush = new SolidBrush(back);
        g.FillRoundedRectangle(brush, box, corner);
        if (FlatAppearance.BorderSize > 0)
        {
            using var pen = new Pen(FlatAppearance.BorderColor);
            g.DrawRoundedRectangle(pen, box, corner);
        }
        if (Focused && ShowFocusCues) // Viền trong cho người dùng bàn phím.
        {
            using var pen = new Pen(fore);
            g.DrawRoundedRectangle(pen, Rectangle.Inflate(box, -3, -3), corner);
        }
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, fore, TextFormatFlags.HorizontalCenter |
            TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
    }
}
