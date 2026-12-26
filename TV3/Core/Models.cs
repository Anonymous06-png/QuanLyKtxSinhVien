namespace Ktx.TV3;

public sealed record BillingRoom(string MaPhong, long GiaThue);
public sealed record MeterInput(string MaPhong, string Ky, long DienCu, long DienMoi,
    long NuocCu, long NuocMoi);
public sealed record MeterRow(long Id, string MaPhong, string Ky, long DienCu, long DienMoi,
    long NuocCu, long NuocMoi)
{
    public long SoDien => DienMoi - DienCu;
    public long SoNuoc => NuocMoi - NuocCu;
}
public sealed record InvoiceRow(long Id, string MaPhong, string Ky, long TienPhong,
    long SoDien, long DonGiaDien, long SoNuoc, long DonGiaNuoc, bool DaThanhToan)
{
    public long TienDien => checked(SoDien * DonGiaDien);
    public long TienNuoc => checked(SoNuoc * DonGiaNuoc);
    public long TongTien => checked(TienPhong + TienDien + TienNuoc);
    public string TrangThai => DaThanhToan ? "Đã thanh toán" : "Chưa thanh toán";
}
public sealed record PaymentRow(long Id, long HoaDonId, string MaPhong, string Ky,
    long SoTien, string NgayThu, string NguoiThu, string NguoiNop = "");
public sealed record DebtRoom(string MaPhong, int SoHoaDon, long TongNo);
public sealed record RevenueRow(string ThangThu, long SoHoaDon, decimal DoanhThu);

// TV2 có thể viết adapter SQL Server triển khai interface này mà giữ nguyên BUS/GUI.
public interface IBillingDal
{
    Task<List<BillingRoom>> RoomsAsync();
    Task<List<MeterRow>> MetersAsync(string room, string period);
    Task AddMeterAsync(MeterInput input);
    Task CreateInvoiceAsync(long meterId, long rent, long electricityRate, long waterRate);
    Task<List<InvoiceRow>> InvoicesAsync(string room, string period, bool debtOnly);
    Task PayAsync(long invoiceId, string collector, string payer = "");
    Task CreateRoomInvoiceAsync(string room, string period, long electricity, long water, long rent, long electricityRate, long waterRate);
    Task<List<PaymentRow>> PaymentsAsync(string room, string period);
    Task<List<RevenueRow>> RevenueAsync();
    Task<long> DebtAsync(string room);
}
