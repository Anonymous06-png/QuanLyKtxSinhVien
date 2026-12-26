using System.ComponentModel;
using Ktx.Contracts;
using Ktx.Home;
using Ktx.Students;
using Ktx.Rooms;
using Ktx.TV3;

namespace Ktx.Desktop;

internal sealed class MainForm : Form
{
    private const string Title = "QUẢN LÝ KTX SINH VIÊN";
    private readonly TableLayoutPanel _layout = Theme.Table(2, 1);
    private readonly Panel _content = new() { Dock = DockStyle.Fill, Margin = Padding.Empty, TabIndex = 1 };
    private readonly Label _state = Theme.Label("Đang mở dữ liệu…", 9.5f, false, Theme.Muted);
    private readonly Label _brand = Theme.Label("Ký túc xá", 15, true, Theme.HighContrast ? Theme.Ink : Color.White);
    private readonly Label _navCaption = Theme.Label("DANH MỤC", 9, true, Theme.HighContrast ? Theme.Ink : Color.FromArgb(173, 199, 219));
    private readonly ToolTip _tips = new();
    private readonly NavButton[] _nav =
    [
        new("Trang chủ", Symbol.Home), new("Sinh viên", Symbol.Student), new("Phòng ở", Symbol.Room),
        new("Hợp đồng", Symbol.Contract), new("Hóa đơn", Symbol.Invoice)
    ];
    private readonly HomeBus _homeBus;
    private readonly Label _studentCount = Theme.Label("–", 20, true, Theme.Teal);
    private readonly Label _roomCount = Theme.Label("–", 20, true, Theme.Blue);
    private readonly Label _homeNote = Theme.Label(HomeNote, 9.5f, false, Theme.Muted);
    private const string HomeNote = "Dữ liệu mẫu lưu trên máy. Số chỗ được tính từ hợp đồng còn hiệu lực.";
    private readonly Control[] _pages;

    public MainForm(Func<Task> initialize, StudentBus studentBus,
        RoomBus roomBus, ContractBus contractBus, BillingBus billingBus, HomeBus homeBus)
    {
        _homeBus = homeBus;
        SuspendLayout();
        Text = Title;
        Font = Theme.Face();
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Canvas;
        ForeColor = Theme.Ink;
        ClientSize = new Size(1170, 702);
        MinimumSize = new Size(755, 478);

        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 192));
        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _layout.Controls.Add(Sidebar(), 0, 0);
        var workspace = Theme.Table(1, 2);
        workspace.TabIndex = 1;
        workspace.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        workspace.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var header = Theme.Table(2, 1);
        header.BackColor = Theme.Surface;
        header.Padding = new Padding(24, 0, 24, 0);
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 200));
        header.Controls.Add(Theme.Label(Title, 12, true), 0, 0);
        _state.TextAlign = ContentAlignment.MiddleRight;
        header.Controls.Add(_state, 1, 0);
        workspace.Controls.Add(header, 0, 0);
        workspace.Controls.Add(_content, 0, 1);
        _layout.Controls.Add(workspace, 1, 0);
        Controls.Add(_layout);

        // Tạo các trang một lần, giữ bộ lọc khi chuyển qua lại.
        _pages = [Home(), new StudentView(studentBus), new RoomView(roomBus),
            new ContractView(contractBus, studentBus, roomBus), new BillingView(billingBus)];
        foreach (var page in _pages)
        {
            page.Dock = DockStyle.Fill;
            page.Visible = false;
            _content.Controls.Add(page);
        }
        Resize += (_, _) => Adapt();
        DpiChanged += (_, _) => Adapt();
        ResumeLayout(true);
        Shown += async (_, _) =>
        {
            var area = Screen.FromControl(this).WorkingArea;
            if (Width > area.Width || Height > area.Height)
            {
                Bounds = new Rectangle(area.Left, area.Top, Math.Min(Width, area.Width), Math.Min(Height, area.Height));
                WindowState = FormWindowState.Maximized;
            }
            Adapt();
            try
            {
                await initialize();
                if (IsDisposed) return;
                _state.Text = "Dữ liệu mẫu  ·  SQLite";
                foreach (var b in _nav) b.Enabled = true;
                ShowPage(0);
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                MessageBox.Show(this, "Không mở được dữ liệu mẫu. Không có dữ liệu nào bị đặt lại.\n\n" + ex.Message,
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
            }
        };
    }

    private Control Sidebar()
    {
        var side = Theme.Table(1, _nav.Length + 3);
        side.TabIndex = 0;
        side.BackColor = Theme.Navy;
        side.Padding = new Padding(10, 8, 10, 12);
        side.RowStyles.Add(new RowStyle(SizeType.Absolute, 69));
        side.RowStyles.Add(new RowStyle(SizeType.Absolute, 45));
        foreach (var _ in _nav)
            side.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        side.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var brand = Theme.Table(2, 1);
        brand.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 49));
        brand.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var mark = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        mark.Paint += (_, e) =>
        {
            int n = mark.LogicalToDeviceUnits(29);
            Symbols.Draw(e.Graphics, Symbol.Building,
                Theme.HighContrast ? Theme.Ink : Color.FromArgb(111, 225, 203),
                new Rectangle((mark.Width - n) / 2, (mark.Height - n) / 2, n, n));
        };
        brand.Controls.Add(mark, 0, 0);
        brand.Controls.Add(_brand, 1, 0);
        side.Controls.Add(brand, 0, 0);
        _navCaption.Padding = new Padding(14, 0, 0, 0);
        side.Controls.Add(_navCaption, 0, 1);
        for (int i = 0; i < _nav.Length; i++)
        {
            int page = i;
            var button = _nav[i];
            button.Enabled = false;
            button.TabIndex = i;
            button.Click += (_, _) => ShowPage(page);
            _tips.SetToolTip(button, $"{button.AccessibleName}   ·   Alt+{page + 1}");
            side.Controls.Add(button, 0, i + 2);
        }
        return side;
    }

    private void Adapt()
    {
        bool compact = ClientSize.Width < LogicalToDeviceUnits(1050);
        _layout.ColumnStyles[0].Width = LogicalToDeviceUnits(compact ? 70 : 192);
        _brand.Visible = _navCaption.Visible = !compact;
        foreach (var button in _nav) { button.Compact = compact; button.Invalidate(); }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_nav[0].Enabled && keyData is (Keys.Alt | Keys.D1) or (Keys.Alt | Keys.D2) or (Keys.Alt | Keys.D3) or (Keys.Alt | Keys.D4)
            or (Keys.Alt | Keys.D5))
        {
            ShowPage((int)(keyData & Keys.KeyCode) - (int)Keys.D1);
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void ShowPage(int index)
    {
        _content.SuspendLayout();
        for (int i = 0; i < _nav.Length; i++)
        {
            _nav[i].SelectedPage = i == index;
            _nav[i].Invalidate();
            _pages[i].Visible = i == index;
        }
        _pages[index].BringToFront();
        _content.ResumeLayout(true);
        _pages[index].SelectNextControl(null, true, true, true, true);
    }

    private Control Home()
    {
        var home = Theme.Table(1, 4);
        home.Padding = new Padding(24, 18, 24, 12);
        home.RowStyles.Add(new RowStyle(SizeType.Absolute, 53));
        home.RowStyles.Add(new RowStyle(SizeType.Absolute, 70));
        home.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        home.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        home.Controls.Add(Theme.Label("Trang chủ", 18, true), 0, 0);
        var stats = Theme.Table(2, 1);
        stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        stats.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        stats.Controls.Add(Stat(_studentCount, "sinh viên đang ở", new Padding(0, 0, 9, 6)), 0, 0);
        stats.Controls.Add(Stat(_roomCount, "phòng còn chỗ", new Padding(9, 0, 0, 6)), 1, 0);
        home.Controls.Add(stats, 0, 1);
        var cards = Theme.Table(2, 1);
        cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        cards.Controls.Add(Card(1, "Sinh viên", "Tra cứu theo mã, họ tên và xem phòng đang ở. Thêm hoặc sửa hồ sơ sinh viên.",
            "Mở danh sách sinh viên"), 0, 0);
        cards.Controls.Add(Card(2, "Phòng và loại phòng", "Xem phòng còn chỗ, đã đầy hoặc bảo trì. Cập nhật giá thuê và sức chứa.",
            "Mở danh sách phòng"), 1, 0);
        home.Controls.Add(cards, 0, 2);
        home.Controls.Add(_homeNote, 0, 3);
        // Trang chỉ hiện sau khi khởi tạo CSDL xong; mỗi lần mở lại thì đếm lại.
        home.VisibleChanged += async (_, _) => { if (home.Visible) await LoadStatsAsync(); };
        return home;
    }

    private static Control Stat(Label number, string caption, Padding margin)
    {
        var tile = Theme.Table(2, 1);
        tile.BackColor = Theme.Surface;
        tile.Margin = margin;
        tile.Padding = new Padding(20, 0, 20, 0);
        tile.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80));
        tile.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        tile.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        tile.Controls.Add(number, 0, 0);
        tile.Controls.Add(Theme.Label(caption, 11, true), 1, 0);
        return tile;
    }

    private async Task LoadStatsAsync()
    {
        try
        {
            var stats = await _homeBus.GetStatsAsync();
            if (IsDisposed) return;
            _studentCount.Text = stats.SinhVienDangO.ToString();
            _roomCount.Text = stats.PhongConCho.ToString();
            _homeNote.Text = HomeNote;
        }
        catch (Exception)
        {
            if (IsDisposed) return;
            _studentCount.Text = _roomCount.Text = "–";
            _homeNote.Text = "Không đọc được số liệu. Mở lại Trang chủ để thử lại.";
        }
    }

    private Control Card(int page, string title, string details, string action)
    {
        var card = Theme.Table(1, 4);
        card.BackColor = Theme.Surface;
        card.TabIndex = page - 1;
        card.Margin = page == 1 ? new Padding(0, 6, 9, 5) : new Padding(9, 6, 0, 5);
        card.Padding = new Padding(20, 12, 20, 18);
        card.RowStyles.Add(new RowStyle(SizeType.Percent, 52));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 41));
        card.RowStyles.Add(new RowStyle(SizeType.Percent, 48));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        var symbol = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        symbol.Resize += (_, _) => symbol.Invalidate();
        symbol.Paint += (_, e) =>
        {
            int diameter = Math.Min(symbol.Height - 3, symbol.LogicalToDeviceUnits(68));
            if (diameter < 12) return;
            int y = (symbol.Height - diameter) / 2;
            using var brush = new SolidBrush(page == 1 ? Theme.Tint : Theme.Sky);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.FillEllipse(brush, 0, y, diameter, diameter);
            int inset = diameter / 4;
            Symbols.Draw(e.Graphics, page == 1 ? Symbol.Student : Symbol.Room,
                page == 1 ? (Theme.HighContrast ? Theme.Ink : Theme.Teal) : Theme.Blue,
                new Rectangle(inset, y + inset, diameter - 2 * inset, diameter - 2 * inset));
        };
        card.Controls.Add(symbol, 0, 0);
        card.Controls.Add(Theme.Label(title, 15, true), 0, 1);
        var copy = Theme.Label(details, 10, false, Theme.Muted);
        copy.TextAlign = ContentAlignment.TopLeft;
        copy.Padding = new Padding(0, 3, 0, 0);
        card.Controls.Add(copy, 0, 2);
        var button = Theme.Button(action, true);
        button.Click += (_, _) => ShowPage(page);
        card.Controls.Add(button, 0, 3);
        return card;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _tips.Dispose();
        base.Dispose(disposing);
    }
}

// Nút WinForms thực, giữ Tab / Space / Enter và tên đọc màn hình khi thu gọn.
internal sealed class NavButton : Button
{
    private readonly Symbol _symbol;
    private bool _hover;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool Compact { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool SelectedPage { get; set; }

    public NavButton(string text, Symbol symbol)
    {
        _symbol = symbol;
        AccessibleName = Text = text;
        Font = Theme.Face(10.5f, true);
        Margin = new Padding(0, 3, 0, 3);
        Dock = DockStyle.Fill;
        Cursor = Cursors.Hand;
        FlatStyle = FlatStyle.Flat;
        DoubleBuffered = true;
        MouseEnter += (_, _) => { _hover = true; Invalidate(); };
        MouseLeave += (_, _) => { _hover = false; Invalidate(); };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var bg = SelectedPage ? Theme.Teal :
            _hover && !Theme.HighContrast ? Color.FromArgb(41, 64, 88) : Theme.Navy;
        var fg = SelectedPage ? Theme.OnTeal :
            Theme.HighContrast ? Theme.Ink : Color.FromArgb(221, 233, 244);
        if (!Enabled) fg = Theme.HighContrast ? Theme.Ink : Color.FromArgb(159, 181, 200);
        e.Graphics.Clear(bg);
        int size = LogicalToDeviceUnits(21);
        int x = Compact ? (Width - size) / 2 : LogicalToDeviceUnits(14);
        Symbols.Draw(e.Graphics, _symbol, fg, new Rectangle(x, (Height - size) / 2, size, size));
        if (!Compact)
        {
            int left = LogicalToDeviceUnits(48);
            TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(left, 0, Width - left, Height),
                fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
        if (SelectedPage)
        {
            using var accent = new SolidBrush(fg);
            e.Graphics.FillRectangle(accent, 0, 0, LogicalToDeviceUnits(3), Height);
        }
        if (Focused && ShowFocusCues)
            ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -4, -4), fg, bg);
    }
}
