using System;
using System.Drawing;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.ClassicImageExport;
using SkiaSharp;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class ExportPngXml
    {
        private ClassicImageLayout _imageProfile;

        private void InitializeClassicImageProfile()
        {
            _imageProfile = ClassicImageLayout.Load();
            var button = new Button
            {
                Name = "ClassicTextLayout", Text = ClassicLocalization.Text("Расположение текста…", "Text layout…"),
                AutoSize = true, Left = 420, Top = buttonExport.Top, Anchor = AnchorStyles.Bottom | AnchorStyles.Left
            };
            button.Click += (sender, args) => EditClassicImageLayout();
            Controls.Add(button);
        }

        private void EditClassicImageLayout()
        {
            using (var form = new Form { Text = ClassicLocalization.Text("Расположение текста", "Text layout"),
                Size = new Size(570, 450), MinimumSize = new Size(520, 390), StartPosition = FormStartPosition.CenterParent,
                ShowInTaskbar = false, MinimizeBox = false, MaximizeBox = false })
            using (var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 2,
                AutoScroll = true, RowCount = 10 })
            {
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 57));
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 43));
                var rtl = new CheckBox { Text = ClassicLocalization.Text("Справа налево", "Right to left"), AutoSize = true, Checked = _imageProfile.IsRightToLeft };
                var ass = new CheckBox { Text = ClassicLocalization.Text("Использовать стили ASS/SSA", "Use ASS/SSA styles"), AutoSize = true, Checked = _imageProfile.UseAssStyles };
                layout.Controls.Add(rtl, 0, 0); layout.Controls.Add(ass, 1, 0);
                var alignment = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top };
                alignment.Items.Add(ClassicLocalization.Text("Из исходного файла / стандартное", "Source / default"));
                var positions = LanguageSettings.Current.SubStationAlphaStyles;
                alignment.Items.AddRange(new object[]
                {
                    "↖ " + positions.TopLeft, "↑ " + positions.TopCenter, "↗ " + positions.TopRight,
                    "← " + positions.MiddleLeft, "• " + positions.MiddleCenter, "→ " + positions.MiddleRight,
                    "↙ " + positions.BottomLeft, "↓ " + positions.BottomCenter, "↘ " + positions.BottomRight,
                });
                alignment.SelectedIndex = _imageProfile.OverrideAlignment ? (int)_imageProfile.Alignment + 1 : 0;
                layout.Controls.Add(new Label { Text = ClassicLocalization.Text("Выравнивание", "Alignment"), AutoSize = true }, 0, 1); layout.Controls.Add(alignment, 1, 1);
                var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top };
                box.Items.AddRange(new object[] { ClassicLocalization.Text("Из основного окна", "From main window"), ClassicLocalization.Text("Без плашки", "None"), ClassicLocalization.Text("Одна плашка", "One box"), ClassicLocalization.Text("Плашка на строку", "Box per line") });
                box.SelectedIndex = _imageProfile.OverrideBox ? (int)_imageProfile.BoxType + 1 : 0;
                layout.Controls.Add(new Label { Text = ClassicLocalization.Text("Фоновая плашка", "Background box"), AutoSize = true }, 0, 2); layout.Controls.Add(box, 1, 2);
                var color = new TextBox { Text = _imageProfile.BoxColor, Dock = DockStyle.Top };
                layout.Controls.Add(new Label { Text = ClassicLocalization.Text("Цвет (#AARRGGBB)", "Color (#AARRGGBB)"), AutoSize = true }, 0, 3); layout.Controls.Add(color, 1, 3);
                var pads = new NumericUpDown[4];
                var values = new[] { _imageProfile.BoxPaddingLeft, _imageProfile.BoxPaddingRight, _imageProfile.BoxPaddingTop, _imageProfile.BoxPaddingBottom };
                var names = new[] { ClassicLocalization.Text("Отступ слева", "Left padding"), ClassicLocalization.Text("Отступ справа", "Right padding"), ClassicLocalization.Text("Отступ сверху", "Top padding"), ClassicLocalization.Text("Отступ снизу", "Bottom padding") };
                for (var i = 0; i < pads.Length; i++)
                {
                    pads[i] = new NumericUpDown { Minimum = 0, Maximum = 1000, Value = values[i], Dock = DockStyle.Top };
                    layout.Controls.Add(new Label { Text = names[i], AutoSize = true }, 0, i + 4); layout.Controls.Add(pads[i], 1, i + 4);
                }
                var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Bottom, Height = 42, Padding = new Padding(4) };
                var cancel = new Button { Text = LanguageSettings.Current.General.Cancel, DialogResult = DialogResult.Cancel, AutoSize = true };
                var ok = new Button { Text = LanguageSettings.Current.General.Ok, AutoSize = true };
                ok.Click += (sender, args) =>
                {
                    if (!SKColor.TryParse(color.Text, out _)) { color.Focus(); color.SelectAll(); return; }
                    _imageProfile = new ClassicImageLayout { IsRightToLeft = rtl.Checked, UseAssStyles = ass.Checked,
                        OverrideAlignment = alignment.SelectedIndex > 0, Alignment = alignment.SelectedIndex > 0 ? (ExportAlignment)(alignment.SelectedIndex - 1) : ExportAlignment.BottomCenter,
                        OverrideBox = box.SelectedIndex > 0, BoxType = box.SelectedIndex > 0 ? (ExportBoxType)(box.SelectedIndex - 1) : ExportBoxType.None,
                        BoxColor = color.Text, BoxPaddingLeft = (int)pads[0].Value, BoxPaddingRight = (int)pads[1].Value,
                        BoxPaddingTop = (int)pads[2].Value, BoxPaddingBottom = (int)pads[3].Value };
                    _imageProfile.Save(); form.DialogResult = DialogResult.OK;
                };
                buttons.Controls.AddRange(new Control[] { cancel, ok }); form.Controls.Add(layout); form.Controls.Add(buttons);
                form.AcceptButton = ok; form.CancelButton = cancel; UiUtil.FixFonts(form);
                if (form.ShowDialog(this) == DialogResult.OK) GeneratePreview();
            }
        }

        private string GetClassicPixelAspect()
        {
            var resolution = comboBoxResolution.Text;
            if (resolution.StartsWith("PAL 16:9", StringComparison.Ordinal)) return ExportPixelAspect.Pal16x9;
            if (resolution.StartsWith("PAL 4:3", StringComparison.Ordinal)) return ExportPixelAspect.Pal4x3;
            if (resolution.StartsWith("NTSC 16:9", StringComparison.Ordinal)) return ExportPixelAspect.Ntsc16x9;
            if (resolution.StartsWith("NTSC 4:3", StringComparison.Ordinal)) return ExportPixelAspect.Ntsc4x3;
            return "";
        }

        private void ApplyClassicImageProfile(MakeBitmapParameter parameter)
        {
            parameter.UseAssStyles = _imageProfile.UseAssStyles;
            parameter.IsRightToLeft = _imageProfile.IsRightToLeft;
            parameter.BoxPaddingLeft = _imageProfile.BoxPaddingLeft; parameter.BoxPaddingRight = _imageProfile.BoxPaddingRight;
            parameter.BoxPaddingTop = _imageProfile.BoxPaddingTop; parameter.BoxPaddingBottom = _imageProfile.BoxPaddingBottom;
            if (_imageProfile.OverrideAlignment)
                parameter.Alignment = new[] { ContentAlignment.TopLeft, ContentAlignment.TopCenter, ContentAlignment.TopRight,
                    ContentAlignment.MiddleLeft, ContentAlignment.MiddleCenter, ContentAlignment.MiddleRight,
                    ContentAlignment.BottomLeft, ContentAlignment.BottomCenter, ContentAlignment.BottomRight }[(int)_imageProfile.Alignment];
            if (_imageProfile.OverrideBox)
            {
                var color = SKColor.Parse(_imageProfile.BoxColor);
                parameter.BackgroundColor = _imageProfile.BoxType == ExportBoxType.None ? Color.Transparent : Color.FromArgb(color.Alpha, color.Red, color.Green, color.Blue);
                parameter.BoxSingleLine = _imageProfile.BoxType == ExportBoxType.BoxPerLine;
            }
        }
    }
}
