using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using System;
using System.IO;
using System.Text;
using System.Windows.Forms;
using MessageBox = Nikse.SubtitleEdit.Forms.SeMsgBox.MessageBox;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class ChooseEncoding : Form
    {
        private Encoding _encoding;
        private byte[] _fileBuffer;

        public ChooseEncoding()
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            listView1.KeyDown += (s, e) =>
            {
                if (e.KeyData != Keys.Enter || listView1.SelectedIndices.Count == 0) return;
                e.SuppressKeyPress = true;
                buttonOK.PerformClick();
            };
            listView1.MouseDoubleClick += (s, e) => { if (e.Button == MouseButtons.Left && listView1.GetItemAt(e.X, e.Y) != null) buttonOK.PerformClick(); };
            UiUtil.FixFonts(this);

            LanguageStructure.ChooseEncoding language = LanguageSettings.Current.ChooseEncoding;
            Text = language.Title;
            labelShortcutsSearch.Text = LanguageSettings.Current.General.Search;
            buttonSearchClear.Text = LanguageSettings.Current.DvdSubRip.Clear;
            textBoxSearch.Left = labelShortcutsSearch.Left + labelShortcutsSearch.Width + 5;
            buttonSearchClear.Left = textBoxSearch.Left + textBoxSearch.Width + 5;
            LabelPreview.Text = LanguageSettings.Current.General.Preview;
            listView1.Columns[0].Text = language.CodePage;
            listView1.Columns[1].Text = LanguageSettings.Current.General.Name;
            listView1.Columns[2].Text = language.DisplayName;
            buttonOK.Text = LanguageSettings.Current.General.Ok;
            buttonCancel.Text = LanguageSettings.Current.General.Cancel;
            UiUtil.FixLargeFonts(this, buttonOK);
        }

        public void Initialize(string fileName)
        {
            try
            {
                using (var fs = new FileStream(fileName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    int readCount = (int)Math.Min(100000, fs.Length);
                    _fileBuffer = new byte[readCount];
                    fs.Read(_fileBuffer, 0, readCount);
                }
            }
            catch
            {
                _fileBuffer = new byte[0];
            }

            Encoding encoding;
            if (_fileBuffer.Length >= 3 && _fileBuffer[0] == 0xef && _fileBuffer[1] == 0xbb && _fileBuffer[2] == 0xbf)
            {
                encoding = Encoding.UTF8;
            }
            else
            {
                encoding = LanguageAutoDetect.DetectAnsiEncoding(_fileBuffer);
            }

            PopulateEncodings(encoding.CodePage);
            listView1.ListViewItemSorter = new ListViewSorter { ColumnNumber = 0, IsNumber = true };
        }

        private void ChooseEncoding_Load(object sender, EventArgs e)
        {
            if (listView1.SelectedItems.Count >= 1)
            {
                listView1.EnsureVisible(listView1.SelectedItems[0].Index);
            }
        }

        private void FormChooseEncoding_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
            }
        }

        private void ChooseEncoding_ResizeEnd(object sender, EventArgs e)
        {
            listView1.AutoSizeLastColumn();
        }

        private void ChooseEncoding_Shown(object sender, EventArgs e)
        {
            ChooseEncoding_ResizeEnd(sender, e);
        }

        internal Encoding GetEncoding()
        {
            return _encoding;
        }

        private void ButtonOkClick(object sender, EventArgs e)
        {
            if (listView1.SelectedItems.Count == 0)
            {
                MessageBox.Show(LanguageSettings.Current.ChooseEncoding.PleaseSelectAnEncoding);
            }
            else
            {
                _encoding = (Encoding)listView1.SelectedItems[0].Tag;
                DialogResult = DialogResult.OK;
            }
        }

        private void listView1_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (listView1.SelectedItems.Count > 0)
            {
                Encoding encoding = (Encoding)listView1.SelectedItems[0].Tag;
                textBoxPreview.Text = encoding.GetString(_fileBuffer).Replace("\0", " ");
                LabelPreview.Text = LanguageSettings.Current.General.Preview + " - " + listView1.SelectedItems[0].SubItems[2].Text;
            }
            else
            {
                textBoxPreview.Text = string.Empty;
                LabelPreview.Text = string.Empty;
            }
        }

        private System.Windows.Forms.Timer _pendingSort;
        private void listView1_ColumnClick(object sender, ColumnClickEventArgs e)
        {
            if (_pendingSort == null)
            {
                _pendingSort = new System.Windows.Forms.Timer(components ??= new System.ComponentModel.Container()) { Interval = SystemInformation.DoubleClickTime };
                _pendingSort.Tick += (s, args) => { _pendingSort.Stop(); SortEncodingColumn((int)_pendingSort.Tag); };
            }
            var cancel = _pendingSort.Enabled && (int)_pendingSort.Tag == e.Column;
            _pendingSort.Stop();
            if (cancel) return;
            _pendingSort.Tag = e.Column;
            _pendingSort.Start();
        }

        private void SortEncodingColumn(int column)
        {
            ListViewSorter sorter = (ListViewSorter)listView1.ListViewItemSorter;

            if (column == sorter.ColumnNumber)
            {
                sorter.Descending = !sorter.Descending; // inverse sort direction
            }
            else
            {
                sorter.ColumnNumber = column;
                sorter.Descending = false;
                sorter.IsNumber = column == 0; // only index 1 is numeric
            }
            listView1.Sort();
        }

        private void PopulateEncodings(int? selected)
        {
            listView1.BeginUpdate();
            listView1.Items.Clear();
            var query = textBoxSearch.Text.Trim();
            var hasBom = _fileBuffer?.Length >= 3 && _fileBuffer[0] == 239 && _fileBuffer[1] == 187 && _fileBuffer[2] == 191;
            foreach (var enc in Configuration.AvailableEncodings)
            {
                if (enc.CodePage == Encoding.UTF8.CodePage)
                {
                    Add(new UTF8Encoding(true), TextEncoding.Utf8WithBom, ClassicLocalization.Text("UTF-8 с BOM", TextEncoding.Utf8WithBom), hasBom);
                    Add(new UTF8Encoding(false), TextEncoding.Utf8WithoutBom, ClassicLocalization.Text("UTF-8 без BOM", TextEncoding.Utf8WithoutBom), !hasBom);
                }
                else
                {
                    Add(enc, enc.EncodingName, enc.EncodingName, true);
                }
            }

            void Add(Encoding enc, string name, string label, bool preferred)
            {
                if (query.Length > 0 && !enc.CodePage.ToString().Contains(query, StringComparison.OrdinalIgnoreCase) &&
                    !enc.WebName.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                    !enc.EncodingName.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                    !name.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                    !label.Contains(query, StringComparison.OrdinalIgnoreCase)) return;

                var item = new ListViewItem(new[] { enc.CodePage.ToString(), enc.WebName, label }) { Tag = enc };
                listView1.Items.Add(item);
                item.Selected = preferred && selected == enc.CodePage;
            }

            listView1.EndUpdate();
        }

        private void textBoxSearch_TextChanged(object sender, EventArgs e)
        {
            PopulateEncodings(null);
            buttonSearchClear.Enabled = textBoxSearch.Text.Length > 0;
            listView1_SelectedIndexChanged(null, null);
        }

        private void buttonSearchClear_Click(object sender, EventArgs e)
        {
            textBoxSearch.Text = string.Empty;
        }
    }
}
