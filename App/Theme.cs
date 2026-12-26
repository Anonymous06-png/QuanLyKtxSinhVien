using System.Drawing.Drawing2D;
using System.Globalization;

namespace Ktx.Desktop;

// Các màn hình và hộp thoại dùng chung màu, lưới dữ liệu và nút bấm.
internal static class Theme
{
    public static readonly bool HighContrast = SystemInformation.HighContrast;
    public static readonly Color Navy = HighContrast ? SystemColors.Window : Color.FromArgb(20, 39, 60);
    public static readonly Color Ink = HighContrast ? SystemColors.WindowText : Color.FromArgb(21, 41, 61);
    public static readonly Color Muted = HighContrast ? SystemColors.WindowText : Color.FromArgb(74, 95, 116);
    public static readonly Color Teal = HighContrast ? SystemColors.Highlight : Color.FromArgb(0, 105, 92);
    public static readonly Color OnTeal = HighContrast ? SystemColors.HighlightText : Color.White;
    public static readonly Color Canvas = HighContrast ? SystemColors.Window : Color.FromArgb(243, 246, 249);
    public static readonly Color Surface = HighContrast ? SystemColors.Window : Color.White;
    public static readonly Color Border = HighContrast ? SystemColors.WindowText : Color.FromArgb(209, 220, 230);
    public static readonly Color Tint = HighContrast ? SystemColors.Window : Color.FromArgb(220, 243, 236);
    public static readonly Color Error = HighContrast ? SystemColors.WindowText : Color.FromArgb(156, 40, 36);
    public static readonly Color Blue = HighContrast ? SystemColors.WindowText : Color.FromArgb(42, 80, 151);
    public static readonly Color Sky = HighContrast ? SystemColors.Window : Color.FromArgb(228, 237, 253);
    public static Font Face(float size = 10, bool bold = false) =>
        new("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point);

    public static Label Label(string text, float size = 10, bool bold = false, Color? color = null) => new()
    {
        Text = text, UseMnemonic = false, Font = Face(size, bold), Dock = DockStyle.Fill,
        AutoEllipsis = true, AutoSize = false, ForeColor = color ?? Ink,
        Margin = Padding.Empty, TextAlign = ContentAlignment.MiddleLeft
    };

    public static TableLayoutPanel Table(int columns, int rows) => new()
    {
        ColumnCount = columns, RowCount = rows, Dock = DockStyle.Fill,
        Margin = Padding.Empty, Padding = Padding.Empty
    };

    public static Button Button(string text, bool primary = false)
    {
        var button = new Button
        {
            Text = text, UseVisualStyleBackColor = false, AutoEllipsis = true,
            FlatStyle = FlatStyle.Flat, Dock = DockStyle.Fill, Font = Face(10, true),
            Margin = Padding.Empty, Cursor = Cursors.Hand
        };
        Style(button, primary);
        return button;
    }

    public static void Style(Button button, bool primary)
    {
        button.BackColor = primary ? Teal : Surface;
        button.ForeColor = primary ? OnTeal : Ink;
        button.FlatAppearance.BorderSize = primary ? 0 : 1;
        button.FlatAppearance.BorderColor = Border;
        button.FlatAppearance.MouseOverBackColor = HighContrast ? button.BackColor :
            primary ? Color.FromArgb(0, 87, 76) : Color.FromArgb(230, 240, 245);
        button.FlatAppearance.MouseDownBackColor = HighContrast ? button.BackColor :
            primary ? Color.FromArgb(0, 70, 63) : Color.FromArgb(209, 228, 232);
    }

    // Phần tiêu đề dùng chung: bên trái là ngữ cảnh, bên phải là hai thao tác chính.
    public static Control Heading(string title, Button edit, Button add)
    {
        var row = Table(3, 1);
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 174));
        row.Padding = new Padding(0, 0, 0, 17);
        row.Controls.Add(Label(title, 18, true), 0, 0);
        edit.Margin = new Padding(0, 1, 10, 1);
        add.Margin = new Padding(0, 1, 0, 1);
        row.Controls.Add(edit, 1, 0);
        row.Controls.Add(add, 2, 0);
        return row;
    }

    public static TableLayoutPanel Page(Control header, Control tools, DataGridView grid, Label status)
    {
        var page = Table(1, 4);
        page.Padding = new Padding(24, 20, 24, 12);
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 43));
        tools.BackColor = Surface;
        tools.Padding = new Padding(14, 12, 14, 12);
        header.TabIndex = 1;
        tools.TabIndex = 0;
        grid.TabIndex = 2;
        page.Controls.Add(header, 0, 0);
        page.Controls.Add(tools, 0, 1);
        page.Controls.Add(grid, 0, 2);
        page.Controls.Add(status, 0, 3);
        return page;
    }

    public static DataGridView Grid(string title)
    {
        var grid = new DataGridView
        {
            AccessibleName = title, ReadOnly = true, MultiSelect = false, RowHeadersVisible = false,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect, AutoGenerateColumns = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, StandardTab = true,
            BorderStyle = BorderStyle.None, BackgroundColor = Surface, GridColor = Border,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal, Margin = Padding.Empty,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None, EnableHeadersVisualStyles = false,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            Dock = DockStyle.Fill, Font = Face(), ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithoutHeaderText
        };
        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = HighContrast ? Surface : Color.FromArgb(230, 237, 244),
            ForeColor = Ink, Font = Face(9.5f, true), Alignment = DataGridViewContentAlignment.MiddleLeft,
            WrapMode = DataGridViewTriState.False, Padding = new Padding(8, 0, 6, 0)
        };
        grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Surface, ForeColor = Ink,
            SelectionBackColor = HighContrast ? SystemColors.Highlight : Color.FromArgb(208, 234, 244),
            SelectionForeColor = HighContrast ? SystemColors.HighlightText : Ink,
            Padding = new Padding(8, 0, 6, 0), FormatProvider = CultureInfo.GetCultureInfo("vi-VN")
        };
        grid.AlternatingRowsDefaultCellStyle.BackColor = HighContrast ? Surface : Color.FromArgb(248, 250, 253);
        void ResizeRows()
        {
            grid.ColumnHeadersHeight = grid.LogicalToDeviceUnits(42);
            grid.RowTemplate.Height = grid.LogicalToDeviceUnits(46);
            foreach (DataGridViewRow row in grid.Rows) row.Height = grid.RowTemplate.Height;
            foreach (DataGridViewColumn column in grid.Columns)
                if (column.Tag is int minimum) column.MinimumWidth = grid.LogicalToDeviceUnits(minimum);
        }
        grid.HandleCreated += (_, _) => ResizeRows();
        grid.DpiChangedAfterParent += (_, _) => ResizeRows();
        return grid;
    }

    public static void Column(DataGridView grid, string property, string label, int width,
        DataGridViewContentAlignment align = DataGridViewContentAlignment.MiddleLeft,
        bool money = false, bool bold = false)
    {
        var column = new DataGridViewTextBoxColumn
        {
            Name = property, DataPropertyName = property, HeaderText = label, FillWeight = width,
            SortMode = DataGridViewColumnSortMode.NotSortable, Tag = width,
            MinimumWidth = grid.LogicalToDeviceUnits(width)
        };
        column.DefaultCellStyle.Alignment = column.HeaderCell.Style.Alignment = align;
        if (money) column.DefaultCellStyle.Format = "N0";
        if (bold) column.DefaultCellStyle.Font = Face(10, true);
        grid.Columns.Add(column);
    }

    public static void ErrorDialog(IWin32Window owner, Exception ex)
    {
        string message = ex is ArgumentException or InvalidOperationException
            ? ex.Message : "Không thể truy cập dữ liệu phòng. Kiểm tra tệp SQLite rồi thử lại.";
        MessageBox.Show(owner, message, "Quản lý phòng", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}

// Biểu tượng nét vẽ theo DPI: không cần tệp hình hoặc phông biểu tượng bên ngoài.
internal enum Symbol { Building, Home, Student, Room, Contract, Invoice }

internal static class Symbols
{
    public static void Draw(Graphics g, Symbol symbol, Color color, Rectangle rect)
    {
        var saved = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(rect.X, rect.Y);
        g.ScaleTransform(rect.Width / 24f, rect.Height / 24f);
        using var pen = new Pen(color, 1.7f)
        { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        switch (symbol)
        {
            case Symbol.Building:
                g.DrawRectangle(pen, 4, 2, 16, 20);
                for (int y = 6; y <= 14; y += 4)
                    for (int x = 8; x <= 16; x += 4) g.DrawLine(pen, x, y, x, y + 1);
                g.DrawRectangle(pen, 10, 18, 4, 4);
                break;
            case Symbol.Home:
                g.DrawLines(pen, new Point[] { new(2, 11), new(12, 3), new(22, 11) });
                g.DrawLines(pen, new Point[] { new(5, 9), new(5, 21), new(19, 21), new(19, 9) });
                g.DrawRectangle(pen, 10, 14, 4, 7);
                break;
            case Symbol.Student:
                g.DrawEllipse(pen, 8, 3, 8, 8);
                g.DrawArc(pen, 4, 14, 16, 12, 180, 180);
                break;
            case Symbol.Room:
                g.DrawRectangle(pen, 5, 3, 14, 18);
                g.DrawLine(pen, 14, 13, 15, 13);
                g.DrawLine(pen, 2, 21, 22, 21);
                break;
            case Symbol.Contract:
                g.DrawRectangle(pen, 5, 2, 14, 20);
                g.DrawLine(pen, 9, 7, 15, 7);
                g.DrawLine(pen, 9, 11, 15, 11);
                g.DrawLines(pen, new Point[] { new(9, 17), new(11, 19), new(15, 15) });
                break;
            case Symbol.Invoice:
                g.DrawLines(pen, new Point[] { new(5, 21), new(5, 3), new(19, 3), new(19, 21),
                    new(16, 19), new(14, 21), new(12, 19), new(10, 21), new(8, 19), new(5, 21) });
                g.DrawLine(pen, 9, 8, 15, 8);
                g.DrawLine(pen, 9, 13, 15, 13);
                break;
        }
        g.Restore(saved);
    }
}
