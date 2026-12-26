using Ktx.Shared;
using Microsoft.Data.Sqlite;

namespace Ktx.Students;

// SQLite thực hiện I/O đồng bộ dù gọi API Async. Mỗi Task.Run dùng một
// kết nối riêng trên luồng nền, không giữ luồng giao diện trong lúc truy vấn.
public sealed class StudentDal(DemoDb db) : IStudentDal
{
    public Task<List<Student>> SearchAsync(string normalizedQuery) => Task.Run(async () =>
    {
        using var connection = db.Open();
        connection.CreateFunction<string, string>("VI_KEY", StudentText.SearchKey, isDeterministic: true);
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT sv.MaSV, sv.HoTen, sv.Lop, hd.MaPhong
            FROM SinhVien sv
            LEFT JOIN HopDong hd ON sv.MaSV=hd.MaSV AND hd.ConHieuLuc=1
            WHERE $q='' OR instr(sv.MaSV,$q)>0 OR instr(VI_KEY(sv.HoTen),$q)>0
            ORDER BY sv.MaSV;
            """;
        cmd.Parameters.AddWithValue("$q", normalizedQuery);
        var students = new List<Student>();
        using var rows = await cmd.ExecuteReaderAsync();
        while (await rows.ReadAsync())
            students.Add(new Student(rows.GetString(0), rows.GetString(1), rows.GetString(2),
                rows.IsDBNull(3) ? null : rows.GetString(3)));
        return students;
    });

    public Task<bool> ExistsAsync(string code) => Task.Run(async () =>
    {
        using var connection = db.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT 1 FROM SinhVien WHERE MaSV=$code LIMIT 1;";
        cmd.Parameters.AddWithValue("$code", code);
        return await cmd.ExecuteScalarAsync() is not null;
    });

    public Task<bool> InsertAsync(Student student) => ExecuteWriteAsync(student, """
        INSERT INTO SinhVien(MaSV, HoTen, Lop) VALUES($code, $name, $class)
        ON CONFLICT(MaSV) DO NOTHING;
        """);

    public Task<bool> UpdateAsync(Student student) => ExecuteWriteAsync(student, """
        UPDATE SinhVien SET HoTen=$name, Lop=$class WHERE MaSV=$code;
        """);

    private Task<bool> ExecuteWriteAsync(Student student, string sql) => Task.Run(async () =>
    {
        using var connection = db.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("$code", student.MaSV);
        cmd.Parameters.AddWithValue("$name", student.HoTen);
        cmd.Parameters.AddWithValue("$class", student.Lop);
        return await cmd.ExecuteNonQueryAsync() == 1;
    });
}
