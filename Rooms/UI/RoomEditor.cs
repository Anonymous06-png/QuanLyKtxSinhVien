using Ktx.Desktop;
using System.Globalization;
using System.Windows.Forms;

namespace Ktx.Rooms;

// Dùng chung khung lưu/hủy, mỗi chế độ chỉ tạo các trường liên quan.
internal sealed class RoomEditor : Form
{
    private readonly TableLayoutPanel _fields;
    private readonly TextBox _code;
    private readonly Button _save;
    private readonly Button _cancel;
    private readonly Label _feedback = Theme.Label("", 10, false, Theme.Muted);
    private bool _saving;
    public string SavedCode => _code.Text.Trim().ToUpperInvariant();

    private RoomEditor(string title, string codeLabel, string? code, int fieldCount)
    {
        Text = title;
        Font = Theme.Face();
        BackColor = Theme.Surface;
        ForeColor = Theme.Ink;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = MaximizeBox = ShowInTaskbar = false;
        ClientSize = new Size(534, fieldCount * 48 + 218);
        _fields = Theme.Table(2, fieldCount + 3);
        _fields.Padding = new Padding(24, 18, 24, 20);
        _fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 148));
        _fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
        for (var i = 0; i < fieldCount; i++)
            _fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        _fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 68));
        _fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        var heading = Theme.Label(title, 16, true);
        _fields.Controls.Add(heading, 0, 0);
        _fields.SetColumnSpan(heading, 2);
        _feedback.AutoEllipsis = false;
        _fields.Controls.Add(_feedback, 0, fieldCount + 1);
        _fields.SetColumnSpan(_feedback, 2);
        Controls.Add(_fields);

        _code = new TextBox
        {
            Text = code ?? "", ReadOnly = code != null, TabStop = code == null,
            CharacterCasing = CharacterCasing.Upper, MaxLength = 20
        };
        Field(0, codeLabel, _code);
        _save = Theme.Button("Lưu", true);
        _cancel = Theme.Button("Hủy");
        _cancel.DialogResult = DialogResult.Cancel;
        AcceptButton = _save;
        CancelButton = _cancel;
        var actions = Theme.Table(2, 1);
        actions.TabIndex = fieldCount;
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        _cancel.Margin = new Padding(0, 4, 6, 4);
        _save.Margin = new Padding(6, 4, 0, 4);
        _cancel.TabIndex = 1;
        _save.TabIndex = 0;
        actions.Controls.Add(_cancel, 0, 0);
        actions.Controls.Add(_save, 1, 0);
        _fields.Controls.Add(actions, 1, fieldCount + 2);
        FormClosing += (_, e) => { if (_saving && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; };
    }

    public static RoomEditor ForRoom(RoomBus bus, List<RoomType> types, RoomRow? row)
    {
        var form = new RoomEditor(row == null ? "Thêm phòng" : "Sửa phòng",
            "Mã phòng", row?.MaPhong, 3);
        var type = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            DataSource = types.Select(t => new { t.MaLoai, Label = $"{t.MaLoai} · {t.TenLoai} ({t.SucChua} chỗ)" }).ToList(),
            DisplayMember = "Label", ValueMember = nameof(RoomType.MaLoai)
        };
        form.Field(1, "Loại phòng", type);
        form._feedback.Text = "Phòng bảo trì không nhận thêm sinh viên.";
        form.Shown += (_, _) => { if (row == null) form._code.Focus(); else type.Focus(); };
        if (row != null)
            form.Load += (_, _) => type.SelectedValue = row.MaLoai;
        var maintenance = new CheckBox { Text = "Đang bảo trì", AutoSize = true, Checked = row?.BaoTri ?? false };
        form.Field(2, "Trạng thái", maintenance);
        form._save.Click += async (_, _) => await form.SubmitAsync(() =>
            bus.SaveRoomAsync(form._code.Text, type.SelectedValue as string ?? "",
                maintenance.Checked, row != null));
        return form;
    }

    public static RoomEditor ForType(RoomBus bus, RoomType? row)
    {
        var form = new RoomEditor(row == null ? "Thêm loại phòng" : "Sửa loại phòng",
            "Mã loại", row?.MaLoai, 4);
        var name = new TextBox { Text = row?.TenLoai ?? "", MaxLength = 80 };
        var capacity = new TextBox { Text = (row?.SucChua ?? 4).ToString(CultureInfo.InvariantCulture) };
        var price = new TextBox { Text = row?.GiaThue.ToString(CultureInfo.InvariantCulture) ?? "" };
        form._feedback.Text = "Giá thuê nhập bằng đồng, ví dụ 1200000. Thay đổi áp dụng cho mọi phòng thuộc loại này.";
        form.Shown += (_, _) => (row == null ? form._code : name).Focus();
        form.Field(1, "Tên loại phòng", name);
        form.Field(2, "Sức chứa", capacity);
        form.Field(3, "Giá thuê (đ)", price);
        form._save.Click += async (_, _) => await form.SubmitAsync(() =>
        {
            if (!int.TryParse(capacity.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var count))
                throw new ArgumentException("Nhập sức chứa bằng số nguyên dương.");
            if (!long.TryParse(price.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var cost))
                throw new ArgumentException("Nhập giá thuê bằng đồng, không có dấu phân cách. Ví dụ: 1200000.");
            return bus.SaveTypeAsync(new RoomType(form._code.Text, name.Text, count, cost), row != null);
        });
        return form;
    }

    private void Field(int index, string label, Control control)
    {
        if (control is not CheckBox) Theme.Input(control);
        control.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        control.AccessibleName = label;
        control.TabIndex = index;
        _fields.Controls.Add(Theme.Label(label), 0, index + 1);
        _fields.Controls.Add(control, 1, index + 1);
    }

    private async Task SubmitAsync(Func<Task> save)
    {
        if (_saving) return;
        _saving = true;
        _fields.Enabled = false;
        try
        {
            await save();
            _saving = false;
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            _feedback.ForeColor = Theme.Error;
            _feedback.Text = ex is ArgumentException or InvalidOperationException
                ? ex.Message : "Không lưu được. Kiểm tra tệp SQLite rồi thử lại.";
        }
        finally
        {
            _saving = false;
            if (!IsDisposed) _fields.Enabled = true;
        }
    }
}
