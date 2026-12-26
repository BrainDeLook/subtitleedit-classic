using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms.Ocr;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.AssistedEditing;
using Nikse.SubtitleEdit.Logic.Ocr;
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class BatchConvertOcrLanguage : Form
    {

        private class OcrLanguageItem
        {
            public string Id { get; set; }
            public string Text { get; set; }

            public override string ToString()
            {
                return Text;
            }
        }

        private readonly CheckBox _isolateVobSub = new CheckBox { AutoSize = true, Name = "isolateVobSubColors" };
        private readonly ComboBox _forcedCues = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Name = "batchOcrForcedCues" };
        public string OcrEngine { get; set; }
        public string OcrLanguage { get; set; }

        public BatchConvertOcrLanguage(string ocrEngine, string ocrLanguage)
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            UiUtil.FixFonts(this);

            Text = LanguageSettings.Current.VobSubOcr.OcrMethod;
            buttonCancel.Text = LanguageSettings.Current.General.Cancel;
            buttonOK.Text = LanguageSettings.Current.General.Ok;
            UiUtil.FixLargeFonts(this, buttonOK);

            var preferences = ClassicEditorPreferences.Load();
            var baseline = comboBoxLanguage.Bottom + 12;
            var rowHeight = Math.Max(comboBoxLanguage.Height, Font.Height) + 8;
            ClientSize = new Size(ClientSize.Width, ClientSize.Height + rowHeight);
            _isolateVobSub.Text = ClassicAssistedText.L("Изолировать цвет текста VobSub для OCR", "Isolate VobSub text colour for OCR");
            _isolateVobSub.Checked = preferences.VobSubIsolateColors;
            _isolateVobSub.Location = new Point(label2.Left, baseline);
            _isolateVobSub.TabIndex = 223;
            Controls.Add(_isolateVobSub);
            var caption = new Label
            {
                AutoSize = true,
                Location = new Point(label2.Left, baseline + rowHeight + 3),
                Text = ClassicAssistedText.L("Форсированные реплики", "Forced cues"),
            };
            _forcedCues.AccessibleName = caption.Text;
            _forcedCues.Items.AddRange(new object[]
            {
                ClassicAssistedText.L("Все реплики", "All cues"),
                ClassicAssistedText.L("Только форсированные", "Forced cues only"),
                ClassicAssistedText.L("Два файла: все и форсированные", "Two files: all and forced"),
            });
            Controls.Add(caption);
            _forcedCues.Location = new Point(caption.Left + caption.GetPreferredSize(Size.Empty).Width + 12, baseline + rowHeight);
            _forcedCues.Width = ClientSize.Width - _forcedCues.Left - 12;
            _forcedCues.SelectedIndex = (int)preferences.BatchOcrForcedCues;
            _forcedCues.TabIndex = 224;
            Controls.Add(_forcedCues);
            OcrEngine = ocrEngine;
            OcrLanguage = ocrLanguage;
        }

        private void BatchConvertMkvEnding_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
            }
        }

        private void buttonOK_Click(object sender, EventArgs e)
        {
            OcrLanguage = !(comboBoxLanguage.SelectedItem is OcrLanguageItem item) ? "en" : item.Id;

            var preferences = ClassicEditorPreferences.Load();
            preferences.VobSubIsolateColors = _isolateVobSub.Checked;
            preferences.BatchOcrForcedCues = (ForcedCuesMode)_forcedCues.SelectedIndex;
            preferences.Save();
            DialogResult = DialogResult.OK;
        }

        private void buttonCancel_Click(object sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
        }

        private void BatchConvertMkvEnding_Load(object sender, EventArgs e)
        {
            if (OcrEngine.Equals("nOcr", StringComparison.OrdinalIgnoreCase))
            {
                comboBoxOcrMethod.SelectedIndex = 1;
            }
            else
            {
                comboBoxOcrMethod.SelectedIndex = 0;
            }
        }

        private void InitLanguage()
        {
            comboBoxLanguage.Items.Clear();

            if (OcrEngine.Equals("nOcr", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var s in NOcrDb.GetDatabases())
                {
                    comboBoxLanguage.Items.Add(new OcrLanguageItem { Id = s, Text = s });
                    if (s == Configuration.Settings.VobSubOcr.LineOcrLastLanguages)
                    {
                        comboBoxLanguage.SelectedIndex = comboBoxLanguage.Items.Count - 1;
                    }
                }
            }
            else
            {
                var dir = Configuration.TesseractDataDirectory; // is T5 default?
                if (Directory.Exists(dir))
                {
                    var cultures = Iso639Dash2LanguageCode.List;
                    foreach (var fileName in Directory.GetFiles(dir, "*.traineddata"))
                    {
                        string tesseractName = Path.GetFileNameWithoutExtension(fileName);
                        if (tesseractName != "osd" && tesseractName != "music" && !tesseractName.EndsWith("-frak", StringComparison.Ordinal))
                        {
                            string cultureName = tesseractName;
                            var match = cultures.FirstOrDefault(p => p.ThreeLetterCode == tesseractName);
                            if (match != null)
                            {
                                cultureName = match.EnglishName;
                            }
                            else if (tesseractName == "chi_sim")
                            {
                                cultureName = "Chinese simplified";
                            }
                            else if (tesseractName == "chi_tra")
                            {
                                cultureName = "Chinese traditional";
                            }
                            else if (tesseractName == "per")
                            {
                                cultureName = "Farsi";
                            }
                            else if (tesseractName == "nor")
                            {
                                cultureName = "Norwegian";
                            }

                            comboBoxLanguage.Items.Add(new OcrLanguageItem { Id = tesseractName, Text = cultureName });
                            if (cultureName == Configuration.Settings.VobSubOcr.TesseractLastLanguage)
                            {
                                comboBoxLanguage.SelectedIndex = comboBoxLanguage.Items.Count - 1;
                            }
                        }
                    }
                }
            }

            if (comboBoxLanguage.Items.Count > 0 && comboBoxLanguage.SelectedIndex < 0)
            {
                comboBoxLanguage.SelectedIndex = 0;
            }
        }

        private void comboBoxOcrMethod_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (comboBoxOcrMethod.SelectedIndex == 1)
            {
                OcrEngine = "nOCR";
                buttonGetTesseractDictionaries.Visible = false;
            }
            else
            {
                OcrEngine = "Tesseract";
                buttonGetTesseractDictionaries.Visible = true;
            }

            InitLanguage();
        }

        private void buttonGetTesseractDictionaries_Click(object sender, EventArgs e)
        {
            using (var form = new GetTesseractDictionaries())
            {
                form.ShowDialog(this);
                Configuration.Settings.VobSubOcr.TesseractLastLanguage = form.ChosenLanguage;
                InitLanguage();
            }
        }
    }
}
