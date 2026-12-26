using Ktx.Desktop;

namespace Ktx.Students;

internal sealed class StudentEditor : EntryDialog
{
    private readonly StudentBus _bus;
    private readonly bool _editing;
    private readonly TextBox _code = new() { CharacterCasing = CharacterCasing.Upper };
    private readonly TextBox _name = new();
    private readonly TextBox _class = new();

    public string SavedCode => _code.Text.Trim().ToUpperInvariant();

    public StudentEditor(StudentBus bus, Student? student)
        : base(student is null ? "Thêm sinh viên" : "Sửa thông tin sinh viên", "Lưu",
            "Các trường có dấu * là bắt buộc. Phòng đang ở lấy từ hợp đồng.")
    {
        _bus = bus;
        _editing = student is not null;
        _code.Text = student?.MaSV ?? "";
        _code.ReadOnly = _editing;
        _code.TabStop = !_editing;
        _name.Text = student?.HoTen ?? "";
        _class.Text = student?.Lop ?? "";
        AddField("MaSV", "Mã sinh viên *", _code);
        AddField("HoTen", "Họ và tên *", _name);
        AddField("Lop", "Lớp", _class);
        AddInfo("Phòng đang ở", Theme.Label(student?.PhongHienThi ?? "Chưa ở", 10, true));
        Finish();
        Shown += (_, _) => (_editing ? _name : _code).Focus();
    }

    protected override Task SaveAsync() => _bus.SaveAsync(_code.Text, _name.Text, _class.Text, _editing);
}
