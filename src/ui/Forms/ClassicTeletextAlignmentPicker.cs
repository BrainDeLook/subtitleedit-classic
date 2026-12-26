using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.AssistedEditing;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed class ClassicTeletextAlignmentPicker : Form
    {
        private readonly CheckBox _setRow, _shiftRows, _replaceRows, _setAlignment, _showColumn;
        private readonly NumericUpDown _row, _shift, _replaceFrom, _replaceTo;
        private readonly ComboBox _alignment;
        public ClassicTeletextAlignment Result { get; private set; }
        public bool ShowTeletextColumn => _showColumn.Checked;
        private static string L(string ru, string en) => ClassicAssistedText.L(ru, en);

        public ClassicTeletextAlignmentPicker(Paragraph selected, int count, bool showTeletextColumn)
        {
            Text = L("Выравнивание телетекста", "Teletext alignment");
            ClientSize = new Size(580, 325); MinimumSize = new Size(550, 350);
            StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false;
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(12) };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(root);
            var hint = new Label { AutoSize = true, Dock = DockStyle.Fill, MaximumSize = new Size(550, 0), Margin = new Padding(0, 0, 0, 12),
                Text = string.Format(CultureInfo.CurrentCulture, L("Выбрано реплик: {0}. Отметьте нужные изменения. Строка телетекста и тег выравнивания перемещаются вместе; горизонтальное положение сохраняется.", "Selected cues: {0}. Enable the edits to apply. The teletext row and its alignment tag move together, keeping the horizontal position."), count) };
            root.Controls.Add(hint, 0, 0);
            var grid = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Top, ColumnCount = 2, RowCount = 5, AutoScroll = true };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.Controls.Add(grid, 0, 1);
            var initialRow = int.TryParse(selected.MarginV, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && parsed >= 1 && parsed <= 23 ? parsed : 23;
            _row = Number("TeletextRow", 1, 23, initialRow); _shift = Number("TeletextShift", -22, 22, 1);
            _replaceFrom = Number("TeletextReplaceFrom", 1, 23, initialRow); _replaceTo = Number("TeletextReplaceTo", 1, 23, initialRow);
            _alignment = new ComboBox { Name = "TeletextHorizontalAlignment", DropDownStyle = ComboBoxStyle.DropDownList, Width = 145, Margin = new Padding(6, 3, 3, 3) };
            _alignment.Items.AddRange(new object[] { L("Слева", "Left"), L("По центру", "Center"), L("Справа", "Right") });
            _alignment.SelectedIndex = (int)ClassicTeletextAlignment.GetHorizontalAlignment(selected.Text) - 1;
            _setRow = new CheckBox { Name = "ApplyTeletextRow", Text = L("Строка телетекста (1–23)", "Teletext row (1–23)"), AutoSize = true, Anchor = AnchorStyles.Left };
            _setAlignment = new CheckBox { Name = "ApplyTeletextAlignment", Text = L("Горизонтальное выравнивание", "Horizontal alignment"), AutoSize = true, Anchor = AnchorStyles.Left };
            _shiftRows = new CheckBox { Name = "ApplyTeletextShift", Text = L("Сдвинуть строки на", "Shift rows by"), AutoSize = true, Anchor = AnchorStyles.Left };
            _replaceRows = new CheckBox { Name = "ApplyTeletextReplace", Text = L("Заменить строку", "Replace row"), AutoSize = true, Anchor = AnchorStyles.Left };
            grid.Controls.Add(_setRow, 0, 0); grid.Controls.Add(_row, 1, 0);
            grid.Controls.Add(_setAlignment, 0, 1); grid.Controls.Add(_alignment, 1, 1);
            grid.Controls.Add(_shiftRows, 0, 2); grid.Controls.Add(_shift, 1, 2);
            var replace = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
            replace.Controls.AddRange(new Control[] { _replaceFrom, new Label { Text = "→", AutoSize = true, Margin = new Padding(3, 7, 3, 0) }, _replaceTo });
            grid.Controls.Add(_replaceRows, 0, 3); grid.Controls.Add(replace, 1, 3);
            _showColumn = new CheckBox { Name = "ShowTeletextColumn", Text = L("Показывать столбец телетекста", "Show teletext column"), AutoSize = true, Checked = showTeletextColumn, Margin = new Padding(3, 13, 3, 3) };
            grid.Controls.Add(_showColumn, 0, 4); grid.SetColumnSpan(_showColumn, 2);
            var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Padding = new Padding(0, 8, 0, 0) };
            var cancel = new Button { Text = L("Отмена", "Cancel"), DialogResult = DialogResult.Cancel, AutoSize = true };
            var ok = new Button { Text = "OK", AutoSize = true };
            ok.Click += (s, e) => { Result = new ClassicTeletextAlignment(_setRow.Checked, (int)_row.Value, _shiftRows.Checked, (int)_shift.Value,
                _replaceRows.Checked, (int)_replaceFrom.Value, (int)_replaceTo.Value, _setAlignment.Checked, (ClassicTeletextHorizontalAlignment)(_alignment.SelectedIndex + 1)); DialogResult = DialogResult.OK; };
            buttons.Controls.AddRange(new Control[] { cancel, ok }); root.Controls.Add(buttons, 0, 2); AcceptButton = ok; CancelButton = cancel;
            _row.Enabled = _alignment.Enabled = _shift.Enabled = replace.Enabled = false;
            _setRow.CheckedChanged += (s, e) => _row.Enabled = _setRow.Checked;
            _setAlignment.CheckedChanged += (s, e) => _alignment.Enabled = _setAlignment.Checked;
            _shiftRows.CheckedChanged += (s, e) => _shift.Enabled = _shiftRows.Checked;
            _replaceRows.CheckedChanged += (s, e) => replace.Enabled = _replaceRows.Checked;
            UiUtil.FixFonts(this);
        }

        private static NumericUpDown Number(string name, int min, int max, int value) => new NumericUpDown
        { Name = name, Minimum = min, Maximum = max, Value = value, Width = 75, Margin = new Padding(6, 3, 3, 3) };
    }
}
