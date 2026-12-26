using Ktx.Controls;
using Ktx.Desktop;

namespace Ktx.Accounts;

// Mở trước MainForm. Đăng nhập đúng thì đóng với DialogResult.OK, Program.cs mở tiếp MainForm.
internal sealed class LoginForm : Form
{
    private readonly AccountBus _bus;
    private readonly TextBox _username = new() { MaxLength = 50 };
    private readonly TextBox _password = new() { MaxLength = 100, UseSystemPasswordChar = true };
    private readonly CheckBox _show = new() { Text = "Hiện mật khẩu", AutoSize = true, Cursor = Cursors.Hand };
    private readonly Label _message = Theme.Label("Đang mở dữ liệu…", 9.5f, false, Theme.Muted);
    private readonly Button _login = Theme.Button("Đăng nhập", true);
    private readonly Label _usernameError = Theme.Label("", 9, false, Theme.Error);
    private readonly Label _passwordError = Theme.Label("", 9, false, Theme.Error);
    private readonly InputFrame _usernameFrame, _passwordFrame;
    private bool _busy;

    public LoginForm(Func<Task> initialize, AccountBus bus)
    {
        _bus = bus;
        _usernameFrame = Theme.Input(_username);
        _passwordFrame = Theme.Input(_password);
        Text = "Đăng nhập - Quản lý KTX sinh viên";
        Icon = Theme.AppIcon;
        Font = Theme.Face();
        BackColor = Theme.Surface;
        ForeColor = Theme.Ink;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        MaximizeBox = false;
        ClientSize = new Size(860, 500);

        var root = Theme.Table(2, 1);
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 400));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.Controls.Add(Introduction(), 0, 0);
        root.Controls.Add(LoginFields(), 1, 0);
        Controls.Add(root);
        AcceptButton = _login; // Nhấn Enter trong ô nhập cũng là bấm Đăng nhập.

        _show.CheckedChanged += (_, _) => _password.UseSystemPasswordChar = !_show.Checked;
        _login.Click += async (_, _) => await LoginAsync();
        FormClosing += (_, e) => { if (_busy && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; };
        Shown += async (_, _) => await OpenDataAsync(initialize);
    }

    // Nửa trái chỉ để giới thiệu: tên phần mềm và hình ký túc xá.
    private static Control Introduction()
    {
        var side = Theme.Table(1, 3);
        side.BackColor = Theme.Navy;
        side.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
        side.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        side.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var name = Theme.Label("Ký túc xá sinh viên", 20, true, Theme.HighContrast ? Theme.Ink : Color.White);
        name.TextAlign = ContentAlignment.BottomLeft;
        var about = Theme.Label("Quản lý sinh viên, phòng, hợp đồng và hóa đơn", 10, false,
            Theme.HighContrast ? Theme.Ink : Color.FromArgb(190, 208, 224));
        about.TextAlign = ContentAlignment.TopLeft;
        name.Padding = new Padding(36, 0, 20, 4);
        about.Padding = new Padding(38, 0, 20, 0);
        side.Controls.Add(name, 0, 0);
        side.Controls.Add(about, 0, 1);
        side.Controls.Add(new DormPicture { Dock = DockStyle.Fill, Margin = Padding.Empty }, 0, 2);
        return side;
    }

    private Control LoginFields()
    {
        var fields = Theme.Table(1, 12);
        fields.Padding = new Padding(56, 0, 56, 0);
        fields.RowStyles.Add(new RowStyle(SizeType.Percent, 50)); // Hai hàng 50% đẩy phần nhập vào giữa.
        foreach (var height in new[] { 72, 28, 40, 22, 28, 40, 22, 34, 30, 42 })
            fields.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        fields.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        _message.AutoEllipsis = false;
        Control[] rows = [Theme.Label("Đăng nhập", 22, true), Theme.Label("Tên đăng nhập", 10, true), _usernameFrame, _usernameError,
            Theme.Label("Mật khẩu", 10, true), _passwordFrame, _passwordError, _show, _message, _login];
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i].TabIndex = i;
            fields.Controls.Add(rows[i], 0, i + 1);
        }
        _usernameFrame.Margin = _passwordFrame.Margin = Padding.Empty;
        _username.AccessibleName = "Tên đăng nhập";
        _password.AccessibleName = "Mật khẩu";
        _show.Margin = new Padding(0, 4, 0, 0);
        _login.Margin = new Padding(0, 1, 0, 1);
        return fields;
    }

    // Tạo bảng và dữ liệu mẫu nếu cần, xong mới cho đăng nhập.
    private async Task OpenDataAsync(Func<Task> initialize)
    {
        SetBusy(true);
        try
        {
            await initialize();
            SetBusy(false);
            _message.Text = "";
            _username.Focus();
        }
        catch (Exception ex)
        {
            SetBusy(false);
            MessageBox.Show(this, "Không mở được dữ liệu mẫu. Không có dữ liệu nào bị đặt lại.\n\n" + ex.Message,
                Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
        }
    }

    private async Task LoginAsync()
    {
        if (_busy) return;
        SetBusy(true);
        _message.ForeColor = Theme.Muted;
        _message.Text = "Đang kiểm tra…";
        _usernameError.Text = _passwordError.Text = "";
        _usernameFrame.ShowWrong(false);
        _passwordFrame.ShowWrong(false);
        try
        {
            await _bus.LoginAsync(_username.Text, _password.Text);
            SetBusy(false);
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex)
        {
            SetBusy(false);
            string text = ex is ArgumentException or InvalidOperationException
                ? ex.Message : "Không đọc được dữ liệu tài khoản. Kiểm tra tệp SQLite rồi thử lại.";
            // Bỏ trống ô nào thì báo ngay dưới ô đó. Sai tài khoản thì không nói rõ sai tên hay mật khẩu.
            bool noName = ex.Data["Field"] as string == "TenDangNhap", noPassword = ex.Data["Field"] as string == "MatKhau";
            _usernameError.Text = noName ? text : "";
            _passwordError.Text = noPassword ? text : "";
            _usernameFrame.ShowWrong(noName);
            _passwordFrame.ShowWrong(noPassword);
            _message.ForeColor = Theme.Error;
            _message.Text = noName || noPassword ? "" : text;
            var next = noName ? _username : _password;
            next.Focus();
            next.SelectAll();
        }
    }

    private void SetBusy(bool value)
    {
        _busy = value;
        _username.Enabled = _password.Enabled = _show.Enabled = _login.Enabled = !value;
    }
}
