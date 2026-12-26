using Ktx.Students;

namespace Ktx.Contracts;

public enum ContractFilter { All, Active, Ended }

public sealed record Contract(long MaHD, string MaSV, string HoTen, string MaPhong,
    DateOnly? NgayBatDau, DateOnly? NgayKetThuc, DateOnly? NgayTraPhong, bool ConHieuLuc)
{
    public string TrangThai => ConHieuLuc ? "Đang ở" : "Đã kết thúc";
}

// Dòng trong danh sách "Hợp đồng sắp hết hạn" ở Trang chủ. SoNgay âm nghĩa là đã quá hạn.
public sealed record EndingContract(string HoTen, string MaPhong, DateOnly NgayKetThuc, int SoNgay)
{
    public string ConLai => SoNgay < 0 ? $"Quá {-SoNgay} ngày" : SoNgay == 0 ? "Hôm nay" : $"{SoNgay} ngày";
}

public sealed record CheckOutInfo(long CongNo, int SoNguoiDangO);

public interface IContractDal
{
    Task InitializeAsync();
    Task<List<Contract>> SearchAsync(string query, ContractFilter filter);
    Task CheckInAsync(string maSV, string maPhong, DateOnly ngayBatDau, DateOnly ngayKetThuc);
    Task<CheckOutInfo> CheckOutInfoAsync(long maHD);
    Task CheckOutAsync(long maHD, DateOnly ngayTra, string nguoiLap, string ghiChu);
}

public sealed class ContractBus(IContractDal dal)
{
    public const int EndingSoonDays = 30;

    // Hợp đồng còn hiệu lực đã quá hạn hoặc hết hạn trong 30 ngày tới, gần nhất ở trên.
    public async Task<List<EndingContract>> EndingSoonAsync()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var ending = new List<EndingContract>();
        foreach (var c in await dal.SearchAsync("", ContractFilter.Active))
            if (c.NgayKetThuc is DateOnly end && end <= today.AddDays(EndingSoonDays))
                ending.Add(new EndingContract(c.HoTen, c.MaPhong, end, end.DayNumber - today.DayNumber));
        return ending.OrderBy(c => c.NgayKetThuc).ToList();
    }

    public async Task<List<Contract>> SearchAsync(string query = "", ContractFilter filter = ContractFilter.All) =>
        await dal.SearchAsync(StudentText.SearchKey(query), filter);

    public async Task CheckInAsync(string maSV, string maPhong, DateOnly ngayBatDau, DateOnly ngayKetThuc)
    {
        maSV = (maSV ?? "").Trim().ToUpperInvariant();
        maPhong = (maPhong ?? "").Trim().ToUpperInvariant();
        if (maSV.Length == 0)
            throw new ArgumentException("Hãy nhập mã sinh viên.") { Data = { ["Field"] = "MaSV" } };
        if (maPhong.Length == 0)
            throw new ArgumentException("Hãy nhập mã phòng.") { Data = { ["Field"] = "MaPhong" } };
        if (ngayBatDau > DateOnly.FromDateTime(DateTime.Today))
            throw new ArgumentException("Ngày bắt đầu không được ở tương lai.") { Data = { ["Field"] = "NgayBatDau" } };
        if (ngayKetThuc <= ngayBatDau)
            throw new ArgumentException("Ngày kết thúc phải sau ngày bắt đầu.")
                { Data = { ["Field"] = "NgayKetThuc" } };

        await dal.CheckInAsync(maSV, maPhong, ngayBatDau, ngayKetThuc);
    }

    // Giao diện gọi trước khi trả phòng để cảnh báo phòng còn nợ.
    public async Task<CheckOutInfo> CheckOutInfoAsync(long maHD) => await dal.CheckOutInfoAsync(maHD);

    public async Task CheckOutAsync(long maHD, DateOnly ngayTra, string nguoiLap, string ghiChu = "")
    {
        nguoiLap = (nguoiLap ?? "").Trim();
        ghiChu = (ghiChu ?? "").Trim();
        if (ngayTra > DateOnly.FromDateTime(DateTime.Today))
            throw new ArgumentException("Ngày trả phòng không được ở tương lai.")
                { Data = { ["Field"] = "NgayTraPhong" } };
        if (nguoiLap.Length is < 1 or > 80)
            throw new ArgumentException("Tên người lập cần từ 1 đến 80 ký tự.") { Data = { ["Field"] = "NguoiLap" } };
        if (ghiChu.Length > 200)
            throw new ArgumentException("Ghi chú không quá 200 ký tự.") { Data = { ["Field"] = "GhiChu" } };

        await dal.CheckOutAsync(maHD, ngayTra, nguoiLap, ghiChu);
    }
}
