using System.Globalization;
using System.Text;

namespace Ktx.Students;

public sealed record Student(string MaSV, string HoTen, string Lop, string? Phong = null)
{
    public string PhongHienThi => Phong ?? "Chưa ở";
}

public interface IStudentDal
{
    Task<List<Student>> SearchAsync(string normalizedQuery);
    Task<bool> ExistsAsync(string code);
    Task<bool> InsertAsync(Student student);
    Task<bool> UpdateAsync(Student student);
}

public sealed class StudentBus(IStudentDal dal)
{
    public async Task<List<Student>> SearchAsync(string query = "") =>
        await dal.SearchAsync(StudentText.SearchKey(query));

    public async Task SaveAsync(string code, string name, string classroom, bool editing)
    {
        var id = (code ?? "").Trim().ToUpperInvariant();
        if (id.Length is < 1 or > 20 || id.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-' && c != '_'))
            throw new ArgumentException("Mã sinh viên cần 1–20 ký tự: chữ A–Z, chữ số, dấu - hoặc _.")
                { Data = { ["Field"] = "MaSV" } };
        name = StudentText.Clean(name);
        classroom = StudentText.Clean(classroom);
        if (name.Length is < 1 or > 100)
            throw new ArgumentException("Họ tên cần từ 1 đến 100 ký tự.") { Data = { ["Field"] = "HoTen" } };
        if (classroom.Length > 30)
            throw new ArgumentException("Tên lớp không quá 30 ký tự.") { Data = { ["Field"] = "Lop" } };

        // Phòng không thuộc dữ liệu nhập. Chỉ TV2 thay đổi tình trạng lưu trú.
        var student = new Student(id, name, classroom);
        if (editing)
        {
            if (!await dal.UpdateAsync(student))
                throw new InvalidOperationException("Không tìm thấy sinh viên cần sửa. Hãy tải lại.");
            return;
        }

        // Kiểm tra trước để đưa thông báo rõ ràng; PK ở CSDL xử lý trường hợp
        // có thêm thao tác cùng mã sau lúc kiểm tra nhưng trước khi INSERT.
        if (await dal.ExistsAsync(id) || !await dal.InsertAsync(student))
            throw new InvalidOperationException($"Mã sinh viên {id} đã tồn tại. Chưa thêm dữ liệu.")
                { Data = { ["Field"] = "MaSV" } };
    }

}

internal static class StudentText
{
    internal static string Clean(string? value) => string.Join(" ",
        (value ?? "").Normalize(NormalizationForm.FormC).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    // Dùng cùng phép chuẩn hóa cho từ khóa và tên lưu trong SQLite; không sửa tên gốc.
    internal static string SearchKey(string? text)
    {
        var decomposed = Clean(text).ToUpperInvariant().Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
        return new string(decomposed.Where(c => CharUnicodeInfo.GetUnicodeCategory(c)
            != UnicodeCategory.NonSpacingMark).ToArray());
    }
}
