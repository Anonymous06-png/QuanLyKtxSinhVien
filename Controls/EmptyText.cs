namespace Ktx.Controls;

// Viết một câu giữa bảng khi đã tải xong mà không có dòng nào.
internal static class EmptyText
{
    public static void Attach(DataGridView grid, string text)
    {
        grid.DataSourceChanged += (_, _) => grid.Invalidate();
        grid.Resize += (_, _) => grid.Invalidate();
        grid.Paint += (_, e) =>
        {
            if (grid.DataSource is null || grid.RowCount > 0) return;
            var area = grid.ClientRectangle;
            area.Y += grid.ColumnHeadersHeight;
            area.Height -= grid.ColumnHeadersHeight;
            area.Inflate(-grid.LogicalToDeviceUnits(20), 0);
            TextRenderer.DrawText(e.Graphics, text, grid.Font, area, grid.ColumnHeadersDefaultCellStyle.ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
        };
    }
}
