using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Logic.VideoOcr;

namespace Classic54Tests
{
    public sealed class Classic55Beta9OcrTimelineTests : IDisposable
    {
        private readonly string _folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ocr-timeline-" + Guid.NewGuid().ToString("N"));
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        public Classic55Beta9OcrTimelineTests() { Directory.CreateDirectory(_folder); }
        public void Dispose() { Directory.Delete(_folder, true); }

        private static void Ffmpeg(string arguments)
        {
            using var process = new Process { StartInfo = new ProcessStartInfo(Configuration.Settings.General.FFmpegLocation, "-nostdin -v error -y " + arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true } };
            process.Start();
            var errors = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(30000)) { process.Kill(); throw new Exception("FFmpeg fixture timeout."); }
            Assert.True(process.ExitCode == 0, errors.GetAwaiter().GetResult());
        }

        private string Source(string extension = "mkv", string textEnabled = "between(t,0.4,1.1)")
        {
            var file = Path.Combine(_folder, Guid.NewGuid().ToString("N") + "." + extension);
            var input = "-f lavfi -i \"color=c=black:s=64x48:r=10:d=2,drawbox=x=12:y=22:w=32:h=8:color=white:t=fill:enable='" + textEnabled + "'\" ";
            Ffmpeg(input + (extension == "ts" ? "-c:v mpeg2video -output_ts_offset 5 " : "-vf setpts=PTS+5/TB -c:v libx264 -fps_mode passthrough ") + "\"" + file + "\"");
            return file;
        }

        private static BurnedInRemovalOptions Options(string file) => new BurnedInRemovalOptions
        {
            VideoFileName = file, Timeline = MediaTimeline.ForFile(file), VideoWidth = 64, VideoHeight = 48, FrameRate = 10, DurationSeconds = 2,
            RegionX = 0, RegionY = 0, RegionWidth = 64, RegionHeight = 48, BrightnessMinimum = 190, RequireOutline = false, Grow = 0, ExtraWidth = 0
        };

        [Theory]
        [InlineData("mkv", 5, 7)]
        [InlineData("mp4", 5, 7)]
        [InlineData("ts", 0, 2)]
        public void RealContainerMetadataDistinguishesAnEndTimestampFromElapsedDuration(string extension, double offset, double end)
        {
            var file = Source(extension);
            var timeline = MediaTimeline.ForFile(file);
            Assert.Equal(offset, timeline.OffsetSeconds, .001);
            Assert.Equal(end, timeline.GetPlayerEnd(99), .12);
            Assert.Equal(2, timeline.GetRelativeDuration(99), .12);
            Assert.Equal(1.8, timeline.ToFfmpeg(end - .2), .001);
            Assert.Equal(timeline.GetPlayerEnd(0), MediaTimeline.ForFile(file).GetPlayerEnd(0));
        }

        [Theory]
        [InlineData(0, false)]
        [InlineData(-.5, false)]
        [InlineData(5, true)]
        public void ZeroNegativeAndTransportOriginsDoNotInventAPlayerGap(double origin, bool transport)
        {
            var timeline = new MediaTimeline(origin, transport);
            Assert.Equal(0, timeline.OffsetMilliseconds);
            Assert.Equal(2, timeline.GetPlayerEnd(2), .001);
            Assert.Equal(.5, timeline.RawFrameToPlayer(origin + .5), .001);
        }

        [Fact]
        public async Task ARangeEntirelyBeforeTheFirstFrameReturnsEmptyWithoutStartingAnOcrEngine()
        {
            var file = Source();
            var result = await ClassicVideoOcrPipeline.ScanAsync(file, FileUtil.TryReadVideoInfoViaMatroskaHeader(file),
                new ClassicVideoOcrOptions { TimeRanges = "0-4.9", Engine = "No engine should be started" }, CancellationToken.None);
            Assert.Empty(result.Paragraphs);
        }

        [Fact]
        public void RemovalDropsFullyPreContentLinesBeforePaddingAndConvertsCrossingIntervalsOnlyOnce()
        {
            var options = new BurnedInRemovalOptions { Timeline = new MediaTimeline(5, false), FrameRate = 10, VideoWidth = 64, VideoHeight = 48 };
            options.Lines = new[] { (TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(4.9)), (TimeSpan.FromSeconds(4.8), TimeSpan.FromSeconds(5.2)), (TimeSpan.FromSeconds(5.6), TimeSpan.FromSeconds(6)) };
            Assert.Equal(2, BurnedInSubtitleRemover.GetSpans(options).Count);
            options.Rectangles = options.Lines.Select(l => new BurnedInRectangle(l.Item1, l.Item2, 12, 22, 32, 8)).ToArray();
            var boxes = BurnedInSubtitleRemover.GetRectangleBoxes(options);
            Assert.Equal(2, boxes.Count);
            Assert.Equal((0L, 1L), (boxes[0].StartFrame, boxes[0].EndFrame));
            Assert.Equal((6L, 9L), (boxes[1].StartFrame, boxes[1].EndFrame));
            var mask = new byte[64 * 48];
            Assert.True(BurnedInSubtitleRemover.FillBoxes(boxes, 0, 64, mask));
            Assert.Equal((byte)255, mask[23 * 64 + 13]);
            Array.Clear(mask, 0, mask.Length);
            Assert.False(BurnedInSubtitleRemover.FillBoxes(boxes, 4, 64, mask));
        }

        [Fact]
        public async Task ExportedAssUsesPlayerTimesWhileTheFilterMatteUsesDecodedFrameTimes()
        {
            var options = Options(Source());
            options.Rectangles = new[] { new BurnedInRectangle(TimeSpan.FromSeconds(5.4), TimeSpan.FromSeconds(6.2), 12, 22, 32, 8) };
            var exported = await new BurnedInSubtitleRemover().MakeBoxesAssaAsync(options, null, CancellationToken.None);
            var parsed = new Subtitle();
            new AdvancedSubStationAlpha().LoadSubtitle(parsed, exported.SplitToLines(), null);
            Assert.Equal(5.4, Assert.Single(parsed.Paragraphs).StartTime.TotalSeconds, .001);
            Assert.Equal(6.2, parsed.Paragraphs[0].EndTime.TotalSeconds, .001);
            var boxes = BurnedInSubtitleRemover.GetRectangleBoxes(options);
            parsed = new Subtitle();
            new AdvancedSubStationAlpha().LoadSubtitle(parsed, BurnedInSubtitleRemover.MakeBoxesAssa(options, boxes).SplitToLines(), null);
            Assert.Equal(.4, Assert.Single(parsed.Paragraphs).StartTime.TotalSeconds, .001);
            Assert.Equal(1.2, parsed.Paragraphs[0].EndTime.TotalSeconds, .001);
            options.Method = BurnedInMethod.Delogo;
            Assert.Contains("between(t,0.4,1.2)", BurnedInSubtitleRemover.MakeFilterGraph(options, boxes, "mask.ass"));
        }

        [Fact]
        public void PreviewSeeksPlayerTimesToTheMatchingSourceFrame()
        {
            var options = Options(Source());
            var on = BurnedInPreviewRenderer.DecodeFrame(options, 5.6, CancellationToken.None);
            var off = BurnedInPreviewRenderer.DecodeFrame(options, 6.6, CancellationToken.None);
            Assert.NotNull(on); Assert.NotNull(off);
            Assert.True(on[(25 * 64 + 25) * 3] > 220);
            Assert.True(off[(25 * 64 + 25) * 3] < 25);
        }

        [Fact]
        public async Task AWindowCrossingTheFirstFrameDecodesOnlyItsRemainingDuration()
        {
            var options = Options(Source(textEnabled: "lt(t,0.09)"));
            var builder = new BurnedInMaskBuilder(64, 48, 0, 0, 64, 48, new[] { (0L, 100L) }, 190, false, 0);
            Assert.True(await new BurnedInSubtitleRemover().BuildMasksAsync(options, builder, 4.8, null, CancellationToken.None, .4));
            // The remaining 200 ms contains one white and one black frame. Extending the
            // original 400 ms past the first frame would dilute the only text below 50%.
            Assert.Equal(1, builder.LinesWithText);
            var empty = new BurnedInMaskBuilder(64, 48, 0, 0, 64, 48, new[] { (0L, 100L) }, 190, false, 0);
            Assert.False(await new BurnedInSubtitleRemover().BuildMasksAsync(options, empty, 4, null, CancellationToken.None, .5));
        }

        [Fact]
        public async Task TimingRefinementWindowReturnsPlayerTimesWithoutDuplicatingTheGap()
        {
            var file = Source();
            var frames = Path.Combine(_folder, "frames"); Directory.CreateDirectory(frames);
            var context = new VideoOcrTimingRefiner.Context { Timeline = MediaTimeline.ForFile(file), VideoFileName = file, FramesFolder = frames, CropAndScaleFilter = "crop=64:48:0:0" };
            var method = typeof(VideoOcrTimingRefiner).GetMethod("ExtractWindowAsync", BindingFlags.Static | BindingFlags.NonPublic);
            var task = (Task<List<(string FileName, double TimeMs)>>)method.Invoke(null, new object[] { context, 4800.0, 400.0, CancellationToken.None });
            var result = await task;
            Assert.Equal(2, result.Count);
            Assert.Equal(5000, result[0].TimeMs, .01);
            Assert.Equal(5100, result[1].TimeMs, .01);
            var groups = new[] { new VideoOcrFrameGroup { OffsetMs = 5000, StartFrame = 2, EndFrame = 4, Text = "hello" } };
            var line = Assert.Single(VideoOcrLineBuilder.Build(groups, 5, 80, 250, 250));
            Assert.Equal(5400, line.StartMs, .001); Assert.Equal(6000, line.EndMs, .001);
        }

        [Fact]
        public void RemovalReviewAcceptsTheLastPlayerSecondAndKeepsElapsedDurationForEncoding()
        {
            var file = Source();
            var info = FileUtil.TryReadVideoInfoViaMatroskaHeader(file);
            Assert.Equal(7, info.TotalSeconds, .01);
            var lines = new Subtitle(); lines.Paragraphs.Add(new Paragraph("hello", 6100, 6900));
            using var form = new ClassicBurnedInRemoval(file, info, new ClassicVideoOcrOptions(), lines);
            var seconds = (NumericUpDown)typeof(ClassicBurnedInRemoval).GetField("_seconds", PrivateInstance).GetValue(form);
            Assert.Equal(5m, seconds.Minimum); Assert.Equal(6.999m, seconds.Maximum);
            var options = (BurnedInRemovalOptions)typeof(ClassicBurnedInRemoval).GetMethod("Options", PrivateInstance).Invoke(form, null);
            Assert.Equal(2, options.DurationSeconds, .001);
            Assert.Equal(6.1, options.Lines[0].Start.TotalSeconds, .001);
            Assert.Equal(6.9, options.Lines[0].End.TotalSeconds, .001);
        }
    }
}
