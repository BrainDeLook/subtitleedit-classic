using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Newtonsoft.Json.Linq;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Logic.VideoOcr;

namespace Classic54Tests
{
    public sealed class Classic55RemovalIntegrationTests : IDisposable
    {
        private readonly string _folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "removal-" + Guid.NewGuid().ToString("N"));
        public Classic55RemovalIntegrationTests() { Directory.CreateDirectory(_folder); }
        public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }
        private sealed class InlineProgress : IProgress<BurnedInSubtitleRemover.ProgressInfo>
        { private readonly Action<BurnedInSubtitleRemover.ProgressInfo> _action; public InlineProgress(Action<BurnedInSubtitleRemover.ProgressInfo> action) { _action = action; } public void Report(BurnedInSubtitleRemover.ProgressInfo p) => _action(p); }
        private static string Quote(string value) => "\"" + value.Replace("\"", "\\\"") + "\"";
        private static string Run(string executable, string args)
        {
            using var process = new Process { StartInfo = new ProcessStartInfo(executable, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true } };
            process.Start(); var errors = process.StandardError.ReadToEndAsync(); var output = process.StandardOutput.ReadToEnd();
            if (!process.WaitForExit(30000)) { process.Kill(); throw new Exception("Fixture backend timeout."); }
            Assert.Equal(0, process.ExitCode); var log = errors.GetAwaiter().GetResult(); if (process.ExitCode != 0) throw new Exception(log); return output;
        }
        private string Source()
        {
            var video = Path.Combine(_folder, "fixture.mkv"); var subtitle = Path.Combine(_folder, "fixture.srt"); var attachment = Path.Combine(_folder, "fixture.txt");
            File.WriteAllText(subtitle, "1\r\n00:00:00,000 --> 00:00:02,000\r\nPreserved embedded text\r\n", new UTF8Encoding(false)); File.WriteAllText(attachment, "attachment retained");
            Run(Configuration.Settings.General.FFmpegLocation, "-nostdin -v error -y -f lavfi -i \"testsrc2=s=160x96:r=10:d=2,drawbox=x=40:y=66:w=80:h=22:color=black:t=fill,drawbox=x=45:y=71:w=70:h=10:color=white:t=fill\" -f lavfi -i sine=frequency=440:duration=2 -f lavfi -i sine=frequency=880:duration=2 -i " + Quote(subtitle) + " -map 0:v -map 1:a -map 2:a -map 3:s -metadata:s:a:0 language=tur -metadata:s:a:1 language=eng -c:v libx264 -pix_fmt yuv420p -c:a aac -c:s srt -attach " + Quote(attachment) + " -metadata:s:t:0 mimetype=text/plain " + Quote(video));
            return video;
        }
        private BurnedInRemovalOptions Options(string video, BurnedInMethod method) => new BurnedInRemovalOptions
        {
            Method = method, VideoFileName = video, OutputFileName = Path.Combine(_folder, method + ".mkv"), VideoWidth = 160, VideoHeight = 96, DurationSeconds = 2, FrameRate = 10, RegionX = 20, RegionY = 60, RegionWidth = 120, RegionHeight = 34,
            Rectangles = new[] { new BurnedInRectangle(TimeSpan.FromSeconds(.2), TimeSpan.FromSeconds(1.2), 41, 67, 79, 19) }, BlurStrength = 6
        };
        private static double Average(byte[] rgb, int x, int y, int width, int height)
        { var sum = 0L; for (var yy = y; yy < y + height; yy++) for (var xx = x; xx < x + width; xx++) sum += rgb[(yy * 160 + xx) * 3]; return sum / (double)(width * height); }

        [Theory]
        [InlineData(BurnedInMethod.BlackBox)]
        [InlineData(BurnedInMethod.Blur)]
        [InlineData(BurnedInMethod.Delogo)]
        public async Task NativeFfmpegRemovalPreservesAudioSubtitlesAttachmentsAndTimedRegions(BurnedInMethod method)
        {
            var options = Options(Source(), method); var remover = new BurnedInSubtitleRemover();
            Assert.True(await remover.RunAsync(options, null, CancellationToken.None), remover.Log);
            var probe = Path.Combine(Path.GetDirectoryName(Configuration.Settings.General.FFmpegLocation), "ffprobe.exe");
            var json = JObject.Parse(Run(probe, "-v error -show_streams -show_format -of json " + Quote(options.OutputFileName)));
            var streams = ((JArray)json["streams"]).Cast<JObject>().ToArray();
            Assert.Equal(new[] { "video", "audio", "audio", "subtitle", "attachment" }, streams.Select(s => (string)s["codec_type"]));
            Assert.Equal(new[] { "tur", "eng" }, streams.Where(s => (string)s["codec_type"] == "audio").Select(s => (string)s["tags"]["language"]));
            Assert.InRange((double)json["format"]["duration"], 1.9, 2.3);
            var output = new BurnedInRemovalOptions { VideoFileName = options.OutputFileName, VideoWidth = 160, VideoHeight = 96 };
            var active = BurnedInPreviewRenderer.DecodeFrame(output, .6, CancellationToken.None);
            var inactive = BurnedInPreviewRenderer.DecodeFrame(output, 1.6, CancellationToken.None);
            Assert.True(Average(active, 50, 73, 50, 5) < Average(inactive, 50, 73, 50, 5) - 30, method + " must change the covered text only inside its interval.");
            Assert.Empty(Directory.GetFiles(_folder, ".se-removal-*"));
        }

        [Fact]
        public async Task OcrMaskPassFindsTextWithOddScanDimensionsAndExportsBoxes()
        {
            var options = Options(Source(), BurnedInMethod.Blur); options.Rectangles = Array.Empty<BurnedInRectangle>();
            options.RegionX = 21; options.RegionY = 61; options.RegionWidth = 119; options.RegionHeight = 33;
            options.Lines = new[] { (TimeSpan.FromSeconds(.3), TimeSpan.FromSeconds(1.1)) };
            var builder = BurnedInSubtitleRemover.MakeMaskBuilder(options, BurnedInSubtitleRemover.GetSpans(options)); var remover = new BurnedInSubtitleRemover();
            Assert.True(await remover.BuildMasksAsync(options, builder, -1, null, CancellationToken.None), remover.Log);
            Assert.Equal(1, builder.LinesWithText);
            var ass = await remover.MakeBoxesAssaAsync(options, null, CancellationToken.None);
            Assert.Contains("Dialogue:", ass); Assert.Contains("\\p1", ass);
        }

        [Fact]
        public void CancelNeverReplacesDestinationOrLeavesPartialOutput()
        {
            var options = Options(Source(), BurnedInMethod.Blur); File.WriteAllText(options.OutputFileName, "existing destination");
            using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
            Assert.Throws<OperationCanceledException>(() => new BurnedInSubtitleRemover().RunAsync(options, null, cancellation.Token).GetAwaiter().GetResult());
            Assert.Equal("existing destination", File.ReadAllText(options.OutputFileName)); Assert.Empty(Directory.GetFiles(_folder, ".se-removal-*"));
        }

        [Fact]
        public void CancelFromEncoderProgressReapsProcessAndPreservesDestination()
        {
            var options = Options(Source(), BurnedInMethod.Blur); File.WriteAllText(options.OutputFileName, "existing destination");
            using var cancellation = new CancellationTokenSource();
            var progress = new InlineProgress(p => { if (p.Pass == 2) cancellation.Cancel(); });
            Assert.Throws<OperationCanceledException>(() => new BurnedInSubtitleRemover().RunAsync(options, progress, cancellation.Token).GetAwaiter().GetResult());
            Assert.True(cancellation.IsCancellationRequested); Assert.Equal("existing destination", File.ReadAllText(options.OutputFileName)); Assert.Empty(Directory.GetFiles(_folder, ".se-removal-*"));
        }

        [Fact]
        public void EarlyEncoderExitDoesNotReportSuccessOrReplaceDestination()
        {
            var options = Options(Source(), BurnedInMethod.Blur); options.OutputFileName = Path.Combine(_folder, "invalid-output.no_such_container"); File.WriteAllText(options.OutputFileName, "keep me");
            var remover = new BurnedInSubtitleRemover(); Assert.False(remover.RunAsync(options, null, CancellationToken.None).GetAwaiter().GetResult());
            Assert.Equal("keep me", File.ReadAllText(options.OutputFileName)); Assert.Empty(Directory.GetFiles(_folder, ".se-removal-*")); Assert.Contains("exit code", remover.Log);
        }

        [Fact]
        public void ModelBoundaryRejectsWrongHashAndPinsStreamProtocol()
        {
            var path = Path.Combine(_folder, "wrong.gguf"); File.WriteAllText(path, "GGUF not a model"); Assert.False(BurnedInRuntime.HasVerifiedModel(path));
            var args = BurnedInRuntime.GetInpaintArguments(path); Assert.Contains("--inpaint-engine migan512", args); Assert.Contains(BurnedInRuntime.ModelSha256, args);
            var start = new ProcessStartInfo(); BurnedInRuntime.SetInpaintEnvironment(start); Assert.Equal("1", start.EnvironmentVariables["CRISPEMBED_INPAINT_STREAM"]); Assert.Equal("1", start.EnvironmentVariables["CRISPEMBED_INPAINT_FAST"]);
        }

        private string FakeStreamBackend(string name)
        {
            var executable = Path.Combine(_folder, name + ".exe");
            const string source = @"using System; using System.IO;
class StreamFixture {
 static bool Read(Stream input, byte[] data) { var n=0; while(n<data.Length) { var r=input.Read(data,n,data.Length-n); if(r==0)return false; n+=r; } return true; }
 static int Main(string[] args) { var propainter=Environment.GetCommandLineArgs()[0].Contains(""ProPainter""); var size=Array.IndexOf(args, propainter ? ""--stream"" : ""--inpaint-stream""); if(size<0) return 4; var dimensions=args[size+1].Split('x'); var count=int.Parse(dimensions[0])*int.Parse(dimensions[1]); var rgb=new byte[count*3]; var mask=new byte[count]; var input=Console.OpenStandardInput(); var output=Console.OpenStandardOutput();
 while(Read(input,rgb)) { if(!Read(input,mask))return 3; if(Environment.GetCommandLineArgs()[0].Contains(""Partial"")) { output.WriteByte(0); output.Flush(); return 0; } for(var i=0;i<count;i++)if(mask[i]!=0)rgb[i*3]=rgb[i*3+1]=rgb[i*3+2]=17; output.Write(rgb,0,rgb.Length); output.Flush(); } return 0; }
}";
            using var provider = new Microsoft.CSharp.CSharpCodeProvider();
            var parameters = new System.CodeDom.Compiler.CompilerParameters { GenerateExecutable = true, OutputAssembly = executable, GenerateInMemory = false };
            var result = provider.CompileAssemblyFromSource(parameters, source);
            Assert.False(result.Errors.HasErrors, string.Join(";", result.Errors.Cast<System.CodeDom.Compiler.CompilerError>().Select(e => e.ErrorText)));
            return executable;
        }

        [Fact]
        public async Task MiGanStreamTransportFeedsRgbAndMasksAndKeepsEveryDecodedFrame()
        {
            // The tiny local process implements the wire protocol, not MI-GAN inference.
            var options = Options(Source(), BurnedInMethod.Inpaint); options.CrispEmbedExecutable = FakeStreamBackend("StreamFixture");
            var remover = new BurnedInSubtitleRemover(); var builder = BurnedInSubtitleRemover.MakeMaskBuilder(options, Array.Empty<(long, long)>());
            var stream = typeof(BurnedInSubtitleRemover).GetMethod("InpaintAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            var completed = (Task<bool>)stream.Invoke(remover, new object[] { options, builder, 20L, null, CancellationToken.None });
            Assert.True(await completed, remover.Log); Assert.Contains("20 decoded, 20 encoded", remover.Log);
            var output = new BurnedInRemovalOptions { VideoFileName = options.OutputFileName, VideoWidth = 160, VideoHeight = 96 };
            Assert.InRange(Average(BurnedInPreviewRenderer.DecodeFrame(output, .6, CancellationToken.None), 50, 73, 50, 5), 5, 35);
        }

        [Fact]
        public async Task ProPainterStreamPreservesEveryFrameAndAppliesOnlyTimedMasks()
        {
            var options = Options(Source(), BurnedInMethod.Inpaint);
            options.ProPainterExecutable = FakeStreamBackend("ProPainterFixture");
            var remover = new BurnedInSubtitleRemover();
            Assert.True(await remover.RunAsync(options, null, CancellationToken.None), remover.Log);
            Assert.Contains("20 decoded, 20 encoded", remover.Log);
            var output = new BurnedInRemovalOptions { VideoFileName = options.OutputFileName, VideoWidth = 160, VideoHeight = 96 };
            Assert.InRange(Average(BurnedInPreviewRenderer.DecodeFrame(output, .6, CancellationToken.None), 50, 73, 50, 5), 5, 35);
            Assert.True(Average(BurnedInPreviewRenderer.DecodeFrame(output, 1.6, CancellationToken.None), 50, 73, 50, 5) > 200);
        }

        [Fact]
        public async Task MiGanPartialFrameBackendExitsWithoutHangingOrClaimingSuccess()
        {
            var options = Options(Source(), BurnedInMethod.Inpaint); options.CrispEmbedExecutable = FakeStreamBackend("PartialStreamFixture");
            var remover = new BurnedInSubtitleRemover(); var builder = BurnedInSubtitleRemover.MakeMaskBuilder(options, Array.Empty<(long, long)>());
            var stream = typeof(BurnedInSubtitleRemover).GetMethod("InpaintAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            var pending = (Task<bool>)stream.Invoke(remover, new object[] { options, builder, 20L, null, CancellationToken.None });
            var winner = await Task.WhenAny(pending, Task.Delay(15000)); Assert.Same(pending, winner); Assert.False(await pending); Assert.Contains("Pipe failed:", remover.Log);
        }

        [Fact]
        public void NativeReviewHasAllMethodsEditableIntervalsAndRectangleMapping()
        {
            var lines = new Subtitle(); lines.Paragraphs.Add(new Paragraph("Текст", 1000, 2000));
            using var form = new ClassicBurnedInRemoval(Source(), new VideoInfo { Width = 160, Height = 96, FramesPerSecond = 10, TotalSeconds = 2 }, new ClassicVideoOcrOptions(), lines);
            form.StartPosition = FormStartPosition.Manual; form.Location = new Point(-20000, -20000); form.ShowInTaskbar = false; form.Show(); Application.DoEvents();
            var fields = BindingFlags.Instance | BindingFlags.NonPublic;
            var clock = Stopwatch.StartNew();
            while (typeof(ClassicBurnedInRemoval).GetField("_operation", fields).GetValue(form) != null && clock.Elapsed.TotalSeconds < 10) { Application.DoEvents(); Thread.Sleep(10); }
            Assert.Null(typeof(ClassicBurnedInRemoval).GetField("_operation", fields).GetValue(form));
            var method = (ComboBox)typeof(ClassicBurnedInRemoval).GetField("_method", fields).GetValue(form);
            Assert.Equal(new[] { "MI-GAN 512", "Black box", "Blur", "Delogo" }, method.Items.Cast<string>().Take(4));
            if (method.Items.Contains("ProPainter"))
            {
                method.SelectedItem = "ProPainter";
                var view = (ComboBox)typeof(ClassicBurnedInRemoval).GetField("_view", fields).GetValue(form);
                Assert.Equal(2, view.Items.Count);
                Assert.True(((CheckBox)typeof(ClassicBurnedInRemoval).GetField("_expandDarkEdges", fields).GetValue(form)).Visible);
                method.SelectedIndex = 2;
                Assert.Equal(3, view.Items.Count);
            }
            var grid = (DataGridView)typeof(ClassicBurnedInRemoval).GetField("_intervals", fields).GetValue(form); Assert.Equal(1, grid.Rows.Count); Assert.False(grid.ReadOnly); Assert.Equal(9, grid.Columns.Count);
            grid.Rows[0].Cells[1].Value = 1.25.ToString(CultureInfo.CurrentCulture); grid.Rows[0].Cells[2].Value = 1.75.ToString(CultureInfo.CurrentCulture);
            var options = (BurnedInRemovalOptions)typeof(ClassicBurnedInRemoval).GetMethod("Options", fields).Invoke(form, null); Assert.Equal(1.25, options.Lines[0].Start.TotalSeconds, .001);
            using (var outputPicker = (SaveFileDialog)typeof(ClassicBurnedInRemoval).GetMethod("CreateVideoOutputDialog", fields).Invoke(form, null))
            {
                Assert.Equal(Path.Combine(_folder, "fixture_clean.mkv"), outputPicker.FileName);
                Assert.Equal(_folder, outputPicker.InitialDirectory);
                Assert.Equal("mkv", outputPicker.DefaultExt);
                Assert.True(outputPicker.OverwritePrompt);
            }
            var imageBounds = (RectangleF)typeof(ClassicBurnedInRemoval).GetMethod("ImageBounds", fields).Invoke(form, null);
            var center = (Point)typeof(ClassicBurnedInRemoval).GetMethod("ImagePoint", fields).Invoke(form, new object[] { new Point((int)(imageBounds.X + imageBounds.Width / 2), (int)(imageBounds.Y + imageBounds.Height / 2)) });
            Assert.InRange(center.X, 79, 81); Assert.InRange(center.Y, 47, 49);
            using var bitmap = new Bitmap(form.Width, form.Height); form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size)); bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "removal-review.png"));
            form.Close();
            clock.Restart(); while (!form.IsDisposed && clock.Elapsed.TotalSeconds < 15) { Application.DoEvents(); Thread.Sleep(10); }
            Assert.True(form.IsDisposed);
        }

        [Fact]
        public async Task EmptyDetectedMaskDoesNotCreateAnUnchangedVideoOrReplaceDestination()
        {
            var options = Options(Source(), BurnedInMethod.Blur);
            options.Rectangles = Array.Empty<BurnedInRectangle>(); options.Lines = new[] { (TimeSpan.FromSeconds(.3), TimeSpan.FromSeconds(1.1)) };
            options.RegionX = 0; options.RegionY = 0; options.RegionWidth = 10; options.RegionHeight = 10; options.BrightnessMinimum = 255;
            File.WriteAllText(options.OutputFileName, "existing destination");
            var remover = new BurnedInSubtitleRemover();
            Assert.False(await remover.RunAsync(options, null, CancellationToken.None)); Assert.Contains("No text found", remover.Log);
            Assert.Equal("existing destination", File.ReadAllText(options.OutputFileName)); Assert.Empty(Directory.GetFiles(_folder, ".se-removal-*"));
        }
    }
}
