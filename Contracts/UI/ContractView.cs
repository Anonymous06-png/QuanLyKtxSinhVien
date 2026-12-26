using System.Globalization;
using Ktx.Controls;
using Ktx.Desktop;
using Ktx.Rooms;
using Ktx.Students;

namespace Ktx.Contracts;

internal sealed class ContractView : UserControl
{
    private readonly ContractBus _bus;
    private readonly StudentBus _studentBus;
    private readonly RoomBus _roomBus;
    private readonly TextBox _search = new()
    {
        PlaceholderText = "Nhập mã hoặc họ tên sinh viên",
        AccessibleName = "Tìm hợp đồng theo mã sinh viên hoặc họ tên",
        Anchor = AnchorStyles.Left | AnchorStyles.Right,
        Margin = new Padding(0, 0, 8, 0), MaxLength = 120, TabIndex = 0
    };
    private readonly ComboBox _filter = new()
    {
        AccessibleName = "Lọc trạng thái hợp đồng", DropDownStyle = ComboBoxStyle.DropDownList,
        Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0, 0, 8, 0), TabIndex = 1
    };
    private readonly Button _find = Theme.Button("Tìm");
    private readonly Button _reset = Theme.Button("Tất cả");
    private readonly Button _checkOut = Theme.Button("Trả phòng");
    private readonly Button _checkIn = Theme.Button("+ Nhận phòng", true);
    private readonly Label _status = Theme.Label("", 9.5f, false, Theme.Muted);
    private readonly DataGridView _grid = Theme.Grid("Danh sách hợp đồng");
    private bool _busy;

    public ContractView(ContractBus bus, StudentBus studentBus, RoomBus roomBus)
    {
        _bus = bus;
        _studentBus = studentBus;
        _roomBus = roomBus;
        Font = Theme.Face();
        BackColor = Theme.Canvas;
        // Thứ tự phải khớp enum ContractFilter: All, Active, Ended.
        _filter.Items.AddRange(new object[] { "Tất cả", "Đang ở", "Đã kết thúc" });
        _filter.SelectedIndex = 0;
        var tools = Theme.Table(5, 1);
        tools.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 89));
        tools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 156));
        tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 82));
        tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        _find.TabIndex = 2;
        _reset.TabIndex = 3;
        _reset.Margin = new Padding(8, 0, 0, 0);
        tools.Controls.Add(Theme.Label("Tìm kiếm", 10, true), 0, 0);
        tools.Controls.Add(Theme.Input(_search), 1, 0);
        tools.Controls.Add(Theme.Input(_filter), 2, 0);
        tools.Controls.Add(_find, 3, 0);
        tools.Controls.Add(_reset, 4, 0);

        var center = DataGridViewContentAlignment.MiddleCenter;
        Theme.Column(_grid, nameof(Contract.MaHD), "Mã HĐ", 62, bold: true);
        Theme.Column(_grid, nameof(Contract.MaSV), "Mã SV", 72);
        Theme.Column(_grid, nameof(Contract.HoTen), "Họ và tên", 150);
        Theme.Column(_grid, nameof(Contract.MaPhong), "Phòng", 66);
        Theme.Column(_grid, nameof(Contract.NgayBatDau), "Ngày nhận", 96);
        Theme.Column(_grid, nameof(Contract.NgayKetThuc), "Ngày hết hạn", 104);
        Theme.Column(_grid, nameof(Contract.NgayTraPhong), "Ngày trả", 92);
        Theme.Column(_grid, nameof(Contract.TrangThai), "Trạng thái", 104, center, bold: true);
        EmptyText.Attach(_grid, "Không có hợp đồng phù hợp. Chọn Tất cả để xem toàn bộ.");
        StatusPill.Attach(_grid, nameof(Contract.TrangThai));
        Controls.Add(Theme.Page(Heading(), tools, _grid, _status));

        _find.Click += async (_, _) => await ReloadAsync();
        _reset.Click += async (_, _) => await ShowAllAsync();
        _filter.SelectedIndexChanged += async (_, _) => await ReloadAsync();
        _search.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            await ReloadAsync();
        };
        _checkIn.Click += async (_, _) => await CheckInAsync();
        _checkOut.Click += async (_, _) => await CheckOutAsync();
        _grid.SelectionChanged += (_, _) => _checkOut.Enabled = CanCheckOut;
        _grid.CellFormatting += FormatCell;
        Load += async (_, _) => await ReloadAsync();
        VisibleChanged += async (_, _) => { if (Visible && IsHandleCreated) await ReloadAsync(); };
    }

    private Contract? Selected => _grid.CurrentRow?.DataBoundItem as Contract;

    // Chỉ trả phòng được khi đang chọn một hợp đồng còn hiệu lực.
    private bool CanCheckOut => !_busy && Selected is { ConHieuLuc: true };

    // Giống Theme.Heading, nhưng nút thứ nhất rộng hơn để đủ chữ "Trả phòng".
    private Control Heading()
    {
        var row = (TableLayoutPanel)Theme.Heading("Hợp đồng lưu trú", _checkOut, _checkIn);
        row.ColumnStyles[1].Width = 130;
        return row;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.F)) { _search.Focus(); _search.SelectAll(); return true; }
        if (keyData == (Keys.Control | Keys.N)) { _checkIn.PerformClick(); return true; }
        if (keyData == Keys.F5) { _find.PerformClick(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // Ngày trống trong CSDL là ngày chưa rõ (hợp đồng mẫu cũ), không tự điền ngày thay thế.
    private void FormatCell(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.CellStyle is null ||
            _grid.Rows[e.RowIndex].DataBoundItem is not Contract row) return;
        switch (_grid.Columns[e.ColumnIndex].Name)
        {
            case nameof(Contract.NgayBatDau):
                e.Value = DateText(row.NgayBatDau);
                e.FormattingApplied = true;
                break;
            case nameof(Contract.NgayKetThuc):
                e.Value = DateText(row.NgayKetThuc);
                e.FormattingApplied = true;
                break;
            case nameof(Contract.NgayTraPhong):
                e.Value = row.ConHieuLuc ? "" : DateText(row.NgayTraPhong);
                e.FormattingApplied = true;
                break;
            case nameof(Contract.TrangThai) when !Theme.HighContrast:
                e.CellStyle.ForeColor = e.CellStyle.SelectionForeColor = row.ConHieuLuc ? Theme.Blue : Theme.Muted;
                e.CellStyle.BackColor = e.CellStyle.SelectionBackColor = row.ConHieuLuc ? Theme.Sky : Theme.Gray;
                break;
        }
    }

    internal static string DateText(DateOnly? date) =>
        date?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? "Chưa rõ";

    // BUS chuẩn hóa từ khóa → DAL đọc SQLite → gán kết quả lên lưới.
    private async Task ReloadAsync(string message = "")
    {
        if (_busy || IsDisposed || !Visible) return;
        SetBusy(true);
        _status.Text = "Đang tải danh sách…";
        try
        {
            var data = await _bus.SearchAsync(_search.Text, (ContractFilter)_filter.SelectedIndex);
            if (IsDisposed) return;
            _grid.DataSource = data;
            _status.Text = data.Count == 0 ? "Không có hợp đồng phù hợp. Chọn Tất cả để xem toàn bộ."
                : message.Length > 0 ? message
                : $"{data.Count} hợp đồng, mới nhất ở trên. Chọn một hợp đồng đang ở để trả phòng.";
        }
        catch (Exception)
        {
            if (IsDisposed) return;
            _grid.DataSource = null;
            _status.Text = "Không tải được dữ liệu. Kiểm tra tệp SQLite rồi chọn Tất cả để thử lại.";
        }
        finally { if (!IsDisposed) SetBusy(false); }
    }

    // Bỏ từ khóa và bộ lọc rồi tải lại một lần.
    private async Task ShowAllAsync(string message = "")
    {
        _busy = true; // Không cho SelectedIndexChanged tải thêm lần nữa.
        _search.Clear();
        _filter.SelectedIndex = 0;
        _busy = false;
        await ReloadAsync(message);
    }

    private async Task CheckInAsync()
    {
        if (_busy) return;
        string message = "";
        SetBusy(true);
        try
        {
            // Hộp chọn chỉ gợi ý người và phòng phù hợp. DAL vẫn kiểm tra lại trong transaction.
            var students = (await _studentBus.SearchAsync()).Where(s => s.Phong is null).ToList();
            var rooms = await _roomBus.GetRoomsAsync(RoomFilter.Available);
            if (IsDisposed || !Visible) return;
            if (students.Count == 0 || rooms.Count == 0)
            {
                MessageBox.Show(this, students.Count == 0
                    ? "Mọi sinh viên đều đã có phòng. Hãy thêm sinh viên trước."
                    : "Không còn phòng nào có chỗ trống.", "Chưa thể nhận phòng");
                return;
            }
            using var dialog = new CheckInDialog(_bus, students, rooms);
            if (dialog.ShowDialog(this) == DialogResult.OK) message = dialog.SavedMessage;
        }
        catch (Exception ex) { if (!IsDisposed) Theme.ErrorDialog(this, ex); }
        finally { if (!IsDisposed) SetBusy(false); }
        if (message.Length > 0) await ShowAllAsync(message);
    }

    private async Task CheckOutAsync()
    {
        if (!CanCheckOut || Selected is not Contract contract) return;
        string message = "";
        SetBusy(true);
        try
        {
            var info = await _bus.CheckOutInfoAsync(contract.MaHD);
            if (IsDisposed || !Visible) return;
            using var dialog = new CheckOutDialog(_bus, contract, info);
            if (dialog.ShowDialog(this) == DialogResult.OK)
                message = $"Đã trả phòng {contract.MaPhong} cho {contract.HoTen}.";
        }
        catch (Exception ex) { if (!IsDisposed) Theme.ErrorDialog(this, ex); }
        finally { if (!IsDisposed) SetBusy(false); }
        if (message.Length > 0) await ShowAllAsync(message);
    }

    private void SetBusy(bool value)
    {
        _busy = value;
        _search.ReadOnly = value;
        _filter.Enabled = _find.Enabled = _reset.Enabled = _checkIn.Enabled = !value;
        _checkOut.Enabled = CanCheckOut;
    }
}
