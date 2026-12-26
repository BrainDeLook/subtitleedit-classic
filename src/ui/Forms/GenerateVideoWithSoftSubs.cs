using Nikse.SubtitleEdit.Core.BluRaySup;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.ContainerFormats.Matroska;
using Nikse.SubtitleEdit.Core.ContainerFormats.Mp4;
using Nikse.SubtitleEdit.Core.ContainerFormats.Mp4.Boxes;
using Nikse.SubtitleEdit.Core.Interfaces;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Logic;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using MessageBox = Nikse.SubtitleEdit.Forms.SeMsgBox.MessageBox;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class GenerateVideoWithSoftSubs : Form
    {
        private bool _abort;
        private bool _embedding;
        private readonly Subtitle _subtitle;
        private VideoInfo _videoInfo;
        private string _inputVideoFileName;
        private StringBuilder _log;
        private readonly List<VideoPreviewGeneratorSub> _softSubs = new List<VideoPreviewGeneratorSub>();
        private readonly List<VideoPreviewGeneratorSub> _tracksToDelete = new List<VideoPreviewGeneratorSub>();
        private bool _promptFFmpegParameters;
        private readonly List<string> _cleanUpFolders = new List<string>();

        private const int IndexLanguage = 1;
        private const int IndexDefault = 2;
        private const int IndexForced = 3;

        public string VideoFileName { get; private set; }
        public long MillisecondsEncoding { get; private set; }

        public GenerateVideoWithSoftSubs(Subtitle subtitle, string inputVideoFileName, VideoInfo videoInfo)
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            listViewSubtitles.KeyDown += (s, e) =>
            {
                if (e.KeyData != Keys.Enter || listViewSubtitles.SelectedIndices.Count != 1) return;
                e.SuppressKeyPress = true;
                buttonSetLanguage_Click(s, e);
            };
            UiUtil.FixFonts(this);

            _videoInfo = videoInfo;
            _subtitle = new Subtitle(subtitle);
            _inputVideoFileName = inputVideoFileName;

            Text = LanguageSettings.Current.GenerateVideoWithEmbeddedSubs.Title;
            labelInputVideoFile.Text = LanguageSettings.Current.GenerateVideoWithEmbeddedSubs.InputVideoFile;
            labelSubtitles.Text = string.Empty;
            buttonAddSubtitles.Text = LanguageSettings.Current.DvdSubRip.Add;
            ButtonRemoveSubtitles.Text = LanguageSettings.Current.SubStationAlphaStyles.Remove;
            buttonClear.Text = LanguageSettings.Current.SubStationAlphaStyles.RemoveAll;
            ButtonMoveSubUp.Text = LanguageSettings.Current.DvdSubRip.MoveUp;
            ButtonMoveSubDown.Text = LanguageSettings.Current.DvdSubRip.MoveDown;
            buttonToggleForced.Text = LanguageSettings.Current.GenerateVideoWithEmbeddedSubs.ToggleForced;
            buttonSetDefault.Text = LanguageSettings.Current.GenerateVideoWithEmbeddedSubs.ToggleDefault;
            buttonSetLanguage.Text = LanguageSettings.Current.GenerateVideoWithEmbeddedSubs.SetLanguage;
            columnHeader1Type.Text = LanguageSettings.Current.Main.Controls.SubtitleFormat;
            columnHeader2Language.Text = LanguageSettings.Current.GenerateVideoWithEmbeddedSubs.LanguageAndTitle;
            columnHeader3Default.Text = LanguageSettings.Current.GenerateVideoWithEmbeddedSubs.Default;
            columnHeader4Forced.Text = LanguageSettings.Current.ExportPngXml.Forced;
            columnHeader5FileName.Text = LanguageSettings.Current.JoinSubtitles.FileName;
            buttonGenerate.Text = LanguageSettings.Current.Watermark.Generate;
            buttonCancel.Text = LanguageSettings.Current.General.Cancel;
            checkBoxDeleteInputVideoAfterGeneration.Text = LanguageSettings.Current.GenerateVideoWithEmbeddedSubs.DeleteInputVideo;
            addToolStripMenuItem.Text = LanguageSettings.Current.DvdSubRip.Add;
            toolStripMenuItemStorageRemove.Text = LanguageSettings.Current.SubStationAlphaStyles.Remove;
            toolStripMenuItemStorageRemoveAll.Text = LanguageSettings.Current.SubStationAlphaStyles.RemoveAll;
            toolStripMenuItemStorageMoveUp.Text = LanguageSettings.Current.DvdSubRip.MoveUp;
            toolStripMenuItemStorageMoveDown.Text = LanguageSettings.Current.DvdSubRip.MoveDown;
            toggleForcedToolStripMenuItem.Text = LanguageSettings.Current.GenerateVideoWithEmbeddedSubs.ToggleForced;
            toggleDefaultToolStripMenuItem.Text = LanguageSettings.Current.GenerateVideoWithEmbeddedSubs.ToggleDefault;
            setLanguageToolStripMenuItem.Text = LanguageSettings.Current.GenerateVideoWithEmbeddedSubs.SetLanguage;
            viewToolStripMenuItem.Text = LanguageSettings.Current.General.ShowPreview;
            setSuffixToolStripMenuItem.Text = LanguageSettings.Current.GenerateVideoWithEmbeddedSubs.OutputFileNameSettings;
            toolStripMenuItemSuffix2.Text = LanguageSettings.Current.GenerateVideoWithEmbeddedSubs.OutputFileNameSettings;

            promptParameterBeforeGenerateToolStripMenuItem.Text = LanguageSettings.Current.GenerateBlankVideo.GenerateWithFfmpegParametersPrompt;
            labelSubtitles.Text = string.Format(LanguageSettings.Current.GenerateVideoWithEmbeddedSubs.SubtitlesX, 0);
            labelNotSupported.Text = string.Empty;
            labelPleaseWait.Text = string.Empty;

            var addCurrent = new ToolStripMenuItem(Configuration.Settings.General.Language.StartsWith("ru", StringComparison.OrdinalIgnoreCase)
                ? "Добавить субтитры из редактора" : "Add current subtitles")
            {
                Name = "addCurrentSubtitles",
                Enabled = _subtitle.Paragraphs.Count > 0
            };
            addCurrent.Click += (sender, args) => AddCurrentSubtitle();
            contextMenuSubtitles.Items.Insert(1, addCurrent);
            LoadVideo(inputVideoFileName);
            AddCurrentSubtitle();

            checkBoxDeleteInputVideoAfterGeneration.Checked = Configuration.Settings.Tools.GenVideoDeleteInputVideoFile;
            checkBoxDeleteInputVideoAfterGeneration.Left = buttonGenerate.Left - checkBoxDeleteInputVideoAfterGeneration.Width - 10;
        }

        private void AddCurrentSubtitle()
        {
            if (_subtitle != null && _subtitle.Paragraphs.Count > 0)
            {
                var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
                Directory.CreateDirectory(dir);
                _cleanUpFolders.Add(dir);

                var targetFormat = _subtitle.OriginalFormat ?? new SubRip();
                var nameOnly = string.IsNullOrEmpty(_subtitle.FileName)
                    ? "Untitled" + targetFormat.Extension
                    : Path.GetFileName(_subtitle.FileName);

                var fileName = Path.Combine(dir, nameOnly);
                File.WriteAllText(fileName, targetFormat.ToText(_subtitle, string.Empty));
                fileName = GetKnownFileNameOrConvertToSrtOrUtf8(fileName, _subtitle);

                var count = listViewSubtitles.Items.Count;
                AddListViewItem(fileName);

                if (listViewSubtitles.Items.Count > count)
                {
                    listViewSubtitles.SelectedIndices.Clear();
                    listViewSubtitles.Items[count].Selected = true;
                    listViewSubtitles.Items[count].Focused = true;
                    listViewSubtitles.Items[count].EnsureVisible();
                }
            }
        }

        private void LoadVideo(string inputVideoFileName)
        {
            if (string.IsNullOrEmpty(inputVideoFileName) || !File.Exists(inputVideoFileName))
            {
                return;
            }

            var videoInfo = UiUtil.GetVideoInfo(inputVideoFileName);
            if (videoInfo == null || videoInfo.TotalMilliseconds == 0)
            {
                return;
            }

            listViewSubtitles.Items.Clear();
            _softSubs.Clear();
            _tracksToDelete.Clear();
            labelNotSupported.Text = string.Empty;
            textBoxInputFileName.Text = inputVideoFileName;
            buttonGenerate.Enabled = true;
            _inputVideoFileName = inputVideoFileName;
            _videoInfo = videoInfo;

            using (var matroska = new MatroskaFile(inputVideoFileName))
            {
                if (matroska.IsValid)
                {
                    listViewSubtitles.BeginUpdate();
                    foreach (var track in matroska.GetTracks().Where(p => p.IsSubtitle))
                    {
                        AddListViewItem(track);
                    }

                    listViewSubtitles.EndUpdate();
                    return;
                }
            }

            var mp4Parser = new MP4Parser(inputVideoFileName);
            if (mp4Parser.Moov != null && mp4Parser.VideoResolution.X > 0)
            {
                listViewSubtitles.BeginUpdate();
                foreach (var track in mp4Parser.GetSubtitleTracks())
                {
                    AddListViewItem(track);
                }

                listViewSubtitles.EndUpdate();
            }

            _tracksToDelete.Clear();
        }

        private void AddListViewItem(Trak track)
        {
            if (!track.Mdia.IsTextSubtitle && !track.Mdia.IsClosedCaption && !track.Mdia.IsVobSubSubtitle)
            {
                return;
            }

            AddListViewItem(new VideoPreviewGeneratorSub
            {
                Name = track.Mdia.HandlerName,
                Language = track.Mdia.Mdhd.Iso639ThreeLetterCode,
                Format = track.Mdia.HandlerType,
                Title = track.Mdia.HandlerName,
                IsNew = false,
                IsForced = false,
                IsDefault = false,
                Tag = track,
            });
        }

        private void AddListViewItem(VideoPreviewGeneratorSub sub)
        {
            var item = new ListViewItem
            {
                Tag = sub,
                Text = sub.SubtitleFormat ?? sub.Format,
            };

            if (!sub.IsNew)
            {
                sub.SourceSubtitleIndex = _softSubs.Count(s => !s.IsNew);
            }
            _softSubs.Add(sub);

            item.SubItems.Add(GetDisplayLanguage(sub));
            item.SubItems.Add(sub.IsDefault.ToString(CultureInfo.InvariantCulture));
            item.SubItems.Add(sub.IsForced.ToString(CultureInfo.InvariantCulture));
            item.SubItems.Add(sub.IsNew ? sub.FileName : string.Empty);
            listViewSubtitles.Items.Add(item);

            labelSubtitles.Text = string.Format(LanguageSettings.Current.GenerateVideoWithEmbeddedSubs.SubtitlesX, _softSubs.Count - _tracksToDelete.Count);
        }

        private static string GetDisplayLanguage(VideoPreviewGeneratorSub sub)
        {
            if (string.IsNullOrWhiteSpace(sub.Language) && string.IsNullOrWhiteSpace(sub.Title))
            {
                return "Undefined";
            }

            if (!string.IsNullOrWhiteSpace(sub.Language) && !string.IsNullOrWhiteSpace(sub.Title))
            {
                return sub.Language + "/" + sub.Title;
            }

            if (!string.IsNullOrWhiteSpace(sub.Language))
            {
                return sub.Language;
            }

            if (!string.IsNullOrWhiteSpace(sub.Title))
            {
                return sub.Title;
            }

            return string.Empty;
        }

        private void AddListViewItem(MatroskaTrackInfo track)
        {
            AddListViewItem(new VideoPreviewGeneratorSub
            {
                Name = track.CodecId,
                Language = track.Language,
                Title = track.Name,
                IsForced = track.IsForced,
                IsDefault = track.IsDefault,
                Tag = track,
                SubtitleFormat = track.CodecId switch
                {
                    "S_TEXT/UTF8" => "SubRip",
                    "S_TEXT/ASS" or "S_ASS" => "AdvancedSubStationAlpha",
                    "S_TEXT/SSA" or "S_SSA" => "SubStationAlpha",
                    "S_TEXT/WEBVTT" or "S_WEBVTT" => "WebVTT",
                    _ => track.CodecId
                }
            });
        }

        private void AddListViewItem(string fileName)
        {
            if (string.IsNullOrEmpty(fileName) || !File.Exists(fileName))
            {
                return;
            }

            if (fileName.EndsWith(".sup", StringComparison.OrdinalIgnoreCase) &&
                FileUtil.IsBluRaySup(fileName))
            {
                AddListViewItem(new VideoPreviewGeneratorSub
                {
                    Name = Path.GetFileName(fileName),
                    Language = GetLanguageFromFileName(fileName),
                    Format = "S_HDMV/PGS",
                    SubtitleFormat = null,
                    IsNew = true,
                    IsForced = false,
                    IsDefault = false,
                    FileName = fileName,
                });

                return;
            }

            var subtitle = Subtitle.Parse(fileName);
            if (subtitle == null || subtitle.Paragraphs.Count == 0)
            {
                return;
            }

            fileName = GetKnownFileNameOrConvertToSrtOrUtf8(fileName, subtitle);
            if (fileName != subtitle.FileName)
            {
                subtitle = Subtitle.Parse(fileName);
            }

            var language = string.Empty;
            var title = string.Empty;
            var twoLetterCode = LanguageAutoDetect.AutoDetectGoogleLanguage(subtitle);
            if (twoLetterCode != null && twoLetterCode.Length == 2)
            {
                var iso = Iso639Dash2LanguageCode.List.FirstOrDefault(p => p.TwoLetterCode == twoLetterCode);
                if (iso != null)
                {
                    language = iso.ThreeLetterCode;
                    title = iso.EnglishName;
                }
            }

            AddListViewItem(new VideoPreviewGeneratorSub
            {
                Name = Path.GetFileName(fileName),
                Language = language,
                Title = title,
                Format = subtitle.OriginalFormat.FriendlyName,
                SubtitleFormat = subtitle.OriginalFormat.GetType().Name,
                IsNew = true,
                IsForced = false,
                IsDefault = false,
                FileName = fileName,
            });
        }

        private static string GetLanguageFromFileName(string fileName)
        {
            var defaultLanguage = "eng";

            if (string.IsNullOrEmpty(fileName))
            {
                return defaultLanguage;
            }

            var fileNameNoExt = Path.GetFileNameWithoutExtension(fileName);
            var split = fileNameNoExt.Split('.', '_', '_');
            var last = split.LastOrDefault();

            if (last == null)
            {
                return defaultLanguage;
            }

            if (last.Length == 3)
            {
                return last;
            }

            if (last.Length == 2)
            {
                var threeLetterCode = Iso639Dash2LanguageCode.GetThreeLetterCodeFromTwoLetterCode(last);
                if (threeLetterCode.Length == 3)
                {
                    return threeLetterCode;
                }
            }

            return defaultLanguage;
        }

        private string GetKnownFileNameOrConvertToSrtOrUtf8(string fileName, Subtitle subtitle)
        {
            SubtitleFormat targetFormat = new SubRip();

            if (subtitle.OriginalFormat != null && (
                subtitle.OriginalFormat.Name == new SubRip().Name ||
                subtitle.OriginalFormat.Name == new AdvancedSubStationAlpha().Name ||
                subtitle.OriginalFormat.Name == new SubStationAlpha().Name ||
                subtitle.OriginalFormat.Name == new WebVTT().Name ||
                subtitle.OriginalFormat.Name == new WebVTTFileWithLineNumber().Name))
            {
                if (subtitle.OriginalEncoding?.EncodingName == Encoding.UTF8.EncodingName)
                {
                    return fileName;
                }

                targetFormat = subtitle.OriginalFormat;
            }

            var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
            Directory.CreateDirectory(dir);
            _cleanUpFolders.Add(dir);

            var nameOnly = string.IsNullOrEmpty(subtitle.FileName)
                ? "Untitled"
                : Path.GetFileNameWithoutExtension(subtitle.FileName);

            fileName = Path.Combine(dir, nameOnly.Trim() + targetFormat.Extension);
            File.WriteAllText(fileName, targetFormat.ToText(subtitle, string.Empty));
            return fileName;
        }

        private void buttonCancel_Click(object sender, EventArgs e)
        {
            _abort = true;
            if (buttonGenerate.Enabled)
            {
                DialogResult = DialogResult.Cancel;
            }
        }

        private void OutputHandler(object sendingProcess, DataReceivedEventArgs outLine)
        {
            if (string.IsNullOrWhiteSpace(outLine.Data))
            {
                return;
            }

            lock (_log) _log.AppendLine(outLine.Data);
        }

        private void buttonGenerate_Click(object sender, EventArgs e)
        {
            if (_softSubs.Count == _tracksToDelete.Count)
            {
                var res = MessageBox.Show("Generate video without any embedded subs?", "", MessageBoxButtons.YesNoCancel);
                if (res != DialogResult.Yes)
                {
                    return;
                }
            }

            _log = new StringBuilder();
            buttonGenerate.Enabled = false;

            using (var saveDialog = new SaveFileDialog
            {
                FileName = SuggestNewVideoFileName(),
                Filter = GetTargetVideoFilter(),
                AddExtension = true
            })
            {
                if (saveDialog.ShowDialog(this) != DialogResult.OK)
                {
                    buttonGenerate.Enabled = true;
                    return;
                }

                VideoFileName = saveDialog.FileName;
            }

            if (VideoFileName.Equals(_inputVideoFileName, StringComparison.OrdinalIgnoreCase))
            {
                buttonGenerate.Enabled = true;
                MessageBox.Show(this, "Input video file name and output file name cannot be the same.", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            var isMp4 = VideoFileName.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase);
            var isWebm = VideoFileName.EndsWith(".webm", StringComparison.OrdinalIgnoreCase);
            var unsupported = _softSubs.FirstOrDefault(p => !_tracksToDelete.Contains(p) &&
                (p.SubtitleFormat ?? p.Format) is "S_HDMV/PGS" or "S_VOBSUB" or "S_DVBSUB" or "S_HDMV/TEXTST");
            if ((isMp4 || isWebm) && unsupported != null)
            {
                MessageBox.Show(this, $"Cannot embed {unsupported.SubtitleFormat ?? unsupported.Format} in {Path.GetExtension(VideoFileName)}", Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                buttonGenerate.Enabled = true;
                return;
            }

            _log = new StringBuilder();
            _log.AppendLine("Target file name: " + VideoFileName);
            _embedding = true;
            _abort = false;
            groupBoxSettings.Enabled = false;
            buttonCancel.DialogResult = DialogResult.None;
            var stopWatch = Stopwatch.StartNew();
            try
            {
                if (!RunEmbedding())
                {
                    if (_abort)
                    {
                        DialogResult = DialogResult.Cancel;
                        return;
                    }

                    SeLogger.Error(Environment.NewLine + "Generate embedded video failed: " + Environment.NewLine + _log);
                    MessageBox.Show(this, ClassicLocalization.Text("Не удалось создать видео. Журнал ошибок", "Could not generate video. Error log") +
                        Environment.NewLine + SeLogger.ErrorFile, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.ComponentModel.Win32Exception)
            {
                MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            finally
            {
                MillisecondsEncoding = stopWatch.ElapsedMilliseconds;
                _embedding = false;
                groupBoxSettings.Enabled = true;
                buttonGenerate.Enabled = true;
                buttonCancel.DialogResult = DialogResult.Cancel;
            }

            if (checkBoxDeleteInputVideoAfterGeneration.Checked && File.Exists(_inputVideoFileName))
            {
                try
                {
                    File.Delete(_inputVideoFileName);
                }
                catch
                {
                    MessageBox.Show(this,$"Cannot delete input video file {_inputVideoFileName} - probably in use!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }

            DialogResult = DialogResult.OK;
        }

        private static string GetTargetVideoFilter()
        {
            if (Configuration.Settings.Tools.GenVideoEmbedOutputExt == ".mp4")
            {
                return "MP4|*.mp4|Matroska|*.mkv|WebM|*.webm";
            }

            if (Configuration.Settings.Tools.GenVideoEmbedOutputExt == ".webm")
            {
                return "WebM|*.webm|Matroska|*.mkv|MP4|*.mp4";
            }

            return "Matroska|*.mkv|WebM|*.webm|MP4|*.mp4";
        }

        private string SuggestNewVideoFileName()
        {
            var settings = Configuration.Settings.Tools;
            var extension = settings.GenVideoEmbedOutputExt is ".mp4" or ".webm" ? settings.GenVideoEmbedOutputExt : ".mkv";
            if (settings.GenVideoShareOutputSuffix)
            {
                return ClassicBurnIn.SuggestSharedOutputFileName(_inputVideoFileName, extension);
            }

            var stem = Path.GetFileNameWithoutExtension(_inputVideoFileName);
            var suffix = settings.GenVideoEmbedOutputSuffix?.Trim();
            var remove = (settings.GenVideoEmbedOutputReplace ?? string.Empty).SplitToLines()
                .Concat(new[] { suffix }).Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim()).OrderByDescending(s => s.Length);
            foreach (var ending in remove)
            {
                var index = stem.Length - ending.Length;
                if (index > 1 && "._-".Contains(stem[index - 1]) && stem.EndsWith(ending, StringComparison.OrdinalIgnoreCase))
                {
                    stem = stem.Substring(0, index - 1);
                }
            }

            if (!string.IsNullOrEmpty(suffix))
            {
                stem = stem.TrimEnd('_', '-', '.') + "-" + suffix;
            }

            var directory = Path.GetDirectoryName(Path.GetFullPath(_inputVideoFileName));
            var candidate = Path.Combine(directory, stem + extension);
            for (var number = 2; File.Exists(candidate); number++)
            {
                candidate = Path.Combine(directory, $"{stem}_{number}{extension}");
            }

            return candidate;
        }

        private bool RunEmbedding()
        {
            using var taskbarWork=new ClassicTaskbarWork(this);
            using var preventSleep=ClassicPowerRequest.Acquire("Processing subtitles and media");
            var temporary = Path.Combine(Path.GetDirectoryName(VideoFileName), ".se-" + Guid.NewGuid().ToString("N") + Path.GetExtension(VideoFileName));
            using var process = GetFfmpegProcess(_inputVideoFileName, temporary);
            _log.AppendLine("ffmpeg arguments: " + process.StartInfo.Arguments);
            if (!CheckForPromptParameters(process))
            {
                _abort = true;
                return false;
            }

            try
            {
                labelNotSupported.Text = string.Empty;
                labelPleaseWait.Text = LanguageSettings.Current.General.PleaseWait;
                Cursor = Cursors.WaitCursor;
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                while (!process.HasExited)
                {
                    Application.DoEvents();
                    WindowsHelper.PreventStandBy();
                    System.Threading.Thread.Sleep(100);
                    if (_abort && !process.HasExited)
                    {
                        process.Kill();
                        break;
                    }
                }

                process.WaitForExit();
                if (_abort || process.ExitCode != 0 || !File.Exists(temporary)) return false;
                var size = new FileInfo(temporary).Length;
                if (size == 0 || (new FileInfo(_inputVideoFileName).Length > 5_000_000 && size < 9_000)) return false;
                if (File.Exists(VideoFileName))
                    File.Replace(temporary, VideoFileName, null);
                else
                    File.Move(temporary, VideoFileName);
                return true;
            }
            finally
            {
                Cursor = Cursors.Default;
                labelPleaseWait.Text = string.Empty;
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }

        private bool CheckForPromptParameters(Process process)
        {
            if (!_promptFFmpegParameters)
            {
                return true;
            }

            using (var form = new GenerateVideoFFmpegPrompt(Text, process.StartInfo.Arguments))
            {
                if (form.ShowDialog(this) != DialogResult.OK)
                {
                    return false;
                }

                _log.AppendLine("ffmpeg arguments custom: " + process.StartInfo.Arguments);
                process.StartInfo.Arguments = form.Parameters;
            }

            return true;
        }

        private Process GetFfmpegProcess(string inputVideoFileName, string outputVideoFileName)
        {
            return VideoPreviewGenerator.GenerateSoftCodedVideoFile(
                inputVideoFileName,
                _softSubs,
                _tracksToDelete,
                outputVideoFileName,
                OutputHandler);
        }

        private void GenerateVideoWithSoftSubs_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F2)
            {
                if (textBoxLog.Visible)
                {
                    textBoxLog.Visible = false;
                }
                else
                {
                    textBoxLog.Visible = true;
                    textBoxLog.ScrollBars = ScrollBars.Both;
                    textBoxLog.BringToFront();
                    textBoxLog.Dock = DockStyle.Fill;

                    if (_log == null)
                    {
                        var log = new StringBuilder();
                        log.AppendLine("Video info width: " + _videoInfo.Width);
                        log.AppendLine("Video info width: " + _videoInfo.Height);
                        log.AppendLine("Video info total frames: " + _videoInfo.TotalFrames);
                        log.AppendLine("Video info total seconds: " + _videoInfo.TotalSeconds);
                        log.AppendLine();
                        log.AppendLine("MP4: ffmpeg " + GetFfmpegProcess(_inputVideoFileName, "output.mp4").StartInfo.Arguments);
                        log.AppendLine();
                        log.AppendLine("MKV: ffmpeg " + GetFfmpegProcess(_inputVideoFileName, "output.mkv").StartInfo.Arguments);
                        textBoxLog.Text = log.ToString();
                    }
                    else
                    {
                        textBoxLog.Text = _log.ToString();
                    }
                }
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                _abort = true;
                if (!_embedding) DialogResult = DialogResult.Cancel;
                e.SuppressKeyPress = true;
            }
        }

        private void GenerateVideoWithHardSubs_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (_embedding)
            {
                _abort = true;
                e.Cancel = true;
                return;
            }
            if (!string.IsNullOrEmpty(VideoFileName))
            {
                Configuration.Settings.Tools.GenVideoEmbedOutputExt = Path.GetExtension(VideoFileName).ToLowerInvariant();
            }

            Configuration.Settings.Tools.GenVideoDeleteInputVideoFile = checkBoxDeleteInputVideoAfterGeneration.Checked;

            foreach (var cleanUpFolder in _cleanUpFolders)
            {
                try
                {
                    Directory.Delete(cleanUpFolder, true);
                }
                catch
                {
                    // ignore
                }
            }
        }

        private void GenerateVideoWithHardSubs_Shown(object sender, EventArgs e)
        {
            listViewSubtitles.AutoSizeLastColumn();
            listViewSubtitles_SelectedIndexChanged(null, null);

            if (!File.Exists(_inputVideoFileName))
            {
                buttonGenerate.Enabled = false;
            }
            else
            {
                buttonGenerate.Focus();
            }

            UiUtil.FixFonts(groupBoxSettings, 2000);
        }

        private void buttonOpenVideoFile_Click(object sender, EventArgs e)
        {
            using (var openFileDialog1 = new OpenFileDialog())
            {
                openFileDialog1.Title = LanguageSettings.Current.General.OpenVideoFile;
                openFileDialog1.FileName = string.Empty;
                openFileDialog1.Filter = UiUtil.GetVideoFileFilter(false);
                openFileDialog1.FileName = string.Empty;
                if (openFileDialog1.ShowDialog() != DialogResult.OK)
                {
                    return;
                }

                LoadVideo(openFileDialog1.FileName);
            }

            listViewSubtitles_SelectedIndexChanged(null, null);
        }

        private void buttonAddSubtitles_Click(object sender, EventArgs e)
        {
            using (var openFileDialog1 = new OpenFileDialog())
            {
                openFileDialog1.Title = LanguageSettings.Current.General.OpenSubtitle;
                openFileDialog1.FileName = string.Empty;
                openFileDialog1.Filter = GetOpenSubtitleDialogFilter();
                openFileDialog1.FileName = string.Empty;
                openFileDialog1.Multiselect = true;
                if (openFileDialog1.ShowDialog() != DialogResult.OK)
                {
                    return;
                }

                foreach (var fileName in openFileDialog1.FileNames)
                {
                    AddListViewItem(fileName);
                }
            }

            listViewSubtitles_SelectedIndexChanged(null, null);
        }

        private static string GetOpenSubtitleDialogFilter()
        {
            var sb = new StringBuilder();
            sb.Append(LanguageSettings.Current.General.SubtitleFiles + "|");
            foreach (var s in SubtitleFormat.AllSubtitleFormats.Concat(SubtitleFormat.GetTextOtherFormats()))
            {
                UiUtil.AddExtension(sb, s.Extension);
                foreach (var ext in s.AlternateExtensions)
                {
                    UiUtil.AddExtension(sb, ext);
                }
            }

            UiUtil.AddExtension(sb, new Pac().Extension);
            UiUtil.AddExtension(sb, new Cavena890().Extension);
            UiUtil.AddExtension(sb, new Spt().Extension);
            UiUtil.AddExtension(sb, new Sptx().Extension);
            UiUtil.AddExtension(sb, new Wsb().Extension);
            UiUtil.AddExtension(sb, new CheetahCaption().Extension);
            UiUtil.AddExtension(sb, ".chk");
            UiUtil.AddExtension(sb, new CaptionsInc().Extension);
            UiUtil.AddExtension(sb, new Ultech130().Extension);
            UiUtil.AddExtension(sb, new ELRStudioClosedCaption().Extension);
            UiUtil.AddExtension(sb, ".uld"); // Ultech drop frame
            UiUtil.AddExtension(sb, new SonicScenaristBitmaps().Extension);
            UiUtil.AddExtension(sb, ".mks");
            UiUtil.AddExtension(sb, ".mxf");
            UiUtil.AddExtension(sb, ".sup");
            UiUtil.AddExtension(sb, new FinalDraftTemplate2().Extension);
            UiUtil.AddExtension(sb, new Ayato().Extension);
            UiUtil.AddExtension(sb, new PacUnicode().Extension);
            UiUtil.AddExtension(sb, new WinCaps32().Extension);
            UiUtil.AddExtension(sb, new IsmtDfxp().Extension);
            UiUtil.AddExtension(sb, new PlayCaptionsFreeEditor().Extension);
            UiUtil.AddExtension(sb, ".cdg"); // karaoke
            UiUtil.AddExtension(sb, ".pns"); // karaoke

            sb.Append('|');
            sb.Append(LanguageSettings.Current.General.AllFiles);
            sb.Append("|*.*");
            return sb.ToString();
        }

        private void listViewSubtitles_DragEnter(object sender, DragEventArgs e)
        {
            if (!_embedding && e.Data.GetDataPresent(DataFormats.FileDrop, false))
            {
                e.Effect = DragDropEffects.Copy;
            }
        }

        private void listViewSubtitles_DragDrop(object sender, DragEventArgs e)
        {
            if (_embedding || !(e.Data.GetData(DataFormats.FileDrop) is string[] fileNames)) return;
            var video = fileNames.FirstOrDefault(path => File.Exists(path) &&
                new[] { ".mkv", ".mp4", ".m4v", ".webm", ".mov" }.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase));
            if (video != null)
            {
                LoadVideo(video);
                listViewSubtitles_SelectedIndexChanged(null, null);
            }

            foreach (var fileName in fileNames)
            {
                if (fileName != video && !FileUtil.IsDirectory(fileName))
                {
                    AddListViewItem(fileName);
                }
            }
        }

        private void ButtonRemoveSubtitles_Click(object sender, EventArgs e)
        {
            foreach (ListViewItem item in listViewSubtitles.SelectedItems)
            {
                var track = (VideoPreviewGeneratorSub)item.Tag;
                MarkDeleted(item, !_tracksToDelete.Contains(track));
            }
        }

        private void MarkDeleted(ListViewItem item, bool deleted)
        {
            var track = (VideoPreviewGeneratorSub)item.Tag;
            _tracksToDelete.Remove(track);
            if (deleted)
            {
                _tracksToDelete.Add(track);
            }

            item.Text = (deleted ? "✕ " : "") + (track.SubtitleFormat ?? track.Format);
            item.ForeColor = deleted ? System.Drawing.SystemColors.GrayText : listViewSubtitles.ForeColor;
            labelSubtitles.Text = string.Format(LanguageSettings.Current.GenerateVideoWithEmbeddedSubs.SubtitlesX, _softSubs.Count - _tracksToDelete.Count);
        }

        private void buttonClear_Click(object sender, EventArgs e)
        {
            foreach (ListViewItem item in listViewSubtitles.Items)
            {
                MarkDeleted(item, true);
            }
        }

        private void ButtonMoveSubUp_Click(object sender, EventArgs e)
        {
            ClassicStyleTransfer.MoveRows(listViewSubtitles, _softSubs, "up");
        }

        private void ButtonMoveSubDown_Click(object sender, EventArgs e)
        {
            ClassicStyleTransfer.MoveRows(listViewSubtitles, _softSubs, "down");
        }

        private void GenerateVideoWithSoftSubs_ResizeEnd(object sender, EventArgs e)
        {
            listViewSubtitles.AutoSizeLastColumn();
        }

        private void buttonToggleForced_Click(object sender, EventArgs e)
        {
            if (listViewSubtitles.SelectedIndices.Count < 1)
            {
                return;
            }

            foreach (int index in listViewSubtitles.SelectedIndices)
            {
                _softSubs[index].IsForced = !_softSubs[index].IsForced;
                listViewSubtitles.Items[index].SubItems[IndexForced].Text = _softSubs[index].IsForced.ToString(CultureInfo.InvariantCulture);
            }
        }

        private void buttonSetDefault_Click(object sender, EventArgs e)
        {
            if (listViewSubtitles.SelectedIndices.Count != 1)
            {
                return;
            }

            var selectedIndex = listViewSubtitles.SelectedItems[0].Index;
            SetDefaultTrack(selectedIndex, !_softSubs[selectedIndex].IsDefault);
        }

        private void SetDefaultTrack(int selectedIndex, bool value)
        {
            for (var index = 0; index < _softSubs.Count; index++)
            {
                if (index != selectedIndex && !value) continue;
                _softSubs[index].IsDefault = index == selectedIndex && value;
                listViewSubtitles.Items[index].SubItems[IndexDefault].Text = _softSubs[index].IsDefault.ToString(CultureInfo.InvariantCulture);
            }
        }

        private void toggleDefaultToolStripMenuItem_DropDownOpening(object sender, EventArgs e)
        {
            toggleDefaultToolStripMenuItem.Visible = listViewSubtitles.SelectedIndices.Count == 1;
        }

        private void buttonSetLanguage_Click(object sender, EventArgs e)
        {
            if (listViewSubtitles.SelectedIndices.Count < 1)
            {
                return;
            }

            var first = _softSubs[listViewSubtitles.SelectedIndices[0]];

            using var dialog = new GenerateVideoWithSoftSubsLanguage(first.Language, first.Title);
            var single = listViewSubtitles.SelectedIndices.Count == 1;
            if (single) dialog.ShowFlags(first.IsDefault, first.IsForced);
            if (dialog.ShowDialog(this) != DialogResult.OK) return;

            var result = dialog.Result;
            foreach (int index in listViewSubtitles.SelectedIndices)
            {
                var track = _softSubs[index];
                track.Language = result.ThreeLetterLanguageCode;
                track.Title = result.Title;
                listViewSubtitles.Items[index].SubItems[IndexLanguage].Text = GetDisplayLanguage(track);
                if (!single) continue;
                track.IsForced = dialog.IsForced;
                listViewSubtitles.Items[index].SubItems[IndexForced].Text = track.IsForced.ToString(CultureInfo.InvariantCulture);
                SetDefaultTrack(index, dialog.IsDefault);
            }
        }

        private void listViewSubtitles_SelectedIndexChanged(object sender, EventArgs e)
        {
            var count = listViewSubtitles.SelectedItems.Count;

            ButtonRemoveSubtitles.Enabled = count > 0;
            buttonClear.Enabled = listViewSubtitles.Items.Count > 0;
            var index = count == 1 ? listViewSubtitles.SelectedIndices[0] : -1;
            ButtonMoveSubUp.Enabled = index > 0;
            ButtonMoveSubDown.Enabled = index >= 0 && index < listViewSubtitles.Items.Count - 1;
            buttonToggleForced.Enabled = count > 0;
            buttonSetDefault.Enabled = count == 1;
            buttonSetLanguage.Enabled = count > 0;
        }

        private void viewToolStripMenuItem_Click(object sender, EventArgs e)
        {
            var selected = listViewSubtitles.SelectedItems;
            if (selected.Count != 1)
            {
                return;
            }

            var softSub = _softSubs[selected[0].Index];
            using var preview = CreateTrackPreview(softSub);
            if (preview == null)
            {
                MessageBox.Show(this, LanguageSettings.Current.Main.NoSubtitlesFound, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            preview.ShowDialog(this);
        }

        private SubtitleViewer CreateTrackPreview(VideoPreviewGeneratorSub track)
        {
            var path = track.IsNew ? track.FileName : _inputVideoFileName;
            if (!File.Exists(path)) return null;

            Subtitle subtitle = null;
            List<IBinaryParagraphWithPosition> images = null;
            if (track.Tag is MatroskaTrackInfo mkvTrack)
            {
                using var mkv = new MatroskaFile(path);
                if (!mkv.IsValid) return null;
                if (mkvTrack.CodecId == "S_HDMV/PGS")
                {
                    images = new List<IBinaryParagraphWithPosition>(BluRaySupParser.ParseBluRaySupFromMatroska(mkvTrack, mkv));
                }
                else if (mkvTrack.CodecId != "S_VOBSUB" && mkvTrack.CodecId != "S_DVBSUB")
                {
                    var blocks = mkv.GetSubtitle(mkvTrack.TrackNumber, null);
                    subtitle = new Subtitle();
                    subtitle.OriginalFormat = Utilities.LoadMatroskaTextSubtitle(mkvTrack, mkv, blocks, subtitle) ?? new SubRip();
                    if (mkvTrack.CodecId == "S_HDMV/TEXTST") Utilities.ParseMatroskaTextSt(mkvTrack, blocks, subtitle);
                }
            }
            else if (track.Tag is Trak mp4 && !mp4.Mdia.IsVobSubSubtitle)
            {
                subtitle = new Subtitle { OriginalFormat = new SubRip() };
                subtitle.Paragraphs.AddRange(mp4.Mdia.Minf.Stbl.GetParagraphs());
                subtitle.Renumber();
            }
            else if (track.IsNew && path.EndsWith(".sup", StringComparison.OrdinalIgnoreCase))
            {
                images = new List<IBinaryParagraphWithPosition>(BluRaySupParser.ParseBluRaySup(path, new StringBuilder()));
            }
            else if (track.IsNew)
            {
                subtitle = Subtitle.Parse(path);
            }

            if (!(subtitle?.Paragraphs.Count > 0) && !(images?.Count > 0)) return null;
            return new SubtitleViewer(path, subtitle, images);
        }

        private void listViewSubtitles_MouseDoubleClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || listViewSubtitles.GetItemAt(e.X, e.Y) == null) return;
            if (ModifierKeys == Keys.Control) viewToolStripMenuItem_Click(sender, e);
            else buttonSetLanguage_Click(sender, e);
        }

        private void promptParameterBeforeGenerateToolStripMenuItem_Click(object sender, EventArgs e)
        {
            _promptFFmpegParameters = true;
            buttonGenerate_Click(null, null);
        }

        private void toolStripMenuItemStorageRemoveAll_Click(object sender, EventArgs e)
        {
            buttonClear_Click(null, null);
        }

        private void setSuffixToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (Configuration.Settings.Tools.GenVideoShareOutputSuffix)
            {
                using var shared = new GenerateVideoWithHardSubsOutFile();
                shared.ShowDialog(this);
                return;
            }

            using (var form = new GenerateVideoWithSoftSubsOutFileName(Configuration.Settings.Tools.GenVideoEmbedOutputSuffix, Configuration.Settings.Tools.GenVideoEmbedOutputReplace))
            {
                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    Configuration.Settings.Tools.GenVideoEmbedOutputSuffix = form.Suffix;
                    Configuration.Settings.Tools.GenVideoEmbedOutputReplace = form.ReplaceList;
                }
            }
        }
    }
}
