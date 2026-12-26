using System.Windows.Forms;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Forms
{
    internal static class ClassicFilterBox55
    {
        public static Control Wrap(TextBox filter)
        {
            var row = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty, Height = filter.PreferredHeight };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 30));
            filter.Dock = DockStyle.Fill;
            filter.Margin = Padding.Empty;
            var clear = new Button { Name = "classicFilterClear", Text = "×", Dock = DockStyle.Fill, Margin = new Padding(3, 0, 0, 0), Enabled = filter.TextLength > 0, AccessibleName = ClassicEditor55Settings.L("Очистить фильтр", "Clear filter") };
            clear.Click += (sender, e) => { filter.Clear(); filter.Focus(); };
            filter.TextChanged += (sender, e) => clear.Enabled = filter.TextLength > 0;
            row.Controls.Add(filter, 0, 0);
            row.Controls.Add(clear, 1, 0);
            return row;
        }
    }
}
