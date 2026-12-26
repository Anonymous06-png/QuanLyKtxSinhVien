using System.Collections.Generic;
using System.Threading.Tasks;
using Ktx.Shared;
using Microsoft.Data.Sqlite;

namespace Ktx.Rooms;

// Adapter cho CSDL SQLite mẫu. Khi ghép TV2, thay adapter và dùng chung quy tắc
// xác định hợp đồng hiệu lực. Không cập nhật thêm cột đếm chỗ trống.
// Microsoft.Data.Sqlite thực thi các phương thức async đồng bộ: chuyển cả vòng đời
// kết nối sang luồng nền, không chia sẻ một SqliteConnection giữa các luồng.
public sealed class RoomDal : IRoomDal
{
    private readonly DemoDb _db;
    public RoomDal(DemoDb db) => _db = db;

    public Task<List<RoomRow>> ReadRoomsAsync() => Task.Run(async () =>
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT p.MaPhong, l.MaLoai, l.TenLoai, l.SucChua, l.GiaThue, p.BaoTri,
                   (SELECT COUNT(*) FROM HopDong h
                    WHERE h.MaPhong = p.MaPhong AND h.ConHieuLuc = 1) AS DangO
            FROM Phong p JOIN LoaiPhong l ON l.MaLoai = p.MaLoai
            ORDER BY p.MaPhong;
            """;
        var rows = new List<RoomRow>();
        using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            rows.Add(new RoomRow(reader.GetString(0), reader.GetString(1), reader.GetString(2),
                reader.GetInt32(3), reader.GetInt64(4), reader.GetInt32(5) == 1, reader.GetInt32(6)));
        return rows;
    });

    public Task<List<RoomType>> ReadTypesAsync() => Task.Run(async () =>
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT MaLoai, TenLoai, SucChua, GiaThue FROM LoaiPhong ORDER BY MaLoai;
            """;
        var rows = new List<RoomType>();
        using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            rows.Add(new RoomType(reader.GetString(0), reader.GetString(1),
                reader.GetInt32(2), reader.GetInt64(3)));
        return rows;
    });

    public Task<bool> WriteRoomAsync(string maPhong, string maLoai, bool baoTri, bool editing)
        => Task.Run(async () =>
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        // Kiểm tra và ghi bằng một lệnh để không bị sai khi số người ở vừa đổi.
        command.CommandText = editing ? """
            UPDATE Phong SET MaLoai = $type, BaoTri = $maintenance
            WHERE MaPhong = $id
              AND (SELECT SucChua FROM LoaiPhong WHERE MaLoai = $type)
                  >= (SELECT COUNT(*) FROM HopDong WHERE MaPhong = $id AND ConHieuLuc = 1);
            """ : """
            INSERT INTO Phong (MaPhong, MaLoai, BaoTri)
            SELECT $id, MaLoai, $maintenance FROM LoaiPhong WHERE MaLoai = $type
            ON CONFLICT(MaPhong) DO NOTHING;
            """;
        command.Parameters.AddWithValue("$id", maPhong);
        command.Parameters.AddWithValue("$type", maLoai);
        command.Parameters.AddWithValue("$maintenance", baoTri ? 1 : 0);
        return await command.ExecuteNonQueryAsync() == 1;
    });

    public Task<bool> WriteTypeAsync(RoomType type, bool editing) => Task.Run(async () =>
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        // Không hạ sức chứa nếu có dù chỉ một phòng vượt giới hạn mới.
        command.CommandText = editing ? """
            UPDATE LoaiPhong SET TenLoai = $name, SucChua = $capacity, GiaThue = $price
            WHERE MaLoai = $type AND NOT EXISTS (
                SELECT 1 FROM Phong p JOIN HopDong h ON h.MaPhong = p.MaPhong
                WHERE p.MaLoai = $type AND h.ConHieuLuc = 1
                GROUP BY p.MaPhong HAVING COUNT(*) > $capacity
            );
            """ : """
            INSERT INTO LoaiPhong (MaLoai, TenLoai, SucChua, GiaThue)
            VALUES ($type, $name, $capacity, $price) ON CONFLICT(MaLoai) DO NOTHING;
            """;
        command.Parameters.AddWithValue("$type", type.MaLoai);
        command.Parameters.AddWithValue("$name", type.TenLoai);
        command.Parameters.AddWithValue("$capacity", type.SucChua);
        command.Parameters.AddWithValue("$price", type.GiaThue);
        return await command.ExecuteNonQueryAsync() == 1;
    });
}
