using System;
using System.Drawing;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Forms.Assa;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Forms
{
    public static class ClassicPickerUi
    {
        public static void FilterInPlace(Control list, TextBox search, Func<int> count)
        {
            var parent = list.Parent; var index = parent.Controls.GetChildIndex(list); var bounds = list.Bounds;
            var dock = list.Dock; var anchor = list.Anchor; var margin = list.Margin;
            parent.Controls.Remove(list); var host = FilteredList(list, search, count);
            host.Bounds = bounds; host.Dock = dock; host.Anchor = anchor; host.Margin = margin; host.TabIndex = list.TabIndex;
            parent.Controls.Add(host); parent.Controls.SetChildIndex(host, index);
        }

        public static Control FilteredList(Control list, TextBox search, Func<int> count)
        {
            var host = new Panel { Dock = DockStyle.Fill };
            var note = new Label { Name = "classicNoMatches", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = SystemColors.GrayText, BackColor = SystemColors.Window, Text = ClassicEditor55Settings.L("Совпадений нет", "No matches"), Visible = false };
            list.Dock = DockStyle.Fill; host.Controls.Add(list); host.Controls.Add(note);
            void Update() { note.Visible = count() == 0 && !string.IsNullOrWhiteSpace(search.Text); if (note.Visible) note.BringToFront(); }
            search.TextChanged += (s, e) => { if (host.IsHandleCreated) host.BeginInvoke((Action)(() => { if (!host.IsDisposed) Update(); })); else Update(); };
            host.HandleCreated += (s, e) => Update();
            return host;
        }

        public static void FontButton(NikseComboBox combo) => FontButton(combo, () => combo.Text,
            name => { if (!combo.Items.Contains(name)) combo.Items.Add(name); combo.SelectedItem = name; combo.Text = name; });
        public static void FontButton(ComboBox combo) => FontButton(combo, () => combo.Text,
            name => { if (!combo.Items.Contains(name)) combo.Items.Add(name); combo.SelectedItem = name; combo.Text = name; });

        private static void FontButton(Control combo, Func<string> font, Action<string> select)
        {
            var parent = combo.Parent;
            var index = parent.Controls.GetChildIndex(combo);
            var bounds = combo.Bounds; var dock = combo.Dock; var anchor = combo.Anchor; var margin = combo.Margin;
            var table = parent as TableLayoutPanel;
            var cell = table?.GetPositionFromControl(combo); var columnSpan = table?.GetColumnSpan(combo) ?? 1; var rowSpan = table?.GetRowSpan(combo) ?? 1;
            var row = new Panel { Name = combo.Name + "WithPicker", Bounds = bounds, Dock = dock, Anchor = anchor, Margin = margin, TabIndex = combo.TabIndex };
            var button = new Button { Name = "classicPickFont", Text = "…", Dock = DockStyle.Right, Width = 29, TabIndex = 1,
                AccessibleName = ClassicEditor55Settings.L("Выбор шрифта", "Choose font"), Enabled = combo.Enabled };
            button.Click += (s, e) =>
            {
                using (var picker = new ClassicFontPicker(font())) if (picker.ShowDialog(combo.FindForm()) == DialogResult.OK) select(picker.SelectedFont);
            };
            combo.EnabledChanged += (s, e) => button.Enabled = combo.Enabled;
            parent.Controls.Remove(combo); combo.Dock = DockStyle.Fill; combo.Margin = Padding.Empty; combo.TabIndex = 0;
            row.Controls.Add(combo); row.Controls.Add(button);
            if (table != null) { table.Controls.Add(row, cell.Value.Column, cell.Value.Row); table.SetColumnSpan(row, columnSpan); table.SetRowSpan(row, rowSpan); }
            else parent.Controls.Add(row);
            parent.Controls.SetChildIndex(row, index);
        }
    }
}
