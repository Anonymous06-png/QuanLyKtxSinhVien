using System.Globalization;
using Ktx.Desktop;

namespace Ktx.Rooms;

// Dùng chung cho phòng và loại phòng, mỗi chế độ chỉ tạo các trường liên quan.
internal sealed class RoomEditor : EntryDialog
{
    private readonly TextBox _code;
    private Func<Task> _submit = () => Task.CompletedTask;
    public string SavedCode => _code.Text.Trim().ToUpperInvariant();

    private RoomEditor(string title, string note, string? code) : base(title, "Lưu", note) =>
        _code = new TextBox
        {
            Text = code ?? "", ReadOnly = code != null, TabStop = code == null,
            CharacterCasing = CharacterCasing.Upper, MaxLength = 20
        };

    protected override Task SaveAsync() => _submit();

    public static RoomEditor ForRoom(RoomBus bus, List<RoomType> types, RoomRow? row)
    {
        var form = new RoomEditor(row == null ? "Thêm phòng" : "Sửa phòng",
            "Phòng bảo trì không nhận thêm sinh viên.", row?.MaPhong);
        var type = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            DataSource = types.Select(t => new { t.MaLoai, Label = $"{t.MaLoai} · {t.TenLoai} ({t.SucChua} chỗ)" }).ToList(),
            DisplayMember = "Label", ValueMember = nameof(RoomType.MaLoai)
        };
        var maintenance = new CheckBox { Text = "Đang bảo trì", AutoSize = true, Checked = row?.BaoTri ?? false };
        form.AddField("MaPhong", "Mã phòng", form._code);
        form.AddField("MaLoai", "Loại phòng", type);
        form.AddField("BaoTri", "Trạng thái", maintenance);
        form.Finish();
        form.Shown += (_, _) => { if (row == null) form._code.Focus(); else type.Focus(); };
        if (row != null)
            form.Load += (_, _) => type.SelectedValue = row.MaLoai;
        form._submit = () => bus.SaveRoomAsync(form._code.Text, type.SelectedValue as string ?? "",
            maintenance.Checked, row != null);
        return form;
    }

    public static RoomEditor ForType(RoomBus bus, RoomType? row)
    {
        var form = new RoomEditor(row == null ? "Thêm loại phòng" : "Sửa loại phòng",
            "Giá thuê nhập bằng đồng, ví dụ 1200000. Thay đổi áp dụng cho mọi phòng thuộc loại này.", row?.MaLoai);
        var name = new TextBox { Text = row?.TenLoai ?? "", MaxLength = 80 };
        var capacity = new TextBox { Text = (row?.SucChua ?? 4).ToString(CultureInfo.InvariantCulture) };
        var price = new TextBox { Text = row?.GiaThue.ToString(CultureInfo.InvariantCulture) ?? "" };
        form.AddField("MaLoai", "Mã loại", form._code);
        form.AddField("TenLoai", "Tên loại phòng", name);
        form.AddField("SucChua", "Sức chứa", capacity);
        form.AddField("GiaThue", "Giá thuê (đ)", price);
        form.Finish();
        form.Shown += (_, _) => (row == null ? form._code : name).Focus();
        form._submit = () =>
        {
            if (!int.TryParse(capacity.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var count))
                throw new ArgumentException("Nhập sức chứa bằng số nguyên dương.") { Data = { ["Field"] = "SucChua" } };
            if (!long.TryParse(price.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var cost))
                throw new ArgumentException("Nhập giá thuê bằng số, ví dụ 1200000.") { Data = { ["Field"] = "GiaThue" } };
            return bus.SaveTypeAsync(new RoomType(form._code.Text, name.Text, count, cost), row != null);
        };
        return form;
    }
}
