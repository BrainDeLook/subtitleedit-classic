using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Logic.VideoOcr;

namespace Classic54Tests
{
    public sealed class Classic55RemovalReviewTests : IDisposable
    {
        private readonly string _folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "review-" + Guid.NewGuid().ToString("N"));
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        public Classic55RemovalReviewTests() { Directory.CreateDirectory(_folder); }
        public void Dispose() { Directory.Delete(_folder, true); }
        private static T Field<T>(ClassicBurnedInRemoval form, string name) => (T)typeof(ClassicBurnedInRemoval).GetField(name, Private).GetValue(form);
        private static object Invoke(ClassicBurnedInRemoval form, string name, params object[] args) => typeof(ClassicBurnedInRemoval).GetMethod(name, Private).Invoke(form, args);
        private static void PumpUntil(Func<bool> done)
        {
            var watch = Stopwatch.StartNew();
            while (!done() && watch.Elapsed.TotalSeconds < 20) { Application.DoEvents(); Thread.Sleep(10); }
            Assert.True(done(), "review operation timed out");
        }
        private static void Idle(ClassicBurnedInRemoval form) => PumpUntil(() => Field<CancellationTokenSource>(form, "_previewOperation") == null && !Field<System.Windows.Forms.Timer>(form, "_previewTimer").Enabled && Field<CancellationTokenSource>(form, "_waveOperation") == null);
        private ClassicBurnedInRemoval Open(bool audio = true, bool offset = false)
        {
            var file = Path.Combine(_folder, "source.mkv");
            var args = "-nostdin -v error -y -f lavfi -i testsrc2=s=160x96:r=10:d=3 " + (audio ? "-f lavfi -i sine=frequency=440:duration=3 -c:a aac " : "") + "-c:v libx264 " + (offset ? "-output_ts_offset 2 " : "") + "\"" + file + "\"";
            using (var p = Process.Start(new ProcessStartInfo(Configuration.Settings.General.FFmpegLocation, args) { UseShellExecute = false, CreateNoWindow = true })) { Assert.True(p.WaitForExit(15000)); Assert.Equal(0, p.ExitCode); }
            var origin = MediaTimeline.ForFile(file).OffsetSeconds;
            var subtitle = new Subtitle(); subtitle.Paragraphs.Add(new Paragraph("First", (origin + .3) * 1000, (origin + 1) * 1000)); subtitle.Paragraphs.Add(new Paragraph("Second", (origin + 1.3) * 1000, (origin + 2.3) * 1000));
            var form = new ClassicBurnedInRemoval(file, new VideoInfo { Width = 160, Height = 96, FramesPerSecond = 10, TotalSeconds = 3 }, new ClassicVideoOcrOptions(), subtitle);
            form.StartPosition = FormStartPosition.Manual; form.Location = new Point(-20000, -20000); form.ShowInTaskbar = false; form.Show();
            PumpUntil(() => Field<bool>(form, "_reviewReady")); Idle(form); return form;
        }
        private static void Close(ClassicBurnedInRemoval form) { form.Close(); PumpUntil(() => form.IsDisposed); }

        [Fact]
        public void TimelineFrameAndLineNavigationUseMediaOriginAndLatestPreview()
        {
            using var form = Open(offset: true);
            var seconds = Field<NumericUpDown>(form, "_seconds"); var origin = (double)seconds.Minimum;
            Assert.True(origin > 1.8); Assert.Equal(origin + .65, (double)seconds.Value, .002);
            ((Button)form.Controls.Find("nextRemovalFrame", true).Single()).PerformClick(); Assert.Equal(origin + .7, (double)seconds.Value, .002);
            ((Button)form.Controls.Find("nextRemovalLine", true).Single()).PerformClick(); Assert.Equal(origin + 1.8, (double)seconds.Value, .002);
            var view = Field<ComboBox>(form, "_view"); view.SelectedIndex = 0;
            seconds.Value = seconds.Minimum + .4m; Application.DoEvents(); seconds.Value = seconds.Minimum + .6m; Application.DoEvents(); seconds.Value = seconds.Minimum + 1.1m;
            Idle(form); Assert.NotNull(Field<PictureBox>(form, "_picture").Image);
            Assert.Contains(TimeSpan.FromSeconds(origin + 1.1).ToString(@"hh\:mm\:ss\.fff"), Field<Label>(form, "_previewStatus").Text);
            Close(form);
        }

        [Fact]
        public void IncludedRowsAndRepeatedTimelineDragUpdateExportWithoutCreatingRows()
        {
            using var form = Open(); var grid = Field<DataGridView>(form, "_intervals");
            grid.Rows[0].Cells["Include"].Value = false;
            var options = (BurnedInRemovalOptions)Invoke(form, "Options"); Assert.Equal(1, options.Lines.Count);
            Assert.Equal(1.3, options.Lines[0].Start.TotalSeconds, .001);
            var paragraphs = Field<Subtitle>(form, "_waveLines"); var paragraph = paragraphs.Paragraphs[0];
            paragraph.StartTime.TotalSeconds = 1.4; Invoke(form, "ApplyTimelineEdit", paragraph);
            paragraph.EndTime.TotalSeconds = 2.6; Invoke(form, "ApplyTimelineEdit", paragraph);
            options = (BurnedInRemovalOptions)Invoke(form, "Options"); Assert.Equal(1.4, options.Lines[0].Start.TotalSeconds, .001); Assert.Equal(2.6, options.Lines[0].End.TotalSeconds, .001);
            Assert.Equal(2, grid.Rows.Count); Assert.Same(paragraph, Field<Subtitle>(form, "_waveLines").Paragraphs[0]);
            Idle(form); Close(form);
        }

        [Fact]
        public void TimelineScrollbarNavigatesWholeVideoWithoutChangingRemovalIntervals()
        {
            using var form = Open(audio: false);
            var wave = Field<AudioVisualizer>(form, "_wave");
            var scroll = Field<HScrollBar>(form, "_waveScroll");
            var seconds = Field<NumericUpDown>(form, "_seconds");
            wave.WavePeaks = new WavePeakData(10, new WavePeak[36000]);
            wave.ZoomFactor = wave.Width / 120.0;
            Invoke(form, "RefreshReviewTimeline", false);
            Assert.True(scroll.Visible); Assert.True(scroll.Enabled);
            var position = seconds.Value;
            typeof(ScrollBar).GetMethod("OnScroll", Private).Invoke(scroll, new object[] { new ScrollEventArgs(ScrollEventType.ThumbPosition, 1800000) });
            Assert.Equal(1800, wave.StartPositionSeconds, .002);
            Assert.Equal(position, seconds.Value);
            Assert.Equal(2, ((BurnedInRemovalOptions)Invoke(form, "Options")).Lines.Count);
            wave.ZoomOut();
            Assert.Equal((int)Math.Round(wave.StartPositionSeconds * 1000), scroll.Value);
            typeof(ScrollBar).GetMethod("OnScroll", Private).Invoke(scroll, new object[] { new ScrollEventArgs(ScrollEventType.Last, scroll.Maximum - scroll.LargeChange + 1) });
            Assert.Equal(3600, wave.EndPositionSeconds, .01);
            ((Button)form.Controls.Find("nextRemovalLine", true).Single()).PerformClick();
            Assert.True(wave.StartPositionSeconds < 2);
            Assert.Equal((int)Math.Round(wave.StartPositionSeconds * 1000), scroll.Value);
            Close(form);
        }

        [Fact]
        public void SilentVideoRetainsEditableTimelineAndCloseCancelsPendingPreview()
        {
            using var form = Open(audio: false);
            Assert.Contains("Timeline without audio", Field<Label>(form, "_waveStatus").Text);
            var wave = Field<AudioVisualizer>(form, "_wave"); Assert.NotNull(wave.WavePeaks); Assert.False(wave.Locked);
            Field<NumericUpDown>(form, "_seconds").Value = .8m;
            Invoke(form, "RefreshPreviewAsync");
            Close(form);
        }

        [Fact]
        public void MethodSettingsPersistenceOutputAndResizableClassicLayout()
        {
            using var form = Open();
            var method = Field<ComboBox>(form, "_method"); method.SelectedIndex = 0;
            Assert.True(Field<NumericUpDown>(form, "_blur").Parent.Visible == false); Assert.True(Field<CheckBox>(form, "_temporal").Visible);
            method.SelectedIndex = 2; Assert.True(Field<NumericUpDown>(form, "_blur").Parent.Visible); Assert.False(Field<CheckBox>(form, "_temporal").Visible);
            Field<NumericUpDown>(form, "_growth").Value = 0; Field<NumericUpDown>(form, "_blur").Value = 14; Field<NumericUpDown>(form, "_brightness").Value = 230;
            Assert.Equal(230, ((BurnedInRemovalOptions)Invoke(form, "Options")).BrightnessMinimum);
            Assert.EndsWith("_clean.mkv", Field<TextBox>(form, "_output").Text);
            foreach (var size in new[] { new Size(1120, 800), new Size(940, 690), new Size(1400, 900) })
            {
                form.Size = size; form.PerformLayout(); Application.DoEvents();
                foreach (var name in new[] { "_picture", "_wave", "_intervals", "_output", "_cancel" })
                {
                    var control = Field<Control>(form, name); var bounds = form.RectangleToClient(control.RectangleToScreen(control.ClientRectangle));
                    Assert.True(form.ClientRectangle.Contains(bounds), name + " outside client bounds: " + bounds);
                }
                using var image = new Bitmap(form.Width, form.Height); form.DrawToBitmap(image, new Rectangle(Point.Empty, image.Size));
                image.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "removal-layout-" + size.Width + ".png"));
            }
            Idle(form); Close(form);
            var saved = ClassicVideoOcrOptions.Load(); Assert.Equal(0, saved.RemovalGrow); Assert.Equal(14, saved.RemovalBlurStrength); Assert.Equal(2, saved.RemovalMethod);
        }

        [Fact]
        public void BothTimingReviewWindowsPadTheirActualWaveformsToPlayerTime()
        {
            using var removal = Open(offset: true);
            var file = Field<string>(removal, "_video"); var origin = MediaTimeline.ForFile(file).OffsetSeconds;
            var subtitle = new Subtitle(); subtitle.Paragraphs.Add(new Paragraph("First", (origin + .3) * 1000, (origin + 1) * 1000));
            Close(removal);
            using (var timing = new ClassicImproveTimeCodes(subtitle, file, origin + 3, 10))
            {
                var task = (Task)timing.GetType().GetMethod("LoadWaveformAsync", Private).Invoke(timing, null);
                PumpUntil(() => task.IsCompleted); task.GetAwaiter().GetResult();
                var wave = (AudioVisualizer)timing.GetType().GetField("_waveAligned", Private).GetValue(timing);
                Assert.InRange(wave.WavePeaks.LengthInSeconds, origin + 2.9, origin + 3.2);
                Assert.All(wave.WavePeaks.Peaks.Take((int)((origin - .1) * wave.WavePeaks.SampleRate)), peak => Assert.Equal(0, peak.Abs));
            }
            var info = new VideoInfo { Width = 160, Height = 96, FramesPerSecond = 10, TotalSeconds = origin + 3, TotalMilliseconds = (origin + 3) * 1000 };
            using (var beautify = new Nikse.SubtitleEdit.Forms.BeautifyTimeCodes.BeautifyTimeCodes(subtitle, info, file, new System.Collections.Generic.List<double>()))
            {
                var task = (Task)beautify.GetType().GetMethod("LoadPreviewAudioAsync", Private).Invoke(beautify, null);
                PumpUntil(() => task.IsCompleted); task.GetAwaiter().GetResult();
                var wave = (AudioVisualizer)beautify.GetType().GetField("_beforeWave", Private).GetValue(beautify);
                Assert.InRange(wave.WavePeaks.LengthInSeconds, origin + 2.9, origin + 3.2);
                Assert.All(wave.WavePeaks.Peaks.Take((int)((origin - .1) * wave.WavePeaks.SampleRate)), peak => Assert.Equal(0, peak.Abs));
            }
        }
    }
}
