using System;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Forms.Options
{
    public sealed partial class Settings
    {
        private void AddClassicTextEditorSettings(GroupBox group)
        {
            var label = new Label
            {
                AutoSize = true, Left = 12, Top = 166,
                Text = ClassicEditor55Settings.L("Расположение поля текста субтитров", "Subtitle text box position"),
            };
            var placement = new ComboBox
            {
                Name = "classicSubtitleEditBoxPosition", DropDownStyle = ComboBoxStyle.DropDownList,
                Top = 162, Left = label.Right + 8, Width = 200, AccessibleName = label.Text,
            };
            placement.Items.AddRange(new object[]
            {
                ClassicEditor55Settings.L("Под таблицей", "Text box below grid"),
                ClassicEditor55Settings.L("Правка в таблице", "Inline editing in grid"),
                ClassicEditor55Settings.L("Над таблицей", "Text box above grid"),
            });
            placement.SelectedIndex = (int)_classic55Settings.SubtitleEditBoxPosition;
            placement.SelectedIndexChanged += (_, _) =>
                _classic55Settings.SubtitleEditBoxPosition = (ClassicSubtitleEditBoxPosition)placement.SelectedIndex;
            label.SizeChanged += (_, _) => placement.Left = label.Right + 8;

            var focus = new CheckBox
            {
                Name = "classicGridFocusTextOnSingleClick", AutoSize = true, Left = 12, Top = 191,
                Text = ClassicEditor55Settings.L("Один щелчок по строке: перейти к тексту без перемотки видео",
                    "Single click on a row: focus text box without seeking video"),
                Checked = _classic55Settings.FocusTextOnSingleClick,
            };
            focus.CheckedChanged += (_, _) => _classic55Settings.FocusTextOnSingleClick = focus.Checked;
            var center = new CheckBox
            {
                Name = "classicGridCenterSelectedRow", AutoSize = true, Left = 12, Top = 218,
                Text = ClassicEditor55Settings.L("Фиксировать положение выбранной строки", "Keep the selected row at a fixed position"),
                Checked = _classic55Settings.CenterSelectedRow,
            };
            var positionLabel = new Label
            {
                AutoSize = true, Left = 28, Top = 246,
                Text = ClassicEditor55Settings.L("Положение строки от верха таблицы, %", "Selected row position from top of grid (%)"),
            };
            var position = new NumericUpDown
            {
                Name = "classicGridSelectedRowPosition", Left = positionLabel.Right + 8, Top = 242,
                Width = 60, Maximum = 100, Value = _classic55Settings.CenterSelectedRowPositionPercent,
                Enabled = center.Checked, AccessibleName = positionLabel.Text,
            };
            positionLabel.SizeChanged += (_, _) => position.Left = positionLabel.Right + 8;
            center.CheckedChanged += (_, _) => position.Enabled = _classic55Settings.CenterSelectedRow = center.Checked;
            position.ValueChanged += (_, _) => _classic55Settings.CenterSelectedRowPositionPercent = (int)position.Value;
            group.Controls.AddRange(new Control[] { label, placement, focus, center, positionLabel, position });
        }
    }
}
