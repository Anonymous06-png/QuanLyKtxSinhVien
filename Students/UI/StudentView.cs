using Ktx.Controls;
using Ktx.Desktop;

namespace Ktx.Students;

internal sealed class StudentView : UserControl
{
    private readonly StudentBus _bus;
    private readonly TextBox _search = new()
    {
        PlaceholderText = "Nhập mã hoặc họ tên, có thể gõ không dấu",
        AccessibleName = "Tìm theo mã sinh viên hoặc họ tên", Anchor = AnchorStyles.Left | AnchorStyles.Right,
        Margin = new Padding(0, 0, 8, 0), MaxLength = 120, TabIndex = 0
    };
    private readonly Button _find = Theme.Button("Tìm");
    private readonly Button _reset = Theme.Button("Tất cả");
    private readonly Button _edit = Theme.Button("Sửa");
    private readonly Button _add = Theme.Button("+ Thêm sinh viên", true);
    private readonly Label _status = Theme.Label("", 9.5f, false, Theme.Muted);
    private readonly DataGridView _grid = Theme.Grid("Danh sách sinh viên");
    private bool _busy;

    public StudentView(StudentBus bus)
    {
        _bus = bus;
        Font = Theme.Face();
        BackColor = Theme.Canvas;
        var tools = Theme.Table(4, 1);
        tools.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 89));
        tools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 82));
        tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        _find.TabIndex = 1;
        _reset.TabIndex = 2;
        _reset.Margin = new Padding(8, 0, 0, 0);
        tools.Controls.Add(Theme.Label("Tìm kiếm", 10, true), 0, 0);
        tools.Controls.Add(Theme.Input(_search), 1, 0);
        tools.Controls.Add(_find, 2, 0);
        tools.Controls.Add(_reset, 3, 0);
        Theme.Column(_grid, nameof(Student.MaSV), "Mã sinh viên", 125, bold: true);
        Theme.Column(_grid, nameof(Student.HoTen), "Họ và tên", 228);
        Theme.Column(_grid, nameof(Student.Lop), "Lớp", 100);
        Theme.Column(_grid, nameof(Student.PhongHienThi), "Phòng đang ở", 139);
        EmptyText.Attach(_grid, "Không tìm thấy sinh viên. Chọn Tất cả để xem toàn bộ.");
        Controls.Add(Theme.Page(Theme.Heading("Sinh viên", _edit, _add), tools, _grid, _status));

        _find.Click += async (_, _) => await ReloadAsync();
        _reset.Click += async (_, _) => { _search.Clear(); await ReloadAsync(); };
        _search.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            await ReloadAsync();
        };
        _add.Click += async (_, _) => await EditAsync(null);
        _edit.Click += async (_, _) => { if (Selected is Student row) await EditAsync(row); };
        _grid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0 && Selected is Student row) await EditAsync(row);
        };
        _grid.SelectionChanged += (_, _) => _edit.Enabled = !_busy && Selected != null;
        Load += async (_, _) => await ReloadAsync();
        VisibleChanged += async (_, _) => { if (Visible && IsHandleCreated) await ReloadAsync(); };
    }

    private Student? Selected => _grid.CurrentRow?.DataBoundItem as Student;

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.F)) { _search.Focus(); _search.SelectAll(); return true; }
        if (keyData == (Keys.Control | Keys.N)) { _add.PerformClick(); return true; }
        if (keyData == Keys.F5) { _find.PerformClick(); return true; }
        if (keyData == Keys.F2 || (keyData == Keys.Enter && _grid.Focused))
        { _edit.PerformClick(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private async Task ReloadAsync(string? savedCode = null)
    {
        if (_busy || IsDisposed || !Visible) return;
        _busy = true;
        _find.Enabled = _reset.Enabled = _add.Enabled = _edit.Enabled = false;
        _search.ReadOnly = true;
        _status.Text = "Đang tải danh sách…";
        try
        {
            var data = await _bus.SearchAsync(_search.Text);
            if (IsDisposed) return;
            _grid.DataSource = data;
            if (savedCode != null)
            {
                int index = data.FindIndex(s => s.MaSV == savedCode);
                if (index >= 0) _grid.CurrentCell = _grid.Rows[index].Cells[0];
            }
            _status.Text = data.Count == 0 ? "Không tìm thấy sinh viên. Chọn Tất cả để xem toàn bộ."
                : (savedCode != null ? $"Đã lưu {savedCode}.   " : "") +
                  $"{data.Count} kết quả   •   Nháy đúp hoặc nhấn F2 để sửa.  ·  Ctrl+F để tìm.";
        }
        catch (Exception)
        {
            if (IsDisposed) return;
            _grid.DataSource = null;
            _status.Text = "Không tải được dữ liệu. Kiểm tra tệp SQLite rồi chọn Tất cả để thử lại.";
        }
        finally
        {
            _busy = false;
            if (!IsDisposed)
            {
                _search.ReadOnly = false;
                _find.Enabled = _reset.Enabled = _add.Enabled = true;
                _edit.Enabled = Selected != null;
            }
        }
    }

    private async Task EditAsync(Student? row)
    {
        if (_busy) return;
        using var editor = new StudentEditor(_bus, row);
        if (editor.ShowDialog(this) != DialogResult.OK || IsDisposed) return;
        _search.Clear();
        await ReloadAsync(editor.SavedCode);
    }
}
