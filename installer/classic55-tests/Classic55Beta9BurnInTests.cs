using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using System.Drawing;
using Nikse.SubtitleEdit.Core.BluRaySup;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Logic;

namespace Classic54Tests
{
    public sealed class Classic55Beta9BurnInTests
    {
        [Theory]
        [InlineData(".mp4", "opus", "aac")]
        [InlineData(".MP4", "wmav2, 48000 Hz", "aac")]
        [InlineData(".mp4", "eac3, 48000 Hz", "copy")]
        [InlineData(".mov", "pcm_s24le, 48000 Hz", "copy")]
        [InlineData(".mov", "flac, 48000 Hz", "aac")]
        [InlineData(".ts", "vorbis, 48000 Hz", "aac")]
        [InlineData(".ts", "dts, 48000 Hz", "copy")]
        [InlineData(".mkv", "opus", "copy")]
        [InlineData(".mp4", "", "copy")]
        public void AudioCopyUsesPlayableContainerPolicy(string container, string codec, string encoder)
            => Assert.Equal(encoder, ClassicBurnIn.EffectiveAudioEncoder(container, "copy", new[] { codec }));

        [Fact]
        public void EverySelectedSourceMustBeCopyCompatible()
        {
            Assert.Equal("aac", ClassicBurnIn.EffectiveAudioEncoder(".mp4", "copy", new[] { "aac", "opus" }));
            Assert.Equal("copy", ClassicBurnIn.EffectiveAudioEncoder(".mp4", "copy", new[] { "aac" }));
            Assert.Equal("libopus", ClassicBurnIn.EffectiveAudioEncoder(".webm", "copy", new[] { "aac" }));
        }

        [Fact]
        public void SharedVideoSuffixPreservesTheInputAndExistingOutputs()
        {
            var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var settings = Configuration.Settings.Tools;
            var saved = (settings.GenVideoUseOutputFolder, settings.GenVideoOutputFolder, settings.GenVideoOutputFileSuffix);
            try
            {
                var source = Path.Combine(folder, "sample.mkv");
                File.WriteAllText(source, "source");
                settings.GenVideoUseOutputFolder = false;
                settings.GenVideoOutputFileSuffix = string.Empty;
                Assert.Equal(Path.Combine(folder, "sample_2.mkv"), ClassicBurnIn.SuggestSharedOutputFileName(source, ".mkv"));

                var exports = Directory.CreateDirectory(Path.Combine(folder, "exports")).FullName;
                File.WriteAllText(Path.Combine(exports, "sample_cut.mkv"), "existing output");
                settings.GenVideoUseOutputFolder = true;
                settings.GenVideoOutputFolder = exports;
                settings.GenVideoOutputFileSuffix = "_cut";
                Assert.Equal(Path.Combine(exports, "sample_cut_2.mkv"), ClassicBurnIn.SuggestSharedOutputFileName(source, ".mkv"));
                Assert.Equal(Path.Combine(exports, "sample_cut.mp4"), ClassicBurnIn.SuggestSharedOutputFileName(source, ".mp4"));
            }
            finally
            {
                (settings.GenVideoUseOutputFolder, settings.GenVideoOutputFolder, settings.GenVideoOutputFileSuffix) = saved;
                Directory.Delete(folder, recursive: true);
            }
        }

        [Fact]
        public void TemporaryAssQuantizationKeepsShortCuesAndSharedOriginals()
        {
            var original = new Paragraph("short", 6611, 6619);
            var subtitle = new Subtitle(); subtitle.Paragraphs.Add(original);
            subtitle.Paragraphs.Add(new Paragraph("zero", 6700, 6700));
            subtitle.Paragraphs.Add(new Paragraph("backwards", 6800, 6799));
            PreviewSubtitleTiming.Normalize(subtitle);
            Assert.Single(subtitle.Paragraphs);
            Assert.Equal(6610.0, subtitle.Paragraphs[0].StartTime.TotalMilliseconds);
            Assert.Equal(6620.0, subtitle.Paragraphs[0].EndTime.TotalMilliseconds);
            Assert.Equal(6611.0, original.StartTime.TotalMilliseconds);
            Assert.Equal(6619.0, original.EndTime.TotalMilliseconds);
            Assert.Equal(original.Id, subtitle.Paragraphs[0].Id);
        }

        [Fact]
        public void TemporaryAssOffsetsCutsAndSmpteConvertExactlyOnceAndKeepSentinel()
        {
            var subtitle = new Subtitle();
            subtitle.Paragraphs.Add(new Paragraph("before", 300, 900));
            subtitle.Paragraphs.Add(new Paragraph("crossing", 900, 1021));
            subtitle.Paragraphs.Add(new Paragraph("inside", 1167, 1501));
            subtitle.Paragraphs.Add(new Paragraph("after", 1600, 1900));
            subtitle.Paragraphs.Add(new Paragraph("untimed end", 1200, TimeCode.MaxTimeTotalMilliseconds));
            PreviewSubtitleTiming.Normalize(subtitle, 1000, 1.001, 1550);
            Assert.Equal(3, subtitle.Paragraphs.Count);
            Assert.Equal(0.0, subtitle.Paragraphs[0].StartTime.TotalMilliseconds);
            Assert.Equal(30.0, subtitle.Paragraphs[0].EndTime.TotalMilliseconds);
            Assert.Equal(160.0, subtitle.Paragraphs[1].StartTime.TotalMilliseconds);
            Assert.Equal(510.0, subtitle.Paragraphs[1].EndTime.TotalMilliseconds);
            Assert.True(subtitle.Paragraphs[2].EndTime.IsMaxTime);
            var written = new AdvancedSubStationAlpha().ToText(subtitle, null);
            Assert.Contains("0:00:00.16", written);
        }

        [Fact]
        public void SelectedTrackFallbackMatchesExportBeforeShowingAndCheckboxUiAfterHandleCreation()
        {
            var folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "beta9-burn-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                var input = Path.Combine(folder, "audio.mkv");
                RunFfmpeg("-y -f lavfi -i color=c=black:s=160x90:r=25:d=1 -f lavfi -i sine=frequency=400:duration=1 -f lavfi -i sine=frequency=800:duration=1 -map 0:v -map 1:a -map 2:a -c:v libx264 -c:a:0 aac -b:a:0 64k -c:a:1 libopus -b:a:1 96k -output_ts_offset 2 " + Quote(input));
                var timeline = MediaTimeline.ForFile(input); Assert.True(timeline.OffsetSeconds > 1.8);
                var subtitle = new Subtitle(); subtitle.Paragraphs.Add(new Paragraph("Test", timeline.OffsetMilliseconds + 200, timeline.OffsetMilliseconds + 600));
                var temporary = new Subtitle(subtitle); PreviewSubtitleTiming.Normalize(temporary, timeline.OffsetMilliseconds);
                var outputFolder = Path.Combine(folder, "output"); Directory.CreateDirectory(outputFolder);
                var ass = Path.Combine(outputFolder, "input.ass"); File.WriteAllText(ass, new AdvancedSubStationAlpha().ToText(temporary, null));
                var info = new VideoInfo { Width = 160, Height = 90, TotalSeconds = 1, TotalMilliseconds = 1000, FramesPerSecond = 25, TotalFrames = 25, Success = true };
                using (var form = new GenerateVideoWithHardSubs(subtitle, new AdvancedSubStationAlpha(), input, info, null, false))
                {
                    var list = (ListView)form.Controls.Find("listViewAudioTracks", true).Single();
                    Assert.Equal(2, list.Items.Count); list.Items[0].Checked = false; list.Items[1].Checked = true;
                    var container = (ComboBox)form.Controls.Find("comboBoxClassicContainer", true).Single(); container.SelectedItem = ".mp4";
                    var encoder = form.Controls.Find("comboBoxAudioEnc", true).Single(); encoder.Text = "copy";
                    form.Controls.Find("comboBoxAudioBitRate", true).Single().Text = "128k";
                    form.Controls.Find("comboBoxAudioSampleRate", true).Single().Text = "48000 Hz";
                    ((CheckBox)form.Controls.Find("checkBoxMakeStereo", true).Single()).Checked = true;
                    var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                    form.GetType().GetField("_classicOptions", flags).SetValue(form, new ClassicBurnInOptions());
                    form.Controls.Find("comboBoxVideoEncoding", true).Single().Text = "libx264";
                    form.Controls.Find("comboBoxPreset", true).Single().Text = "ultrafast";
                    form.Controls.Find("comboBoxCrf", true).Single().Text = "23";
                    form.Controls.Find("comboBoxTune", true).Single().Text = "";
                    Assert.Equal("aac", (string)form.GetType().GetMethod("EffectiveClassicAudio", flags).Invoke(form, null));
                    Assert.Equal(128, (int)form.GetType().GetMethod("ClassicAudioBitRate", flags).Invoke(form, null));
                    ((NikseUpDown)form.Controls.Find("numericUpDownTargetFileSize", true).Single()).Value = 1;
                    Assert.Equal((int)Math.Round(8192 / timeline.GetRelativeDuration(1)) - 128, (int)form.GetType().GetMethod("GetVideoBitRate", flags).Invoke(form, null));
                    var output = Path.Combine(outputFolder, "encoded.mp4");
                    using (var process = (Process)form.GetType().GetMethod("GetFfmpegProcess", flags).Invoke(form, new object[] { input, output, ass, null, null, false }))
                    {
                        Assert.Contains(Quote(input), process.StartInfo.Arguments);
                        Assert.Contains("-map 0:a:1?", process.StartInfo.Arguments); Assert.Contains("-c:a aac", process.StartInfo.Arguments); Assert.Contains("-b:a 128k", process.StartInfo.Arguments);
                        process.StartInfo.RedirectStandardError = true; process.StartInfo.RedirectStandardOutput = true;
                        process.Start(); var error = process.StandardError.ReadToEndAsync(); var stdout = process.StandardOutput.ReadToEndAsync();
                        Assert.True(process.WaitForExit(15000), "burn-in timeout"); Assert.True(process.ExitCode == 0, error.Result); stdout.GetAwaiter().GetResult();
                    }
                    var tracks = FfmpegMediaInfo.Parse(output).Tracks.Where(t => t.TrackType == FfmpegTrackType.Audio).ToArray();
                    Assert.Single(tracks); Assert.StartsWith("aac", tracks[0].TrackInfo); Assert.Contains("stereo", tracks[0].TrackInfo);
                    // Checkbox notifications update controls after the native state change on the UI queue.
                    // Keep the encoder/command assertions above independent of a visible form, then test
                    // the real handle-backed notification path used by an open burn-in window.
                    var handle = form.Handle;
                    var listHandle = list.Handle;
                    list.Items[0].Checked = true; list.Items[1].Checked = false;
                    Application.DoEvents();
                    Assert.Equal("copy", (string)form.GetType().GetMethod("EffectiveClassicAudio", flags).Invoke(form, null));
                    Assert.False(form.Controls.Find("comboBoxAudioBitRate", true).Single().Enabled);
                    Assert.Equal(timeline.OffsetMilliseconds + 200.0, subtitle.Paragraphs[0].StartTime.TotalMilliseconds);
                }
                using (var process = VideoPreviewGenerator.GenerateHardcodedVideoFile(input, ass, Path.Combine(outputFolder, "cut.mp4"), 160, 90, "libx264", "ultrafast", "yuv420p", "23", "copy", true, "48000", "", "128k", "", "", cutStart: "-ss " + (timeline.OffsetSeconds + .2).ToString("0.###", CultureInfo.InvariantCulture), cutEnd: "-t 0.4", audioCutTrack: "-map 0:a:1?"))
                {
                    Assert.Contains("-ss 0.2", process.StartInfo.Arguments); Assert.Contains("-t 0.4", process.StartInfo.Arguments); Assert.Contains("-c:a aac", process.StartInfo.Arguments);
                }
            }
            finally { Directory.Delete(folder, true); }
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(2, 0)]
        [InlineData(2, 2.08)]
        [InlineData(2, 2.32)]
        public void SupOverlayUsesPlayerTimelineWithOffsetMedia(double sourceOffset, double cutStart)
        {
            var folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "beta9-sup-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                var input = Path.Combine(folder, "source.mkv");
                RunFfmpeg("-y -f lavfi -i color=c=black:s=160x90:r=25:d=1 -c:v libx264 -output_ts_offset " + sourceOffset.ToString(CultureInfo.InvariantCulture) + " " + Quote(input));
                var timeline = MediaTimeline.ForFile(input); Assert.Equal(sourceOffset, timeline.OffsetSeconds);
                var sup = Path.Combine(folder, "subtitles.sup");
                using (var bitmap = new Bitmap(20, 10))
                {
                    using (var graphics = Graphics.FromImage(bitmap)) graphics.Clear(Color.White);
                    var picture = new BluRaySupPicture { Width = 160, Height = 90, StartTime = (long)timeline.OffsetMilliseconds + 200, EndTime = (long)timeline.OffsetMilliseconds + 600 };
                    File.WriteAllBytes(sup, BluRaySupPicture.CreateSupFrame(picture, bitmap, 25, 10, 10, ContentAlignment.BottomCenter));
                }
                var ass = Path.Combine(folder, "empty.ass"); File.WriteAllText(ass, new AdvancedSubStationAlpha().ToText(new Subtitle(), null));
                var output = Path.Combine(folder, "output.mp4");
                using (var process = VideoPreviewGenerator.GenerateHardcodedVideoFile(input, ass, output, 160, 90, "libx264", "ultrafast", "yuv420p", "23", "aac", false, "48000", "", "128k", "", "", cutStart: cutStart > 0 ? "-ss " + cutStart.ToString(CultureInfo.InvariantCulture) : null, classicOptions: new ClassicBurnInOptions { ImageSubtitleFileName = sup }))
                {
                    process.StartInfo.RedirectStandardError = true; process.StartInfo.RedirectStandardOutput = true;
                    process.Start(); var error = process.StandardError.ReadToEndAsync(); var stdout = process.StandardOutput.ReadToEndAsync();
                    Assert.True(process.WaitForExit(15000), "SUP burn-in timeout"); Assert.True(process.ExitCode == 0, error.Result); stdout.GetAwaiter().GetResult();
                }
                foreach (var sample in new[] { 0.04, 0.24, 0.44, 0.64 })
                {
                    var frame = Path.Combine(folder, sample.ToString("0.00", CultureInfo.InvariantCulture) + ".png");
                    RunFfmpeg("-y -ss " + sample.ToString(CultureInfo.InvariantCulture) + " -i " + Quote(output) + " -frames:v 1 " + Quote(frame));
                    var playerSample = Math.Max(timeline.OffsetSeconds, cutStart) + sample;
                    using (var bitmap = new Bitmap(frame)) Assert.Equal(playerSample >= timeline.OffsetSeconds + .2 && playerSample < timeline.OffsetSeconds + .6, bitmap.GetPixel(80, 75).R > 200);
                }
            }
            finally { Directory.Delete(folder, true); }
        }

        private static string Quote(string path) => "\"" + path + "\"";
        private static void RunFfmpeg(string arguments)
        {
            using (var process = new Process { StartInfo = new ProcessStartInfo(Configuration.Settings.General.FFmpegLocation, "-hide_banner " + arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true } })
            {
                process.Start(); var error = process.StandardError.ReadToEndAsync(); var output = process.StandardOutput.ReadToEndAsync();
                Assert.True(process.WaitForExit(15000), "FFmpeg fixture timeout"); Assert.True(process.ExitCode == 0, error.Result); output.GetAwaiter().GetResult();
            }
        }
    }
}
