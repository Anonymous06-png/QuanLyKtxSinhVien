using Ktx.Controls;

namespace Ktx.TV3;

// Public để App của TV1 có thể nhúng vào Panel hoặc một trang menu.
public sealed class BillingView : UserControl
{
    private readonly BillingBus _bus;
    private readonly ComboBox _room = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
    private readonly TextBox _period = new() { Text = DateTime.Today.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture), PlaceholderText = "yyyy-MM", Width = 195, MaxLength = 7 };
    private readonly CheckBox _debt = new() { Text = "Chỉ hóa đơn còn nợ", Checked = true, AutoSize = true };
    private readonly Label _status = Tv3Theme.Label("Đang tải…",9.5f,false,Tv3Theme.Muted);
    private readonly Label _summary = Tv3Theme.Label("");
    private readonly DataGridView _invoices = Tv3Theme.Grid("Hóa đơn");
    private readonly DataGridView _payments = Tv3Theme.Grid("Danh sách hóa đơn đã thanh toán");
    private readonly DataGridView _revenue = Tv3Theme.Grid("Doanh thu thực thu");
    // Ba tab: mỗi tab có một nút, một nhóm thao tác và một bảng, cùng số thứ tự trong ba danh sách.
    private readonly FlowLayoutPanel _tabRow = new() { Dock = DockStyle.Fill, Margin = Padding.Empty, WrapContents = false };
    private readonly Panel _actionArea = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };
    private readonly Panel _gridArea = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };
    private readonly List<Button> _tabButtons = [];
    private readonly List<Control> _tabActions = [];
    private readonly List<DataGridView> _tabGrids = [];
    private int _tab;
    private readonly List<Button> _buttons = [];
    private List<BillingRoom> _rooms = [];
    private List<MeterRow> _allMeters = [];
    private bool _busy;
    private bool _initialized;
    private List<InvoiceRow> _invoiceRows = [];
    private List<PaymentRow> _paymentRows = [];
    private List<RevenueRow> _revenueRows = [];

    public BillingView(BillingBus bus)
    {
        _bus = bus;
        Dock = DockStyle.Fill;
        Font = Tv3Theme.Face(); BackColor = Tv3Theme.Canvas;
        // Bố cục giống các trang khác: tiêu đề và nút, rồi khung trắng gồm bộ lọc và bảng.
        var root = Tv3Theme.Table(1, 4);
        root.Padding = new Padding(24, 20, 24, 8);
        root.RowStyles.Add(new RowStyle(SizeType.Absolute,60)); root.RowStyles.Add(new RowStyle(SizeType.Absolute,52));
        root.RowStyles.Add(new RowStyle(SizeType.Percent,100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute,43));
        var heading = Tv3Theme.Table(2, 1);
        heading.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); heading.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,560));
        heading.Controls.Add(Tv3Theme.Label("Hóa đơn và thanh toán",18,true),0,0); heading.Controls.Add(_actionArea,1,0);
        heading.Padding = new Padding(0,0,0,17);
        var tabs = Tv3Theme.Table(2, 1);
        tabs.RowStyles.Add(new RowStyle(SizeType.Absolute,40));
        tabs.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,570)); tabs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        _summary.TextAlign = ContentAlignment.MiddleRight;
        tabs.Controls.Add(_tabRow,0,0); tabs.Controls.Add(_summary,1,0);

        _room.AccessibleName = "Lọc phòng"; _period.AccessibleName = "Lọc kỳ hạn hóa đơn yyyy-MM";
        var filter = Tv3Theme.Table(6, 1);
        filter.Padding = new Padding(14,12,14,12);
        filter.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        foreach (int width in new[] { 60, 114, 72, 100, 194 }) filter.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,width));
        filter.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        var periodLabel = Tv3Theme.Label("Kỳ hạn",10,true); periodLabel.Padding = new Padding(12,0,0,0);
        _debt.Anchor = AnchorStyles.Left; _debt.Margin = new Padding(16,0,0,0);
        var reload = Action("Tải / Lọc", () => RunAsync(RefreshAsync), false);
        reload.Anchor = AnchorStyles.Right; reload.Margin = Padding.Empty;
        _room.Margin = _period.Margin = Padding.Empty;
        filter.Controls.Add(Tv3Theme.Label("Phòng",10,true),0,0); filter.Controls.Add(Tv3Theme.Input(_room),1,0);
        filter.Controls.Add(periodLabel,2,0); filter.Controls.Add(Tv3Theme.Input(_period),3,0);
        filter.Controls.Add(_debt,4,0); filter.Controls.Add(reload,5,0);
        _gridArea.TabIndex = 1;
        AddTab("1. Hóa đơn phòng", _invoices,
            Action("Thanh toán hóa đơn", PayAsync, false), Action("Xem / Lưu hóa đơn", ShowInvoiceAsync, false),
            Action("+ Lập hóa đơn", InvoiceAsync));
        AddTab("2. Lịch sử thu tiền", _payments, Action("Xem hóa đơn đã trả", ShowPaidInvoiceAsync, false));
        AddTab("3. Doanh thu", _revenue);
        root.Controls.Add(heading,0,0); root.Controls.Add(tabs,0,1);
        root.Controls.Add(Tv3Theme.Card(filter,64,_gridArea),0,2); root.Controls.Add(_status,0,3); Controls.Add(root);
        SelectTab(0);
        Col(_invoices,"Id","Mã HĐ",70); Col(_invoices,"MaPhong","Phòng",70); Col(_invoices,"Ky","Kỳ hạn",85);
        foreach (var c in new[] { ("TienPhong","Tiền phòng"),("TienDien","Tiền điện"),("TienNuoc","Tiền nước"),
            ("TongTien","Tổng cộng (đ)") }) Col(_invoices,c.Item1,c.Item2,110,true);
        Tv3Theme.Column(_invoices,"TrangThai","Trạng thái",155,DataGridViewContentAlignment.MiddleCenter,bold:true);
        _invoices.CellFormatting += FormatStatus;
        StatusPill.Attach(_invoices,"TrangThai");
        EmptyText.Attach(_invoices,"Không có hóa đơn phù hợp với bộ lọc.");
        EmptyText.Attach(_payments,"Chưa có hóa đơn nào được thanh toán.");
        EmptyText.Attach(_revenue,"Chưa có doanh thu.");
        Col(_payments,"HoaDonId","Mã HĐ",65);
        Col(_payments,"MaPhong","Phòng",70); Col(_payments,"Ky","Kỳ hạn",85);
        Col(_payments,"SoTien","Đã thanh toán (đ)",145,true);
        Col(_payments,"NguoiNop","Người nộp tiền",135);
        Col(_payments,"NgayThu","Ngày thanh toán",175);
        Col(_payments,"NguoiThu","Người thu",130);
        _payments.CellDoubleClick += async (_, e) => { if (e.RowIndex >= 0) await ShowPaidInvoiceAsync(); };
        Col(_revenue,"ThangThu","Tháng thu",150); Col(_revenue,"SoHoaDon","Số hóa đơn",150);
        Col(_revenue,"DoanhThu","Doanh thu thực thu (đ)",220,true);
        Load += async (_, _) => await RunAsync(RefreshAsync);
        VisibleChanged += async (_, _) =>
        {
            if (Visible && IsHandleCreated && _initialized) await RunAsync(RefreshAsync);
        };
    }
    private string Room => _room.SelectedIndex <= 0 ? "" : _room.Text;
    private Button Action(string caption, Func<Task> action, bool primary = true)
    {
        var b = Tv3Theme.Button(caption,primary);
        b.Dock = DockStyle.None; b.AutoSize = true; b.MinimumSize = new Size(0,40);
        b.Padding = new Padding(4,0,4,0); b.Margin = new Padding(0,0,8,0);
        b.Click += async (_, _) => await action(); _buttons.Add(b); return b;
    }
    // Hiện bảng và nút thao tác của tab được chọn, ẩn các tab khác.
    private void SelectTab(int index)
    {
        _tab = index;
        for (int i = 0; i < _tabGrids.Count; i++)
        {
            _tabGrids[i].Visible = _tabActions[i].Visible = i == index;
            Tv3Theme.StyleTab(_tabButtons[i], i == index);
        }
    }
    private async Task OpenTabAsync(int index)
    {
        if (_tab == index) return;
        SelectTab(index);
        UpdateContext();
        if (_initialized) await RunAsync(RefreshAsync);
    }
    // Chọn màu cho cột trạng thái; StatusPill dùng màu này để vẽ nhãn.
    private void FormatStatus(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (Tv3Theme.HighContrast || e.RowIndex < 0 || e.CellStyle is null || _invoices.Columns[e.ColumnIndex].Name != "TrangThai" ||
            _invoices.Rows[e.RowIndex].DataBoundItem is not InvoiceRow row) return;
        e.CellStyle.ForeColor = row.DaThanhToan ? Tv3Theme.Blue : Tv3Theme.Amber;
        e.CellStyle.BackColor = row.DaThanhToan ? Tv3Theme.Sky : Tv3Theme.Cream;
    }
    private void AddTab(string name, DataGridView grid, params Button[] buttons)
    {
        int index = _tabGrids.Count;
        var tab = Tv3Theme.Button(name);
        tab.Dock = DockStyle.None; tab.AutoSize = true; tab.MinimumSize = new Size(0,40);
        tab.Padding = new Padding(4,0,4,0); tab.Margin = new Padding(0,0,8,0);
        tab.Click += async (_, _) => await OpenTabAsync(index);
        _tabRow.Controls.Add(tab);
        // Xếp từ phải sang trái để nút chính nằm sát mép phải như các trang khác.
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty,
            FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        for (int i = buttons.Length - 1; i >= 0; i--)
        {
            buttons[i].Margin = new Padding(i == 0 ? 0 : 8,0,0,0); buttons[i].TabIndex = i;
            actions.Controls.Add(buttons[i]);
        }
        _actionArea.Controls.Add(actions); _gridArea.Controls.Add(grid);
        _tabButtons.Add(tab); _tabActions.Add(actions); _tabGrids.Add(grid);
    }
    private static void Col(DataGridView grid,string property,string caption,int width,bool money = false)
        => Tv3Theme.Column(grid,property,caption,width,
            money ? DataGridViewContentAlignment.MiddleRight : DataGridViewContentAlignment.MiddleLeft,money:money);
    private async Task RunAsync(Func<Task> work)
    {
        if (_busy || IsDisposed) return;
        _busy = true;
        foreach (var b in _buttons) b.Enabled = false;
        _room.Enabled = _period.Enabled = _debt.Enabled = false;
        _status.Text = "Đang xử lý…";
        try { await work(); }
        catch (Exception ex)
        {
            if (!IsDisposed)
            {
                _status.Text = "Thao tác chưa hoàn tất. Chọn Tải / Lọc để kiểm tra dữ liệu.";
                MessageBox.Show(this, ex is ArgumentException or InvalidOperationException ? ex.Message :
                    "Không truy cập được dữ liệu. Kiểm tra kết nối hoặc cấu trúc CSDL.\n" + ex.Message,
                    "Hóa đơn và thanh toán", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        finally
        {
            _busy = false;
            if (!IsDisposed)
            {
                foreach (var b in _buttons) b.Enabled = true;
                _room.Enabled = _period.Enabled = _tab == 0;
                _debt.Enabled = _tab == 0;
            }
        }
    }
    private async Task RefreshAsync()
    {
        // Mỗi tab tải dữ liệu riêng: bộ lọc hóa đơn sai không chặn lịch sử/doanh thu.
        int tab = _tab;
        if (tab == 0)
        {
            string room = Room, period = _period.Text.Trim(); bool debt = _debt.Checked;
            var rooms = await _bus.RoomsAsync();
            if (room.Length > 0 && !rooms.Any(x => x.MaPhong == room)) room = "";
            var invoices = await _bus.InvoicesAsync(room,period,debt);
            var meters = await _bus.MetersAsync();
            if (IsDisposed) return;
            _rooms = rooms; _allMeters = meters; _invoiceRows = invoices;
            _room.Items.Clear(); _room.Items.Add("Tất cả");
            foreach (var item in rooms) _room.Items.Add(item.MaPhong);
            _room.SelectedIndex = Math.Max(0,_room.Items.IndexOf(room));
            _invoices.DataSource = invoices;
        }
        else if (tab == 1)
        {
            var payments = await _bus.PaymentsAsync();
            if (IsDisposed) return;
            _paymentRows = payments; _payments.DataSource = payments;
        }
        else
        {
            var revenue = await _bus.RevenueAsync();
            if (IsDisposed) return;
            _revenueRows = revenue; _revenue.DataSource = revenue;
        }
        _initialized = true;
        UpdateContext();
        // Nếu người dùng chuyển tab lúc truy vấn đang chạy, tải tiếp đúng tab mới.
        if (!IsDisposed && _tab != tab) await RefreshAsync();
    }
    private async Task ReloadAfterWriteAsync(string completed)
    {
        try { await RefreshAsync(); }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            _status.Text = completed + " Dữ liệu đã lưu; bấm Tải / Lọc để cập nhật danh sách.";
            MessageBox.Show(this,completed + "\nDữ liệu đã lưu thành công nhưng chưa tải lại được danh sách.\n" +
                "Không cần thực hiện lại thao tác.\n\n" + ex.Message,"Cập nhật danh sách",MessageBoxButtons.OK,MessageBoxIcon.Information);
        }
    }
    private void UpdateContext()
    {
        if (IsDisposed) return;
        _room.Enabled = _period.Enabled = !_busy && _tab == 0;
        _debt.Visible = _tab == 0;
        _debt.Enabled = !_busy && _tab == 0;
        if (_tab == 1)
        {
            _summary.Text = $"{_paymentRows.Count} hóa đơn đã thanh toán";
            _status.Text = "Mỗi dòng là một hóa đơn đã thanh toán. Hiển thị tất cả phòng và kỳ hạn; mới nhất ở trên.";
        }
        else if (_tab == 2)
        {
            _summary.Text = $"{_revenueRows.Count} tháng có doanh thu thực thu";
            _status.Text = "Báo cáo doanh thu là số tổng hợp; từng giao dịch nằm trong Lịch sử thu tiền.";
        }
        else
        {
            var total = _invoiceRows.Where(x => !x.DaThanhToan).Sum(x => (decimal)x.TongTien);
            _summary.Text = $"{_invoiceRows.Count} hóa đơn theo bộ lọc  •  Còn nợ: {total:N0} đ";
            _status.Text = "Hóa đơn gộp tiền phòng + điện + nước. Chọn một hóa đơn để thu tiền.";
        }
    }
    private async Task InvoiceAsync()
    {
        if (_busy) return;
        using var editor = new RoomInvoiceDialog(_rooms,_allMeters,Room,_period.Text);
        if (editor.ShowDialog(this) != DialogResult.OK) return;
        await RunAsync(async () =>
        {
            await _bus.CreateRoomInvoiceAsync(editor.Room,editor.Period,editor.Electricity,editor.Water,
                editor.Rent,editor.ElectricityRate,editor.WaterRate);
            if (IsDisposed) return;
            _period.Text = editor.Period;
            _room.SelectedIndex = Math.Max(0,_room.Items.IndexOf(editor.Room));
            SelectTab(0);
            await ReloadAfterWriteAsync("Đã lập hóa đơn.");
        });
    }
    private Task ShowInvoiceAsync()
    {
        if (_busy) return Task.CompletedTask;
        if (_invoices.CurrentRow?.DataBoundItem is not InvoiceRow invoice)
        { MessageBox.Show(this,"Chọn một hóa đơn để xem."); return Task.CompletedTask; }
        using var document = new InvoiceDocumentDialog(invoice);
        document.ShowDialog(this);
        return Task.CompletedTask;
    }
    private Task ShowPaidInvoiceAsync() => RunAsync(async () =>
    {
        if (_payments.CurrentRow?.DataBoundItem is not PaymentRow payment)
        { MessageBox.Show(this,"Chọn một hóa đơn đã thanh toán trong bảng."); UpdateContext(); return; }
        var invoices = await _bus.InvoicesAsync(payment.MaPhong,payment.Ky);
        if (IsDisposed) return;
        var invoice = invoices.FirstOrDefault(x => x.Id == payment.HoaDonId);
        if (invoice == null) throw new InvalidOperationException("Không tìm thấy hóa đơn.");
        using var document = new InvoiceDocumentDialog(invoice);
        document.ShowDialog(this);
        UpdateContext();
    });
    private async Task PayAsync()
    {
        if (_busy) return;
        if (_invoices.CurrentRow?.DataBoundItem is not InvoiceRow h)
        { MessageBox.Show(this,"Chọn một hóa đơn để thanh toán."); return; }
        if (h.DaThanhToan) { MessageBox.Show(this,"Hóa đơn này đã thanh toán."); return; }
        using var editor = new PaymentDialog(h);
        if (editor.ShowDialog(this) != DialogResult.OK) return;
        await RunAsync(async () => { await _bus.PayAsync(h.Id,editor.Collector,editor.Payer);
            if (IsDisposed) return;
            SelectTab(1);
            await ReloadAfterWriteAsync("Đã thanh toán hóa đơn."); });
    }
}
