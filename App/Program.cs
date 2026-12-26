using System.Globalization;
using Ktx.Contracts;
using Ktx.Home;
using Ktx.Shared;
using Ktx.Students;
using Ktx.Rooms;
using Ktx.TV3;
using Microsoft.Extensions.DependencyInjection;

namespace Ktx.Desktop;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("vi-VN");

        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "QuanLyKtxSinhVien", "Demo");
        try
        {
            Directory.CreateDirectory(folder);
            using var provider = ConfigureServices(Path.Combine(folder, "ktx-demo-v1.db"));
            Application.Run(provider.GetRequiredService<MainForm>());
        }
        catch (NotSupportedException ex)
        {
            MessageBox.Show(ex.Message, "Không mở được SQLite", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Không mở được ứng dụng. Kiểm tra quyền ghi thư mục dữ liệu mẫu.\n\n" +
                ex.Message, "QUẢN LÝ KTX SINH VIÊN", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // Nơi duy nhất chọn lớp cài đặt cho từng interface. Container đọc constructor của mỗi lớp
    // rồi tự truyền đối tượng cần thiết. Singleton dùng được vì DAL không giữ kết nối:
    // mỗi thao tác mở một kết nối mới.
    private static ServiceProvider ConfigureServices(string databasePath)
    {
        var services = new ServiceCollection();
        services.AddSingleton(_ => new DemoDb(databasePath));

        services.AddSingleton<IStudentDal, StudentDal>();
        services.AddSingleton<IRoomDal, RoomDal>();
        services.AddSingleton<IContractDal, ContractDal>();
        services.AddSingleton<IHomeDal, HomeDal>();
        // BillingDal nhận hàm mở kết nối thay vì DemoDb nên phải tạo bằng tay.
        services.AddSingleton(p => new BillingDal(p.GetRequiredService<DemoDb>().Open));
        services.AddSingleton<IBillingDal>(p => p.GetRequiredService<BillingDal>());

        services.AddSingleton<StudentBus>();
        services.AddSingleton<RoomBus>();
        services.AddSingleton<ContractBus>();
        services.AddSingleton<HomeBus>();
        services.AddSingleton<BillingBus>();

        // MainForm nhận hàm này qua constructor và chạy khi cửa sổ đã hiện.
        services.AddSingleton<Func<Task>>(p => async () =>
        {
            await p.GetRequiredService<DemoDb>().InitializeAsync(); // Tạo bảng nền TV1 trước
            await p.GetRequiredService<IContractDal>().InitializeAsync(); // Bổ sung bảng TraPhong của TV2
            await p.GetRequiredService<BillingDal>().InitializeAsync(); // Chỉ bổ sung bảng TV3
        });
        services.AddSingleton<MainForm>();

        // Thiếu đăng ký nào thì báo lỗi ngay khi mở app, không đợi tới lúc dùng.
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
    }
}
