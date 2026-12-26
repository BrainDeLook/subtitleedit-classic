using Nikse.SubtitleEdit.Core.AudioToText;
using Nikse.SubtitleEdit.Core.Http;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.SpeechToText;
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using MessageBox = Nikse.SubtitleEdit.Forms.SeMsgBox.MessageBox;

namespace Nikse.SubtitleEdit.Forms.AudioToText
{
    public sealed partial class WhisperModelDownload : Form
    {
        public bool AutoClose { get; internal set; }
        public WhisperModel LastDownloadedModel { get; private set; }
        public bool ModelsDeleted { get; private set; }
        private readonly CancellationTokenSource _cancellationTokenSource;
        private readonly Button _deleteModel;

        public WhisperModelDownload()
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            Text = string.Format(LanguageSettings.Current.Settings.DownloadX, "Whisper models");
            buttonDownload.Text = LanguageSettings.Current.GetDictionaries.Download;
            buttonCancel.Text = LanguageSettings.Current.General.Cancel;
            var whisper = WhisperHelper.GetWhisperModel();
            _deleteModel = new Button
            {
                Name = "buttonDeleteModel",
                Location = new Point(buttonDownload.Left, buttonDownload.Bottom + 3),
                Size = buttonDownload.Size,
                TabIndex = buttonDownload.TabIndex + 1,
                Text = ClassicLocalization.Text("Удалить модель…", "Delete model…"),
                UseVisualStyleBackColor = true,
                Visible = whisper is WhisperPurfviewFasterWhisperModel ||
                          whisper is WhisperCppModel || whisper is WhisperConstMeModel,
            };
            Controls.Add(_deleteModel);
            _deleteModel.Click += DeleteModel;
            comboBoxModels.SelectedIndexChanged += (sender, args) =>
                _deleteModel.Enabled = comboBoxModels.SelectedItem is WhisperModel model && model.AlreadyDownloaded;
            UiUtil.FixFonts(this);
            UiUtil.FixLargeFonts(this, buttonDownload);

            var selectedIndex = 0;
            foreach (var downloadModel in ClassicLegacyAsr.Models(whisper))
            {
                var fileName = MakeDownloadFileName(downloadModel, downloadModel.Urls[0]);
                downloadModel.AlreadyDownloaded = File.Exists(fileName);

                comboBoxModels.Items.Add(downloadModel);
                if (selectedIndex == 0 && downloadModel.Name == "English")
                {
                    selectedIndex = comboBoxModels.Items.Count - 1;
                }
            }

            comboBoxModels.UsePopupWindow = true;
            comboBoxModels.SelectedIndex = selectedIndex;
            labelPleaseWait.Text = string.Empty;
            labelFileName.Text = string.Empty;
            textBoxError.Visible = false;
            _cancellationTokenSource = new CancellationTokenSource();
        }

        private void DeleteModel(object sender, EventArgs e)
        {
            var model = (WhisperModel)comboBoxModels.SelectedItem;
            var confirm = ClassicLocalization.Text("Удалить скачанные файлы модели «{0}»?", "Delete the downloaded files for \"{0}\"?");
            if (System.Windows.Forms.MessageBox.Show(this, string.Format(confirm, model.Name), Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            {
                return;
            }

            var candidates = model.Urls.Select(url => MakeDownloadFileName(model, url)).ToList();
            if (model.Name == ClassicLegacyAsr.AnimeName)
            {
                candidates.Add(Path.Combine(Path.GetDirectoryName(candidates[0]), "config.json.classic-original"));
            }
            var shared = comboBoxModels.Items.Cast<WhisperModel>().Where(entry => entry != model)
                .SelectMany(entry => entry.Urls.Select(url => MakeDownloadFileName(entry, url)));
            try
            {
                foreach (var path in ClassicSpeechModelStorage.ExistingFiles(WhisperHelper.GetWhisperModel().ModelFolder,
                             candidates.SelectMany(name => new[] { name, name + ".$$$" }),
                             shared.SelectMany(name => new[] { name, name + ".$$$" })))
                {
                    File.Delete(path);
                    ModelsDeleted = true;
                }
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            model.AlreadyDownloaded = File.Exists(candidates[0]);
            comboBoxModels.Invalidate();
            _deleteModel.Enabled = model.AlreadyDownloaded;
        }

        private void AudioToTextDownload_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
            }
            else if (e.KeyData == UiUtil.HelpKeys)
            {
                UiUtil.ShowHelp("#audio_to_text_whisper");
                e.SuppressKeyPress = true;
            }
        }

        private async void buttonOK_Click(object sender, EventArgs e)
        {
            if (comboBoxModels.SelectedIndex < 0)
            {
                return;
            }

            LastDownloadedModel = (WhisperModel)comboBoxModels.Items[comboBoxModels.SelectedIndex];

            var currentDownloadUrl = string.Empty;
            try
            {
                labelPleaseWait.Text = LanguageSettings.Current.General.PleaseWait;
                buttonDownload.Enabled = false;
                _deleteModel.Enabled = false;
                comboBoxModels.Enabled = false;
                Refresh();
                Cursor = Cursors.WaitCursor;

                var folder = WhisperHelper.GetWhisperModel().ModelFolder;
                if (!Directory.Exists(folder))
                {
                    WhisperHelper.GetWhisperModel().CreateModelFolder();
                }

                if (!string.IsNullOrEmpty(LastDownloadedModel.Folder))
                {
                    var parts = LastDownloadedModel.Folder.Split('/', '\\');
                    foreach (var part in parts)
                    {
                        folder = Path.Combine(folder, part);
                        if (!Directory.Exists(folder))
                        {
                            Directory.CreateDirectory(folder);
                        }
                    }
                }

                var progressReport = new Progress<float>((progress) =>
                {
                    if (IsDisposed || _cancellationTokenSource.IsCancellationRequested) return;
                    var pct = (int)Math.Round(progress * 100.0, MidpointRounding.AwayFromZero);
                    labelPleaseWait.Text = LanguageSettings.Current.General.PleaseWait + "  " + pct + "%";
                });
                foreach (var url in LastDownloadedModel.Urls)
                {
                    using (var httpClient = DownloaderFactory.MakeHttpClient())
                    {
                        currentDownloadUrl = url;
                        var destination = MakeDownloadFileName(LastDownloadedModel, url);
                        var temporaryPath = destination + "." + Guid.NewGuid().ToString("N") + ".$$$";
                        labelFileName.Text = url.Split('/').Last();
                        using var partialFile = new TemporaryDownload(temporaryPath);
                        using (var downloadStream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write))
                        {
                            var downloadTask = httpClient.DownloadAsync(url, downloadStream, progressReport,
                                _cancellationTokenSource.Token);

                            if (!await DownloadDialog.WaitAsync(this, downloadTask, _cancellationTokenSource))
                            {
                                return;
                            }
                            CompleteDownload(downloadStream, temporaryPath, destination);
                        }
                    }
                }

                if (LastDownloadedModel.Name == ClassicLegacyAsr.AnimeName) ClassicLegacyAsr.RepairAnimeAlignment(folder);
                LastDownloadedModel.AlreadyDownloaded = File.Exists(MakeDownloadFileName(LastDownloadedModel, LastDownloadedModel.Urls[0]));
                Cursor = Cursors.Default;
                labelPleaseWait.Text = string.Empty;

                if (AutoClose)
                {
                    DialogResult = DialogResult.OK;
                    return;
                }

                buttonDownload.Enabled = true;
                labelPleaseWait.Text = string.Format(LanguageSettings.Current.SettingsFfmpeg.XDownloadOk, "Whisper model");
            }
            catch (Exception exception)
            {
                labelPleaseWait.Text = string.Empty;
                buttonDownload.Enabled = true;
                Cursor = Cursors.Default;
                MessageBox.Show($"Unable to download {currentDownloadUrl}!" + Environment.NewLine + Environment.NewLine +
                                exception.Message + Environment.NewLine + Environment.NewLine + exception.StackTrace);
            }
            finally
            {
                comboBoxModels.Enabled = true;
                _deleteModel.Enabled = LastDownloadedModel.AlreadyDownloaded;
                comboBoxModels.Invalidate();
            }
        }

        private static string MakeDownloadFileName(WhisperModel model, string url)
        {
            var path = WhisperHelper.GetWhisperModel().ModelFolder;
            if (!string.IsNullOrEmpty(model.Folder))
            {
                var parts = model.Folder.Split('/', '\\');
                foreach (var part in parts)
                {
                    path = Path.Combine(path, part);
                }
            }

            if (model.Urls.Length > 1)
            {
                var arr = url.Split('/');
                return Path.Combine(path, arr.Last());
            }

            return Path.Combine(path, model.Name + WhisperHelper.ModelExtension());
        }

        private void buttonCancel_Click(object sender, EventArgs e)
        {
            _cancellationTokenSource.Cancel();
            DialogResult = DialogResult.Cancel;
        }

        private void CompleteDownload(Stream downloadStream, string temporaryPath, string destination)
        {
            var streamLength = downloadStream.Length;
            if (streamLength == 0)
            {
                throw new Exception("No content downloaded - missing file or no internet connection!");
            }

            downloadStream.Flush();
            downloadStream.Close();

            if (streamLength < 50)
            {
                var text = FileUtil.ReadAllTextShared(temporaryPath, Encoding.UTF8);
                if (text.StartsWith("Entry not found", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                if (text.Contains("Invalid username or password."))
                {
                    throw new Exception("Unable to download file - Invalid username or password! (Perhaps file has a new location)");
                }
            }

            if (File.Exists(destination))
            {
                File.Replace(temporaryPath, destination, null);
            }
            else
            {
                File.Move(temporaryPath, destination);
            }
            labelFileName.Text = string.Empty;
        }
    }
}
