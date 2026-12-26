using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.VideoPlayers;
using System;
using System.Threading;
using System.Windows.Forms;

namespace Nikse.SubtitleEdit.Forms.Tts
{
    public sealed partial class RegenerateAudioClip : Form
    {
        public TextToSpeech.FileNameAndSpeedFactor FileNameAndSpeedFactor { get; set; }

        private readonly TextToSpeech _textToSpeech;
        private readonly Subtitle _subtitle;
        private readonly int _index;
        private LibMpvDynamic _libMpv;
        private TextToSpeech.TextToSpeechEngine _engine;
        private TextBox _spokenText;
        private Label _spokenTextLabel;

        public RegenerateAudioClip(TextToSpeech textToSpeech, Subtitle subtitle, int idx, TextToSpeech.TextToSpeechEngine engine)
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            UiUtil.FixFonts(this);

            _subtitle = subtitle;
            _textToSpeech = textToSpeech;
            _index = idx;
            _engine = textToSpeech.GetParagraphEngine(subtitle.Paragraphs[idx]);
            engine=_engine;

            Text = LanguageSettings.Current.ExportCustomText.Edit;
            labelText.Text = LanguageSettings.Current.General.Text;
            labelVoice.Text = LanguageSettings.Current.TextToSpeech.Voice;
            labelStability.Text = LanguageSettings.Current.TextToSpeech.Stability;
            labelSimilarity.Text = LanguageSettings.Current.TextToSpeech.Similarity;
            buttonReGenerate.Text = LanguageSettings.Current.TextToSpeech.Regenerate;
            buttonCancel.Text = LanguageSettings.Current.General.Cancel;
            buttonOK.Text = LanguageSettings.Current.General.Ok;
            buttonPlay.Text = LanguageSettings.Current.TextToSpeech.Play;
            UiUtil.FixLargeFonts(this, buttonCancel);

            TextBoxReGenerate.Text = subtitle.Paragraphs[idx].Text;
            AddSpokenTextEditor(textToSpeech.SpokenTextOverride(subtitle.Paragraphs[idx]));
            ActiveControl = TextBoxReGenerate;
            textToSpeech.SetCurrentVoices(nikseComboBoxVoice,subtitle.Paragraphs[idx]);
            buttonPlay.Enabled = false;
            nikseUpDownStability.Value = (int)Math.Round(Configuration.Settings.Tools.TextToSpeechElevenLabsStability * 100.0);
            nikseUpDownSimilarity.Value = (int)Math.Round(Configuration.Settings.Tools.TextToSpeechElevenLabsSimilarity * 100.0);
            nikseUpDownSpeed.Value = (int)Math.Round(Configuration.Settings.Tools.TextToSpeechElevenLabsSpeed * 100.0);

            if (engine.Id == TextToSpeech.TextToSpeechEngineId.ElevenLabs)
            {
                return;
            }

            nikseUpDownSpeed.Visible = false;
            nikseLabelSpeed.Visible = false;

            if (engine.Id == TextToSpeech.TextToSpeechEngineId.Murf)
            {
                labelStability.Text = "Pitch";
                nikseUpDownStability.Minimum = -49;
                nikseUpDownStability.Maximum = 50;
                nikseUpDownStability.Value = Configuration.Settings.Tools.TextToSpeechMurfPitch;

                labelSimilarity.Text = "Speed";
                nikseUpDownSimilarity.Minimum = -49;
                nikseUpDownSimilarity.Maximum = 50;
                nikseUpDownSimilarity.Value = Configuration.Settings.Tools.TextToSpeechMurfRate;
                return;
            }

            labelStability.Visible = false;
            labelSimilarity.Visible = false;
            nikseUpDownStability.Visible = false;
            nikseUpDownSimilarity.Visible = false;
            TextBoxReGenerate.Height = _spokenTextLabel.Top - TextBoxReGenerate.Top - 6;
            nikseUpDownSimilarity.Left = labelSimilarity.Right + 3;
        }

        private void AddSpokenTextEditor(string value)
        {
            var originalTextHeight = TextBoxReGenerate.Height;
            var labelText = TextToSpeech.SessionLabel("Текст для озвучки (пустое поле использует субтитр)", "Spoken text (leave empty to use subtitle text)");
            var extraHeight = 70;
            ClientSize = new System.Drawing.Size(ClientSize.Width, ClientSize.Height + extraHeight);
            MinimumSize = new System.Drawing.Size(MinimumSize.Width, MinimumSize.Height + extraHeight);
            TextBoxReGenerate.Height = originalTextHeight;
            _spokenTextLabel = new Label
            {
                AutoSize = true, Left = TextBoxReGenerate.Left, Top = TextBoxReGenerate.Bottom + 6,
                Text = labelText, Anchor = AnchorStyles.Left | AnchorStyles.Bottom,
            };
            _spokenText = new TextBox
            {
                Name = "spokenTextInput", Left = TextBoxReGenerate.Left, Top = _spokenTextLabel.Top + 18,
                Width = TextBoxReGenerate.Width, Height = 38, Text = value,
                AccessibleName = labelText, Multiline = true, ScrollBars = ScrollBars.Vertical, TabIndex = 1,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom,
            };
            Controls.AddRange(new Control[] { _spokenTextLabel, _spokenText });
        }

        private async void buttonReGenerate_Click(object sender, EventArgs e)
        {
            _libMpv?.Stop();

            if (_engine.Id == TextToSpeech.TextToSpeechEngineId.ElevenLabs)
            {
                Configuration.Settings.Tools.TextToSpeechElevenLabsStability = (double)nikseUpDownStability.Value / 100.0;
                Configuration.Settings.Tools.TextToSpeechElevenLabsSimilarity = (double)nikseUpDownSimilarity.Value / 100.0;
                Configuration.Settings.Tools.TextToSpeechElevenLabsSpeed = (double)nikseUpDownSpeed.Value / 100.0;
            }
            else if (_engine.Id == TextToSpeech.TextToSpeechEngineId.Murf)
            {
                Configuration.Settings.Tools.TextToSpeechMurfPitch = (int)nikseUpDownStability.Value;
                Configuration.Settings.Tools.TextToSpeechMurfRate = (int)nikseUpDownSimilarity.Value;
            }

            var paragraph = _subtitle.Paragraphs[_index];
            paragraph.Text = TextBoxReGenerate.Text.Trim();
            _textToSpeech.SetSpokenTextOverride(paragraph, _spokenText.Text);

            var next = _subtitle.GetParagraphOrDefault(_index + 1);

            try
            {
                Cursor = Cursors.WaitCursor;
                buttonReGenerate.Enabled = false;
                var fileNameAndSpeedFactor = await _textToSpeech.ReGenerateAudioAsync(paragraph, next, nikseComboBoxVoice.SelectedItem is TextToSpeech.CloneFromVideoVoice ? TextToSpeech.CloneFromVideoVoiceId : (nikseComboBoxVoice.SelectedItem as ClassicQwenReference)?.Id ?? nikseComboBoxVoice.Text);
                if (fileNameAndSpeedFactor != null)
                {
                    FileNameAndSpeedFactor = fileNameAndSpeedFactor;
                    buttonPlay.Enabled = true;
                    Cursor = Cursors.Default;
                    buttonPlay_Click(null, null);
                }
            }
            catch(Exception error){MessageBox.Show(this,error.Message,Text);}
            finally
            {
                Cursor = Cursors.Default;
                buttonReGenerate.Enabled = true;
            }
        }

        private void buttonCancel_Click(object sender, EventArgs e)
        {
            _libMpv?.Stop();
            DialogResult = DialogResult.Cancel;
        }

        private void buttonOK_Click(object sender, EventArgs e)
        {
            var paragraph = _subtitle.Paragraphs[_index];
            paragraph.Text = TextBoxReGenerate.Text.Trim();
            _textToSpeech.SetSpokenTextOverride(paragraph, _spokenText.Text);

            _libMpv?.Stop();
            DialogResult = DialogResult.OK;
        }

        private void buttonPlay_Click(object sender, EventArgs e)
        {
            _libMpv?.Stop();

            if (FileNameAndSpeedFactor == null)
            {
                return;
            }

            buttonPlay.Enabled = false;
            var waveFileName = FileNameAndSpeedFactor.Filename;

            if (_libMpv != null)
            {
                _libMpv.Initialize(
                    null,
                    waveFileName,
                    (sender2, args) =>
                    {
                        _libMpv.PlayRate = 1;
                        _libMpv.Play();
                    },
                    null);

                TaskDelayHelper.RunDelayed(TimeSpan.FromMilliseconds(1000), () =>
                {
                    var i = 0;
                    while (i < 100 && !_libMpv.IsPaused)
                    {
                        i++;
                        Thread.Sleep(100);
                        Application.DoEvents();
                    }

                    buttonPlay.Enabled = true;
                });
            }
            else
            {
                using (var soundPlayer = new System.Media.SoundPlayer(waveFileName))
                {
                    soundPlayer.PlaySync();
                    buttonPlay.Enabled = true;
                }
            }
        }

        private void RegenerateAudioClip_Shown(object sender, EventArgs e)
        {
            if (LibMpvDynamic.IsInstalled)
            {
                _libMpv = new LibMpvDynamic();
            }
        }

        private void RegenerateAudioClip_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                buttonCancel_Click(sender, e);
            }
        }
    }
}
