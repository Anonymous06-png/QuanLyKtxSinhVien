using Ktx.Desktop;

namespace Ktx.Students;

internal sealed class StudentEditor : Form
{
    private readonly StudentBus _bus;
    private readonly bool _editing;
    private readonly TextBox _code = new();
    private readonly TextBox _name = new();
    private readonly TextBox _class = new();
    private readonly Button _save = Theme.Button("Lưu", true);
    private readonly Button _cancel = Theme.Button("Hủy");
    private readonly Label _error = Theme.Label("", 10, false, Theme.Error);
    private bool _saving;

    public string SavedCode => _code.Text.Trim().ToUpperInvariant();

    public StudentEditor(StudentBus bus, Student? student)
    {
        _bus = bus;
        _editing = student != null;
        Text = _editing ? "Sửa thông tin sinh viên" : "Thêm sinh viên";
        Font = Theme.Face();
        BackColor = Theme.Surface;
        ForeColor = Theme.Ink;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        ClientSize = new Size(534, 410);
        var layout = Theme.Table(2, 7);
        layout.Padding = new Padding(24, 18, 24, 20);
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 148));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (var height in new[] { 60, 48, 48, 48, 48, 68, 48 })
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        var title = Theme.Label(Text, 16, true, Theme.Ink);
        layout.Controls.Add(title, 0, 0);
        layout.SetColumnSpan(title, 2);
        _code.Text = student?.MaSV ?? "";
        _code.ReadOnly = _editing;
        _code.TabStop = !_editing;
        _code.CharacterCasing = CharacterCasing.Upper;
        _name.Text = student?.HoTen ?? "";
        _class.Text = student?.Lop ?? "";
        var room = new TextBox { Text = student?.PhongHienThi ?? "Chưa ở", ReadOnly = true, TabStop = false };
        var inputs = new[] { _code, _name, _class, room };
        string[] labels = ["Mã sinh viên *", "Họ và tên *", "Lớp", "Phòng đang ở"];
        for (int i = 0; i < inputs.Length; i++)
        {
            var input = inputs[i];
            Theme.Input(input);
            input.AccessibleName = labels[i];
            input.TabIndex = i;
            input.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            layout.Controls.Add(Theme.Label(labels[i]), 0, i + 1);
            layout.Controls.Add(input, 1, i + 1);
        }
        _error.AutoEllipsis = false;
        _error.ForeColor = Theme.Muted;
        _error.Text = "Các trường có dấu * là bắt buộc. Phòng đang ở lấy từ hợp đồng.";
        layout.Controls.Add(_error, 0, 5);
        layout.SetColumnSpan(_error, 2);
        var actions = Theme.Table(2, 1);
        actions.TabIndex = 4;
        _cancel.Margin = new Padding(0, 4, 6, 4);
        _save.Margin = new Padding(6, 4, 0, 4);
        _cancel.TabIndex = 1;
        _save.TabIndex = 0;
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        _cancel.DialogResult = DialogResult.Cancel;
        actions.Controls.Add(_cancel, 0, 0);
        actions.Controls.Add(_save, 1, 0);
        layout.Controls.Add(actions, 1, 6);
        Controls.Add(layout);
        AcceptButton = _save;
        CancelButton = _cancel;
        _save.Click += async (_, _) => await SaveAsync();
        Shown += (_, _) => (_editing ? _name : _code).Focus();
        FormClosing += (_, e) => { if (_saving && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; };
    }

    private async Task SaveAsync()
    {
        if (_saving) return;
        _saving = true;
        _save.Enabled = _cancel.Enabled = _code.Enabled = _name.Enabled = _class.Enabled = false;
        _error.ForeColor = Theme.Muted;
        _error.Text = "Đang lưu…";
        try
        {
            await _bus.SaveAsync(_code.Text, _name.Text, _class.Text, _editing);
            if (IsDisposed) return;
            _saving = false;
            DialogResult = DialogResult.OK;
        }
        catch (Exception e)
        {
            if (!IsDisposed)
            {
                _error.ForeColor = Theme.Error;
                _error.Text = e is InvalidOperationException or ArgumentException ? e.Message :
                    "Không lưu được. Kiểm tra tệp SQLite rồi thử lại.";
            }
        }
        finally
        {
            _saving = false;
            if (!IsDisposed)
                _save.Enabled = _cancel.Enabled = _code.Enabled = _name.Enabled = _class.Enabled = true;
        }
    }
}
