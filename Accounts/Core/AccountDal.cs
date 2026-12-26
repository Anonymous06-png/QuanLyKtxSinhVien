using Ktx.Shared;

namespace Ktx.Accounts;

// Giống StudentDal: mỗi thao tác mở một kết nối riêng trên luồng nền.
public sealed class AccountDal(DemoDb db) : IAccountDal
{
    public Task CreateTableAsync() => Task.Run(async () =>
    {
        using var connection = db.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS TaiKhoan (
                TenDangNhap TEXT PRIMARY KEY NOT NULL COLLATE NOCASE
                    CHECK(length(trim(TenDangNhap)) BETWEEN 1 AND 50),
                HoTen TEXT NOT NULL CHECK(length(trim(HoTen)) BETWEEN 1 AND 100),
                Salt BLOB NOT NULL,
                Hash BLOB NOT NULL
            );
            """;
        await cmd.ExecuteNonQueryAsync();
    });

    public Task<int> CountAsync() => Task.Run(async () =>
    {
        using var connection = db.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM TaiKhoan;";
        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    });

    public Task InsertAsync(Account account) => Task.Run(async () =>
    {
        using var connection = db.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO TaiKhoan(TenDangNhap, HoTen, Salt, Hash) VALUES($user, $name, $salt, $hash)
            ON CONFLICT(TenDangNhap) DO NOTHING;
            """;
        cmd.Parameters.AddWithValue("$user", account.TenDangNhap);
        cmd.Parameters.AddWithValue("$name", account.HoTen);
        cmd.Parameters.AddWithValue("$salt", account.Salt);
        cmd.Parameters.AddWithValue("$hash", account.Hash);
        await cmd.ExecuteNonQueryAsync();
    });

    public Task<Account?> FindAsync(string username) => Task.Run(async () =>
    {
        using var connection = db.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT TenDangNhap, HoTen, Salt, Hash FROM TaiKhoan WHERE TenDangNhap=$user;";
        cmd.Parameters.AddWithValue("$user", username);
        using var rows = await cmd.ExecuteReaderAsync();
        return await rows.ReadAsync()
            ? new Account(rows.GetString(0), rows.GetString(1),
                rows.GetFieldValue<byte[]>(2), rows.GetFieldValue<byte[]>(3))
            : null;
    });
}
