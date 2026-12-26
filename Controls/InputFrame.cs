namespace Ktx.Controls;

// Khung bo góc bọc ngoài một ô nhập (TextBox, ComboBox, DateTimePicker, NumericUpDown),
// để mọi ô cao bằng nút bấm và có cùng kiểu viền. Ô bên trong vẫn là điều khiển WinForms thường.
internal sealed class InputFrame : Panel
{
    private readonly Control _input;
    private readonly Panel _inside = new() { TabIndex = 0 };
    private readonly int _border; // Số pixel viền gốc của ô nhập cần che đi.
    private bool _wrong;

    public InputFrame(Control input)
    {
        _input = input;
        DoubleBuffered = true;
        ResizeRedraw = true;
        Dock = DockStyle.Fill;
        Margin = input.Margin;
        TabIndex = input.TabIndex;
        Cursor = input is TextBox ? Cursors.IBeam : Cursors.Default;

        input.Dock = DockStyle.None;
        input.Anchor = AnchorStyles.Top | AnchorStyles.Left;
        if (input is TextBox box) box.BorderStyle = BorderStyle.None;
        if (input is NumericUpDown number) number.BorderStyle = BorderStyle.None;
        if (input is ComboBox combo)
        {
            combo.FlatStyle = FlatStyle.Flat;
            combo.DrawMode = DrawMode.OwnerDrawFixed;
            combo.DrawItem += DrawChoice;
        }
        _border = input is ComboBox or DateTimePicker ? 2 : 0;
        _inside.Controls.Add(input);
        Controls.Add(_inside);

        input.Enter += (_, _) => Invalidate();
        input.Leave += (_, _) => Invalidate();
        input.EnabledChanged += (_, _) => UpdateColor();
        input.SizeChanged += (_, _) => PerformLayout();
        Click += (_, _) => _input.Focus(); // Bấm vào phần lề cũng là bấm vào ô nhập.
        UpdateColor();
    }

    // Viền đỏ khi ô này nhập sai.
    public void ShowWrong(bool wrong)
    {
        _wrong = wrong;
        Invalidate();
    }

    // Ô bị khóa hoặc chỉ để xem thì có nền xám.
    private void UpdateColor()
    {
        bool viewOnly = _input is TextBox { ReadOnly: true, TabStop: false };
        BackColor = _input.Enabled && !viewOnly ? SystemColors.Window : Color.FromArgb(240, 243, 246);
        if (SystemInformation.HighContrast) BackColor = SystemColors.Window;
        _input.BackColor = _inside.BackColor = BackColor;
        Invalidate();
    }

    // Vẽ một lựa chọn của ComboBox. Phần đang hiện trong ô (ComboBoxEdit) không tô nền xanh,
    // vì khung ngoài đã đổi viền khi ô được chọn.
    private void DrawChoice(object? sender, DrawItemEventArgs e)
    {
        var combo = (ComboBox)sender!;
        bool inBox = e.State.HasFlag(DrawItemState.ComboBoxEdit) && !SystemInformation.HighContrast;
        var color = inBox ? (combo.Enabled ? combo.ForeColor : SystemColors.GrayText) : e.ForeColor;
        if (inBox)
        {
            using var brush = new SolidBrush(BackColor);
            e.Graphics.FillRectangle(brush, e.Bounds);
        }
        else e.DrawBackground();
        if (e.Index >= 0)
            TextRenderer.DrawText(e.Graphics, combo.GetItemText(combo.Items[e.Index]), combo.Font, e.Bounds, color,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    // Đặt ô nhập vào giữa khung theo chiều cao, phần viền gốc nằm ngoài _inside nên không thấy.
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_input is null) return;
        int space = LogicalToDeviceUnits(9);
        int height = Math.Min(Height - 4, _input.Height - 2 * _border);
        int width = Math.Max(1, Width - 2 * space);
        _inside.SetBounds(space, (Height - height) / 2, width, height);
        _input.SetBounds(-_border, -_border, width + 2 * _border, 0,
            BoundsSpecified.Location | BoundsSpecified.Width);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? BackColor);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        int radius = LogicalToDeviceUnits(12);
        var corner = new Size(radius, radius);
        var box = new Rectangle(0, 0, Width - 1, Height - 1);
        var color = SystemInformation.HighContrast ? SystemColors.WindowText :
            _wrong ? Color.FromArgb(190, 50, 45) :
            _input.ContainsFocus ? Color.FromArgb(42, 80, 151) : Color.FromArgb(188, 201, 214);
        using var brush = new SolidBrush(BackColor);
        using var pen = new Pen(color, _wrong || _input.ContainsFocus ? 2 : 1);
        g.FillRoundedRectangle(brush, box, corner);
        g.DrawRoundedRectangle(pen, box, corner);
    }
}
