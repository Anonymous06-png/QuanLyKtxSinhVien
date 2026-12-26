using Ktx.Controls;
using Ktx.Desktop;

namespace Ktx.Rooms;

public sealed class RoomView : UserControl
{
    private readonly RoomBus _bus;
    private readonly Button _rooms = Theme.Button("Phòng");
    private readonly Button _types = Theme.Button("Loại phòng");
    private readonly Button _reload = Theme.Button("Tải lại");
    private readonly Button _edit = Theme.Button("Sửa");
    private readonly Button _add = Theme.Button("+ Thêm phòng", true);
    private readonly Label _filterLabel = Theme.Label("Trạng thái", 10, true);
    private readonly ComboBox _filter = new()
    {
        AccessibleName = "Lọc trạng thái phòng", DropDownStyle = ComboBoxStyle.DropDownList,
        Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0, 0, 12, 0)
    };
    private readonly InputFrame _filterFrame;
    private readonly Label _status = Theme.Label("", 9.5f, false, Theme.Muted);
    private readonly DataGridView _grid = Theme.Grid("Danh sách phòng");
    private bool _typeMode, _busy;

    public RoomView(RoomBus bus)
    {
        _bus = bus;
        BackColor = Theme.Canvas;
        Font = Theme.Face();
        _filter.Items.AddRange(new object[] { "Tất cả phòng", "Còn chỗ", "Đã đầy", "Bảo trì" });
        _filter.SelectedIndex = 0;
        var tools = Theme.Table(6, 1);
        tools.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 94));
        tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 129));
        tools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 87));
        tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 157));
        tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 89));
        _filterFrame = Theme.Input(_filter);
        _types.Margin = new Padding(8, 0, 0, 0);
        _rooms.TabIndex = 0;
        _types.TabIndex = 1;
        _filterFrame.TabIndex = 2;
        _reload.TabIndex = 3;
        tools.Controls.Add(_rooms, 0, 0);
        tools.Controls.Add(_types, 1, 0);
        tools.Controls.Add(_filterLabel, 3, 0);
        tools.Controls.Add(_filterFrame, 4, 0);
        tools.Controls.Add(_reload, 5, 0);
        Controls.Add(Theme.Page(Theme.Heading("Phòng và loại phòng", _edit, _add), tools, _grid, _status));
        SetColumns();
        EmptyText.Attach(_grid, "Không có dữ liệu phù hợp.");
        StatusPill.Attach(_grid, nameof(RoomRow.TenTrangThai));

        _rooms.Click += async (_, _) => await SwitchModeAsync(false);
        _types.Click += async (_, _) => await SwitchModeAsync(true);
        _filter.SelectedIndexChanged += async (_, _) => await ReloadAsync();
        _reload.Click += async (_, _) => await ReloadAsync();
        _add.Click += async (_, _) => await EditAsync(false);
        _edit.Click += async (_, _) => await EditAsync(true);
        _grid.CellDoubleClick += async (_, e) => { if (e.RowIndex >= 0) await EditAsync(true); };
        _grid.SelectionChanged += (_, _) => _edit.Enabled = !_busy && _grid.CurrentRow != null;
        _grid.CellFormatting += FormatStatus;
        Load += async (_, _) => await ReloadAsync();
        VisibleChanged += async (_, _) => { if (Visible && IsHandleCreated) await ReloadAsync(); };
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.N)) { _add.PerformClick(); return true; }
        if (keyData == Keys.F5) { _reload.PerformClick(); return true; }
        if (keyData == Keys.F2 || (keyData == Keys.Enter && _grid.Focused))
        { _edit.PerformClick(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private async Task SwitchModeAsync(bool types)
    {
        if (_busy || _typeMode == types) return;
        _typeMode = types;
        SetColumns();
        await ReloadAsync();
    }

    private void SetColumns()
    {
        _grid.DataSource = null;
        _grid.Columns.Clear();
        _grid.AccessibleName = _typeMode ? "Danh sách loại phòng" : "Danh sách phòng";
        _add.Text = _typeMode ? "+ Thêm loại phòng" : "+ Thêm phòng";
        _filterLabel.Visible = _filterFrame.Visible = !_typeMode;
        Theme.StyleTab(_rooms, !_typeMode);
        Theme.StyleTab(_types, _typeMode);
        var center = DataGridViewContentAlignment.MiddleCenter;
        var right = DataGridViewContentAlignment.MiddleRight;
        if (_typeMode)
        {
            Theme.Column(_grid, nameof(RoomType.MaLoai), "Mã loại", 105, bold: true);
            Theme.Column(_grid, nameof(RoomType.TenLoai), "Tên loại phòng", 220);
            Theme.Column(_grid, nameof(RoomType.SucChua), "Sức chứa", 110, center);
            Theme.Column(_grid, nameof(RoomType.GiaThue), "Giá thuê (đ)", 138, right, money: true);
        }
        else
        {
            Theme.Column(_grid, nameof(RoomRow.MaPhong), "Phòng", 80, bold: true);
            Theme.Column(_grid, nameof(RoomRow.TenLoai), "Loại phòng", 156);
            Theme.Column(_grid, nameof(RoomRow.GiaThue), "Giá thuê (đ)", 114, right, money: true);
            Theme.Column(_grid, nameof(RoomRow.SucChua), "Sức chứa", 93, center);
            Theme.Column(_grid, nameof(RoomRow.DangO), "Đang ở", 81, center);
            Theme.Column(_grid, nameof(RoomRow.ChoCoTheNhan), "Có thể nhận", 119, center);
            Theme.Column(_grid, nameof(RoomRow.TenTrangThai), "Trạng thái", 118, center, bold: true);
        }
    }

    // Luôn hiển thị nhãn chữ; màu chỉ hỗ trợ đọc nhanh, không thay thế nội dung.
    private void FormatStatus(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (Theme.HighContrast || _typeMode || e.RowIndex < 0 || e.ColumnIndex < 0 ||
            _grid.Columns[e.ColumnIndex].Name != nameof(RoomRow.TenTrangThai) || e.CellStyle is null) return;
        if (_grid.Rows[e.RowIndex].DataBoundItem is not RoomRow row) return;
        var (text, background) = row.TrangThai switch
        {
            RoomFilter.Available => (Theme.Blue, Theme.Sky),
            RoomFilter.Maintenance => (Theme.Amber, Theme.Cream),
            _ => (Theme.Muted, Theme.Gray)
        };
        e.CellStyle.ForeColor = e.CellStyle.SelectionForeColor = text;
        e.CellStyle.BackColor = e.CellStyle.SelectionBackColor = background;
    }

    // Nút Tải lại → BUS lấy danh sách và lọc → DAL đọc SQLite → gán kết quả lên lưới.
    private async Task ReloadAsync(string? selectedCode = null)
    {
        if (_busy || IsDisposed || !Visible) return;
        SetBusy(true);
        _status.Text = "Đang tải dữ liệu…";
        try
        {
            var filter = (RoomFilter)_filter.SelectedIndex;
            object data = _typeMode ? await _bus.GetTypesAsync() : await _bus.GetRoomsAsync(filter);
            if (IsDisposed) return;
            _grid.DataSource = data;
            if (selectedCode != null)
            {
                foreach (DataGridViewRow row in _grid.Rows)
                {
                    if (!Equals(row.Cells[0].Value, selectedCode)) continue;
                    _grid.CurrentCell = row.Cells[0];
                    break;
                }
            }
            _status.Text = _grid.RowCount == 0 ? "Không có dữ liệu phù hợp."
                : _typeMode ? "Đổi giá hoặc sức chứa sẽ áp dụng cho mọi phòng thuộc loại này."
                : "Chỉ tính hợp đồng còn hiệu lực. Phòng bảo trì không nhận thêm sinh viên.";
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            _grid.DataSource = null;
            _status.Text = "Tải thất bại. Hãy thử lại.";
            Theme.ErrorDialog(this, ex);
        }
        finally { if (!IsDisposed) SetBusy(false); }
    }

    private async Task EditAsync(bool editing)
    {
        if (_busy || (editing && _grid.CurrentRow is null)) return;
        string? code = null;
        SetBusy(true);
        try
        {
            var current = editing ? _grid.CurrentRow?.DataBoundItem : null;
            if (_typeMode)
            {
                using var dialog = RoomEditor.ForType(_bus, current as RoomType);
                if (dialog.ShowDialog(this) == DialogResult.OK) code = dialog.SavedCode;
            }
            else
            {
                var types = await _bus.GetTypesAsync();
                if (IsDisposed || !Visible) return;
                if (types.Count == 0)
                {
                    MessageBox.Show(this, "Hãy thêm một loại phòng trước.", "Chưa có loại phòng");
                    return;
                }
                using var dialog = RoomEditor.ForRoom(_bus, types, current as RoomRow);
                if (dialog.ShowDialog(this) == DialogResult.OK) code = dialog.SavedCode;
                if (code != null) _filter.SelectedIndex = 0;
            }
        }
        catch (Exception ex) { if (!IsDisposed) Theme.ErrorDialog(this, ex); }
        finally { if (!IsDisposed) SetBusy(false); }
        if (code != null) await ReloadAsync(code);
    }

    private void SetBusy(bool value)
    {
        _busy = value;
        _rooms.Enabled = _types.Enabled = _filter.Enabled = _reload.Enabled = _add.Enabled = !value;
        _edit.Enabled = !value && _grid.CurrentRow != null;
    }
}

