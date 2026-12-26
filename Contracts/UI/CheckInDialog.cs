using System.Globalization;
using Ktx.Desktop;
using Ktx.Rooms;
using Ktx.Students;

namespace Ktx.Contracts;

internal sealed class CheckInDialog : EntryDialog
{
    private readonly ContractBus _bus;
    private readonly ComboBox _student = new() { DropDownStyle = ComboBoxStyle.DropDownList, FormattingEnabled = true };
    private readonly ComboBox _room = new() { DropDownStyle = ComboBoxStyle.DropDownList, FormattingEnabled = true };
    private readonly Label _roomInfo = Theme.Label("Chọn phòng để xem", 10, false, Theme.Muted);
    private readonly DateTimePicker _start = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy" };
    private readonly DateTimePicker _end = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy" };

    public string SavedMessage { get; private set; } = "";

    public CheckInDialog(ContractBus bus, List<Student> students, List<RoomRow> rooms)
        : base("Nhận phòng", "Nhận phòng", "Mọi trường đều bắt buộc. Ngày nhận không được ở tương lai.")
    {
        _bus = bus;
        // Sự kiện Format quyết định chữ hiện trong ô; giá trị chọn vẫn là Student và RoomRow.
        _student.Format += (_, e) => { if (e.ListItem is Student s) e.Value = $"{s.MaSV} · {s.HoTen}"; };
        _room.Format += (_, e) => { if (e.ListItem is RoomRow r) e.Value = $"{r.MaPhong} · {r.TenLoai}"; };
        _student.Items.AddRange(students.ToArray<object>());
        _room.Items.AddRange(rooms.ToArray<object>());
        _start.Value = DateTime.Today;
        _start.MaxDate = DateTime.Today;
        _end.Value = DateTime.Today.AddMonths(6);

        AddField("MaSV", "Sinh viên *", _student);
        AddField("MaPhong", "Phòng *", _room);
        AddInfo("Chỗ trống, giá thuê", _roomInfo);
        AddField("NgayBatDau", "Ngày nhận *", _start);
        AddField("NgayKetThuc", "Ngày hết hạn *", _end);
        Finish();

        _room.SelectedIndexChanged += (_, _) =>
        {
            if (_room.SelectedItem is RoomRow r)
                _roomInfo.Text = $"Còn {r.ChoCoTheNhan} chỗ, " +
                    r.GiaThue.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")) + " đ cho cả phòng";
        };
    }

    protected override async Task SaveAsync()
    {
        if (_student.SelectedItem is not Student student)
            throw new ArgumentException("Hãy chọn sinh viên.") { Data = { ["Field"] = "MaSV" } };
        if (_room.SelectedItem is not RoomRow room)
            throw new ArgumentException("Hãy chọn phòng.") { Data = { ["Field"] = "MaPhong" } };
        await _bus.CheckInAsync(student.MaSV, room.MaPhong,
            DateOnly.FromDateTime(_start.Value), DateOnly.FromDateTime(_end.Value));
        SavedMessage = $"Đã nhận {student.HoTen} vào phòng {room.MaPhong}.";
    }
}
