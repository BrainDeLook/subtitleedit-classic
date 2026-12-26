using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Logic;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using System.Threading;
using Nikse.SubtitleEdit.Logic.SpeechToText;

namespace Nikse.SubtitleEdit.Forms
{
    public sealed partial class AudioClipsGet : Form
    {
        public class AudioClip
        {
            public double SourceStartSeconds { get; set; }
            public string AudioFileName { get; set; }
            public Paragraph Paragraph { get; set; }
        }

        private CancellationTokenSource _operation;
        private readonly List<Paragraph> _paragraphs;
        public List<AudioClip> AudioClips { get; set; }
        private readonly string _videoFileName;
        private readonly int _audioTrackNumber;

        public AudioClipsGet(List<Paragraph> paragraphs, string videoFileName, int audioTrackNumber)
        {
            UiUtil.PreInitialize(this);
            InitializeComponent();
            UiUtil.FixFonts(this);

            _paragraphs = paragraphs;
            _videoFileName = videoFileName;
            _audioTrackNumber = audioTrackNumber;
            Text = LanguageSettings.Current.AddWaveformBatch.ExtractingAudio;
            FormClosing += (sender, e) =>
            {
                if (_operation == null) return;
                _operation.Cancel();
                e.Cancel = true;
            };
        }

        private async void AudioClipsGet_Shown(object sender, EventArgs e)
        {
            progressBar1.Maximum = _paragraphs.Count;
            progressBar1.Value = 0;
            var targetFolder = Path.Combine(Path.GetTempPath(), "se-asr-clips-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(targetFolder);
            AudioClips = new List<AudioClip>();
            _operation = new CancellationTokenSource();
            var result = DialogResult.Cancel;
            try
            {
                var useCenterChannelOnly = Configuration.Settings.General.FFmpegUseCenterChannelOnly &&
                    FfmpegMediaInfo.Parse(_videoFileName).HasFrontCenterAudio(_audioTrackNumber);
                var factor = Configuration.Settings.General.CurrentVideoIsSmpte ? 1.001 : 1.0;
                var timeline = MediaTimeline.ForFile(_videoFileName);
                for (var index = 0; index < _paragraphs.Count; index++)
                {
                    _operation.Token.ThrowIfCancellationRequested();
                    var item = _paragraphs[index];
                    var targetFile = Path.Combine(targetFolder, index + "_" + MakeTimeCodeFileName(item));
                    var range = timeline.ToFfmpegRange(item.StartTime.TotalSeconds * factor, item.DurationTotalSeconds * factor);
                    if (range.DurationSeconds <= 0) throw new InvalidDataException("The selected cue precedes the first media frame.");
                    var filter = useCenterChannelOnly ? "pan=mono|c0=FC,volume=1.75" : "volume=1.75";
                    var args = "-nostdin -y -v error -ss " + range.StartSeconds.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) +
                        " -t " + range.DurationSeconds.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) +
                        " -i " + ClassicSpeechRunner.Quote(_videoFileName) + " -map 0:a:" + Math.Max(0, _audioTrackNumber) +
                        " -vn -ar 16000 -ac 1 -c:a pcm_s16le -af " + ClassicSpeechRunner.Quote(filter) + " " + ClassicSpeechRunner.Quote(targetFile);
                    var executable = Configuration.IsRunningOnWindows ? Configuration.Settings.General.FFmpegLocation : "ffmpeg";
                    await ClassicSpeechRunner.RunProcessAsync(new ProcessStartInfo(executable, args), _operation.Token, null);
                    if (!File.Exists(targetFile) || new FileInfo(targetFile).Length <= 44)
                        throw new InvalidDataException("FFmpeg did not produce a usable audio clip.");
                    AudioClips.Add(new AudioClip { Paragraph = item, SourceStartSeconds = timeline.ToPlayer(range.StartSeconds)/factor, AudioFileName = targetFile });
                    progressBar1.Value = index + 1;
                    UpdateStatus($"{index + 1} / {_paragraphs.Count}");
                }
                result = DialogResult.OK;
                UpdateStatus(LanguageSettings.Current.AddWaveformBatch.Done);
            }
            catch (OperationCanceledException) { }
            catch (Exception error)
            {
                MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _operation.Dispose();
                _operation = null;
                if (result != DialogResult.OK)
                {
                    // This folder belongs exclusively to this extraction operation.
                    Directory.Delete(targetFolder, true);
                    AudioClips = null;
                }
                DialogResult = result;
            }
        }

        private static string MakeTimeCodeFileName(Paragraph item)
        {
            //0_00_01_042__0_00_03_919_010.wav
            return
                item.StartTime.ToDisplayString().Replace('.', '_').Replace(':', '_').Replace(',', '_') +
                "__" +
                item.EndTime.ToDisplayString().Replace('.', '_').Replace(':', '_').Replace(',', '_') +
                ".wav";
        }

        private void UpdateStatus(string status)
        {
            labelProgress.Text = status;
            Refresh();
        }
    }
}
