using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Ktx.Rooms;

public enum RoomFilter { All, Available, Full, Maintenance }

public sealed record RoomType(string MaLoai, string TenLoai, int SucChua, long GiaThue);

public sealed record RoomRow(string MaPhong, string MaLoai, string TenLoai, int SucChua,
    long GiaThue, bool BaoTri, int DangO)
{
    // Chỗ trống vật lý khác chỗ có thể nhận: phòng bảo trì không nhận thêm sinh viên.
    public int ChoTrong => Math.Max(0, SucChua - DangO);
    public int ChoCoTheNhan => BaoTri ? 0 : ChoTrong;
    public RoomFilter TrangThai => BaoTri ? RoomFilter.Maintenance
        : ChoTrong == 0 ? RoomFilter.Full : RoomFilter.Available;
    public string TenTrangThai => TrangThai switch
    {
        RoomFilter.Available => "Còn chỗ",
        RoomFilter.Full => "Đã đầy",
        _ => "Bảo trì"
    };
}

public interface IRoomDal
{
    Task<List<RoomRow>> ReadRoomsAsync();
    Task<List<RoomType>> ReadTypesAsync();
    Task<bool> WriteRoomAsync(string maPhong, string maLoai, bool baoTri, bool editing);
    Task<bool> WriteTypeAsync(RoomType type, bool editing);
}

public sealed class RoomBus
{
    private readonly IRoomDal _dal;
    public RoomBus(IRoomDal dal) => _dal = dal;

    public async Task<List<RoomRow>> GetRoomsAsync(RoomFilter filter = RoomFilter.All)
    {
        var rows = await _dal.ReadRoomsAsync();
        return filter == RoomFilter.All ? rows : rows.Where(row => row.TrangThai == filter).ToList();
    }

    public Task<List<RoomType>> GetTypesAsync() => _dal.ReadTypesAsync();

    public async Task SaveRoomAsync(string maPhong, string maLoai, bool baoTri, bool editing)
    {
        maPhong = Code(maPhong, "Mã phòng", "MaPhong");
        maLoai = Code(maLoai, "Mã loại phòng", "MaLoai");
        if (!await _dal.WriteRoomAsync(maPhong, maLoai, baoTri, editing))
        {
            throw new InvalidOperationException(editing
                ? "Không thể đổi phòng. Kiểm tra phòng, loại phòng và số người đang ở so với sức chứa mới."
                : "Mã phòng đã tồn tại hoặc loại phòng không còn hợp lệ.");
        }
    }

    public async Task SaveTypeAsync(RoomType type, bool editing)
    {
        var validated = type with
        {
            MaLoai = Code(type.MaLoai, "Mã loại phòng", "MaLoai"),
            TenLoai = (type.TenLoai ?? "").Trim()
        };
        if (validated.TenLoai.Length is < 1 or > 80)
            throw new ArgumentException("Tên loại phòng cần từ 1 đến 80 ký tự.") { Data = { ["Field"] = "TenLoai" } };
        if (validated.SucChua <= 0)
            throw new ArgumentException("Sức chứa phải lớn hơn 0.") { Data = { ["Field"] = "SucChua" } };
        if (validated.GiaThue <= 0)
            throw new ArgumentException("Giá thuê phải là số nguyên dương, tính bằng đồng.")
                { Data = { ["Field"] = "GiaThue" } };

        if (!await _dal.WriteTypeAsync(validated, editing))
        {
            throw new InvalidOperationException(editing
                ? "Không thể lưu. Kiểm tra loại phòng và không giảm sức chứa dưới số người đang ở tại bất kỳ phòng nào thuộc loại này."
                : "Mã loại phòng đã tồn tại.");
        }
    }

    private static string Code(string input, string label, string field)
    {
        var value = (input ?? "").Trim().ToUpperInvariant();
        if (value.Length is < 1 or > 20 ||
            value.Any(ch => !char.IsAsciiLetterOrDigit(ch) && ch != '-' && ch != '_'))
            throw new ArgumentException($"{label} cần 1–20 ký tự: chữ A–Z, số, dấu - hoặc _.")
                { Data = { ["Field"] = field } };
        return value;
    }
}
