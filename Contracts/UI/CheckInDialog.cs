using System.Globalization;
using Ktx.Desktop;
using Ktx.Rooms;
using Ktx.Students;

namespace Ktx.Contracts;

internal sealed class CheckInDialog : Form
{
    private readonly ContractBus _bus;
    private readonly TableLayoutPanel _layout = Theme.Table(2, 8);
    private readonly ComboBox _student = new() { DropDownStyle = ComboBoxStyle.DropDownList, FormattingEnabled = true };
    private readonly ComboBox _room = new() { DropDownStyle = ComboBoxStyle.DropDownList, FormattingEnabled = true };
    private readonly Label _roomInfo = Theme.Label("Chọn phòng để xem", 10, false, Theme.Muted);
    private readonly DateTimePicker _start = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy" };
    private readonly DateTimePicker _end = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy" };
    private readonly Label _error = Theme.Label("Mọi trường đều bắt buộc. Ngày nhận không được ở tương lai.", 10, false, Theme.Muted);
    private readonly Button _save = Theme.Button("Nhận phòng", true);
    private readonly Button _cancel = Theme.Button("Hủy");
    private bool _saving;

    public string SavedMessage { get; private set; } = "";

    public CheckInDialog(ContractBus bus, List<Student> students, List<RoomRow> rooms)
    {
        _bus = bus;
        Text = "Nhận phòng";
        Font = Theme.Face();
        BackColor = Theme.Surface;
        ForeColor = Theme.Ink;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        ClientSize = new Size(534, 458);
        _layout.Padding = new Padding(24, 18, 24, 20);
        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 148));
        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (var height in new[] { 60, 48, 48, 48, 48, 48, 68, 48 })
            _layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        var title = Theme.Label(Text, 16, true);
        _layout.Controls.Add(title, 0, 0);
        _layout.SetColumnSpan(title, 2);

        // Sự kiện Format quyết định chữ hiện trong ô; giá trị chọn vẫn là Student và RoomRow.
        _student.Format += (_, e) => { if (e.ListItem is Student s) e.Value = $"{s.MaSV} · {s.HoTen}"; };
        _room.Format += (_, e) => { if (e.ListItem is RoomRow r) e.Value = $"{r.MaPhong} · {r.TenLoai}"; };
        _student.Items.AddRange(students.ToArray<object>());
        _room.Items.AddRange(rooms.ToArray<object>());
        _start.Value = DateTime.Today;
        _start.MaxDate = DateTime.Today;
        _end.Value = DateTime.Today.AddMonths(6);

        Field(1, "Sinh viên *", _student);
        Field(2, "Phòng *", _room);
        Field(3, "Chỗ trống, giá thuê", _roomInfo);
        Field(4, "Ngày nhận *", _start);
        Field(5, "Ngày hết hạn *", _end);
        _error.AutoEllipsis = false;
        _layout.Controls.Add(_error, 0, 6);
        _layout.SetColumnSpan(_error, 2);

        var actions = Theme.Table(2, 1);
        actions.TabIndex = 7;
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        _cancel.Margin = new Padding(0, 4, 6, 4);
        _save.Margin = new Padding(6, 4, 0, 4);
        _cancel.TabIndex = 1;
        _save.TabIndex = 0;
        _cancel.DialogResult = DialogResult.Cancel;
        actions.Controls.Add(_cancel, 0, 0);
        actions.Controls.Add(_save, 1, 0);
        _layout.Controls.Add(actions, 1, 7);
        Controls.Add(_layout);
        AcceptButton = _save;
        CancelButton = _cancel;

        _room.SelectedIndexChanged += (_, _) =>
        {
            if (_room.SelectedItem is RoomRow r)
                _roomInfo.Text = $"Còn {r.ChoCoTheNhan} chỗ, " +
                    r.GiaThue.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")) + " đ cho cả phòng";
        };
        _save.Click += async (_, _) => await SaveAsync();
        FormClosing += (_, e) => { if (_saving && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; };
    }

    private void Field(int row, string label, Control control)
    {
        if (control != _roomInfo)
        {
            Theme.Input(control);
            control.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        }
        control.AccessibleName = label;
        control.TabIndex = row;
        _layout.Controls.Add(Theme.Label(label), 0, row);
        _layout.Controls.Add(control, 1, row);
    }

    private async Task SaveAsync()
    {
        if (_saving) return;
        if (_student.SelectedItem is not Student student || _room.SelectedItem is not RoomRow room)
        {
            ShowError("Hãy chọn sinh viên và phòng.");
            return;
        }
        _saving = true;
        _layout.Enabled = false; // Khóa cả hộp để không bấm lưu hai lần.
        _error.ForeColor = Theme.Muted;
        _error.Text = "Đang lưu…";
        try
        {
            await _bus.CheckInAsync(student.MaSV, room.MaPhong,
                DateOnly.FromDateTime(_start.Value), DateOnly.FromDateTime(_end.Value));
            if (IsDisposed) return;
            SavedMessage = $"Đã nhận {student.HoTen} vào phòng {room.MaPhong}.";
            _saving = false;
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                ShowError(ex is ArgumentException or InvalidOperationException
                    ? ex.Message : "Không lưu được. Kiểm tra tệp SQLite rồi thử lại.");
        }
        finally
        {
            _saving = false;
            if (!IsDisposed) _layout.Enabled = true;
        }
    }

    private void ShowError(string message)
    {
        _error.ForeColor = Theme.Error;
        _error.Text = message;
    }
}
