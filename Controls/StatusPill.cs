namespace Ktx.Controls;

// Vẽ cột trạng thái thành nhãn bo góc. Màu chữ, màu nền do sự kiện CellFormatting của từng trang chọn.
internal static class StatusPill
{
    public static void Attach(DataGridView grid, string columnName)
    {
        grid.CellPainting += (_, e) =>
        {
            if (SystemInformation.HighContrast || e.RowIndex < 0 || e.ColumnIndex < 0 || e.Graphics is null ||
                e.CellStyle is null || grid.Columns[e.ColumnIndex].Name != columnName) return;

            // 1. Tô nền giống các ô khác trong dòng. 2. Vẽ nhãn. 3. Viết chữ.
            var rowColor = e.State.HasFlag(DataGridViewElementStates.Selected)
                ? grid.DefaultCellStyle.SelectionBackColor : grid.DefaultCellStyle.BackColor;
            using var row = new SolidBrush(rowColor);
            using var line = new Pen(grid.GridColor);
            using var pill = new SolidBrush(e.CellStyle.BackColor);
            var cell = e.CellBounds;
            e.Graphics.FillRectangle(row, cell);
            e.Graphics.DrawLine(line, cell.Left, cell.Bottom - 1, cell.Right, cell.Bottom - 1);

            string text = e.FormattedValue?.ToString() ?? "";
            var font = e.CellStyle.Font ?? grid.Font;
            int height = grid.LogicalToDeviceUnits(26);
            int width = Math.Min(cell.Width - 8,
                TextRenderer.MeasureText(text, font).Width + grid.LogicalToDeviceUnits(14));
            var box = new Rectangle(cell.Left + (cell.Width - width) / 2,
                cell.Top + (cell.Height - height) / 2, width, height);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.FillRoundedRectangle(pill, box, new Size(height, height));
            TextRenderer.DrawText(e.Graphics, text, font, box, e.CellStyle.ForeColor, TextFormatFlags.HorizontalCenter |
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            e.Handled = true; // Báo cho lưới biết ô này đã vẽ xong.
        };
    }
}
