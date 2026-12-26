using System.Drawing.Printing;
using System.Globalization;

namespace Ktx.TV3;

// In một hóa đơn ra giấy. PrintDocument gọi PrintPage, trong đó mình vẽ chữ lên tờ giấy bằng DrawString.
// Chọn máy in "Microsoft Print to PDF" của Windows thì được file PDF.
internal static class InvoicePrinter
{
    public static PrintDocument Create(InvoiceRow invoice)
    {
        // PrintPreviewDialog tự báo lỗi tiếng Anh khi máy không có máy in, nên kiểm tra trước.
        if (PrinterSettings.InstalledPrinters.Count == 0)
            throw new InvalidOperationException("Máy chưa có máy in nào. Hãy bật Microsoft Print to PDF trong Windows.");
        var document = new PrintDocument { DocumentName = $"HoaDon_{invoice.MaPhong}_{invoice.Ky}_{invoice.Id}" };
        document.PrintPage += (_, e) =>
        {
            DrawPage(e.Graphics!,e.MarginBounds,invoice);
            e.HasMorePages = false; // Hóa đơn luôn vừa một trang.
        };
        return document;
    }

    // Đơn vị trên giấy là 1/100 inch. area là phần giấy nằm trong lề.
    private static void DrawPage(Graphics g,Rectangle area,InvoiceRow h)
    {
        using var titleFont = Tv3Theme.Face(16,true);
        using var bold = Tv3Theme.Face(11,true);
        using var normal = Tv3Theme.Face(11);
        using var left = new StringFormat { Alignment = StringAlignment.Near };
        using var center = new StringFormat { Alignment = StringAlignment.Center };
        using var right = new StringFormat { Alignment = StringAlignment.Far };
        int y = area.Top;

        // Viết một ô chữ ở hàng y, bắt đầu từ from và rộng width (tính theo phần trăm bề ngang).
        void Write(string text,Font font,int from,int width,StringFormat align) => g.DrawString(text,font,Brushes.Black,
            new RectangleF(area.Left + area.Width * from / 100f,y,area.Width * width / 100f,40),align);
        // Một hàng của bảng gồm bốn cột, xong thì xuống hàng.
        void Row(Font font,string name,string amount,string price,string total)
        {
            Write(name,font,0,28,left); Write(amount,font,28,20,right);
            Write(price,font,48,24,right); Write(total,font,72,28,right);
            y += 30;
        }
        void Line() { g.DrawLine(Pens.Black,area.Left,y,area.Right,y); y += 10; }

        Write("HÓA ĐƠN TIỀN PHÒNG, ĐIỆN VÀ NƯỚC",titleFont,0,100,center); y += 55;
        Write($"Mã hóa đơn: {h.Id}",normal,0,50,left); Write($"Phòng: {h.MaPhong}",normal,50,50,left); y += 26;
        Write($"Kỳ hạn: {h.Ky}",normal,0,50,left); Write($"Trạng thái: {h.TrangThai}",normal,50,50,left); y += 40;

        Row(bold,"Khoản thu","Số lượng","Đơn giá","Thành tiền");
        Line();
        Row(normal,"Tiền phòng","1 tháng",Money(h.TienPhong),Money(h.TienPhong));
        Row(normal,"Tiền điện",$"{h.SoDien} kWh",Money(h.DonGiaDien),Money(h.TienDien));
        Row(normal,"Tiền nước",$"{h.SoNuoc} m³",Money(h.DonGiaNuoc),Money(h.TienNuoc));
        Line();
        Row(bold,"TỔNG CỘNG","","",Money(h.TongTien));

        y += 30;
        Write($"Ngày in: {DateTime.Now:dd/MM/yyyy}",normal,50,50,center); y += 30;
        Write("Người nộp tiền",bold,0,50,center); Write("Người thu tiền",bold,50,50,center);
    }

    public static string Money(long amount) => amount.ToString("N0",CultureInfo.GetCultureInfo("vi-VN")) + " đ";
}
