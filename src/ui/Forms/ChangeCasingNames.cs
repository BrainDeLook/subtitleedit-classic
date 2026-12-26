using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Dictionaries;
using Nikse.SubtitleEdit.Logic;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class ChangeCasingNames : Form
    {
        private readonly HashSet<string> _usedNames = new HashSet<string>();
        private readonly HashSet<Paragraph> _uncheckedFixes = new HashSet<Paragraph>();
        private bool _refreshingPreview;
        private Subtitle _subtitle;
        private const string ExpectedStartChars = "([ --'>\r\n¿¡\"”“„";
        private const string ExpectedEndChars = " ,.!?:;')]<-\"\r\n";
        private NameList _nameList;
        private FixNamesLogic _matcher;
        private string _previewExtraNames;
        private List<string> _nameListInclMulti;
        private string _language;

        public ChangeCasingNames()
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            UiUtil.FixFonts(this);
            labelXLinesSelected.Text = string.Empty;
            Text = LanguageSettings.Current.ChangeCasingNames.Title;
            groupBoxNames.Text = string.Empty;
            listViewNames.Columns[0].Text = LanguageSettings.Current.ChangeCasingNames.Enabled;
            listViewNames.Columns[1].Text = LanguageSettings.Current.ChangeCasingNames.Name;
            groupBoxLinesFound.Text = string.Empty;
            listViewFixes.Columns[0].Text = LanguageSettings.Current.General.Apply;
            listViewFixes.Columns[1].Text = LanguageSettings.Current.General.LineNumber;
            listViewFixes.Columns[2].Text = LanguageSettings.Current.General.Before;
            listViewFixes.Columns[3].Text = LanguageSettings.Current.General.After;

            buttonSelectAll.Text = LanguageSettings.Current.FixCommonErrors.SelectAll;
            buttonInverseSelection.Text = LanguageSettings.Current.FixCommonErrors.InverseSelection;
            toolStripMenuItem1SelectAll.Text = LanguageSettings.Current.FixCommonErrors.SelectAll;
            toolStripMenuItem2InverseSelection.Text = LanguageSettings.Current.FixCommonErrors.InverseSelection;
            labelExtraNames.Text = Configuration.Settings.General.Language?.StartsWith("ru", StringComparison.OrdinalIgnoreCase) == true
                ? "Дополнительные имена через запятую (сохраняются по ОК)"
                : LanguageSettings.Current.ChangeCasingNames.ExtraNames;
            buttonAddCustomNames.Text = LanguageSettings.Current.DvdSubRip.Add.TrimEnd('.');
            toolStripMenuItemInverseSelection.Text = LanguageSettings.Current.Main.Menu.Edit.InverseSelection;
            toolStripMenuItemSelectAll.Text = LanguageSettings.Current.Main.Menu.ContextMenu.SelectAll;
            buttonOK.Text = LanguageSettings.Current.General.Ok;
            buttonCancel.Text = LanguageSettings.Current.General.Cancel;
            listViewFixes.Resize += delegate
            {
                var width = (listViewFixes.Width - (listViewFixes.Columns[0].Width + listViewFixes.Columns[1].Width)) / 2;
                listViewFixes.Columns[2].Width = width;
                listViewFixes.Columns[3].Width = width;
            };
            listViewFixes.ItemChecked += (_, e) =>
            {
                if (_refreshingPreview || !(e.Item.Tag is Paragraph cue)) return;
                if (e.Item.Checked) _uncheckedFixes.Remove(cue);
                else _uncheckedFixes.Add(cue);
            };
            UiUtil.FixLargeFonts(this, buttonOK);
        }

        public int LinesChanged { get; private set; }

        private void ChangeCasingNames_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
            }
        }

        private void AddToListViewNames(string name)
        {
            var item = new ListViewItem(string.Empty) { Checked = true };
            item.SubItems.Add(name);
            listViewNames.Items.Add(item);
        }

        public void Initialize(Subtitle subtitle)
        {
            _subtitle = subtitle;
            textBoxExtraNames.Text = Configuration.Settings.General.ExtraCasingNames;

            _language = LanguageAutoDetect.AutoDetectGoogleLanguage(_subtitle);
            if (string.IsNullOrEmpty(_language))
            {
                _language = "en_US";
            }

            _nameList = new NameList(Configuration.DictionariesDirectory, _language, Configuration.Settings.WordLists.UseOnlineNames, Configuration.Settings.WordLists.NamesUrl);
            _nameListInclMulti = _nameList.GetAllNames(); // Will contains both one word names and multi names

            FindAllNames();
            if (_language.StartsWith("en", StringComparison.OrdinalIgnoreCase))
            {
                foreach (ListViewItem item in listViewNames.Items)
                {
                    var name = item.SubItems[1].Text;
                    if (name == "US")
                    {
                        item.Checked = false;
                    }
                }
            }

            if (listViewNames.Items.Count > 0)
            {
                listViewNames.Items[0].Selected = true;
                listViewNames.Items[0].Focused = true;
            }
            GeneratePreview();
        }

        private void GeneratePreview()
        {
            Cursor = Cursors.WaitCursor;
            listViewFixes.BeginUpdate();
            _refreshingPreview = true;
            listViewFixes.Items.Clear();
            var activeNames = new HashSet<string>(listViewNames.Items.Cast<ListViewItem>()
                .Where(item => item.Checked)
                .Select(item => item.SubItems[1].Text));
            foreach (var p in _subtitle.Paragraphs)
            {
                var textNoTags = HtmlUtil.RemoveHtmlTags(p.Text, true);
                if (textNoTags == textNoTags.ToUpperInvariant())
                {
                    continue;
                }

                var text = _matcher.Apply(p.Text, activeNames);
                if (text != p.Text)
                {
                    AddToPreviewListView(p, text);
                }
            }
            _refreshingPreview = false;
            listViewFixes.EndUpdate();
            ListViewNamesSelectedIndexChanged(null, EventArgs.Empty);
            groupBoxLinesFound.Text = string.Format(LanguageSettings.Current.ChangeCasingNames.LinesFoundX, listViewFixes.Items.Count);
            Cursor = Cursors.Default;
        }

        private void AddToPreviewListView(Paragraph p, string newText)
        {
            var item = new ListViewItem(string.Empty) { Tag = p, Checked = !_uncheckedFixes.Contains(p) };
            item.SubItems.Add(p.Number.ToString(CultureInfo.InvariantCulture));
            item.SubItems.Add(UiUtil.GetListViewTextFromString(p.Text));
            item.SubItems.Add(UiUtil.GetListViewTextFromString(newText));
            listViewFixes.Items.Add(item);
        }

        private void FindAllNames()
        {
            _previewExtraNames = textBoxExtraNames.Text.Trim();
            _matcher = new FixNamesLogic(_nameListInclMulti, _previewExtraNames);
            var disabled = listViewNames.Items.Cast<ListViewItem>().Where(item => !item.Checked)
                .Select(item => item.SubItems[1].Text).ToHashSet();
            _usedNames.Clear();
            listViewNames.Items.Clear();
            listViewNames.BeginUpdate();
            foreach (var hit in _matcher.FindNames(_subtitle, _language))
            {
                if (!_usedNames.Add(hit.Name)) continue;
                AddToListViewNames(hit.Name);
                listViewNames.Items[listViewNames.Items.Count - 1].Checked = hit.IsChecked && !disabled.Contains(hit.Name);
            }
            listViewNames.EndUpdate();
            groupBoxNames.Text = string.Format(LanguageSettings.Current.ChangeCasingNames.NamesFoundInSubtitleX, listViewNames.Items.Count);
        }

        private static bool HasNameBoundaries(string text, int start, int length)
        {
            var end = start + length;
            return (start == 0 || ExpectedStartChars.IndexOf(text[start - 1]) >= 0) &&
                (end == text.Length || ExpectedEndChars.IndexOf(text[end]) >= 0);
        }

        private void ListViewNamesSelectedIndexChanged(object sender, EventArgs e)
        {
            labelXLinesSelected.Text = string.Empty;
            if (listViewNames.SelectedItems.Count != 1)
            {
                return;
            }

            string name = listViewNames.SelectedItems[0].SubItems[1].Text;
            listViewFixes.BeginUpdate();

            foreach (ListViewItem item in listViewFixes.Items)
            {
                item.Selected = false;

                string text = UiUtil.GetStringFromListViewText(item.SubItems[2].Text);

                if (name.Length <= 1 || name == name.ToLowerInvariant()) continue;
                for (var start = text.IndexOf(name, StringComparison.OrdinalIgnoreCase); start >= 0;
                     start = text.IndexOf(name, start + 1, StringComparison.OrdinalIgnoreCase))
                {
                    if (HasNameBoundaries(text, start, name.Length))
                    {
                        item.Selected = true;
                        break;
                    }
                }
            }

            listViewFixes.EndUpdate();

            if (listViewFixes.SelectedItems.Count > 0)
            {
                var first = listViewFixes.SelectedItems[0];
                first.Focused = true;
                listViewFixes.EnsureVisible(first.Index);
            }
        }

        private void ListViewNamesItemChecked(object sender, ItemCheckedEventArgs e)
        {
            GeneratePreview();
        }

        private void ChangeCasingNames_ResizeEnd(object sender, EventArgs e)
        {
            listViewFixes.AutoSizeLastColumn();
            listViewNames.AutoSizeLastColumn();
        }

        private void ChangeCasingNames_Shown(object sender, EventArgs e)
        {
            ChangeCasingNames_ResizeEnd(sender, e);
            listViewNames.ItemChecked += ListViewNamesItemChecked;
        }

        internal void FixCasing()
        {
            foreach (ListViewItem item in listViewFixes.Items)
            {
                if (item.Checked)
                {
                    LinesChanged++;
                    if (item.Tag is Paragraph p)
                    {
                        p.Text = UiUtil.GetStringFromListViewText(item.SubItems[3].Text);
                    }
                }
            }
        }

        private void ButtonOkClick(object sender, EventArgs e)
        {
            if (_previewExtraNames != textBoxExtraNames.Text.Trim())
            {
                FindAllNames();
                GeneratePreview();
            }

            Configuration.Settings.General.ExtraCasingNames = _previewExtraNames;
            DialogResult = DialogResult.OK;
        }

        private void listViewFixes_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (listViewFixes.SelectedItems.Count > 1)
            {
                labelXLinesSelected.Text = string.Format(LanguageSettings.Current.Main.XLinesSelected, listViewFixes.SelectedItems.Count);
            }
            else
            {
                labelXLinesSelected.Text = string.Empty;
            }
        }

        private void buttonSelectAll_Click(object sender, EventArgs e)
        {
            DoSelection(true);
        }

        private void buttonInverseSelection_Click(object sender, EventArgs e)
        {
            DoSelection(false);
        }

        private void DoSelection(bool selectAll)
        {
            listViewNames.ItemChecked -= ListViewNamesItemChecked;
            listViewNames.BeginUpdate();
            foreach (ListViewItem item in listViewNames.Items)
            {
                if (selectAll)
                {
                    item.Checked = true;
                }
                else
                {
                    item.Checked = !item.Checked;
                }
            }
            listViewNames.EndUpdate();
            listViewNames.ItemChecked += ListViewNamesItemChecked;
            GeneratePreview();
        }

        private void buttonAddCustomNames_Click(object sender, EventArgs e)
        {
            FindAllNames();
            GeneratePreview();
        }

        private void toolStripMenuItemSelectAll_Click(object sender, EventArgs e)
        {
            listViewFixes.CheckAll();
        }

        private void toolStripMenuItemInverseSelection_Click(object sender, EventArgs e)
        {
            listViewFixes.InvertCheck();
        }

        private void toolStripMenuItem1SelectAll_Click(object sender, EventArgs e)
        {
            DoSelection(true);
        }

        private void toolStripMenuItem2InverseSelection_Click(object sender, EventArgs e)
        {
            DoSelection(false);
        }
    }
}
