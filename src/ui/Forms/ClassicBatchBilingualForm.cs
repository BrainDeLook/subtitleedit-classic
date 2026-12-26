using System;
using System.Drawing;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Forms.AudioToText;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed class ClassicBatchBilingualForm : Form
    {
        public ClassicBatchBilingualOptions Options { get; }
        public ClassicBatchBilingualForm(ClassicBatchBilingualOptions options)
        {
            Options = options.Copy();
            Text = ClassicSpeechSettings.L("Оригинал и перевод — стили ASS", "Original and translation — ASS styles");
            StartPosition = FormStartPosition.CenterParent; MinimumSize = new Size(500, 430); Size = new Size(560, 465);
            var tabs = new TabControl { Dock = DockStyle.Fill };
            AddStyle(tabs, ClassicSpeechSettings.L("Оригинал", "Original"), Options.Original);
            AddStyle(tabs, ClassicSpeechSettings.L("Перевод", "Translation"), Options.Translation);
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
            var cancel = new Button { Text = LanguageSettings.Current.General.Cancel, DialogResult = DialogResult.Cancel, AutoSize = true };
            var ok = new Button { Text = LanguageSettings.Current.General.Ok, AutoSize = true };
            ok.Click += (s, e) => { try { Options.Save(); DialogResult = DialogResult.OK; } catch (Exception error) when (error is System.IO.IOException || error is UnauthorizedAccessException || error is ArgumentException) { MessageBox.Show(this, error.Message, Text); } };
            buttons.Controls.Add(cancel); buttons.Controls.Add(ok); Controls.Add(tabs); Controls.Add(buttons); AcceptButton = ok; CancelButton = cancel;
            UiUtil.FixFonts(this);
        }
        private void AddStyle(TabControl tabs, string title, SsaStyle style)
        {
            var page = new TabPage(title); tabs.TabPages.Add(page);
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            var table = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, Padding = new Padding(12) };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44)); table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56)); scroll.Controls.Add(table); page.Controls.Add(scroll);
            void Row(string label, Control control) { table.RowStyles.Add(new RowStyle(SizeType.AutoSize)); var row = table.RowCount++; table.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 8, 3, 8) }, 0, row); control.Anchor = AnchorStyles.Left | AnchorStyles.Right; table.Controls.Add(control, 1, row); }
            var fontName = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, Text = style.FontName };
            foreach (var family in FontFamily.Families) fontName.Items.Add(family.Name);
            fontName.TextChanged += (s, e) => style.FontName = fontName.Text.Trim(); Row(ClassicSpeechSettings.L("Шрифт", "Font"), fontName);
            ClassicPickerUi.FontButton(fontName);
            var size = new NumericUpDown { Minimum = 6, Maximum = 300, Value = style.FontSize }; size.ValueChanged += (s, e) => style.FontSize = size.Value; Row(ClassicSpeechSettings.L("Размер", "Size"), size);
            var bold = new CheckBox { Text = ClassicSpeechSettings.L("Полужирный", "Bold"), Checked = style.Bold, AutoSize = true }; bold.CheckedChanged += (s, e) => style.Bold = bold.Checked; Row("", bold);
            var italic = new CheckBox { Text = ClassicSpeechSettings.L("Курсив", "Italic"), Checked = style.Italic, AutoSize = true }; italic.CheckedChanged += (s, e) => style.Italic = italic.Checked; Row("", italic);
            foreach (var outline in new[] { false, true })
            {
                var button = new Button { Text = ClassicSpeechSettings.L("Выбрать…", "Choose…"), UseVisualStyleBackColor = false };
                button.BackColorChanged += (s, e) => button.ForeColor = button.BackColor.GetBrightness() < .5f ? Color.White : Color.Black;
                button.BackColor = outline ? style.Outline : style.Primary;
                button.Click += (s, e) => { using (var dialog = new ColorDialog { Color = button.BackColor, FullOpen = true }) if (dialog.ShowDialog(this) == DialogResult.OK) { button.BackColor = dialog.Color; if (outline) style.Outline = dialog.Color; else style.Primary = dialog.Color; } };
                Row(outline ? ClassicSpeechSettings.L("Цвет контура", "Outline color") : ClassicSpeechSettings.L("Цвет текста", "Text color"), button);
            }
            var width = new NumericUpDown { Minimum = 0, Maximum = 20, DecimalPlaces = 1, Increment = .5m, Value = style.OutlineWidth }; width.ValueChanged += (s, e) => style.OutlineWidth = width.Value; Row(ClassicSpeechSettings.L("Контур", "Outline"), width);
            var shadow = new NumericUpDown { Minimum = 0, Maximum = 20, DecimalPlaces = 1, Increment = .5m, Value = style.ShadowWidth }; shadow.ValueChanged += (s, e) => style.ShadowWidth = shadow.Value; Row(ClassicSpeechSettings.L("Тень", "Shadow"), shadow);
            var top = new CheckBox { Text = ClassicSpeechSettings.L("Сверху кадра", "At top of frame"), Checked = style.Alignment == "8", AutoSize = true }; top.CheckedChanged += (s, e) => style.Alignment = top.Checked ? "8" : "2"; Row(ClassicSpeechSettings.L("Положение", "Position"), top);
        }
    }
}
