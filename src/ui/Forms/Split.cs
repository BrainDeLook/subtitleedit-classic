using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Logic;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using MessageBox = Nikse.SubtitleEdit.Forms.SeMsgBox.MessageBox;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class Split : Form
    {
        private Subtitle _subtitle;
        public bool ShowBasic { get; private set; }
        private int _totalNumberOfCharacters;
        private bool _loading = true;
        private List<Subtitle> _parts;
        private string _fileName;

        public Split()
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            UiUtil.FixFonts(this);

            var l = LanguageSettings.Current.Split;
            Text = l.Title;
            groupBoxSplitOptions.Text = l.SplitOptions;
            RadioButtonLines.Text = l.Lines;
            radioButtonCharacters.Text = l.Characters;
            labelNumberOfParts.Text = l.NumberOfEqualParts;
            radioButtonTime.Text = LanguageSettings.Current.MeasurementConverter.Time;
            groupBoxSubtitleInfo.Text = l.SubtitleInfo;
            groupBoxOutput.Text = l.Output;
            labelFileName.Text = l.FileName;
            labelChooseOutputFolder.Text = l.OutputFolder;
            labelOutputFormat.Text = LanguageSettings.Current.Main.Controls.SubtitleFormat;
            labelEncoding.Text = LanguageSettings.Current.Main.Controls.FileEncoding;
            groupBoxPreview.Text = LanguageSettings.Current.General.Preview;
            buttonOpenOutputFolder.Text = LanguageSettings.Current.Main.Menu.File.Open;

            listViewParts.Columns[0].Text = l.Lines;
            listViewParts.Columns[1].Text = l.Characters;
            listViewParts.Columns[2].Text = l.FileName;

            buttonSplit.Text = l.DoSplit;
            buttonBasic.Text = l.Basic;
            buttonCancel.Text = LanguageSettings.Current.General.Cancel;

            comboBoxSubtitleFormats.Left = labelOutputFormat.Left + labelOutputFormat.Width + 3;
            comboBoxEncoding.Left = labelEncoding.Left + labelEncoding.Width + 3;

            UiUtil.FixLargeFonts(this, buttonSplit);
        }

        public void Initialize(Subtitle subtitle, string fileName, SubtitleFormat format)
        {
            ShowBasic = false;
            _subtitle = subtitle;
            if (string.IsNullOrEmpty(fileName))
            {
                textBoxFileName.Text = LanguageSettings.Current.SplitSubtitle.Untitled;
            }
            else
            {
                textBoxFileName.Text = fileName;
            }

            _fileName = fileName;
            foreach (Paragraph p in _subtitle.Paragraphs)
            {
                _totalNumberOfCharacters += HtmlUtil.RemoveHtmlTags(p.Text, true).Length;
            }

            labelLines.Text = string.Format(LanguageSettings.Current.Split.NumberOfLinesX, _subtitle.Paragraphs.Count);
            labelCharacters.Text = string.Format(LanguageSettings.Current.Split.NumberOfCharactersX, _totalNumberOfCharacters);

            numericUpDownParts.Maximum = Math.Max(numericUpDownParts.Minimum, _subtitle.Paragraphs.Count);
            numericUpDownParts.Value = Math.Min(numericUpDownParts.Maximum,
                Math.Max(numericUpDownParts.Minimum, Configuration.Settings.Tools.SplitNumberOfParts));

            if (Configuration.Settings.Tools.SplitVia.Trim().Equals("lines", StringComparison.OrdinalIgnoreCase))
            {
                RadioButtonLines.Checked = true;
            }
            else if (Configuration.Settings.Tools.SplitVia.Trim().Equals("time", StringComparison.OrdinalIgnoreCase))
            {
                radioButtonTime.Checked = true;
            }
            else
            {
                radioButtonCharacters.Checked = true;
            }

            UiUtil.InitializeSubtitleFormatComboBox(comboBoxSubtitleFormats, format.FriendlyName);

            UiUtil.InitializeTextEncodingComboBox(comboBoxEncoding);

            if (!string.IsNullOrEmpty(_fileName))
            {
                textBoxOutputFolder.Text = Path.GetDirectoryName(_fileName);
            }
            else if (string.IsNullOrEmpty(Configuration.Settings.Tools.SplitOutputFolder) || !Directory.Exists(Configuration.Settings.Tools.SplitOutputFolder))
            {
                textBoxOutputFolder.Text = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            }
            else
            {
                textBoxOutputFolder.Text = Configuration.Settings.Tools.SplitOutputFolder;
            }
        }

        private void CalculateParts()
        {
            if (_loading)
            {
                return;
            }

            _loading = true;
            _parts = new List<Subtitle>();
            if (string.IsNullOrEmpty(textBoxOutputFolder.Text) || !Directory.Exists(textBoxOutputFolder.Text))
            {
                textBoxOutputFolder.Text = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            }

            var format = Utilities.GetSubtitleFormatByFriendlyName(comboBoxSubtitleFormats.SelectedItem.ToString());
            var fileNameNoExt = Path.GetFileNameWithoutExtension(textBoxFileName.Text);
            if (string.IsNullOrWhiteSpace(fileNameNoExt))
            {
                fileNameNoExt = LanguageSettings.Current.SplitSubtitle.Untitled;
            }

            listViewParts.Items.Clear();
            var numberOfParts = (int)numericUpDownParts.Value;
            buttonSplit.Enabled = numberOfParts <= _subtitle.Paragraphs.Count;
            if (!buttonSplit.Enabled)
            {
                _loading = false;
                return;
            }

            var cueCount = _subtitle.Paragraphs.Count;
            if (RadioButtonLines.Checked)
            {
                var partSize = cueCount / numberOfParts;
                for (var i = 0; i < numberOfParts; i++)
                {
                    var start = i * partSize;
                    var cueLength = i == numberOfParts - 1 ? cueCount - start : partSize;
                    var part = new Subtitle { Header = _subtitle.Header, Footer = _subtitle.Footer };
                    part.Paragraphs.AddRange(_subtitle.Paragraphs.GetRange(start, cueLength).Select(p => new Paragraph(p)));
                    _parts.Add(part);
                }
            }
            else
            {
                var byTime = radioButtonTime.Checked;
                var startMs = _subtitle.Paragraphs[0].StartTime.TotalMilliseconds;
                var endMs = _subtitle.Paragraphs[cueCount - 1].EndTime.TotalMilliseconds;
                var partDuration = (endMs - startMs) / numberOfParts;
                var nextTimeLimit = startMs + partDuration;
                var characterLimit = _totalNumberOfCharacters / numberOfParts;
                var characters = 0;
                var part = new Subtitle { Header = _subtitle.Header, Footer = _subtitle.Footer };
                for (var i = 0; i < cueCount; i++)
                {
                    var cue = _subtitle.Paragraphs[i];
                    var cueCharacters = HtmlUtil.RemoveHtmlTags(cue.Text, true).Length;
                    var cueTime = cue.StartTime.TotalMilliseconds + 10;
                    var pastLimit = byTime ? partDuration > 0 && cueTime > nextTimeLimit : characters + cueCharacters > characterLimit + 4;
                    var reserveCueForEachPart = cueCount - i < numberOfParts - _parts.Count;
                    if (part.Paragraphs.Count > 0 && _parts.Count < numberOfParts - 1 && (pastLimit || reserveCueForEachPart))
                    {
                        _parts.Add(part);
                        part = new Subtitle { Header = _subtitle.Header, Footer = _subtitle.Footer };
                        characters = 0;
                        if (byTime && partDuration > 0)
                        {
                            var nextInterval = Math.Floor((cueTime - startMs) / partDuration) + 1;
                            nextTimeLimit = Math.Max(nextTimeLimit + partDuration, startMs + nextInterval * partDuration);
                        }
                    }

                    part.Paragraphs.Add(new Paragraph(cue));
                    characters += cueCharacters;
                }

                _parts.Add(part);
            }

            for (var i = 0; i < _parts.Count; i++)
            {
                var part = _parts[i];
                var characters = part.Paragraphs.Sum(p => HtmlUtil.RemoveHtmlTags(p.Text, true).Length);
                var item = new ListViewItem($"{part.Paragraphs.Count:#,###,###}");
                item.SubItems.Add($"{characters:#,###,###}");
                item.SubItems.Add(fileNameNoExt + ".Part" + (i + 1) + format.Extension);
                listViewParts.Items.Add(item);
            }

            _loading = false;
        }

        private void buttonBasic_Click(object sender, EventArgs e)
        {
            ShowBasic = true;
            DialogResult = DialogResult.Cancel;
        }

        private void buttonSplit_Click(object sender, EventArgs e)
        {
            var format = Utilities.GetSubtitleFormatByFriendlyName(comboBoxSubtitleFormats.SelectedItem.ToString());
            try
            {
                var files = listViewParts.Items.Cast<ListViewItem>()
                    .Select(item => Path.Combine(textBoxOutputFolder.Text, item.SubItems[2].Text)).ToArray();
                var existing = files.Where(File.Exists).ToArray();
                if (existing.Length > 0 && MessageBox.Show(this,
                        LanguageSettings.Current.SplitSubtitle.OverwriteExistingFiles + Environment.NewLine + Environment.NewLine + string.Join(Environment.NewLine, existing),
                        Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                {
                    return;
                }

                var encoding = GetCurrentEncoding();
                for (var i = 0; i < files.Length; i++)
                {
                    FileUtil.WriteAllText(files[i], _parts[i].ToText(format), encoding);
                }
            }
            catch (Exception exception)
            {
                MessageBox.Show(exception.Message);
                return;
            }

            Configuration.Settings.Tools.SplitNumberOfParts = (int)numericUpDownParts.Value;
            Configuration.Settings.Tools.SplitOutputFolder = textBoxOutputFolder.Text;
            if (RadioButtonLines.Checked)
            {
                Configuration.Settings.Tools.SplitVia = "Lines";
            }
            else if (radioButtonTime.Checked)
            {
                Configuration.Settings.Tools.SplitVia = "Time";
            }
            else
            {
                Configuration.Settings.Tools.SplitVia = "Characters";
            }

            DialogResult = DialogResult.OK;
        }

        private void buttonCancel_Click(object sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
        }

        private void numericUpDownParts_ValueChanged(object sender, EventArgs e)
        {
            CalculateParts();
        }

        private void radioButtonCharacters_CheckedChanged(object sender, EventArgs e)
        {
            CalculateParts();
        }

        private void RadioButtonLines_CheckedChanged(object sender, EventArgs e)
        {
            CalculateParts();
        }

        private void textBoxOutputFolder_TextChanged(object sender, EventArgs e)
        {
            CalculateParts();
        }

        private void Split_ResizeEnd(object sender, EventArgs e)
        {
            columnHeaderFileName.Width = -2;
        }

        private void buttonChooseFolder_Click(object sender, EventArgs e)
        {
            if (folderBrowserDialog1.ShowDialog() == DialogResult.OK)
            {
                textBoxOutputFolder.Text = folderBrowserDialog1.SelectedPath;
            }
        }

        private TextEncoding GetCurrentEncoding()
        {
            return UiUtil.GetTextEncodingComboBoxCurrentEncoding(comboBoxEncoding);
        }

        private void Split_Shown(object sender, EventArgs e)
        {
            _loading = false;
            Split_ResizeEnd(sender, e);
            CalculateParts();
        }

        private void Split_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
            }
        }

        private void textBoxFileName_TextChanged(object sender, EventArgs e)
        {
            CalculateParts();
        }

        private void comboBoxSubtitleFormats_SelectedIndexChanged(object sender, EventArgs e)
        {
            CalculateParts();
        }

        private void buttonOpenOutputFolder_Click(object sender, EventArgs e)
        {
            if (Directory.Exists(textBoxOutputFolder.Text))
            {
                UiUtil.OpenFolder(textBoxOutputFolder.Text);
            }
            else
            {
                MessageBox.Show(string.Format(LanguageSettings.Current.SplitSubtitle.FolderNotFoundX, textBoxOutputFolder.Text));
            }
        }
    }
}
