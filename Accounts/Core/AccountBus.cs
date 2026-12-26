using System.Security.Cryptography;

namespace Ktx.Accounts;

// Không lưu mật khẩu thật. CSDL chỉ giữ muối (Salt) và kết quả băm (Hash).
public sealed record Account(string TenDangNhap, string HoTen, byte[] Salt, byte[] Hash);

public interface IAccountDal
{
    Task CreateTableAsync();
    Task<int> CountAsync();
    Task InsertAsync(Account account);
    Task<Account?> FindAsync(string username);
}

public sealed class AccountBus(IAccountDal dal)
{
    // Tài khoản DÙNG THỬ cho bài tập, có ghi trong README. Không dùng cho hệ thống thật.
    public const string DemoUsername = "admin";
    public const string DemoPassword = "Ktx@2026";
    private const int Iterations = 600_000; // Lặp nhiều lần để việc dò mật khẩu chậm đi.

    // Người đang đăng nhập. MainForm đọc để hiện tên; null nghĩa là chưa đăng nhập.
    public Account? Current { get; private set; }

    // Tạo bảng nếu chưa có. Bảng còn trống thì thêm một tài khoản dùng thử.
    public async Task InitializeAsync()
    {
        await dal.CreateTableAsync();
        if (await dal.CountAsync() > 0) return;
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = await HashAsync(DemoPassword, salt);
        await dal.InsertAsync(new Account(DemoUsername, "Quản trị viên", salt, hash));
    }

    public async Task LoginAsync(string username, string password)
    {
        username = (username ?? "").Trim();
        password ??= "";
        if (username.Length == 0)
            throw new ArgumentException("Hãy nhập tên đăng nhập.") { Data = { ["Field"] = "TenDangNhap" } };
        if (password.Length == 0)
            throw new ArgumentException("Hãy nhập mật khẩu.") { Data = { ["Field"] = "MatKhau" } };

        // Băm mật khẩu vừa nhập với đúng muối đã lưu, rồi so sánh hai kết quả băm.
        var account = await dal.FindAsync(username);
        var hash = account is null ? [] : await HashAsync(password, account.Salt);
        if (account is null || !CryptographicOperations.FixedTimeEquals(account.Hash, hash))
            throw new InvalidOperationException("Tên đăng nhập hoặc mật khẩu không đúng.");
        Current = account;
    }

    public void Logout() => Current = null;

    // PBKDF2 có sẵn trong .NET. Task.Run để giao diện không bị đứng trong lúc tính.
    private static Task<byte[]> HashAsync(string password, byte[] salt) => Task.Run(() =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, 32));
}
