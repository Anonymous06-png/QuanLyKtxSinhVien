using Ktx.Controls;

namespace Ktx.Desktop;

// Khung chung của các hộp thoại nhập liệu: tiêu đề, các ô nhập, dòng nhắc và hai nút Hủy, Lưu.
// Lớp con gọi AddField cho từng ô, gọi Finish một lần, rồi viết SaveAsync để gọi Bus.
internal abstract class EntryDialog : Form
{
    private readonly TableLayoutPanel _rows = Theme.Table(2, 1);
    private readonly Label _note = Theme.Label("", 10, false, Theme.Muted);
    private readonly Button _save;
    private readonly Button _cancel = Theme.Button("Hủy");
    private readonly string _noteText;
    // Tên cột dữ liệu -> ô nhập, khung và dòng báo lỗi của ô đó.
    private readonly Dictionary<string, (Control Input, InputFrame? Frame, Label Error)> _fields = [];
    private int _row;
    private bool _saving;

    protected EntryDialog(string title, string saveText, string note)
    {
        _noteText = note;
        _save = Theme.Button(saveText, true);
        Text = title;
        Font = Theme.Face();
        BackColor = Theme.Surface;
        ForeColor = Theme.Ink;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = MaximizeBox = ShowInTaskbar = false;
        _rows.Padding = new Padding(24, 14, 24, 20);
        _rows.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 168));
        _rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddRow(56, Theme.Label(title, 16, true), null);
        Controls.Add(_rows);
        AcceptButton = _save;
        CancelButton = _cancel;
        _cancel.DialogResult = DialogResult.Cancel;
        _save.Click += async (_, _) => await SubmitAsync();
        FormClosing += (_, e) => { if (_saving && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; };
    }

    protected abstract Task SaveAsync();

    // Một ô nhập cao 40, ngay dưới là dòng báo lỗi cao 20.
    // name trùng với tên mà Bus ghi trong ex.Data["Field"].
    protected void AddField(string name, string label, Control input)
    {
        input.AccessibleName = label;
        var error = Theme.Label("", 9, false, Theme.Error);
        InputFrame? frame = null;
        if (input is CheckBox)
        {
            input.TabIndex = _row;
            input.Anchor = AnchorStyles.Left;
        }
        else
        {
            frame = Theme.Input(input);
            frame.Margin = Padding.Empty;
            frame.TabIndex = _row;
        }
        AddRow(40, Theme.Label(label), frame ?? input);
        AddRow(20, null, error);
        _fields[name] = (input, frame, error);
    }

    // Một dòng chỉ để xem.
    protected void AddInfo(string label, Label value) => AddRow(34, Theme.Label(label), value);

    protected void Finish()
    {
        _note.Text = _noteText;
        _note.AutoEllipsis = false;
        AddRow(48, _note, null);
        var actions = Theme.Table(2, 1);
        actions.TabIndex = _row;
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        _cancel.Margin = new Padding(0, 0, 6, 0);
        _save.Margin = new Padding(6, 0, 0, 0);
        _save.TabIndex = 0;
        _cancel.TabIndex = 1;
        actions.Controls.Add(_cancel, 0, 0);
        actions.Controls.Add(_save, 1, 0);
        AddRow(40, null, actions);

        // Chiều cao hộp thoại bằng tổng chiều cao các hàng.
        float height = _rows.Padding.Vertical;
        foreach (RowStyle row in _rows.RowStyles) height += row.Height;
        ClientSize = new Size(590, (int)height);
    }

    // Ghi lỗi ngay dưới ô sai. Lỗi không thuộc ô nào thì ghi ở dòng nhắc phía trên nút.
    protected void ShowError(string? field, string message)
    {
        if (field is null || !_fields.TryGetValue(field, out var wrong))
        {
            _note.ForeColor = Theme.Error;
            _note.Text = message;
            return;
        }
        wrong.Error.Text = message;
        wrong.Frame?.ShowWrong(true);
        wrong.Input.Focus();
    }

    protected void LockSave()
    {
        foreach (var field in _fields.Values) field.Input.Enabled = false;
        _save.Enabled = false;
    }

    private void ClearErrors()
    {
        _note.ForeColor = Theme.Muted;
        _note.Text = _noteText;
        foreach (var field in _fields.Values)
        {
            field.Error.Text = "";
            field.Frame?.ShowWrong(false);
        }
    }

    private async Task SubmitAsync()
    {
        if (_saving) return;
        _saving = true;
        ClearErrors();
        _rows.Enabled = false; // Khóa cả hộp để không bấm lưu hai lần.
        Exception? failure = null;
        try { await SaveAsync(); }
        catch (Exception ex) { failure = ex; }
        _saving = false;
        if (IsDisposed) return;
        _rows.Enabled = true;
        if (failure is null) DialogResult = DialogResult.OK;
        else if (failure is ArgumentException or InvalidOperationException)
            ShowError(failure.Data["Field"] as string, failure.Message);
        else ShowError(null, "Không lưu được. Kiểm tra tệp SQLite rồi thử lại.");
    }

    private void AddRow(int height, Control? left, Control? right)
    {
        _rows.RowCount = _row + 1;
        _rows.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        if (left is not null) _rows.Controls.Add(left, 0, _row);
        if (right is not null) _rows.Controls.Add(right, 1, _row);
        if (left is not null && right is null) _rows.SetColumnSpan(left, 2);
        _row++;
    }
}
