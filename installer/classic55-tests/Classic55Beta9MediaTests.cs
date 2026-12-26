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
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.VideoPlayers;

namespace Classic54Tests
{
    public sealed class Classic55Beta9MediaTests : IDisposable
    {
        private readonly string _folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "beta9-media-" + Guid.NewGuid().ToString("N"));
        public Classic55Beta9MediaTests() { Directory.CreateDirectory(_folder); }
        public void Dispose() { Directory.Delete(_folder, true); }
        private static string Q(string s) => ClassicMediaJobs.Q(s);
        private static void Run(string args)
        {
            using (var p = Process.Start(new ProcessStartInfo(Configuration.Settings.General.FFmpegLocation, "-nostdin -hide_banner -v error -y " + args) { UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true }))
            { var error=p.StandardError.ReadToEndAsync(); Assert.True(p.WaitForExit(30000),"FFmpeg timeout"); Assert.True(p.ExitCode==0,error.GetAwaiter().GetResult()); }
        }
        private string Source(string name="source.mpg", double offset=.9)
        {
            var path = Path.Combine(_folder,name);
            Run("-f lavfi -i " + Q("color=c=black:s=160x96:r=10:d=3,drawbox=x=40:y=30:w=80:h=30:color=white:t=fill:enable=gte(t\\,1)") +
                " -f lavfi -i " + Q("aevalsrc=if(gte(t\\,1)\\,0.3*sin(2*PI*700*t)\\,0):s=24000:d=3") +
                " -c:v mpeg2video -bf 0 -g 5 -c:a mp2 -output_ts_offset " + offset.ToString(CultureInfo.InvariantCulture) + " -muxpreload 0 -muxdelay 0 -f mpeg " + Q(path));
            return path;
        }
        private static void Pump(Func<bool> ready, string message)
        {
            var watch=Stopwatch.StartNew();
            while(!ready() && watch.ElapsedMilliseconds<15000) { Application.DoEvents(); Thread.Sleep(10); }
            Assert.True(ready(), message);
        }
        [Theory]
        [InlineData(.9,false,.9)] [InlineData(0,false,0)] [InlineData(-.2,false,0)] [InlineData(.9,true,0)]
        public void TimelineSeparatesRawFramesPlayerTimesAndRelativeSeeks(double start,bool ts,double offset)
        {
            var timeline=new MediaTimeline(start,ts);
            Assert.Equal(offset,timeline.OffsetSeconds);
            Assert.InRange(timeline.RawFrameToPlayer(start+1),offset+.999,offset+1.001);
            Assert.InRange(timeline.ToFfmpeg(offset+1),.999999,1.000001);
            var range=timeline.ToFfmpegRange(0,offset+.5);
            Assert.Equal(0d,range.StartSeconds); Assert.InRange(range.DurationSeconds,.499,.501);
            var before=timeline.ToFfmpegRange(0,offset/2); Assert.True(before.DurationSeconds<=offset/2);
        }
        [Fact]
        public void MetadataCacheInvalidatesAndWaveCachesChangeWhenSourceIsReplaced()
        {
            var file=Source(); var first=MediaTimeline.ForFile(file); Assert.InRange(first.OffsetSeconds,.85,1.0);
            var oldPeaks=WavePeakGenerator.GetPeakWaveFileName(file);
            Assert.Contains("-pts", oldPeaks);
            Source(offset:2); File.SetLastWriteTimeUtc(file,DateTime.UtcNow.AddSeconds(2));
            var second=MediaTimeline.ForFile(file); Assert.InRange(second.OffsetSeconds,1.9,2.1);
            Assert.NotEqual(oldPeaks,WavePeakGenerator.GetPeakWaveFileName(file));
        }
        [Fact]
        public void DetectedShotChangeReturnsThePlayerTimeOfTheActualFrame()
        {
            var file=Source(); var timeline=MediaTimeline.ForFile(file);
            var generator=new ShotChangesGenerator();
            using(var process=generator.GetProcess(file,.05m))
            { Assert.True(process.WaitForExit(15000),"Shot detection timeout"); process.WaitForExit(); Assert.Equal(0,process.ExitCode); }
            Assert.InRange(generator.LastSeconds,timeline.OffsetSeconds+.95,timeline.OffsetSeconds+1.15);
            Assert.True(!string.IsNullOrWhiteSpace(generator.GetTimeCodesString()));
        }
        [Fact]
        public void ScreenshotsAndCutShareThePositiveStartEvent()
        {
            var file=Source(); var timeline=MediaTimeline.ForFile(file);
            var black=VideoPreviewGenerator.GetScreenShot(file,TimeSpan.FromSeconds(timeline.OffsetSeconds+.3).ToString());
            var white=VideoPreviewGenerator.GetScreenShot(file,TimeSpan.FromSeconds(timeline.OffsetSeconds+1.3).ToString());
            try { using(var b=new Bitmap(black)) using(var w=new Bitmap(white)) { Assert.True(b.GetPixel(80,45).R<30); Assert.True(w.GetPixel(80,45).R>220); } }
            finally { File.Delete(black); File.Delete(white); }
            var cut=Path.Combine(_folder,"cut.mkv");
            ClassicVideoTools.Cut(file,cut,new[]{new ClassicCutSegment {Start=timeline.OffsetSeconds+1.2,End=timeline.OffsetSeconds+1.7}},1,0,"none",4,CancellationToken.None).GetAwaiter().GetResult();
            var info=ClassicMediaJobs.Probe(cut,CancellationToken.None).GetAwaiter().GetResult(); Assert.InRange(info.Seconds,.4,.7);
            var image=VideoPreviewGenerator.GetScreenShot(cut,"00:00:00.1");
            try { using(var bitmap=new Bitmap(image)) Assert.True(bitmap.GetPixel(80,45).R>220); } finally { File.Delete(image); }
        }
        [Fact]
        public void RealWaveformPadsOnlyOnceAndReferenceAudioUsesPlayerCoordinates()
        {
            var file=Source(); var timeline=MediaTimeline.ForFile(file); var wave=Path.Combine(_folder,"audio.wav");
            using(var p=AddWaveform.GetCommandLineProcess(file,0,wave,Configuration.Settings.General.VlcWaveTranscodeSettings,out var encoder))
            { p.Start(); p.WaitForExit(); Assert.Equal(0,p.ExitCode); }
            var old=Configuration.Settings.VideoControls.GenerateSpectrogram;
            try
            {
                Configuration.Settings.VideoControls.GenerateSpectrogram=false;
                using(var dialog=new AddWaveform())
                {
                    dialog.Initialize(file,Path.Combine(_folder,"peaks.dat"),Path.Combine(_folder,"spectrum"),0);
                    typeof(AddWaveform).GetMethod("ReadWaveFile",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(dialog,new object[]{wave,0});
                    Assert.InRange(dialog.Peaks.LengthInSeconds,3.8,4.1);
                    Assert.True(dialog.Peaks.Peaks.Take((int)(timeline.OffsetSeconds*dialog.Peaks.SampleRate)).All(p=>p.Abs==0));
                }
            }
            finally { Configuration.Settings.VideoControls.GenerateSpectrogram=old; }
            var reference=ClassicReferenceAudio.ExtractAsync(file,timeline.OffsetSeconds+1.2,1,_folder,CancellationToken.None).GetAwaiter().GetResult();
            using(var stream=File.OpenRead(reference))
            { var header=new WaveHeader(stream); Assert.InRange(header.LengthInSeconds,.95,1.05); var samples=new byte[header.DataChunkSize]; stream.Position=header.DataStartPosition; stream.Read(samples,0,samples.Length); Assert.True(samples.Count(x=>x!=0)>samples.Length/2); }
        }
        [Fact]
        public void FfmpegPlayerSeeksAndStepsInTheSameTimelineAsDecodedFrames()
        {
            var file=Source();var timeline=MediaTimeline.ForFile(file);
            using(var form=new Form {ClientSize=new Size(320,240),Location=new Point(-20000,-20000),StartPosition=FormStartPosition.Manual})
            {
                form.Show(); var player=new ClassicFfmpegPlayer {HardwareDecoding=false};var loaded=false;
                try
                {
                    player.Initialize(form,file,(s,e)=>loaded=true,null);
                    Pump(()=>loaded,"Player did not load: "+player.LastError);
                    player.CurrentPosition=timeline.OffsetSeconds+1.3;
                    Pump(()=>Math.Abs(player.PresentedPosition-(timeline.OffsetSeconds+1.3))<.06,"Frame was not presented: "+player.LastError);
                    using(var image=player.CaptureFrame()) Assert.True(image.GetPixel(image.Width/2,image.Height/2).R>220);
                    var before=player.CurrentPosition;player.StepFrame(-1);
                    Pump(()=>player.PresentedPosition<before-.04 && player.PresentedPosition>before-.2,"Frame step used a different timeline.");
                    Assert.InRange(player.Duration,3.8,4.1);
                }
                finally { player.DisposeVideoPlayer(); Application.DoEvents();Thread.Sleep(150);form.Close(); }
            }
        }
    }
}
