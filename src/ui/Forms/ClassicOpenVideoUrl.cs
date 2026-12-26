using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.SpeechToText;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed class ClassicOpenVideoUrl : Form
    {
        private readonly TextBox _url;
        private CancellationTokenSource _downloadCancellation;
        private bool _closeAfterCancel;
        public string InputText => _url.Text.Trim();
        public ClassicUrlDownloadResult DownloadResult { get; private set; }

        public ClassicOpenVideoUrl()
        {
            UiUtil.PreInitialize(this);
            Text = LanguageSettings.Current.Main.OpenVideoFile;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(720, 380);
            MinimumSize = new Size(560, 400);
            var settings = ClassicEditorPreferences.Load();
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 2, RowCount = 5 };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 45));
            _url = new TextBox { Name = "classicVideoUrl", Dock = DockStyle.Fill, MaxLength = 4096 };
            var browser = new ComboBox { Name = "classicUrlCookieBrowser", Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
            foreach (ClassicCookieBrowser value in Enum.GetValues(typeof(ClassicCookieBrowser))) browser.Items.Add(value == ClassicCookieBrowser.None ? ClassicErrorReport.L("Не использовать", "None") : value.ToString());
            browser.SelectedIndex = (int)settings.VideoCookiesBrowser;
            root.Controls.Add(new Label { Text = "URL", AutoSize = true, Margin = new Padding(3, 6, 8, 8) }, 0, 0); root.Controls.Add(_url, 1, 0);
            root.Controls.Add(new Label { Text = ClassicErrorReport.L("Cookies браузера", "Browser cookies"), AutoSize = true, Margin = new Padding(3, 6, 8, 8) }, 0, 1); root.Controls.Add(browser, 1, 1);
            var hint = new Label { AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(0, 10, 0, 0), Text = ClassicErrorReport.L("Если сайт просит подтвердить, что вы не робот: откройте ссылку в браузере, войдите в аккаунт и выберите этот браузер здесь. Если cookies заняты браузером, закройте его перед повторной попыткой.", "If the site asks you to confirm you are not a bot, open the link in your browser, sign in and select that browser here. If its cookie database is locked, close the browser before retrying.") };
            var downloadOptions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
            var video = new CheckBox { Name = "classicUrlDownloadVideo", Text = ClassicErrorReport.L("Видео", "Video"), Checked = true, AutoSize = true };
            var subtitles = new CheckBox { Name = "classicUrlDownloadSubtitles", Text = ClassicErrorReport.L("Субтитры", "Subtitles"), Checked = true, AutoSize = true };
            var automatic = new CheckBox { Text = ClassicErrorReport.L("Включая автоматические субтитры", "Include auto-generated subtitles"), AutoSize = true };
            downloadOptions.Controls.AddRange(new Control[] { video, subtitles, automatic }); root.Controls.Add(downloadOptions, 0, 2); root.SetColumnSpan(downloadOptions, 2);
            root.Controls.Add(hint, 0, 3); root.SetColumnSpan(hint, 2);
            var status = new Label { Name = "classicUrlDownloadStatus", AutoEllipsis = true, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
            root.Controls.Add(status, 0, 4); root.SetColumnSpan(status, 2);
            var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(5) };
            var cancel = new Button { Text = LanguageSettings.Current.General.Cancel, AutoSize = true };
            var open = new Button { Name = "classicUrlOpenOnline", Text = ClassicErrorReport.L("Открыть онлайн", "Open online"), AutoSize = true, Enabled = false };
            var download = new Button { Name = "classicUrlDownloadAndOpen", Text = ClassicErrorReport.L("Скачать и открыть", "Download and open"), AutoSize = true, Enabled = false };
            void RefreshActions()
            {
                var idle = _downloadCancellation == null;
                var valid = ClassicUrlDownload.CanOpen(InputText);
                open.Enabled = idle && valid; download.Enabled = idle && valid && (video.Checked || subtitles.Checked);
                automatic.Enabled = idle && subtitles.Checked;
            }
            _url.TextChanged += (s, e) => RefreshActions(); video.CheckedChanged += (s, e) => RefreshActions(); subtitles.CheckedChanged += (s, e) => RefreshActions();
            open.Click += (sender, args) => { settings.VideoCookiesBrowser = (ClassicCookieBrowser)browser.SelectedIndex; settings.Save(); DialogResult = DialogResult.OK; };
            cancel.Click += (s, e) => { if (_downloadCancellation != null) { _closeAfterCancel = true; _downloadCancellation.Cancel(); } else DialogResult = DialogResult.Cancel; };
            download.Click += async (s, e) =>
            {
                var ffmpeg = Configuration.Settings.General.FFmpegLocation;
                if (!File.Exists(ffmpeg)) { MessageBox.Show(this, ClassicErrorReport.L("Сначала скачайте или выберите FFmpeg в настройках программы.", "Download or select FFmpeg in application settings first."), Text); return; }
                if (!File.Exists(Path.Combine(Configuration.DataDirectory, "yt-dlp.exe")))
                { using (var installer = new DownloadYouTubeDl()) if (installer.ShowDialog(this) != DialogResult.OK) return; }
                using (var save = new SaveFileDialog { Filter = video.Checked ? "Matroska video|*.mkv" : "Subtitle download|*.srt", DefaultExt = video.Checked ? "mkv" : "srt", FileName = "download", AddExtension = true })
                {
                    if (save.ShowDialog(this) != DialogResult.OK) return;
                    var operation = new CancellationTokenSource(); _downloadCancellation = operation;
                    _url.Enabled = browser.Enabled = video.Enabled = subtitles.Enabled = false; RefreshActions();
                    status.Text = ClassicErrorReport.L("Загрузка…", "Downloading…");
                    settings.VideoCookiesBrowser = (ClassicCookieBrowser)browser.SelectedIndex; settings.Save();
                    try
                    {
                        DownloadResult = await ClassicUrlDownload.DownloadAsync(InputText, save.FileName, video.Checked, subtitles.Checked, automatic.Checked,
                            settings.VideoCookiesBrowser, operation.Token, new Progress<SpeechProgress>(p => { if (!IsDisposed) status.Text = p.Message; }));
                        DialogResult = DialogResult.OK;
                    }
                    catch (OperationCanceledException) { status.Text = ClassicErrorReport.L("Загрузка отменена.", "Download cancelled."); }
                    catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is InvalidOperationException || error is ArgumentException || error is System.ComponentModel.Win32Exception)
                    { status.Text = error.Message; MessageBox.Show(this, error.Message, Text); }
                    finally
                    {
                        _downloadCancellation = null; operation.Dispose(); _url.Enabled = browser.Enabled = video.Enabled = subtitles.Enabled = true; RefreshActions();
                        if (_closeAfterCancel) DialogResult = DialogResult.Cancel;
                    }
                }
            };
            FormClosing += (s, e) => { if (_downloadCancellation != null && DownloadResult == null) { e.Cancel = true; _closeAfterCancel = true; _downloadCancellation.Cancel(); } };
            Shown += (s, e) => _url.Focus();
            footer.Controls.AddRange(new Control[] { cancel, open, download });
            Controls.Add(root);
            Controls.Add(footer);
            AcceptButton = open;
            CancelButton = cancel;
            UiUtil.FixFonts(this);
        }
    }
}
