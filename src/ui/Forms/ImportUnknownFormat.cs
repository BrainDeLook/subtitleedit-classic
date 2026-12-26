using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using MessageBox = Nikse.SubtitleEdit.Forms.SeMsgBox.MessageBox;

namespace Nikse.SubtitleEdit.Forms
{
    public partial class ImportUnknownFormat : Form
    {
        public Subtitle ImportedSubtitle { get; private set; }
        private readonly Timer _refreshTimer = new Timer();
        private string _fileName;

        public ImportUnknownFormat(string fileName)
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            UiUtil.FixFonts(this);
            _refreshTimer.Interval = 400;
            _refreshTimer.Tick += RefreshTimerTick;

            buttonOK.Text = LanguageSettings.Current.General.Ok;
            buttonCancel.Text = LanguageSettings.Current.General.Cancel;
            SubtitleListview1.InitializeLanguage(LanguageSettings.Current.General, Configuration.Settings);
            UiUtil.InitializeSubtitleFont(SubtitleListview1);
            SubtitleListview1.AutoSizeAllColumns(this);

            if (!string.IsNullOrEmpty(fileName))
            {
                LoadTextFile(fileName);
                GeneratePreview();
            }
        }

        private void GeneratePreview()
        {
            if (_refreshTimer.Enabled)
            {
                _refreshTimer.Stop();
            }

            _refreshTimer.Start();
        }

        private void GeneratePreviewReal()
        {
            var unknownFormatImporter = new UnknownFormatImporter { UseFrames = radioButtonTimeCodeFrames.Checked };
            ImportedSubtitle = unknownFormatImporter.AutoGuessImport(textBoxText.Lines.ToList(), _fileName);
            groupBoxImportResult.Text = string.Format(LanguageSettings.Current.ImportText.PreviewLinesModifiedX, ImportedSubtitle.Paragraphs.Count);
            SubtitleListview1.Fill(ImportedSubtitle);
            if (ImportedSubtitle.Paragraphs.Count > 0)
            {
                SubtitleListview1.SelectIndexAndEnsureVisible(0);
            }
        }

        private void RefreshTimerTick(object sender, EventArgs e)
        {
            _refreshTimer.Stop();
            GeneratePreviewReal();
        }

        private void LoadTextFile(string fileName)
        {
            try
            {
                SubtitleListview1.Items.Clear();
                _fileName = fileName;
                if (fileName.EndsWith(".doc", StringComparison.OrdinalIgnoreCase) || fileName.EndsWith(".docx", StringComparison.OrdinalIgnoreCase))
                {
                    var lines = WordDocumentReader.GetLines(fileName);
                    if (lines != null || fileName.EndsWith(".docx", StringComparison.OrdinalIgnoreCase))
                    {
                        textBoxText.Lines = lines?.ToArray() ?? Array.Empty<string>();
                        return;
                    }
                }
                var encoding = LanguageAutoDetect.GetEncodingFromFile(fileName);
                textBoxText.Text = FileUtil.ReadAllTextShared(fileName, encoding);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        private void buttonOpenText_Click(object sender, EventArgs e)
        {
            openFileDialog1.Title = buttonOpenText.Text;
            openFileDialog1.Filter = LanguageSettings.Current.ImportText.TextFiles + "|*.txt;*.doc;*.docx;*.rtf;*.csv;*.tsv;*.json;*.xml|" + LanguageSettings.Current.General.AllFiles + "|*.*";
            openFileDialog1.FileName = string.Empty;
            if (openFileDialog1.ShowDialog() == DialogResult.OK)
            {
                LoadTextFile(openFileDialog1.FileName);
            }
            GeneratePreview();
        }

        private void buttonRefresh_Click(object sender, EventArgs e)
        {
            GeneratePreviewReal();
        }

        private void buttonCancel_Click(object sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
        }

        private void buttonOK_Click(object sender, EventArgs e)
        {
            DialogResult = DialogResult.OK;
        }
    }
}
