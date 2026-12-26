using System.Globalization;
using Ktx.Desktop;

namespace Ktx.Contracts;

internal sealed class CheckOutDialog : EntryDialog
{
    private readonly ContractBus _bus;
    private readonly long _maHD;
    private readonly DateTimePicker _date = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy" };
    private readonly TextBox _creator = new() { MaxLength = 80 };
    private readonly TextBox _note = new() { MaxLength = 200 };

    public CheckOutDialog(ContractBus bus, Contract contract, CheckOutInfo info)
        : base("Trả phòng", "Trả phòng", "Các trường có dấu * là bắt buộc.")
    {
        _bus = bus;
        _maHD = contract.MaHD;
        _date.Value = DateTime.Today;
        _date.MaxDate = DateTime.Today;
        if (contract.NgayBatDau is DateOnly start) _date.MinDate = start.ToDateTime(TimeOnly.MinValue);

        AddInfo("Sinh viên", Theme.Label($"{contract.MaSV} · {contract.HoTen}", 10, true));
        AddInfo("Phòng", Theme.Label($"{contract.MaPhong}, đang có {info.SoNguoiDangO} người ở", 10, true));
        AddInfo("Ngày nhận", Theme.Label(ContractView.DateText(contract.NgayBatDau), 10, true));
        AddInfo("Công nợ của phòng", Theme.Label(
            info.CongNo.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")) + " đ", 10, true,
            info.CongNo > 0 ? Theme.Error : Theme.Ink));
        AddField("NgayTraPhong", "Ngày trả *", _date);
        AddField("NguoiLap", "Người lập phiếu *", _creator);
        AddField("GhiChu", "Ghi chú", _note);
        Finish();

        // Phòng còn nợ: người cuối cùng phải thanh toán trước, còn người khác ở lại thì chỉ cảnh báo.
        if (info.CongNo > 0 && info.SoNguoiDangO == 1)
        {
            ShowError(null, "Đây là người cuối cùng trong phòng và phòng còn nợ. Hãy thanh toán ở trang Hóa đơn trước khi trả phòng.");
            LockSave();
        }
        else if (info.CongNo > 0)
            ShowError(null, "Phòng còn nợ. Vẫn trả phòng được, khoản nợ này do những người ở lại thanh toán.");
        Shown += (_, _) => _creator.Focus();
    }

    protected override Task SaveAsync() =>
        _bus.CheckOutAsync(_maHD, DateOnly.FromDateTime(_date.Value), _creator.Text, _note.Text);
}
