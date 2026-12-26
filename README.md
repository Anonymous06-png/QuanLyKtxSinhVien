# Quản lý ký túc xá sinh viên

Project cuối kỳ môn Lập trình nâng cao: C# WinForms, .NET 10, SQLite, mô hình three layer, async, transaction, dependency injection.

## Chạy ngay, không cần Visual Studio

1. Tải [KTX_GiaoDienMoi_v2.zip](https://github.com/Anonymous06-png/QuanLyKtxSinhVien/raw/ban-chay-ngay/KTX_GiaoDienMoi_v2.zip) (44 MB, để ở nhánh `ban-chay-ngay`). Bản giao diện cũ, chưa có đăng nhập, vẫn còn ở [KTX_ChayNgay.zip](https://github.com/Anonymous06-png/QuanLyKtxSinhVien/raw/ban-chay-ngay/KTX_ChayNgay.zip).
2. Chuột phải file zip, chọn **Extract All**.
3. Mở `Ktx.Desktop.exe`. Nếu Windows hiện "Windows protected your PC" thì chọn **More info**, rồi **Run anyway** (app tự build nên không có chữ ký).

Cần Windows 64-bit.

## Chạy từ code

Cần Visual Studio có gói **.NET desktop development** và .NET SDK 10.0.4xx, từ 10.0.401 (kiểm tra bằng `dotnet --list-sdks`).

1. Trên trang repo, bấm **Code**, rồi **Download ZIP** và giải nén, hoặc dùng `git clone`.
2. Mở `QuanLyKtxSinhVien.sln`.
3. Chuột phải project `Ktx.Desktop`, chọn **Set as Startup Project**, rồi bấm **F5**.

Các gói NuGet có sẵn trong thư mục `feed`, không cần tải thêm. Chạy bằng dòng lệnh:

```
dotnet run --project App/Ktx.Desktop.csproj
```

Kiểm thử tự động (dùng database tạm, không đụng dữ liệu của app):

```
dotnet run --project Tests/Ktx.SmokeTest
```

## Đăng nhập

App mở màn hình đăng nhập trước. Tài khoản **dùng thử**, chỉ để làm bài tập:

- Tên đăng nhập: `admin`
- Mật khẩu: `Ktx@2026`

Tài khoản này được tạo tự động ở lần mở đầu tiên, kể cả khi máy đã có dữ liệu của bản cũ. Database chỉ lưu muối (Salt) và kết quả băm PBKDF2 (Hash) trong bảng `TaiKhoan`, không lưu mật khẩu thật. Mọi tài khoản có quyền như nhau, không phân quyền.

## Trước khi test: cất dữ liệu cũ

App lưu dữ liệu ở `%LocalAppData%\QuanLyKtxSinhVien\Demo`, **dùng chung với bản KTX_Final cũ**. Nếu máy đã chạy bản cũ, hãy đổi tên thư mục, đừng xóa:

1. Đóng app. Bấm **Windows + R**, dán `%LocalAppData%\QuanLyKtxSinhVien` rồi Enter. Nếu báo không tìm thấy thì máy chưa có dữ liệu cũ, bỏ qua phần này.
2. Đổi tên `Demo` thành `Demo_goc`. App sẽ tự tạo dữ liệu mẫu mới.
3. Test xong, đóng app, đổi `Demo` thành `Demo_kiemthu`, rồi đổi `Demo_goc` về `Demo`.

## 13 bước test

Đăng nhập trước. Làm đúng thứ tự, trên dữ liệu mẫu mới. Lúc đầu Trang chủ phải hiện 3 sinh viên đang ở và 2 phòng còn chỗ.

| # | Thao tác | Kết quả đúng |
|---|---|---|
| 1 | Thêm sinh viên mã SV001 | Báo mã đã tồn tại |
| 2 | Tìm "nguyen" ở trang Sinh viên | Hiện SV001 Nguyễn Hoài An |
| 3 | Lọc phòng theo Bảo trì | Chỉ hiện A103 |
| 4 | Sửa loại phòng LP2, giảm sức chứa xuống 1 | Báo không thể lưu |
| 5 | Nhận SV005 vào B201 | Báo đã nhận, Trang chủ tăng từ 3 lên 4 sinh viên |
| 6 | Lập hóa đơn A102, kỳ 12/2026, điện 70, nước 9 | 1.980.000 đ, chưa thanh toán |
| 7 | Lập lại hóa đơn A102, kỳ 12/2026 | Báo đã có hóa đơn |
| 8 | Lập hóa đơn A103 | Báo phòng không có người ở |
| 9 | Trả phòng SV002 | Có cảnh báo còn nợ, vẫn trả được |
| 10 | Trả phòng SV003 | Nút Trả phòng bị khóa |
| 11 | Thanh toán hóa đơn A102 | Tab Lịch sử thu tiền có dòng 1.980.000 đ |
| 12 | Trả phòng SV003 lần nữa | Thành công, hợp đồng "Đã kết thúc" |
| 13 | Mở tab Doanh thu | 1 hóa đơn, 1.980.000 đ |

Thử thêm phím tắt: bấm **Alt+4** rồi bấm ngay **Alt+5**, app phải mở Hợp đồng rồi Hóa đơn.

13 bước này đã chạy đạt trên Linux qua Wine, **chưa chạy trên Windows thật**. Wine không hỗ trợ hàm PBKDF2 của Windows, nên khi chạy bằng Wine phần băm mật khẩu được thay tạm; hàm thật mới chạy trong kiểm thử tự động trên Linux. Bước nào sai, tạo một [Issue](../../issues) ghi số bước, kết quả bạn thấy và ảnh chụp màn hình.

## Cấu trúc code

| Thư mục | Nội dung |
|---|---|
| `App` | Cửa sổ chính, giao diện chung, cấu hình dependency injection |
| `Students`, `Rooms` | Sinh viên, phòng (TV1) |
| `Contracts` | Hợp đồng, nhận và trả phòng, lịch sử lưu trú (TV2) |
| `Accounts` | Đăng nhập: `LoginForm` gọi `AccountBus`, `AccountBus` gọi `AccountDal` |
| `Home` | Trang chủ (TV2): 4 số liệu, hợp đồng sắp hết hạn, phòng còn nợ. Số liệu lấy từ `HomeBus`, `ContractBus`, `BillingBus` |
| `Controls` | Nút, khung ô nhập (`InputFrame`), khung bo góc, nhãn trạng thái và câu báo bảng trống, dùng chung cho mọi trang |
| `App/EntryDialog.cs` | Khung chung của hộp thoại nhập liệu. Bus ghi tên ô vào `ex.Data["Field"]`, hộp thoại báo lỗi ngay dưới ô đó |
| `TV3` | Hóa đơn, thanh toán, doanh thu, in hóa đơn (TV3) |
| `Shared` | Tạo database và dữ liệu mẫu |
| `Tests` | Kiểm thử tự động |

View (UI) gọi Bus, Bus gọi Dal, chỉ Dal viết SQL.
