using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Ktx.TV3;

public sealed class BillingDal : IBillingDal
{
    private readonly Func<SqliteConnection> _open;
    // Factory phải trả kết nối MỚI, đã Open, bật Foreign Keys, không chia sẻ giữa các luồng.
    public BillingDal(Func<SqliteConnection> open) => _open = open;

    // Microsoft.Data.Sqlite chạy lệnh async đồng bộ; Task.Run giữ UI không bị khóa.
    // Vẫn await xuyên GUI -> BUS -> DAL -> Execute...Async, mỗi tác vụ có kết nối riêng.
    public Task InitializeAsync() => Task.Run(async () =>
    {
        using var db = _open();
        using var tx = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        var assembly = typeof(BillingDal).Assembly;
        using var stream = assembly.GetManifestResourceStream("Ktx.TV3.Core.Schema.sql")
            ?? throw new InvalidOperationException("Thiếu tài nguyên Schema.sql.");
        using var reader = new StreamReader(stream);
        cmd.CommandText = await reader.ReadToEndAsync();
        await cmd.ExecuteNonQueryAsync();
        // Nâng cấp DB cũ tại chỗ; giữ nguyên phiếu thu và không đoán tên người nộp.
        cmd.CommandText = "PRAGMA table_info(ThanhToan)";
        bool hasPayer = false;
        using (var columns = await cmd.ExecuteReaderAsync())
            while (await columns.ReadAsync())
                if (columns.GetString(1) == "NguoiNop") hasPayer = true;
        if (!hasPayer)
        {
            cmd.CommandText = "ALTER TABLE ThanhToan ADD COLUMN NguoiNop TEXT NOT NULL DEFAULT '' CHECK(length(NguoiNop)<=100)";
            await cmd.ExecuteNonQueryAsync();
        }
        tx.Commit();
    });

    public Task<List<BillingRoom>> RoomsAsync() => QueryAsync("""
        SELECT p.MaPhong,l.GiaThue FROM Phong p JOIN LoaiPhong l ON l.MaLoai=p.MaLoai ORDER BY p.MaPhong
        """, r => new BillingRoom(r.GetString(0), r.GetInt64(1)));
    public Task<List<MeterRow>> MetersAsync(string room, string period) => QueryAsync("""
        SELECT Id,MaPhong,Ky,DienCu,DienMoi,NuocCu,NuocMoi FROM DienNuoc
        WHERE ($room='' OR MaPhong=$room) AND ($period='' OR Ky=$period) ORDER BY Ky DESC,MaPhong
        """, r => new MeterRow(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetInt64(3),
            r.GetInt64(4), r.GetInt64(5), r.GetInt64(6)), ("$room",room), ("$period",period));

    public Task AddMeterAsync(MeterInput input) => Task.Run(async () =>
    {
        using var db = _open();
        using var tx = db.BeginTransaction(); // BEGIN IMMEDIATE: kiểm tra và ghi cùng khóa ghi.
        await WriteMeterAsync(db,tx,input);
        tx.Commit();
    });

    private static async Task WriteMeterAsync(SqliteConnection db, SqliteTransaction tx, MeterInput input)
    {
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT COUNT(*) FROM Phong WHERE MaPhong=$room";
        cmd.Parameters.AddWithValue("$room", input.MaPhong);
        if (Convert.ToInt64(await cmd.ExecuteScalarAsync()) != 1)
            throw new InvalidOperationException("Phòng không còn tồn tại.");
        cmd.CommandText = "SELECT Ky,DienMoi,NuocMoi FROM DienNuoc WHERE MaPhong=$room ORDER BY Ky DESC LIMIT 1";
        using (var reader = await cmd.ExecuteReaderAsync())
        {
            if (await reader.ReadAsync())
            {
                var last = reader.GetString(0);
                var next = DateTime.ParseExact(last, "yyyy-MM", CultureInfo.InvariantCulture).AddMonths(1).ToString("yyyy-MM",CultureInfo.InvariantCulture);
                if (input.Ky != next)
                    throw new InvalidOperationException($"Đã ghi đến kỳ {last}. Phải ghi tiếp kỳ {next}, không ghi trùng hoặc bỏ tháng.");
                if (input.DienCu != reader.GetInt64(1) || input.NuocCu != reader.GetInt64(2))
                    throw new InvalidOperationException("Chỉ số cũ phải bằng chỉ số mới của kỳ trước.");
            }
        }
        cmd.CommandText = """
            INSERT INTO DienNuoc(MaPhong,Ky,DienCu,DienMoi,NuocCu,NuocMoi)
            VALUES($room,$period,$dc,$dm,$nc,$nm)
            """;
        cmd.Parameters.AddWithValue("$period", input.Ky);
        cmd.Parameters.AddWithValue("$dc", input.DienCu);
        cmd.Parameters.AddWithValue("$dm", input.DienMoi);
        cmd.Parameters.AddWithValue("$nc", input.NuocCu);
        cmd.Parameters.AddWithValue("$nm", input.NuocMoi);
        await cmd.ExecuteNonQueryAsync();
    }

    public Task CreateInvoiceAsync(long meterId, long rent, long electricityRate, long waterRate) => Task.Run(async () =>
    {
        using var db = _open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            INSERT INTO HoaDon(DienNuocId,TienPhong,SoDien,DonGiaDien,SoNuoc,DonGiaNuoc)
            SELECT Id,$rent,DienMoi-DienCu,$er,NuocMoi-NuocCu,$wr FROM DienNuoc WHERE Id=$id
            ON CONFLICT(DienNuocId) DO NOTHING
            """;
        cmd.Parameters.AddWithValue("$id",meterId);
        cmd.Parameters.AddWithValue("$rent",rent);
        cmd.Parameters.AddWithValue("$er",electricityRate);
        cmd.Parameters.AddWithValue("$wr",waterRate);
        if (await cmd.ExecuteNonQueryAsync() != 1)
            throw new InvalidOperationException("Kỳ điện nước đã có hóa đơn hoặc không tồn tại.");
    });

    // Lập điện nước và hóa đơn trong cùng giao dịch. UI chỉ nhập lượng dùng của kỳ này.
    public Task CreateRoomInvoiceAsync(string room, string period, long electricity, long water,
        long rent, long electricityRate, long waterRate) => Task.Run(async () =>
    {
        using var db = _open();
        using var tx = db.BeginTransaction();
        using var cmd = db.CreateCommand(); cmd.Transaction = tx;
        cmd.Parameters.AddWithValue("$room",room); cmd.Parameters.AddWithValue("$period",period);
        cmd.CommandText = "SELECT COUNT(*) FROM HopDong WHERE MaPhong=$room AND ConHieuLuc=1";
        if (Convert.ToInt64(await cmd.ExecuteScalarAsync()) == 0)
            throw new InvalidOperationException("Phòng không có người ở, không lập hóa đơn.");
        cmd.CommandText = "SELECT Id,DienMoi-DienCu,NuocMoi-NuocCu FROM DienNuoc WHERE MaPhong=$room AND Ky=$period";
        long meterId = 0;
        using (var reader = await cmd.ExecuteReaderAsync())
        {
            if (await reader.ReadAsync())
            {
                meterId = reader.GetInt64(0);
                if (electricity != reader.GetInt64(1) || water != reader.GetInt64(2))
                    throw new InvalidOperationException("Lượng sử dụng khác dữ liệu đã ghi. Hãy tải lại danh sách.");
            }
        }
        if (meterId == 0)
        {
            cmd.CommandText = "SELECT DienMoi,NuocMoi FROM DienNuoc WHERE MaPhong=$room ORDER BY Ky DESC LIMIT 1";
            long oldElectricity = 0, oldWater = 0;
            using (var reader = await cmd.ExecuteReaderAsync())
                if (await reader.ReadAsync()) { oldElectricity = reader.GetInt64(0); oldWater = reader.GetInt64(1); }
            long newElectricity = checked(oldElectricity + electricity), newWater = checked(oldWater + water);
            if (newElectricity > BillingBus.MaxReading || newWater > BillingBus.MaxReading)
                throw new ArgumentException("Chỉ số tích lũy vượt giới hạn lưu trữ.");
            await WriteMeterAsync(db,tx,new MeterInput(room,period,oldElectricity,newElectricity,oldWater,newWater));
            cmd.CommandText = "SELECT Id FROM DienNuoc WHERE MaPhong=$room AND Ky=$period";
            meterId = Convert.ToInt64(await cmd.ExecuteScalarAsync());
        }
        cmd.CommandText = """
            INSERT INTO HoaDon(DienNuocId,TienPhong,SoDien,DonGiaDien,SoNuoc,DonGiaNuoc)
            SELECT Id,$rent,DienMoi-DienCu,$er,NuocMoi-NuocCu,$wr FROM DienNuoc WHERE Id=$id
            ON CONFLICT(DienNuocId) DO NOTHING
            """;
        cmd.Parameters.AddWithValue("$id",meterId); cmd.Parameters.AddWithValue("$rent",rent);
        cmd.Parameters.AddWithValue("$er",electricityRate); cmd.Parameters.AddWithValue("$wr",waterRate);
        if (await cmd.ExecuteNonQueryAsync() != 1)
            throw new InvalidOperationException("Phòng và kỳ hạn này đã có hóa đơn.");
        tx.Commit(); // Dispose sẽ rollback cả phần điện nước nếu có lỗi trước commit.
    });

    public Task<List<InvoiceRow>> InvoicesAsync(string room, string period, bool debtOnly) => QueryAsync("""
        SELECT h.Id,d.MaPhong,d.Ky,h.TienPhong,h.SoDien,h.DonGiaDien,h.SoNuoc,h.DonGiaNuoc,h.DaThanhToan
        FROM HoaDon h JOIN DienNuoc d ON d.Id=h.DienNuocId
        WHERE ($room='' OR d.MaPhong=$room) AND ($period='' OR d.Ky=$period)
          AND ($debt=0 OR h.DaThanhToan=0) ORDER BY d.Ky DESC,d.MaPhong
        """, r => new InvoiceRow(r.GetInt64(0),r.GetString(1),r.GetString(2),r.GetInt64(3),
            r.GetInt64(4),r.GetInt64(5),r.GetInt64(6),r.GetInt64(7),r.GetBoolean(8)),
        ("$room",room),("$period",period),("$debt",debtOnly ? 1 : 0));

    public Task PayAsync(long invoiceId, string collector, string payer = "") => Task.Run(async () =>
    {
        using var db = _open();
        using var tx = db.BeginTransaction();
        try
        {
            using var cmd = db.CreateCommand();
            cmd.Transaction = tx;
            // Lệnh 1: ghi phiếu thu, chỉ lấy số tiền do DB tính từ hóa đơn chưa thanh toán.
            cmd.CommandText = """
                INSERT INTO ThanhToan(HoaDonId,SoTien,NgayThu,NguoiThu,NguoiNop)
                SELECT Id,TienPhong+SoDien*DonGiaDien+SoNuoc*DonGiaNuoc,$date,$collector,$payer
                FROM HoaDon WHERE Id=$id AND DaThanhToan=0
                ON CONFLICT(HoaDonId) DO NOTHING
                """;
            cmd.Parameters.AddWithValue("$id", invoiceId);
            cmd.Parameters.AddWithValue("$date",DateTimeOffset.UtcNow.ToString("O",CultureInfo.InvariantCulture));
            cmd.Parameters.AddWithValue("$collector",collector);
            cmd.Parameters.AddWithValue("$payer",payer);
            if (await cmd.ExecuteNonQueryAsync() != 1)
                throw new InvalidOperationException("Hóa đơn đã thanh toán hoặc không tồn tại. Hãy tải lại danh sách.");
            // Lệnh 2: nếu lệnh này lỗi, phiếu thu ở lệnh 1 cũng phải bị rollback.
            cmd.CommandText = "UPDATE HoaDon SET DaThanhToan=1 WHERE Id=$id AND DaThanhToan=0";
            if (await cmd.ExecuteNonQueryAsync() != 1)
                throw new InvalidOperationException("Trạng thái hóa đơn đã thay đổi.");
            tx.Commit();
        }
        catch { tx.Rollback(); throw; }
    });

    public Task<List<PaymentRow>> PaymentsAsync(string room, string period) => QueryAsync("""
        SELECT t.Id,h.Id,d.MaPhong,d.Ky,t.SoTien,t.NgayThu,t.NguoiThu,t.NguoiNop
        FROM ThanhToan t JOIN HoaDon h ON h.Id=t.HoaDonId JOIN DienNuoc d ON d.Id=h.DienNuocId
        WHERE h.DaThanhToan=1 AND ($room='' OR d.MaPhong=$room) AND ($period='' OR d.Ky=$period) ORDER BY t.NgayThu DESC,t.Id DESC
        """, r => new PaymentRow(r.GetInt64(0),r.GetInt64(1),r.GetString(2),r.GetString(3),r.GetInt64(4),
            DateTimeOffset.Parse(r.GetString(5),CultureInfo.InvariantCulture).ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss",CultureInfo.GetCultureInfo("vi-VN")),
            r.GetString(6),r.GetString(7)), ("$room",room),("$period",period));

    // Thống kê theo tháng THỰC THU (giờ địa phương), không theo kỳ hóa đơn.
    public async Task<List<RevenueRow>> RevenueAsync()
    {
        // Đọc ISO 8601 bằng .NET: winsqlite3 trên một số máy không xử lý được
        // timestamp có offset/độ chính xác cao trong hàm strftime.
        var rows = await QueryAsync("SELECT NgayThu,SoTien FROM ThanhToan", r =>
            (Month: DateTimeOffset.Parse(r.GetString(0),CultureInfo.InvariantCulture).ToLocalTime()
                .ToString("yyyy-MM",CultureInfo.InvariantCulture), Amount: r.GetInt64(1)));
        return rows.GroupBy(x => x.Month).OrderByDescending(g => g.Key)
            .Select(g => new RevenueRow(g.Key,g.LongCount(),g.Sum(x => (decimal)x.Amount))).ToList();
    }
    public Task<long> DebtAsync(string room) => Task.Run(async () =>
    {
        using var db = _open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT COALESCE(SUM(h.TienPhong+h.SoDien*h.DonGiaDien+h.SoNuoc*h.DonGiaNuoc),0)
            FROM HoaDon h JOIN DienNuoc d ON d.Id=h.DienNuocId WHERE d.MaPhong=$room AND h.DaThanhToan=0
            """;
        cmd.Parameters.AddWithValue("$room",room);
        return Convert.ToInt64(await cmd.ExecuteScalarAsync());
    });
    private Task<List<T>> QueryAsync<T>(string sql, Func<SqliteDataReader,T> map,
        params (string Name,object Value)[] parameters) => Task.Run(async () =>
    {
        using var db = _open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = sql;
        foreach (var p in parameters) cmd.Parameters.AddWithValue(p.Name,p.Value);
        using var reader = await cmd.ExecuteReaderAsync();
        var result = new List<T>();
        while (await reader.ReadAsync()) result.Add(map(reader));
        return result;
    });
}
