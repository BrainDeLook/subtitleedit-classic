using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Controls
{
    public sealed class ClassicQualityPanel : UserControl
    {
        private readonly DataGridView _issues = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
            AllowUserToDeleteRows = false, RowHeadersVisible = false, MultiSelect = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, AutoGenerateColumns = false };
        private readonly ListBox _bookmarks = new ListBox { Dock = DockStyle.Fill };
        private readonly FlowLayoutPanel _chips = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, MaximumSize = new Size(0, 130), AutoScroll = true };
        private readonly TextBox _tag = new TextBox { Dock = DockStyle.Top };
        private readonly Label _summary = new Label { Dock = DockStyle.Top, Height = 36 };
        private readonly Button _fix = new Button { Text = L("Исправить выбранное", "Fix selected"), Dock = DockStyle.Bottom, Height = 30 };
        private Paragraph _cue;
        private string _tagSource;
        private Match _chosenTag;
        public Action<ClassicLineError> NavigateIssue { get; set; }
        public Action<ClassicLineError> FixIssue { get; set; }
        public Action<int> NavigateBookmark { get; set; }
        public Action<Paragraph, string, string> ReplaceTag { get; set; }
        private static string L(string ru, string en) => ClassicTextTools.L(ru, en);
        public ClassicQualityPanel()
        {
            Width = 310;
            MinimumSize = new Size(230, 180);
            var tabs = new TabControl { Dock = DockStyle.Fill };
            var issues = new TabPage(L("Ошибки", "Issues"));
            var marks = new TabPage(L("Закладки", "Bookmarks"));
            var tags = new TabPage(L("Теги ASS", "ASS tags")) { AutoScroll = true };
            _issues.Columns.Add(new DataGridViewTextBoxColumn { Name = "Number", HeaderText = "#", Width = 42 });
            _issues.Columns.Add(new DataGridViewTextBoxColumn { Name = "Issue", HeaderText = L("Ошибка", "Issue"), AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
            _issues.SelectionChanged += (s, e) => { var issue = SelectedIssue; _fix.Enabled = issue != null; };
            _issues.CellDoubleClick += (s, e) => { if (SelectedIssue != null) NavigateIssue?.Invoke(SelectedIssue); };
            _fix.Click += (s, e) => { if (SelectedIssue != null) FixIssue?.Invoke(SelectedIssue); };
            issues.Controls.Add(_issues); issues.Controls.Add(_fix); issues.Controls.Add(_summary);
            _bookmarks.DoubleClick += (s, e) => { if (_bookmarks.SelectedItem is BookmarkRow row) NavigateBookmark?.Invoke(row.Index); };
            marks.Controls.Add(_bookmarks);
            var actions = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
            var apply = new Button { Text = L("Изменить тег", "Update tag"), AutoSize = true };
            var remove = new Button { Text = L("Удалить тег", "Remove tag"), AutoSize = true };
            apply.Click += (s, e) => ChangeTag(_tag.Text);
            remove.Click += (s, e) => ChangeTag("");
            actions.Controls.AddRange(new Control[] { apply, remove });
            tags.Controls.Add(actions); tags.Controls.Add(_tag); tags.Controls.Add(_chips);
            tabs.TabPages.AddRange(new[] { issues, marks, tags });
            Controls.Add(tabs);
        }
        private ClassicLineError SelectedIssue => _issues.CurrentRow?.Tag as ClassicLineError;
        public void ShowResults(IReadOnlyList<ClassicLineError> issues, Subtitle subtitle)
        {
            var old = SelectedIssue;
            _issues.Rows.Clear();
            foreach (var issue in issues)
            {
                var row = _issues.Rows[_issues.Rows.Add(issue.Number, issue.Category + ": " + issue.Detail)];
                row.Tag = issue; row.Cells[1].ToolTipText = issue.Text;
                if (old != null && old.Cue.Id == issue.Cue.Id && old.Type == issue.Type) _issues.CurrentCell = row.Cells[0];
            }
            _summary.Text = ClassicErrorReport.Summary(issues, subtitle.Paragraphs.Count);
            _bookmarks.BeginUpdate(); _bookmarks.Items.Clear();
            for (int i = 0; i < subtitle.Paragraphs.Count; i++)
                if (!string.IsNullOrEmpty(subtitle.Paragraphs[i].Bookmark)) _bookmarks.Items.Add(new BookmarkRow(i, subtitle.Paragraphs[i]));
            _bookmarks.EndUpdate(); _fix.Enabled = SelectedIssue != null;
        }
        public void ShowTags(Paragraph cue)
        {
            if (ReferenceEquals(cue, _cue) && _tagSource == cue?.Text) return;
            _cue = cue; _tagSource = cue?.Text; _chosenTag = null; _tag.Clear();
            foreach (Control control in _chips.Controls.Cast<Control>().ToArray()) control.Dispose();
            if (cue == null) return;
            foreach (Match match in Regex.Matches(cue.Text ?? "", @"\{[^{}]*\}"))
            {
                var captured = match;
                var button = new Button { Text = match.Value, AutoSize = true, MaximumSize = new Size(260, 70) };
                button.Click += (s, e) => { _chosenTag = captured; _tag.Text = captured.Value; };
                _chips.Controls.Add(button);
            }
        }
        private void ChangeTag(string value)
        {
            if (_chosenTag == null || _cue == null) return;
            if (value.Length > 0 && !Regex.IsMatch(value, @"^\{[^{}]*\}$"))
            { MessageBox.Show(this, L("Введите один полный блок {\\тег}.", "Enter one complete {\\tag} block.")); return; }
            var updated = _tagSource.Remove(_chosenTag.Index, _chosenTag.Length).Insert(_chosenTag.Index, value);
            ReplaceTag?.Invoke(_cue, _tagSource, updated);
        }
        private sealed class BookmarkRow
        {
            public int Index { get; }
            private readonly string _text;
            public BookmarkRow(int index, Paragraph cue) { Index = index; _text = (index + 1) + " · " + cue.Bookmark.Replace(Environment.NewLine, " / "); }
            public override string ToString() => _text;
        }
    }
}
