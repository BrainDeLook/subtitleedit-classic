using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using System;
using System.Drawing;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.AudioToText;
using System.IO;
using System.Text.RegularExpressions;

namespace Nikse.SubtitleEdit.Forms.AudioToText
{
    public sealed partial class WhisperAdvanced : Form
    {
        public WhisperAdvanced(string whisperEngine)
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            UiUtil.FixFonts(this);

            var vad = new Button
            {
                Name = "buttonCTranslateVad",
                Text = "VAD",
                Anchor = buttonStandard.Anchor,
                Bounds = new Rectangle(buttonHighlightCurrentWord.Right + 6, buttonStandard.Top, 56, buttonStandard.Height),
                UseVisualStyleBackColor = true,
            };
            vad.Click += buttonCTranslateVad_Click;
            tabPageFasterWhisper.Controls.Add(vad);

            comboBoxWhisperExtra.Items.Clear();
            if (!string.IsNullOrEmpty(Configuration.Settings.Tools.WhisperExtraSettingsHistory))
            {
                foreach (var line in Configuration.Settings.Tools.WhisperExtraSettingsHistory.SplitToLines())
                {
                    if (!string.IsNullOrEmpty(line))
                    {
                        comboBoxWhisperExtra.Items.Add(line);
                    }
                }
            }

            Text = LanguageSettings.Current.WhisperAdvanced.Title;
            labelWhisperExtraCmdLine.Text = LanguageSettings.Current.WhisperAdvanced.CommandLineArguments;
            labelNote.Text = LanguageSettings.Current.WhisperAdvanced.Info;
            buttonOK.Text = LanguageSettings.Current.General.Ok;
            buttonCancel.Text = LanguageSettings.Current.General.Cancel;
            buttonStandard.Text = LanguageSettings.Current.WhisperAdvanced.Standard;
            buttonStandardAsia.Text = LanguageSettings.Current.WhisperAdvanced.StandardAsia;
            buttonHighlightCurrentWord.Text = LanguageSettings.Current.WhisperAdvanced.HighlightCurrentWord;
            buttonSingleWords.Text = LanguageSettings.Current.WhisperAdvanced.SingleWords;
            buttonSentence.Text = LanguageSettings.Current.WhisperAdvanced.Sentence;
            comboBoxWhisperExtra.Text = Configuration.Settings.Tools.WhisperExtraSettings;

            if (whisperEngine == WhisperChoice.Cpp || whisperEngine == WhisperChoice.CppCuBlas)
            {
                tabControlCommandLineHelp.SelectedTab = TabPageCPP;
            }
            else if (whisperEngine == WhisperChoice.ConstMe)
            {
                tabControlCommandLineHelp.SelectedTab = tabPageConstMe;
            }
            else if (whisperEngine == WhisperChoice.CTranslate2)
            {
                tabControlCommandLineHelp.SelectedTab = tabPageFasterWhisper;
            }
            else if (whisperEngine == WhisperChoice.PurfviewFasterWhisperXxl)
            {
                tabControlCommandLineHelp.SelectedTab = tabPageFasterWhisperXxl;
            }
            else
            {
                tabControlCommandLineHelp.SelectedTab = tabPageOpenAI;
            }

            try
            {
                textBoxCpp.Font = new Font("Consolas", textBoxCpp.Font.Size);
                textBoxConstMe.Font = new Font("Consolas", textBoxCpp.Font.Size);
                textBoxOpenAI.Font = new Font("Consolas", textBoxCpp.Font.Size);
            }
            catch
            {
                // ignore
            }
        }

        private void buttonOK_Click(object sender, EventArgs e)
        {
            var param = comboBoxWhisperExtra.Text.Trim();
            if (!string.IsNullOrWhiteSpace(param) && !Configuration.Settings.Tools.WhisperExtraSettings.Contains(param))
            {
                Configuration.Settings.Tools.WhisperExtraSettingsHistory = param + Environment.NewLine +
                                                                           Configuration.Settings.Tools.WhisperExtraSettingsHistory;
            }

            Configuration.Settings.Tools.WhisperExtraSettings = comboBoxWhisperExtra.Text;

            if (Configuration.Settings.Tools.WhisperChoice == WhisperChoice.PurfviewFasterWhisperXxl)
            {
                if (Configuration.Settings.Tools.WhisperPurfviewFasterWhisperDefaultCmd != comboBoxWhisperExtra.Text)
                {
                    Configuration.Settings.Tools.WhisperPurfviewFasterWhisperDefaultCmd = string.Empty;
                }
            }

            DialogResult = DialogResult.OK;
        }

        private void buttonCancel_Click(object sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
        }

        private void comboBoxWhisperExtra_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                buttonOK_Click(null, null);
            }
            else if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
            }
        }

        private void WhisperAdvanced_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
            }
        }

        private void WhisperAdvanced_Shown(object sender, EventArgs e)
        {
            comboBoxWhisperExtra.Focus();
            comboBoxWhisperExtra.SelectAll();
        }

        private void buttonSingleWords_Click(object sender, EventArgs e)
        {
            comboBoxWhisperExtra.Text = "--one_word 2";
        }

        private void buttonSentence_Click(object sender, EventArgs e)
        {
            comboBoxWhisperExtra.Text = "--sentence";
        }

        private void buttonStandard_Click(object sender, EventArgs e)
        {
            comboBoxWhisperExtra.Text = "--standard";
        }

        private void buttonHighlightWord_Click(object sender, EventArgs e)
        {
            var text = comboBoxWhisperExtra.Text;
            var enabled = Regex.IsMatch(text, @"(?<!\S)--highlight_words\s+(?i:true|1)(?!\S)");
            text = Regex.Replace(text, @"(?<!\S)--(?:highlight_words|word_timestamps)\s+\S+\s*", "").Trim();
            if (!enabled)
            {
                text = Regex.Replace(text, VadFilter, "").Trim();
                text = (text + " --vad_filter True --highlight_words True --word_timestamps True").TrimStart();
            }

            comboBoxWhisperExtra.Text = text;
        }

        private const string VadFilter = @"(?<!\S)--vad_filter\s+\S+\s*";

        private void buttonCTranslateVad_Click(object sender, EventArgs e)
        {
            var text = comboBoxWhisperExtra.Text;
            var enabled = Regex.IsMatch(text, @"(?<!\S)--vad_filter\s+(?i:true|1)(?!\S)");
            var other = Regex.Replace(text, VadFilter, "").Trim();
            comboBoxWhisperExtra.Text = enabled ? other : (other + " --vad_filter True").TrimStart();
        }

        private void buttonStandardAsia_Click(object sender, EventArgs e)
        {
            comboBoxWhisperExtra.Text = "--standard_asia";
        }

        private void buttonXxlStandard_Click(object sender, EventArgs e)
        {
            comboBoxWhisperExtra.Text = "--standard";
        }

        private void buttonXxlStandardAsia_Click(object sender, EventArgs e)
        {
            comboBoxWhisperExtra.Text = "--standard_asia";
        }

        private void WhisperAdvanced_Load(object sender, EventArgs e)
        {

        }

        private void buttonXxlSentence_Click(object sender, EventArgs e)
        {
            comboBoxWhisperExtra.Text = "--sentence";
        }

        private void buttonXxlSingleWord_Click(object sender, EventArgs e)
        {
            comboBoxWhisperExtra.Text = "--one_word 2";
        }

        private void buttonXxlHighlightWord_Click(object sender, EventArgs e)
        {
            comboBoxWhisperExtra.Text = "--highlight_words true --max_line_width 43 --max_line_count 2";
        }

        private void buttonCppVad_Click(object sender, EventArgs e)
        {
            var text = comboBoxWhisperExtra.Text;
            var other = Regex.Replace(text, @"(?<!\S)(?:(?:--vad-model|-vm)\s+(?:""[^""]+""|\S+)|--vad)(?!\S)\s*", "").Trim();
            if (Regex.IsMatch(text, @"(?<!\S)--vad(?!\S)"))
            {
                comboBoxWhisperExtra.Text = other;
                return;
            }

            var folder = new WhisperCppModel().ModelFolder;

            if (string.IsNullOrEmpty(Configuration.Settings.Tools.WhisperCppModelLocation))
            {
                Configuration.Settings.Tools.WhisperCppModelLocation = folder;
            }

            var modelName = Path.Combine(folder, "ggml-silero-v5.1.2.bin");
            if (File.Exists(modelName))
            {
                comboBoxWhisperExtra.Text = $"{other} --vad --vad-model \"{modelName}\"".TrimStart();
            }
            else
            {
                MessageBox.Show(LanguageSettings.Current.WhisperAdvanced.VadModelNotFound, LanguageSettings.Current.General.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
