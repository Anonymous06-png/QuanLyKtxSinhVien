using System.Globalization;

namespace Ktx.TV3;

public sealed class BillingBus
{
    public const long MaxReading = 1_000_000_000;
    public const long MaxMoney = 1_000_000_000;
    private readonly IBillingDal _dal;
    public BillingBus(IBillingDal dal) => _dal = dal;
    public Task<List<BillingRoom>> RoomsAsync() => _dal.RoomsAsync();
    public Task<List<MeterRow>> MetersAsync(string room = "", string period = "")
        => _dal.MetersAsync(Room(room, true), Period(period, true));
    public Task AddMeterAsync(MeterInput input)
    {
        input = input with { MaPhong = Room(input.MaPhong), Ky = Period(input.Ky) };
        if (new[] { input.DienCu, input.DienMoi, input.NuocCu, input.NuocMoi }
            .Any(x => x < 0 || x > MaxReading))
            throw new ArgumentException("Chỉ số phải từ 0 đến 1.000.000.000.");
        if (input.DienMoi < input.DienCu || input.NuocMoi < input.NuocCu)
            throw new ArgumentException("Chỉ số điện/nước mới không được thấp hơn chỉ số cũ.");
        return _dal.AddMeterAsync(input);
    }
    public Task CreateInvoiceAsync(long meterId, long rent, long electricityRate, long waterRate)
    {
        if (meterId <= 0) throw new ArgumentException("Hãy chọn một bản ghi điện nước.");
        if (rent < 0 || rent > MaxMoney || electricityRate <= 0 || electricityRate > MaxMoney ||
            waterRate <= 0 || waterRate > MaxMoney)
            throw new ArgumentException("Tiền phòng từ 0 đến 1 tỷ; đơn giá phải lớn hơn 0 và không quá 1 tỷ đồng.");
        return _dal.CreateInvoiceAsync(meterId, rent, electricityRate, waterRate);
    }
    public Task CreateRoomInvoiceAsync(string room, string period, long electricity, long water,
        long rent, long electricityRate, long waterRate)
    {
        room = Room(room); period = Period(period);
        ValidateInvoiceInput(room,period,electricity,water,rent,electricityRate,waterRate);
        return _dal.CreateRoomInvoiceAsync(room,period,electricity,water,rent,electricityRate,waterRate);
    }
    public static void ValidateInvoiceInput(string room, string period, long electricity, long water,
        long rent, long electricityRate, long waterRate)
    {
        _ = Room(room); _ = Period(period);
        if (electricity < 0 || electricity > MaxReading) throw Wrong("SoDien","Lượng điện phải từ 0 đến 1.000.000.000.");
        if (water < 0 || water > MaxReading) throw Wrong("SoNuoc","Lượng nước phải từ 0 đến 1.000.000.000.");
        if (rent < 0 || rent > MaxMoney) throw Wrong("TienPhong","Tiền phòng phải từ 0 đến 1 tỷ đồng.");
        if (electricityRate <= 0 || electricityRate > MaxMoney)
            throw Wrong("DonGiaDien","Đơn giá phải lớn hơn 0, không quá 1 tỷ đồng.");
        if (waterRate <= 0 || waterRate > MaxMoney)
            throw Wrong("DonGiaNuoc","Đơn giá phải lớn hơn 0, không quá 1 tỷ đồng.");
    }
    // Ghi kèm tên ô để hộp thoại biết phải báo lỗi dưới ô nào.
    private static ArgumentException Wrong(string field, string message)
        => new(message) { Data = { ["Field"] = field } };
    public Task<List<InvoiceRow>> InvoicesAsync(string room = "", string period = "", bool debtOnly = false)
        => _dal.InvoicesAsync(Room(room, true), Period(period, true), debtOnly);
    public Task PayAsync(long invoiceId, string collector, string? payer = null)
    {
        if (invoiceId <= 0) throw new ArgumentException("Hãy chọn hóa đơn.");
        ValidatePaymentInput(collector,payer);
        return _dal.PayAsync(invoiceId,collector.Trim(),payer?.Trim() ?? "");
    }
    public static void ValidatePaymentInput(string collector, string? payer)
    {
        collector = (collector ?? "").Trim();
        if (payer != null && payer.Trim().Length is < 1 or > 100)
            throw Wrong("NguoiNop","Tên người nộp tiền cần từ 1 đến 100 ký tự.");
        if (collector.Length is < 1 or > 80) throw Wrong("NguoiThu","Tên người thu cần từ 1 đến 80 ký tự.");
    }
    public Task<List<PaymentRow>> PaymentsAsync(string room = "", string period = "")
        => _dal.PaymentsAsync(Room(room, true), Period(period, true));
    public Task<List<RevenueRow>> RevenueAsync() => _dal.RevenueAsync();
    // Trang chủ: doanh thu của tháng hiện tại, chưa thu đồng nào thì bằng 0.
    public async Task<decimal> RevenueThisMonthAsync()
    {
        string month = DateTime.Today.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        var rows = await _dal.RevenueAsync();
        return rows.FirstOrDefault(r => r.ThangThu == month)?.DoanhThu ?? 0;
    }
    // Trang chủ: gộp các hóa đơn chưa thanh toán theo phòng, nợ nhiều nhất ở trên.
    public async Task<List<DebtRoom>> DebtRoomsAsync()
    {
        var invoices = await _dal.InvoicesAsync("", "", true);
        return invoices.GroupBy(h => h.MaPhong)
            .Select(g => new DebtRoom(g.Key, g.Count(), g.Sum(h => h.TongTien)))
            .OrderByDescending(d => d.TongNo).ToList();
    }
    // TV2 gọi trước khi trả phòng. Đây là tổng nợ của phòng, chưa phân bổ cho từng sinh viên.
    public Task<long> DebtAsync(string room) => _dal.DebtAsync(Room(room));
    private static string Room(string value, bool optional = false)
    {
        value = (value ?? "").Trim().ToUpperInvariant();
        if (optional && value.Length == 0) return "";
        if (value.Length is < 1 or > 20 || value.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-' && c != '_'))
            throw Wrong("MaPhong","Mã phòng cần 1–20 ký tự A–Z, số, - hoặc _.");
        return value;
    }
    private static string Period(string value, bool optional = false)
    {
        value = (value ?? "").Trim();
        if (optional && value.Length == 0) return "";
        if (!DateTime.TryParseExact(value, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            || date.Year < 2000 || date.Year > 2100)
            throw Wrong("Ky","Kỳ phải có dạng yyyy-MM, năm từ 2000 đến 2100.");
        return value;
    }
}
