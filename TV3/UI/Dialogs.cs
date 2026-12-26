using System.Globalization;

namespace Ktx.TV3;

internal class BillingDialog : Form
{
    private readonly TableLayoutPanel _fields = Tv3Theme.Table(2,1);
    private int _row;
    protected BillingDialog(string title)
    {
        Text = title; Font = Tv3Theme.Face(); BackColor = Tv3Theme.Canvas;
        AutoScaleMode = AutoScaleMode.Dpi; StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = false; FormBorderStyle = FormBorderStyle.FixedDialog;
        ClientSize = new Size(570,490);
        var root = Tv3Theme.Table(1,2); root.Padding = new Padding(22);
        root.RowStyles.Add(new RowStyle(SizeType.Percent,100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute,44));
        _fields.AutoScroll = true;
        _fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,185));
        _fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        root.Controls.Add(_fields,0,0);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var save = new Button { Text = "Xác nhận", AutoSize = true, Height = 36, DialogResult = DialogResult.OK };
        var cancel = new Button { Text = "Hủy", AutoSize = true, Height = 36, DialogResult = DialogResult.Cancel };
        actions.Controls.Add(save); actions.Controls.Add(cancel);
        AcceptButton = save; CancelButton = cancel; root.Controls.Add(actions,0,1); Controls.Add(root);
    }
    protected void Field(string name,Control control)
    {
        _fields.RowCount = _row + 2;
        _fields.RowStyles.Add(new RowStyle(SizeType.Absolute,43));
        _fields.Controls.Add(Tv3Theme.Label(name),0,_row);
        control.Dock = DockStyle.Fill; control.Margin = new Padding(0,6,0,6); control.AccessibleName = name;
        _fields.Controls.Add(control,1,_row++);
    }
    protected virtual void ValidateInput() { }
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (DialogResult == DialogResult.OK)
        {
            try { ValidateChildren(); ValidateInput(); }
            catch (ArgumentException ex)
            {
                e.Cancel = true; DialogResult = DialogResult.None;
                MessageBox.Show(this,ex.Message,"Kiểm tra dữ liệu",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
        }
        base.OnFormClosing(e);
    }
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        var area = Screen.FromControl(this).WorkingArea;
        if (Height > area.Height - 20) Height = Math.Max(200,area.Height - 20);
        if (Width > area.Width - 20) Width = Math.Max(300,area.Width - 20);
    }
    protected static NumericUpDown Number(long value = 0) => new()
    { Minimum = 0, Maximum = BillingBus.MaxMoney, Value = value, ThousandsSeparator = true, DecimalPlaces = 0 };
}
internal sealed class PaymentDialog : BillingDialog
{
    private readonly TextBox _collector = new() { MaxLength = 80 };
    private readonly TextBox _payer = new() { MaxLength = 100 };
    protected override void ValidateInput() => BillingBus.ValidatePaymentInput(Collector,Payer);
    public string Collector => _collector.Text;
    public string Payer => _payer.Text;
    public PaymentDialog(InvoiceRow invoice) : base("Xác nhận thu toàn bộ hóa đơn")
    {
        ClientSize = new Size(570,465);
        Field("Hóa đơn / Phòng",Tv3Theme.Label($"#{invoice.Id} / {invoice.MaPhong} / {invoice.Ky}"));
        Field("Tiền phòng",Tv3Theme.Label($"{invoice.TienPhong:N0} đ"));
        Field("Tiền điện",Tv3Theme.Label($"{invoice.TienDien:N0} đ"));
        Field("Tiền nước",Tv3Theme.Label($"{invoice.TienNuoc:N0} đ"));
        Field("Tổng cộng",Tv3Theme.Label($"{invoice.TongTien:N0} đ",14,true));
        Field("Người nộp tiền",_payer);
        Field("Người thu",_collector);
        Field("Xác nhận",Tv3Theme.Label("Chỉ xác nhận sau khi đã nhận đủ tiền.",9));
    }
}
