using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Xml;
using Nikse.SubtitleEdit.Controls.Adapters;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Dictionaries;
using Nikse.SubtitleEdit.Logic;
using MessageBox = Nikse.SubtitleEdit.Forms.SeMsgBox.MessageBox;

namespace Nikse.SubtitleEdit.Forms.Options
{
    public sealed partial class DoNotBreakAfterListEdit : PositionAndSizeForm
    {
        public class DoNotBreakDictionary
        {
            public string Text { get; set; }
            public string FileName { get; set; }

            public DoNotBreakDictionary(string text, string fileName)
            {
                Text = text;
                FileName = fileName;
            }

            public override string ToString()
            {
                return Text;
            }
        }

        private List<DoNotBreakDictionary> _list;
        private List<NoBreakAfterItem> _noBreakAfterList = new List<NoBreakAfterItem>();

        public DoNotBreakAfterListEdit()
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            UiUtil.FixFonts(this);

            Text = LanguageSettings.Current.Settings.UseDoNotBreakAfterList;
            labelLanguage.Text = LanguageSettings.Current.ChooseLanguage.Language;
            buttonNew.Text = LanguageSettings.Current.ExportCustomText.New;
            buttonRemoveNoBreakAfter.Text = LanguageSettings.Current.DvdSubRip.Remove;
            buttonAddNoBreakAfter.Text = LanguageSettings.Current.DvdSubRip.Add;
            radioButtonText.Text = LanguageSettings.Current.General.Text;
            radioButtonRegEx.Text = LanguageSettings.Current.MultipleReplace.RegularExpression;
            buttonOK.Text = LanguageSettings.Current.General.Ok;
            buttonCancel.Text = LanguageSettings.Current.General.Cancel;

            radioButtonRegEx.Left = radioButtonText.Left + radioButtonText.Width + 10;
            InitLanguages(string.Empty);
        }

        private void InitLanguages(string selectTwoLetterCode)
        {
            var selectedText = string.Empty;
            var files = Directory.GetFiles(Configuration.DictionariesDirectory, "*" + NoBreakAfterListFile.FileNameSuffix)
                .Concat(Directory.GetFiles(Configuration.DictionariesDirectory, "*" + NoBreakAfterListFile.UserFileNameSuffix)
                    .Select(file => file.Substring(0, file.Length - NoBreakAfterListFile.UserFileNameSuffix.Length) + NoBreakAfterListFile.FileNameSuffix))
                .Distinct(StringComparer.OrdinalIgnoreCase);
            var cultures = CultureInfo.GetCultures(CultureTypes.NeutralCultures);
            _list = new List<DoNotBreakDictionary>();
            foreach (var fileName in files)
            {
                try
                {
                    var s = Path.GetFileName(fileName);
                    var languageId = s.Substring(0, s.Length - NoBreakAfterListFile.FileNameSuffix.Length);
                    var ci = cultures.FirstOrDefault(p => p.TwoLetterISOLanguageName == languageId) ??
                        CultureInfo.GetCultureInfo(languageId.Replace('_', '-'));

                    _list.Add(new DoNotBreakDictionary(ci.EnglishName + " (" + ci.NativeName.CapitalizeFirstLetter() + ")", fileName));

                    if (!string.IsNullOrEmpty(selectTwoLetterCode))
                    {
                        if (string.Equals(languageId, selectTwoLetterCode, StringComparison.OrdinalIgnoreCase))
                        {
                            selectedText = _list[_list.Count - 1].Text;
                        }
                    }
                    else if ((Configuration.Settings.WordLists.LastLanguage ?? "en-US").StartsWith(languageId.Replace('_', '-'), StringComparison.OrdinalIgnoreCase) &&
                        (languageId.Length > 2 || string.IsNullOrEmpty(selectedText)))
                    {
                        selectedText = _list[_list.Count - 1].Text;
                    }
                }
                catch
                {
                    // ignored
                }
            }

            _list = _list.OrderBy(p => p.Text).ToList();

            comboBoxDictionaries.Items.Clear();
            comboBoxDictionaries.Items.AddItems(_list.Select(p=>p.Text));
            comboBoxDictionaries.Text = selectedText;
            if (comboBoxDictionaries.Items.Count > 0 && comboBoxDictionaries.SelectedIndex < 0)
            {
                comboBoxDictionaries.Text = _list.FirstOrDefault(p => p.Text.Contains("English"))?.Text;
                if (comboBoxDictionaries.Items.Count > 0 && comboBoxDictionaries.SelectedIndex < 0)
                {
                    comboBoxDictionaries.SelectedIndex = 0;
                }
            }
        }

        private void DoNotBreakAfterListEdit_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
            }
        }

        private void comboBoxDictionaries_SelectedIndexChanged(object sender, EventArgs e)
        {
            int idx = comboBoxDictionaries.SelectedIndex;
            if (idx >= 0)
            {
                _noBreakAfterList = new List<NoBreakAfterItem>();
                foreach (var entry in Nikse.SubtitleEdit.Core.Dictionaries.NoBreakAfterListFile.LoadMerged(_list[idx].FileName))
                    _noBreakAfterList.Add(entry.IsRegex ? new NoBreakAfterItem(new Regex(entry.Text, RegexOptions.Compiled), entry.Text) : new NoBreakAfterItem(entry.Text));
                _noBreakAfterList.Sort();
                ShowBreakAfterList(_noBreakAfterList);
            }
        }

        private void ShowBreakAfterList(List<NoBreakAfterItem> noBreakAfterList)
        {
            listBoxNoBreakAfter.Items.Clear();
            foreach (var item in noBreakAfterList)
            {
                if (item.Text != null)
                {
                    listBoxNoBreakAfter.Items.Add(item);
                }
            }
        }

        private void buttonRemoveNameEtc_Click(object sender, EventArgs e)
        {
            int first = 0;
            var list = new List<int>();
            foreach (int i in listBoxNoBreakAfter.SelectedIndices)
            {
                list.Add(i);
            }

            if (list.Count > 0)
            {
                first = list[0];
            }

            list.Sort();
            for (int i = list.Count - 1; i >= 0; i--)
            {
                _noBreakAfterList.RemoveAt(list[i]);
            }
            ShowBreakAfterList(_noBreakAfterList);
            if (first >= _noBreakAfterList.Count)
            {
                first = _noBreakAfterList.Count - 1;
            }

            if (first >= 0)
            {
                listBoxNoBreakAfter.SelectedIndex = first;
            }
            comboBoxDictionaries.Enabled = false;
        }

        private void buttonOK_Click(object sender, EventArgs e)
        {
            Utilities.ResetNoBreakAfterList();
            int idx = comboBoxDictionaries.SelectedIndex;
            if (idx >= 0)
            {
                Nikse.SubtitleEdit.Core.Dictionaries.NoBreakAfterListFile.SaveUserChanges(_list[idx].FileName, _noBreakAfterList.Select(item => new Nikse.SubtitleEdit.Core.Dictionaries.NoBreakAfterListFile.Entry(item.Text, item.Regex != null)));

            }
            DialogResult = DialogResult.OK;
        }

        private void buttonAddNames_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(textBoxNoBreakAfter.Text))
            {
                return;
            }

            NoBreakAfterItem item;
            if (radioButtonText.Checked)
            {
                item = new NoBreakAfterItem(textBoxNoBreakAfter.Text);
            }
            else
            {
                if (!RegexUtils.IsValidRegex(textBoxNoBreakAfter.Text))
                {
                    MessageBox.Show(LanguageSettings.Current.General.RegularExpressionIsNotValid);
                    return;
                }
                item = new NoBreakAfterItem(new Regex(textBoxNoBreakAfter.Text), textBoxNoBreakAfter.Text);
            }

            foreach (NoBreakAfterItem nbai in _noBreakAfterList)
            {
                if ((nbai.Regex == null && item.Regex == null || nbai.Regex != null && item.Regex != null) && nbai.Text == item.Text)
                {
                    MessageBox.Show("Text already defined");
                    textBoxNoBreakAfter.Focus();
                    textBoxNoBreakAfter.SelectAll();
                    return;
                }
            }
            _noBreakAfterList.Add(item);
            comboBoxDictionaries.Enabled = false;
            ShowBreakAfterList(_noBreakAfterList);
            for (int i = 0; i < listBoxNoBreakAfter.Items.Count; i++)
            {
                if (listBoxNoBreakAfter.Items[i].ToString() == item.Text)
                {
                    listBoxNoBreakAfter.SelectedIndex = i;
                    return;
                }
            }
            textBoxNoBreakAfter.Text = string.Empty;
        }

        private void RadioButtonCheckedChanged(object sender, EventArgs e)
        {
            textBoxNoBreakAfter.ContextMenuStrip = null;
            if (sender == radioButtonRegEx && radioButtonRegEx.Checked)
            {
                textBoxNoBreakAfter.ContextMenuStrip = FindReplaceDialogHelper.GetRegExContextMenu(new NativeTextBoxAdapter(textBoxNoBreakAfter));
            }
        }

        private void listBoxNames_SelectedIndexChanged(object sender, EventArgs e)
        {
            int idx = listBoxNoBreakAfter.SelectedIndex;
            if (idx >= 0 && idx < _noBreakAfterList.Count)
            {
                NoBreakAfterItem item = _noBreakAfterList[idx];
                textBoxNoBreakAfter.Text = item.Text;
                bool isRegEx = item.Regex != null;
                radioButtonRegEx.Checked = isRegEx;
                radioButtonText.Checked = !isRegEx;
            }
        }

        private void textBoxNoBreakAfter_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                buttonAddNames_Click(sender, e);
            }
        }

        private void buttonNew_Click(object sender, EventArgs e)
        {
            using (var form = new DoNotBreakAfterListNew())
            {
                var dr = form.ShowDialog();
                if (dr != DialogResult.OK)
                {
                    return;
                }

                var culture = form.ChosenLanguage;
                var code = culture.IsNeutralCulture ? culture.TwoLetterISOLanguageName : culture.Name.Replace('-', '_');
                var fileName = Path.Combine(Configuration.DictionariesDirectory, code + NoBreakAfterListFile.FileNameSuffix);
                if (!File.Exists(fileName))
                {
                    var parentFile = Path.Combine(Configuration.DictionariesDirectory, culture.TwoLetterISOLanguageName + NoBreakAfterListFile.FileNameSuffix);
                    var entries = culture.IsNeutralCulture ? new List<NoBreakAfterListFile.Entry>() : NoBreakAfterListFile.LoadMerged(parentFile);
                    if (entries.Count == 0)
                    {
                        entries.AddRange(new[] { "Dr", "Dr.", "Mr.", "Mrs.", "Ms." }.Select(item => new NoBreakAfterListFile.Entry(item, false)));
                    }

                    NoBreakAfterListFile.SaveItems(fileName, entries);
                    Utilities.ResetNoBreakAfterList();
                }

                InitLanguages(code);
            }
        }
    }
}
