using Ktx.Students;

namespace Ktx.Contracts;

public enum ContractFilter { All, Active, Ended }

public sealed record Contract(long MaHD, string MaSV, string HoTen, string MaPhong,
    DateOnly? NgayBatDau, DateOnly? NgayKetThuc, DateOnly? NgayTraPhong, bool ConHieuLuc)
{
    public string TrangThai => ConHieuLuc ? "Đang ở" : "Đã kết thúc";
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
    public async Task<List<Contract>> SearchAsync(string query = "", ContractFilter filter = ContractFilter.All) =>
        await dal.SearchAsync(StudentText.SearchKey(query), filter);

    public async Task CheckInAsync(string maSV, string maPhong, DateOnly ngayBatDau, DateOnly ngayKetThuc)
    {
        maSV = (maSV ?? "").Trim().ToUpperInvariant();
        maPhong = (maPhong ?? "").Trim().ToUpperInvariant();
        if (maSV.Length == 0)
            throw new ArgumentException("Hãy nhập mã sinh viên.");
        if (maPhong.Length == 0)
            throw new ArgumentException("Hãy nhập mã phòng.");
        if (ngayBatDau > DateOnly.FromDateTime(DateTime.Today))
            throw new ArgumentException("Ngày bắt đầu không được ở tương lai.");
        if (ngayKetThuc <= ngayBatDau)
            throw new ArgumentException("Ngày kết thúc phải sau ngày bắt đầu.");

        await dal.CheckInAsync(maSV, maPhong, ngayBatDau, ngayKetThuc);
    }

    // Giao diện gọi trước khi trả phòng để cảnh báo phòng còn nợ.
    public async Task<CheckOutInfo> CheckOutInfoAsync(long maHD) => await dal.CheckOutInfoAsync(maHD);

    public async Task CheckOutAsync(long maHD, DateOnly ngayTra, string nguoiLap, string ghiChu = "")
    {
        nguoiLap = (nguoiLap ?? "").Trim();
        ghiChu = (ghiChu ?? "").Trim();
        if (ngayTra > DateOnly.FromDateTime(DateTime.Today))
            throw new ArgumentException("Ngày trả phòng không được ở tương lai.");
        if (nguoiLap.Length is < 1 or > 80)
            throw new ArgumentException("Tên người lập cần từ 1 đến 80 ký tự.");
        if (ghiChu.Length > 200)
            throw new ArgumentException("Ghi chú không quá 200 ký tự.");

        await dal.CheckOutAsync(maHD, ngayTra, nguoiLap, ghiChu);
    }
}
