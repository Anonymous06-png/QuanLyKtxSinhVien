using Ktx.Controls;

namespace Ktx.TV3;

// Khung chung của hộp thoại thu tiền và lập hóa đơn, cùng bố cục với EntryDialog của App.
internal class BillingDialog : Form
{
    private readonly TableLayoutPanel _fields = Tv3Theme.Table(2,1);
    // Tên ô -> ô nhập, khung và dòng báo lỗi. Tên trùng với ex.Data["Field"] trong BillingBus.
    private readonly Dictionary<string,(Control Input, InputFrame Frame, Label Error)> _inputs = [];
    private int _row;
    protected BillingDialog(string title)
    {
        Text = title; Font = Tv3Theme.Face(); BackColor = Tv3Theme.Surface; ForeColor = Tv3Theme.Ink;
        AutoScaleMode = AutoScaleMode.Dpi; AutoScaleDimensions = new SizeF(96,96); StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = ShowInTaskbar = false; FormBorderStyle = FormBorderStyle.FixedDialog;
        var root = Tv3Theme.Table(1,3); root.Padding = new Padding(24,14,24,20);
        root.RowStyles.Add(new RowStyle(SizeType.Absolute,56));
        root.RowStyles.Add(new RowStyle(SizeType.Percent,100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute,40));
        _fields.AutoScroll = true;
        _fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,190));
        _fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        root.Controls.Add(Tv3Theme.Label(title,16,true),0,0); root.Controls.Add(_fields,0,1);
        var save = Tv3Theme.Button("Xác nhận",true); save.DialogResult = DialogResult.OK;
        var cancel = Tv3Theme.Button("Hủy"); cancel.DialogResult = DialogResult.Cancel;
        var actions = Tv3Theme.Table(3,1);
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,190));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50)); actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        cancel.Margin = new Padding(0,0,6,0); save.Margin = new Padding(6,0,0,0);
        save.TabIndex = 0; cancel.TabIndex = 1;
        actions.Controls.Add(cancel,1,0); actions.Controls.Add(save,2,0);
        AcceptButton = save; CancelButton = cancel; root.Controls.Add(actions,0,2); Controls.Add(root);
    }
    // Ô nhập cao 40, dòng báo lỗi ngay dưới cao 20.
    protected void Field(string key,string name,Control control)
    {
        control.AccessibleName = name;
        // Vào ô số thì chọn sẵn số cũ, gõ số mới là thay luôn.
        if (control is NumericUpDown number) number.Enter += (_, _) => number.Select(0,number.Text.Length);
        var frame = Tv3Theme.Input(control); frame.Margin = Padding.Empty; frame.TabIndex = _row;
        var error = Tv3Theme.Label("",9,false,Tv3Theme.Error);
        AddRow(40,Tv3Theme.Label(name),frame);
        AddRow(20,null,error);
        _inputs[key] = (control,frame,error);
    }
    // Dòng chỉ để xem.
    protected void Info(string name,Label value) => AddRow(34,Tv3Theme.Label(name),value);
    // Gọi sau khi thêm đủ các dòng: chiều cao hộp thoại bằng tổng chiều cao các hàng.
    protected void Finish()
    {
        _fields.RowCount = _row + 1;
        _fields.RowStyles.Add(new RowStyle(SizeType.Percent,100)); // Hàng cuối nhận phần thừa.
        float height = 14 + 56 + 12 + 40 + 20;
        foreach (RowStyle row in _fields.RowStyles) if (row.SizeType == SizeType.Absolute) height += row.Height;
        ClientSize = new Size(590,(int)height);
    }
    private void AddRow(int height,Control? left,Control right)
    {
        _fields.RowCount = _row + 1;
        _fields.RowStyles.Add(new RowStyle(SizeType.Absolute,height));
        if (left != null) _fields.Controls.Add(left,0,_row);
        _fields.Controls.Add(right,1,_row++);
    }
    private void ShowError(ArgumentException ex)
    {
        if (ex.Data["Field"] is string key && _inputs.TryGetValue(key,out var wrong))
        {
            wrong.Error.Text = ex.Message; wrong.Frame.ShowWrong(true); wrong.Input.Focus();
        }
        else MessageBox.Show(this,ex.Message,"Kiểm tra dữ liệu",MessageBoxButtons.OK,MessageBoxIcon.Warning);
    }
    protected virtual void ValidateInput() { }
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (DialogResult == DialogResult.OK)
        {
            foreach (var input in _inputs.Values) { input.Error.Text = ""; input.Frame.ShowWrong(false); }
            try { ValidateChildren(); ValidateInput(); }
            catch (ArgumentException ex)
            {
                e.Cancel = true; DialogResult = DialogResult.None;
                ShowError(ex);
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
        Info("Hóa đơn / Phòng",Tv3Theme.Label($"#{invoice.Id} / {invoice.MaPhong} / {invoice.Ky}"));
        Info("Tiền phòng",Tv3Theme.Label($"{invoice.TienPhong:N0} đ"));
        Info("Tiền điện",Tv3Theme.Label($"{invoice.TienDien:N0} đ"));
        Info("Tiền nước",Tv3Theme.Label($"{invoice.TienNuoc:N0} đ"));
        Info("Tổng cộng",Tv3Theme.Label($"{invoice.TongTien:N0} đ",14,true));
        Field("NguoiNop","Người nộp tiền *",_payer);
        Field("NguoiThu","Người thu *",_collector);
        Info("",Tv3Theme.Label("Chỉ xác nhận sau khi đã nhận đủ tiền.",10,false,Tv3Theme.Muted));
        Finish();
        Shown += (_, _) => _payer.Focus();
    }
}
