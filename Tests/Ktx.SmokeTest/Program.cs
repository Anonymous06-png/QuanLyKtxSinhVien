using System.Text;
using Ktx.Accounts;
using Ktx.Contracts;
using Ktx.Home;
using Ktx.Shared;
using Ktx.TV3;
using Microsoft.Data.Sqlite;

namespace Ktx.SmokeTest;

// Mỗi ca chạy trên một file database tạm mới, không đụng tới database của app.
internal static class Program
{
    private static readonly DateOnly HomNay = DateOnly.FromDateTime(DateTime.Today);
    private static readonly DateOnly HetHan = HomNay.AddMonths(6);
    private static int _pass, _fail;

    private static async Task<int> Main()
    {
        Console.OutputEncoding = Encoding.UTF8;

        // Khởi tạo
        await RunAsync("Khởi tạo hai lần không lỗi, giữ 4 hợp đồng mẫu có ngày NULL, user_version = 2", async t =>
        {
            await t.InitializeAsync();
            var rows = await t.Contracts.SearchAsync();
            Equal(4, rows.Count, "số hợp đồng mẫu");
            Check(rows.All(c => c.NgayBatDau is null && c.NgayKetThuc is null && c.NgayTraPhong is null),
                "ngày của hợp đồng mẫu phải là NULL");
            Equal(2L, await t.NumberAsync("PRAGMA user_version;"), "user_version");
            Equal(0L, await t.NumberAsync("SELECT COUNT(*) FROM TraPhong;"), "số phiếu trả phòng");
        });

        // Nhận phòng
        await RunAsync("SV005 vào B201 thành công", async t =>
        {
            await t.Contracts.CheckInAsync(" sv005 ", "b201", HomNay, HetHan);
            var c = (await t.Contracts.SearchAsync("SV005")).Single();
            Equal("B201", c.MaPhong, "phòng");
            Equal<DateOnly?>(HomNay, c.NgayBatDau, "ngày bắt đầu");
            Equal<DateOnly?>(HetHan, c.NgayKetThuc, "ngày kết thúc");
            Equal<DateOnly?>(null, c.NgayTraPhong, "ngày trả phòng");
            Equal("Đang ở", c.TrangThai, "trạng thái");
        });
        await RunAsync("SV001 vào B201 bị chặn vì đang có hợp đồng", t => BlockedCheckInAsync(t,
            "SV001", "B201", HomNay, HetHan, "đang có hợp đồng"));
        await RunAsync("SV005 vào A102 bị chặn vì phòng đầy", t => BlockedCheckInAsync(t,
            "SV005", "A102", HomNay, HetHan, "đủ người"));
        await RunAsync("SV005 vào A103 bị chặn vì bảo trì", t => BlockedCheckInAsync(t,
            "SV005", "A103", HomNay, HetHan, "bảo trì"));
        await RunAsync("Sinh viên không tồn tại bị chặn", t => BlockedCheckInAsync(t,
            "SV999", "B201", HomNay, HetHan, "Không tìm thấy sinh viên"));
        await RunAsync("Phòng không tồn tại bị chặn", t => BlockedCheckInAsync(t,
            "SV005", "Z999", HomNay, HetHan, "Không tìm thấy phòng"));
        await RunAsync("Ngày kết thúc trước ngày bắt đầu bị chặn", t => BlockedCheckInAsync(t,
            "SV005", "B201", HomNay, HomNay.AddDays(-1), "Ngày kết thúc"));
        await RunAsync("Ngày bắt đầu ở tương lai bị chặn", t => BlockedCheckInAsync(t,
            "SV005", "B201", HomNay.AddDays(1), HetHan, "Ngày bắt đầu"));
        await RunAsync("Mã sinh viên hoặc mã phòng trống bị chặn", async t =>
        {
            await BlockedCheckInAsync(t, " ", "B201", HomNay, HetHan, "mã sinh viên");
            await BlockedCheckInAsync(t, "SV005", " ", HomNay, HetHan, "mã phòng");
        });

        await RunAsync("Nhận lại phòng: trước ngày trả lần trước bị chặn, đúng ngày trả thì được", async t =>
        {
            await t.Contracts.CheckOutAsync(await t.ActiveIdAsync("SV001"), HomNay.AddDays(-2), "Quản lý A");
            await BlockedCheckInAsync(t, "SV001", "B201", HomNay.AddDays(-3), HetHan, "lần trước");
            await t.Contracts.CheckInAsync("SV001", "B201", HomNay.AddDays(-2), HetHan);
            Equal(2, (await t.Contracts.SearchAsync("SV001")).Count, "số hợp đồng trong lịch sử của SV001");
        });

        // Trả phòng
        await RunAsync("A102 còn nợ: SV002 trả được, SV003 bị chặn, thanh toán xong SV003 trả được", async t =>
        {
            await t.Billing.CreateRoomInvoiceAsync("A102", "2026-01", 10, 5, 1_600_000, 3_000, 10_000);
            var sv002 = await t.ActiveIdAsync("SV002");
            var sv003 = await t.ActiveIdAsync("SV003");
            Equal(new CheckOutInfo(1_680_000, 2), await t.Contracts.CheckOutInfoAsync(sv002), "nợ và số người");
            await t.Contracts.CheckOutAsync(sv002, HomNay, "Quản lý A");

            Equal(new CheckOutInfo(1_680_000, 1), await t.Contracts.CheckOutInfoAsync(sv003), "nợ và số người");
            await ThrowsAsync<InvalidOperationException>(
                () => t.Contracts.CheckOutAsync(sv003, HomNay, "Quản lý A"), "người cuối cùng");
            Equal(sv003, await t.ActiveIdAsync("SV003"), "hợp đồng SV003 vẫn hiệu lực");

            var invoice = (await t.Billing.InvoicesAsync("A102")).Single();
            await t.Billing.PayAsync(invoice.Id, "Quản lý A");
            await t.Contracts.CheckOutAsync(sv003, HomNay, "Quản lý A");
            Equal(0L, await t.NumberAsync("SELECT COUNT(*) FROM HopDong WHERE MaPhong='A102' AND ConHieuLuc=1;"),
                "số người còn ở A102");
        });
        await RunAsync("Sau khi trả: hết hiệu lực, đúng ngày trả, có một phiếu; trả lần hai bị chặn", async t =>
        {
            var id = await t.ActiveIdAsync("SV001");
            await t.Contracts.CheckOutAsync(id, HomNay, " Quản lý A ", " Trả sớm ");
            var c = (await t.Contracts.SearchAsync("SV001")).Single();
            Check(!c.ConHieuLuc, "ConHieuLuc phải là 0");
            Equal("Đã kết thúc", c.TrangThai, "trạng thái");
            Equal<DateOnly?>(HomNay, c.NgayTraPhong, "ngày trả phòng");
            Equal(1L, await t.NumberAsync("""
                SELECT COUNT(*) FROM TraPhong WHERE MaHD=1 AND NguoiLap='Quản lý A' AND GhiChu='Trả sớm';
                """), "phiếu trả phòng đúng nội dung");

            await ThrowsAsync<InvalidOperationException>(
                () => t.Contracts.CheckOutAsync(id, HomNay, "Quản lý A"), "đã kết thúc");
            Equal(1L, await t.NumberAsync("SELECT COUNT(*) FROM TraPhong;"), "số phiếu sau lần trả thứ hai");
        });
        await RunAsync("Rollback: lệnh ghi thứ hai lỗi thì không còn phiếu, hợp đồng vẫn hiệu lực", async t =>
        {
            await t.ExecuteAsync("""
                CREATE TRIGGER TR_Test_LoiCapNhat BEFORE UPDATE OF ConHieuLuc ON HopDong
                BEGIN SELECT RAISE(ABORT, 'Lỗi giả lập ở lệnh thứ hai'); END;
                """);
            var id = await t.ActiveIdAsync("SV001");
            await ThrowsAsync<SqliteException>(
                () => t.Contracts.CheckOutAsync(id, HomNay, "Quản lý A"), "Lỗi giả lập");
            Equal(0L, await t.NumberAsync("SELECT COUNT(*) FROM TraPhong;"), "số phiếu trả phòng");
            Equal(id, await t.ActiveIdAsync("SV001"), "hợp đồng vẫn hiệu lực");
        });
        await RunAsync("Ngày trả trước ngày bắt đầu hoặc ở tương lai bị chặn", async t =>
        {
            await t.Contracts.CheckInAsync("SV005", "B201", HomNay, HetHan);
            var id = await t.ActiveIdAsync("SV005");
            await ThrowsAsync<InvalidOperationException>(
                () => t.Contracts.CheckOutAsync(id, HomNay.AddDays(-1), "Quản lý A"), "trước ngày bắt đầu");
            await ThrowsAsync<ArgumentException>(
                () => t.Contracts.CheckOutAsync(id, HomNay.AddDays(1), "Quản lý A"), "tương lai");
            Equal(id, await t.ActiveIdAsync("SV005"), "hợp đồng vẫn hiệu lực");
        });
        await RunAsync("Người lập trống hoặc quá 80 ký tự, ghi chú quá 200 ký tự bị chặn", async t =>
        {
            var id = await t.ActiveIdAsync("SV001");
            await ThrowsAsync<ArgumentException>(() => t.Contracts.CheckOutAsync(id, HomNay, "  "), "người lập");
            await ThrowsAsync<ArgumentException>(
                () => t.Contracts.CheckOutAsync(id, HomNay, new string('a', 81)), "người lập");
            await ThrowsAsync<ArgumentException>(
                () => t.Contracts.CheckOutAsync(id, HomNay, "Quản lý A", new string('a', 201)), "Ghi chú");
            await t.Contracts.CheckOutAsync(id, HomNay, new string('a', 80), new string('a', 200));
        });
        await RunAsync("Hợp đồng quá hạn vẫn hiệu lực cho đến khi trả phòng", async t =>
        {
            await t.Contracts.CheckInAsync("SV005", "B201", HomNay.AddDays(-60), HomNay.AddDays(-30));
            await t.InitializeAsync();
            var id = await t.ActiveIdAsync("SV005");
            await t.Contracts.CheckOutAsync(id, HomNay, "Quản lý A");
            Equal(0L, await t.NumberAsync("SELECT COUNT(*) FROM HopDong WHERE MaSV='SV005' AND ConHieuLuc=1;"),
                "số hợp đồng hiệu lực");
        });

        // Hóa đơn
        await RunAsync("Lập hóa đơn phòng trống B201 bị chặn", async t =>
        {
            await ThrowsAsync<InvalidOperationException>(
                () => t.Billing.CreateRoomInvoiceAsync("B201", "2026-01", 10, 5, 1_200_000, 3_000, 10_000),
                "Phòng không có người ở, không lập hóa đơn.");
            Equal(0L, await t.NumberAsync("SELECT COUNT(*) FROM DienNuoc;"), "số bản ghi điện nước");
        });

        // Tra cứu
        await RunAsync("Tìm \"nguyen\" ra SV001, tìm \"do thuy\" ra SV004", async t =>
        {
            Equal("SV001", (await t.Contracts.SearchAsync("nguyen")).Single().MaSV, "kết quả tìm nguyen");
            Equal("SV004", (await t.Contracts.SearchAsync("do thuy")).Single().MaSV, "kết quả tìm do thuy");
        });
        await RunAsync("Lọc Active ra 3, Ended ra 1, mới nhất ở trên", async t =>
        {
            Equal(3, (await t.Contracts.SearchAsync("", ContractFilter.Active)).Count, "số hợp đồng Active");
            Equal(1, (await t.Contracts.SearchAsync("", ContractFilter.Ended)).Count, "số hợp đồng Ended");
            var ids = (await t.Contracts.SearchAsync()).Select(c => c.MaHD);
            Check(ids.SequenceEqual([4L, 3L, 2L, 1L]), "thứ tự phải là 4, 3, 2, 1");
        });

        // Trang chủ
        await RunAsync("Thống kê: ban đầu 3 sinh viên, 2 phòng còn chỗ; SV005 vào B201 thì 4 và 2; A102 bớt người thì 3 và 3", async t =>
        {
            Equal(new HomeStats(3, 2), await t.Home.GetStatsAsync(), "số liệu ban đầu");
            await t.Contracts.CheckInAsync("SV005", "B201", HomNay, HetHan);
            Equal(new HomeStats(4, 2), await t.Home.GetStatsAsync(), "sau khi nhận phòng");
            await t.Contracts.CheckOutAsync(await t.ActiveIdAsync("SV002"), HomNay, "Quản lý A");
            Equal(new HomeStats(3, 3), await t.Home.GetStatsAsync(), "sau khi trả phòng");
        });

        // Đăng nhập
        await RunAsync("Đăng nhập đúng thì được, tên không phân biệt hoa thường; đăng xuất thì hết phiên", async t =>
        {
            Check(t.Accounts.Current is null, "chưa đăng nhập thì Current phải là null");
            await t.Accounts.LoginAsync(" ADMIN ", AccountBus.DemoPassword);
            Equal("Quản trị viên", t.Accounts.Current?.HoTen, "người đang đăng nhập");
            t.Accounts.Logout();
            Check(t.Accounts.Current is null, "đăng xuất thì Current phải là null");
        });
        await RunAsync("Sai mật khẩu, sai tên hoặc để trống đều bị chặn", async t =>
        {
            await ThrowsAsync<InvalidOperationException>(() => t.Accounts.LoginAsync("admin", "ktx@2026"), "không đúng");
            await ThrowsAsync<InvalidOperationException>(
                () => t.Accounts.LoginAsync("khongco", AccountBus.DemoPassword), "không đúng");
            await ThrowsAsync<InvalidOperationException>(() => t.Accounts.LoginAsync("' OR 1=1 --", "x"), "không đúng");
            await ThrowsAsync<ArgumentException>(() => t.Accounts.LoginAsync(" ", "x"), "tên đăng nhập");
            await ThrowsAsync<ArgumentException>(() => t.Accounts.LoginAsync("admin", ""), "mật khẩu");
            Check(t.Accounts.Current is null, "bị chặn thì Current phải là null");
        });
        await RunAsync("Khởi tạo lại không tạo thêm tài khoản; CSDL không lưu mật khẩu thật", async t =>
        {
            await t.InitializeAsync();
            Equal(1L, await t.NumberAsync("SELECT COUNT(*) FROM TaiKhoan;"), "số tài khoản");
            Equal(1L, await t.NumberAsync("""
                SELECT COUNT(*) FROM TaiKhoan WHERE length(Salt)=16 AND length(Hash)=32
                    AND instr(Hash, CAST('Ktx@2026' AS BLOB))=0;
                """), "tài khoản chỉ có muối và kết quả băm");
        });
        await RunAsync("Database của bản cũ chưa có bảng TaiKhoan: mở được, giữ dữ liệu, đăng nhập được", async t =>
        {
            await t.Contracts.CheckInAsync("SV005", "B201", HomNay, HetHan);
            await t.ExecuteAsync("DROP TABLE TaiKhoan;");
            await t.InitializeAsync();
            Equal(5, (await t.Contracts.SearchAsync()).Count, "số hợp đồng sau khi mở lại");
            Equal(2L, await t.NumberAsync("PRAGMA user_version;"), "user_version");
            await t.Accounts.LoginAsync(AccountBus.DemoUsername, AccountBus.DemoPassword);
        });

        // Trang chủ
        await RunAsync("Hợp đồng sắp hết hạn: chỉ lấy hợp đồng còn hiệu lực, quá hạn hoặc còn tối đa 30 ngày", async t =>
        {
            Equal(0, (await t.Contracts.EndingSoonAsync()).Count, "hợp đồng mẫu chưa rõ ngày thì không tính");
            await t.Contracts.CheckInAsync("SV004", "B201", HomNay.AddDays(-40), HomNay.AddDays(30));
            await t.Contracts.CheckInAsync("SV005", "B201", HomNay.AddDays(-40), HomNay.AddDays(31));
            Equal("30 ngày", (await t.Contracts.EndingSoonAsync()).Single().ConLai, "chỉ có SV004, còn lại");
            await t.ExecuteAsync($"UPDATE HopDong SET NgayKetThuc = '{HomNay.AddDays(-2):yyyy-MM-dd}' WHERE MaSV = 'SV005';");
            var rows = await t.Contracts.EndingSoonAsync();
            Equal("Quá 2 ngày", rows[0].ConLai, "quá hạn đứng đầu");
            await t.Contracts.CheckOutAsync(await t.ActiveIdAsync("SV005"), HomNay, "Kỳ", "");
            Equal(1, (await t.Contracts.EndingSoonAsync()).Count, "đã trả phòng thì không còn trong danh sách");
        });
        await RunAsync("Phòng còn nợ và doanh thu tháng này đổi đúng sau khi thu tiền", async t =>
        {
            Equal(0, (await t.Billing.DebtRoomsAsync()).Count, "chưa có hóa đơn");
            Equal(0m, await t.Billing.RevenueThisMonthAsync(), "chưa có doanh thu");
            await t.Billing.CreateRoomInvoiceAsync("A101", "2026-01", 10, 5, 1_200_000, 3_000, 10_000);
            var debt = (await t.Billing.DebtRoomsAsync()).Single();
            Equal("A101", debt.MaPhong, "phòng nợ");
            Equal(1, debt.SoHoaDon, "số hóa đơn nợ");
            var invoice = (await t.Billing.InvoicesAsync("", "", true)).Single();
            Equal(invoice.TongTien, debt.TongNo, "tiền nợ");
            await t.Billing.PayAsync(invoice.Id, "Quản lý A");
            Equal(0, (await t.Billing.DebtRoomsAsync()).Count, "hết nợ");
            Equal((decimal)invoice.TongTien, await t.Billing.RevenueThisMonthAsync(), "doanh thu tháng này");
        });

        Console.WriteLine($"Kết quả: {_pass} PASS, {_fail} FAIL");
        return _fail == 0 ? 0 : 1;
    }

    private static async Task BlockedCheckInAsync(TestDb t, string maSV, string maPhong,
        DateOnly batDau, DateOnly ketThuc, string message)
    {
        await ThrowsAsync<Exception>(() => t.Contracts.CheckInAsync(maSV, maPhong, batDau, ketThuc), message);
        Equal(4L, await t.NumberAsync("SELECT COUNT(*) FROM HopDong;"), "số hợp đồng không được tăng");
    }

    private static async Task RunAsync(string name, Func<TestDb, Task> test)
    {
        var path = Path.Combine(Path.GetTempPath(), $"ktx-smoke-{Guid.NewGuid():N}.db");
        try
        {
            var t = new TestDb(path);
            await t.InitializeAsync();
            await test(t);
            _pass++;
            Console.WriteLine($"PASS  {name}");
        }
        catch (Exception ex)
        {
            _fail++;
            Console.WriteLine($"FAIL  {name}\n      {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void Equal<T>(T expected, T actual, string label) =>
        Check(Equals(expected, actual), $"{label}: cần {expected}, nhận {actual}");

    // Phải đúng loại lỗi và đúng lý do, tránh trường hợp bị chặn vì một lỗi khác.
    private static async Task ThrowsAsync<T>(Func<Task> action, string message) where T : Exception
    {
        try { await action(); }
        catch (T ex) when (ex.Message.Contains(message, StringComparison.OrdinalIgnoreCase)) { return; }
        throw new Exception($"Không bị chặn, cần lỗi có nội dung \"{message}\"");
    }
}

internal sealed class TestDb
{
    private readonly DemoDb _db;
    private readonly ContractDal _contractDal;
    private readonly BillingDal _billingDal;
    public ContractBus Contracts { get; }
    public BillingBus Billing { get; }
    public HomeBus Home { get; }
    public AccountBus Accounts { get; }

    public TestDb(string path)
    {
        _db = new DemoDb(path);
        _contractDal = new ContractDal(_db);
        _billingDal = new BillingDal(_db.Open);
        Contracts = new ContractBus(_contractDal);
        Billing = new BillingBus(_billingDal);
        Home = new HomeBus(new HomeDal(_db));
        Accounts = new AccountBus(new AccountDal(_db));
    }

    // Cùng thứ tự với App/Program.cs.
    public async Task InitializeAsync()
    {
        await _db.InitializeAsync();
        await _contractDal.InitializeAsync();
        await _billingDal.InitializeAsync();
        await Accounts.InitializeAsync();
    }

    public async Task<long> ActiveIdAsync(string maSV) =>
        (await Contracts.SearchAsync(maSV, ContractFilter.Active)).Single().MaHD;

    public async Task<long> NumberAsync(string sql)
    {
        using var connection = _db.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToInt64(await cmd.ExecuteScalarAsync());
    }

    public async Task ExecuteAsync(string sql)
    {
        using var connection = _db.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync();
    }
}
