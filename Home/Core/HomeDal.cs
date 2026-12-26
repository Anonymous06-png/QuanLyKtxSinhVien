using Ktx.Shared;

namespace Ktx.Home;

// Giống StudentDal: mỗi thao tác mở một kết nối riêng trên luồng nền.
public sealed class HomeDal(DemoDb db) : IHomeDal
{
    // Phòng còn chỗ theo đúng quy tắc của RoomRow.TrangThai: không bảo trì và chưa đủ người.
    public Task<HomeStats> ReadStatsAsync() => Task.Run(async () =>
    {
        using var connection = db.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT (SELECT COUNT(*) FROM HopDong WHERE ConHieuLuc=1),
                   (SELECT COUNT(*) FROM Phong p JOIN LoaiPhong l ON l.MaLoai=p.MaLoai
                    WHERE p.BaoTri=0 AND l.SucChua >
                        (SELECT COUNT(*) FROM HopDong h WHERE h.MaPhong=p.MaPhong AND h.ConHieuLuc=1));
            """;
        using var rows = await cmd.ExecuteReaderAsync();
        await rows.ReadAsync();
        return new HomeStats(rows.GetInt32(0), rows.GetInt32(1));
    });
}
