using Microsoft.Data.Sqlite;
using System.Runtime.InteropServices;

namespace Ktx.Shared;

/// <summary>Chỉ dùng với tệp SQLite mẫu. Không dùng để nâng cấp CSDL của nhóm.</summary>
public sealed class DemoDb
{
    private readonly string _connectionString;
    private static readonly Lazy<bool> NativeReady = new(LoadSqliteProvider);

    // Chỉ chọn provider một lần. Windows dùng thư viện sẵn có của hệ điều hành.
    // Bản kiểm thử Linux dùng SQLite hệ thống; không cần tải gói SQLite native.
    private static bool LoadSqliteProvider()
    {
        try
        {
            if (OperatingSystem.IsWindows())
                SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
            else
            {
                // Debian có tên thư viện runtime .so.0 kể cả khi không cài gói phát triển.
                if (OperatingSystem.IsLinux())
                    NativeLibrary.SetDllImportResolver(typeof(SQLitePCL.SQLite3Provider_sqlite3).Assembly,
                        (name, _, _) => name == "sqlite3" && NativeLibrary.TryLoad("libsqlite3.so.0", out var handle)
                            ? handle : IntPtr.Zero);
                SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_sqlite3());
            }

            // ON CONFLICT (...) DO NOTHING bắt đầu được SQLite hỗ trợ từ 3.24.
            if (SQLitePCL.raw.sqlite3_libversion_number() < 3024000)
                throw new NotSupportedException("SQLite hệ thống cần phiên bản từ 3.24.0.");
            return true;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            throw new NotSupportedException(OperatingSystem.IsWindows()
                ? "Không nạp được SQLite hệ thống (winsqlite3.dll). Kiểm tra bản Windows x64 và giải nén đủ gói. Không tải DLL rời."
                : "Không nạp được thư viện SQLite hệ thống (libsqlite3).", ex);
        }
    }

    public DemoDb(string path)
    {
        _ = NativeReady.Value;
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = path, ForeignKeys = true, Pooling = false, DefaultTimeout = 5
        }.ToString();
    }

    public SqliteConnection Open()
    {
        var db = new SqliteConnection(_connectionString);
        try { db.Open(); return db; }
        catch { db.Dispose(); throw; }
    }

    // Khởi tạo hoặc nâng cấp trong cùng một giao dịch; chỉ nạp mẫu cho tệp mới.
    public Task InitializeAsync() => Task.Run(async () =>
    {
        using var db = Open();
        using var tx = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "PRAGMA user_version;";
        var version = Convert.ToInt32(await cmd.ExecuteScalarAsync());
        if (version is not (0 or 1 or 2))
            throw new InvalidOperationException("Tệp dữ liệu mẫu không đúng phiên bản.");

        if (version == 0)
            await CreateVersion1DemoAsync(cmd);
        if (version < 2)
            await UpgradeToVersion2Async(cmd);

        tx.Commit();
    });

    private static Task CreateVersion1DemoAsync(SqliteCommand cmd)
    {
        cmd.CommandText = """
            CREATE TABLE SinhVien (
                MaSV TEXT PRIMARY KEY NOT NULL COLLATE NOCASE
                     CHECK(length(MaSV) BETWEEN 1 AND 20 AND MaSV NOT GLOB '*[^A-Z0-9_-]*'),
                HoTen TEXT NOT NULL CHECK(length(trim(HoTen)) BETWEEN 1 AND 100),
                Lop TEXT NOT NULL DEFAULT '' CHECK(length(Lop) <= 30)
            );
            CREATE TABLE LoaiPhong (
                MaLoai TEXT PRIMARY KEY NOT NULL COLLATE NOCASE,
                TenLoai TEXT NOT NULL CHECK(length(trim(TenLoai)) BETWEEN 1 AND 80),
                SucChua INTEGER NOT NULL CHECK(SucChua > 0),
                GiaThue INTEGER NOT NULL CHECK(GiaThue > 0)
            );
            CREATE TABLE Phong (
                MaPhong TEXT PRIMARY KEY NOT NULL COLLATE NOCASE,
                MaLoai TEXT NOT NULL REFERENCES LoaiPhong(MaLoai),
                BaoTri INTEGER NOT NULL CHECK(BaoTri IN (0,1))
            );
            -- Dữ liệu mẫu ban đầu chỉ ghi nhận sinh viên đang ở phòng nào.
            CREATE TABLE HopDong (
                MaSV TEXT NOT NULL REFERENCES SinhVien(MaSV),
                MaPhong TEXT NOT NULL REFERENCES Phong(MaPhong),
                ConHieuLuc INTEGER NOT NULL CHECK(ConHieuLuc IN (0,1))
            );
            CREATE UNIQUE INDEX UX_HopDong_SV_DangO ON HopDong(MaSV) WHERE ConHieuLuc=1;
            CREATE INDEX IX_HopDong_Phong ON HopDong(MaPhong, ConHieuLuc);
            INSERT INTO SinhVien VALUES
              ('SV001', 'Nguyễn Hoài An', 'CNTT01'),
              ('SV002', 'Trần Quốc Bình', 'HTTT02'),
              ('SV003', 'Lê Minh Chi', 'CNTT01'),
              ('SV004', 'Đỗ Thùy Dương', 'KTPM03'),
              ('SV005', 'Phạm Duy Khánh', 'HTTT02');
            INSERT INTO LoaiPhong VALUES
              ('LP2','Phòng đôi', 2, 1600000),
              ('LP4','Phòng bốn người', 4, 1200000);
            INSERT INTO Phong VALUES
              ('A101','LP4',0), ('A102','LP2',0), ('A103','LP2',1), ('B201','LP4',0);
            INSERT INTO HopDong VALUES
              ('SV001','A101',1), ('SV002','A102',1), ('SV003','A102',1), ('SV004','A101',0);
            """;
        return cmd.ExecuteNonQueryAsync();
    }

    private static Task UpgradeToVersion2Async(SqliteCommand cmd)
    {
        cmd.CommandText = """
            CREATE TABLE HopDongV2 (
                MaHD INTEGER PRIMARY KEY,
                MaSV TEXT NOT NULL COLLATE NOCASE REFERENCES SinhVien(MaSV),
                MaPhong TEXT NOT NULL COLLATE NOCASE REFERENCES Phong(MaPhong),
                NgayBatDau TEXT CHECK(NgayBatDau IS NULL OR
                    (length(NgayBatDau) = 10 AND NgayBatDau >= '0001-01-01'
                     AND date(NgayBatDau, '+0 days') IS NgayBatDau)),
                NgayKetThuc TEXT CHECK(NgayKetThuc IS NULL OR
                    (length(NgayKetThuc) = 10 AND NgayKetThuc >= '0001-01-01'
                     AND date(NgayKetThuc, '+0 days') IS NgayKetThuc)),
                NgayTraPhong TEXT CHECK(NgayTraPhong IS NULL OR
                    (length(NgayTraPhong) = 10 AND NgayTraPhong >= '0001-01-01'
                     AND date(NgayTraPhong, '+0 days') IS NgayTraPhong)),
                ConHieuLuc INTEGER NOT NULL CHECK(ConHieuLuc IN (0,1)),
                CHECK((NgayBatDau IS NULL AND NgayKetThuc IS NULL) OR
                      (NgayBatDau IS NOT NULL AND NgayKetThuc IS NOT NULL AND NgayBatDau <= NgayKetThuc))
            );

            -- Cấp mã mới theo thứ tự dòng cũ; giữ ngày chưa biết là NULL.
            INSERT INTO HopDongV2 (MaSV, MaPhong, ConHieuLuc)
                SELECT MaSV, MaPhong, ConHieuLuc FROM HopDong ORDER BY rowid;
            DROP TABLE HopDong;
            ALTER TABLE HopDongV2 RENAME TO HopDong;
            CREATE UNIQUE INDEX UX_HopDong_SV_DangO ON HopDong(MaSV) WHERE ConHieuLuc=1;
            CREATE INDEX IX_HopDong_Phong ON HopDong(MaPhong, ConHieuLuc);

            -- Chỉ các dòng đã chuyển từ bản cũ được thiếu ngày bắt đầu và kết thúc.
            CREATE TRIGGER TR_HopDong_ThemYeuCauNgay
            BEFORE INSERT ON HopDong
            WHEN NEW.NgayBatDau IS NULL OR NEW.NgayKetThuc IS NULL
            BEGIN
                SELECT RAISE(ABORT, 'Hợp đồng cần ngày bắt đầu và ngày kết thúc.');
            END;
            CREATE TRIGGER TR_HopDong_KhongXoaNgay
            BEFORE UPDATE OF NgayBatDau, NgayKetThuc ON HopDong
            WHEN OLD.NgayBatDau IS NOT NULL AND (NEW.NgayBatDau IS NULL OR NEW.NgayKetThuc IS NULL)
            BEGIN
                SELECT RAISE(ABORT, 'Không được xóa ngày bắt đầu hoặc ngày kết thúc đã có.');
            END;
            PRAGMA user_version=2;
            """;
        return cmd.ExecuteNonQueryAsync();
    }
}
