using System.Globalization;
using Ktx.Desktop;

namespace Ktx.Contracts;

internal sealed class CheckOutDialog : Form
{
    private readonly ContractBus _bus;
    private readonly long _maHD;
    private readonly TableLayoutPanel _layout = Theme.Table(2, 10);
    private readonly DateTimePicker _date = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy" };
    private readonly TextBox _creator = new() { MaxLength = 80 };
    private readonly TextBox _note = new() { MaxLength = 200 };
    private readonly Label _error = Theme.Label("Các trường có dấu * là bắt buộc.", 10, false, Theme.Muted);
    private readonly Button _save = Theme.Button("Trả phòng", true);
    private readonly Button _cancel = Theme.Button("Hủy");
    private bool _saving;

    public CheckOutDialog(ContractBus bus, Contract contract, CheckOutInfo info)
    {
        _bus = bus;
        _maHD = contract.MaHD;
        Text = "Trả phòng";
        Font = Theme.Face();
        BackColor = Theme.Surface;
        ForeColor = Theme.Ink;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        ClientSize = new Size(534, 522);
        _layout.Padding = new Padding(24, 18, 24, 20);
        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 148));
        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (var height in new[] { 60, 36, 36, 36, 36, 48, 48, 48, 88, 48 })
            _layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        var title = Theme.Label(Text, 16, true);
        _layout.Controls.Add(title, 0, 0);
        _layout.SetColumnSpan(title, 2);

        Field(1, "Sinh viên", Theme.Label($"{contract.MaSV} · {contract.HoTen}", 10, true));
        Field(2, "Phòng", Theme.Label($"{contract.MaPhong}, đang có {info.SoNguoiDangO} người ở", 10, true));
        Field(3, "Ngày nhận", Theme.Label(ContractView.DateText(contract.NgayBatDau), 10, true));
        Field(4, "Công nợ của phòng", Theme.Label(
            info.CongNo.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")) + " đ", 10, true,
            info.CongNo > 0 ? Theme.Error : Theme.Ink));
        _date.Value = DateTime.Today;
        _date.MaxDate = DateTime.Today;
        if (contract.NgayBatDau is DateOnly start) _date.MinDate = start.ToDateTime(TimeOnly.MinValue);
        Input(5, "Ngày trả *", _date);
        Input(6, "Người lập phiếu *", _creator);
        Input(7, "Ghi chú", _note);
        _error.AutoEllipsis = false;
        _layout.Controls.Add(_error, 0, 8);
        _layout.SetColumnSpan(_error, 2);

        var actions = Theme.Table(2, 1);
        actions.TabIndex = 8;
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        _cancel.Margin = new Padding(0, 4, 6, 4);
        _save.Margin = new Padding(6, 4, 0, 4);
        _cancel.TabIndex = 1;
        _save.TabIndex = 0;
        _cancel.DialogResult = DialogResult.Cancel;
        actions.Controls.Add(_cancel, 0, 0);
        actions.Controls.Add(_save, 1, 0);
        _layout.Controls.Add(actions, 1, 9);
        Controls.Add(_layout);
        AcceptButton = _save;
        CancelButton = _cancel;

        // Phòng còn nợ: người cuối cùng phải thanh toán trước, còn người khác ở lại thì chỉ cảnh báo.
        if (info.CongNo > 0 && info.SoNguoiDangO == 1)
        {
            ShowError("Đây là người cuối cùng trong phòng và phòng còn nợ. Hãy thanh toán ở trang Hóa đơn trước khi trả phòng.");
            _date.Enabled = _creator.Enabled = _note.Enabled = _save.Enabled = false;
        }
        else if (info.CongNo > 0)
            ShowError("Phòng còn nợ. Vẫn trả phòng được, khoản nợ này do những người ở lại thanh toán.");

        _save.Click += async (_, _) => await SaveAsync();
        Shown += (_, _) => _creator.Focus();
        FormClosing += (_, e) => { if (_saving && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; };
    }

    private void Field(int row, string label, Control control)
    {
        _layout.Controls.Add(Theme.Label(label), 0, row);
        _layout.Controls.Add(control, 1, row);
    }

    private void Input(int row, string label, Control control)
    {
        Theme.Input(control);
        control.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        control.AccessibleName = label;
        control.TabIndex = row;
        Field(row, label, control);
    }

    private async Task SaveAsync()
    {
        if (_saving) return;
        _saving = true;
        _layout.Enabled = false; // Khóa cả hộp để không bấm lưu hai lần.
        _error.ForeColor = Theme.Muted;
        _error.Text = "Đang lưu…";
        try
        {
            await _bus.CheckOutAsync(_maHD, DateOnly.FromDateTime(_date.Value), _creator.Text, _note.Text);
            if (IsDisposed) return;
            _saving = false;
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                ShowError(ex is ArgumentException or InvalidOperationException
                    ? ex.Message : "Không lưu được. Kiểm tra tệp SQLite rồi thử lại.");
        }
        finally
        {
            _saving = false;
            if (!IsDisposed) _layout.Enabled = true;
        }
    }

    private void ShowError(string message)
    {
        _error.ForeColor = Theme.Error;
        _error.Text = message;
    }
}
