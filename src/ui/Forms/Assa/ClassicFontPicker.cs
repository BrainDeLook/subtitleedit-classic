using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.AssistedEditing;
namespace Nikse.SubtitleEdit.Forms.Assa
{
    public sealed class ClassicFontPicker : PositionAndSizeForm
    {
        private readonly TabControl _tabs = new TabControl { Dock = DockStyle.Fill };
        private readonly TextBox _search = new TextBox { Dock = DockStyle.Fill };
        private readonly ListBox _installed = new ListBox { Dock = DockStyle.Fill }, _collected = new ListBox { Dock = DockStyle.Fill };
        private readonly Label _sample = new Label { Dock = DockStyle.Fill, Text = "Aa Бб — Пример / Sample\n日本語 中文 한국어 العربية", UseCompatibleTextRendering = false, TextAlign = ContentAlignment.MiddleCenter };
        private readonly string[] _systemFonts, _collectionFonts;
        private Font _previewFont;
        private float _previewSize = 22;
        public string SelectedFont => (_tabs.SelectedIndex == 0 ? _installed : _collected).SelectedItem as string;
        private static string L(string ru, string en) => ClassicAssistedText.L(ru, en);
        public ClassicFontPicker(string current, string sampleText = null)
        {
            if (!string.IsNullOrWhiteSpace(sampleText)) _sample.Text = sampleText;
            Text = L("Выбор шрифта", "Choose font"); Size = new Size(600, 560); MinimumSize = new Size(430, 400); StartPosition = FormStartPosition.CenterParent;
            using (var fonts = new System.Drawing.Text.InstalledFontCollection()) _systemFonts = fonts.Families.Select(f => f.Name).Distinct().OrderBy(s => s).ToArray();
            _collectionFonts = ClassicFontCollection.CollectedNames().OrderBy(s => s).ToArray();
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10), RowCount = 4, ColumnCount=1 }; root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 32)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 80)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            var system = new TabPage(L("Установленные", "Installed")); system.Controls.Add(ClassicPickerUi.FilteredList(_installed,_search,()=>_installed.Items.Count)); var collected = new TabPage(L("Коллекция Subtitle Edit", "Subtitle Edit collection")); collected.Controls.Add(ClassicPickerUi.FilteredList(_collected,_search,()=>_collected.Items.Count)); _tabs.TabPages.Add(system); _tabs.TabPages.Add(collected);
            var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft }; var cancel = new Button { Text = L("Отмена", "Cancel"), DialogResult = DialogResult.Cancel, AutoSize = true }; var ok = new Button { Text = L("Выбрать", "Select"), AutoSize = true }; ok.Click += (s, e) => { if (SelectedFont != null) DialogResult = DialogResult.OK; }; footer.Controls.Add(cancel); footer.Controls.Add(ok);
            root.Controls.Add(_search, 0, 0); root.Controls.Add(_tabs, 0, 1); root.Controls.Add(_sample, 0, 2); root.Controls.Add(footer, 0, 3); var size = new NumericUpDown { Minimum = 8, Maximum = 72, Value = 22, Width = 65, AccessibleName = L("Размер образца", "Preview size") }; footer.Controls.Add(size);
            size.ValueChanged += (s,e) => { _previewSize = (float)size.Value; Preview(); };
            Controls.Add(root); AcceptButton = ok; CancelButton = cancel;
            _search.TextChanged += (s, e) => RefreshFonts(); _installed.SelectedIndexChanged += (s, e) => Preview(); _collected.SelectedIndexChanged += (s, e) => Preview(); _tabs.SelectedIndexChanged += (s, e) => Preview();
            foreach (var list in new[] { _installed, _collected })
            {
                list.MouseDoubleClick += (s, e) =>
                {
                    if (e.Button == MouseButtons.Left && list.IndexFromPoint(e.Location) >= 0) ok.PerformClick();
                };
            }
            RefreshFonts();
            if (_installed.Items.Contains(current)) _installed.SelectedItem = current;
            if (_collected.Items.Contains(current)) { _collected.SelectedItem = current; if (!_installed.Items.Contains(current)) _tabs.SelectedIndex = 1; }
            Shown += (s,e) => _search.Focus();
            FormClosed += (s, e) => _previewFont?.Dispose(); UiUtil.FixFonts(this);
        }
        private void RefreshFonts() { var selected=SelectedFont; _installed.Items.Clear(); _collected.Items.Clear(); _installed.Items.AddRange(_systemFonts.Where(f => f.IndexOf(_search.Text, StringComparison.OrdinalIgnoreCase) >= 0).ToArray()); _collected.Items.AddRange(_collectionFonts.Where(f => f.IndexOf(_search.Text, StringComparison.OrdinalIgnoreCase) >= 0).ToArray()); foreach(var list in new[]{_installed,_collected})if(list.Items.Count>0){var index=list.Items.IndexOf(selected??"");list.SelectedIndex=index<0?0:index;} }
        private void Preview() { if (SelectedFont == null) return; try { var font = new Font(SelectedFont, _previewSize); var old = _previewFont; _previewFont=font; _sample.Font = font; old?.Dispose(); } catch (ArgumentException) { } }
    }
}
