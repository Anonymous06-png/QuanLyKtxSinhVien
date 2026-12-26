using System.Globalization;
using Ktx.Contracts;
using Ktx.Controls;
using Ktx.Desktop;
using Ktx.TV3;

namespace Ktx.Home;

// Trang chủ: bốn số liệu ở trên, hai danh sách việc cần xử lý ở dưới. Chỉ đọc dữ liệu.
internal sealed class HomeView : UserControl
{
    private const string Note = "Dữ liệu mẫu lưu trên máy. Số chỗ được tính từ hợp đồng còn hiệu lực.";
    private readonly HomeBus _homeBus;
    private readonly ContractBus _contractBus;
    private readonly BillingBus _billingBus;
    private readonly Label _students = Theme.Label("–", 18, true);
    private readonly Label _rooms = Theme.Label("–", 18, true);
    private readonly Label _unpaid = Theme.Label("–", 18, true);
    private readonly Label _revenue = Theme.Label("–", 18, true);
    private readonly DataGridView _ending = Theme.Grid("Hợp đồng sắp hết hạn");
    private readonly DataGridView _debts = Theme.Grid("Phòng còn nợ");
    private readonly Label _status = Theme.Label(Note, 9.5f, false, Theme.Muted);

    // openPage là hàm chuyển trang của MainForm: 1 Sinh viên, 2 Phòng ở, 3 Hợp đồng, 4 Hóa đơn.
    public HomeView(HomeBus homeBus, ContractBus contractBus, BillingBus billingBus, Action<int> openPage)
    {
        _homeBus = homeBus;
        _contractBus = contractBus;
        _billingBus = billingBus;
        Font = Theme.Face();
        BackColor = Theme.Canvas;

        var page = Theme.Table(1, 4);
        page.Padding = new Padding(24, 20, 24, 8);
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 108));
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 43));

        var openStudents = Theme.Button("Mở danh sách sinh viên");
        var openRooms = Theme.Button("Mở danh sách phòng");
        openStudents.Click += (_, _) => openPage(1);
        openRooms.Click += (_, _) => openPage(2);
        var heading = (TableLayoutPanel)Theme.Heading("Trang chủ", openStudents, openRooms);
        heading.ColumnStyles[1].Width = 214;
        heading.ColumnStyles[2].Width = 188;
        page.Controls.Add(heading, 0, 0);

        var stats = Theme.Table(4, 1);
        stats.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        AddStat(stats, 0, "Sinh viên đang ở", _students);
        AddStat(stats, 1, "Phòng còn chỗ", _rooms);
        AddStat(stats, 2, "Hóa đơn chưa thu", _unpaid);
        AddStat(stats, 3, "Doanh thu tháng này", _revenue);
        page.Controls.Add(stats, 0, 1);

        var right = DataGridViewContentAlignment.MiddleRight;
        var center = DataGridViewContentAlignment.MiddleCenter;
        Theme.Column(_ending, nameof(EndingContract.HoTen), "Sinh viên", 130);
        Theme.Column(_ending, nameof(EndingContract.MaPhong), "Phòng", 64);
        Theme.Column(_ending, nameof(EndingContract.NgayKetThuc), "Hết hạn", 92);
        Theme.Column(_ending, nameof(EndingContract.ConLai), "Còn lại", 112, center, bold: true);
        _ending.Columns[nameof(EndingContract.NgayKetThuc)]!.DefaultCellStyle.Format = "dd/MM/yyyy";
        _ending.CellFormatting += FormatDaysLeft;
        StatusPill.Attach(_ending, nameof(EndingContract.ConLai));
        EmptyText.Attach(_ending, $"Không có hợp đồng nào hết hạn trong {ContractBus.EndingSoonDays} ngày tới.\n" +
            "Hợp đồng chưa rõ ngày hết hạn không được tính.");
        Theme.Column(_debts, nameof(DebtRoom.MaPhong), "Phòng", 80, bold: true);
        Theme.Column(_debts, nameof(DebtRoom.SoHoaDon), "Số hóa đơn", 100, center);
        Theme.Column(_debts, nameof(DebtRoom.TongNo), "Còn nợ (đ)", 120, right, money: true);
        EmptyText.Attach(_debts, "Không có phòng nào còn nợ.");

        var openContracts = Theme.Button("Xem hợp đồng");
        var openInvoices = Theme.Button("Xem hóa đơn");
        openContracts.Click += (_, _) => openPage(3);
        openInvoices.Click += (_, _) => openPage(4);
        var lists = Theme.Table(2, 1);
        lists.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        lists.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));
        lists.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
        lists.Controls.Add(ListCard("Hợp đồng sắp hết hạn", openContracts, _ending, new Padding(0, 0, 8, 0)), 0, 0);
        lists.Controls.Add(ListCard("Phòng còn nợ", openInvoices, _debts, new Padding(8, 0, 0, 0)), 1, 0);
        page.Controls.Add(lists, 0, 2);
        page.Controls.Add(_status, 0, 3);
        Controls.Add(page);

        // Mỗi lần mở lại Trang chủ thì đọc lại số liệu.
        VisibleChanged += async (_, _) => { if (Visible) await ReloadAsync(); };
    }

    private static void AddStat(TableLayoutPanel stats, int column, string caption, Label number)
    {
        stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        var card = new RoundPanel
        {
            Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(16, 14, 8, 12),
            Margin = new Padding(column == 0 ? 0 : 6, 0, column == 3 ? 0 : 6, 16)
        };
        var rows = Theme.Table(1, 2);
        rows.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        rows.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        rows.Controls.Add(Theme.Label(caption, 10, false, Theme.Muted), 0, 0);
        rows.Controls.Add(number, 0, 1);
        card.Controls.Add(rows);
        stats.Controls.Add(card, column, 0);
    }

    private static Control ListCard(string title, Button open, DataGridView grid, Padding margin)
    {
        var bar = Theme.Table(2, 1);
        bar.Padding = new Padding(14, 12, 14, 12);
        bar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 136));
        bar.Controls.Add(Theme.Label(title, 12, true), 0, 0);
        bar.Controls.Add(open, 1, 0);
        var card = Theme.Card(bar, 64, grid);
        card.Margin = margin;
        return card;
    }

    // Mỗi số liệu lấy từ đúng Bus quản lý nó, nên luôn khớp với trang tương ứng.
    private async Task ReloadAsync()
    {
        try
        {
            var stats = await _homeBus.GetStatsAsync();
            var ending = await _contractBus.EndingSoonAsync();
            var debts = await _billingBus.DebtRoomsAsync();
            var revenue = await _billingBus.RevenueThisMonthAsync();
            if (IsDisposed) return;
            _students.Text = stats.SinhVienDangO.ToString();
            _rooms.Text = stats.PhongConCho.ToString();
            int unpaid = debts.Sum(d => d.SoHoaDon);
            _unpaid.Text = unpaid.ToString();
            _unpaid.ForeColor = unpaid > 0 ? Theme.Amber : Theme.Ink;
            _revenue.Text = revenue.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")) + " đ";
            _ending.DataSource = ending;
            _debts.DataSource = debts;
            _ending.ClearSelection();
            _debts.ClearSelection();
            _status.Text = Note;
        }
        catch (Exception)
        {
            if (IsDisposed) return;
            _students.Text = _rooms.Text = _unpaid.Text = _revenue.Text = "–";
            _ending.DataSource = _debts.DataSource = null;
            _status.Text = "Không đọc được số liệu. Mở lại Trang chủ để thử lại.";
        }
    }

    private void FormatDaysLeft(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (Theme.HighContrast || e.RowIndex < 0 || e.CellStyle is null ||
            _ending.Columns[e.ColumnIndex].Name != nameof(EndingContract.ConLai) ||
            _ending.Rows[e.RowIndex].DataBoundItem is not EndingContract row) return;
        bool late = row.SoNgay < 0;
        e.CellStyle.ForeColor = late ? Theme.Error : Theme.Amber;
        e.CellStyle.BackColor = late ? Theme.Rose : Theme.Cream;
    }
}
