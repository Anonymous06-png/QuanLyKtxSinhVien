# Quy tắc dự án Quản lý KTX

Đồ án cuối kỳ môn Lập trình nâng cao, C# WinForms, .NET 10, SQLite. Trả lời và viết chú thích bằng tiếng Việt.

## Yêu cầu của giảng viên
- Three layer: View (UI) gọi Bus, Bus gọi Dal, chỉ Dal viết SQL.
- Async từ sự kiện trên form xuống Dal. Có transaction. Có chức năng thao tác nhiều bảng. Có dependency injection.
- Sinh viên phải tự giải thích được từng dòng. Viết code đơn giản, giống phong cách Students/ và Rooms/. Không thêm design pattern, thư viện hoặc lớp trừu tượng ngoài yêu cầu.

## Đã chốt, không đổi
- Giữ SQLite và SQL viết tay. Không dùng EF Core hay SQL Server.
- Giao diện viết bằng code, dùng lại lớp Theme. Không dùng Designer.
- Giá thuê tính theo phòng.
- Hóa đơn chỉ nhập lượng điện nước đã dùng, không nhập chỉ số cũ và mới.
- KHÔNG làm: chuyển phòng, tiền cọc, trả tiền từng phần, tính phí theo ngày, phân quyền.

## Ràng buộc kỹ thuật
- Giữ tên cột HopDong.MaSV, MaPhong, ConHieuLuc vì SQL của TV1 đang dùng.
- Không đổi PRAGMA user_version. DemoDb nhận 0, 1, 2, tự nâng lên 2 và báo lỗi nếu giá trị khác.
- Mỗi thao tác Dal mở một kết nối mới, bọc trong Task.Run như StudentDal, vì SQLite chạy đồng bộ dù gọi hàm Async.
- SQL luôn dùng tham số. Lỗi nghiệp vụ ném ArgumentException hoặc InvalidOperationException kèm câu tiếng Việt dễ hiểu.
- NuGet.Config chỉ lấy gói từ thư mục feed.
- Database của app: %LocalAppData%\QuanLyKtxSinhVien\Demo\ktx-demo-v1.db. Không xóa hoặc ghi đè file này. Kiểm thử bằng database tạm.

## Cách làm việc
- Chỉ sửa file cần cho nhiệm vụ. Không định dạng lại code của người khác.
- Trước khi báo xong phải build không lỗi và tự chạy phần kiểm tra trong prompt. Không báo đạt nếu chưa chạy.
- Commit khi xong. Không push.
- Báo cáo cuối: file đã tạo và sửa, kết quả build và kiểm thử thật, việc chưa làm được, cách tôi kiểm tra bằng tay.
