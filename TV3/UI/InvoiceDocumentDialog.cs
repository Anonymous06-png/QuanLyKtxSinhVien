using System.Globalization;
using System.Text;

namespace Ktx.TV3;

// Một hóa đơn duy nhất cho phòng/kỳ hạn đã chọn. Không cộng khoản của kỳ trước.
internal sealed class InvoiceDocumentDialog : Form
{
    public InvoiceDocumentDialog(InvoiceRow invoice)
    {
        Text = $"Hóa đơn #{invoice.Id} — {invoice.MaPhong} — {invoice.Ky}";
        Font = Tv3Theme.Face(); BackColor = Tv3Theme.Surface; ForeColor = Tv3Theme.Ink;
        AutoScaleMode = AutoScaleMode.Dpi; StartPosition = FormStartPosition.CenterParent;
        Size = new Size(780,560); MinimumSize = new Size(650,480);
        var layout = Tv3Theme.Table(1,5); layout.Padding = new Padding(24);
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,52));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,65));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,65));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,42));
        layout.Controls.Add(Tv3Theme.Label("HÓA ĐƠN TIỀN PHÒNG, ĐIỆN VÀ NƯỚC",16,true),0,0);
        layout.Controls.Add(Tv3Theme.Label($"Mã hóa đơn: {invoice.Id}    Phòng: {invoice.MaPhong}    Kỳ hạn: {invoice.Ky}\n{invoice.TrangThai}"),0,1);
        var grid = Tv3Theme.Grid("Chi tiết một hóa đơn");
        var right = DataGridViewContentAlignment.MiddleRight;
        Tv3Theme.Column(grid,"KhoanThu","Khoản thu",160);
        Tv3Theme.Column(grid,"SoLuong","Số lượng",110,right);
        Tv3Theme.Column(grid,"DonGia","Đơn giá (đ)",130,right,money:true);
        Tv3Theme.Column(grid,"ThanhTien","Thành tiền (đ)",155,right,money:true);
        grid.DataSource = new[]
        {
            new { KhoanThu = "Tiền phòng", SoLuong = "1 tháng", DonGia = invoice.TienPhong, ThanhTien = invoice.TienPhong },
            new { KhoanThu = "Tiền điện", SoLuong = $"{invoice.SoDien:N0} kWh", DonGia = invoice.DonGiaDien, ThanhTien = invoice.TienDien },
            new { KhoanThu = "Tiền nước", SoLuong = $"{invoice.SoNuoc:N0} m³", DonGia = invoice.DonGiaNuoc, ThanhTien = invoice.TienNuoc }
        };
        layout.Controls.Add(grid,0,2);
        layout.Controls.Add(Tv3Theme.Label($"TỔNG CỘNG: {invoice.TongTien:N0} đồng",18,true),0,3);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, Margin = Padding.Empty };
        var close = Tv3Theme.Button("Đóng"); close.DialogResult = DialogResult.Cancel;
        var save = Tv3Theme.Button("Lưu hóa đơn (.txt)",true);
        foreach (var b in new[] { close,save })
        { b.Dock = DockStyle.None; b.Size = new Size(170,38); b.Margin = new Padding(12,2,0,2); }
        save.Click += (_, _) =>
        {
            using var picker = new SaveFileDialog
            {
                Title = "Lưu hóa đơn tổng hợp", Filter = "Hóa đơn văn bản (*.txt)|*.txt",
                FileName = $"HoaDon_{invoice.MaPhong}_{invoice.Ky}_{invoice.Id}.txt", DefaultExt = "txt", AddExtension = true
            };
            if (picker.ShowDialog(this) != DialogResult.OK) return;
            try { File.WriteAllText(picker.FileName,BuildText(invoice),new UTF8Encoding(true)); }
            catch (Exception ex) { MessageBox.Show(this,"Không lưu được hóa đơn.\n" + ex.Message,"Lưu hóa đơn"); }
        };
        actions.Controls.Add(close); actions.Controls.Add(save); layout.Controls.Add(actions,0,4);
        Controls.Add(layout); CancelButton = close;
    }

    private static string BuildText(InvoiceRow h)
    {
        var vi = CultureInfo.GetCultureInfo("vi-VN");
        string Money(long amount) => amount.ToString("N0",vi) + " đ";
        return $"HÓA ĐƠN TIỀN PHÒNG, ĐIỆN VÀ NƯỚC\n" +
            $"Mã hóa đơn: {h.Id}\nPhòng: {h.MaPhong}\nKỳ hạn: {h.Ky}\nTrạng thái: {h.TrangThai}\n\n" +
            $"Tiền phòng: {Money(h.TienPhong)}\n" +
            $"Tiền điện: {h.SoDien} kWh x {Money(h.DonGiaDien)} = {Money(h.TienDien)}\n" +
            $"Tiền nước: {h.SoNuoc} m³ x {Money(h.DonGiaNuoc)} = {Money(h.TienNuoc)}\n\n" +
            $"TỔNG CỘNG: {Money(h.TongTien)}\n";
    }
}
