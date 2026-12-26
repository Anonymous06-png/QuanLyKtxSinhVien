namespace Ktx.Desktop;

// Hình minh họa: mặt tiền ký túc xá buổi tối, vẽ bằng các hình chữ nhật nên không cần tệp ảnh.
internal sealed class DormPicture : Control
{
    public DormPicture()
    {
        DoubleBuffered = true; // Vẽ vào bộ nhớ trước rồi mới đưa lên màn hình, tránh nhấp nháy.
        ResizeRedraw = true;
        TabStop = false;
        BackColor = Color.FromArgb(20, 39, 60);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        using var wall = new SolidBrush(Color.FromArgb(35, 61, 89));
        using var roof = new SolidBrush(Color.FromArgb(50, 80, 112));
        using var dark = new SolidBrush(Color.FromArgb(24, 46, 70));
        using var light = new SolidBrush(Color.FromArgb(246, 196, 83));

        // Tòa nhà rộng 7 cột cửa sổ, cao 6 tầng. Mỗi ô rộng "cell", nên hình tự co giãn theo khung.
        const int columns = 7, floors = 6;
        int cell = Math.Min(Width / (columns + 2), Height / (floors + 3));
        if (cell < 6) return;
        int left = (Width - columns * cell) / 2, top = Height - (floors + 1) * cell;
        g.FillRectangle(wall, left, top, columns * cell, Height - top);
        g.FillRectangle(roof, left - cell / 4, top - cell / 4, columns * cell + cell / 2, cell / 4);
        for (int floor = 0; floor < floors; floor++)
            for (int column = 0; column < columns; column++)
            {
                bool lit = (floor * 3 + column * 5) % 7 < 3; // Vài phòng sáng đèn, xen kẽ nhau.
                g.FillRectangle(lit ? light : dark, left + column * cell + cell / 4,
                    top + floor * cell + cell / 3, cell / 2, cell / 2);
            }
        g.FillRectangle(light, left + 3 * cell, Height - cell * 3 / 4, cell, cell * 3 / 4); // Cửa chính.
    }
}
