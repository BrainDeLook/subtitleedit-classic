using System;
using System.Threading;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.SpeechToText;
using MessageBox = Nikse.SubtitleEdit.Forms.SeMsgBox.MessageBox;

namespace Nikse.SubtitleEdit.Forms.Tts
{
    public sealed partial class PiperDownload : Form
    {
        public bool AutoClose { get; internal set; }
        public string ModelUrl { get; internal set; }
        public string ModelFileName { get; internal set; }
        public string PiperPath { get; set; }

        private CancellationTokenSource _download;
        private readonly string _title;

        public PiperDownload(string title)
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            UiUtil.FixFonts(this);
            _title = title;
            Text = string.Format(LanguageSettings.Current.Settings.DownloadX, title);
            buttonCancel.DialogResult = DialogResult.None;
            buttonCancel.Text = LanguageSettings.Current.General.Cancel;
            UiUtil.FixLargeFonts(this, buttonCancel);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_download != null)
            {
                e.Cancel = true;
                _download.Cancel();
            }

            base.OnFormClosing(e);
        }

        private void DownloadFfmpeg_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                buttonCancel.PerformClick();
            }
        }

        private void buttonCancel_Click(object sender, EventArgs e)
        {
            if (_download != null)
            {
                _download.Cancel();
            }
            else
            {
                DialogResult = buttonCancel.Text == LanguageSettings.Current.General.Ok ? DialogResult.OK : DialogResult.Cancel;
            }
        }

        private async void DownloadFfmpeg_Shown(object sender, EventArgs e)
        {
            using var cancellation = new CancellationTokenSource();
            _download = cancellation;
            labelPleaseWait.Text = LanguageSettings.Current.General.PleaseWait;
            Cursor = Cursors.WaitCursor;
            var progress = new Progress<SpeechProgress>(value =>
            {
                if (_download == cancellation)
                {
                    labelPleaseWait.Text = LanguageSettings.Current.General.PleaseWait + (value.Percent < 0 ? string.Empty : "  " + value.Percent + "%");
                }
            });
            var result = DialogResult.OK;
            try
            {
                if (string.IsNullOrEmpty(ModelUrl))
                {
                    await ClassicPiperRuntime.DownloadAsync(PiperPath, cancellation.Token, progress);
                }
                else
                {
                    await ClassicSpeechDownload.DownloadFileAsync(ModelUrl, ModelFileName, false, cancellation.Token, progress);
                }
            }
            catch (OperationCanceledException)
            {
                result = DialogResult.Cancel;
            }
            catch (Exception error)
            {
                result = DialogResult.Cancel;
                MessageBox.Show(this, error.Message, Text);
            }
            finally
            {
                _download = null;
                Cursor = Cursors.Default;
            }

            if (result == DialogResult.Cancel || AutoClose || cancellation.IsCancellationRequested)
            {
                DialogResult = cancellation.IsCancellationRequested ? DialogResult.Cancel : result;
                return;
            }

            buttonCancel.Text = LanguageSettings.Current.General.Ok;
            labelPleaseWait.Text = string.Format(LanguageSettings.Current.SettingsFfmpeg.XDownloadOk, _title);
        }
    }
}
