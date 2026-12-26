using System.Globalization;
using Ktx.Shared;
using Ktx.Students;
using Microsoft.Data.Sqlite;

namespace Ktx.Contracts;

// Giống StudentDal: mỗi thao tác mở một kết nối riêng trên luồng nền.
public sealed class ContractDal(DemoDb db) : IContractDal
{
    public Task InitializeAsync() => Task.Run(async () =>
    {
        using var connection = db.Open();
        using var cmd = connection.CreateCommand();
        // Ngày trả chỉ lưu ở HopDong.NgayTraPhong, không lưu lặp ở đây.
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS TraPhong (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                MaHD INTEGER NOT NULL UNIQUE REFERENCES HopDong(MaHD),
                NguoiLap TEXT NOT NULL CHECK(length(trim(NguoiLap)) BETWEEN 1 AND 80),
                GhiChu TEXT NOT NULL DEFAULT '' CHECK(length(GhiChu) <= 200)
            );
            """;
        await cmd.ExecuteNonQueryAsync();
    });

    public Task<List<Contract>> SearchAsync(string query, ContractFilter filter) => Task.Run(async () =>
    {
        using var connection = db.Open();
        connection.CreateFunction<string, string>("VI_KEY", StudentText.SearchKey, isDeterministic: true);
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT hd.MaHD, hd.MaSV, sv.HoTen, hd.MaPhong,
                   hd.NgayBatDau, hd.NgayKetThuc, hd.NgayTraPhong, hd.ConHieuLuc
            FROM HopDong hd JOIN SinhVien sv ON sv.MaSV=hd.MaSV
            WHERE ($q='' OR instr(sv.MaSV,$q)>0 OR instr(VI_KEY(sv.HoTen),$q)>0)
              AND ($all=1 OR hd.ConHieuLuc=$active)
            ORDER BY hd.MaHD DESC;
            """;
        cmd.Parameters.AddWithValue("$q", query);
        cmd.Parameters.AddWithValue("$all", filter == ContractFilter.All ? 1 : 0);
        cmd.Parameters.AddWithValue("$active", filter == ContractFilter.Active ? 1 : 0);
        var contracts = new List<Contract>();
        using var rows = await cmd.ExecuteReaderAsync();
        while (await rows.ReadAsync())
            contracts.Add(new Contract(rows.GetInt64(0), rows.GetString(1), rows.GetString(2), rows.GetString(3),
                ReadDate(rows, 4), ReadDate(rows, 5), ReadDate(rows, 6), rows.GetInt32(7) == 1));
        return contracts;
    });

    public Task CheckInAsync(string maSV, string maPhong, DateOnly ngayBatDau, DateOnly ngayKetThuc) => Task.Run(async () =>
    {
        using var connection = db.Open();
        // BeginTransaction giữ khóa ghi ngay từ đầu, nên số người ở không đổi giữa lúc kiểm tra và lúc ghi.
        using var tx = connection.BeginTransaction();
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.Parameters.AddWithValue("$student", maSV);
        cmd.Parameters.AddWithValue("$room", maPhong);

        cmd.CommandText = "SELECT COUNT(*) FROM SinhVien WHERE MaSV=$student;";
        if (Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 0)
            throw new InvalidOperationException($"Không tìm thấy sinh viên {maSV}.") { Data = { ["Field"] = "MaSV" } };

        cmd.CommandText = "SELECT COUNT(*) FROM HopDong WHERE MaSV=$student AND ConHieuLuc=1;";
        if (Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0)
            throw new InvalidOperationException($"Sinh viên {maSV} đang có hợp đồng hiệu lực.")
                { Data = { ["Field"] = "MaSV" } };

        // Ngày dạng yyyy-MM-dd nên so sánh chuỗi cũng đúng thứ tự thời gian.
        cmd.Parameters.AddWithValue("$start", DateText(ngayBatDau));
        cmd.CommandText = "SELECT COUNT(*) FROM HopDong WHERE MaSV=$student AND NgayTraPhong>$start;";
        if (Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0)
            throw new InvalidOperationException("Không được trước ngày trả phòng lần trước của sinh viên.")
                { Data = { ["Field"] = "NgayBatDau" } };

        cmd.CommandText = """
            SELECT p.BaoTri, l.SucChua,
                   (SELECT COUNT(*) FROM HopDong h WHERE h.MaPhong=p.MaPhong AND h.ConHieuLuc=1)
            FROM Phong p JOIN LoaiPhong l ON l.MaLoai=p.MaLoai
            WHERE p.MaPhong=$room;
            """;
        using (var rows = await cmd.ExecuteReaderAsync())
        {
            if (!await rows.ReadAsync())
                throw new InvalidOperationException($"Không tìm thấy phòng {maPhong}.")
                    { Data = { ["Field"] = "MaPhong" } };
            if (rows.GetInt32(0) == 1)
                throw new InvalidOperationException($"Phòng {maPhong} đang bảo trì, không nhận sinh viên.")
                    { Data = { ["Field"] = "MaPhong" } };
            if (rows.GetInt32(2) >= rows.GetInt32(1))
                throw new InvalidOperationException($"Phòng {maPhong} đã đủ người.")
                    { Data = { ["Field"] = "MaPhong" } };
        }

        cmd.CommandText = """
            INSERT INTO HopDong(MaSV, MaPhong, NgayBatDau, NgayKetThuc, ConHieuLuc)
            VALUES($student, $room, $start, $end, 1);
            """;
        cmd.Parameters.AddWithValue("$end", DateText(ngayKetThuc));
        await cmd.ExecuteNonQueryAsync();
        tx.Commit(); // Có lỗi trước dòng này thì Dispose của tx tự rollback.
    });

    public Task<CheckOutInfo> CheckOutInfoAsync(long maHD) => Task.Run(async () =>
    {
        using var connection = db.Open();
        using var cmd = connection.CreateCommand();
        cmd.Parameters.AddWithValue("$id", maHD);
        await ReadActiveStartDateAsync(cmd);
        return await ReadCheckOutInfoAsync(cmd);
    });

    public Task CheckOutAsync(long maHD, DateOnly ngayTra, string nguoiLap, string ghiChu) => Task.Run(async () =>
    {
        using var connection = db.Open();
        using var tx = connection.BeginTransaction();
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.Parameters.AddWithValue("$id", maHD);

        // Đọc lại trong giao dịch vì dữ liệu trên màn hình có thể đã cũ.
        var ngayBatDau = await ReadActiveStartDateAsync(cmd);
        if (ngayBatDau is not null && ngayTra < ngayBatDau)
            throw new InvalidOperationException("Ngày trả phòng không được trước ngày bắt đầu hợp đồng.")
                { Data = { ["Field"] = "NgayTraPhong" } };

        var info = await ReadCheckOutInfoAsync(cmd);
        if (info.CongNo > 0 && info.SoNguoiDangO == 1)
            throw new InvalidOperationException(
                "Phòng còn hóa đơn chưa thanh toán và đây là người cuối cùng trong phòng. Hãy thu tiền trước khi trả phòng.");

        // Lệnh ghi 1: thêm phiếu trả phòng.
        cmd.CommandText = "INSERT INTO TraPhong(MaHD, NguoiLap, GhiChu) VALUES($id, $creator, $note);";
        cmd.Parameters.AddWithValue("$creator", nguoiLap);
        cmd.Parameters.AddWithValue("$note", ghiChu);
        await cmd.ExecuteNonQueryAsync();

        // Lệnh ghi 2: kết thúc hợp đồng. Lệnh này lỗi thì phiếu ở lệnh 1 cũng bị rollback.
        cmd.CommandText = "UPDATE HopDong SET ConHieuLuc=0, NgayTraPhong=$date WHERE MaHD=$id AND ConHieuLuc=1;";
        cmd.Parameters.AddWithValue("$date", DateText(ngayTra));
        if (await cmd.ExecuteNonQueryAsync() != 1)
            throw new InvalidOperationException("Hợp đồng đã thay đổi. Hãy tải lại danh sách.");
        tx.Commit();
    });

    // Hai hàm dưới dùng chung cho xem trước và trả phòng. cmd phải có sẵn tham số $id.
    // Trả về ngày bắt đầu, hoặc NULL với hợp đồng mẫu cũ; báo lỗi nếu hợp đồng không còn hiệu lực.
    private static async Task<DateOnly?> ReadActiveStartDateAsync(SqliteCommand cmd)
    {
        cmd.CommandText = "SELECT NgayBatDau, ConHieuLuc FROM HopDong WHERE MaHD=$id;";
        using var rows = await cmd.ExecuteReaderAsync();
        if (!await rows.ReadAsync())
            throw new InvalidOperationException("Không tìm thấy hợp đồng. Hãy tải lại danh sách.");
        if (rows.GetInt32(1) == 0)
            throw new InvalidOperationException("Hợp đồng đã kết thúc, không thể trả phòng lần nữa.");
        return ReadDate(rows, 0);
    }

    // Nợ tính cho cả phòng. Số người đang ở gồm cả sinh viên của hợp đồng này.
    private static async Task<CheckOutInfo> ReadCheckOutInfoAsync(SqliteCommand cmd)
    {
        cmd.CommandText = """
            SELECT (SELECT COALESCE(SUM(h.TienPhong+h.SoDien*h.DonGiaDien+h.SoNuoc*h.DonGiaNuoc),0)
                    FROM HoaDon h JOIN DienNuoc d ON d.Id=h.DienNuocId
                    WHERE d.MaPhong=hd.MaPhong AND h.DaThanhToan=0),
                   (SELECT COUNT(*) FROM HopDong o WHERE o.MaPhong=hd.MaPhong AND o.ConHieuLuc=1)
            FROM HopDong hd WHERE hd.MaHD=$id;
            """;
        using var rows = await cmd.ExecuteReaderAsync();
        await rows.ReadAsync();
        return new CheckOutInfo(rows.GetInt64(0), rows.GetInt32(1));
    }

    private static string DateText(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static DateOnly? ReadDate(SqliteDataReader rows, int column) => rows.IsDBNull(column) ? null
        : DateOnly.ParseExact(rows.GetString(column), "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
