using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using MessageBox = Nikse.SubtitleEdit.Forms.SeMsgBox.MessageBox;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class BookmarksGoTo : PositionAndSizeForm
    {
        private readonly Subtitle _subtitle;
        private readonly Action _beforeChange;
        private TextBox _filter;

        public BookmarksGoTo(Subtitle subtitle, Action beforeChange = null)
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            UiUtil.FixFonts(this);
            Text = LanguageSettings.Current.Bookmarks.GoToBookmark;
            buttonExport.Text = LanguageSettings.Current.MultipleReplace.Export;
            buttonOK.Text = LanguageSettings.Current.General.Ok;
            buttonCancel.Text = LanguageSettings.Current.General.Cancel;
            columnHeaderNumber.Text = LanguageSettings.Current.General.NumberSymbol;
            columnHeaderStartTime.Text = LanguageSettings.Current.General.StartTime;
            columnHeaderText.Text = LanguageSettings.Current.General.Text;

            toolStripMenuItemRename.Text = LanguageSettings.Current.Bookmarks.EditBookmark;
            exportToolStripMenuItem.Text = LanguageSettings.Current.MultipleReplace.Export;
            deleteToolStripMenuItem.Text = LanguageSettings.Current.SubStationAlphaStyles.Remove;
            deleteAllToolStripMenuItem.Text = LanguageSettings.Current.SubStationAlphaStyles.RemoveAll;

            _subtitle = subtitle; _beforeChange = beforeChange;
            var import = new Button { Text = Nikse.SubtitleEdit.Logic.AssistedEditing.ClassicAssistedText.L("Импорт…", "Import…"), AutoSize = true, Left = buttonExport.Left - 105, Top = buttonExport.Top, Anchor = AnchorStyles.Bottom | AnchorStyles.Right };
            import.Click += (sender, args) => ImportBookmarks(); Controls.Add(import);
            var importMenu = new ToolStripMenuItem(import.Text); importMenu.Click += (sender, args) => ImportBookmarks(); contextMenuStripBookmarks.Items.Add(importMenu);

            _filter = new TextBox { AccessibleName = ClassicEditor55Settings.L("Фильтр по заметке и тексту", "Filter note and cue text") };
            var filterRow = ClassicFilterBox55.Wrap(_filter);
            filterRow.Dock = DockStyle.None; filterRow.Left = listViewBookmarks.Left; filterRow.Top = listViewBookmarks.Top; filterRow.Width = listViewBookmarks.Width; filterRow.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
            Controls.Add(filterRow); listViewBookmarks.Top += filterRow.Height + 6; listViewBookmarks.Height -= filterRow.Height + 6;
            listViewBookmarks.Columns.Add(LanguageSettings.Current.General.Text, 220);
            listViewBookmarks.ShowItemToolTips = true;
            _filter.TextChanged += (sender, args) => RefreshBookmarks();
            RefreshBookmarks();

            UpdateCount();
        }

        private void RefreshBookmarks()
        {
            var selected = listViewBookmarks.SelectedItems.Count == 0 ? null : listViewBookmarks.SelectedItems[0].Tag;
            var query = _filter.Text.Trim();
            var colors = ClassicEditor55Settings.Load().BookmarkColors;
            listViewBookmarks.BeginUpdate(); listViewBookmarks.Items.Clear();
            foreach (var p in _subtitle.Paragraphs.Where(p => p.Bookmark != null && (query.Length == 0 || p.Bookmark.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 || (p.Text ?? "").IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0)))
            {
                var item = new ListViewItem("#" + p.Number) { Tag = p, ToolTipText = p.Bookmark + Environment.NewLine + p.Text, BackColor = System.Drawing.Color.FromArgb(colors[p.BookmarkColor]), ForeColor = System.Drawing.Color.Black };
                item.SubItems.Add(p.StartTime.ToShortDisplayString()); item.SubItems.Add(p.Bookmark.Replace(Environment.NewLine, "  ")); item.SubItems.Add(UiUtil.GetListViewTextFromString(p.Text)); listViewBookmarks.Items.Add(item);
                if (ReferenceEquals(selected, p)) item.Selected = true;
            }
            listViewBookmarks.EndUpdate(); UpdateCount();
        }

        private void UpdateCount()
        {
            labelCount.Text = $"{LanguageSettings.Current.FindDialog.Count}: {listViewBookmarks.Items.Count}";
        }

        public int BookmarkIndex { get; private set; }

        private void listViewBookmarks_DoubleClick(object sender, System.Windows.Forms.MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || listViewBookmarks.GetItemAt(e.X, e.Y) == null) return;
            if (listViewBookmarks.SelectedItems.Count > 0)
            {
                var p = (Paragraph)listViewBookmarks.SelectedItems[0].Tag;
                BookmarkIndex = _subtitle.Paragraphs.IndexOf(p);
                DialogResult = DialogResult.OK;
            }
        }

        private void buttonOK_Click(object sender, EventArgs e)
        {
            if (listViewBookmarks.SelectedItems.Count > 0)
            {
                var p = (Paragraph)listViewBookmarks.SelectedItems[0].Tag;
                BookmarkIndex = _subtitle.Paragraphs.IndexOf(p);
                DialogResult = DialogResult.OK;
            }
        }

        private void BookmarksGoTo_KeyDown(object sender, KeyEventArgs e)
        {
            if (listViewBookmarks.Focused && e.KeyCode == Keys.Enter)
            {
                buttonOK_Click(sender, e);
            }
            else if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
            }
            else if (e.KeyData == UiUtil.HelpKeys)
            {
                UiUtil.ShowHelp("#bookmarks");
                e.SuppressKeyPress = true;
            }
        }

        private void BookmarksGoTo_ResizeEnd(object sender, EventArgs e)
        {
            listViewBookmarks.AutoSizeLastColumn();
        }

        private void BookmarksGoTo_Shown(object sender, EventArgs e)
        {
            BookmarksGoTo_ResizeEnd(sender, e);
            listViewBookmarks.Focus();
        }

        private void buttonExport_Click(object sender, EventArgs e)
        {
            ExportBookmarks();
        }

        private void ExportBookmarks()
        {
            using (var save = new SaveFileDialog { Filter = "Subtitle Edit bookmarks|*.txt|CSV (legacy)|*.csv", FileName = "bookmarks.txt" })
            {
                if (save.ShowDialog(this) != DialogResult.OK) return;
                var text = save.FilterIndex == 2 ? string.Join(Environment.NewLine, _subtitle.Paragraphs.Where(p => p.Bookmark != null).Select(MakeParagraphCsvLine)) : ClassicBookmarksFile.ToText(_subtitle.Paragraphs);
                try { File.WriteAllText(save.FileName, text, Encoding.UTF8); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { MessageBox.Show(this, ex.Message, Text); }
            }
        }
        private void ImportBookmarks()
        {
            using (var open = new OpenFileDialog { Filter = "Subtitle Edit bookmarks|*.txt;*.tsv|All files|*.*" })
            {
                if (open.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    if (new FileInfo(open.FileName).Length > 16 * 1024 * 1024) throw new InvalidDataException("Bookmark file exceeds 16 MiB.");
                    var staged = new Subtitle(_subtitle); var count = ClassicBookmarksFile.Apply(File.ReadAllText(open.FileName), staged.Paragraphs);
                    if (count == 0) { MessageBox.Show(this, Nikse.SubtitleEdit.Logic.AssistedEditing.ClassicAssistedText.L("Подходящие закладки не найдены.", "No matching bookmarks found."), Text); return; }
                    _beforeChange?.Invoke();
                    for (int i = 0; i < staged.Paragraphs.Count; i++) { _subtitle.Paragraphs[i].Bookmark = staged.Paragraphs[i].Bookmark; _subtitle.Paragraphs[i].BookmarkColor = staged.Paragraphs[i].BookmarkColor; }
                    RefreshBookmarks();
                    UpdateCount();
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { MessageBox.Show(this, ex.Message, Text); }
            }
        }

        public static void ExportBookmarksAsCsv(Subtitle subtitle, Form form)
        {
            using (var saveDialog = new SaveFileDialog { FileName = string.Empty, Filter = "CSV|*.csv" })
            {
                if (saveDialog.ShowDialog(form) != DialogResult.OK)
                {
                    return;
                }

                var sb = new StringBuilder();
                foreach (var p in subtitle.Paragraphs.Where(p => p.Bookmark != null))
                {
                    sb.AppendLine(MakeParagraphCsvLine(p));
                }

                File.WriteAllText(saveDialog.FileName, sb.ToString(), Encoding.UTF8);
            }
        }

        private static string MakeParagraphCsvLine(Paragraph paragraph)
        {
            const string separator = ",";
            var sb = new StringBuilder();
            sb.Append(paragraph.Number + separator);
            sb.Append(ToCsvText(paragraph.StartTime.ToDisplayString()) + separator);
            sb.Append(ToCsvText(paragraph.EndTime.ToDisplayString()) + separator);
            sb.Append(ToCsvText(paragraph.Duration.ToShortDisplayString()) + separator);
            sb.Append(ToCsvText(paragraph.Text) + separator);
            sb.Append(ToCsvText(paragraph.Bookmark) + separator);
            return sb.ToString();
        }

        private static string ToCsvText(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return string.Empty;
            }

            var sb = new StringBuilder();
            sb.Append("\"");
            foreach (var nextChar in input)
            {
                sb.Append(nextChar);
                if (nextChar == '"')
                {
                    sb.Append("\"");
                }
            }
            sb.Append("\"");
            return sb.ToString();
        }

        private void exportToolStripMenuItem_Click(object sender, EventArgs e)
        {
            ExportBookmarks();
        }

        private void toolStripMenuItemRename_Click(object sender, EventArgs e)
        {
            if (listViewBookmarks.SelectedItems.Count != 1)
            {
                return;
            }

            if (listViewBookmarks.SelectedItems[0].Tag is Paragraph p)
            {
                using (var form = new BookmarkAdd(p))
                {
                    if (form.ShowDialog() == DialogResult.OK)
                    {
                        _beforeChange?.Invoke(); p.Bookmark = form.Comment; p.BookmarkColor = form.BookmarkColor;
                        RefreshBookmarks();
                    }
                }
            }
        }

        private void deleteToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (listViewBookmarks.SelectedItems.Count != 1)
            {
                return;
            }

            if (Configuration.Settings.General.PromptDeleteLines && MessageBox.Show(this,
                    ClassicEditor55Settings.L("Удалить выбранную закладку?", "Delete the selected bookmark?"),
                    ClassicEditor55Settings.L("Удалить", "Delete"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            var idx = listViewBookmarks.SelectedItems[0].Index;
            if (listViewBookmarks.Items[idx].Tag is Paragraph p)
            {
                _beforeChange?.Invoke(); p.Bookmark = null;
                listViewBookmarks.Items.RemoveAt(idx);

                if (idx > 0)
                {
                    idx--;
                }

                if (listViewBookmarks.Items.Count > 0)
                {
                    listViewBookmarks.Items[idx].Selected = true;
                    listViewBookmarks.Items[idx].Focused = true;
                }
            }

            UpdateCount();
        }

        private void deleteAllToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (!_subtitle.Paragraphs.Any(p => p.Bookmark != null)) return;
            if (MessageBox.Show(this,
                    ClassicEditor55Settings.L("Удалить все закладки, включая скрытые фильтром?", "Clear all bookmarks, including those hidden by the filter?"),
                    ClassicEditor55Settings.L("Очистить", "Clear"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            _beforeChange?.Invoke();
            foreach (var p in _subtitle.Paragraphs.Where(p => p.Bookmark != null))
            {
                p.Bookmark = null;
            }

            listViewBookmarks.Items.Clear();

            UpdateCount();
        }
    }
}
